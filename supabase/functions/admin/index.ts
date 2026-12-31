import { createClient } from "npm:@supabase/supabase-js@2";
import { Refused, run } from "./admin.ts";

const db = createClient(Deno.env.get("SUPABASE_URL")!, Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!, { auth: { persistSession: false } });
const ORIGINS = ["https://luisjadiel446-pk.github.io", "https://localhost"];

Deno.serve(async (req) => {
  const origin = req.headers.get("origin") ?? "";
  const cors = {
    "Access-Control-Allow-Origin": ORIGINS.includes(origin) ? origin : ORIGINS[0],
    "Access-Control-Allow-Headers": "authorization, content-type",
    "Access-Control-Allow-Methods": "POST, OPTIONS",
  };
  const json = (body: unknown, status = 200) => Response.json(body, { status, headers: cors });
  try {
    if (req.method === "OPTIONS") return new Response(null, { headers: cors });
    if (req.method !== "POST") return json({ error: "Método no permitido." }, 405);
    const raw = await req.text();
    if (raw.length > 2_000) return json({ error: "Petición demasiado grande." }, 413);
    const jwt = (req.headers.get("authorization") ?? "").replace(/^Bearer /, "");
    return json({ result: await run(db, jwt, JSON.parse(raw)) });
  } catch (error) {
    if (error instanceof Refused) return json({ error: error.message }, error.status);
    console.error(error);
    return json({ error: "No se pudo completar." }, 500);
  }
});

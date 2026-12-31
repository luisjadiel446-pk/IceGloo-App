/* Aísla cada página en un iframe sin acceso a la app y guarda su localStorage por separado. */
(() => {
  "use strict";
  // Sintaxis de 2017: la WebView de Android 8 sin actualizar no entiende otra.
  const key = (id) => "pagina:" + id;
  const read = (id) => { try { return JSON.parse(localStorage.getItem(key(id))) || {}; } catch (e) { return {}; } };
  const say = (text) => { document.getElementById("error").textContent = text; };
  let app = null, frame = null;

  function show() {
    if (frame) frame.remove();
    say("");
    frame = document.createElement("iframe");
    frame.title = "Página en ejecución";
    // Nunca añadir allow-same-origin: las páginas podrían leer lo que guardan las demás.
    frame.setAttribute("sandbox", "allow-scripts allow-forms allow-modals allow-popups allow-pointer-lock");
    frame.setAttribute("allow", "fullscreen; autoplay; gamepad");
    frame.src = "runner.html";
    document.body.append(frame);
  }
  addEventListener("message", ({ data, source }) => {
    if (!data || !data.ice || !frame || source !== frame.contentWindow) return;
    if (data.type === "ready") source.postMessage({ type: "run", files: app.files, entry: app.entry, storage: read(app.id) }, "*");
    else if (data.type === "storage") { try { localStorage.setItem(key(app.id), JSON.stringify(data.data)); } catch (e) { say("No queda espacio para guardar datos."); } }
    else if (data.type === "navigate") { app = Object.assign({}, app, { entry: String(data.path) }); show(); }
    else if (data.type === "error") say(String(data.message).slice(0, 300));
  });
  // La llama la app cuando la página está lista.
  window.abrir = (next) => { app = next; show(); };
})();

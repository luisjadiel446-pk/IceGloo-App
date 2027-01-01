/* Aísla cada página en un iframe sin acceso a la app y guarda su localStorage por separado. */
(() => {
  "use strict";
  // Sintaxis de 2017: la WebView de Android 8 sin actualizar no entiende otra.
  const key = (id) => "pagina:" + id;
  const read = (id) => { try { return JSON.parse(localStorage.getItem(key(id))) || {}; } catch (e) { return {}; } };
  const say = (text) => { document.getElementById("error").textContent = text; };
  let app = null, frame = null, port = null, turn = 0;

  function show() {
    if (frame) frame.remove();
    turn++;
    say("");
    frame = document.createElement("iframe");
    frame.title = "Página en ejecución";
    // Nunca añadir allow-same-origin: las páginas podrían leer lo que guardan las demás.
    frame.setAttribute("sandbox", "allow-scripts allow-forms allow-modals allow-popups allow-pointer-lock");
    frame.setAttribute("allow", "fullscreen; autoplay; gamepad");
    frame.src = "runner.html";
    document.body.append(frame);
  }
  // Las extensiones piden datos a la app por un canal aparte. En Android lo entrega la propia app, sin origen y antes de que exista ningún marco.
  const webview = window.chrome && window.chrome.webview;
  if (webview) port = webview;
  addEventListener("message", (event) => {
    if (port || frame || event.source !== null || event.data !== "puente" || !event.ports.length) return;
    port = event.ports[0];
    port.onmessage = (answer) => window.responder(JSON.parse(answer.data));
    port.postMessage("listo");
  });
  // La llama la app. Una respuesta para una página que ya se cerró se descarta.
  window.responder = (answer) => { if (frame && answer.turn === turn) frame.contentWindow.postMessage({ type: "answer", n: answer.n, ok: answer.ok, value: answer.value }, "*"); };
  addEventListener("message", ({ data, source }) => {
    if (!data || !data.ice || !frame || source !== frame.contentWindow) return;
    if (data.type === "ready") source.postMessage({ type: "run", files: app.files, entry: app.entry, storage: read(app.id), extension: app.extension || null }, "*");
    else if (data.type === "storage") { try { localStorage.setItem(key(app.id), JSON.stringify(data.data)); } catch (e) { say("No queda espacio para guardar datos."); } }
    else if (data.type === "ask" && app.extension && port) port.postMessage(JSON.stringify({ turn: turn, n: Number(data.n), what: String(data.what), data: String(data.data) }));
    else if (data.type === "navigate") { app = Object.assign({}, app, { entry: String(data.path) }); show(); }
    else if (data.type === "error") say(String(data.message).slice(0, 300));
  });
  // El botón «atrás» de Android. Una extensión puede usarlo para volver dentro de ella.
  window.volver = () => { if (frame) frame.contentWindow.postMessage({ type: "back" }, "*"); };
  // La llama la app cuando la página está lista.
  window.abrir = (next) => { app = next; show(); };
})();

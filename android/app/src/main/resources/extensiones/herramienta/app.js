// IceGloo.proyecto() da el proyecto abierto en Studio. Solo se puede leer.
const REGLAS = [
  [/\b(TODO|FIXME)\b/, () => true, "Queda una nota pendiente."],
  [/console\.log\(/, () => true, "Hay un console.log de cuando probabas."],
  [/<img(?![^>]*\balt=)[^>]*>/i, (archivo) => archivo.endsWith(".html"), "Una imagen no tiene texto alternativo."]
];

async function revisar() {
  const proyecto = await IceGloo.proyecto();
  const hallazgos = [];
  for (const [archivo, texto] of Object.entries(proyecto.archivos)) {
    if (texto.startsWith("data:")) continue;
    texto.split("\n").forEach((linea, i) => {
      for (const [busca, vale, aviso] of REGLAS) if (vale(archivo) && busca.test(linea)) hallazgos.push([archivo + ":" + (i + 1), aviso]);
    });
  }
  document.getElementById("titulo").textContent = proyecto.nombre;
  document.getElementById("resumen").textContent = hallazgos.length ? "Cosas que conviene mirar: " + hallazgos.length : "Todo bien. No hay nada que arreglar.";
  document.getElementById("lista").replaceChildren(...hallazgos.slice(0, 200).map(([donde, aviso]) => {
    const li = document.createElement("li"), small = document.createElement("small");
    small.textContent = donde;
    li.append(small, aviso);
    return li;
  }));
}
revisar().catch((error) => { document.getElementById("resumen").textContent = error.message; });

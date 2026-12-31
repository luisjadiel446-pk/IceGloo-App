// IceGloo.datos guarda lo de cada persona. IceGloo.comun lo ven todos los que tienen la extensión.
const $ = (id) => document.getElementById(id);
const intenta = async (hacer) => {
  try { await hacer(); $("aviso").textContent = ""; } catch (error) { $("aviso").textContent = error.message; }
};

function fila(caja, dato, mia) {
  const li = document.createElement("li");
  const texto = document.createElement("span");
  texto.textContent = dato.valor.texto;
  if (dato.autor) {
    const autor = document.createElement("small");
    autor.textContent = "@" + dato.autor;
    texto.prepend(autor);
  }
  li.append(texto);
  if (mia) {
    const borrar = document.createElement("button");
    borrar.textContent = "Borrar";
    borrar.onclick = () => intenta(async () => { await caja.borrar(dato.clave); await pintar(); });
    li.append(borrar);
  }
  return li;
}

async function pintar() {
  const [notas, tablon] = await Promise.all([IceGloo.datos.lista(), IceGloo.comun.lista()]);
  $("notas").replaceChildren(...notas.map((dato) => fila(IceGloo.datos, dato, true)));
  $("tablon").replaceChildren(...tablon.map((dato) => fila(IceGloo.comun, dato, dato.mio)));
}

function alEnviar(id, caja) {
  $(id).onsubmit = (evento) => {
    evento.preventDefault();
    const campo = evento.target.querySelector("input");
    intenta(async () => { await caja.guardar("nota-" + Date.now(), { texto: campo.value }); campo.value = ""; await pintar(); });
  };
}
alEnviar("nueva", IceGloo.datos);
alEnviar("mensaje", IceGloo.comun);

intenta(async () => {
  const yo = await IceGloo.perfil();
  $("saludo").textContent = "Notas de " + yo.nombre;
  if (yo.foto) { $("foto").src = yo.foto; $("foto").hidden = false; }
  await pintar();
});

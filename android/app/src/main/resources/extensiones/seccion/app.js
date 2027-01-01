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
  const [notas, tablon] = await Promise.all([IceGloo.datos.lista("nota-"), IceGloo.comun.lista("nota-")]);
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

// Pide permiso para registrarte con tu cuenta. La segunda vez entra sin preguntar.
// «yo.id» es siempre el mismo para esta persona en esta extensión. «yo.codigo» sirve para que tu servidor lo compruebe.
async function entrar() {
  const yo = await IceGloo.entrar();
  $("nombre").textContent = yo.nombre;
  if (yo.foto) { $("foto").src = yo.foto; $("foto").hidden = false; }
  $("entrar").hidden = true;
  $("yo").hidden = false;
  await IceGloo.datos.guardar("registro", true);
}
$("entrar").onclick = () => intenta(entrar);

intenta(async () => {
  await pintar();
  if (await IceGloo.datos.leer("registro")) await entrar();
});

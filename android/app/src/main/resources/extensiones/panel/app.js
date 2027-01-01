// Los sitios a los que se conecta están en «internet», dentro de extension.json.
const $ = (id) => document.getElementById(id);

async function pedir(url) {
  const respuesta = await fetch(url);
  if (!respuesta.ok) throw new Error("El servicio del tiempo no responde.");
  return respuesta.json();
}

async function pintar(ciudad) {
  const sitio = ((await pedir("https://geocoding-api.open-meteo.com/v1/search?count=1&language=es&name=" + encodeURIComponent(ciudad))).results || [])[0];
  if (!sitio) { $("detalle").textContent = "No encuentro «" + ciudad + "»."; return; }
  const ahora = (await pedir(`https://api.open-meteo.com/v1/forecast?latitude=${sitio.latitude}&longitude=${sitio.longitude}&current=temperature_2m,wind_speed_10m`)).current;
  $("grados").textContent = Math.round(ahora.temperature_2m) + "°";
  $("detalle").textContent = sitio.name + " · viento a " + Math.round(ahora.wind_speed_10m) + " km/h";
}
const intenta = (ciudad) => pintar(ciudad).catch(() => { $("detalle").textContent = "No se pudo mirar el tiempo."; });

$("ciudad").onsubmit = async (evento) => {
  evento.preventDefault();
  const ciudad = $("nombre").value.trim();
  await intenta(ciudad);
  IceGloo.datos.guardar("ciudad", ciudad).catch(() => {});
};
IceGloo.datos.leer("ciudad").then((ciudad) => intenta(ciudad || "Madrid"), () => intenta("Madrid"));

# Extensiones

Una extensión es un agregado que se coge de la Store. Hay dos clases:

| | Ligera | Pesada |
| --- | --- | --- |
| Qué es | Un cambio o una función más dentro de IceGloo | Un programa completo, con el diseño que quiera |
| Qué trae | `tema`, `panel` y `herramienta`, una o varias | `seccion`, y si quiere también lo de las ligeras |
| Dónde se ve | En los colores, en Inicio o en el menú de un proyecto de Studio | En su propia ventana, sin nada de IceGloo alrededor |
| Fuera de IceGloo | No | Sí, con su icono en el móvil, el escritorio y el menú Inicio |
| Permisos | Se aceptan todos al agregarla | Los sitios de internet al agregarla; lo de la cuenta, cuando lo necesita |

El icono necesita que IceGloo siga instalado, y haber entrado en la cuenta. Con conexión abre siempre la última versión; sin ella, la última que se abrió.

## Quién las crea

Administración y quien tenga el rol de desarrollador. Se da y se quita en **Administración → Extensiones**.
Lo que manda un desarrollador espera ahí mismo a que administración lo pruebe, lea su código y lo apruebe o lo rechace con un motivo. Las actualizaciones también pasan por la revisión: mientras, sigue la versión anterior.

## Crear una

1. **Extensiones → Crear extensión** y elige una plantilla.
2. Se abre un proyecto de Studio con un ejemplo que ya funciona. Cámbialo.
3. **Probar** la abre con datos inventados. Para un aspecto, menú → «Probar el aspecto».
4. Menú → **Publicar extensión** o **Mandar a revisar**. Hay que haber entrado con contraseña en las últimas 12 horas.

Para actualizarla, publícala otra vez. Para quitarla a todos, abre su ficha y elige «Retirar para todos».

## extension.json

```json
{
  "tipo": "pesada",
  "nombre": "Notas",
  "descripcion": "Notas para ti y un tablón común.",
  "version": "1.0",
  "seccion": "index.html",
  "icono": "icono.png",
  "permisos": ["perfil"],
  "internet": ["api.ejemplo.com"]
}
```

- `tipo`: `ligera` o `pesada`. Es opcional: la decide `seccion`.
- `seccion`: la página de una pesada. `completa: true` quita las barras del sistema en el móvil.
- `panel`: la página de un recuadro en Inicio. `alto` va de 80 a 480 y es 180 si no se pone.
- `herramienta`: la página que se abre desde el menú de un proyecto de Studio.
- `tema`: `oscuro`, `claro` o los dos. Cada uno necesita los diez colores: `fondo`, `panel`, `panelAlto`, `campo`, `linea`, `texto`, `suave`, `acento`, `relleno` y `sobreRelleno`. `brillo` va de 0 a 1 y es opcional. Si algo no se leería bien, la app lo explica y no lo acepta. Solo cambia en ese dispositivo.
- `icono`: una imagen PNG, JPG o WebP de 30 KB como máximo, subida al proyecto.
- `permisos`: lo que quiere ver de la cuenta. `perfil`, `proyectos` y `grupos`.
- `internet`: los sitios a los que se conecta, solo el nombre. `*.ejemplo.com` vale para todos los que acaban así y `*` para cualquiera. Lo que no esté en la lista no carga. `cdn.jsdelivr.net` siempre se puede usar.

Si una versión nueva pide más, la persona tiene que aceptarlo antes de seguir usándola.

## Lo que puede pedir

Todo devuelve una promesa. Si algo falla, o la persona dice que no, el error trae un texto que se puede enseñar.

| Llamada | Devuelve |
| --- | --- |
| `IceGloo.entrar()` | `{ id, codigo, usuario, nombre, foto }`. Registra a la persona con su cuenta |
| `IceGloo.perfil()` | `{ usuario, nombre, bio, foto }` |
| `IceGloo.proyectos()` | `[{ id, nombre, equipo, mio, cambiado }]` |
| `IceGloo.archivos(id)` | `{ "index.html": "…" }` de un proyecto. Usa el permiso `proyectos` |
| `IceGloo.proyecto()` | `{ id, nombre, archivos }` del abierto en Studio, para herramientas. Usa el permiso `proyectos` |
| `IceGloo.grupos()` | `[{ id, nombre, descripcion, mio, miembros: [{ usuario, nombre, bio, foto, rol }] }]` |
| `IceGloo.datos.guardar(clave, valor)` | Guarda algo privado de esa persona |
| `IceGloo.datos.leer(clave)` | El valor, o `null` |
| `IceGloo.datos.lista(prefijo)` | `[{ clave, valor, mio, fecha }]` |
| `IceGloo.datos.borrar(clave)` | |
| `IceGloo.comun.guardar`, `lista` y `borrar` | Lo mismo, pero lo ven todos los que tienen la extensión. `lista` añade `autor` |
| `IceGloo.cerrar()` | Cierra la extensión |
| `IceGloo.alVolver(funcion)` | Se llama al pulsar «atrás» en el móvil. Devuelve `true` si ya lo has atendido |
| `IceGloo.tema` | `{ oscuro, colores }` |

Cada valor puede ocupar 16 KB, con 500 datos por persona y extensión. En lo común, cada persona solo cambia lo suyo.
Los colores de la app también están en CSS: `var(--ice-fondo)`, `var(--ice-texto)`…

## Registrarse con la cuenta de IceGloo

`IceGloo.entrar()` pregunta la primera vez. La extensión recibe el nombre, el usuario, la foto y un `id` que solo vale en ella: no sirve para reconocer a la persona en otra extensión. Nunca recibe el correo ni la contraseña. Si se quita la extensión y se vuelve a agregar, el `id` es el mismo.

Si la extensión tiene servidor propio, no debe fiarse del `id` que le llegue de la página: tiene que comprobar el `codigo`, que vale una sola vez y dura 5 minutos.

```bash
curl https://uwqmmnlxapcxejtnnhzs.supabase.co/rest/v1/rpc/extension_verify \
  -H "apikey: CLAVE_PUBLICA" -H "Content-Type: application/json" \
  -d '{"p_code":"EL_CODIGO"}'
```

Sin conexión `codigo` llega vacío (`""`): la extensión sabe quién es la persona, pero no puede demostrarlo a un servidor.

La clave pública es la de `windows/Nucleo/Conexion.cs`. Devuelve `{ extension, id, usuario, nombre }`, o `null` si el código está gastado, caducado o es falso. Comprueba también que `extension` es la tuya: así nadie puede usar en ella un código dado para otra.

## Límites

- Corre en el mismo marco aislado que las páginas de Studio. No recibe la sesión, el correo ni los chats, y no puede cambiar nada de la cuenta.
- Lo que la persona le deja ver podría salir hacia los sitios de su lista; por eso se enseñan antes de agregarla.
- No pongas claves secretas en los archivos: quien la agrega puede leerlos.

## Sin conexión

Una extensión agregada se abre también sin internet, sin cambiar nada en ella.

- `datos` (los de cada persona) se lee y se escribe en el equipo, y se sube al volver la conexión. Si lo pedido nunca se había leído con conexión, da error en vez de «vacío»: así la extensión no empieza de cero por equivocación.
- Los datos comunes, los grupos y los sitios de internet necesitan conexión.
- Las bibliotecas de los sitios habituales (jsDelivr, unpkg, cdnjs, Google Fonts…) funcionan si ya se habían cargado una vez.

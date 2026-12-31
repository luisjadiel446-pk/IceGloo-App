# Extensiones

Una extensión es un agregado para la app: cambia sus colores, le suma una sección o las dos cosas.
Solo las publica administración. Cualquiera las agrega desde la Store y las encuentra en «Extensiones».

## Crear una

1. Con una cuenta de administración: **Extensiones → Crear extensión** y elige una plantilla.
2. Se abre un proyecto de Studio con un ejemplo que ya funciona. Cámbialo.
3. **Probar** la abre con datos inventados. Para un aspecto, menú → «Probar el aspecto».
4. Menú → **Publicar extensión**. Hay que haber entrado con contraseña en las últimas 12 horas.

Para actualizarla, publícala otra vez. Para quitarla a todos, abre su ficha y elige «Retirar para todos».

## extension.json

```json
{
  "nombre": "Notas",
  "descripcion": "Notas para ti y un tablón común.",
  "version": "1.0",
  "seccion": "index.html",
  "permisos": ["perfil"],
  "tema": { "oscuro": { "fondo": "#0B0A14" } }
}
```

- `seccion`: la página que se abre como sección. Opcional si hay `tema`.
- `permisos`: lo que quiere ver. `perfil`, `proyectos` y `grupos`. La persona los acepta al agregarla, y otra vez si una versión nueva pide más.
- `tema`: `oscuro`, `claro` o los dos. Cada uno necesita los diez colores: `fondo`, `panel`, `panelAlto`, `campo`, `linea`, `texto`, `suave`, `acento`, `relleno` y `sobreRelleno`. `brillo` va de 0 a 1 y es opcional. Si algo no se leería bien, la app lo explica y no lo acepta. El aspecto solo cambia en ese dispositivo.

## Lo que puede pedir la sección

Todo devuelve una promesa. Si algo falla, el error trae un texto que se puede enseñar.

| Llamada | Devuelve |
| --- | --- |
| `IceGloo.perfil()` | `{ usuario, nombre, bio, foto }` |
| `IceGloo.proyectos()` | `[{ id, nombre, equipo, mio, cambiado }]` |
| `IceGloo.archivos(id)` | `{ "index.html": "…" }` de un proyecto. Usa el permiso `proyectos` |
| `IceGloo.grupos()` | `[{ id, nombre, descripcion, mio, miembros: [{ usuario, nombre, bio, foto, rol }] }]` |
| `IceGloo.datos.guardar(clave, valor)` | Guarda algo privado de esa persona |
| `IceGloo.datos.leer(clave)` | El valor, o `null` |
| `IceGloo.datos.lista(prefijo)` | `[{ clave, valor, mio, fecha }]` |
| `IceGloo.datos.borrar(clave)` | |
| `IceGloo.comun.guardar`, `lista` y `borrar` | Lo mismo, pero lo ven todos los que tienen la extensión. `lista` añade `autor` |
| `IceGloo.tema` | `{ oscuro, colores }` |

Cada valor puede ocupar 16 KB, con 500 datos por persona y extensión. En lo común, cada persona solo cambia lo suyo.
Los colores de la app también están en CSS: `var(--ice-fondo)`, `var(--ice-texto)`…

## Límites

- Corre en el mismo marco aislado que las páginas de Studio. No recibe la sesión, el correo ni los chats, y no puede cambiar nada de la cuenta.
- Puede conectarse a internet. Lo que la persona le deja ver podría salir de IceGloo; por eso se avisa al agregarla.
- No pongas claves secretas en los archivos: quien la agrega puede leerlos.

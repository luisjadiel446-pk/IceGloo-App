# IceGloo App

Las apps nativas de IceGloo. Usan la misma cuenta y los mismos datos que la [web](https://luisjadiel446-pk.github.io/icegGoo/).

| Carpeta | Qué contiene |
| --- | --- |
| `android/` | App de Android: Kotlin y Jetpack Compose. |
| `supabase/` | Cambios de la base de datos hechos para las apps. Continúan los del repositorio `icegGoo`. |
| `docs/` | Diseño aprobado y planes de trabajo. |

Windows (C# y WinUI 3) se añadirá en `windows/`.

## Android por dentro

En `android/app/src/main/kotlin/com/icegloo/app`:

- `logica/`: reglas sin pantalla ni conexión.
- `datos/`: lo que se pide a Supabase. `Nube.kt` lleva la cuenta y `Fuente.kt`, lo de cada sección.
- `secciones/`: estado de cada sección. `Taller.kt` es Studio (guardado automático y unión de cambios).
- `ui/Tema.kt`: **colores y letra. Para cambiar el aspecto, empieza aquí.**
- `ui/Piezas.kt`: tarjetas, botones, campos y barra inferior.
- `ui/pantallas/`: una pantalla por archivo. Las secciones están en `Ruta` (`Mas.kt`).
- `assets/visor/`: ejecuta las páginas aisladas de la app. **No añadas `allow-same-origin`.**
- `Modelo.kt`: estado de la app y acciones de la cuenta.

```sh
cd android
./gradlew testDebugUnitTest   # pruebas; -Proborazzi.test.record=true guarda cada pantalla en app/build/pantallas
./gradlew assembleBeta        # IceGloo Beta, se instala junto a la app 2.0.0
```

La versión se cambia en `android/app/build.gradle.kts`. GitHub compila cada cambio y lo prueba en Android 8 y 15.

## Base de datos

Cada cambio va en una migración nueva de `supabase/migrations/`. `sh supabase/pruebas/probar.sh CARPETA_DE_icegGoo` las prueba en un Postgres local. `supabase/pendiente/` guarda la exigencia de los dos pasos: no se aplica hasta que la web pida el código, porque dejaría fuera a quien la use.

Los APK de la Store esperan el visto bueno en **Administración → Por revisar**. Páginas y juegos salen al momento.

## Firma

Para que una versión actualice a la anterior tiene que llevar la misma firma. En **Settings → Secrets and variables → Actions** hacen falta `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS` y `ANDROID_KEY_PASSWORD`, los mismos que en `icegGoo`. La clave nunca se sube al repositorio.

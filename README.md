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
- `datos/Nube.kt`: todo lo que se pide a Supabase.
- `ui/Tema.kt`: **colores y letra. Para cambiar el aspecto, empieza aquí.**
- `ui/Piezas.kt`: tarjetas, botones, campos y barra inferior.
- `ui/pantallas/`: una pantalla por archivo. Las secciones están en `Ruta` (`Mas.kt`).
- `Modelo.kt`: estado de la app y acciones de la cuenta.

```sh
cd android
./gradlew testDebugUnitTest   # pruebas; -Proborazzi.test.record=true guarda cada pantalla en app/build/pantallas
./gradlew assembleBeta        # IceGloo Beta, se instala junto a la app 2.0.0
```

La versión se cambia en `android/app/build.gradle.kts`. GitHub compila cada cambio y lo prueba en Android 8 y 15.

## Firma

Para que una versión actualice a la anterior tiene que llevar la misma firma. En **Settings → Secrets and variables → Actions** hacen falta `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS` y `ANDROID_KEY_PASSWORD`, los mismos que en `icegGoo`. La clave nunca se sube al repositorio.

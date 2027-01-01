# IceGloo App

Las apps nativas de IceGloo. Comparten la cuenta y los datos. No hay versión web: el navegador solo se usa para entrar con Google, los enlaces de los correos, dar permiso a una IA y las fichas compartidas, en una [página pequeña](https://luisjadiel446-pk.github.io/icegGoo/) que está en `icegGoo`.

| Carpeta | Qué contiene |
| --- | --- |
| `android/` | App de Android: Kotlin y Jetpack Compose. |
| `windows/` | App de Windows: C# y WinUI 3. |
| `docs/` | Diseño aprobado y planes de trabajo. |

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

## Windows por dentro

En `windows`:

- `Nucleo/`: todo lo que no es ventana. Reglas (`Logica.cs`, `Estudio.cs`), conexión propia con Supabase (`Conexion.cs`, `FuenteNube.cs`), cuenta (`Modelo.cs`) y estado de cada sección (`Taller.cs`, `Otras.cs`).
- `App/UI/Tema.cs`: **colores y letra. Para cambiar el aspecto, empieza aquí.**
- `App/UI/`: piezas, campos, paneles, editor de código y visor de páginas.
- `App/Pantallas/`: las pantallas. La barra lateral y las secciones están en `Marco.cs`.
- `App/Assets/visor/`: los mismos archivos que en Android. **No añadas `allow-same-origin`.**
- `Pruebas/`: pruebas del núcleo, que corren en cualquier sistema, y de instalación.
- `Muestra/`: datos inventados para las pruebas y las capturas. No entran en la app.

```sh
cd windows
dotnet test Pruebas                                    # en Windows, Linux o Mac
dotnet build App -t:Compile -p:Comprobar=true          # comprueba el código sin tener Windows
dotnet run --project App                               # solo en Windows
```

GitHub crea el instalador con cada cambio, lo instala, lo abre y lo desinstala, y recorre todas las pantallas. La versión se cambia en `App/IceGloo.csproj`, `App/Equipo.cs` e `instalador.iss`.

La beta se instala como «IceGloo Beta», al lado de la 2.0.0. La sesión se guarda cifrada con la cuenta de Windows. El instalador no lleva firma de pago, así que Windows puede avisar de que no conoce al editor.

## Extensiones

Agregados de la Store. Las ligeras cambian o amplían la app; las pesadas son programas completos con ventana e icono propios. Las crean administración y quien tenga el rol de desarrollador. Cómo se hacen: [docs/extensiones.md](docs/extensiones.md).

## Base de datos

Las migraciones, sus pruebas y las funciones del servidor están en el repositorio `icegGoo`, carpeta `supabase/`.

Los APK y los programas de Windows de la Store esperan el visto bueno en **Administración → Por revisar**. Páginas y juegos salen al momento.

## Firma

Para que una versión actualice a la anterior tiene que llevar la misma firma. En **Settings → Secrets and variables → Actions** hacen falta `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS` y `ANDROID_KEY_PASSWORD`, los mismos que en `icegGoo`. La clave nunca se sube al repositorio.

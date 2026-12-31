# Android fase 1: plan

**Goal:** primer APK nativo con acceso, Inicio, Planes y Ajustes.
**Architecture:** una actividad con Compose. `datos/` habla con Supabase, `logica/` son funciones puras con pruebas, `ui/` son tema, piezas y pantallas.
**Tech Stack:** Kotlin, Compose Material 3, supabase-kt, Coil, Robolectric + Roborazzi.
**Spec:** `docs/superpowers/specs/2026-12-31-apps-nativas-design.md`

## Global Constraints
- minSdk 26. Id `com.icegloo.app`, beta con sufijo `.beta`. Textos en español.
- Solo clave publishable. Contraseña de 12 caracteres o más. Usuario `^[a-z0-9_.]{3,20}$`.
- Las cuentas `admin1`…`admin8` entran como `adminN@admin.icegloo.invalid` y no cambian correo ni clave.

## Review Focus
- Volver del navegador sin código o con uno inválido: aviso, nunca cierre de la app.
- Sin internet al abrir: se conserva la sesión y se ofrece reintentar.
- Cuenta solo de Google: no se le pide la clave actual.
- Texto grande y pantalla estrecha (360 dp): nada cortado.
- Cerrar sesión o cambiar de cuenta: no quedan datos de la anterior.

## Tasks
- [x] **1. Lógica.** `logica/*.kt` con pruebas: `correoDeAcceso`, `usuarioValido`, `fuerzaClave`, `mensajeError`, `codigoDeEnlace`, `dispositivo(userAgent)`, `hace`, `tamano`, `precio`.
- [x] **2. Base de datos.** Migración: `display_name` y `bio` en `ice_profiles`, `my_sessions()`, `my_storage()`. Prueba en un Postgres vacío: nadie ve sesiones ni espacio ajenos.
- [x] **3. Tema y piezas.** Colores claro/oscuro, tarjeta con borde luminoso, número animado, botones, campos, barra con foco.
- [x] **4. Datos.** Cliente Supabase y repositorios de cuenta e inicio.
- [x] **5. Pantallas.** Portada, acceso, dos pasos, Inicio, Planes, Más, Ajustes. Captura de cada una y revisión visual.
- [ ] **6. Compilación.** GitHub Actions: pruebas, APK beta y arranque en emulador.

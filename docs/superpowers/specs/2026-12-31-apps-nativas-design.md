# IceGloo: apps nativas para Android y Windows

Aprobado el 31 dic 2026.

## Qué y por qué
Las apps 2.0.0 muestran la web por dentro. Se rehacen en el lenguaje de cada sistema para que vayan más rápidas y tengan mejor acabado, con el diseño v2.5 («Vengeance UI Edition»). Usan la misma base de datos que la web (`uwqmmnlxapcxejtnnhzs`), así que cuentas y proyectos son los mismos.

## Objetivos
- Android en Kotlin y Jetpack Compose; Windows en C# y WinUI 3. Android primero.
- Fondo casi negro, brillo cian. El icono y el logo son los de la 2.0.0 (el iceberg). Tema claro disponible.
- Lo que se ve funciona o se dice claramente que no está activo. Nunca cifras inventadas.
- Sustituyen a la 2.0.0: mismo id `com.icegloo.app`, misma firma, versión 3.0.0.

## Fuera
Análisis de virus (VirusTotal), cobros, batería y CPU del terminal, moderación automática con IA, ciudad de las sesiones, cambiar la web pública.

## Enfoques
1. **Dos apps nativas (elegido).** Mejor aspecto y rendimiento en cada sistema; hay que escribir la interfaz dos veces.
2. Una sola app en Kotlin para ambos. Menos trabajo, pero en Windows no usa los controles del sistema y pesa más.
3. Mejorar las apps actuales. Lo más barato, pero seguiría siendo la web por dentro.

## Android
- Android 8 o superior. Barra inferior: Inicio, Studio, Termux, Grupos, Más. «Más»: Store, Chat IA, Conectores, Colaborar, Biblioteca, Novedades, Planes, Ajustes y Administración (solo administradores).
- WebView solo para la vista previa de Studio y las páginas y juegos de la Store.
- Adaptados de Vengeance UI, rehechos en Compose: tarjetas con borde luminoso, números animados, barra con foco de luz, avatares agrupados, buscador emergente y tarjetas de precios. No se copia su código.
- Las animaciones se paran si el sistema las tiene desactivadas.

## Funciones nuevas
- **Verificación en dos pasos** con app de códigos (Supabase Auth). Hasta que la base de datos la exija y la web la pida, la pantalla avisa de que solo protege la entrada a la app.
- **Sesiones activas:** dispositivo y última actividad. Cerrar las demás.
- **Perfil:** nombre completo y biografía.
- **Espacio usado** frente a los 5 GB del plan Creador. Solo informa; no bloquea.
- **Roles en grupos**, revisión de APK antes de publicar y registro de actividad exportable.
- Solo los APK esperan aprobación, también los subidos desde la web. Páginas y juegos se publican al momento.
- La ejecución automática de comandos viene apagada y solo admite una lista corta de consulta.

## Planes
Creador / Solo $0, Equipo / Agencia $39, Dev / IA Power User $89 al mes con pago anual (ahorra 20 %). Aviso visible: los cobros no están activos. Botones «Próximamente».

## Fases
1. Base, acceso, Inicio, Planes y Ajustes (primer APK de prueba).
2. Studio, Store y Biblioteca.
3. Grupos, Chat IA, Colaborar, Termux y Conectores.
4. Administración. Exigir los dos pasos en la base de datos queda en `supabase/pendiente/` hasta que la web pida el código.
5. Windows. Hecha en beta: C# y WinUI 3, con el núcleo separado para poder probarlo sin Windows.

Hasta tener todas las secciones, las pruebas salen como **IceGloo Beta** (`com.icegloo.app.beta`), instalable junto a la 2.0.0. La sustitución llega con la 3.0.0 completa.

## Condiciones
- En la app solo va la clave *publishable*. La sesión se guarda en el almacenamiento privado, sin copias de seguridad.
- Google abre el navegador y vuelve por `icegloo://login?code=…` (PKCE). Necesita la web 2.0.0 publicada en `main`.
- Cada cambio de base de datos va en una migración nueva en `supabase/migrations`, que continúa las de `icegGoo`, y no puede romper la web actual.

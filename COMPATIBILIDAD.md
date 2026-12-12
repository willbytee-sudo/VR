# Revisión de compatibilidad · VR 1.6

La versión distribuida es un ejecutable de escritorio x86 de .NET Framework. El manifiesto incorpora `asInvoker` y `uiAccess="false"`. VR usa los permisos del usuario que lo abre. No se registra al iniciar Windows ni necesita acceso a Internet para funcionar.

## Qué se comprobó

| Comprobación | Resultado |
| --- | --- |
| Sesión real de Windows 11 Pro, compilación 26300.10251, x64 | Arranque sin elevación. La cuenta no era de invitado. |
| Compilación del programa con referencias oficiales de .NET Framework 4.6 y 4.8.1 | Ambas compilaciones finalizaron sin errores ni advertencias. Es una revisión de las API disponibles. |
| Proceso de prueba x86, en Windows 11 x64 | 193 de 193 comprobaciones correctas. |
| Proceso de prueba x64, en el mismo equipo | 193 de 193 comprobaciones correctas. |
| Conflictos de teclado | Se probaron las ocho combinaciones posibles de Alt + J, Alt + K y Alt + Y libres u ocupados. Con Alt + Y reservado se comprobó que Alt + J y Alt + K seguían funcionando. Con los tres reservados se recuperó la ventana desde el menú. |
| Reintentos | Tras liberar los atajos, al abrir el menú se registraron los que faltaban. Se simuló además una excepción de Windows al registrar cada uno por separado. Los otros dos se registraron en cada caso. |
| Menú de VR | Se verificaron el orden y el texto de las tres primeras filas, el aviso junto a cada atajo ocupado y su desaparición al liberarlo. También se revisó una imagen del menú de Windows Forms en estado normal, con selección y con conflicto. |
| Alt + Y | La prueba contó las solicitudes de notificación de VR. No hubo ninguna al activar la opción, desactivarla, transferir la selección o pulsar el atajo fuera de un navegador. La marca de selección apareció y se quitó en el menú. Los avisos de inicio y de errores de recuperación siguen disponibles. |
| Selección | Con dos ventanas del mismo proceso se comprobó que la selección no se aplica a ambas, se puede cambiar de ventana y se borra al cerrarla. |
| Fallos | Se simularon solicitudes rechazadas y demoradas para verificar que se puede volver a intentar la recuperación. |
| Detección de una ventana real de Edge | El filtro de la aplicación reconoció la ventana presente en la sesión. |

Las comprobaciones automáticas usan dos ventanas Win32 de prueba. Los conflictos se generaron reservando las combinaciones con RegisterHotKey en otra ventana del mismo proceso. Se simularon el foco, los mensajes WM_HOTKEY y los clics del menú. La identificación por proceso y clase se comprobó por separado. Los cambios de visibilidad usan las funciones de Windows salvo en las pruebas de fallos simulados. Probar procesos de dos arquitecturas en el mismo equipo no equivale a probar dos sistemas operativos.

## Límites

- No se ha probado directamente esta versión en Windows 10, Windows de 32 bits, Windows sobre ARM, una cuenta de invitado ni en todas las ediciones de Windows 11. La revisión de .NET no sustituye esas pruebas.
- Se reconocen Chrome, Edge basado en Chromium y Firefox por el nombre del proceso y la clase de la ventana principal. No se probó la interacción de esta versión con todas las versiones reales de esos navegadores ni con todas las variantes privadas. Edge clásico no está incluido.
- Las aplicaciones de escritorio requieren un entorno compatible con x86 y .NET Framework. El modo S y las políticas de ejecución pueden impedir el uso de este archivo sin firma. Si el equipo exige software aprobado, consulta al administrador. Elevar permisos no firma la aplicación.
- Otros programas pueden ocupar un atajo. Abre el menú con clic derecho para reintentar los que falten o usa el ratón. Un doble clic en el icono recupera todas las ventanas. Las ventanas o aplicaciones con permisos distintos pueden no responder.
- El icono de VR y los procesos siguen visibles. Los accesos anclados, las notificaciones, el audio y las pestañas recientes de Edge pueden seguir apareciendo. VR no borra registros ni historial.

## Cómo reproducir la prueba

Cierra VR desde el icono de la bandeja. Abre CMD en la carpeta del código y ejecuta `compilar.cmd test`. Se compilan el programa x86 y las pruebas. Para la segunda ejecución se usa el mismo código de prueba con `/platform:x64`. El archivo distribuido sigue siendo x86.

Para verificar una descarga, compara el valor de `certutil -hashfile VR.exe SHA256` con [SHA256.txt](SHA256.txt). Un hash permite comparar archivos, pero no sustituye una firma digital.

## Referencias

- [Microsoft · Versiones de .NET Framework y Windows](https://learn.microsoft.com/en-us/dotnet/framework/install/versions-and-dependencies)
- [Microsoft · Registro de atajos](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey)
- [Microsoft · Solicitudes asíncronas de visibilidad de ventanas](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-showwindowasync)
- [Microsoft · Windows en modo S](https://support.microsoft.com/es-es/windows/experience/platform-variants/windows-10-and-windows-11-in-s-mode-faq)

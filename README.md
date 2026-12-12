# VR 1.3 · Ventanas rápidas

**Pulsa Alt + J para ocultar la ventana que estás mirando y Alt + K para recuperarla.** No tienes que elegir un navegador ni indicar si usas el modo privado.

Si tienes dos ventanas de Edge, una normal y otra InPrivate, y estás en InPrivate, Alt + J solo oculta esa ventana. Si cambias a la normal y pulsas Alt + J, se aplica a la normal. El mismo criterio se utiliza en Chrome y Firefox. Si la aplicación activa no es uno de esos navegadores, el atajo no oculta nada.

## Descargar y abrir

Escribe **[v.willitos.com](https://v.willitos.com)** en la barra de direcciones y abre `VR.exe` desde Descargas en un equipo donde tengas autorización. Es una aplicación portátil sin firma digital. [Código fuente](https://github.com/willbytee-sudo/VR) · [SHA-256](SHA256.txt)

En CMD también puedes descargarlo en la carpeta actual con este comando. Elige una carpeta donde aún no tengas otro archivo con ese nombre.

```cmd
curl -fLo VR.exe https://v.willitos.com
```

Para iniciarlo escribe `VR` en esa misma carpeta. Si Windows o la organización bloquea la ejecución, consulta al administrador del equipo.

## Usar el botón Minimizar

**Para todas las ventanas**, pulsa **Alt + G** una vez. Desde ese momento, cuando pulses el botón de minimizar de Chrome, Edge o Firefox, se ocultará solo la ventana que minimices. Las que ya estaban minimizadas al activar el modo no se tocan. Repite Alt + G para desactivarlo. Si Windows minimiza varias ventanas a la vez, VR puede detectar varias. Alt + L las recupera.

**Para una sola ventana**, selecciónala y pulsa **Alt + Y**. Las otras ventanas se minimizan normalmente. Repite Alt + Y en la misma ventana para quitar la selección, o en otra para cambiarla. La selección se borra al cerrar esa ventana o salir de VR. Los modos de una ventana y de todas las ventanas se sustituyen entre sí. VR siempre empieza en modo manual.

También puedes hacer clic derecho en el icono azul junto al reloj y elegir una ventana por navegador y título. El menú consulta el título de cada ventana al abrirse. No guarda los títulos en disco. Esta selección solo controla el comportamiento al minimizar. Alt + J siempre se aplica a la ventana que tiene el foco.

**Si solo quieres una pestaña** y hay varias en la misma ventana, arrástrala fuera de la barra de pestañas para separarla primero. VR actúa sobre la ventana completa, incluidas todas sus pestañas.

## Atajos

| Teclas | Acción |
| --- | --- |
| Alt + J | Oculta únicamente la ventana activa si es Chrome, Edge o Firefox. |
| Alt + K | Recupera la última ventana que ocultaste. |
| Alt + G | Activa o desactiva la ocultación al minimizar en todas las ventanas de los tres navegadores compatibles. |
| Alt + Y | Elige o libera la ventana que se ocultará al pulsar Minimizar. |
| Alt + U | Pausa o reanuda la opción individual. Si no hay selección, elige la ventana activa. Si está activo el modo global, lo desactiva. |
| Alt + L | Recupera todas las ventanas que apartaste con VR. |
| Alt + I | Pide confirmación para cerrar la última ventana oculta y todas sus pestañas. Si el navegador requiere otra confirmación, la ventana puede reaparecer. |
| Alt + O | Recupera todas las ventanas y sale de VR. Si alguna no responde, VR sigue abierto para que puedas reintentar. |

Usa Alt izquierdo. Los atajos son globales mientras VR está abierto y pueden coincidir con otros programas, sitios web o extensiones. Si Windows rechaza un atajo, haz clic derecho en el icono azul junto al reloj. Encontrarás los controles del ratón y **Comprobar compatibilidad**. Un doble clic recupera todas las ventanas. Evita finalizar VR a la fuerza mientras haya ventanas ocultas.

## Compatibilidad y privacidad

Aplicación x86 con .NET Framework 4.x para Windows 10 y 11 de escritorio. En sistemas de 64 bits se requiere compatibilidad con aplicaciones x86. El archivo no está firmado digitalmente. Las políticas del equipo, el modo S, los permisos y las versiones del navegador pueden limitar el funcionamiento. Edge clásico no está incluido.

VR usa los permisos de la sesión actual. No solicita elevación ni requiere un instalador. Úsalo con el navegador abierto con los mismos permisos. Si el equipo exige una firma de confianza, solicita una versión autorizada al administrador. Comparar el SHA-256 verifica la coincidencia de los archivos y no sustituye una firma.

VR permanece visible en la bandeja y en el Administrador de tareas. Los accesos anclados a la barra se conservan. Pueden seguir apareciendo notificaciones, pestañas de Edge y otras ventanas del mismo navegador. El audio puede continuar. VR no borra el historial ni los registros del equipo. No requiere conexión a Internet una vez descargado y no se inicia automáticamente con Windows.

## Compilar y probar

Con VR cerrado, en la carpeta del código ejecuta `compilar.cmd` para generar el ejecutable o `compilar.cmd test` para compilar y ejecutar las pruebas. Se usa el compilador C# de .NET Framework incluido en Windows. Para comparar la descarga con el valor publicado, ejecuta `certutil -hashfile VR.exe SHA256`. Una compilación local puede tener un hash diferente.

Las pruebas crean dos ventanas temporales en un mismo proceso. Simulan el foco, los fallos de permisos, los retrasos y la respuesta al diálogo de cierre. Comprueban los dos modos, los filtros de navegador, los conflictos de atajos, el menú de recuperación, el cierre y la salida normal. No certifican versiones del navegador, instalaciones de Windows ni cuentas de invitado que no se hayan probado directamente.

Para una prueba manual, abre dos ventanas sin trabajo pendiente. En la primera pulsa Alt + Y. Minimiza la segunda y comprueba que aparece en la barra de tareas. Minimiza la primera y recupérala con Alt + K. Pasa a la segunda y verifica que Alt + J solo la afecta a ella. Termina con Alt + L.

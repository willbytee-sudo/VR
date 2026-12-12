# VR · Ventanas rápidas

VR es una utilidad portátil para Chrome, Microsoft Edge basado en Chromium y Mozilla Firefox en Windows. Cada acción afecta a una ventana completa con todas sus pestañas.

**Alt + J** aparta la ventana activa. **Alt + K** la recupera. **Alt + L** trae de vuelta todas las ventanas que apartaste con VR.

## Descarga

[Descargar VR.exe](https://github.com/willbytee-sudo/VR/raw/main/VR.exe) · [Consultar SHA-256](SHA256.txt)

En una carpeta donde todavía no haya un archivo llamado VR.exe, abre CMD y ejecuta

```cmd
curl -fLO https://github.com/willbytee-sudo/VR/raw/main/VR.exe
```

El comando descarga el archivo en la carpeta actual. Para abrirlo, escribe `VR` en la misma ventana de CMD o haz doble clic en `VR.exe`. Si no tienes curl, usa el enlace de descarga.

## Controles

Usa **Alt izquierdo**. Con la otra mano puedes usar dos filas contiguas del teclado.

| Teclas | Acción |
| --- | --- |
| Alt + J | Envía a la bandeja la ventana activa del navegador. |
| Alt + K | Recupera la última ventana apartada. |
| Alt + L | Recupera todas las ventanas apartadas. |
| Alt + U | Activa o desactiva el envío automático al minimizar en los tres navegadores. Empieza desactivado e ignora las ventanas ya minimizadas. |
| Alt + I | Pide confirmación antes de cerrar la última ventana apartada con todas sus pestañas. Si el navegador solicita otra confirmación, la ventana puede reaparecer. |
| Alt + O | Recupera todas las ventanas y sale de VR. Si alguna no responde, mantiene VR abierto para que puedas reintentar. |

El icono azul de VR aparece junto al reloj, a veces dentro del menú de iconos adicionales. Haz clic derecho para ver los controles o doble clic para recuperar todas las ventanas. Evita finalizar el proceso a la fuerza mientras haya ventanas apartadas.

Los atajos son globales mientras VR está abierto. No figuran como combinaciones predeterminadas en las listas para Windows de [Chrome](https://support.google.com/chrome/answer/157179?hl=es), [Edge](https://support.microsoft.com/es-es/edge/keyboard-shortcuts-in-microsoft-edge) y [Firefox](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-perform-firefox-tasks-quickly). Pueden coincidir con menús locales, extensiones, sitios web u otras aplicaciones. Si Windows rechaza un atajo, el menú lo indica como ocupado.

## Compatibilidad y privacidad

Aplicación x86 con .NET Framework 4.x para Windows 10 y 11 de escritorio. En sistemas de 64 bits se requiere compatibilidad con aplicaciones x86. El archivo no está firmado digitalmente. Las políticas del equipo, el modo S, los permisos de cada aplicación y las versiones del navegador pueden limitar el funcionamiento. Edge clásico no está incluido.

VR permanece visible en la bandeja y en el Administrador de tareas. Los accesos anclados a la barra se conservan. Pueden seguir apareciendo notificaciones, pestañas de Edge y otras ventanas del mismo navegador. El audio puede continuar. VR no borra el historial ni los registros del equipo. No requiere conexión a Internet una vez descargado y no se inicia automáticamente con Windows.

## Compilar y verificar

Con VR cerrado, en la carpeta del código ejecuta `compilar.cmd` para generar el ejecutable o `compilar.cmd test` para compilar y ejecutar las pruebas. Se usa el compilador C# de .NET Framework incluido en Windows. El icono está en `app.ico`. Para comparar la descarga con el valor publicado, ejecuta `certutil -hashfile VR.exe SHA256`. Una compilación local puede tener un hash diferente.

Las pruebas crean ventanas temporales del proceso de prueba y simulan la respuesta al diálogo de cierre. Verifican los filtros por navegador, el registro de las seis combinaciones, las etiquetas del menú, el orden de recuperación, la minimización, la cancelación del cierre y la salida normal.

Para una comprobación manual, abre una ventana nueva sin trabajo pendiente. Pulsa Alt + J, revisa la barra de tareas y Alt + Tab, y recupera la ventana con Alt + K. Repite en cada navegador que uses. Activa Alt + U, minimiza la ventana y pulsa Alt + L. Desactiva el modo automático con Alt + U. Prueba Alt + I solo con una ventana en blanco que puedas cerrar.

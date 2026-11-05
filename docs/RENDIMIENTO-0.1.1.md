# Aula Ink 0.1.1 · Nitidez y rendimiento

Pantalla de prueba de 2560 × 1600, 175 % de escala y 240 Hz configurados en Windows. Las dos versiones se arrancaron como ejecutables en un escritorio aislado. La ventana de la barra pasó de 96 DPI (Windows ampliaba la imagen) a 168 DPI nativos. La nueva barra tiene un degradado continuo y 94 % de opacidad. La versión arranca en Escritorio y usa el icono Punta y trazo.

| Medición | 0.1.0 | 0.1.1 |
|---|---:|---:|
| Memoria privada, ejecutable en reposo | 189,7 MiB | 185,7 MiB |
| Memoria residente, ejecutable en reposo | 209,0 MiB | 215,4 MiB |
| CPU total del equipo, ejecutable en reposo (3 s) | 0,00 % | 0,03 % |
| Tiempo mediano por cuadro de prueba al mismo tamaño de lienzo | 2,47 ms | 0,25 ms |
| Percentil 95 de tiempo por cuadro | 3,19 ms | 0,43 ms |
| Objetos GDI adicionales tras 6 reaperturas | 289 | 9 |

El temporizador anterior de 20 ms despertó unas 32 veces por segundo en reposo. El lápiz en la barra moderna ahora solicita cuadros al recibir paquetes de entrada y limita la frecuencia según el refresco detectado, con un máximo de 120 Hz. Windows aceptó las 140 actualizaciones parciales. Una secuencia sintética de 240,5 muestras por segundo produjo 118,2 envíos por segundo en la ruta de renderizado de lápiz. La cifra mide envíos de la app en un escritorio de prueba. El monitor conserva sus 240 Hz y la prueba no mide latencia de extremo a extremo ni cuadros visibles con una tableta física.

La prueba STA comprueba el inicio en Escritorio, los cambios de superficie, la captura PNG, la serialización de paquetes de presión sintéticos, las dos orientaciones, el modo Cursor, Configuración y el atajo. Claude Opus revisó el parche desde OpenCode.


Referencias técnicas de Microsoft para [DPI nativos en WinForms](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/high-dpi-support-in-windows-forms) y [actualizaciones parciales de ventanas por capas](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-updatelayeredwindowinfo).

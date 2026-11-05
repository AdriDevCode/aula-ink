# Aula Ink · Guía de mantenimiento y traspaso

Aula Ink es una pizarra portable de **AdriDev** para clases. En Escritorio anota encima de PowerPoint, un PDF o el navegador. En Oscura y Blanca abre una pizarra con tinta adaptada al fondo. Está escrita en C# con WinForms y .NET Framework 4.8 para Windows x64. Usa el motor Microsoft.Ink heredado de ppInk.

## Punto de partida

- **Entrega local 0.1.3 del 5 de noviembre de 2026.** Ejecutable en `release/AulaInk-0.1.3-x64/AulaInk.exe` y ZIP en `release/AulaInk-0.1.3-x64.zip`. Si faltan en otro equipo, genera ambos con el script de compilación.
- **Rama `aula-ink`.** La entrega incluye los cambios de `30fdd73` y `7f6bbee`. `origin` corresponde a ppInk. Aula Ink conserva la [licencia MIT](license.txt) y los créditos de ppInk y gInk. Los cambios propios llevan el crédito de AdriDev.
- **Uso en clase.** La [guía portable](ABRIR-AULA-INK.txt) se incluye en el ZIP. El [README](readme.md) es el índice público del repositorio.
- **Entradas para agentes.** Codex y OpenCode tienen [AGENTS.md](AGENTS.md). Claude Code accede a las mismas instrucciones mediante [CLAUDE.md](CLAUDE.md). Desde otro agente, abre la raíz de Aula Ink y lee esta guía. [Reglas de OpenCode](https://opencode.ai/docs/rules/) · [Importaciones en Claude Code](https://code.claude.com/docs/en/memory#share-one-file-with-other-coding-tools)

## Compilar y validar en Windows

Instala Visual Studio o Visual Studio Build Tools con MSBuild para C# de escritorio. El script usa `vswhere` para localizarlo. Las referencias de .NET Framework 4.8 pueden venir del targeting pack instalado o del paquete NuGet que el script descarga y guarda en `build/`. Si ya tienes las referencias en otro lugar, pasa `-FrameworkRoot` con la carpeta que contiene `.NETFramework\v4.8`.

Ejecuta desde la raíz de Aula Ink en PowerShell. Si ya usas una copia de esta versión para tus clases, compila en un checkout separado o respalda su configuración antes de regenerar la entrega.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-AulaInk.ps1
$exe = (Resolve-Path -LiteralPath '.\release\AulaInk-0.1.3-x64\AulaInk.exe').Path
powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File .\tests\Smoke-AulaInk.ps1 -Executable $exe
powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File .\tests\Measure-AulaInk.ps1 -Executable $exe -RequireNative
```

- **Compilación.** [Build-AulaInk.ps1](Build-AulaInk.ps1) llama a MSBuild en Release x64, omite los eventos de compilación de ppInk y empaqueta los recursos de `ppInk/`, las DLL, los INI, `lang/`, la guía y la licencia. La versión visible se actualiza en ese script, en [AssemblyInfo.cs](src/Properties/AssemblyInfo.cs) y en la [guía portable](ABRIR-AULA-INK.txt).
- **Prueba funcional.** [Smoke-AulaInk.ps1](tests/Smoke-AulaInk.ps1) carga el ensamblado en STA y usa ventanas reales con acciones automatizadas y trazos sintéticos. Verifica arranque en Escritorio, tinta negra, las dos orientaciones, paleta, paso de clics, atajo, pizarra, deshacer/rehacer, figuras, captura PNG y reapertura. `-VisualOutput` guarda imágenes de ambas barras si se le pasa una ruta PNG con una carpeta existente.
- **Rendimiento.** [Measure-AulaInk.ps1](tests/Measure-AulaInk.ps1) mide tiempos y envíos parciales con muestras sintéticas de lápiz. `-RequireNative` exige que Windows acepte las actualizaciones parciales de la prueba. Registra también DPI, CPU, memoria y objetos GDI.
- **Comprobación de una entrega.** Extrae el ZIP completo en una carpeta nueva y vuelve a pasar la prueba funcional apuntando al ejecutable extraído. Para probar el arranque real, cierra otras instancias y abre ese ejecutable. Comprueba el idioma, las imágenes y que la barra aparezca abajo a la derecha en Escritorio. Prueba los cambios de pizarra con trazos existentes y exporta una captura.

## Mapa del código

| Archivo | Qué mantiene |
| --- | --- |
| [Program.cs](src/Program.cs) y [Root.cs](src/Root.cs) | Arranque, rutas de recursos y configuración, ciclo de vida, icono de bandeja, atajos y estado de la aplicación. |
| [ClassroomToolbar.cs](src/ClassroomToolbar.cs) y [ClassroomButton.cs](src/ClassroomButton.cs) | Barra moderna, modos, colores, menús, orientación, arrastre, plegado, iconos y accesibilidad de controles. |
| [FormCollection.Classroom.cs](src/FormCollection.Classroom.cs) y [ClassroomPalette.cs](src/ClassroomPalette.cs) | Acciones de la barra, paso de clics, selección de modo y variantes de tinta. |
| [FormCollection.cs](src/FormCollection.cs) | Eventos de Microsoft.Ink, entrada, figuras confirmadas, medición y operaciones sobre trazos. |
| [FormDisplay.cs](src/FormDisplay.cs) y [FormDisplay.LiveInk.cs](src/FormDisplay.LiveInk.cs) | Fondo y trazos, captura, vista previa rápida, redibujado de regiones y respaldo de cuadro completo. |
| [ppInk.exe.manifest](src/ppInk.exe.manifest), [AulaInk.ico](src/AulaInk.ico) y [AulaInk.svg](src/AulaInk.svg) | DPI por monitor y recursos del icono de la aplicación. |
| [ppInk/](ppInk/) | Recursos de ejecución, traducciones, INI y dependencias de la base heredada. El nombre de la carpeta se conserva para las referencias del proyecto. |

## Pistas para reproducir fallos

- **`lang/es.txt` o ClipArt.** Comprueba primero el contenido del ZIP y qué ejecutable se abrió. Los idiomas y las DLL deben acompañar al ejecutable. Revisa después el perfil activo y las rutas de imágenes que contiene. Un INI reutilizado puede apuntar a una carpeta temporal que ya desapareció.
- **Perfil de prueba.** El arranque usa la carpeta del ejecutable si es escribible. Si necesita una alternativa, usa `%APPDATA%\AulaInk`. El argumento `-c` acepta una carpeta explícita para separar las pruebas de la configuración de clase.
- **«Largo: … Pixel».** La medición durante el trazo requiere `Measures_Enabled` y `Measure_While_Drawing`. El paquete deja `Measure_While_Drawing = False`. Una copia con un perfil anterior puede conservar el valor activado. La medición de selección sigue disponible cuando está habilitada.
- **Figuras con retraso o restos.** Revisa `IC_MouseMove`, la geometría compartida de la vista previa y la unión de las regiones anterior y nueva. Prueba al invertir el sentido del arrastre y con el botón derecho en elipse y rectángulo. La ruta rápida actualiza hasta 120 Hz según el refresco detectado. Si se agrupa el último movimiento, el temporizador puede presentar la última vista previa.
- **Trazos desplazados al exportar.** `CreateInkBitmap` ajusta el DPI de los mapas de bits usados para renderizar tinta al DPI del lienzo. Mantén la prueba que comprueba que los extremos exportados coinciden con las coordenadas de dibujo. El manifiesto `PerMonitorV2` y esta conversión resuelven partes distintas del flujo.

## Evidencia de la entrega y pruebas pendientes

- **0.1.3.** Pasó la prueba funcional con línea, rectángulo, elipse y flecha, antialiasing, medición desactivada y coordenadas de captura comprobadas a 168 DPI (175 %). Opus editó las rutas de medición y vista previa desde Claude Code y revisó el código final. El ZIP local contiene 74 archivos y ocupa aproximadamente 5 MiB.
- **Medición en 0.1.3.** Con una pantalla configurada a 240 Hz, la prueba obtuvo unas 119 actualizaciones de lápiz por segundo con 240 muestras sintéticas por segundo. Es una medición de envíos de la aplicación. La [comparativa de 0.1.1](docs/RENDIMIENTO-0.1.1.md) es histórica.
- **Verificación del traspaso.** Una copia limpia exportada de Git compiló con el comando documentado y pasó los dos scripts. El ensayo de rendimiento registró 140 actualizaciones parciales aceptadas de 140.
- **Por validar en equipo físico.** Presión y botones de un lápiz digital con su controlador, latencia de extremo a extremo y cuadros visibles. Repite también la prueba de arrastre de figuras con ratón real y cambios entre monitores de distinta escala si trabajas en renderizado o DPI.
- **Historial de diseño.** La [especificación inicial](docs/superpowers/specs/2026-11-05-aula-ink-design.md) y el [plan inicial](docs/superpowers/plans/2026-11-05-aula-ink.md) explican el contexto original. Para el comportamiento actual, consulta el código y las pruebas.

Al cerrar una modificación, deja en el traspaso la versión, los cambios relevantes, los comandos que ejecutaste y lo que quedó por verificar.

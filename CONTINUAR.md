# Aula Ink · Guía de mantenimiento y traspaso

Aula Ink es una pizarra portable de **AdriDev** para clases. En Escritorio anota encima de PowerPoint, un PDF o el navegador. En Oscura y Blanca abre una pizarra con tinta adaptada al fondo. Está escrita en C# con WinForms y .NET Framework 4.8 para Windows x64. Usa el motor Microsoft.Ink heredado de ppInk.

## Punto de partida

- **Entrega local 0.2.0 del 5 de noviembre de 2026.** Ejecutable en `release/AulaInk-0.2.0-x64/AulaInk.exe` y ZIP en `release/AulaInk-0.2.0-x64.zip`. El acceso directo «Aula Ink» del escritorio del autor apunta a ese ejecutable. Si faltan en otro equipo, genera ambos con el script de compilación.
- **Rama `aula-ink`.** Las entregas 0.1.4 (borrador nuevo, Borrar todo, barra animada y arreglos de herramientas) y 0.1.5 (arranque en Cursor, color sin retraso, suavizado del ratón) van sobre los cambios de `30fdd73` y `7f6bbee`. Publicada en GitHub como fork de ppInk: `origin` es https://github.com/AdriDevCode/aula-ink (rama principal `aula-ink`, descargas en Releases) y `upstream` es ppInk. Los commits llevan el correo anónimo de GitHub (`80431933+AdriDevCode@users.noreply.github.com`). Aula Ink conserva la [licencia MIT](license.txt) y los créditos de ppInk y gInk. Los cambios propios llevan el crédito de AdriDev.
- **Uso en clase.** La [guía portable](ABRIR-AULA-INK.txt) se incluye en el ZIP. El [README](readme.md) es el índice público del repositorio.
- **Entradas para agentes.** Codex y OpenCode tienen [AGENTS.md](AGENTS.md). Claude Code accede a las mismas instrucciones mediante [CLAUDE.md](CLAUDE.md). Desde otro agente, abre la raíz de Aula Ink y lee esta guía. [Reglas de OpenCode](https://opencode.ai/docs/rules/) · [Importaciones en Claude Code](https://code.claude.com/docs/en/memory#share-one-file-with-other-coding-tools)

## Compilar y validar en Windows

Instala Visual Studio o Visual Studio Build Tools con MSBuild para C# de escritorio. El script usa `vswhere` para localizarlo. Las referencias de .NET Framework 4.8 pueden venir del targeting pack instalado o del paquete NuGet que el script descarga y guarda en `build/`. Si ya tienes las referencias en otro lugar, pasa `-FrameworkRoot` con la carpeta que contiene `.NETFramework\v4.8`.

Ejecuta desde la raíz de Aula Ink en PowerShell. Si ya usas una copia de esta versión para tus clases, compila en un checkout separado o respalda su configuración antes de regenerar la entrega.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-AulaInk.ps1
$exe = (Resolve-Path -LiteralPath '.\release\AulaInk-0.2.0-x64\AulaInk.exe').Path
powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File .\tests\Smoke-AulaInk.ps1 -Executable $exe
powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File .\tests\Classroom-AulaInk.ps1 -Executable $exe
powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File .\tests\Measure-AulaInk.ps1 -Executable $exe -RequireNative
# Con ratón real (no tocar el ratón ~15 s):
powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File .\tests\Input-AulaInk.ps1 -Executable $exe
```

- **Compilación.** [Build-AulaInk.ps1](Build-AulaInk.ps1) llama a MSBuild en Release x64, omite los eventos de compilación de ppInk y empaqueta los recursos de `ppInk/`, las DLL, los INI, `lang/`, la guía y la licencia. La versión visible se actualiza en ese script, en [AssemblyInfo.cs](src/Properties/AssemblyInfo.cs) y en la [guía portable](ABRIR-AULA-INK.txt).
- **Prueba funcional.** [Smoke-AulaInk.ps1](tests/Smoke-AulaInk.ps1) carga el ensamblado en STA y usa ventanas reales con acciones automatizadas y trazos sintéticos. Verifica arranque en Escritorio, tinta negra, las dos orientaciones, paleta, paso de clics, atajo, pizarra, deshacer/rehacer, figuras, captura PNG y reapertura. `-VisualOutput` guarda imágenes de ambas barras si se le pasa una ruta PNG con una carpeta existente.
- **Prueba del aula.** [Classroom-AulaInk.ps1](tests/Classroom-AulaInk.ps1) llama directamente a los métodos. Cubre el borrador parcial y el de trazo completo, un barrido rápido entre dos muestras, el deshacer del borrador, Borrar todo con deshacer y rehacer, el aviso, el diálogo de texto visible, que un segundo clic no cambie la herramienta, que el color conserve la forma, la ida y vuelta de Cursor y el historial por página.
- **Imágenes del README.** [Demo-AulaInk.ps1](tests/Demo-AulaInk.ps1) `-Executable $exe -OutputFolder <carpeta>` escribe «Hola», un sol y un recuadro con el ratón real en la pizarra blanca, pasa a la oscura y graba la pantalla (unos 30 s; no tocar el ratón). Empieza en la pizarra blanca, así que el escritorio nunca sale en los cuadros. Con esos cuadros se hicieron `docs/imagenes/demo.gif`, las dos capturas de pizarra y la de la barra; la portada es una ilustración con IA y el logo sale de `src/AulaInk.svg`.
- **Rendimiento.** [Measure-AulaInk.ps1](tests/Measure-AulaInk.ps1) mide tiempos y envíos parciales con muestras sintéticas de lápiz. `-RequireNative` exige que Windows acepte las actualizaciones parciales de la prueba. Registra también DPI, CPU, memoria y objetos GDI.
- **Comprobación de una entrega.** Extrae el ZIP completo en una carpeta nueva y vuelve a pasar la prueba funcional apuntando al ejecutable extraído. Para probar el arranque real, cierra otras instancias y abre ese ejecutable. Comprueba el idioma, las imágenes y que la barra aparezca abajo a la derecha en Escritorio. Prueba los cambios de pizarra con trazos existentes y exporta una captura.

## Mapa del código

| Archivo | Qué mantiene |
| --- | --- |
| [Program.cs](src/Program.cs) y [Root.cs](src/Root.cs) | Arranque, rutas de recursos y configuración, ciclo de vida, icono de bandeja, atajos y estado de la aplicación. |
| [ClassroomToolbar.cs](src/ClassroomToolbar.cs) y [ClassroomButton.cs](src/ClassroomButton.cs) | Barra moderna, modos, colores, menús con iconos, orientación, arrastre, plegado, iconos, animaciones de los botones y accesibilidad de controles. `BlocksHotkeys` evita que Esc o los dígitos escritos en un menú o diálogo de la barra actúen como atajos de la pizarra. |
| [ClassroomToast.cs](src/ClassroomToast.cs) | Avisos junto a la barra (página borrada con su botón Deshacer, página actual, borrador listo). No toman el foco y respetan la opción de Windows de reducir animaciones. |
| [FormCollection.Classroom.cs](src/FormCollection.Classroom.cs) y [ClassroomPalette.cs](src/ClassroomPalette.cs) | Acciones de la barra, paso de clics, selección de modo, variantes de tinta, Borrar todo, páginas con historial propio y autoguardado al salir. |
| [FormCollection.Eraser.cs](src/FormCollection.Eraser.cs) | Borrador redondo propio. Recorre todo el arrastre y corta la tinta libre como una goma; con «Trazo completo» quita el objeto entero. Texto, imágenes, flechas y formas rellenas siempre se borran completos. Incluye el cursor de doble anillo, creado con `CreateIconIndirect`. |
| [FormCollection.cs](src/FormCollection.cs) | Eventos de Microsoft.Ink, entrada, figuras confirmadas, medición y operaciones sobre trazos. |
| [FormDisplay.cs](src/FormDisplay.cs) y [FormDisplay.LiveInk.cs](src/FormDisplay.LiveInk.cs) | Fondo y trazos, captura, vista previa rápida, redibujado de regiones y respaldo de cuadro completo. |
| [ppInk.exe.manifest](src/ppInk.exe.manifest), [AulaInk.ico](src/AulaInk.ico) y [AulaInk.svg](src/AulaInk.svg) | DPI por monitor y recursos del icono de la aplicación. |
| [ppInk/](ppInk/) | Recursos de ejecución, traducciones, INI y dependencias de la base heredada. El nombre de la carpeta se conserva para las referencias del proyecto. |

## Pistas para reproducir fallos

- **`lang/es.txt` o ClipArt.** Comprueba primero el contenido del ZIP y qué ejecutable se abrió. Los idiomas y las DLL deben acompañar al ejecutable. Revisa después el perfil activo y las rutas de imágenes que contiene. Un INI reutilizado puede apuntar a una carpeta temporal que ya desapareció.
- **Perfil de prueba.** El arranque usa la carpeta del ejecutable si es escribible. Si necesita una alternativa, usa `%APPDATA%\AulaInk`. El argumento `-c` acepta una carpeta explícita para separar las pruebas de la configuración de clase.
- **«Largo: … Pixel».** La medición durante el trazo requiere `Measures_Enabled` y `Measure_While_Drawing`. El paquete deja `Measure_While_Drawing = False`. Una copia con un perfil anterior puede conservar el valor activado. La medición de selección sigue disponible cuando está habilitada.
- **Figuras con retraso o restos.** Revisa `IC_MouseMove`, la geometría compartida de la vista previa y la unión de las regiones anterior y nueva. Prueba al invertir el sentido del arrastre y con el botón derecho en elipse y rectángulo. La ruta rápida actualiza hasta 120 Hz según el refresco detectado. Si se agrupa el último movimiento, el temporizador puede presentar la última vista previa.
- **Borrador.** El overlay sigue en modo Ink mientras se borra. `IC_CursorDown` marca el trazo recogido con `ISHIDDEN` e `ISDELETION` y empieza el gesto. `IC_MouseMove` borra a lo largo del segmento entre dos posiciones. `IC_Stroke` elimina ese trazo y guarda un paso de deshacer solo si algo cambió. `SaveUndoStrokes` ignora los trazos `ISDELETION`. Ya no se usa el modo Delete de Microsoft.Ink, que solo borraba el punto exacto bajo el cursor. El cursor usa solo píxeles opacos, porque un cursor con transparencia parcial se veía como un disco oscuro.
- **Herramienta que «vuelve sola» tras Cursor.** ppInk guarda `SavedTool` al entrar en Cursor, y `tiSlide_Tick` la restablece. Las acciones de la barra la limpian; si aparece otra entrada al modo Cursor, haz lo mismo.
- **Texto invisible.** `TextDialog_Opacity = 0.0;` dejaba el diálogo con opacidad 0, porque la prueba estaba invertida. Ahora se interpreta bien, el INI trae 1.0 y la barra de Aula Ink siempre muestra el diálogo: Enter inserta y Mayús + Enter añade una línea.
- **Trazos desplazados al exportar.** `CreateInkBitmap` ajusta el DPI de los mapas de bits usados para renderizar tinta al DPI del lienzo. Mantén la prueba que comprueba que los extremos exportados coinciden con las coordenadas de dibujo. El manifiesto `PerMonitorV2` y esta conversión resuelven partes distintas del flujo.

## Evidencia de la entrega y pruebas pendientes

- **0.2.0.** Atajos, texto moderno y modernización de lo que quedaba:
  - **Atajos** ([ClassroomShortcuts.cs](src/ClassroomShortcuts.cs)).
    - **Esc** deja la herramienta y vuelve al Cursor (`ClassroomEscape`). Antes cierra lupa o zoom, o termina el ajuste del Foco. Nunca cierra la pizarra: `RetreatAndExit` ya no se llama con Esc en la barra de Aula Ink.
    - **Teclas sueltas.** Se leen en `tiSlide` mientras la pizarra tiene el teclado: L, R, B, T, Mayús + letra para las formas, 1–5, C, +/−, E/O/W, Ctrl + Z/Y, Supr, Ctrl + Supr, Ctrl + ←/→, Ctrl + S/O, K, F, M, Z, S, H, I, F1… El bloque de atajos de ppInk ya no corre con la barra de Aula Ink: llamaba a sus herramientas sin la tinta del aula.
    - **Globales** (`RegisterHotKey`, ids 10–12): Ctrl + Alt + C, L y F, además del ya existente Ctrl + Alt + G. Se eligieron letras que no escriben nada con AltGr en teclados en español.
    - **Dónde se ven.** En los tooltips, a la derecha de cada entrada de menú (`Sc`) y en la hoja F1 ([ClassroomShortcutSheet.cs](src/ClassroomShortcutSheet.cs)).
  - **Texto.**
    - El cursor gigante era la imagen `cursorarrow` de ppInk escalada. Ahora se usan la I del sistema para Texto y la cruz del sistema para formas y edición: respetan el esquema de punteros.
    - Editor nuevo ([ClassroomTextEditor.cs](src/ClassroomTextEditor.cs)) con vista previa en la pizarra: tamaño, N, K, 5 colores, fondo (ninguno, claro, oscuro), recuadro y Eliminar al editar.
    - Por defecto usa Segoe UI Semibold sin recuadro, y recuerda la última elección. `FormInput` queda solo para la barra original.
  - **Selector de color.** La paleta de 24 colores, los recientes y «Más colores…» van en un menú ([ClassroomColorGrid.cs](src/ClassroomColorGrid.cs)).
  - **Editar trazo.** Al hacer clic en un trazo o sobre una selección se abre junto al trazo un editor con color, grosor y eliminar, en lugar del `PenModifyDlg` de ppInk.
  - **Captura de región** (`DrawClassroomSnapping`). El fondo se oscurece. La zona elegida lleva borde de acento, esquinas marcadas y su tamaño; antes de arrastrar aparece una indicación.
  - **Diálogos heredados.** [ClassroomTheme.cs](src/ClassroomTheme.cs) aplica el tema oscuro a Imágenes y sellos y el claro a Configuración: Segoe UI, botones planos y barra de título oscura. No cambia el diseño ni el comportamiento de esos diálogos.
  - **Mover en la fila principal** (pedido del autor). Botón con menú: el primer clic activa Mover un trazo y el segundo abre mover varios con lazo, copiar y desplazar la página. Atajo V. La barra pasa de unos 510 a 546 px lógicos; la prueba Smoke admite hasta 560.
  - **Prueba con ratón y teclado reales.** `Input-AulaInk.ps1` cubre ahora Mover, Esc, Ctrl + Alt + F/L, B, L, Mayús + R, 2, R y Texto: cursor I, editor, «hola» + Enter y fuente moderna.
- **0.1.10.** Lupa nueva ([ClassroomLens.cs](src/ClassroomLens.cs)):
  - **Qué pasaba.** La lupa de ppInk (`ZoomForm`, con dos `PictureBox` dentro de un `GroupBox`) se veía como un cuadro blanco con una tira de imagen a 175 %. Además era una ventana normal que activaba su ventana y le quitaba el foco a la pizarra.
  - **Lupa nueva.** Es una ventana redonda en capas con alfa por píxel. Es transparente a los clics y no se activa: los clics pasan a la pizarra o a PowerPoint.
    - Va al lado del puntero y cambia de lado cerca de los bordes. Marca el punto con una cruz y muestra el aumento.
    - Ctrl + rueda cambia el aumento de ×1,5 a ×6. Se refresca a unos 60 Hz al moverse y unas 8 veces por segundo en reposo.
  - **Sin exclusión de capturas.** Se probó `SetWindowDisplayAffinity` y se quitó: la lupa debe verse al compartir pantalla. Con un desplazamiento de 0,72 × diámetro nunca toca la zona que amplía en todo el rango de aumento.
  - **Integración.** Esc, «Salir del zoom» y `StopAllZooms` la cierran. `ZoomForm` solo se usa con la barra original.
- **0.1.9.** Foco y herramientas avanzadas:
  - **Foco** ([FormCollection.Focus.cs](src/FormCollection.Focus.cs), Más > Foco). Se dibuja un rectángulo o un círculo y todo lo demás se tapa. Se mueve arrastrando por dentro y se redimensiona desde bordes y esquinas (asas de 12 px).
    - Sigue visible al dibujar y en Cursor, que deja pasar los clics a PowerPoint. Esc lo quita antes que cerrar la pizarra.
    - Lo pinta `FormDisplay` sobre la tinta: en cada cuadro completo (`UpdateFormDisplay`) y dentro del rectángulo sucio de las vistas en vivo.
    - Mientras se ajusta, el overlay recoge un trazo oculto (`ISDELETION`), como el borrador. El inicio y el final salen de los paquetes del propio trazo (`StrokePixel`), así un arrastre rápido no pierde el primer tramo. El borrador usa ahora el mismo recorrido exacto (`EraseStrokePath`).
  - **Herramientas avanzadas rehechas.**
    - El lazo pasa solo a «mover selección» (`FinishClassroomLasso`).
    - «Mover / Copiar un trazo» limpia una selección vieja y conserva la tinta del aula (`UseClassroomEditTool`).
    - «Desplazar toda la página» y «Cambiar color o grosor».
    - Lupa y «Ampliar una zona» van separadas. Esc o «Salir del zoom» devuelve la vista y los trazos.
    - Imágenes y sellos se abre centrado: antes se colocaba junto a la barra original oculta.
    - Grabación solo aparece si `Video_Record_Mode` no es `NoVideo`.
  - **Foco del teclado.** El primer aviso usaba `Form.Show` y activaba su ventana: ahora se muestra con `SW_SHOWNOACTIVATE`. Los botones de la barra no son seleccionables (con `PerformClick` propio para las pruebas). Al cerrarse un menú, y en el refresco de 80 ms, la entrada vuelve a la pizarra.
  - **Prueba con ratón real.** `Input-AulaInk.ps1` cubre todo lo anterior.
- **0.1.8.** Los botones con menú (Más, Ayuda, Formas, Grosor y Borrador activo) ahora funcionan como interruptor.
  - **Qué pasaba.** El segundo clic cerraba el menú porque era un clic fuera de él (`AppClicked`), y el `Click` del mismo botón lo volvía a abrir.
  - **Cambio.** `OpenMenu` recuerda durante 500 ms qué botón cerró el menú y no lo reabre. Si el menú del mismo botón sigue visible, lo cierra.
  - **Prueba.** [Input-AulaInk.ps1](tests/Input-AulaInk.ps1) lo comprueba con ratón real: falla con 0.1.7 y pasa con 0.1.8.
- **0.1.7.** Arreglo del puntero del lápiz en la pizarra oscura:
  - **Qué pasaba.** El puntero se veía como un punto negro sobre la pizarra oscura. Al cambiar de fondo cambiaba la tinta, pero el puntero no se rehacía.
  - **Cambios.** `SetClassroomSurface` llama ahora a `RefreshClassroomCursor`. `SetPenTipCursor` crea el puntero con `CreateIconIndirect`, el mismo método de `SetOwnedCursor` que usa el borrador, solo con píxeles opacos. El punto lleva un anillo fino de brillo contrario: claro sobre tinta oscura, oscuro sobre tinta clara.
  - **Prueba.** La prueba del aula dibuja el puntero sobre el fondo oscuro y exige un píxel claro. Falla con 0.1.5 (píxel más claro: 30) y pasa con 0.1.7.
- **0.1.6.** «Delay» al cambiar de herramienta:
  - **Causa principal.** La barra tomaba el foco al hacer clic. Con un clic real y cero espera, el primer arrastre en la pizarra tras Rojo o Borrador se perdía entero, incluso esperando 200 ms. Ese primer clic solo devolvía el foco a la pizarra. La barra lleva ahora `WS_EX_NOACTIVATE` y responde `MA_NOACTIVATE`. `HandInputToBoard` reactiva la pizarra tras cada acción si no hay Cursor, así PowerPoint también conserva el teclado.
  - **Costo de cada cambio.** `recomputePensSet` reconstruía los 10 iconos ocultos de la barra de ppInk y pedía un redibujo completo: 20–30 ms más unos 12 ms en cada cambio. Ahora se aplaza hasta abrir esa barra (`LegacyPensStale`). `SelectTool` y `SelectPen(-1)` solo redibujan si había una selección visible. Medido a 2560 × 1600, cambiar de herramienta tarda entre 4 y 10 ms, sin redibujo.
  - **Prueba nueva con ratón real.** [Input-AulaInk.ps1](tests/Input-AulaInk.ps1) mueve el ratón durante unos 15 s. Comprueba que el primer arrastre tras Lápiz, un color, Borrador, Formas > Rectángulo, Resaltar y Deshacer ya dibuja o borra, que los menús se cierran y que la barra nunca toma el foco. No toques el ratón mientras corre.
- **0.1.5.** Cambios pedidos por el autor:
  - **Arranque en Cursor.** `Root.StartInPointer`; al volver de Configuración o de una captura en modo ventana se conserva el estado (`resumeClassroomState`). Con Cursor activo no se llama a `SetForegroundWindow`, así PowerPoint conserva el teclado.
  - **Color sin retraso.** Si ya se escribe con el mismo lápiz, `ApplyClassroomPen` solo cambia la tinta: no pasa por `SelectPen`/`SelectTool` ni pide un redibujo completo. Medido a 2560 × 1600: de unos 28 ms más un redibujo de unos 13 ms a 1–2 ms y ningún redibujo.
  - **Suavizado del ratón** ([FormCollection.Smoothing.cs](src/FormCollection.Smoothing.cs)). Solo actúa en trazos a mano con ratón o dedo; el lápiz digital y las formas no se tocan. Promedia por longitud de arco en dos pasadas, fija los extremos y no cruza esquinas de más de 60° medidas en dos radios. La vista en vivo dibuja la misma versión suavizada (`PreviewStroke`), así el trazo no salta al soltar. Niveles en el menú del grosor (radios de 5, 8 y 12 px; Normal por defecto). Con ratón real inyectado, el temblor medio bajó de 1,25 px a 0,52 (Normal) y 0,41 (Fuerte), y las esquinas de un rectángulo y de una «W» de 24 px quedaron a 0 px.
  - **Sin guardar.** El nivel de suavizado y el tamaño del borrador duran mientras Aula Ink está abierto; no se guardan en el INI.
- **0.1.4.** Cambios:
  - **Borrador nuevo.** Círculo visible, barrido continuo, goma parcial o trazo completo y cuatro tamaños. Cada pasada es un paso de deshacer.
  - **Barra.** Lleva papelera «Borrar todo» con un aviso que permite deshacer, Rehacer al lado de Deshacer, separadores y chevrones en los botones con opciones. Los menús tienen iconos y las animaciones son suaves (hover, selección, pulsación y plegado).
  - **Arreglos de la auditoría.** Ya no vuelve sola la herramienta tras Cursor. El color conserva la forma o el texto activos. Un segundo clic no cambia la alineación del texto ni la punta de la flecha. Cada página tiene su propio historial, de 30 pasos. La captura conserva color, grosor y resaltador. Esc o los dígitos en menús y diálogos ya no cierran ni cambian la pizarra. «Salir» autoguarda. La numeración se recalcula al deshacer. Un fallo al guardar una página ya no la vacía.
  - **Verificación.** Pasaron Smoke, Classroom y Measure (140 de 140 envíos parciales, unos 119 Hz a 240 muestras/s, 2 objetos GDI tras seis reinicios), también desde el ZIP extraído (74 archivos, unos 5 MiB). Con ratón real inyectado por `SendInput`, un trazo de lápiz se partió en dos al pasar el borrador, sin trazos ocultos residuales. Un toque en modo completo quitó una pieza y el lápiz volvió a dibujar. Esto no sustituye la prueba con lápiz físico.
- **0.1.3.** Pasó la prueba funcional con línea, rectángulo, elipse y flecha, antialiasing, medición desactivada y coordenadas de captura comprobadas a 168 DPI (175 %). Opus editó las rutas de medición y vista previa desde Claude Code y revisó el código final. El ZIP local contiene 74 archivos y ocupa aproximadamente 5 MiB.
- **Medición en 0.1.3.** Con una pantalla configurada a 240 Hz, la prueba obtuvo unas 119 actualizaciones de lápiz por segundo con 240 muestras sintéticas por segundo. Es una medición de envíos de la aplicación. La [comparativa de 0.1.1](docs/RENDIMIENTO-0.1.1.md) es histórica.
- **Verificación del traspaso.** Una copia limpia exportada de Git compiló con el comando documentado y pasó los dos scripts. El ensayo de rendimiento registró 140 actualizaciones parciales aceptadas de 140.
- **Por validar en equipo físico.**
  - El borrador con el extremo goma de un lápiz real y con la pantalla táctil, y el aspecto del cursor de anillo en cada monitor.
  - La presión y los botones de un lápiz digital con su controlador, la latencia de extremo a extremo y los cuadros visibles.
  - Queda pendiente de la auditoría: `SelectTool` aún recarga del disco unas 11 imágenes de la barra original de ppInk en cada cambio de herramienta (unos 6 ms).
  - Si trabajas en renderizado o DPI, repite la prueba de arrastre de figuras con ratón real y los cambios entre monitores de distinta escala.
- **Historial de diseño.** La [especificación inicial](docs/superpowers/specs/2026-11-05-aula-ink-design.md) y el [plan inicial](docs/superpowers/plans/2026-11-05-aula-ink.md) explican el contexto original. Para el comportamiento actual, consulta el código y las pruebas.

Al cerrar una modificación, deja en el traspaso la versión, los cambios relevantes, los comandos que ejecutaste y lo que quedó por verificar.

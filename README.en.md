<p align="center"><img src="docs/imagenes/portada.en.jpg" alt="Aula Ink: write and draw on top of any program or on a dark or white board"></p>

<p align="center"><b>English</b> · <a href="readme.md">Español</a></p>

# <img src="docs/imagenes/logo.png" alt="" width="40" align="top"> Aula Ink

Portable whiteboard for 64-bit Windows, made for teaching by **AdriDev**.

Annotate on top of PowerPoint, a PDF or the browser, or open a dark or white board. It works with a digital pen, a
tablet or a mouse, and it needs no installation.

![Aula Ink in use: «Hola» is written, underlined in red, a sun and a box are drawn, and the same page moves to the dark board](docs/imagenes/demo.gif)

## Download

Get the ZIP from the [latest release](https://github.com/AdriDevCode/aula-ink/releases/latest), extract it and open
`AulaInk.exe`. It needs 64-bit Windows 10 or 11 with .NET Framework 4.8.

The toolbar is in Spanish. Below, each button appears with its Spanish name and what it means.

## What it looks like

| White board | Dark board |
|---|---|
| ![White board with «Hola» in a blue box, underlined in red, and a sun](docs/imagenes/pizarra-blanca.png) | ![The same page on the dark board, with the colors adapted to the background](docs/imagenes/pizarra-oscura.png) |

When you switch boards, the strokes stay and their colors adapt to the background.

![The Aula Ink toolbar: Desktop, Dark, White, the colors, the width, and the Cursor, Pen, Highlight, Eraser, Shapes, Text, Move, Undo and Clear all tools](docs/imagenes/barra.png)

## What it can do

### Three ways to use it

- **Escritorio** (Desktop): write on top of whatever is open: PowerPoint, a PDF, the browser or a video.
- **Oscura** and **Blanca** (dark and white board): a full-screen board. When you switch from one to the other, the
  page stays and the ink colors adapt to the background.
- **Cursor:** the ink stays on screen and your clicks reach the program underneath again, for example to go to the
  next slide. **Lápiz** (Pen) goes back to writing.

### Write and draw

- **Lápiz** (Pen) for freehand. With a digital pen it uses the pressure that Windows Ink provides; with a mouse, an
  adjustable smoothing.
- **Resaltar** (Highlight), with transparent ink, like a highlighter marker.
- **Five colors** one click away, a palette of 24, recent colors and «Más colores…» (More colors) for any shade.
- **Width** adjustable from the toolbar or with the + and − keys.
- **Formas** (Shapes): line, arrow, rectangle, circle or ellipse, polyline and **Numerar** (Number), which places 1, 2,
  3… (or A, B, C…) with each click.
- **Texto** (Text): click and type. Choose size, bold, italic, color, background and border, and see the result on
  the board while you edit.
- **Imágenes y sellos** (Images and stamps), in **Más › Herramientas avanzadas** (More › Advanced tools): place stamps (✓, ✗, faces, stars, thumbs) or images on the page.

### Fix and arrange

- **Borrador** (Eraser) with a circle that erases only what it touches, or the whole stroke when touched.
- **Deshacer** and **Rehacer** (Undo and Redo). **Borrar todo** (Clear all) wipes the page, and Undo brings it back.
- **Mover** (Move): drag a stroke, a text or a shape. It also moves several at once by circling them with a lasso,
  copies a stroke or scrolls the whole page.
- **Change the color or width** of a stroke already drawn, or edit a text, by clicking on it.

### Present

- **Foco** (Spotlight), rectangular or circular: shows only one area and covers the rest. It can be moved and resized,
  and it stays visible while you write or use the Cursor.
- A round **magnifier** (Lupa) that follows the mouse and lets clicks through. Ctrl + wheel changes the zoom.
- **Zoom into an area** (Ampliar una zona) of the screen so it can be seen from the back of the room.

### Pages and files

- **Several pages** in the same session: go to the next one or back to the previous one with Ctrl + → and Ctrl + ←.
- **Guardar trazos** and **Abrir trazos** (Save and Open strokes), in the **Más** (More) menu, to continue another day.
- **Capturar una región** (Capture a region): drag over an area and the image is copied, ready to paste, and saved in
  `Pictures\Aula Ink`.

### The toolbar

- It starts at the bottom right. Drag it by its dotted handle; it can be **horizontal or vertical**.
- The **−** button folds it, and **Ctrl + Alt + G** hides or shows it.
- Every button shows its shortcut. **F1** lists them all.
- **Configuración** (Settings, Ctrl + ,) and the original ppInk toolbar are still available in the **Más** (More) menu.

## Keyboard shortcuts

From any program, even when Aula Ink does not have the focus:

| Shortcut | What it does |
|---|---|
| Ctrl + Alt + L | Pen: write again |
| Ctrl + Alt + C | Cursor ⇄ keep writing |
| Ctrl + Alt + F | Turn the Spotlight on or off |
| Ctrl + Alt + G | Show or hide the toolbar |

While you use a tool:

| Keys | What it does |
|---|---|
| Esc | Leaves the tool and returns to the Cursor. It never closes the board or erases anything |
| L · R · B · T · V | Pen · Highlight · Eraser · Text · Move |
| Shift + L · A · R · C · P · N | Line · Arrow · Rectangle · Circle · Polyline · Number |
| 1 to 5 · C · + and − | Palette colors · another color · width |
| E · O · W | Desktop · Dark board · White board |
| Ctrl + Z · Ctrl + Y | Undo · Redo |
| Delete · Ctrl + Delete | Erase the selection · erase the whole page |
| Ctrl + → · Ctrl + ← | Next page · previous page |
| Ctrl + S · Ctrl + O · K | Save strokes · Open strokes · Capture a region |
| F · Shift + F | Spotlight · circular Spotlight |
| M · Z | Magnifier · Zoom into an area |
| S · Shift + M · Shift + D · H | Select and move · Move a stroke · Copy a stroke · Scroll the page |
| Shift + E | Change the color or width of a stroke |
| I · Ctrl + , | Images and stamps · Settings |
| F1 | List of all shortcuts |

## More information

The [portable guide](ABRIR-AULA-INK.txt), in Spanish, is also inside the ZIP. The
[maintenance and handover guide](CONTINUAR.md), also in Spanish, covers the state of the release, the build and test
steps, and the code map. If you continue from another coding agent, start with [AGENTS.md](AGENTS.md).

## License and credits

Aula Ink changes © 2026 AdriDev. Aula Ink derives from [ppInk](https://github.com/pubpub-zz/ppInk), by Pubpub-ZZ,
and from [gInk](https://github.com/geovens/gInk), by Weizhi Nai. See [the MIT license](license.txt).

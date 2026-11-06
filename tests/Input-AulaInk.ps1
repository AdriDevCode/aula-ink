param([Parameter(Mandatory=$true)][string]$Executable)
# REAL-INPUT test: it moves and clicks the real mouse for about 15 seconds with SendInput.
# Do not touch the mouse while it runs, and only run it with Aula Ink on top of the screen.
# It checks that the very first press after any bar button already draws or erases
# (0.1.5: the bar used to take the focus and the first press on the board was lost).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class AulaMouse {
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public MOUSEINPUT mi; }
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    public static void Move(int x, int y) {
        var vs = System.Windows.Forms.SystemInformation.VirtualScreen;
        var i = new INPUT { type = 0 }; i.mi.dwFlags = 0x1 | 0x8000 | 0x4000;
        i.mi.dx = (int)Math.Round((x - vs.Left) * 65535.0 / (vs.Width - 1)); i.mi.dy = (int)Math.Round((y - vs.Top) * 65535.0 / (vs.Height - 1));
        SendInput(1, new[] { i }, Marshal.SizeOf(typeof(INPUT)));
    }
    public static void Button(bool down) {
        var i = new INPUT { type = 0 }; i.mi.dwFlags = down ? 2u : 4u;
        SendInput(1, new[] { i }, Marshal.SizeOf(typeof(INPUT)));
    }
}
'@
[Windows.Forms.Application]::SetUnhandledExceptionMode([Windows.Forms.UnhandledExceptionMode]::ThrowException)
$bin = Split-Path -Parent (Resolve-Path -LiteralPath $Executable).Path
[void][Reflection.Assembly]::LoadFrom((Join-Path $bin 'Microsoft.Ink.dll'))
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path)
function Assert($condition, [string]$message) { if (!$condition) { throw $message } }
$program = $assembly.GetType('gInk.Program')
$config = Join-Path ([IO.Path]::GetTempPath()) ('AulaInput-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory $config)
Get-ChildItem -LiteralPath $bin -File | Where-Object Extension -In '.ini','.png','.apng','.gif','.ico' | Copy-Item -Destination $config
$program.GetField('ProgramFolder').SetValue($null, $bin.Replace('\', '/') + '/')
$program.GetField('RunningFolder').SetValue($null, $config.Replace('\', '/') + '/')
$root = [Activator]::CreateInstance($assembly.GetType('gInk.Root'))
$root.AlwaysHideToolbar = $false
$root.DirectX = $false
$flags = [Reflection.BindingFlags]'Instance,NonPublic,Public'
function Pump([int]$ms) { $sw = [Diagnostics.Stopwatch]::StartNew(); while ($sw.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); [Threading.Thread]::Sleep(2) } }
$saved = [Windows.Forms.Cursor]::Position
try {
    $root.StartInk()
    $canvas = $root.FormCollection
    $display = $root.FormDisplay
    $bar = $root.ClassroomBar
    Pump 400
    $origin = $canvas.PointToScreen([Drawing.Point]::Empty)
    function Click($name) {
        $b = $bar.Controls.Find($name, $true)[0]
        $c = $b.PointToScreen([Drawing.Point]::new([int]($b.Width / 2), [int]($b.Height / 2)))
        [AulaMouse]::Move($c.X, $c.Y); Pump 15; [AulaMouse]::Button($true); Pump 8; [AulaMouse]::Button($false)
    }
    function ClickMenu($text) {
        $menu = $bar.GetType().GetField('popup', $flags).GetValue($bar)
        $item = $menu.Items | Where-Object { $_.Text -eq $text }
        $c = $menu.PointToScreen([Drawing.Point]::new($item.Bounds.X + [int]($item.Bounds.Width / 2), $item.Bounds.Y + [int]($item.Bounds.Height / 2)))
        [AulaMouse]::Move($c.X, $c.Y); Pump 15; [AulaMouse]::Button($true); Pump 8; [AulaMouse]::Button($false)
    }
    # Press right away (no pause after the bar click) and drag.
    function Drag($points) {
        [Windows.Forms.Application]::DoEvents()
        [AulaMouse]::Move($origin.X + $points[0].X, $origin.Y + $points[0].Y); [Windows.Forms.Application]::DoEvents()
        [AulaMouse]::Button($true)
        for ($k = 1; $k -lt $points.Count; $k++) {
            $a = $points[$k - 1]; $b = $points[$k]
            for ($s = 1; $s -le 10; $s++) {
                [AulaMouse]::Move($origin.X + $a.X + ($b.X - $a.X) * $s / 10, $origin.Y + $a.Y + ($b.Y - $a.Y) * $s / 10)
                [Windows.Forms.Application]::DoEvents(); [Threading.Thread]::Sleep(4)
            }
        }
        [AulaMouse]::Button($false); Pump 300
    }
    function First($stroke) { $p = $stroke.GetPoint(0); $canvas.IC.Renderer.InkSpaceToPixel($display.gOneStrokeCanvus, [ref]$p); return $p }
    function Last() { return $canvas.IC.Ink.Strokes[$canvas.IC.Ink.Strokes.Count - 1] }
    function Count() { return $canvas.IC.Ink.Strokes.Count }

    Assert ($root.PointerMode) 'Aula Ink did not open in Cursor.'
    Click 'Lápiz'
    Drag @([Drawing.Point]::new(300, 300), [Drawing.Point]::new(700, 300))
    Assert ((Count) -eq 1) 'The first press after Lápiz was lost.'
    $p = First (Last); Assert ([Math]::Abs($p.X - 300) -le 3 -and [Math]::Abs($p.Y - 300) -le 3) "The stroke after Lápiz started late at $p."

    Click 'Rojo'
    Drag @([Drawing.Point]::new(300, 400), [Drawing.Point]::new(700, 400))
    Assert ((Count) -eq 2) 'The first press after a color was lost.'
    $p = First (Last); Assert ([Math]::Abs($p.X - 300) -le 3) "The stroke after a color started late at $p."

    Click 'Borrador'
    Drag @([Drawing.Point]::new(500, 250), [Drawing.Point]::new(500, 450))
    Assert ((Count) -eq 4) "The first pass after Borrador did not cut both lines ($(Count) strokes)."

    $canvas.IC.Ink.DeleteStrokes()
    Click 'Formas'; Pump 250
    ClickMenu 'Rectángulo'
    Drag @([Drawing.Point]::new(300, 500), [Drawing.Point]::new(600, 700))
    Assert ((Count) -eq 1 -and $root.ToolSelected -eq 2) 'The first drag after Formas > Rectángulo was lost.'

    Click 'Resaltar'
    Drag @([Drawing.Point]::new(300, 800), [Drawing.Point]::new(700, 800))
    Assert ((Count) -eq 2 -and (Last).DrawingAttributes.Transparency -gt 0) 'The first press after Resaltar was lost.'

    Click 'Deshacer'
    Drag @([Drawing.Point]::new(300, 850), [Drawing.Point]::new(700, 850))
    Assert ((Count) -eq 2) 'The first press after Deshacer was lost.'

    Click 'Formas'; Pump 250
    [AulaMouse]::Move($origin.X + 900, $origin.Y + 300); Pump 30; [AulaMouse]::Button($true); Pump 10; [AulaMouse]::Button($false); Pump 250
    $menu = $bar.GetType().GetField('popup', $flags).GetValue($bar)
    Assert (!($menu -and $menu.Visible)) 'A bar menu stayed open after clicking the board.'
    Assert ([Windows.Forms.Form]::ActiveForm -ne $bar) 'The bar took the focus.'

    # Menu buttons work as switches: a second click closes the menu, a third opens it again,
    # and clicking another menu button switches to that menu.
    function MenuOpen() { $m = $bar.GetType().GetField('popup', $flags).GetValue($bar); return [bool]($m -and !$m.IsDisposed -and $m.Visible) }
    function MenuOwner() { return $bar.GetType().GetField('menuOwner', $flags).GetValue($bar) }
    foreach ($name in 'Más', 'Ayuda', 'Formas') {
        Click $name; Pump 300
        Assert (MenuOpen) "The $name menu did not open."
        Click $name; Pump 400
        Assert (!(MenuOpen)) "A second click on $name did not close its menu."
        Click $name; Pump 300
        Assert (MenuOpen) "A third click on $name did not open its menu again."
        Click $name; Pump 400
    }
    Click 'Más'; Pump 300
    Click 'Ayuda'; Pump 300
    Assert ((MenuOpen) -and (MenuOwner).Name -eq 'Ayuda') 'Clicking Ayuda with Más open did not switch menus.'
    Click 'Ayuda'; Pump 400
    Assert (!(MenuOpen)) 'The Ayuda menu stayed open.'

    # ---- Foco: draw an area, move it, resize it, draw inside, Esc removes it (board stays open).
    Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class AulaKeys { [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, UIntPtr e); }'
    function Chord([byte]$vk) { [AulaKeys]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero); [AulaKeys]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [AulaKeys]::keybd_event($vk, 0, 0, [UIntPtr]::Zero); Pump 60; [AulaKeys]::keybd_event($vk, 0, 2, [UIntPtr]::Zero); [AulaKeys]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero); [AulaKeys]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero); Pump 400 }
    function Tap([byte]$vk, [bool]$shift = $false) { if ($shift) { [AulaKeys]::keybd_event(0x10, 0, 0, [UIntPtr]::Zero) }; [AulaKeys]::keybd_event($vk, 0, 0, [UIntPtr]::Zero); Pump 60; [AulaKeys]::keybd_event($vk, 0, 2, [UIntPtr]::Zero); if ($shift) { [AulaKeys]::keybd_event(0x10, 0, 2, [UIntPtr]::Zero) }; Pump 250 }
    function Esc() { [AulaKeys]::keybd_event(0x1B, 0, 0, [UIntPtr]::Zero); Pump 60; [AulaKeys]::keybd_event(0x1B, 0, 2, [UIntPtr]::Zero); Pump 400 }
    function Field($name) { return $canvas.GetType().GetField($name, $flags).GetValue($canvas) }
    function Screen($x, $y) { $b = New-Object Drawing.Bitmap 1, 1; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($origin.X + $x, $origin.Y + $y, 0, 0, [Drawing.Size]::new(1, 1)); $g.Dispose(); $c = $b.GetPixel(0, 0); $b.Dispose(); return [int](($c.R + $c.G + $c.B) / 3) }
    $canvas.SetClassroomSurface([Enum]::Parse($assembly.GetType('gInk.ClassroomSurface'), 'White'))
    $canvas.IC.Ink.DeleteStrokes()
    Click 'Lápiz'; Pump 200
    [void]$canvas.GetType().GetMethod('StartClassroomFocus', $flags).Invoke($canvas, @([Enum]::Parse($assembly.GetType('gInk.FocusShape'), 'Rectangle')))
    Drag @([Drawing.Point]::new(400, 250), [Drawing.Point]::new(800, 550))
    $hole = Field 'FocusHole'
    Assert ([Math]::Abs($hole.X - 400) -le 3 -and [Math]::Abs($hole.Width - 400) -le 4) "The Foco area does not match the drag ($hole)."
    Pump 200
    Assert ((Screen 600 400) -gt 200 -and (Screen 150 150) -lt 60) 'The Foco does not cover the rest of the screen.'
    Drag @([Drawing.Point]::new(600, 400), [Drawing.Point]::new(900, 500))
    $hole = Field 'FocusHole'
    Assert ([Math]::Abs($hole.X - 700) -le 3 -and [Math]::Abs($hole.Y - 350) -le 3) "Dragging inside did not move the Foco ($hole)."
    Drag @([Drawing.Point]::new(1098, 648), [Drawing.Point]::new(1200, 750))
    $hole = Field 'FocusHole'
    Assert ([Math]::Abs($hole.Right - 1200) -le 4 -and [Math]::Abs($hole.X - 700) -le 3) "Dragging the corner did not resize the Foco ($hole)."
    Click 'Lápiz'
    Drag @([Drawing.Point]::new(800, 500), [Drawing.Point]::new(1000, 550))
    Assert ((Count) -eq 1 -and (Field 'FocusKind').ToString() -eq 'Rectangle') 'Could not draw with the Foco on.'
    Esc
    Assert ($root.PointerMode -and $canvas.Visible -and (Field 'FocusKind').ToString() -eq 'Rectangle') 'Esc did not go back to Cursor keeping the Foco (or closed the board).'
    Chord 0x46   # Ctrl + Alt + F (global): removes the Foco from Cursor
    Assert ((Field 'FocusKind').ToString() -eq 'None') 'Ctrl + Alt + F did not remove the Foco.'
    Chord 0x4C   # Ctrl + Alt + L (global): back to Lápiz
    Assert (!$root.PointerMode -and $root.ToolSelected -eq 0) 'Ctrl + Alt + L did not go back to the pen.'

    # ---- Advanced tools.
    $canvas.IC.Ink.DeleteStrokes()
    Drag @([Drawing.Point]::new(300, 300), [Drawing.Point]::new(500, 300))
    Drag @([Drawing.Point]::new(300, 700), [Drawing.Point]::new(500, 700))
    $top = { param($i) $canvas.IC.Ink.Strokes[$i].GetBoundingBox().Y }
    [void]$canvas.GetType().GetMethod('ClassroomSelect', $flags).Invoke($canvas, $null)
    Drag @([Drawing.Point]::new(250, 250), [Drawing.Point]::new(550, 250), [Drawing.Point]::new(550, 350), [Drawing.Point]::new(250, 350), [Drawing.Point]::new(250, 250))
    Pump 300
    Assert ($root.ToolSelected -eq 10 -and $canvas.StrokesSelection.Count -eq 1) 'The lasso did not switch to moving the selection.'
    $y0 = & $top 0; $y1 = & $top 1
    Drag @([Drawing.Point]::new(400, 300), [Drawing.Point]::new(400, 450))
    Assert ((& $top 0) -gt $y0 -and (& $top 1) -eq $y1) 'Dragging did not move only the selected stroke.'
    [void]$canvas.GetType().GetMethod('UseClassroomEditTool', $flags).Invoke($canvas, @(10, $false))
    $y1 = & $top 1
    Drag @([Drawing.Point]::new(400, 700), [Drawing.Point]::new(400, 800))
    Assert ((& $top 1) -gt $y1) '«Mover un trazo» did not move the stroke under the mouse.'
    [void]$canvas.GetType().GetMethod('UseClassroomEditTool', $flags).Invoke($canvas, @(11, $false))
    Drag @([Drawing.Point]::new(400, 800), [Drawing.Point]::new(700, 800))
    Assert ((Count) -eq 3) '«Copiar un trazo» did not leave a copy.'
    [void]$canvas.GetType().GetMethod('ClassroomPanPage', $flags).Invoke($canvas, $null)
    $y0 = & $top 0
    Drag @([Drawing.Point]::new(900, 500), [Drawing.Point]::new(900, 550))
    Assert ((& $top 0) -gt $y0) '«Desplazar toda la página» did not move the strokes.'
    [void]$canvas.GetType().GetMethod('ClassroomMagnifier', $flags).Invoke($canvas, $null); Pump 300
    Assert ($canvas.GetType().GetProperty('LensVisible', $flags).GetValue($canvas)) 'The magnifier did not open.'
    [void]$canvas.GetType().GetMethod('ClassroomMagnifier', $flags).Invoke($canvas, $null); Pump 200
    Assert (!$canvas.GetType().GetProperty('LensVisible', $flags).GetValue($canvas)) 'The magnifier did not close.'
    [void]$canvas.GetType().GetMethod('ClassroomZoomArea', $flags).Invoke($canvas, $null); Pump 200
    Drag @([Drawing.Point]::new(300, 250), [Drawing.Point]::new(700, 500))
    Pump 400
    Assert ($canvas.ZoomCaptured) 'Ampliar una zona did not zoom.'
    Esc
    Assert (!$canvas.ZoomCaptured -and (Count) -eq 3 -and $canvas.Visible) 'Esc did not leave the zoom with the strokes back.'

    # ---- Keyboard shortcuts while a tool is active, and Esc back to Cursor.
    Chord 0x4C; Pump 200
    Tap 0x42; Assert ($root.EraserMode) 'B did not select the eraser.'
    Tap 0x4C; Assert (!$root.EraserMode -and $root.ToolSelected -eq 0) 'L did not select the pen.'
    Tap 0x52 $true; Assert ($root.ToolSelected -eq 2) 'Shift + R did not select the rectangle.'
    Tap 0x32; Assert ($canvas.IC.DefaultDrawingAttributes.Color.ToArgb() -eq [Drawing.Color]::FromArgb(30, 144, 255).ToArgb() -and $root.ToolSelected -eq 2) 'Key 2 did not pick the second color.'
    Tap 0x52; Assert ($root.ToolSelected -eq 0 -and $canvas.IC.DefaultDrawingAttributes.Transparency -gt 100) 'R did not select the highlighter.'
    Esc; Assert ($root.PointerMode) 'Esc did not go back to Cursor.'

    # ---- Text: system caret cursor, modern editor, Enter inserts.
    Chord 0x4C; Pump 200
    Tap 0x54
    Assert ($root.ToolSelected -eq 8) 'T did not select Texto.'
    Assert ($canvas.IC.Cursor.Handle -eq [Windows.Forms.Cursors]::IBeam.Handle) 'Texto does not use the text cursor.'
    $canvas.IC.Ink.DeleteStrokes()
    $typing = New-Object Windows.Forms.Timer; $typing.Interval = 700
    $script:editorSeen = $false
    $typing.add_Tick({
        $typing.Stop()
        $script:editorSeen = [bool]([Windows.Forms.Application]::OpenForms | Where-Object { $_.GetType().Name -eq 'ClassroomTextEditor' })
        foreach ($k in 0x48, 0x4F, 0x4C, 0x41) { [AulaKeys]::keybd_event($k, 0, 0, [UIntPtr]::Zero); [AulaKeys]::keybd_event($k, 0, 2, [UIntPtr]::Zero); [Threading.Thread]::Sleep(30); [Windows.Forms.Application]::DoEvents() }
        [Threading.Thread]::Sleep(150); [Windows.Forms.Application]::DoEvents()
        [AulaKeys]::keybd_event(0x0D, 0, 0, [UIntPtr]::Zero); [AulaKeys]::keybd_event(0x0D, 0, 2, [UIntPtr]::Zero)
    })
    $typing.Start()
    [AulaMouse]::Move($origin.X + 600, $origin.Y + 500); Pump 50; [AulaMouse]::Button($true); Pump 20; [AulaMouse]::Button($false); Pump 1800
    Assert $script:editorSeen 'The text editor did not open.'
    Assert ((Count) -eq 1) "The text was not inserted ($(Count) strokes)."
    $txt = (Last).ExtendedProperties[[gInk.Root]::TEXT_GUID].Data
    Assert ($txt -eq 'hola') "The text is '$txt' instead of 'hola'."
    Assert ((Last).ExtendedProperties[[gInk.Root]::TEXTFONT_GUID].Data -eq 'Segoe UI Semibold') 'The new text does not use the modern font.'
    Esc
    # ---- Mover on the main row: drag a stroke right after the click; a second click opens its options; V selects it too.
    Chord 0x4C; Pump 200
    $canvas.IC.Ink.DeleteStrokes()
    Drag @([Drawing.Point]::new(300, 300), [Drawing.Point]::new(600, 300))
    Click 'Mover'
    $y0 = $canvas.IC.Ink.Strokes[0].GetBoundingBox().Y
    Drag @([Drawing.Point]::new(450, 300), [Drawing.Point]::new(450, 450))
    Assert ($canvas.IC.Ink.Strokes[0].GetBoundingBox().Y -gt $y0) 'The first drag after Mover did not move the stroke.'
    Click 'Mover'; Pump 300
    Assert ((MenuOpen) -and (MenuOwner).Name -eq 'Mover') 'A second click on Mover did not open its options.'
    Click 'Mover'; Pump 400
    Click 'Lápiz'; Pump 200
    Tap 0x56; Assert ($root.ToolSelected -eq 10) 'V did not select Mover.'
    Esc
    'PASS (real mouse): first press after Lápiz, a color, Borrador, Formas > Rectángulo, Resaltar and Deshacer; menus close and their buttons toggle them; the bar never takes the focus; Foco draw/move/resize/draw/Esc; lasso then move, move/copy one stroke, pan page, magnifier, zoom area with Esc; Esc to Cursor keeping the Foco; Ctrl+Alt+F/L; B, L, Shift+R, 2, R, Esc; Texto with caret cursor and modern editor; Mover button, its menu and V'
} finally {
    [AulaMouse]::SetCursorPos($saved.X, $saved.Y) | Out-Null
    if ($root.FormCollection -and $root.FormCollection.Visible) { $root.StopInk() }
    $root.trayIcon.Dispose()
}

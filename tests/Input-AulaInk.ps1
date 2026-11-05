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

    'PASS (real mouse): first press after Lápiz, a color, Borrador, Formas > Rectángulo, Resaltar and Deshacer; menus close and their buttons toggle them; the bar never takes the focus'
} finally {
    [AulaMouse]::SetCursorPos($saved.X, $saved.Y) | Out-Null
    if ($root.FormCollection -and $root.FormCollection.Visible) { $root.StopInk() }
    $root.trayIcon.Dispose()
}

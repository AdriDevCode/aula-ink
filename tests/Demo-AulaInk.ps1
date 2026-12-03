param([Parameter(Mandatory=$true)][string]$Executable, [Parameter(Mandatory=$true)][string]$OutputFolder)
# DEMO RECORDING: it moves and clicks the real mouse for about 30 seconds with SendInput and
# records the screen, to make the README animation (docs/imagenes/demo.gif).
# Do not touch the mouse while it runs. The recording starts on the white board, so the
# desktop under Aula Ink never appears in the frames.
# Frames go to $OutputFolder as frame-00000.png ... with their times in frames.txt (ms).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
public static class DemoMouse {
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
// Captures the primary screen on its own thread, scaled to `width`, with the pointer drawn on top.
public static class DemoRecorder {
    static Thread thread; static volatile bool running; static List<long> times = new List<long>();
    public static void Start(string folder, int width, int intervalMs) {
        running = true; times.Clear();
        thread = new Thread(() => {
            var screen = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            int height = (int)Math.Round(screen.Height * (double)width / screen.Width);
            var clock = System.Diagnostics.Stopwatch.StartNew(); int n = 0;
            using (var full = new Bitmap(screen.Width, screen.Height, PixelFormat.Format24bppRgb))
            using (var g = Graphics.FromImage(full)) {
                while (running) {
                    long t0 = clock.ElapsedMilliseconds;
                    g.CopyFromScreen(screen.Location, Point.Empty, screen.Size);
                    var p = System.Windows.Forms.Cursor.Position;
                    System.Windows.Forms.Cursors.Arrow.Draw(g, new Rectangle(p.X - screen.X, p.Y - screen.Y, 32, 32));
                    using (var small = new Bitmap(width, height, PixelFormat.Format24bppRgb))
                    using (var gs = Graphics.FromImage(small)) {
                        gs.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        gs.DrawImage(full, 0, 0, width, height);
                        small.Save(System.IO.Path.Combine(folder, string.Format("frame-{0:00000}.png", n++)), ImageFormat.Png);
                    }
                    lock (times) times.Add(t0);
                    int wait = intervalMs - (int)(clock.ElapsedMilliseconds - t0);
                    if (wait > 0) Thread.Sleep(wait);
                }
            }
        });
        thread.IsBackground = true; thread.Start();
    }
    public static long[] Stop() { running = false; if (thread != null) thread.Join(); lock (times) return times.ToArray(); }
}
'@
[Windows.Forms.Application]::SetUnhandledExceptionMode([Windows.Forms.UnhandledExceptionMode]::ThrowException)
$bin = Split-Path -Parent (Resolve-Path -LiteralPath $Executable).Path
[void][Reflection.Assembly]::LoadFrom((Join-Path $bin 'Microsoft.Ink.dll'))
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path)
$program = $assembly.GetType('gInk.Program')
$config = Join-Path ([IO.Path]::GetTempPath()) ('AulaDemo-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory $config)
Get-ChildItem -LiteralPath $bin -File | Where-Object Extension -In '.ini','.png','.apng','.gif','.ico' | Copy-Item -Destination $config
$program.GetField('ProgramFolder').SetValue($null, $bin.Replace('\', '/') + '/')
$program.GetField('RunningFolder').SetValue($null, $config.Replace('\', '/') + '/')
[void](New-Item -ItemType Directory -Force $OutputFolder)
Get-ChildItem -LiteralPath $OutputFolder -Filter 'frame-*.png' | Remove-Item
$mode = $assembly.GetType('gInk.ClassroomSurface')
$root = [Activator]::CreateInstance($assembly.GetType('gInk.Root'))
$root.AlwaysHideToolbar = $false
$root.DirectX = $false
$flags = [Reflection.BindingFlags]'Instance,NonPublic,Public'
function Pump([int]$ms) { $sw = [Diagnostics.Stopwatch]::StartNew(); while ($sw.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); [Threading.Thread]::Sleep(2) } }
$saved = [Windows.Forms.Cursor]::Position
$recording = $false
try {
    $root.StartInk()
    $canvas = $root.FormCollection
    $bar = $root.ClassroomBar
    # Leave the desktop before recording anything.
    $canvas.SetClassroomSurface([Enum]::Parse($mode, 'White'))
    Pump 600
    $origin = $canvas.PointToScreen([Drawing.Point]::Empty)
    $W = $canvas.ClientSize.Width; $H = $canvas.ClientSize.Height
    $u = $H / 1000.0   # drawing unit: 1/1000 of the board height
    function P([double]$x, [double]$y) { [Drawing.Point]::new([int]($W * 0.5 + $x * $u), [int]($H * 0.42 + $y * $u)) }
    function Glide($x, $y) {
        $from = [Windows.Forms.Cursor]::Position
        for ($s = 1; $s -le 12; $s++) { [DemoMouse]::Move([int]($from.X + ($x - $from.X) * $s / 12), [int]($from.Y + ($y - $from.Y) * $s / 12)); Pump 12 }
    }
    function Click($name) {
        $b = $bar.Controls.Find($name, $true)[0]
        $c = $b.PointToScreen([Drawing.Point]::new([int]($b.Width / 2), [int]($b.Height / 2)))
        Glide $c.X $c.Y; Pump 250; [DemoMouse]::Button($true); Pump 40; [DemoMouse]::Button($false); Pump 350
    }
    function ClickMenu($text) {
        $menu = $bar.GetType().GetField('popup', $flags).GetValue($bar)
        $item = $menu.Items | Where-Object { $_.Text -eq $text }
        $c = $menu.PointToScreen([Drawing.Point]::new($item.Bounds.X + [int]($item.Bounds.Width / 2), $item.Bounds.Y + [int]($item.Bounds.Height / 2)))
        Glide $c.X $c.Y; Pump 300; [DemoMouse]::Button($true); Pump 40; [DemoMouse]::Button($false); Pump 300
    }
    function Drag($points, [int]$steps = 4, [int]$sleep = 7) {
        Glide ($origin.X + $points[0].X) ($origin.Y + $points[0].Y); Pump 60
        [DemoMouse]::Button($true)
        for ($k = 1; $k -lt $points.Count; $k++) {
            $a = $points[$k - 1]; $b = $points[$k]
            for ($s = 1; $s -le $steps; $s++) {
                [DemoMouse]::Move($origin.X + $a.X + ($b.X - $a.X) * $s / $steps, $origin.Y + $a.Y + ($b.Y - $a.Y) * $s / $steps)
                [Windows.Forms.Application]::DoEvents(); [Threading.Thread]::Sleep($sleep)
            }
        }
        [DemoMouse]::Button($false); Pump 180
    }
    function Ellipse([double]$cx, [double]$cy, [double]$rx, [double]$ry, [double]$from = -90, [double]$to = 270) {
        $pts = @(); for ($a = $from; $a -le $to; $a += 12) { $r = $a * [Math]::PI / 180; $pts += P ($cx + $rx * [Math]::Cos($r)) ($cy + $ry * [Math]::Sin($r)) }; return ,$pts
    }

    [DemoRecorder]::Start((Resolve-Path -LiteralPath $OutputFolder).Path, 1600, 70)
    $recording = $true
    Pump 900

    # «Hola» in black, letter by letter.
    Click 'Lápiz'
    Drag @((P -430 -120), (P -425 120))
    Drag @((P -330 -120), (P -335 120))
    Drag @((P -428 0), (P -332 0))
    Drag (Ellipse -215 60 60 62 -100 265)
    Drag @((P -90 -150), (P -95 60), (P -85 110), (P -55 122))
    Drag (Ellipse 50 62 58 60 -10 350)
    Drag @((P 112 2), (P 108 90), (P 116 122), (P 140 118))
    # A red wavy underline.
    Click 'Rojo'
    $wave = @(); for ($x = -460; $x -le 170; $x += 18) { $wave += P $x (185 + 14 * [Math]::Sin($x / 30.0)) }
    Drag $wave 3 6
    # An amber sun with rays.
    Click 'Ámbar'
    Drag (Ellipse 360 -40 70 70)
    for ($a = 0; $a -lt 360; $a += 45) { $r = $a * [Math]::PI / 180; Drag @((P (360 + 95 * [Math]::Cos($r)) (-40 + 95 * [Math]::Sin($r))), (P (360 + 135 * [Math]::Cos($r)) (-40 + 135 * [Math]::Sin($r)))) 3 6 }
    # A blue rectangle around the word, from the shapes menu.
    Click 'Azul'
    Click 'Formas'; Pump 300
    ClickMenu 'Rectángulo'
    Drag @((P -490 -200), (P 200 250)) 14 9
    Pump 900
    # Same page on the dark board: the strokes stay and the colors adapt.
    Click 'Oscura'
    Pump 2500
    $times = [DemoRecorder]::Stop(); $recording = $false
    Set-Content -LiteralPath (Join-Path $OutputFolder 'frames.txt') -Value ($times -join "`n") -Encoding ascii
    "Recorded $($times.Count) frames in $([Math]::Round($times[-1] / 1000.0, 1)) s"
} finally {
    if ($recording) { [void][DemoRecorder]::Stop() }
    [DemoMouse]::SetCursorPos($saved.X, $saved.Y) | Out-Null
    if ($root.FormCollection -and $root.FormCollection.Visible) { $root.StopInk() }
    $root.trayIcon.Dispose()
    Remove-Item -LiteralPath $config -Recurse -Force -ErrorAction SilentlyContinue
}

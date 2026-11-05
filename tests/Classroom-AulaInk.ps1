param([Parameter(Mandatory=$true)][string]$Executable)
# Functional checks for the Aula Ink eraser, "Borrar todo", page history and the toolbar fixes of 0.1.4.
# Uses synthetic strokes and direct calls; a real mouse or pen still has to be tried by hand.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[Windows.Forms.Application]::SetUnhandledExceptionMode([Windows.Forms.UnhandledExceptionMode]::ThrowException)
$bin = Split-Path -Parent (Resolve-Path -LiteralPath $Executable).Path
[void][Reflection.Assembly]::LoadFrom((Join-Path $bin 'Microsoft.Ink.dll'))
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path)
function Assert($condition, [string]$message) { if (!$condition) { throw $message } }
$program = $assembly.GetType('gInk.Program')
$config = Join-Path ([IO.Path]::GetTempPath()) ('AulaInkClassroom-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory $config)
Get-ChildItem -LiteralPath $bin -File | Where-Object Extension -In '.ini','.png','.apng','.gif','.ico' | Copy-Item -Destination $config
$program.GetField('ProgramFolder').SetValue($null, $bin.Replace('\', '/') + '/')
$program.GetField('RunningFolder').SetValue($null, $config.Replace('\', '/') + '/')
$root = [Activator]::CreateInstance($assembly.GetType('gInk.Root'))
$root.AlwaysHideToolbar = $false
$root.DirectX = $false
$flags = [Reflection.BindingFlags]'Instance,NonPublic,Public'
function Call($target, [string]$name, [object[]]$arguments = @()) {
    $method = $target.GetType().GetMethods($flags) | Where-Object { $_.Name -eq $name -and $_.GetParameters().Count -eq $arguments.Count } | Select-Object -First 1
    if (!$method) { throw "Missing method $name" }
    return $method.Invoke($target, $arguments)
}
function Field($target, [string]$name) {
    $field = $target.GetType().GetField($name, $flags)
    if ($field) { return $field.GetValue($target) }
    return $target.GetType().GetProperty($name, $flags).GetValue($target)
}
function SetField($target, [string]$name, $value) { $target.GetType().GetField($name, $flags).SetValue($target, $value) }
$tools = $assembly.GetType('gInk.Tools')
$rect = $tools.GetField('Rect').GetValue($null)
$textLeft = $tools.GetField('txtLeftAligned').GetValue($null)

try {
    $root.StartInk()
    $canvas = $root.FormCollection
    $display = $root.FormDisplay
    $bar = $root.ClassroomBar
    $root.SaveStrokesPath = $config.Replace('\', '/') + '/'
    function Get-InkCount() { return $canvas.IC.Ink.Strokes.Count }
    function Add-TestLine([int]$x0, [int]$y0, [int]$x1, [int]$y1) {
        $stroke = Call $canvas 'AddLineStroke' @($x0, $y0, $x1, $y1)
        [void](Call $canvas 'SaveUndoStrokes')
        return $stroke
    }
    function Invoke-EraseAcross([int]$x0, [int]$y0, [int]$x1, [int]$y1) {
        [void](Call $canvas 'BeginEraseGesture' @([Drawing.Point]::new($x0, $y0)))
        [void](Call $canvas 'ContinueEraseGesture' @([Drawing.Point]::new([int](($x0 + $x1) / 2), [int](($y0 + $y1) / 2))))
        [void](Call $canvas 'ContinueEraseGesture' @([Drawing.Point]::new($x1, $y1)))
        [void](Call $canvas 'EndEraseGesture')
    }

    Assert ($root.PointerMode) 'Aula Ink did not open in Cursor mode.'
    Assert ($root.TextDlgHiddenOpacity -eq 1.0) 'The text dialog is still configured as invisible.'

    # Changing color while writing must not trigger a full-screen redraw or a slow pen switch.
    [void](Call $canvas 'RestoreClassroomPen' @($false))
    $root.UponAllDrawingUpdate = $false
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $canvas.UseClassroomPen(1, $false)
    $colorMs = $watch.Elapsed.TotalMilliseconds
    Assert (!$root.UponAllDrawingUpdate) 'Changing color while writing asked for a full redraw.'
    Assert ($colorMs -lt 15) "Changing color took $([Math]::Round($colorMs,1)) ms."

    # On the dark board the pen tip must be light (white ink), not the black dot of the desktop.
    Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class AulaIcon { [DllImport("user32.dll")] public static extern bool DrawIconEx(IntPtr hdc,int x,int y,IntPtr icon,int w,int h,int step,IntPtr brush,int flags); }'
    $canvas.SetClassroomSurface([Enum]::Parse($assembly.GetType('gInk.ClassroomSurface'), 'Dark'))
    [void](Call $canvas 'RestoreClassroomPen' @($false))
    $canvas.UseClassroomPen(0, $false)
    $tip = [Drawing.Bitmap]::new(64, 64, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
    try {
        $g = [Drawing.Graphics]::FromImage($tip)
        $g.Clear([Drawing.Color]::FromArgb(20, 29, 41))
        $hdc = $g.GetHdc(); [void][AulaIcon]::DrawIconEx($hdc, 10, 10, $canvas.IC.Cursor.Handle, 0, 0, 0, [IntPtr]::Zero, 3); $g.ReleaseHdc($hdc); $g.Dispose()
        $brightest = 0
        for ($y = 10; $y -lt 54; $y++) { for ($x = 10; $x -lt 54; $x++) { $c = $tip.GetPixel($x, $y); $brightest = [Math]::Max($brightest, ($c.R + $c.G + $c.B) / 3) } }
        Assert ($brightest -gt 200) "The pen tip on the dark board is still dark (brightest pixel $brightest)."
    } finally { $tip.Dispose() }
    $canvas.SetClassroomSurface([Enum]::Parse($assembly.GetType('gInk.ClassroomSurface'), 'Desktop'))

    # Mouse smoothing: trembling straight line gets calmer, corners of a hand-drawn box stay.
    $noisy = for ($i = 0; $i -le 200; $i++) { [Drawing.Point]::new($i * 40, 5000 + (($i * 7919) % 5 - 2) * 25) }
    $calm = [gInk.FormCollection]::SmoothPoints([Drawing.Point[]]$noisy, 200.0)
    $before = ($noisy | % { [Math]::Abs($_.Y - 5000) } | Measure-Object -Average).Average
    $after = ($calm | % { [Math]::Abs($_.Y - 5000) } | Measure-Object -Average).Average
    Assert ($after -lt $before * .6) "Smoothing barely reduced the tremble ($before -> $after)."
    $box = @()
    foreach ($side in @(@(0,0,8000,0), @(8000,0,8000,6000), @(8000,6000,0,6000), @(0,6000,0,40))) {
        for ($s = 0; $s -lt 80; $s++) { $box += [Drawing.Point]::new([int]($side[0] + ($side[2]-$side[0]) * $s / 80), [int]($side[1] + ($side[3]-$side[1]) * $s / 80)) }
    }
    $boxSmooth = [gInk.FormCollection]::SmoothPoints([Drawing.Point[]]$box, 200.0)
    foreach ($corner in @([Drawing.Point]::new(8000,0), [Drawing.Point]::new(8000,6000), [Drawing.Point]::new(0,6000))) {
        $nearest = ($boxSmooth | % { [Math]::Sqrt([Math]::Pow($_.X - $corner.X, 2) + [Math]::Pow($_.Y - $corner.Y, 2)) } | Measure-Object -Minimum).Minimum
        Assert ($nearest -lt 30) "Smoothing rounded the corner $corner by $nearest ink units."
    }
    Assert (!(Field $bar 'BlocksHotkeys')) 'The toolbar blocks the board shortcuts while idle.'
    foreach ($name in @('Rehacer', 'Borrar todo', 'Borrador')) {
        Assert ($null -ne $bar.Controls.Find($name, $true)[0]) "Missing toolbar button: $name"
    }

    # Partial eraser: a vertical pass through the middle of a line leaves two pieces.
    $canvas.IC.Ink.DeleteStrokes()
    [void](Call $canvas 'SelectClassroomEraser')
    Assert ($root.EraserMode) 'The eraser button did not enter eraser mode.'
    Assert ($null -ne $canvas.IC.Cursor) 'The eraser has no cursor.'
    SetField $root 'EraserWholeStroke' $false
    SetField $root 'EraserSize' 28
    [void](Add-TestLine 100 300 500 300)
    $undoBefore = $root.UndoP
    Invoke-EraseAcross 300 240 300 360
    Assert ((Get-InkCount) -eq 2) "The partial eraser left $(Get-InkCount) strokes instead of two pieces."
    foreach ($piece in $canvas.IC.Ink.Strokes) {
        foreach ($point in $piece.GetPoints()) {
            $pixel = $point
            $canvas.IC.Renderer.InkSpaceToPixel($display.gOneStrokeCanvus, [ref]$pixel)
            Assert ([Math]::Abs($pixel.X - 300) -ge 12) "A piece still crosses the erased area at x=$($pixel.X)."
        }
    }
    Assert ($root.UndoP -ne $undoBefore) 'Erasing did not create an undo step.'
    $root.UndoInk()
    Assert ((Get-InkCount) -eq 1) 'Undo did not bring the erased line back.'

    # A pass that misses the ink changes nothing and adds no history.
    $undoBefore = $root.UndoP
    Invoke-EraseAcross 300 100 300 200
    Assert ((Get-InkCount) -eq 1 -and $root.UndoP -eq $undoBefore) 'A pass away from the ink changed the page.'

    # Whole-object eraser.
    SetField $root 'EraserWholeStroke' $true
    Invoke-EraseAcross 300 240 300 360
    Assert ((Get-InkCount) -eq 0) 'The whole-stroke eraser did not remove the line.'
    $root.UndoInk()
    Assert ((Get-InkCount) -eq 1) 'Undo did not restore the whole line.'
    SetField $root 'EraserWholeStroke' $false

    # A fast diagonal drag between two samples still erases what it crosses.
    [void](Call $canvas 'BeginEraseGesture' @([Drawing.Point]::new(260, 200)))
    [void](Call $canvas 'ContinueEraseGesture' @([Drawing.Point]::new(340, 400)))
    [void](Call $canvas 'EndEraseGesture')
    Assert ((Get-InkCount) -eq 2) 'A fast drag skipped the line between two samples.'
    $root.UndoInk()

    # Borrar todo and its undo.
    [void](Add-TestLine 100 400 500 420)
    $count = Get-InkCount
    Assert ((Call $canvas 'ClassroomClear') -eq $true) 'Borrar todo reported nothing to clear.'
    Assert ((Get-InkCount) -eq 0) 'Borrar todo left strokes on the page.'
    [void](Call $canvas 'ClassroomUndo')
    Assert ((Get-InkCount) -eq $count) 'Deshacer did not recover the cleared page.'
    [void](Call $canvas 'ClassroomRedo')
    Assert ((Get-InkCount) -eq 0) 'Rehacer did not clear the page again.'
    [void](Call $canvas 'ClassroomUndo')
    [void](Call $bar 'Toast' @('Prueba', $null, $null, $null))

    # Tools: a second click keeps the tool, and colors do not drop shapes back to freehand.
    [void](Call $canvas 'RestoreClassroomPen' @($false))
    [void](Call $canvas 'SelectClassroomTool' @($textLeft, 0))
    [void](Call $canvas 'SelectClassroomTool' @($textLeft, 0))
    Assert ($root.ToolSelected -eq $textLeft) 'A second click on Texto changed the text alignment.'
    [void](Call $canvas 'SelectClassroomTool' @($rect, 0))
    $canvas.UseClassroomPen(2, $false)
    Assert ($root.ToolSelected -eq $rect) 'Choosing a color while drawing rectangles switched to freehand.'
    Assert ($canvas.IC.DefaultDrawingAttributes.Color.ToArgb() -ne [Drawing.Color]::Black.ToArgb()) 'The color did not change in shape mode.'

    # Cursor and back: the previous tool returns and ppInk's saved tool is cleared.
    [void](Call $canvas 'ToggleClassroomPointer')
    Assert ($root.PointerMode) 'Cursor did not enter pointer mode.'
    Assert ($canvas.SavedTool -lt 0) 'Pointer mode left a saved tool that would replace the next choice.'
    [void](Call $canvas 'ToggleClassroomPointer')
    Assert (!$root.PointerMode -and $root.ToolSelected -eq $rect) 'Leaving Cursor did not restore the rectangle tool.'
    [void](Call $canvas 'ToggleClassroomPointer')
    [void](Call $canvas 'RestoreClassroomPen' @($false))
    Assert ($root.ToolSelected -eq 0 -and $canvas.SavedTool -lt 0) 'Lápiz after Cursor kept a pending tool.'

    # Pages keep their own history.
    $canvas.IC.Ink.DeleteStrokes()
    [void](Call $canvas 'ResetUndoHistory')
    [void](Add-TestLine 120 120 220 220)
    [void](Call $canvas 'ClassroomPage' @($true))
    Assert ($canvas.PageIndex -eq 1 -and (Get-InkCount) -eq 0) 'The next page did not open empty.'
    [void](Call $canvas 'ClassroomUndo')
    Assert ((Get-InkCount) -eq 0) 'Undo on a new page brought back strokes from the previous page.'
    [void](Call $canvas 'ClassroomPage' @($false))
    Assert ($canvas.PageIndex -eq 0 -and (Get-InkCount) -eq 1) 'The previous page was not reloaded.'

    'PASS: opens in Cursor, quick color change, light pen tip on the dark board, mouse smoothing that keeps corners, partial and whole-stroke eraser, sweep between samples, eraser undo, Borrar todo with undo/redo, notice, visible text dialog, tool repeat guard, color keeps shape, Cursor round trip, per-page history'
} finally {
    if ($root.FormCollection -and $root.FormCollection.Visible) { $root.StopInk() }
    $root.trayIcon.Dispose()
}

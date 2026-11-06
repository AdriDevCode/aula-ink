param([Parameter(Mandatory=$true)][string]$Executable,[string]$VisualOutput)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[Windows.Forms.Application]::SetUnhandledExceptionMode([Windows.Forms.UnhandledExceptionMode]::ThrowException)
$bin = Split-Path -Parent (Resolve-Path -LiteralPath $Executable).Path
[void][Reflection.Assembly]::LoadFrom((Join-Path $bin 'Microsoft.Ink.dll'))
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path)
$mode = $assembly.GetType('gInk.ClassroomSurface')
if (!$mode) { throw 'ClassroomSurface is missing from this executable.' }
function Assert($condition, [string]$message) { if (!$condition) { throw $message } }
$program = $assembly.GetType('gInk.Program')
$config = Join-Path ([IO.Path]::GetTempPath()) ('AulaInkSmoke-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory $config)
Get-ChildItem -LiteralPath $bin -File | Where-Object Extension -In '.ini','.png','.apng','.gif','.ico' | Copy-Item -Destination $config
$program.GetField('ProgramFolder').SetValue($null, $bin.Replace('\', '/') + '/')
$program.GetField('RunningFolder').SetValue($null, $config.Replace('\', '/') + '/')
$root = [Activator]::CreateInstance($assembly.GetType('gInk.Root'))
$root.AlwaysHideToolbar = $false
$root.DirectX = $false
try {
    $root.StartInk()
    $collection = $root.FormCollection
    $dark = [Enum]::Parse($mode, 'Dark')
    $white = [Enum]::Parse($mode, 'White')
    $desk = [Enum]::Parse($mode, 'Desktop')
    if ($assembly.GetName().Version -ge [Version]'0.1.1.0') {
        Assert ($collection.ClassroomMode -eq $desk) 'First launch did not start in Desktop mode.'
        Assert ($root.ClassroomBar.Opacity -lt 1 -and $root.ClassroomBar.Opacity -ge .9) 'The glass opacity is out of bounds.'
        Assert ($null -ne $assembly.GetManifestResourceInfo('AulaInk.Icon')) 'The new application icon is missing.'
    }
    Assert ($collection.IC.DefaultDrawingAttributes.Color.ToArgb() -eq [Drawing.Color]::Black.ToArgb()) 'Desktop does not start with black ink.'
    Assert ($root.FormOpacity -le 0) 'The portable launcher icon is enabled by default.'
    $bar = $root.ClassroomBar
    $layoutFlags = [Reflection.BindingFlags]'Instance,NonPublic'
    $top = $bar.GetType().GetField('topBar', $layoutFlags).GetValue($bar)
    $bottom = $bar.GetType().GetField('bottomBar', $layoutFlags).GetValue($bar)
    $scale = $bar.GetType().GetField('scale', $layoutFlags).GetValue($bar)
    # 0.2.0: Mover joined the main row (+36 px); the bar stays under 560 logical pixels.
    Assert ($bar.Width / $scale -le 560) 'The horizontal toolbar is wider than 560 logical pixels.'
    Assert ($null -ne $bar.Controls.Find('Mover', $true)[0]) 'Mover is missing from the main row.'
    Assert ($top.Right -eq $bottom.Right) 'The two horizontal bars are not right aligned.'
    Assert ($bar.Controls.Find('Color', $true)[0].Visible) 'The named color control is missing.'
    $display = $root.FormDisplay
    $selector = $collection.GetType().GetMethod('SelectClassroomTool', $layoutFlags)
    function Check-ShapePreview([string]$name, [int]$tool, [Drawing.Point[]]$pixels, [switch]$FromCenter) {
        [void]$selector.Invoke($collection, [object[]]@($tool, [int]0))
        $preview = [Drawing.Bitmap]::new(300, 230, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $graphics = [Drawing.Graphics]::FromImage($preview)
            try {
                if ($FromCenter) {
                    $collection.CurrentMouseButton = [Windows.Forms.MouseButtons]::Right
                    $display.DrawCustomOnGraphic($graphics, 140, 105, 210, 155)
                } else {
                    $display.DrawCustomOnGraphic($graphics, 70, 55, 210, 155)
                }
            } finally { $graphics.Dispose() }
            foreach ($sample in $pixels) {
                $inked = $false
                for ($y=$sample.Y-2; $y -le $sample.Y+2; $y++) {
                    for ($x=$sample.X-2; $x -le $sample.X+2; $x++) {
                        if ($preview.GetPixel($x,$y).A -gt 0) { $inked = $true; break }
                    }
                    if ($inked) { break }
                }
                Assert $inked "The $name preview misses ($($sample.X),$($sample.Y))."
            }
            Assert ($preview.GetPixel(5,5).A -eq 0) "The $name preview changed pixels outside its area."
        } finally {
            $collection.CurrentMouseButton = [Windows.Forms.MouseButtons]::None
            $preview.Dispose()
        }
    }
    Check-ShapePreview 'line' 1 @([Drawing.Point]::new(70,55), [Drawing.Point]::new(140,105), [Drawing.Point]::new(210,155))
    Check-ShapePreview 'rectangle' 2 @([Drawing.Point]::new(140,55), [Drawing.Point]::new(210,105), [Drawing.Point]::new(140,155), [Drawing.Point]::new(70,105))
    Check-ShapePreview 'ellipse' 3 @([Drawing.Point]::new(140,55), [Drawing.Point]::new(210,105), [Drawing.Point]::new(140,155), [Drawing.Point]::new(70,105))
    Check-ShapePreview 'arrow' 5 @([Drawing.Point]::new(70,55), [Drawing.Point]::new(140,105), [Drawing.Point]::new(210,155))
    Check-ShapePreview 'centered rectangle' 2 @([Drawing.Point]::new(70,105), [Drawing.Point]::new(140,55), [Drawing.Point]::new(210,105)) -FromCenter
    Check-ShapePreview 'centered ellipse' 3 @([Drawing.Point]::new(70,105), [Drawing.Point]::new(140,55), [Drawing.Point]::new(210,105)) -FromCenter
    [void]$selector.Invoke($collection, [object[]]@([int]1, [int]0))
    $edge = [Drawing.Bitmap]::new(180, 120, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $g = [Drawing.Graphics]::FromImage($edge)
        try { $display.DrawCustomOnGraphic($g, 25, 30, 145, 82) } finally { $g.Dispose() }
        $antialiasPixels = 0
        for ($y=45; $y -le 68; $y++) {
            for ($x=65; $x -le 100; $x++) {
                $alpha = $edge.GetPixel($x, $y).A
                if ($alpha -gt 0 -and $alpha -lt 255) { $antialiasPixels++ }
            }
        }
        Assert ($antialiasPixels -gt 10) 'The diagonal preview lost its smoothed edges.'
    } finally { $edge.Dispose() }
    $lineCreator = $collection.GetType().GetMethod('AddLineStroke', $layoutFlags)
    $committedLine = $lineCreator.Invoke($collection, [object[]]@([int]70, [int]55, [int]210, [int]155))
    $root.SnapshotBasePath = $config
    $previousSnapshotMode = $root.StrokesOnlySnapshot
    $root.StrokesOnlySnapshot = $true
    try {
        $linePng = Join-Path $config 'native-dpi-line.png'
        $display.SnapShot([Drawing.Rectangle]::new($display.Left,$display.Top,300,230), $linePng)
        $capture = [Drawing.Bitmap]::new($linePng)
        try {
            $endAlpha = 0
            for ($y=151; $y -le 158; $y++) {
                for ($x=206; $x -le 213; $x++) {
                    $endAlpha = [Math]::Max($endAlpha, $capture.GetPixel($x,$y).A)
                }
            }
            Assert ($endAlpha -gt 128) 'The captured stroke was scaled away from its on-screen endpoint.'
        } finally { $capture.Dispose() }
    } finally {
        $root.StrokesOnlySnapshot = $previousSnapshotMode
        $collection.IC.Ink.DeleteStroke($committedLine)
    }
    [void]$selector.Invoke($collection, [object[]]@([int]0, [int]0))

    ( $bar.Controls.Find('Azul', $true)[0] ).PerformClick()
    Assert ($collection.IC.DefaultDrawingAttributes.Color.ToArgb() -eq [Drawing.Color]::DodgerBlue.ToArgb()) 'The direct blue swatch did not change the ink.'
    $chosenColor = [Drawing.Color]::FromArgb(92, 42, 142)
    $customPen = $collection.GetType().GetMethod('UseClassroomCustomColor', $layoutFlags)
    [void]$customPen.Invoke($collection, [object[]]@($chosenColor))
    Assert ($collection.IC.DefaultDrawingAttributes.Color.ToArgb() -eq $chosenColor.ToArgb()) 'The custom color was not applied.'
    ($bar.Controls.Find('Cursor', $true)[0]).PerformClick()
    ($bar.Controls.Find('Lápiz', $true)[0]).PerformClick()
    Assert ($collection.IC.DefaultDrawingAttributes.Color.ToArgb() -eq $chosenColor.ToArgb()) 'The custom ink color was lost on return from Cursor.'
    $collection.SetClassroomSurface($dark)
    Assert ($collection.IC.DefaultDrawingAttributes.Color.ToArgb() -eq $chosenColor.ToArgb()) 'Switching surface altered a literal custom color.'
    $legacy = $collection.IC.Ink.CreateStroke([Drawing.Point[]]@([Drawing.Point]::new(50,50),[Drawing.Point]::new(200,120)))
    $legacy.DrawingAttributes.Color = [Drawing.Color]::FromArgb(255,80,100)
    $legacy.ExtendedProperties.Add([Guid]'febd09c3-541f-4149-8ef0-b4e0b0398cac', [int]0) | Out-Null
    $paletteType = $assembly.GetType('gInk.ClassroomPalette')
    $resolveColor = $paletteType.GetMethod('DisplayColor')
    Assert ($resolveColor.Invoke($null, [object[]]@($legacy,$desk)).ToArgb() -eq $legacy.DrawingAttributes.Color.ToArgb()) 'Opening a previous desktop stroke changed its existing color.'
    Assert ($resolveColor.Invoke($null, [object[]]@($legacy,$dark)).ToArgb() -ne $legacy.DrawingAttributes.Color.ToArgb()) 'A previous desktop stroke no longer adapts to the dark board.'
    $collection.IC.Ink.DeleteStroke($legacy)
    $collection.SetClassroomSurface($dark)
    $collection.UseClassroomPen(0, $false)
    Assert (!$assembly.GetType('gInk.Root').GetField('MeasureWhileDrawing').GetValue($null)) 'Measurement overlays are enabled by default.'
    $metrics = New-Object Microsoft.Ink.TabletPropertyMetrics
    $metrics.Minimum = 0
    $metrics.Maximum = 4096
    $metrics.Resolution = 1
    $metrics.Units = [Microsoft.Ink.TabletPropertyMetricUnit]::Default
    $description = New-Object Microsoft.Ink.TabletPropertyDescriptionCollection
    foreach ($id in @([Microsoft.Ink.PacketProperty]::X, [Microsoft.Ink.PacketProperty]::Y, [Microsoft.Ink.PacketProperty]::NormalPressure)) {
        [void]$description.Add([Microsoft.Ink.TabletPropertyDescription]::new($id, $metrics))
    }
    $packets = [int[]]@(200, 200, 400, 900, 500, 3000, 1800, 900, 1200)
    $stroke = $collection.IC.Ink.CreateStroke($packets, $description)
    $stroke.DrawingAttributes = $collection.IC.DefaultDrawingAttributes.Clone()
    $palette = $assembly.GetType('gInk.ClassroomPalette')
    $palette.GetMethod('MarkStroke').Invoke($null, [object[]]@($stroke))
    $saved = Join-Path $config 'classroom.strokes.txt'
    $collection.SaveStrokes($saved)
    Assert (Test-Path -LiteralPath $saved) 'The stroke file was not saved.'
    $darkInk = $stroke.DrawingAttributes.Color.ToArgb()
    $flags = [Reflection.BindingFlags]'Instance,NonPublic'
    [void]$collection.GetType().GetMethod('SaveUndoStrokes', $flags).Invoke($collection, $null)
    $history = $root.UndoP
    $collection.SetClassroomSurface($white)
    Assert ($collection.IC.Ink.Strokes.Count -eq 1 -and !$stroke.Deleted) 'The mode switch edited ink.'
    Assert ($root.UndoP -eq $history) 'The mode switch added an undo checkpoint.'
    Assert ($stroke.DrawingAttributes.Color.ToArgb() -eq $darkInk) 'The mode switch rewrote stored color.'
    Assert ($collection.IC.DefaultDrawingAttributes.Color.ToArgb() -ne $darkInk) 'The palette did not adapt.'
    Assert ($palette.GetMethod('DisplayColor').Invoke($null, [object[]]@($stroke, $white)).ToArgb() -ne $darkInk) 'Existing palette ink did not adapt.'
    foreach ($pair in @(@($white, '#FAFCFF'), @($dark, '#141D29'))) {
        $collection.SetClassroomSurface($pair[0])
        $bitmap = [Drawing.Bitmap]::new(60, 60)
        try {
            $root.FormDisplay.DrawStrokes($bitmap, $false)
            $expected = [Drawing.ColorTranslator]::FromHtml($pair[1])
            Assert ($bitmap.GetPixel(0, 0).ToArgb() -eq $expected.ToArgb()) 'The snapshot did not use the board background.'
        } finally { $bitmap.Dispose() }
    }
    $root.UndoInk()
    Assert ($collection.IC.Ink.Strokes.Count -eq 0) 'Undo did not remove the last stroke.'
    $root.RedoInk()
    Assert ($collection.IC.Ink.Strokes.Count -eq 1) 'Redo did not restore the last stroke.'
    $collection.IC.Ink.DeleteStrokes()
    $collection.LoadStrokes($saved)
    Assert ($collection.IC.Ink.Strokes.Count -eq 1) 'The saved stroke could not be reopened.'
    $loaded = $collection.IC.Ink.Strokes[0]
    Assert (($loaded.GetPacketData() -join ',') -eq ($packets -join ',')) 'The stroke file lost pressure packets.'
    Assert ($loaded.PacketDescription -contains [Microsoft.Ink.PacketProperty]::NormalPressure) 'Pressure metadata was not restored.'
    Assert ($loaded.DrawingAttributes.Color.ToArgb() -eq $darkInk) 'Reopening changed the stored color.'
    Assert ($palette.GetMethod('DisplayColor').Invoke($null, [object[]]@($loaded, $white)).ToArgb() -ne $darkInk) 'Reopening lost the adaptive color.'
    $collection.SetClassroomSurface($white)
    $root.SnapshotBasePath = $config
    $snapshot = Join-Path $config 'board.png'
    $display = $root.FormDisplay
    $display.SnapShot([Drawing.Rectangle]::new($display.Left + 100, $display.Top + 100, 120, 80), $snapshot)
    $snapshotImage = [Drawing.Bitmap]::new($snapshot)
    try {
        Assert ($snapshotImage.Width -eq 120 -and $snapshotImage.Height -eq 80) 'The captured board region changed size.'
        Assert ($snapshotImage.GetPixel(0, 0).ToArgb() -eq [Drawing.ColorTranslator]::FromHtml('#FAFCFF').ToArgb()) 'The PNG did not capture the board.'
    } finally { $snapshotImage.Dispose() }

    $collection.SetClassroomSurface($desk)
    Assert ($collection.IC.Ink.Strokes.Count -eq 1) 'Returning to the desktop removed a stroke.'
    $toolbar = $root.ClassroomBar
    Assert ($toolbar.Visible) 'The classroom toolbar is not visible.'
    function Get-Button($name) { $toolbar.Controls.Find($name, $true)[0] }
    foreach ($name in @('Escritorio', 'Oscura', 'Blanca', 'Cursor', 'Lápiz', 'Resaltar', 'Borrador', 'Formas', 'Texto', 'Deshacer', 'Más', 'Ayuda')) {
        Assert ($null -ne (Get-Button $name)) "Missing control: $name"
    }
    (Get-Button 'Blanca').PerformClick()
    Assert ($collection.ClassroomMode -eq $white) 'The white board button did not select the white board.'
    (Get-Button 'Cursor').PerformClick()
    Assert ($root.PointerMode -and $collection.ClassroomMode -eq $desk -and $toolbar.Visible) 'Pointer did not make the desktop accessible.'
    $styleMethod = $collection.GetType().GetMethod('GetWindowLong', [Reflection.BindingFlags]'Static,NonPublic')
    $style = $styleMethod.Invoke($null, [object[]]@($collection.Handle, -20))
    Assert (($style -band 0x20) -eq 0x20) 'The input window did not become click-through.'
    (Get-Button 'Lápiz').PerformClick()
    $style = $styleMethod.Invoke($null, [object[]]@($collection.Handle, -20))
    Assert (($style -band 0x20) -eq 0) 'The input window still allows clicks through while drawing.'
    Assert (!$root.PointerMode -and $root.ToolSelected -eq 0) 'Pencil did not return to freehand input.'
    $collection.SetClassroomSurface($desk)
    $collection.UseClassroomPen(0, $false)
    [Windows.Forms.Application]::DoEvents()
    if ($VisualOutput) {
        $image = [Drawing.Bitmap]::new($toolbar.Width, $toolbar.Height)
        try {
            $toolbar.DrawToBitmap($image, [Drawing.Rectangle]::new(0, 0, $toolbar.Width, $toolbar.Height))
            $image.Save($VisualOutput, [Drawing.Imaging.ImageFormat]::Png)
        } finally { $image.Dispose() }
    }
    $work = [Windows.Forms.Screen]::FromRectangle($toolbar.Bounds).WorkingArea
    Assert ($work.Right - $toolbar.Right -lt 35 -and $work.Bottom - $toolbar.Bottom -lt 35) 'The toolbar does not start in the lower-right corner.'
    $wideSize = $toolbar.Size
    $orientation = Get-Button 'Cambiar orientación'
    Assert ($null -ne $orientation) 'Missing horizontal/vertical switch.'
    $orientation.PerformClick()
    Assert ($toolbar.Height -gt $wideSize.Height -and $toolbar.Width -lt 100) 'The vertical toolbar is not narrow.'
    Assert ((Get-Button 'Blanca').Visible -and (Get-Button 'Lápiz').Visible) 'The vertical toolbar lost essential controls.'
    (Get-Button 'Blanca').PerformClick()
    Assert ($collection.ClassroomMode -eq $white) 'The vertical toolbar cannot switch boards.'
    if ($VisualOutput) {
        $verticalImage = [Drawing.Bitmap]::new($toolbar.Width, $toolbar.Height)
        try {
            $toolbar.DrawToBitmap($verticalImage, [Drawing.Rectangle]::new(0, 0, $toolbar.Width, $toolbar.Height))
            $verticalImage.Save(([IO.Path]::ChangeExtension($VisualOutput, 'vertical.png')), [Drawing.Imaging.ImageFormat]::Png)
        } finally { $verticalImage.Dispose() }
    }
    $orientation.PerformClick()
    Assert ($toolbar.Size -eq $wideSize) 'The toolbar did not return to the horizontal layout.'
    $expandedWidth = $toolbar.Width
    (Get-Button 'Minimizar barra').PerformClick()
    Assert ($toolbar.Width -lt $expandedWidth -and (Get-Button 'Aula Ink').Visible) 'The toolbar did not collapse.'
    (Get-Button 'Aula Ink').PerformClick()
    Assert ($toolbar.Width -eq $expandedWidth -and (Get-Button 'Lápiz').Visible) 'The toolbar did not expand.'
    $filter = [Activator]::CreateInstance($assembly.GetType('gInk.TestMessageFilter'), [object[]]@($root))
    $message = [Windows.Forms.Message]::Create([IntPtr]::Zero, 0x0312, [IntPtr]::Zero, [IntPtr]::Zero)
    [void]$filter.PreFilterMessage([ref]$message)
    Assert (!$toolbar.Visible -and $collection.Visible) 'The hotkey did not hide only the toolbar.'
    [void]$filter.PreFilterMessage([ref]$message)
    Assert ($toolbar.Visible) 'The same hotkey did not restore the toolbar.'
    [void]$root.GetType().GetMethod('UseLegacyToolbar', $flags).Invoke($root, [object[]]@($true))
    Assert (!$toolbar.Visible -and $collection.gpButtons.Visible) 'The original toolbar could not be opened.'
    [void]$root.GetType().GetMethod('UseLegacyToolbar', $flags).Invoke($root, [object[]]@($false))
    Assert ($toolbar.Visible -and !$collection.gpButtons.Visible) 'The original toolbar overlapped Aula Ink.'
    $root.StopInk()
    Assert (!$toolbar.Visible) 'The toolbar was left on the screen.'
    $root.StartInk()
    Assert ($root.ClassroomBar.Visible) 'The toolbar did not reopen.'
    $root.ReinitForms = $true
    [void]$root.GetType().GetMethod('OpenClassroomOptions', $flags).Invoke($root, $null)
    Assert ($root.FormOptions.Visible) 'Opening Settings after reinitialization failed.'
    $root.FormOptions.Hide()
    $root.StartInk()
    Assert ($root.ClassroomBar.Visible) 'The toolbar did not return after Settings.'
    $root.StopInk()
    Assert ($null -eq $root.FormCollection) 'Canvas reinitialization did not release the previous canvas.'
    $root.StartInk()
    Assert ($root.ClassroomBar.Visible) 'A recreated canvas lost the toolbar.'
    $root.ReinitForms = $false
    'PASS: shape previews and antialiasing, drawing measurements off, compact right-aligned toolbar, black startup ink, direct and custom colors, launcher off, surface switching, adaptive ink, round-trip with synthetic pressure, PNG capture, pointer, orientation, collapse, shortcut, undo/redo, original toolbar, settings with reinitialization, and restart'
} finally {
    if ($root.FormCollection -and $root.FormCollection.Visible) { $root.StopInk() }
    $root.trayIcon.Dispose()
}

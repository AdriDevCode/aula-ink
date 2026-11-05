param([Parameter(Mandatory=$true)][string]$Executable,[switch]$RequireNative,[int]$Frames=140,[int]$SampleHz=240)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class AulaPerfNative {
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern uint GetGuiResources(IntPtr process, uint kind);
}
'@
[AulaPerfNative]::SetThreadDpiAwarenessContext([IntPtr](-4)) | Out-Null
[Windows.Forms.Application]::SetUnhandledExceptionMode([Windows.Forms.UnhandledExceptionMode]::ThrowException)
$bin = Split-Path -Parent (Resolve-Path -LiteralPath $Executable).Path
[void][Reflection.Assembly]::LoadFrom((Join-Path $bin 'Microsoft.Ink.dll'))
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path)
$instance = [Reflection.BindingFlags]'Instance,NonPublic'
$config = Join-Path ([IO.Path]::GetTempPath()) ('AulaPerf-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory $config)
Get-ChildItem -LiteralPath $bin -File | Where-Object Extension -In '.ini','.png','.apng','.gif','.ico' | Copy-Item -Destination $config
$program = $assembly.GetType('gInk.Program')
$program.GetField('ProgramFolder').SetValue($null, $bin.Replace('\', '/') + '/')
$program.GetField('RunningFolder').SetValue($null, $config.Replace('\', '/') + '/')
$root = [Activator]::CreateInstance($assembly.GetType('gInk.Root'))
$root.AlwaysHideToolbar = $true
$root.DirectX = $false
$desk = [Enum]::Parse($assembly.GetType('gInk.ClassroomSurface'), 'Desktop')
$root.GetType().GetField('Surface', $instance).SetValue($root, $desk)
try {
    $root.StartInk()
    $collection = $root.FormCollection
    $display = $root.FormDisplay
    $root.Pointer()
    [Windows.Forms.Application]::DoEvents()
    # Keep the benchmark preview outside the visible desktop. The full-sized native
    # surfaces are still copied and submitted, with no mouse or clipboard interaction.
    $display.Left = [Windows.Forms.SystemInformation]::VirtualScreen.Left - $display.Width - 20
    $display.Top = [Windows.Forms.SystemInformation]::VirtualScreen.Top
    $root.UnPointer()
    $collection.ToThrough()
    $process = [Diagnostics.Process]::GetCurrentProcess()
    $timing = [Diagnostics.Stopwatch]::StartNew()
    $ticks = 0
    $tick = [EventHandler]{ $script:ticks++ }
    $display.timer1.add_Tick($tick)
    $idleBefore = $process.TotalProcessorTime.TotalMilliseconds
    while ($timing.Elapsed.TotalSeconds -lt 2) {
        [Windows.Forms.Application]::DoEvents()
        [Threading.Thread]::Sleep(2)
    }
    $idleElapsed = $timing.Elapsed.TotalMilliseconds
    $process.Refresh()
    $idleCpu = ($process.TotalProcessorTime.TotalMilliseconds - $idleBefore) / $idleElapsed * 100 / [Environment]::ProcessorCount
    $display.timer1.remove_Tick($tick)

    $render = $display.GetType().GetMethod('RenderFreehandFrame', $instance)
    if ($RequireNative -and !$render) { throw 'The optimized freehand frame path is missing.' }
    $collection.IC.Ink.DeleteStrokes()
    $stroke = $collection.IC.Ink.CreateStroke([Drawing.Point[]]@([Drawing.Point]::new(200,200), [Drawing.Point]::new(1000,1000)))
    $stroke.DrawingAttributes = $collection.IC.DefaultDrawingAttributes.Clone()
    $stroke.DrawingAttributes.Width = 120
    $methods = $display.GetType()
    $baseDc = $methods.GetField('canvusDc', $instance).GetValue($display)
    $outDc = $methods.GetField('OutcanvusDc', $instance).GetValue($display)
    $display.ClearCanvus()
    $display.UpdateFormDisplay($true, $false)
    $samples = [Collections.Generic.List[double]]::new()
    $partialFrames = 0
    for ($i=0; $i -lt $Frames; $i++) {
        $stroke.SetPoint(1, [Drawing.Point]::new(3500 + ($i % 55) * 28, 2100 + ($i % 39) * 36))
        $start = [Diagnostics.Stopwatch]::GetTimestamp()
        if ($render) {
            if ($render.Invoke($display, [object[]]@($stroke))) { $partialFrames++ }
        } else {
            [void]$methods::BitBlt($outDc, 0, 0, $display.Width, $display.Height, $baseDc, 0, 0, 0x00CC0020)
            $display.DrawOneStroke($display.gOutCanvus, $stroke, $stroke.DrawingAttributes, $null)
            $display.UpdateFormDisplay($true, $true)
        }
        $cost = ([Diagnostics.Stopwatch]::GetTimestamp() - $start) * 1000.0 / [Diagnostics.Stopwatch]::Frequency
        if ($i -ge 10) { $samples.Add($cost) }
    }
    $samples.Sort()
    $scheduledHz = $null
    $targetHz = $null
    $observedSampleHz = $null
    if ($render) {
        if ($RequireNative -and $partialFrames -ne $Frames) { throw 'Windows rejected a partial update.' }
        $reset = $methods.GetMethod('ResetFreehandPreview', $instance)
        $submit = $methods.GetMethod('TryPresentFreehandStroke', $instance)
        $period = $methods.GetField('previewInterval', $instance).GetValue($display)
        $targetHz = [Math]::Round([Diagnostics.Stopwatch]::Frequency / $period, 1)
        $samplesToReplay = @(
            for ($i=0; $i -lt 19; $i++) {
                $sample = $collection.IC.Ink.CreateStroke([Drawing.Point[]]@(
                    [Drawing.Point]::new(200,200), [Drawing.Point]::new(3400 + $i * 15,2100 + $i * 20)))
                $sample.DrawingAttributes = $stroke.DrawingAttributes.Clone()
                $sample
            }
        )
        [void]$reset.Invoke($display, $null)
        $cadence = [Diagnostics.Stopwatch]::StartNew()
        $shown = 0
        for ($i=0; $i -lt $SampleHz * 2; $i++) {
            $due = $i * 1000.0 / $SampleHz
            # Two seconds of CPU-paced input avoid coarse Sleep/WM_TIMER quantization.
            while ($cadence.Elapsed.TotalMilliseconds -lt $due) { [Threading.Thread]::SpinWait(100) }
            if ($submit.Invoke($display, [object[]]@($samplesToReplay[$i % $samplesToReplay.Count]))) { $shown++ }
        }
        $elapsed = $cadence.Elapsed.TotalSeconds
        $scheduledHz = [Math]::Round($shown / $elapsed, 1)
        $observedSampleHz = [Math]::Round($SampleHz * 2 / $elapsed, 1)
    }
    [GC]::Collect()
    [GC]::WaitForPendingFinalizers()
    $process.Refresh()
    $gdiBefore = [AulaPerfNative]::GetGuiResources($process.Handle, 0)
    for ($i=0; $i -lt 6; $i++) { $root.StopInk(); $root.StartInk() }
    [GC]::Collect()
    [GC]::WaitForPendingFinalizers()
    $process.Refresh()
    $gdiAfter = [AulaPerfNative]::GetGuiResources($process.Handle, 0)
    [pscustomobject]@{
        dpi = [AulaPerfNative]::GetDpiForWindow($display.Handle)
        canvas = "$($display.Width)x$($display.Height)"
        idleCpuPct = [Math]::Round($idleCpu, 2)
        legacyTimerHz = [Math]::Round($ticks * 1000 / $idleElapsed, 1)
        renderMedianMs = [Math]::Round($samples[[int]($samples.Count * 0.50)], 2)
        renderP95Ms = [Math]::Round($samples[[int]($samples.Count * 0.95)], 2)
        partialFrames = $partialFrames
        targetHz = $targetHz
        submittedHzAtSyntheticInput = $scheduledHz
        syntheticInputHz = $observedSampleHz
        privateMemoryMiB = [Math]::Round($process.PrivateMemorySize64 / 1MB, 1)
        gdiHandlesAddedAfterSixRestarts = [int]$gdiAfter - [int]$gdiBefore
    } | ConvertTo-Json -Compress
} finally {
    if ($root.FormCollection -and $root.FormCollection.Visible) { $root.StopInk() }
    $root.trayIcon.Dispose()
}

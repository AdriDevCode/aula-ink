param([string]$FrameworkRoot)
$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot
$assets = Join-Path $repo 'ppInk'
$programFiles32 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
$vswhere = Join-Path $programFiles32 'Microsoft Visual Studio\Installer\vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere)) { throw 'Se necesita Visual Studio Build Tools con MSBuild.' }
$msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (!$msbuild) { throw 'No se encontró MSBuild.' }

if (!$FrameworkRoot) {
    $installed = Join-Path $programFiles32 'Reference Assemblies\Microsoft\Framework'
    if (Test-Path -LiteralPath (Join-Path $installed '.NETFramework\v4.8\mscorlib.dll')) {
        $FrameworkRoot = $installed
    } else {
        $FrameworkRoot = Join-Path $repo 'build\ref-net48\build'
        if (!(Test-Path -LiteralPath (Join-Path $FrameworkRoot '.NETFramework\v4.8\mscorlib.dll'))) {
            $archive = Join-Path $repo 'build\ref-net48.zip'
            [void](New-Item -ItemType Directory -Force (Split-Path -Parent $archive))
            Invoke-WebRequest -UseBasicParsing -Uri 'https://api.nuget.org/v3-flatcontainer/microsoft.netframework.referenceassemblies.net48/1.0.3/microsoft.netframework.referenceassemblies.net48.1.0.3.nupkg' -OutFile $archive
            Expand-Archive -LiteralPath $archive -DestinationPath (Split-Path -Parent $FrameworkRoot) -Force
        }
    }
}

$version = '0.1.10'
$release = Join-Path $repo 'release'
$folder = Join-Path $release "AulaInk-$version-x64"
[void](New-Item -ItemType Directory -Force $folder)
& $msbuild (Join-Path $repo 'src\ppInk.csproj') /m /nologo /v:minimal /p:Configuration=Release /p:Platform=x64 "/p:TargetFrameworkRootPath=$FrameworkRoot\" "/p:ReferencePath=$assets" "/p:OutDir=$folder" /p:PreBuildEvent= /p:PostBuildEvent= /p:DebugType=None /p:DebugSymbols=false /p:ResolveAssemblyReferencesFindRelatedFiles=false
if ($LASTEXITCODE -ne 0) { throw "MSBuild terminó con código $LASTEXITCODE." }

Get-ChildItem -LiteralPath $assets -File | Where-Object {
    $_.Extension -in '.ini','.png','.apng','.gif','.ico'
} |
    Copy-Item -Destination $folder
foreach ($name in @('Microsoft.Ink.dll','Cyotek.Windows.Forms.ColorPicker.dll','GameOverlay.dll','SharpDX.dll','SharpDX.DXGI.dll','SharpDX.Direct2D1.dll')) {
    Copy-Item -LiteralPath (Join-Path $assets $name) -Destination $folder
}
Copy-Item -LiteralPath (Join-Path $assets 'lang') -Destination $folder -Recurse -Force
Copy-Item -LiteralPath (Join-Path $repo 'license.txt'), (Join-Path $repo 'ABRIR-AULA-INK.txt') -Destination $folder
foreach ($name in @('defaults.ini', 'config.ini')) {
    $file = Join-Path $folder $name
    $ini = Get-Content -LiteralPath $file -Raw
    $ini = $ini -replace '(?mi)^Language_File\s*=[^\r\n]*','Language_File = es'
    $ini = $ini -replace '(?mi)^RESTServer_Url\s*=[^\r\n]*','RESTServer_Url ='
    $ini = $ini -replace '(?mi)^Close_On_Snap\s*=[^\r\n]*','Close_On_Snap = False'
    if ($ini -match '(?mi)^Measure_While_Drawing\s*=') {
        $ini = $ini -replace '(?mi)^Measure_While_Drawing\s*=[^\r\n]*','Measure_While_Drawing = False'
    } else {
        $ini = $ini.TrimEnd() + [Environment]::NewLine + 'Measure_While_Drawing = False' + [Environment]::NewLine
    }
    # Disable the legacy launcher in the portable defaults. Running copies keep their own INI.
    $ini = $ini -replace '(?mi)^(Window_POS\s*=\s*-?\d+\s*,\s*-?\d+\s*,\s*\d+\s*,\s*)-?(\d+)', '$1-$2'
    $ini = $ini.Replace('%USERPROFILE%/Pictures/gInk/', '%USERPROFILE%/Pictures/Aula Ink/')
    Set-Content -LiteralPath $file -Value $ini -Encoding utf8 -NoNewline
}
$zip = "$folder.zip"
Compress-Archive -LiteralPath $folder -DestinationPath $zip -Force
Write-Output "Ejecutable: $folder\AulaInk.exe"
Write-Output "Archivo portable: $zip"

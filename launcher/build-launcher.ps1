$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root 'out'
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }

$src = Join-Path $PSScriptRoot 'Program.cs'
$ico = Join-Path $PSScriptRoot 'app.ico'
$outExe = Join-Path $outDir 'Nro2Launcher.exe'

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    '/utf8output',
    ("/out:" + $outExe),
    ("/lib:" + $fw),
    '/r:System.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.IO.Compression.dll',
    '/r:System.IO.Compression.FileSystem.dll',
    '/r:System.Web.Extensions.dll'
)
if (Test-Path $ico) {
    $argsList += ("/win32icon:" + $ico)
}
$argsList += $src

& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
Get-Item $outExe | Select-Object FullName,Length
Get-FileHash $outExe -Algorithm SHA256

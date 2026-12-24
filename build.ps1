$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$iconPath = Join-Path $root "assets\app.ico"
$pngIconPath = Join-Path $root "assets\app_icon.png"
if (-not (Test-Path $iconPath)) {
    powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "scripts\generate_icon.ps1")
}

$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$outExe = Join-Path $root "FixCursor.exe"
$manifestPath = Join-Path $root "app.manifest"
$sources = Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/utf8output",
    "/codepage:65001",
    "/out:$outExe",
    "/win32icon:$iconPath",
    "/win32manifest:$manifestPath",
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Xaml.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll"
)
if (Test-Path $pngIconPath) {
    $argsList += "/resource:$pngIconPath,FixCursor.app_icon.png"
}
$argsList += $sources

Write-Host "Building FixCursor.exe..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$info = Get-Item $outExe
Write-Host ("Build succeeded: {0} ({1:N0} bytes)" -f $info.FullName, $info.Length)

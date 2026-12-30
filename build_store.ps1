param(
    [string]$PackageName = "AppCraft.FixCursor",
    [string]$Publisher = "CN=AppCraft",
    [string]$PublisherDisplayName = "App Craft",
    [string]$Version = "1.1.1.0"
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fw "csc.exe"
$wpfDir = Join-Path $fw "WPF"
$winMetaDir = "C:\Windows\System32\WinMetadata"

if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }
$foundWinmd = Join-Path $winMetaDir "Windows.Foundation.winmd"
$appModelWinmd = Join-Path $winMetaDir "Windows.ApplicationModel.winmd"
if (-not (Test-Path $foundWinmd) -or -not (Test-Path $appModelWinmd)) {
    throw "Windows WinMetadata (.winmd) not found under $winMetaDir"
}

$storeDir = Join-Path $root "store"
$stagingDir = Join-Path $storeDir "staging"
$stagingAssetsDir = Join-Path $stagingDir "Assets"
$listingDir = Join-Path $storeDir "listing"
$distDir = Join-Path $root "dist"

if (Test-Path $stagingDir) { Remove-Item $stagingDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stagingAssetsDir, $listingDir, $distDir | Out-Null

# 1. Build Store-flavored FixCursor.exe (/define:STORE_BUILD)
$iconPath = Join-Path $root "assets\app.ico"
$pngIconPath = Join-Path $root "assets\app_icon.png"
$manifestPath = Join-Path $root "app.manifest"
$outExe = Join-Path $stagingDir "FixCursor.exe"
$sources = Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/utf8output",
    "/codepage:65001",
    "/define:STORE_BUILD",
    "/out:$outExe",
    "/win32icon:$iconPath",
    "/win32manifest:$manifestPath",
    "/r:$fw\System.dll",
    "/r:$fw\System.Core.dll",
    "/r:$fw\System.Runtime.dll",
    "/r:$fw\System.Drawing.dll",
    "/r:$fw\System.Windows.Forms.dll",
    "/r:$fw\System.Xaml.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$foundWinmd",
    "/r:$appModelWinmd"
)
if (Test-Path $pngIconPath) {
    $argsList += "/resource:$pngIconPath,FixCursor.app_icon.png"
}
$argsList += $sources

Write-Host "Building Store edition FixCursor.exe (STORE_BUILD)..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Store compilation failed with exit code $LASTEXITCODE"
}
Write-Host ("Built Store EXE: {0} ({1:N0} bytes)" -f $outExe, (Get-Item $outExe).Length)

# 2. Generate crisp MSIX tile & Store listing PNG assets from assets\app_icon.png
Add-Type -AssemblyName System.Drawing
function New-ResizedIcon {
    param([string]$Src, [string]$Dst, [int]$W, [int]$H, [int]$IconSize)
    $srcImg = [System.Drawing.Image]::FromFile($Src)
    try {
        $bmp = New-Object System.Drawing.Bitmap($W, $H, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.Clear([System.Drawing.Color]::Transparent)
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $x = [int][Math]::Floor(($W - $IconSize) / 2)
        $y = [int][Math]::Floor(($H - $IconSize) / 2)
        $g.DrawImage($srcImg, $x, $y, $IconSize, $IconSize)
        $g.Dispose()
        $bmp.Save($Dst, [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
    } finally {
        $srcImg.Dispose()
    }
}

Write-Host "Generating MSIX visual assets..."
New-ResizedIcon -Src $pngIconPath -Dst (Join-Path $stagingAssetsDir "StoreLogo.png") -W 50 -H 50 -IconSize 46
New-ResizedIcon -Src $pngIconPath -Dst (Join-Path $stagingAssetsDir "Square44x44Logo.png") -W 44 -H 44 -IconSize 40
New-ResizedIcon -Src $pngIconPath -Dst (Join-Path $stagingAssetsDir "Square150x150Logo.png") -W 150 -H 150 -IconSize 110
New-ResizedIcon -Src $pngIconPath -Dst (Join-Path $stagingAssetsDir "Wide310x150Logo.png") -W 310 -H 150 -IconSize 110
New-ResizedIcon -Src $pngIconPath -Dst (Join-Path $listingDir "StoreIcon_300x300.png") -W 300 -H 300 -IconSize 270

# 3. Render AppxManifest.xml from template
$templatePath = Join-Path $storeDir "Package.appxmanifest.template"
$manifestOut = Join-Path $stagingDir "AppxManifest.xml"
$xml = Get-Content -Path $templatePath -Raw -Encoding UTF8
$xml = $xml.Replace("{{PACKAGE_NAME}}", $PackageName)
$xml = $xml.Replace("{{PUBLISHER}}", $Publisher)
$xml = $xml.Replace("{{PUBLISHER_DISPLAY_NAME}}", $PublisherDisplayName)
$xml = $xml.Replace("{{VERSION}}", $Version)
[System.IO.File]::WriteAllText($manifestOut, $xml, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "Generated AppxManifest.xml (Name=$PackageName, Publisher=$Publisher, Version=$Version)"

# 4. Locate or fetch official Microsoft.Windows.SDK.BuildTools (for makeappx.exe)
function Find-MakeAppx {
    $kitPaths = Get-ChildItem -Path "C:\Program Files (x86)\Windows Kits\10\bin" -Filter "makeappx.exe" -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match "\\x64\\" } |
        Sort-Object FullName -Descending
    if ($kitPaths) { return $kitPaths[0].FullName }

    $cacheRoot = Join-Path $env:LOCALAPPDATA "FixCursorBuildTools\sdk_buildtools"
    $cached = Get-ChildItem -Path $cacheRoot -Filter "makeappx.exe" -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match "\\x64\\" } |
        Sort-Object FullName -Descending
    if ($cached) { return $cached[0].FullName }

    Write-Host "Downloading official Microsoft.Windows.SDK.BuildTools for makeappx.exe..."
    New-Item -ItemType Directory -Force -Path $cacheRoot | Out-Null
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $pkgVer = "10.0.26100.1742"
    $nupkgUrl = "https://api.nuget.org/v3-flatcontainer/microsoft.windows.sdk.buildtools/$pkgVer/microsoft.windows.sdk.buildtools.$pkgVer.nupkg"
    $nupkgPath = Join-Path $cacheRoot "sdk_buildtools.zip"
    Invoke-WebRequest -Uri $nupkgUrl -OutFile $nupkgPath -UseBasicParsing
    Expand-Archive -Path $nupkgPath -DestinationPath $cacheRoot -Force
    Remove-Item $nupkgPath -Force

    $found = Get-ChildItem -Path $cacheRoot -Filter "makeappx.exe" -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match "\\x64\\" } |
        Sort-Object FullName -Descending
    if (-not $found) { throw "makeappx.exe not found inside Microsoft.Windows.SDK.BuildTools" }
    return $found[0].FullName
}

$makeAppx = Find-MakeAppx
Write-Host "Using makeappx.exe: $makeAppx"

# 5. Pack .msix
$msixPath = Join-Path $distDir ("FixCursor_Store_{0}.msix" -f $Version)
if (Test-Path $msixPath) { Remove-Item $msixPath -Force }
& $makeAppx pack /d $stagingDir /p $msixPath /o
if ($LASTEXITCODE -ne 0) {
    throw "makeappx pack failed with exit code $LASTEXITCODE"
}

$msixInfo = Get-Item $msixPath
Write-Host ("MSIX build succeeded: {0} ({1:N0} bytes)" -f $msixInfo.FullName, $msixInfo.Length)

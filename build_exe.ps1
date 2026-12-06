param(
  [string]$OutExePath = ""
)

$ErrorActionPreference = "Stop"
$Root = $PSScriptRoot
$IconPath = Join-Path $Root "world.ico"
if (-not $OutExePath) { $OutExePath = Join-Path $Root "AntigravityWorld.exe" }

if (-not (Test-Path $IconPath)) {
  $makeIcon = Join-Path $Root "make_icon.ps1"
  if (Test-Path $makeIcon) {
    Write-Host "Generating world.ico..."
    powershell -NoProfile -ExecutionPolicy Bypass -File $makeIcon
  }
}

$cscCandidates = @(
  "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
  "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) {
  throw "Could not locate .NET Framework csc.exe on this system."
}

$outDir = Split-Path -Parent $OutExePath
if ($outDir) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }

# Pure native C# Windows executable (embeds only UI assets: index.html + world.ico; zero PowerShell dropper)
$cscArgs = @(
  "/nologo",
  "/optimize+",
  "/target:winexe",
  "/out:$OutExePath",
  "/reference:System.dll",
  "/reference:System.Core.dll",
  "/reference:System.Net.Http.dll",
  "/reference:System.Security.dll",
  "/reference:System.Web.dll",
  "/reference:System.Web.Extensions.dll",
  "/reference:System.Windows.Forms.dll"
)
if (Test-Path $IconPath) {
  $cscArgs += "/win32icon:$IconPath"
}

foreach ($asset in @("index.html", "world.ico", "hl_catalog.json")) {
  $ap = Join-Path $Root $asset
  if (Test-Path $ap) {
    $cscArgs += "/resource:$ap,$asset"
  }
}
$threeJs = Join-Path $Root "data\three.min.js"
if (Test-Path $threeJs) {
  $cscArgs += "/resource:$threeJs,three.min.js"
}

$csFiles = Get-ChildItem (Join-Path $Root "src") -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }
if (-not $csFiles -or $csFiles.Count -eq 0) {
  throw "No C# source files found under src\"
}
$cscArgs += $csFiles

& $csc @cscArgs
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $OutExePath)) {
  throw "Build failed with exit code $LASTEXITCODE"
}
$kb = [math]::Round(((Get-Item $OutExePath).Length / 1KB), 1)
Write-Host "BUILD_OK $OutExePath (${kb} KB, pure native C# desktop app)"

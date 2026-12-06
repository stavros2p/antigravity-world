param(
  [string]$OutExePath = ""
)

$ErrorActionPreference = "Stop"
$Root = $PSScriptRoot
$IconPath = Join-Path $Root "world.ico"
$LauncherCs = Join-Path $Root "Launcher.cs"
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

$cscArgs = @(
  "/nologo",
  "/optimize+",
  "/target:winexe",
  "/out:$OutExePath",
  "/reference:System.Windows.Forms.dll"
)
if (Test-Path $IconPath) {
  $cscArgs += "/win32icon:$IconPath"
}

foreach ($asset in @("Start-AntigravityWorld.ps1", "index.html", "relay-server.ps1", "world.ico")) {
  $ap = Join-Path $Root $asset
  if (Test-Path $ap) {
    $cscArgs += "/resource:$ap,$asset"
  }
}

$cscArgs += $LauncherCs

& $csc @cscArgs
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $OutExePath)) {
  throw "Build failed with exit code $LASTEXITCODE"
}
$kb = [math]::Round(((Get-Item $OutExePath).Length / 1KB), 1)
Write-Host "BUILD_OK $OutExePath (${kb} KB, standalone embedded runtime)"

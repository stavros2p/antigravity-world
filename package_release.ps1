$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$Root = $PSScriptRoot
$DistDir = Join-Path $Root "dist"
New-Item -ItemType Directory -Force -Path $DistDir | Out-Null

$StandaloneExe = Join-Path $DistDir "AntigravityWorld.exe"
powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Root "build_exe.ps1") -OutExePath $StandaloneExe
Copy-Item $StandaloneExe (Join-Path $Root "AntigravityWorld.exe") -Force

# Build clean portable Windows bundle inside an AntigravityWorld/ folder (never includes data/ user secrets)
$StageWinParent = Join-Path $DistDir "_stage_win"
if (Test-Path $StageWinParent) { Remove-Item -Recurse -Force $StageWinParent }
$StageWin = Join-Path $StageWinParent "AntigravityWorld"
New-Item -ItemType Directory -Force -Path $StageWin | Out-Null

$winFiles = @(
  "Start-AntigravityWorld.ps1",
  "index.html",
  "hl_catalog.json",
  "relay-server.ps1",
  "Launch Antigravity World.bat",
  "Launch Relay Server.bat",
  "world.ico",
  "README.md",
  "LICENSE",
  "SECURITY.md"
)
foreach ($f in $winFiles) {
  $src = Join-Path $Root $f
  if (Test-Path $src) { Copy-Item $src (Join-Path $StageWin $f) -Force }
}
Copy-Item $StandaloneExe (Join-Path $StageWin "AntigravityWorld.exe") -Force
if (Test-Path (Join-Path $Root "relay")) {
  Copy-Item (Join-Path $Root "relay") (Join-Path $StageWin "relay") -Recurse -Force
}

$WinZip = Join-Path $DistDir "AntigravityWorld-Win.zip"
if (Test-Path $WinZip) { Remove-Item $WinZip -Force }
[System.IO.Compression.ZipFile]::CreateFromDirectory($StageWin, $WinZip, [System.IO.Compression.CompressionLevel]::Optimal, $true)
Remove-Item -Recurse -Force $StageWinParent

# Build clean Linux / macOS bundle inside an AntigravityWorld-Linux/ folder (zero external dependencies, requires python3)
$StageLinParent = Join-Path $DistDir "_stage_linux"
if (Test-Path $StageLinParent) { Remove-Item -Recurse -Force $StageLinParent }
$StageLin = Join-Path $StageLinParent "AntigravityWorld-Linux"
New-Item -ItemType Directory -Force -Path $StageLin | Out-Null
foreach ($f in @("server.py", "Launch-Linux.sh", "Launch-Linux-Relay.sh", "index.html", "hl_catalog.json", "world.ico", "README.md", "LICENSE", "SECURITY.md")) {
  $src = Join-Path $Root $f
  if (Test-Path $src) { Copy-Item $src (Join-Path $StageLin $f) -Force }
}
if (Test-Path (Join-Path $Root "relay")) {
  Copy-Item (Join-Path $Root "relay") (Join-Path $StageLin "relay") -Recurse -Force
}
$LinZip = Join-Path $DistDir "AntigravityWorld-Linux.zip"
if (Test-Path $LinZip) { Remove-Item $LinZip -Force }
[System.IO.Compression.ZipFile]::CreateFromDirectory($StageLin, $LinZip, [System.IO.Compression.CompressionLevel]::Optimal, $true)
Remove-Item -Recurse -Force $StageLinParent

# Build clean GitHub-ready source archive (excludes data/, dist/, *.exe)
$StageSrc = Join-Path $DistDir "_stage_src"
if (Test-Path $StageSrc) { Remove-Item -Recurse -Force $StageSrc }
New-Item -ItemType Directory -Force -Path $StageSrc | Out-Null

$srcFiles = @(
  "Start-AntigravityWorld.ps1",
  "server.py",
  "Launch-Linux.sh",
  "Launch-Linux-Relay.sh",
  "index.html",
  "hl_catalog.json",
  "relay-server.ps1",
  "build_exe.ps1",
  "package_release.ps1",
  "make_icon.ps1",
  "Launch Antigravity World.bat",
  "Launch Relay Server.bat",
  "world.ico",
  ".gitignore",
  "README.md",
  "LICENSE",
  "SECURITY.md"
)
foreach ($f in $srcFiles) {
  $src = Join-Path $Root $f
  if (Test-Path $src) { Copy-Item $src (Join-Path $StageSrc $f) -Force }
}
if (Test-Path (Join-Path $Root "src")) {
  Copy-Item (Join-Path $Root "src") (Join-Path $StageSrc "src") -Recurse -Force
}
if (Test-Path (Join-Path $Root "relay")) {
  Copy-Item (Join-Path $Root "relay") (Join-Path $StageSrc "relay") -Recurse -Force
}
if (Test-Path (Join-Path $Root ".github")) {
  Copy-Item (Join-Path $Root ".github") (Join-Path $StageSrc ".github") -Recurse -Force
}

$SrcZip = Join-Path $DistDir "AntigravityWorld-GitHubSource.zip"
if (Test-Path $SrcZip) { Remove-Item $SrcZip -Force }
[System.IO.Compression.ZipFile]::CreateFromDirectory($StageSrc, $SrcZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Remove-Item -Recurse -Force $StageSrc

Write-Host "PACK_OK exe=$StandaloneExe winZip=$WinZip linZip=$LinZip srcZip=$SrcZip"

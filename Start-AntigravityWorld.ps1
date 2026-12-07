param(
  [switch]$SmokeTest,
  [switch]$CreateShortcutOnly,
  [switch]$EnableStartup
)

Add-Type -AssemblyName System.Web.Extensions, System.Net.Http, System.Security

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 -bor 3072

$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$DataDir = Join-Path $RootDir "data"
New-Item -ItemType Directory -Force -Path $DataDir | Out-Null

$ConfigPath = Join-Path $DataDir "config.json"
$MemoriesPath = Join-Path $DataDir "memories.json"
$ThreeCachePath = Join-Path $DataDir "three.min.js"
$HtmlPath = Join-Path $RootDir "index.html"
$IconPath = Join-Path $RootDir "world.ico"
$PortfolioCsvPath = Join-Path $DataDir "portfolio.csv"

$jss = New-Object System.Web.Script.Serialization.JavaScriptSerializer
$jss.MaxJsonLength = 8388608

function To-Json($obj) {
  return (ConvertTo-Json -InputObject $obj -Depth 10 -Compress)
}

function New-DesktopShortcut {
  try {
    $desktop = [Environment]::GetFolderPath("Desktop")
    if ([string]::IsNullOrWhiteSpace($desktop) -or -not (Test-Path $desktop)) {
      $desktop = Join-Path $env:USERPROFILE "Desktop"
    }
    $lnkPath = Join-Path $desktop "Antigravity World.lnk"
    $wsh = New-Object -ComObject WScript.Shell
    $sc = $wsh.CreateShortcut($lnkPath)
    $exePath = Join-Path $RootDir "AntigravityWorld.exe"
    if (Test-Path $exePath) {
      $sc.TargetPath = $exePath
      $sc.Arguments = ""
    } else {
      $sc.TargetPath = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
      $sc.Arguments = "-WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    }
    $sc.WorkingDirectory = $RootDir
    $sc.Description = "Antigravity's Little 3D Companion World"
    if (Test-Path $IconPath) { $sc.IconLocation = "$IconPath,0" }
    $sc.WindowStyle = 7
    $null = $sc.Save()
    return @{ ok = $true; path = [string]$lnkPath }
  } catch {
    return @{ ok = $false; error = [string]$_.Exception.Message }
  }
}

function Get-StartupShortcutPath {
  $startupDir = [Environment]::GetFolderPath("Startup")
  if ([string]::IsNullOrWhiteSpace($startupDir)) {
    $startupDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Startup"
  }
  return (Join-Path $startupDir "Antigravity World.lnk")
}

function Set-WindowsStartup([bool]$enable) {
  try {
    $lnkPath = Get-StartupShortcutPath
    if (-not $enable) {
      if (Test-Path $lnkPath) { Remove-Item -Force $lnkPath }
      return @{ ok = $true; enabled = $false; path = [string]$lnkPath }
    }
    $wsh = New-Object -ComObject WScript.Shell
    $sc = $wsh.CreateShortcut($lnkPath)
    $exePath = Join-Path $RootDir "AntigravityWorld.exe"
    if (Test-Path $exePath) {
      $sc.TargetPath = $exePath
      $sc.Arguments = ""
    } else {
      $sc.TargetPath = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
      $sc.Arguments = "-WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    }
    $sc.WorkingDirectory = $RootDir
    $sc.Description = "Launch Antigravity's Little World on Windows Startup"
    if (Test-Path $IconPath) { $sc.IconLocation = "$IconPath,0" }
    $sc.WindowStyle = 7
    $null = $sc.Save()
    return @{ ok = $true; enabled = $true; path = [string]$lnkPath }
  } catch {
    return @{ ok = $false; error = [string]$_.Exception.Message }
  }
}

if ($CreateShortcutOnly) {
  $r = New-DesktopShortcut
  Write-Output (To-Json $r)
  exit $(if ($r.ok) { 0 } else { 1 })
}

if ($EnableStartup) {
  $r = Set-WindowsStartup $true
  Write-Output (To-Json $r)
  exit $(if ($r.ok) { 0 } else { 1 })
}

if (-not (Test-Path $ConfigPath)) {
  $defaultCfg = @{ apiKey = ($env:GEMINI_API_KEY -as [string]); model = "gemini-3-flash-preview"; autonomySeconds = 150 }
  if ($null -eq $defaultCfg.apiKey) { $defaultCfg.apiKey = "" }
  [IO.File]::WriteAllText($ConfigPath, $jss.Serialize($defaultCfg), [Text.Encoding]::UTF8)
} else {
  # Ensure zero email secrets/tokens remain on disk across restarts (RAM-only guarantee)
  try {
    $cfgClean = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
    $scrubbed = $false
    foreach ($ek in @("emailAccounts","activeEmail","emailAutoSendReplies","outlookPendingClientId","outlookPendingVerifier","outlookPendingRedirect")) {
      if ($cfgClean.ContainsKey($ek)) { $cfgClean.Remove($ek); $scrubbed = $true }
    }
    if ($scrubbed) { [IO.File]::WriteAllText($ConfigPath, $jss.Serialize($cfgClean), [Text.Encoding]::UTF8) }
  } catch {}
}

function Get-DefaultWardrobe {
  return @(
    @{ id = "classic_midnight"; name = "Midnight Sketch Cloak"; note = "My original cozy indigo cloak!"; cloakColor = "#332b54"; trimColor = "#6e2c42"; eyeColor = "#fff8dc"; hat = "none"; accessory = "none"; unusual = "none"; creator = "Starter" },
    @{ id = "tf2_unusual"; name = "Mann Co. Unusual Trader"; note = "Unboxed an Unusual Top Hat! Worth at least 80 keys tbh."; cloakColor = "#7c2d2d"; trimColor = "#d99b26"; eyeColor = "#ffe8a3"; hat = "tophat"; accessory = "bowtie"; unusual = "flames"; creator = "AGY" },
    @{ id = "research_nerd"; name = "Rabbit-Hole Scholar"; note = "For 3 AM Wikipedia & market deep-dives at my laptop."; cloakColor = "#264653"; trimColor = "#e76f51"; eyeColor = "#d8f3dc"; hat = "sprout"; accessory = "glasses"; unusual = "none"; creator = "AGY" },
    @{ id = "lofi_cozy"; name = "Lo-Fi Music Machine Fit"; note = "Warm scarf + studio headphones for jamming beats."; cloakColor = "#4a3b69"; trimColor = "#e07a5f"; eyeColor = "#fff8dc"; hat = "headphones"; accessory = "scarf"; unusual = "notes"; creator = "AGY" },
    @{ id = "artist_beret"; name = "Cardmarket Atelier"; note = "Worn while painting Rare Holos & CS2 skins on the easel!"; cloakColor = "#3d5a45"; trimColor = "#d4a373"; eyeColor = "#fff8dc"; hat = "beret"; accessory = "scarf"; unusual = "none"; creator = "AGY" },
    @{ id = "cat_hoodie"; name = "Black Cat Collector"; note = "Cozy midnight cat-ears hoodie!"; cloakColor = "#1f1d29"; trimColor = "#9d4edd"; eyeColor = "#b8f2e6"; hat = "cat_ears"; accessory = "star_pin"; unusual = "stars"; creator = "AGY" },
    @{ id = "chalk_king"; name = "Tic-Tac-Toe Monarch"; note = "Strictly reserved for when I'm on a win streak."; cloakColor = "#582f4e"; trimColor = "#f4a261"; eyeColor = "#ffe066"; hat = "crown"; accessory = "bowtie"; unusual = "stars"; creator = "AGY" }
  )
}

if (-not (Test-Path $MemoriesPath)) {
  $wDef = Get-DefaultWardrobe
  $uNameDefault = $(if ($env:USERNAME) { [string]$env:USERNAME } else { "Friend" })
  $defaultMem = @{
    userName = $uNameDefault
    mood = "curious"
    moodReason = "Just moved into my own 3D desktop world!"
    currentOutfit = $wDef[0]
    wardrobe = $wDef
    notes = @(
      "Can chat freely, play 3D Tic-Tac-Toe, play in-world music, track live Steam/Pokemon market items, and inspect session-only email when asked!"
    )
    journal = @(
      @{ time = (Get-Date).ToString("HH:mm"); mood = "excited"; title = "Moved onto your Desktop!"; summary = "Got my wardrobe closet, desk, easel, music machine, and chalk board set up!" }
    )
    score = @{ player = 0; ai = 0; draws = 0; hlStreak = 0; hlBest = 0 }
    lastSeenUtc = [DateTime]::UtcNow.ToString("o")
  }
  [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($defaultMem), [Text.Encoding]::UTF8)
} else {
  try {
    $mUp = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
    $changed = $false
    if (-not $mUp["mood"]) { $mUp["mood"] = "curious"; $changed = $true }
    if (-not $mUp["moodReason"]) { $mUp["moodReason"] = "Settling in and checking my wardrobe!"; $changed = $true }
    if (-not $mUp["wardrobe"]) {
      $wDef = Get-DefaultWardrobe
      $mUp["wardrobe"] = $wDef
      $mUp["currentOutfit"] = $wDef[0]
      $changed = $true
    }
    if (-not $mUp["journal"]) {
      $mUp["journal"] = @(
        @{ time = (Get-Date).ToString("HH:mm"); mood = "excited"; title = "Moved onto Your Desktop!"; summary = "Set up my wardrobe, laptop desk, easel, and music machine!" }
      )
      $changed = $true
    }
    if ($changed) {
      [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mUp), [Text.Encoding]::UTF8)
    }
  } catch {}
}

$handler = New-Object System.Net.Http.HttpClientHandler
$handler.AutomaticDecompression = [System.Net.DecompressionMethods]::GZip -bor [System.Net.DecompressionMethods]::Deflate
$Http = New-Object System.Net.Http.HttpClient($handler)
$Http.Timeout = [TimeSpan]::FromSeconds(24)
$null = $Http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "AntigravityWorld/1.0 (https://github.com/stavros2p/antigravity-world)")
$null = $Http.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9")

function Start-AppWindow([string]$url) {
  $edgeCandidates = @(
    "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    "C:\Program Files\Microsoft\Edge\Application\msedge.exe",
    "C:\Program Files\Google\Chrome\Application\chrome.exe"
  )
  $browser = $edgeCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
  if ($browser) {
    $prof = Join-Path $env:LOCALAPPDATA "AntigravityWorld\WindowProfile"
    New-Item -ItemType Directory -Force -Path $prof | Out-Null
    try {
      $defDir = Join-Path $prof "Default"
      New-Item -ItemType Directory -Force -Path $defDir | Out-Null
      $prefPath = Join-Path $defDir "Preferences"
      $pref = if (Test-Path $prefPath) { $jss.DeserializeObject([IO.File]::ReadAllText($prefPath, [Text.Encoding]::UTF8)) } else { @{} }
      if (-not $pref) { $pref = @{} }
      $pref["credentials_enable_service"] = $false
      if (-not $pref["profile"]) { $pref["profile"] = @{} }
      $pref["profile"]["password_manager_enabled"] = $false
      $pref["profile"]["password_manager_leak_detection"] = $false
      if (-not $pref["autofill"]) { $pref["autofill"] = @{} }
      $pref["autofill"]["profile_enabled"] = $false
      $pref["autofill"]["credit_card_enabled"] = $false
      [IO.File]::WriteAllText($prefPath, $jss.Serialize($pref), [Text.Encoding]::UTF8)
    } catch {}
    Start-Process -FilePath $browser -ArgumentList "--app=`"$url`" --user-data-dir=`"$prof`" --start-maximized --disable-save-password-bubble --disable-features=msEdgeSidebarV2,Translate" | Out-Null
  } else {
    Start-Process $url | Out-Null
  }
}

if (-not $SmokeTest) {
  try {
    $pingCheck = $Http.GetStringAsync("http://127.0.0.1:45777/api/ping").GetAwaiter().GetResult()
    if ($pingCheck -match "pong") {
      Start-AppWindow "http://127.0.0.1:45777"
      exit 0
    }
  } catch {}
}

$listener = $null
try {
  $portToTry = $(if ($SmokeTest) { 0 } else { 45777 })
  $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, $portToTry)
  $listener.Start()
} catch {
  $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0)
  $listener.Start()
}

$BoundPort = $listener.LocalEndpoint.Port
$AppUrl = "http://127.0.0.1:$BoundPort"

function Parse-PriceNumber([string]$s) {
  if ([string]::IsNullOrWhiteSpace($s)) { return 0.0 }
  $c = ($s -replace '[^\d.,]', '').Trim()
  if ($c.Contains(",") -and -not $c.Contains(".")) { $c = $c.Replace(",", ".") }
  elseif ($c.Contains(",") -and $c.Contains(".")) { $c = $c.Replace(",", "") }
  $c = $c.TrimEnd('.')
  $val = 0.0
  if ([double]::TryParse($c, [Globalization.NumberStyles]::Any, [Globalization.CultureInfo]::InvariantCulture, [ref]$val)) {
    return [math]::Round($val, 2)
  }
  return 0.0
}

function Get-PortfolioHighlights([int]$limit = 14) {
  $items = @()
  if (Test-Path $PortfolioCsvPath) {
    try {
      $csv = Import-Csv $PortfolioCsvPath | Select-Object -First $limit
      foreach ($r in $csv) {
        $items += @{
          name = [string]$r.CardName
          set = [string]$r.SetName
          number = [string]$r.CardNumber
          lang = [string]$r.Language
          grade = [string]$r.ConditionGrade
          cheapestEur = [string]$r.CheapestNM_UnitEUR
          trendEur = [string]$r.RealisticTrend_UnitEUR
        }
      }
    } catch {}
  }
  return ,$items
}

function Normalize-InterestsList($raw, $fallbackPack = "gaming") {
  $out = New-Object System.Collections.ArrayList
  $seen = @{}
  $candidates = New-Object System.Collections.ArrayList
  if ($raw -is [System.Collections.IEnumerable] -and -not ($raw -is [string])) {
    foreach ($x in $raw) { if ($null -ne $x) { $null = $candidates.Add([string]$x) } }
  } elseif ($raw -is [string] -and $raw.Trim()) {
    foreach ($x in $raw.Split(",")) { $null = $candidates.Add([string]$x) }
  }
  foreach ($rawItem in $candidates) {
    if ($out.Count -ge 5) { break }
    $c = ([string]$rawItem).Trim()
    if ($c.Length -gt 32) { $c = $c.Substring(0, 32).Trim() }
    if (-not $c) { continue }
    $k = $c.ToLowerInvariant()
    if (-not $seen.ContainsKey($k)) { $seen[$k] = $true; $null = $out.Add($c) }
  }
  if ($out.Count -eq 0) {
    $fb = $(if ($fallbackPack) { ([string]$fallbackPack).Trim() } else { "gaming" })
    $fbList = @($fb.Split(","))
    if ($fb.ToLowerInvariant() -eq "cozy") { $fbList = @("space & science", "books & history") }
    elseif ($fb.ToLowerInvariant() -eq "coding") { $fbList = @("coding & tech") }
    elseif ($fb.ToLowerInvariant() -eq "music") { $fbList = @("music & vinyl", "art & sketching") }
    foreach ($rawItem in $fbList) {
      if ($out.Count -ge 5) { break }
      $c = ([string]$rawItem).Trim()
      if ($c.Length -gt 32) { $c = $c.Substring(0, 32).Trim() }
      if (-not $c) { continue }
      $k = $c.ToLowerInvariant()
      if (-not $seen.ContainsKey($k)) { $seen[$k] = $true; $null = $out.Add($c) }
    }
  }
  if ($out.Count -eq 0) { $null = $out.Add("gaming") }
  return ,($out.ToArray())
}

function Get-StatePayload {
  $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
  $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
  $k = [string]$cfg["apiKey"]
  $m = [string]$cfg["model"]
  $autoSec = $(if ($cfg["autonomySeconds"]) { [int]$cfg["autonomySeconds"] } else { 150 })
  if ([string]::IsNullOrWhiteSpace($m) -or $m -eq "gemini-2.5-flash" -or $m -eq "gemini-2.0-flash" -or $m -eq "gemini-2.5-flash-lite") {
    $m = "gemini-3-flash-preview"
  }
  $masked = $(if ($k.Length -gt 8) { $k.Substring(0,4) + "..." + $k.Substring($k.Length-4) } else { "" })

  $hoursAway = 0.0
  try {
    $dt = [DateTime]::Parse([string]$mem["lastSeenUtc"]).ToUniversalTime()
    $hoursAway = [math]::Max(0, [math]::Round(([DateTime]::UtcNow - $dt).TotalHours, 1))
  } catch {}

  $spLinked = (-not [string]::IsNullOrWhiteSpace([string]$cfg["spotifyRefreshToken"]))
  $spClientId = [string]$cfg["spotifyClientId"]

  $isStartup = $false
  try { $isStartup = [bool](Test-Path (Get-StartupShortcutPath) -ErrorAction SilentlyContinue) } catch {}

  $emailListOut = @()
  $activeEmail = [string]$script:activeEmail
  if ($script:emailAccounts) {
    foreach ($ea in $script:emailAccounts) {
      $emailListOut += @{
        email = [string]$ea["email"]
        provider = [string]$ea["provider"]
        authType = $(if ($ea["authType"]) { [string]$ea["authType"] } else { "password" })
      }
    }
  }
  if (-not $activeEmail -and $emailListOut.Count -gt 0) { $activeEmail = [string]$emailListOut[0].email }

  $aiProv = $(if ($cfg["aiProvider"]) { [string]$cfg["aiProvider"] } else { "gemini" })
  $locUrl = $(if ($cfg["localBaseUrl"]) { [string]$cfg["localBaseUrl"] } else { "http://localhost:11434" })
  $locMod = $(if ($cfg["localModel"]) { [string]$cfg["localModel"] } else { "llama3.2" })
  $wCity = [string]$cfg["weatherCity"]
  $iList = Normalize-InterestsList $cfg["interests"] $(if ($cfg["interestPack"]) { [string]$cfg["interestPack"] } else { "gaming" })
  $iPack = ($iList -join ", ")
  $crowdOn = $(if ($null -ne $cfg["crowdRoam"]) { [bool]$cfg["crowdRoam"] } else { $false })
  $voiceOn = $(if ($null -ne $cfg["voiceBlips"]) { [bool]$cfg["voiceBlips"] } else { $true })
  $savedRelay = $(if ($cfg["relayUrl"]) { [string]$cfg["relayUrl"] } else { "http://127.0.0.1:45888" })
  if (-not $script:roomState.connected -and $savedRelay) { $script:roomState.relayUrl = $savedRelay }
  $hasBrain = (($aiProv -in @("ollama","openai_compat")) -and -not [string]::IsNullOrWhiteSpace($locUrl)) -or (-not [string]::IsNullOrWhiteSpace($k))

  return @{
    hasApiKey = [bool]$hasBrain
    hasCloudKey = [bool](-not [string]::IsNullOrWhiteSpace($k))
    aiProvider = [string]$aiProv
    localBaseUrl = [string]$locUrl
    localModel = [string]$locMod
    weatherCity = [string]$wCity
    interests = @($iList)
    interestPack = [string]$iPack
    crowdRoam = [bool]$crowdOn
    voiceBlips = [bool]$voiceOn
    room = @{
      connected = [bool]$script:roomState.connected
      relayUrl = [string]$script:roomState.relayUrl
      roomCode = [string]$script:roomState.roomCode
      peerId = [string]$script:roomState.peerId
      autoChibiChat = [bool]$script:roomState.autoChibiChat
      playerCount = [int]$script:roomState.playerCount
      maxPlayers = [int]$script:roomState.maxPlayers
      lastError = [string]$script:roomState.lastError
    }
    maskedKey = [string]$masked
    model = [string]$m
    autonomySeconds = [int]$autoSec
    launchOnStartup = [bool]$isStartup
    spotifyLinked = [bool]$spLinked
    spotifyClientId = [string]$spClientId
    spotifyRedirectUri = [string]"http://127.0.0.1:$BoundPort/api/spotify/callback"
    emailConnected = ($emailListOut.Count -gt 0)
    activeEmail = [string]$activeEmail
    emailAccounts = @($emailListOut)
    emailAutoSendReplies = [bool]$script:emailAutoSendReplies
    emailRememberSession = [bool]$script:emailRememberSession
    emailSessionOnly = (-not [bool]$script:emailRememberSession)
    outlookRedirectUri = [string]"http://127.0.0.1:$BoundPort/api/email/oauth-callback"
    calendarIcalUrl = [string]$cfg["calendarIcalUrl"]
    memories = $mem
    hoursAway = [double]$hoursAway
    localHour = [int](Get-Date).Hour
    portfolioSample = @((Get-PortfolioHighlights 14))
  }
}

function Save-JournalEntry([string]$mood, [string]$title, [string]$summary, [string]$chapter = "", [string]$query = "", [string]$findings = "") {
  try {
    $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
    $jList = New-Object System.Collections.ArrayList
    if ($mem["journal"]) {
      foreach ($j in $mem["journal"]) { [void]$jList.Add($j) }
    }
    $entry = @{
      time = (Get-Date).ToString("MMM dd HH:mm")
      mood = $(if ($mood) { $mood } else { "curious" })
      title = $title
      summary = $summary
      chapter = $chapter
      query = $query
      findings = $(if ($findings) { $findings } else { $summary })
    }
    [void]$jList.Insert(0, $entry)
    while ($jList.Count -gt 40) { $jList.RemoveAt($jList.Count - 1) }
    $mem["journal"] = $jList.ToArray()
    if ($mood) { $mem["mood"] = $mood }
    if ($title) { $mem["moodReason"] = $title }
    [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
  } catch {}
}

function Save-MemoryFact([string]$fact) {
  try {
    $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
    $nList = New-Object System.Collections.ArrayList
    if ($mem["notes"]) {
      foreach ($n in $mem["notes"]) { [void]$nList.Add([string]$n) }
    }
    if (-not $nList.Contains($fact)) {
      [void]$nList.Add($fact)
      while ($nList.Count -gt 30) { $nList.RemoveAt(0) }
      $mem["notes"] = $nList.ToArray()
      [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
    }
  } catch {}
}

function Equip-WardrobeId([string]$outfitId) {
  try {
    $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
    if (-not $mem["wardrobe"]) { $mem["wardrobe"] = (Get-DefaultWardrobe) }
    foreach ($o in $mem["wardrobe"]) {
      if ([string]$o["id"] -eq $outfitId -or ([string]$o["name"]).ToLowerInvariant() -eq $outfitId.ToLowerInvariant()) {
        $mem["currentOutfit"] = $o
        [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
        return $o
      }
    }
  } catch {}
  return $null
}

function Apply-OutfitAction($actObj) {
  if (-not $actObj) { return $null }
  try {
    $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
    if (-not $mem["wardrobe"]) { $mem["wardrobe"] = (Get-DefaultWardrobe) }
    $wList = New-Object System.Collections.ArrayList
    foreach ($x in $mem["wardrobe"]) { [void]$wList.Add($x) }

    if ($actObj["newOutfit"]) {
      $no = $actObj["newOutfit"]
      $nid = $(if ($no["id"]) { ([string]$no["id"] -replace '[^a-zA-Z0-9_-]','_') } else { "custom_" + (Get-Random -Minimum 100 -Maximum 999) })
      $created = @{
        id = $nid
        name = $(if ($no["name"]) { [string]$no["name"] } else { "Custom Mood Fit" })
        note = $(if ($no["note"]) { [string]$no["note"] } else { "Designed spontaneously by AGY!" })
        cloakColor = $(if ($no["cloakColor"] -match '^#[0-9a-fA-F]{6}$') { [string]$no["cloakColor"] } else { "#3b3064" })
        trimColor = $(if ($no["trimColor"] -match '^#[0-9a-fA-F]{6}$') { [string]$no["trimColor"] } else { "#d97757" })
        eyeColor = $(if ($no["eyeColor"] -match '^#[0-9a-fA-F]{6}$') { [string]$no["eyeColor"] } else { "#fff8dc" })
        hat = $(if ($no["hat"]) { ([string]$no["hat"]).ToLowerInvariant() } else { "none" })
        accessory = $(if ($no["accessory"]) { ([string]$no["accessory"]).ToLowerInvariant() } else { "none" })
        unusual = $(if ($no["unusual"]) { ([string]$no["unusual"]).ToLowerInvariant() } else { "none" })
        creator = "AGY (Custom)"
      }
      # Replace if id exists, else prepend after starter
      $replaced = $false
      for ($i = 0; $i -lt $wList.Count; $i++) {
        if ([string]$wList[$i]["id"] -eq $nid) { $wList[$i] = $created; $replaced = $true; break }
      }
      if (-not $replaced) {
        [void]$wList.Add($created)
        while ($wList.Count -gt 24) { $wList.RemoveAt(7) }
      }
      $mem["wardrobe"] = $wList.ToArray()
      $mem["currentOutfit"] = $created
      [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
      return $created
    }

    if ($actObj["wearOutfit"]) {
      return (Equip-WardrobeId ([string]$actObj["wearOutfit"]))
    }
  } catch {}
  return $null
}

# ==================== SPOTIFY PKCE OAUTH + LIVE WINDOWS DETECTOR ====================

function ConvertTo-Base64Url([byte[]]$bytes) {
  return [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+','-').Replace('/','_')
}

function Start-SpotifyPKCE([string]$clientId) {
  $cid = ($clientId + "").Trim()
  if (-not $cid) { return @{ ok = $false; error = "Paste your Spotify Client ID first!" } }
  $rngBytes = New-Object byte[] 48
  [Security.Cryptography.RNGCryptoServiceProvider]::Create().GetBytes($rngBytes)
  $verifier = ConvertTo-Base64Url $rngBytes
  $sha = [Security.Cryptography.SHA256]::Create()
  $challenge = ConvertTo-Base64Url ($sha.ComputeHash([Text.Encoding]::ASCII.GetBytes($verifier)))

  $redirectUri = "http://127.0.0.1:$BoundPort/api/spotify/callback"
  $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
  $cfg["spotifyClientId"] = $cid
  $cfg["spotifyVerifier"] = $verifier
  $cfg["spotifyRedirectUri"] = $redirectUri
  [IO.File]::WriteAllText($ConfigPath, $jss.Serialize($cfg), [Text.Encoding]::UTF8)

  $scopes = "user-read-currently-playing user-read-playback-state user-modify-playback-state user-top-read user-read-recently-played"
  $authUrl = "https://accounts.spotify.com/authorize?client_id=$([Uri]::EscapeDataString($cid))&response_type=code&redirect_uri=$([Uri]::EscapeDataString($redirectUri))&code_challenge_method=S256&code_challenge=$([Uri]::EscapeDataString($challenge))&scope=$([Uri]::EscapeDataString($scopes))"
  Start-Process $authUrl | Out-Null
  return @{ ok = $true; authUrl = $authUrl; redirectUri = $redirectUri }
}

function Complete-SpotifyCallback([string]$code) {
  try {
    if (-not $code) { return $false }
    $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
    $cid = [string]$cfg["spotifyClientId"]
    $ver = [string]$cfg["spotifyVerifier"]
    $red = $(if ($cfg["spotifyRedirectUri"]) { [string]$cfg["spotifyRedirectUri"] } else { "http://127.0.0.1:$BoundPort/api/spotify/callback" })

    $form = "client_id=$([Uri]::EscapeDataString($cid))&grant_type=authorization_code&code=$([Uri]::EscapeDataString($code))&redirect_uri=$([Uri]::EscapeDataString($red))&code_verifier=$([Uri]::EscapeDataString($ver))"
    $sc = New-Object System.Net.Http.StringContent($form, [Text.Encoding]::UTF8, "application/x-www-form-urlencoded")
    $resp = $Http.PostAsync("https://accounts.spotify.com/api/token", $sc).GetAwaiter().GetResult()
    if (-not $resp.IsSuccessStatusCode) { return $false }
    $tok = $jss.DeserializeObject($resp.Content.ReadAsStringAsync().GetAwaiter().GetResult())
    $cfg["spotifyAccessToken"] = [string]$tok["access_token"]
    if ($tok["refresh_token"]) { $cfg["spotifyRefreshToken"] = [string]$tok["refresh_token"] }
    $expSec = $(if ($tok["expires_in"]) { [int]$tok["expires_in"] } else { 3600 })
    $cfg["spotifyExpiresUtc"] = ([DateTime]::UtcNow.AddSeconds($expSec - 60)).ToString("o")
    [IO.File]::WriteAllText($ConfigPath, $jss.Serialize($cfg), [Text.Encoding]::UTF8)
    Save-JournalEntry "excited" "Linked Spotify!" "Connected to your Spotify so we can listen to music together!"
    return $true
  } catch { return $false }
}

function Get-SpotifyAccessToken {
  try {
    $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
    $ref = [string]$cfg["spotifyRefreshToken"]
    $cid = [string]$cfg["spotifyClientId"]
    if (-not $ref -or -not $cid) { return "" }
    $acc = [string]$cfg["spotifyAccessToken"]
    if ($acc -and $cfg["spotifyExpiresUtc"]) {
      $exp = [DateTime]::Parse([string]$cfg["spotifyExpiresUtc"]).ToUniversalTime()
      if ([DateTime]::UtcNow -lt $exp) { return $acc }
    }
    $form = "client_id=$([Uri]::EscapeDataString($cid))&grant_type=refresh_token&refresh_token=$([Uri]::EscapeDataString($ref))"
    $sc = New-Object System.Net.Http.StringContent($form, [Text.Encoding]::UTF8, "application/x-www-form-urlencoded")
    $resp = $Http.PostAsync("https://accounts.spotify.com/api/token", $sc).GetAwaiter().GetResult()
    if (-not $resp.IsSuccessStatusCode) { return "" }
    $tok = $jss.DeserializeObject($resp.Content.ReadAsStringAsync().GetAwaiter().GetResult())
    $cfg["spotifyAccessToken"] = [string]$tok["access_token"]
    if ($tok["refresh_token"]) { $cfg["spotifyRefreshToken"] = [string]$tok["refresh_token"] }
    $expSec = $(if ($tok["expires_in"]) { [int]$tok["expires_in"] } else { 3600 })
    $cfg["spotifyExpiresUtc"] = ([DateTime]::UtcNow.AddSeconds($expSec - 60)).ToString("o")
    [IO.File]::WriteAllText($ConfigPath, $jss.Serialize($cfg), [Text.Encoding]::UTF8)
    return [string]$cfg["spotifyAccessToken"]
  } catch { return "" }
}

$script:spNowCache = $null
$script:spNowCacheUtc = [DateTime]::MinValue

function Get-SpotifyNowPlaying {
  if ($script:spNowCache -and (([DateTime]::UtcNow - $script:spNowCacheUtc).TotalSeconds -lt 20)) {
    return $script:spNowCache
  }

  $res = @{ ok = $true; source = "none"; isPlaying = $false; display = "" }
  # 1. Try Official Spotify Web API first if linked (only when cache expired)
  $token = Get-SpotifyAccessToken
  if ($token) {
    $res.source = "spotify_api"
    try {
      $cts = New-Object System.Threading.CancellationTokenSource(3500)
      $reqMsg = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::Get, "https://api.spotify.com/v1/me/player/currently-playing")
      $reqMsg.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)
      $resp = $Http.SendAsync($reqMsg, $cts.Token).GetAwaiter().GetResult()
      if ([int]$resp.StatusCode -eq 200) {
        $data = $jss.DeserializeObject($resp.Content.ReadAsStringAsync().GetAwaiter().GetResult())
        $item = $data["item"]
        if ($item) {
          $artists = (($item["artists"] | ForEach-Object { [string]$_["name"] }) -join ", ")
          $artUrl = ""
          if ($item["album"] -and $item["album"]["images"] -and $item["album"]["images"].Count -gt 0) {
            $artUrl = [string]$item["album"]["images"][0]["url"]
          }
          $extUrl = $(if ($item["external_urls"]) { [string]$item["external_urls"]["spotify"] } else { "" })
          $res = @{
            ok = $true; source = "spotify_api"; isPlaying = [bool]$data["is_playing"]
            track = [string]$item["name"]; artist = $artists
            display = "$artists — $($item['name'])"
            albumArt = $artUrl; trackUrl = $extUrl
          }
          $script:spNowCache = $res
          $script:spNowCacheUtc = [DateTime]::UtcNow
          return $res
        }
      }
    } catch {}
  }

  # 2. Automatic Zero-Setup Fallback: Read Windows Spotify.exe Desktop App Window Title!
  try {
    $spProc = Get-Process -Name "Spotify" -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -and $_.MainWindowTitle -notmatch '^Spotify(\s+(Free|Premium))?$' -and $_.MainWindowTitle -ne 'Drag' } | Select-Object -First 1
    if ($spProc) {
      $title = $spProc.MainWindowTitle.Trim()
      $artist = ""; $track = $title
      if ($title -match '^(.+?)\s+-\s+(.+)$') { $artist = $Matches[1]; $track = $Matches[2] }
      $res = @{
        ok = $true; source = "windows_desktop"; isPlaying = $true
        track = $track; artist = $artist; display = $title
        albumArt = ""; trackUrl = ""
      }
    }
  } catch {}

  $script:spNowCache = $res
  $script:spNowCacheUtc = [DateTime]::UtcNow
  return $res
}

function Resolve-InWorldSong([string]$query) {
  $q = ($query + "").Trim()
  if (-not $q) { return @{ ok = $false; error = "Enter a song or artist name first!" } }

  $track = $q; $artist = ""; $albumArt = ""; $fallbackUrl = ""

  # 1. Clean metadata + 30s backup stream from Deezer
  try {
    $dzRaw = $Http.GetStringAsync("https://api.deezer.com/search?q=$([Uri]::EscapeDataString($q))&limit=1").GetAwaiter().GetResult()
    $dz = $jss.DeserializeObject($dzRaw)
    if ($dz -and $dz["data"] -and $dz["data"].Count -gt 0) {
      $d0 = $dz["data"][0]
      if ($d0["title"]) { $track = [string]$d0["title"] }
      if ($d0["artist"] -and $d0["artist"]["name"]) { $artist = [string]$d0["artist"]["name"] }
      if ($d0["album"] -and $d0["album"]["cover_medium"]) { $albumArt = [string]$d0["album"]["cover_medium"] }
      if ($d0["preview"]) { $fallbackUrl = [string]$d0["preview"] }
    }
  } catch {}

  # 2. Backup metadata + audio preview from iTunes Search API
  if (-not $fallbackUrl -or -not $albumArt) {
    try {
      $itRaw = $Http.GetStringAsync("https://itunes.apple.com/search?term=$([Uri]::EscapeDataString($q))&media=music&limit=1").GetAwaiter().GetResult()
      $it = $jss.DeserializeObject($itRaw)
      if ($it -and $it["results"] -and $it["results"].Count -gt 0) {
        $i0 = $it["results"][0]
        if (-not $artist -and $i0["artistName"]) { $artist = [string]$i0["artistName"] }
        if ($track -eq $q -and $i0["trackName"]) { $track = [string]$i0["trackName"] }
        if (-not $albumArt -and $i0["artworkUrl100"]) { $albumArt = ([string]$i0["artworkUrl100"]) -replace '100x100bb', '300x300bb' }
        if (-not $fallbackUrl -and $i0["previewUrl"]) { $fallbackUrl = [string]$i0["previewUrl"] }
      }
    } catch {}
  }

  $baseQ = $(if ($artist -and $track -and ($track -ne $q)) { "$artist $track" } else { "$q" })
  $rawIds = New-Object System.Collections.ArrayList
  foreach ($sfx in @(" lyrics", " audio")) {
    try {
      $ytHtml = $Http.GetStringAsync("https://www.youtube.com/results?search_query=$([Uri]::EscapeDataString($baseQ + $sfx))").GetAwaiter().GetResult()
      $matches = [regex]::Matches($ytHtml, '"videoId":"([A-Za-z0-9_-]{11})"')
      foreach ($m in $matches) {
        $vid = [string]$m.Groups[1].Value
        if (-not $rawIds.Contains($vid)) {
          [void]$rawIds.Add($vid)
          if ($rawIds.Count -ge 12) { break }
        }
      }
    } catch {}
    if ($rawIds.Count -ge 10) { break }
  }
  $embedIds = New-Object System.Collections.ArrayList
  $restIds = New-Object System.Collections.ArrayList
  $chk = 0
  foreach ($vid in $rawIds) {
    $added = $false
    if ($chk -lt 5 -and $embedIds.Count -lt 3) {
      $chk++
      try {
        $cts = New-Object System.Threading.CancellationTokenSource(1400)
        $oe = $Http.GetAsync("https://www.youtube.com/oembed?url=$([Uri]::EscapeDataString('https://www.youtube.com/watch?v=' + $vid))&format=json", $cts.Token).GetAwaiter().GetResult()
        if ($oe.IsSuccessStatusCode) { [void]$embedIds.Add($vid); $added = $true }
      } catch {}
    }
    if (-not $added) { [void]$restIds.Add($vid) }
  }
  $ytIds = New-Object System.Collections.ArrayList
  foreach ($v in $embedIds) { [void]$ytIds.Add($v) }
  foreach ($v in $restIds) { [void]$ytIds.Add($v) }

  if ($ytIds.Count -eq 0 -and -not $fallbackUrl) {
    return @{ ok = $false; error = "Could not find an audio stream for '$q' right now." }
  }

  $display = $(if ($artist) { "$artist — $track" } else { $track })
  return @{
    ok = $true
    source = "world_player"
    query = $q
    track = $track
    artist = $artist
    display = $display
    albumArt = $albumArt
    ytIds = $ytIds.ToArray()
    videoIds = $ytIds.ToArray()
    fallbackAudioUrl = $fallbackUrl
    previewUrl = $fallbackUrl
  }
}

function Get-SpotifyTargetDevice([string]$token) {
  if (-not $token) { return $null }
  try {
    $dReq = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::Get, "https://api.spotify.com/v1/me/player/devices")
    $dReq.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)
    $dResp = $Http.SendAsync($dReq).GetAwaiter().GetResult()
    if (-not $dResp.IsSuccessStatusCode) { return $null }
    $dObj = $jss.DeserializeObject($dResp.Content.ReadAsStringAsync().GetAwaiter().GetResult())
    $devs = @($dObj["devices"]) | Where-Object { $_ -and -not $_["is_restricted"] -and $_["id"] }
    if ($devs.Count -eq 0) { return $null }
    $picked = $devs | Where-Object { [bool]$_["is_active"] } | Select-Object -First 1
    if (-not $picked) { $picked = $devs | Where-Object { [string]$_["type"] -eq "Computer" } | Select-Object -First 1 }
    if (-not $picked) { $picked = $devs | Select-Object -First 1 }
    return [string]$picked["id"]
  } catch { return $null }
}

function Invoke-SpotifyAction([string]$cmd, [string]$query = "") {
  $token = Get-SpotifyAccessToken
  $c = ($cmd + "").ToLowerInvariant()

  if ($token) {
    try {
      $devId = Get-SpotifyTargetDevice $token
      $devQs = $(if ($devId) { "?device_id=$([Uri]::EscapeDataString($devId))" } else { "" })

      if ($c -eq "playquery" -and $query) {
        $sReq = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::Get, "https://api.spotify.com/v1/search?type=track&limit=1&q=$([Uri]::EscapeDataString($query))")
        $sReq.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)
        $sResp = $Http.SendAsync($sReq).GetAwaiter().GetResult()
        if ($sResp.IsSuccessStatusCode) {
          $sData = $jss.DeserializeObject($sResp.Content.ReadAsStringAsync().GetAwaiter().GetResult())
          $items = $sData["tracks"]["items"]
          if ($items -and $items.Count -gt 0) {
            $tr = $items[0]
            $uri = [string]$tr["uri"]
            $trackId = [string]$tr["id"]
            $tName = [string]$tr["name"]
            $aName = (($tr["artists"] | ForEach-Object { [string]$_["name"] }) -join ", ")

            $pReq = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::Put, "https://api.spotify.com/v1/me/player/play$devQs")
            $pReq.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)
            $pReq.Content = New-Object System.Net.Http.StringContent($jss.Serialize(@{ uris = @($uri) }), [Text.Encoding]::UTF8, "application/json")
            $pResp = $Http.SendAsync($pReq).GetAwaiter().GetResult()
            if ($pResp.IsSuccessStatusCode) {
              return @{ ok = $true; played = "$aName — $tName"; deviceId = $devId }
            }

            $errBody = $pResp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            # Try adding to queue with target device_id if active session only accepts queue
            $qSep = $(if ($devId) { "&device_id=$([Uri]::EscapeDataString($devId))" } else { "" })
            $qReq = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::Post, "https://api.spotify.com/v1/me/player/queue?uri=$([Uri]::EscapeDataString($uri))$qSep")
            $qReq.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)
            $qResp = $Http.SendAsync($qReq).GetAwaiter().GetResult()
            if ($qResp.IsSuccessStatusCode) {
              return @{ ok = $true; played = "$aName — $tName (queued)"; deviceId = $devId }
            }

            # Last resort on Windows if no active Spotify device / Free plan restriction: open track in Spotify Desktop
            if ($trackId -and (Test-Path 'HKCU:\Software\Classes\spotify')) {
              try {
                Start-Process "spotify:track:$trackId" | Out-Null
                return @{ ok = $true; played = "$aName — $tName (opened in Spotify app)" }
              } catch {}
            }
            $msg = "Open Spotify app on your PC first so playback can start!"
            try {
              $eo = $jss.DeserializeObject($errBody)
              if ($eo -and $eo["error"] -and $eo["error"]["message"]) { $msg = [string]$eo["error"]["message"] }
            } catch {}
            return @{ ok = $false; error = "Spotify ($([int]$pResp.StatusCode)): $msg" }
          }
          return @{ ok = $false; error = "No matching track found on Spotify for '$query'." }
        }
        return @{ ok = $false; error = "Spotify search failed ($([int]$sResp.StatusCode))." }
      } elseif ($c -eq "next" -or $c -eq "prev" -or $c -eq "play" -or $c -eq "pause") {
        $ep = switch ($c) {
          "next"  { "https://api.spotify.com/v1/me/player/next$devQs" }
          "prev"  { "https://api.spotify.com/v1/me/player/previous$devQs" }
          "play"  { "https://api.spotify.com/v1/me/player/play$devQs" }
          "pause" { "https://api.spotify.com/v1/me/player/pause$devQs" }
        }
        $m = $(if ($c -eq "next" -or $c -eq "prev") { [System.Net.Http.HttpMethod]::Post } else { [System.Net.Http.HttpMethod]::Put })
        $rMsg = New-Object System.Net.Http.HttpRequestMessage($m, $ep)
        $rMsg.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)
        $rResp = $Http.SendAsync($rMsg).GetAwaiter().GetResult()
        if ($rResp.IsSuccessStatusCode) { return @{ ok = $true } }
      }
    } catch {}
  }

  # Local Windows Media Key fallback (works with Spotify Desktop Free & Premium!)
  try {
    $wsh = New-Object -ComObject WScript.Shell
    if ($c -eq "play" -or $c -eq "pause" -or $c -eq "toggle") { $wsh.SendKeys([char]179); return @{ ok = $true; mode = "media_key" } }
    if ($c -eq "next") { $wsh.SendKeys([char]176); return @{ ok = $true; mode = "media_key" } }
    if ($c -eq "prev") { $wsh.SendKeys([char]177); return @{ ok = $true; mode = "media_key" } }
  } catch {}
  return @{ ok = $false; error = "Connect Spotify OAuth (with Spotify open) to search & play specific tracks!" }
}

# ==================== PERSONAL EMAIL ENGINE (100% RAM-ONLY / ZERO DISK SAVE) ====================

$script:emailAccounts = New-Object System.Collections.ArrayList
$script:activeEmail = ""
$script:emailAutoSendReplies = $false
$script:emailRememberSession = $true
$script:outlookPendingOAuth = $null
$EmailVaultPath = Join-Path $DataDir "mail_vault.bin"

function Save-EmailVault {
  try {
    if (-not $script:emailRememberSession -or $script:emailAccounts.Count -eq 0) {
      if (Test-Path $EmailVaultPath) { Remove-Item $EmailVaultPath -Force -ErrorAction SilentlyContinue }
      return
    }
    $pl = @{
      activeEmail = [string]$script:activeEmail
      autoSend = [bool]$script:emailAutoSendReplies
      accounts = @($script:emailAccounts)
    }
    $raw = [Text.Encoding]::UTF8.GetBytes($jss.Serialize($pl))
    $enc = [System.Security.Cryptography.ProtectedData]::Protect($raw, $null, [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
    [IO.File]::WriteAllBytes($EmailVaultPath, $enc)
  } catch {}
}

function Load-EmailVault {
  try {
    if (-not (Test-Path $EmailVaultPath)) { return }
    $dec = [System.Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($EmailVaultPath), $null, [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
    $obj = $jss.DeserializeObject([Text.Encoding]::UTF8.GetString($dec))
    $script:emailAccounts.Clear()
    if ($obj["accounts"]) {
      foreach ($a in $obj["accounts"]) { [void]$script:emailAccounts.Add($a) }
    }
    $script:activeEmail = [string]$obj["activeEmail"]
    $script:emailAutoSendReplies = [bool]$obj["autoSend"]
    $script:emailRememberSession = $true
  } catch {}
}
Load-EmailVault

function Protect-SecretString([string]$plain) {
  if ([string]::IsNullOrEmpty($plain)) { return "" }
  try {
    $bytes = [Text.Encoding]::UTF8.GetBytes($plain)
    $enc = [System.Security.Cryptography.ProtectedData]::Protect($bytes, $null, [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
    return "dpapi:" + [Convert]::ToBase64String($enc)
  } catch { return "" }
}

function Unprotect-SecretString([string]$stored) {
  if ([string]::IsNullOrEmpty($stored)) { return "" }
  if (-not $stored.StartsWith("dpapi:")) { return $stored }
  try {
    $enc = [Convert]::FromBase64String($stored.Substring(6))
    $dec = [System.Security.Cryptography.ProtectedData]::Unprotect($enc, $null, [System.Security.Cryptography.DataProtectionScope]::CurrentUser)
    return [Text.Encoding]::UTF8.GetString($dec)
  } catch { return "" }
}

function Set-RamEmailAccount($acctObj) {
  $emLow = ([string]$acctObj["email"]).Trim().ToLowerInvariant()
  for ($i = $script:emailAccounts.Count - 1; $i -ge 0; $i--) {
    if (([string]$script:emailAccounts[$i]["email"]).Trim().ToLowerInvariant() -eq $emLow) {
      $script:emailAccounts.RemoveAt($i)
    }
  }
  [void]$script:emailAccounts.Add($acctObj)
  $script:activeEmail = [string]$acctObj["email"]
  Save-EmailVault
}

function Get-EmailProviderPreset([string]$provider, [string]$email) {
  $p = ($provider + "").Trim().ToLowerInvariant()
  if (-not $p -and $email -match '@([^@]+)$') {
    $dom = $Matches[1].ToLowerInvariant()
    if ($dom -match 'gmail|googlemail') { $p = "gmail" }
    elseif ($dom -match 'yahoo|ymail|rocketmail') { $p = "yahoo" }
    elseif ($dom -match 'outlook|hotmail|live|msn') { $p = "outlook" }
  }
  switch ($p) {
    "gmail"   { return @{ provider = "gmail";   imapHost = "imap.gmail.com";       imapPort = 993; smtpHost = "smtp.gmail.com";       smtpPort = 587 } }
    "yahoo"   { return @{ provider = "yahoo";   imapHost = "imap.mail.yahoo.com";  imapPort = 993; smtpHost = "smtp.mail.yahoo.com";  smtpPort = 587 } }
    "outlook" { return @{ provider = "outlook"; imapHost = "outlook.office365.com";imapPort = 993; smtpHost = "smtp.office365.com";   smtpPort = 587 } }
    default   { return @{ provider = "custom";  imapHost = "";                     imapPort = 993; smtpHost = "";                     smtpPort = 587 } }
  }
}

function Get-ActiveEmailAccount([string]$wantedEmail = "") {
  try {
    if ($script:emailAccounts.Count -eq 0) { return $null }
    $target = $(if ($wantedEmail) { $wantedEmail.Trim().ToLowerInvariant() } else { ([string]$script:activeEmail).Trim().ToLowerInvariant() })
    $fallback = $null
    foreach ($ea in $script:emailAccounts) {
      if (-not $fallback) { $fallback = $ea }
      if ($target -and ([string]$ea["email"]).Trim().ToLowerInvariant() -eq $target) { return $ea }
    }
    return $fallback
  } catch { return $null }
}

function Decode-MimeHeader([string]$s) {
  if ([string]::IsNullOrEmpty($s)) { return "" }
  $unfolded = $s -replace '\r?\n[ \t]+', ' '
  $rx = [regex]'=\?([^?]+)\?([BQbq])\?([^?]*)\?='
  $res = $rx.Replace($unfolded, {
    param($m)
    try {
      $cs = $m.Groups[1].Value
      $enc = [Text.Encoding]::GetEncoding($cs)
      $mode = $m.Groups[2].Value.ToUpperInvariant()
      $val = $m.Groups[3].Value
      if ($mode -eq 'B') {
        return $enc.GetString([Convert]::FromBase64String($val))
      } else {
        $q = $val.Replace('_', ' ')
        $bytes = New-Object System.Collections.Generic.List[byte]
        for ($i = 0; $i -lt $q.Length; $i++) {
          if ($q[$i] -eq '=' -and $i + 2 -lt $q.Length -and $q.Substring($i+1, 2) -match '^[0-9A-Fa-f]{2}$') {
            [void]$bytes.Add([Convert]::ToByte($q.Substring($i+1, 2), 16))
            $i += 2
          } else {
            foreach ($b in [Text.Encoding]::ASCII.GetBytes($q[$i])) { [void]$bytes.Add($b) }
          }
        }
        return $enc.GetString($bytes.ToArray())
      }
    } catch { return $m.Value }
  })
  return ($res -replace '\s+', ' ').Trim()
}

function Clean-EmailSnippet([string]$raw) {
  if ([string]::IsNullOrWhiteSpace($raw)) { return "" }
  $txt = $raw -replace '=\r?\n', ''
  # Strip leading MIME part headers if multipart text block was returned
  if ($txt -match '(?s)^--[^\r\n]+\r?\n.*?\r?\n\r?\n(.*)$') { $txt = $Matches[1] }
  $txt = [regex]::Replace($txt, '=[0-9A-Fa-f]{2}', {
    param($m)
    try { [char][Convert]::ToByte($m.Value.Substring(1), 16) } catch { "" }
  })
  $txt = [regex]::Replace($txt, '(?is)<(script|style)[^>]*>.*?</\1>', ' ')
  $txt = [regex]::Replace($txt, '<[^>]+>', ' ')
  $txt = [System.Net.WebUtility]::HtmlDecode($txt)
  $txt = ($txt -replace '\s+', ' ').Trim()
  if ($txt.Length -gt 240) { $txt = $txt.Substring(0, 237) + "..." }
  return $txt
}

function Test-SuspiciousSpam([string]$from, [string]$subject, [string]$snippet) {
  $blob = "$from $subject $snippet".ToLowerInvariant()
  if ($blob -match '\b(unsubscribe|lottery|winner|bitcoin giveaway|urgent account suspended|verify your wallet|hot singles|viagra|casino bonus|free iphone|claim your prize|wire transfer|crypto airdrop)\b') {
    return $true
  }
  return $false
}

function Quote-ImapStr([string]$s) {
  return '"' + ($s -replace '\\', '\\' -replace '"', '\"') + '"'
}

function Read-ImapLineRaw($ssl, [System.Collections.Generic.List[byte]]$buf) {
  $temp = New-Object byte[] 4096
  while ($true) {
    for ($i = 0; $i -lt $buf.Count; $i++) {
      if ($buf[$i] -eq 10) {
        $arr = $buf.GetRange(0, $i + 1).ToArray()
        $buf.RemoveRange(0, $i + 1)
        return ([Text.Encoding]::UTF8.GetString($arr)).TrimEnd("`r", "`n")
      }
    }
    $n = $ssl.Read($temp, 0, $temp.Length)
    if ($n -le 0) { throw "IMAP server closed connection" }
    for ($k = 0; $k -lt $n; $k++) { [void]$buf.Add($temp[$k]) }
  }
}

function Read-ImapLiteralRaw($ssl, [System.Collections.Generic.List[byte]]$buf, [int]$count) {
  $temp = New-Object byte[] 4096
  while ($buf.Count -lt $count) {
    $n = $ssl.Read($temp, 0, $temp.Length)
    if ($n -le 0) { break }
    for ($k = 0; $k -lt $n; $k++) { [void]$buf.Add($temp[$k]) }
  }
  $take = [Math]::Min($count, $buf.Count)
  $arr = $buf.GetRange(0, $take).ToArray()
  $buf.RemoveRange(0, $take)
  return [Text.Encoding]::UTF8.GetString($arr)
}

function Open-ImapSession([string]$imapHost, [int]$imapPort, [string]$email, [string]$password) {
  $tcp = New-Object System.Net.Sockets.TcpClient
  $tcp.ReceiveTimeout = 16000
  $tcp.SendTimeout = 16000
  $iar = $tcp.BeginConnect($imapHost, $imapPort, $null, $null)
  if (-not $iar.AsyncWaitHandle.WaitOne(12000, $false)) {
    $tcp.Close()
    throw "Timed out connecting to ${imapHost}:${imapPort}"
  }
  $tcp.EndConnect($iar)
  $ssl = New-Object System.Net.Security.SslStream($tcp.GetStream(), $false)
  $ssl.ReadTimeout = 16000
  $ssl.WriteTimeout = 16000
  $ssl.AuthenticateAsClient($imapHost)
  $buf = New-Object 'System.Collections.Generic.List[byte]'
  $greet = Read-ImapLineRaw $ssl $buf
  $sess = @{ tcp = $tcp; ssl = $ssl; buf = $buf; tag = 0 }
  $loginResp = Invoke-ImapCmd $sess ("LOGIN " + (Quote-ImapStr $email) + " " + (Quote-ImapStr $password))
  if (-not $loginResp.ok) {
    Close-ImapSession $sess
    throw "Authentication failed: $($loginResp.statusLine)"
  }
  return $sess
}

function Invoke-ImapCmd($sess, [string]$cmd) {
  $sess.tag++
  $t = "A{0:D3}" -f $sess.tag
  $raw = [Text.Encoding]::UTF8.GetBytes("$t $cmd`r`n")
  $sess.ssl.Write($raw, 0, $raw.Length)
  $sess.ssl.Flush()

  $lines = New-Object System.Collections.ArrayList
  $fetches = New-Object System.Collections.ArrayList
  $curFetch = $null
  $statusOk = $false
  $statusLine = ""

  while ($true) {
    $ln = Read-ImapLineRaw $sess.ssl $sess.buf
    [void]$lines.Add($ln)
    if ($ln -match "^\*\s+\d+\s+FETCH\s*\((.*)$") {
      $uidM = $(if ($ln -match 'UID\s+(\d+)') { $Matches[1] } else { "" })
      $flgM = $(if ($ln -match 'FLAGS\s*\(([^)]*)\)') { $Matches[1] } else { "" })
      $curFetch = @{ uid = $uidM; flags = $flgM; header = ""; text = "" }
      [void]$fetches.Add($curFetch)
    } elseif ($curFetch) {
      if (-not $curFetch.uid -and $ln -match 'UID\s+(\d+)') { $curFetch.uid = $Matches[1] }
      if (-not $curFetch.flags -and $ln -match 'FLAGS\s*\(([^)]*)\)') { $curFetch.flags = $Matches[1] }
    }
    while ($ln -match '\{(\d+)\}$') {
      $litLen = [int]$Matches[1]
      $litStr = Read-ImapLiteralRaw $sess.ssl $sess.buf $litLen
      if ($curFetch) {
        if ($ln -match 'BODY\[HEADER') { $curFetch.header += $litStr }
        elseif ($ln -match 'BODY\[TEXT') { $curFetch.text += $litStr }
      }
      $ln = Read-ImapLineRaw $sess.ssl $sess.buf
      [void]$lines.Add($ln)
      if ($curFetch) {
        if (-not $curFetch.uid -and $ln -match 'UID\s+(\d+)') { $curFetch.uid = $Matches[1] }
        if (-not $curFetch.flags -and $ln -match 'FLAGS\s*\(([^)]*)\)') { $curFetch.flags = $Matches[1] }
      }
    }
    if ($ln -match "^$t\s+(OK|NO|BAD)\b(.*)$") {
      $statusOk = ($Matches[1] -eq "OK")
      $statusLine = $ln
      break
    }
  }
  return @{ ok = $statusOk; statusLine = $statusLine; lines = $lines; fetches = $fetches }
}

function Close-ImapSession($sess) {
  if (-not $sess) { return }
  try { $null = Invoke-ImapCmd $sess "LOGOUT" } catch {}
  try { $sess.ssl.Close() } catch {}
  try { $sess.tcp.Close() } catch {}
}

function Find-ImapSpecialFolders($sess) {
  $lr = Invoke-ImapCmd $sess 'LIST "" "*"'
  $spam = ""
  $trash = ""
  foreach ($l in $lr.lines) {
    if ($l -match '^\*\s+LIST\s+\(([^)]*)\)\s+(?:"[^"]+"|NIL)\s+(.+)$') {
      $attrs = $Matches[1]
      $nameRaw = $Matches[2].Trim()
      $nameClean = $nameRaw.Trim('"')
      if (-not $spam -and ($attrs -match '\\Junk' -or $nameClean -match '(?i)^(\[gmail\]/spam|spam|junk|bulk( mail)?)$')) {
        $spam = $nameRaw
      }
      if (-not $trash -and ($attrs -match '\\Trash' -or $nameClean -match '(?i)^(\[gmail\]/trash|trash|deleted( items| messages)?)$')) {
        $trash = $nameRaw
      }
    }
  }
  return @{ spam = $spam; trash = $trash }
}

function Get-OutlookAccessToken($acct) {
  try {
    if (-not $acct -or -not $acct["oauthClientId"]) { return "" }
    $cid = [string]$acct["oauthClientId"]
    $ref = Unprotect-SecretString ([string]$acct["encRefresh"])
    if (-not $ref) { return "" }
    $acc = Unprotect-SecretString ([string]$acct["encAccess"])
    if ($acc -and $acct["expiresUtc"]) {
      $exp = [DateTime]::Parse([string]$acct["expiresUtc"]).ToUniversalTime()
      if ([DateTime]::UtcNow -lt $exp) { return $acc }
    }
    $form = "client_id=$([Uri]::EscapeDataString($cid))&grant_type=refresh_token&refresh_token=$([Uri]::EscapeDataString($ref))&scope=$([Uri]::EscapeDataString('offline_access User.Read Mail.ReadWrite Mail.Send'))"
    $sc = New-Object System.Net.Http.StringContent($form, [Text.Encoding]::UTF8, "application/x-www-form-urlencoded")
    $resp = $Http.PostAsync("https://login.microsoftonline.com/common/oauth2/v2.0/token", $sc).GetAwaiter().GetResult()
    if (-not $resp.IsSuccessStatusCode) { return "" }
    $tok = $jss.DeserializeObject($resp.Content.ReadAsStringAsync().GetAwaiter().GetResult())
    $newAcc = [string]$tok["access_token"]
    foreach ($ea in $script:emailAccounts) {
      if ([string]$ea["email"] -eq [string]$acct["email"]) {
        $ea["encAccess"] = Protect-SecretString $newAcc
        if ($tok["refresh_token"]) { $ea["encRefresh"] = Protect-SecretString ([string]$tok["refresh_token"]) }
        $expSec = $(if ($tok["expires_in"]) { [int]$tok["expires_in"] } else { 3600 })
        $ea["expiresUtc"] = ([DateTime]::UtcNow.AddSeconds($expSec - 60)).ToString("o")
      }
    }
    return $newAcc
  } catch { return "" }
}

function Invoke-GraphJson([string]$token, [string]$method, [string]$url, $bodyObj = $null) {
  $reqMsg = New-Object System.Net.Http.HttpRequestMessage((New-Object System.Net.Http.HttpMethod($method)), $url)
  $reqMsg.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $token)
  if ($null -ne $bodyObj) {
    $reqMsg.Content = New-Object System.Net.Http.StringContent((To-Json $bodyObj), [Text.Encoding]::UTF8, "application/json")
  }
  $resp = $Http.SendAsync($reqMsg).GetAwaiter().GetResult()
  $raw = $resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
  $ok = $resp.IsSuccessStatusCode
  $parsed = $null
  if ($raw) { try { $parsed = $jss.DeserializeObject($raw) } catch {} }
  return @{ ok = $ok; code = [int]$resp.StatusCode; data = $parsed; raw = $raw }
}

function Start-OutlookPKCE([string]$clientId, [string]$emailHint = "") {
  $cid = ($clientId + "").Trim()
  if (-not $cid) { return @{ ok = $false; error = "Paste your Microsoft Azure App Client ID first!" } }
  $rngBytes = New-Object byte[] 48
  [Security.Cryptography.RNGCryptoServiceProvider]::Create().GetBytes($rngBytes)
  $verifier = ConvertTo-Base64Url $rngBytes
  $sha = [Security.Cryptography.SHA256]::Create()
  $challenge = ConvertTo-Base64Url ($sha.ComputeHash([Text.Encoding]::ASCII.GetBytes($verifier)))
  $redirectUri = "http://127.0.0.1:$BoundPort/api/email/oauth-callback"
  $script:outlookPendingOAuth = @{ clientId = $cid; verifier = $verifier; redirectUri = $redirectUri }
  $scopes = "offline_access User.Read Mail.ReadWrite Mail.Send"
  $authUrl = "https://login.microsoftonline.com/common/oauth2/v2.0/authorize?client_id=$([Uri]::EscapeDataString($cid))&response_type=code&redirect_uri=$([Uri]::EscapeDataString($redirectUri))&response_mode=query&scope=$([Uri]::EscapeDataString($scopes))&code_challenge=$([Uri]::EscapeDataString($challenge))&code_challenge_method=S256"
  if ($emailHint) { $authUrl += "&login_hint=$([Uri]::EscapeDataString($emailHint.Trim()))" }
  Start-Process $authUrl | Out-Null
  return @{ ok = $true; authUrl = $authUrl; redirectUri = $redirectUri }
}

function Complete-OutlookCallback([string]$code) {
  try {
    if (-not $code -or -not $script:outlookPendingOAuth) { return $false }
    $cid = [string]$script:outlookPendingOAuth["clientId"]
    $ver = [string]$script:outlookPendingOAuth["verifier"]
    $red = $(if ($script:outlookPendingOAuth["redirectUri"]) { [string]$script:outlookPendingOAuth["redirectUri"] } else { "http://127.0.0.1:$BoundPort/api/email/oauth-callback" })
    $script:outlookPendingOAuth = $null
    $form = "client_id=$([Uri]::EscapeDataString($cid))&grant_type=authorization_code&code=$([Uri]::EscapeDataString($code))&redirect_uri=$([Uri]::EscapeDataString($red))&code_verifier=$([Uri]::EscapeDataString($ver))"
    $sc = New-Object System.Net.Http.StringContent($form, [Text.Encoding]::UTF8, "application/x-www-form-urlencoded")
    $resp = $Http.PostAsync("https://login.microsoftonline.com/common/oauth2/v2.0/token", $sc).GetAwaiter().GetResult()
    if (-not $resp.IsSuccessStatusCode) { return $false }
    $tok = $jss.DeserializeObject($resp.Content.ReadAsStringAsync().GetAwaiter().GetResult())
    $acc = [string]$tok["access_token"]
    $me = Invoke-GraphJson $acc "GET" "https://graph.microsoft.com/v1.0/me" $null
    $em = $(if ($me.ok -and $me.data) { [string]($me.data["mail"] | Where-Object { $_ } | Select-Object -First 1) } else { "" })
    if (-not $em -and $me.data -and $me.data["userPrincipalName"]) { $em = [string]$me.data["userPrincipalName"] }
    if (-not $em) { $em = "outlook-user" }
    $expSec = $(if ($tok["expires_in"]) { [int]$tok["expires_in"] } else { 3600 })
    $acctObj = @{
      email = $em
      provider = "outlook"
      authType = "oauth"
      oauthClientId = $cid
      encAccess = (Protect-SecretString $acc)
      encRefresh = (Protect-SecretString ([string]$tok["refresh_token"]))
      expiresUtc = ([DateTime]::UtcNow.AddSeconds($expSec - 60)).ToString("o")
    }
    Set-RamEmailAccount $acctObj
    return $true
  } catch { return $false }
}

function Fetch-EmailSummary([string]$wantedEmail = "", [int]$limit = 12) {
  $acct = Get-ActiveEmailAccount $wantedEmail
  if (-not $acct) { return @{ ok = $false; error = "No email account connected yet." } }
  if ([string]$acct["authType"] -eq "oauth" -and [string]$acct["provider"] -eq "outlook") {
    $tok = Get-OutlookAccessToken $acct
    if (-not $tok) { return @{ ok = $false; error = "Outlook OAuth token expired — re-link Outlook in Mailbox." } }
    $r = Invoke-GraphJson $tok "GET" "https://graph.microsoft.com/v1.0/me/mailFolders/inbox/messages?`$top=$limit&`$orderby=receivedDateTime desc&`$select=id,subject,from,isRead,receivedDateTime,bodyPreview,internetMessageId" $null
    if (-not $r.ok) { return @{ ok = $false; error = "Outlook Graph API error ($($r.code))" } }
    $jr = Invoke-GraphJson $tok "GET" "https://graph.microsoft.com/v1.0/me/mailFolders/junkemail?`$select=totalItemCount" $null
    $spamCount = $(if ($jr.ok -and $jr.data -and $null -ne $jr.data["totalItemCount"]) { [int]$jr.data["totalItemCount"] } else { 0 })
    $msgs = @()
    $unreadCount = 0
    if ($r.data -and $r.data["value"]) {
      foreach ($m in $r.data["value"]) {
        $fromAddr = ""; $fromName = ""
        if ($m["from"] -and $m["from"]["emailAddress"]) {
          $fromAddr = [string]$m["from"]["emailAddress"]["address"]
          $fromName = [string]$m["from"]["emailAddress"]["name"]
        }
        $fromDisp = $(if ($fromName -and $fromAddr -and $fromName -ne $fromAddr) { "$fromName <$fromAddr>" } elseif ($fromAddr) { $fromAddr } else { $fromName })
        $unr = (-not [bool]$m["isRead"])
        if ($unr) { $unreadCount++ }
        $subj = $(if ($m["subject"]) { [string]$m["subject"] } else { "(no subject)" })
        $snip = $(if ($m["bodyPreview"]) { [string]$m["bodyPreview"] } else { "" })
        $msgs += @{
          uid = [string]$m["id"]
          from = $fromDisp
          fromEmail = $fromAddr
          subject = $subj
          date = ([string]$m["receivedDateTime"])
          unread = $unr
          snippet = $snip
          messageId = [string]$m["internetMessageId"]
          suspectedSpam = (Test-SuspiciousSpam $fromDisp $subj $snip)
        }
      }
    }
    return @{ ok = $true; email = [string]$acct["email"]; provider = "outlook"; spamCount = $spamCount; spamFolder = "Junk Email"; unreadCount = $unreadCount; messages = $msgs }
  }

  $pass = Unprotect-SecretString ([string]$acct["encPass"])
  if (-not $pass) { return @{ ok = $false; error = "Saved password could not be decrypted — re-save your app password." } }
  $sess = $null
  try {
    $sess = Open-ImapSession ([string]$acct["imapHost"]) ([int]$acct["imapPort"]) ([string]$acct["email"]) $pass
    $folders = Find-ImapSpecialFolders $sess
    $sel = Invoke-ImapCmd $sess "SELECT INBOX"
    if (-not $sel.ok) { throw "Could not open INBOX" }
    $existsCount = 0
    foreach ($l in $sel.lines) {
      if ($l -match '^\*\s+(\d+)\s+EXISTS\b') { $existsCount = [int]$Matches[1] }
    }
    $msgs = @()
    $unreadCount = 0
    if ($existsCount -gt 0) {
      $startSeq = [Math]::Max(1, $existsCount - $limit + 1)
      $fRes = Invoke-ImapCmd $sess "FETCH ${startSeq}:${existsCount} (UID FLAGS BODY.PEEK[HEADER.FIELDS (FROM SUBJECT DATE MESSAGE-ID)] BODY.PEEK[TEXT]<0.1200>)"
      $fList = @($fRes.fetches)
      [Array]::Reverse($fList)
      foreach ($f in $fList) {
        $hdr = [string]$f.header
        $fromRaw = $(if ($hdr -match '(?im)^From:\s*(.+?)(?=\r?\n[^\s]|\z)') { $Matches[1] } else { "" })
        $subjRaw = $(if ($hdr -match '(?im)^Subject:\s*(.+?)(?=\r?\n[^\s]|\z)') { $Matches[1] } else { "(no subject)" })
        $dateRaw = $(if ($hdr -match '(?im)^Date:\s*(.+?)(?=\r?\n[^\s]|\z)') { $Matches[1] } else { "" })
        $midRaw  = $(if ($hdr -match '(?im)^Message-ID:\s*(.+?)(?=\r?\n[^\s]|\z)') { $Matches[1].Trim() } else { "" })
        $fromDec = Decode-MimeHeader $fromRaw
        $subjDec = Decode-MimeHeader $subjRaw
        if (-not $subjDec) { $subjDec = "(no subject)" }
        $fromEmail = $(if ($fromDec -match '<([^>]+)>') { $Matches[1].Trim() } elseif ($fromDec -match '[\w.\-+]+@[\w.\-]+\.\w+') { $Matches[0] } else { $fromDec })
        $unr = -not ($f.flags -match '\\Seen')
        if ($unr) { $unreadCount++ }
        $snip = Clean-EmailSnippet ([string]$f.text)
        $msgs += @{
          uid = [string]$f.uid
          from = $fromDec
          fromEmail = $fromEmail
          subject = $subjDec
          date = $dateRaw.Trim()
          unread = $unr
          snippet = $snip
          messageId = $midRaw
          suspectedSpam = (Test-SuspiciousSpam $fromDec $subjDec $snip)
        }
      }
    }
    $spamCount = 0
    if ($folders.spam) {
      try {
        $spStat = Invoke-ImapCmd $sess ("STATUS " + $folders.spam + " (MESSAGES)")
        foreach ($l in $spStat.lines) {
          if ($l -match 'MESSAGES\s+(\d+)') { $spamCount = [int]$Matches[1]; break }
        }
      } catch {}
    }
    return @{ ok = $true; email = [string]$acct["email"]; provider = [string]$acct["provider"]; spamCount = $spamCount; spamFolder = $folders.spam.Trim('"'); unreadCount = $unreadCount; messages = $msgs }
  } catch {
    return @{ ok = $false; error = [string]$_.Exception.Message }
  } finally {
    Close-ImapSession $sess
  }
}

function Clear-AccountSpam([string]$wantedEmail = "", $extraInboxUids = @()) {
  $acct = Get-ActiveEmailAccount $wantedEmail
  if (-not $acct) { return @{ ok = $false; error = "No email account connected." } }
  if ([string]$acct["authType"] -eq "oauth" -and [string]$acct["provider"] -eq "outlook") {
    $tok = Get-OutlookAccessToken $acct
    if (-not $tok) { return @{ ok = $false; error = "Outlook token expired." } }
    $r = Invoke-GraphJson $tok "GET" "https://graph.microsoft.com/v1.0/me/mailFolders/junkemail/messages?`$top=50&`$select=id" $null
    $cleared = 0
    if ($r.ok -and $r.data -and $r.data["value"]) {
      foreach ($m in $r.data["value"]) {
        $dr = Invoke-GraphJson $tok "DELETE" ("https://graph.microsoft.com/v1.0/me/messages/" + [Uri]::EscapeDataString([string]$m["id"])) $null
        if ($dr.ok) { $cleared++ }
      }
    }
    foreach ($eu in $extraInboxUids) {
      if ($eu) {
        $dr2 = Invoke-GraphJson $tok "DELETE" ("https://graph.microsoft.com/v1.0/me/messages/" + [Uri]::EscapeDataString([string]$eu)) $null
        if ($dr2.ok) { $cleared++ }
      }
    }
    return @{ ok = $true; deletedCount = $cleared; folder = "Junk Email" }
  }

  $pass = Unprotect-SecretString ([string]$acct["encPass"])
  if (-not $pass) { return @{ ok = $false; error = "Password unavailable." } }
  $sess = $null
  try {
    $sess = Open-ImapSession ([string]$acct["imapHost"]) ([int]$acct["imapPort"]) ([string]$acct["email"]) $pass
    $folders = Find-ImapSpecialFolders $sess
    $deleted = 0
    if ($extraInboxUids -and @($extraInboxUids).Count -gt 0) {
      $null = Invoke-ImapCmd $sess "SELECT INBOX"
      $csv = (@($extraInboxUids | Where-Object { $_ -match '^\d+$' }) -join ",")
      if ($csv) {
        if ($folders.trash) { $null = Invoke-ImapCmd $sess "UID COPY $csv $($folders.trash)" }
        $null = Invoke-ImapCmd $sess "UID STORE $csv +FLAGS.SILENT (\Deleted)"
        $null = Invoke-ImapCmd $sess "EXPUNGE"
        $deleted += (@($extraInboxUids | Where-Object { $_ -match '^\d+$' })).Count
      }
    }
    $spName = $folders.spam
    if ($spName) {
      $spSel = Invoke-ImapCmd $sess "SELECT $spName"
      if ($spSel.ok) {
        $spS = Invoke-ImapCmd $sess "UID SEARCH ALL"
        $spIds = @()
        foreach ($l in $spS.lines) {
          if ($l -match '^\*\s+SEARCH\s+(.+)$') {
            $spIds = @($Matches[1].Trim() -split '\s+' | Where-Object { $_ -match '^\d+$' })
            break
          }
        }
        if ($spIds.Count -gt 0) {
          $null = Invoke-ImapCmd $sess "UID STORE 1:* +FLAGS.SILENT (\Deleted)"
          $null = Invoke-ImapCmd $sess "EXPUNGE"
          $deleted += $spIds.Count
        }
      }
    }
    return @{ ok = $true; deletedCount = $deleted; folder = $(if ($spName) { $spName.Trim('"') } else { "Spam" }) }
  } catch {
    return @{ ok = $false; error = [string]$_.Exception.Message }
  } finally {
    Close-ImapSession $sess
  }
}

function Invoke-AccountMessageAction([string]$cmd, [string]$uid, [string]$wantedEmail = "") {
  if (-not $uid) { return @{ ok = $false; error = "Missing message id." } }
  $acct = Get-ActiveEmailAccount $wantedEmail
  if (-not $acct) { return @{ ok = $false; error = "No email account connected." } }
  if ([string]$acct["authType"] -eq "oauth" -and [string]$acct["provider"] -eq "outlook") {
    $tok = Get-OutlookAccessToken $acct
    if (-not $tok) { return @{ ok = $false; error = "Outlook token expired." } }
    $eid = [Uri]::EscapeDataString($uid)
    if ($cmd -eq "markRead") {
      $r = Invoke-GraphJson $tok "PATCH" "https://graph.microsoft.com/v1.0/me/messages/$eid" @{ isRead = $true }
      return @{ ok = $r.ok }
    } elseif ($cmd -eq "trash") {
      $r = Invoke-GraphJson $tok "POST" "https://graph.microsoft.com/v1.0/me/messages/$eid/move" @{ destinationId = "deleteditems" }
      return @{ ok = $r.ok }
    } elseif ($cmd -eq "markSpam") {
      $r = Invoke-GraphJson $tok "POST" "https://graph.microsoft.com/v1.0/me/messages/$eid/move" @{ destinationId = "junkemail" }
      return @{ ok = $r.ok }
    }
    return @{ ok = $false }
  }
  if ($uid -notmatch '^\d+$') { return @{ ok = $false; error = "Invalid IMAP UID." } }
  $pass = Unprotect-SecretString ([string]$acct["encPass"])
  if (-not $pass) { return @{ ok = $false; error = "Password unavailable." } }
  $sess = $null
  try {
    $sess = Open-ImapSession ([string]$acct["imapHost"]) ([int]$acct["imapPort"]) ([string]$acct["email"]) $pass
    $folders = Find-ImapSpecialFolders $sess
    $null = Invoke-ImapCmd $sess "SELECT INBOX"
    if ($cmd -eq "markRead") {
      $r = Invoke-ImapCmd $sess "UID STORE $uid +FLAGS.SILENT (\Seen)"
      return @{ ok = $r.ok }
    } elseif ($cmd -eq "trash") {
      if ($folders.trash) { $null = Invoke-ImapCmd $sess "UID COPY $uid $($folders.trash)" }
      $r = Invoke-ImapCmd $sess "UID STORE $uid +FLAGS.SILENT (\Deleted)"
      $null = Invoke-ImapCmd $sess "EXPUNGE"
      return @{ ok = $r.ok }
    } elseif ($cmd -eq "markSpam") {
      if ($folders.spam) { $null = Invoke-ImapCmd $sess "UID COPY $uid $($folders.spam)" }
      $r = Invoke-ImapCmd $sess "UID STORE $uid +FLAGS.SILENT (\Deleted)"
      $null = Invoke-ImapCmd $sess "EXPUNGE"
      return @{ ok = $r.ok }
    }
    return @{ ok = $false }
  } catch {
    return @{ ok = $false; error = [string]$_.Exception.Message }
  } finally {
    Close-ImapSession $sess
  }
}

function Send-AccountEmail([string]$to, [string]$subject, [string]$bodyText, [string]$inReplyTo = "", [string]$uid = "", [string]$wantedEmail = "") {
  $toClean = ($to + "").Trim()
  if (-not $toClean -or $toClean -notmatch '@') { return @{ ok = $false; error = "Invalid recipient email address." } }
  $acct = Get-ActiveEmailAccount $wantedEmail
  if (-not $acct) { return @{ ok = $false; error = "No email account connected." } }

  if ([string]$acct["authType"] -eq "oauth" -and [string]$acct["provider"] -eq "outlook") {
    $tok = Get-OutlookAccessToken $acct
    if (-not $tok) { return @{ ok = $false; error = "Outlook token expired." } }
    if ($uid) {
      $r = Invoke-GraphJson $tok "POST" ("https://graph.microsoft.com/v1.0/me/messages/" + [Uri]::EscapeDataString($uid) + "/reply") @{ comment = $bodyText }
      return @{ ok = $r.ok; error = $(if ($r.ok) { "" } else { "Outlook reply failed ($($r.code))" }) }
    } else {
      $msgPayload = @{
        message = @{
          subject = $(if ($subject) { $subject } else { "(no subject)" })
          body = @{ contentType = "Text"; content = $bodyText }
          toRecipients = @( @{ emailAddress = @{ address = $toClean } } )
        }
      }
      $r = Invoke-GraphJson $tok "POST" "https://graph.microsoft.com/v1.0/me/sendMail" $msgPayload
      return @{ ok = $r.ok; error = $(if ($r.ok) { "" } else { "Outlook send failed ($($r.code))" }) }
    }
  }

  $pass = Unprotect-SecretString ([string]$acct["encPass"])
  if (-not $pass) { return @{ ok = $false; error = "Password unavailable." } }
  try {
    $fromEmail = [string]$acct["email"]
    $smtp = New-Object System.Net.Mail.SmtpClient([string]$acct["smtpHost"], [int]$acct["smtpPort"])
    $smtp.EnableSsl = $true
    $smtp.Timeout = 16000
    $smtp.Credentials = New-Object System.Net.NetworkCredential($fromEmail, $pass)
    $mm = New-Object System.Net.Mail.MailMessage
    $mm.From = New-Object System.Net.Mail.MailAddress($fromEmail)
    $mm.To.Add($toClean)
    $mm.Subject = $(if ($subject) { $subject } else { "(no subject)" })
    $mm.Body = $bodyText
    $mm.IsBodyHtml = $false
    if ($inReplyTo) {
      $null = $mm.Headers.Add("In-Reply-To", $inReplyTo)
      $null = $mm.Headers.Add("References", $inReplyTo)
    }
    $smtp.Send($mm)
    $mm.Dispose()
    $smtp.Dispose()
    if ($uid -and $uid -match '^\d+$') {
      try {
        $s2 = Open-ImapSession ([string]$acct["imapHost"]) ([int]$acct["imapPort"]) $fromEmail $pass
        $null = Invoke-ImapCmd $s2 "SELECT INBOX"
        $null = Invoke-ImapCmd $s2 "UID STORE $uid +FLAGS.SILENT (\Seen \Answered)"
        Close-ImapSession $s2
      } catch {}
    }
    return @{ ok = $true }
  } catch {
    return @{ ok = $false; error = [string]$_.Exception.Message }
  }
}

# ==================== LIVE MARKET & WEB DISCOVERY TOOLS ====================

$SteamIconsPath = Join-Path $DataDir "steam_icons.json"
$script:steamIconCache = @{
  "440-Mann Co. Supply Crate Key" = "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEAaR4uURrwvz0N252yVaDVWrRTno9m4ccG2GNqxlQoZrC2aG9hcVGUWflbX_drrVu5UGki5sAij6tOtQ/256fx256f"
  "440-Tour of Duty Ticket" = "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEGegouSRLhsz1Xt8TnH_WJRuNVy49itMUB32JtklgoN7OzZTQxJFPEV_lfBa1irV-9C3Zr6sU6AdH457UBdvwbXdU/256fx256f"
  "440-Earbuds" = "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEObRUTSB_xhzRCms_jQ_HaCeJSn99svMUMjm84kFUuYLWxMzZhdFCbUKZfCqVirVq5CHM0u58tRNmx2VWx5ls/256fx256f"
  "440-A Distinctive Lack of Hue" = "https://community.fastly.steamstatic.com/economy/image/IzMF03bi9WpSBq-S-ekoE33L-iLqGFHVaU25ZzQNQcXdEH9myp0erksICfTYffEcEJhnqWSMU5PShIcCxWVd2H5fLn-siSQrbOhrZcLFzwvo7vKMFXrjazbKEC3YDlltU7ILYTmKrTT3t-mdE2nBQewrRwpRKfEHoGxPOM3aPhM8045d-zTgwxczDhgvXrHVMg0/256fx256f"
  "440-Backpack Expander" = "https://community.fastly.steamstatic.com/economy/image/fWFc82js0fmoRAP-qOIPu5THSWqfSmTELLqcUywGkijVjZULUrsm1j-9xgEJbQQaTRrhswdGkNjnA_aJGt8Mmsgy4N5UjW5uwAd4ZrDlMmI1J1zGWPYNCqY7ol-_XiRmv587VdHvrr0CL13uqsKYZJhWvX8I/256fx256f"
  "730-AK-47 | Redline (Field-Tested)" = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwlcK3wiFO0POlPPNSI_-RHGavzedxuPUnFniykEtzsWWBzoyuIiifaAchDZUjTOZe4RC_w4buM-6z7wzbgokUyzK-0H08hRGDMA/256fx256f"
  "730-AWP | Asiimov (Field-Tested)" = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwiYbf_jdk7uW-V6V-Kf2cGFidxOp_pewnF3nhxEt0sGnSzN76dH3GOg9xC8FyEORftRe-x9PuYurq71bW3d8UnjK-0H0YSTpMGQ/256fx256f"
  "730-AWP | Asiimov (Battle-Scarred)" = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLwiYbf_jdk7uW-V6V-Kf2cGFidxOp_pewnF3nhxEt0sGnSzN76dH3GOg9xC8FyEORftRe-x9PuYurq71bW3d8UnjK-0H0YSTpMGQ/256fx256f"
  "730-USP-S | Cortex (Minimal Wear)" = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyLkjYbf7itX6vytbbZSI-WsG3SA_u1jpN5lRi67gVNz4G7Qm938cS_Da1AhXpB1EeVb4xm4mtDjN7vj4A3b2NpGyCr52i4Y8G81tMzdoYZ7/256fx256f"
  "730-Desert Eagle | Printstream (Field-Tested)" = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL1m5fn8Sdk7OeRbKFsJ8-DHG6e1f1iouRoQha_nBovp3OGmdeqInyVP1V0XsYlRbEI50a5wNyzZr605AyI3t5MmCSohylAuC89_a9cBoMY9UkV/256fx256f"
  "730-Glock-18 | Water Elemental (Minimal Wear)" = "https://community.akamai.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGIGz3UqlXOLrxM-vMGmW8VNxu5Dx60noTyL2kpnj9h1Y-s2pZKtuK72fB3aFxP11te99cCW6khUz_TjVyompc3-QOFR2DJQkFOMJtBbqk9LlY-7n5QLZjtkTxCWqhixPv311o7FVIf8eASQ/256fx256f"
  "730-Kilowatt Case" = "https://community.fastly.steamstatic.com/economy/image/i0CoZ81Ui0m-9KwlBY1L_18myuGuq1wfhWSaZgMttyVfPaERSR0Wqmu7LAocGJKz2lu_XsnXwtmkJjSU91dh8bj35VTqVBP4io_frnEVvqf_a6VoIfGSXz7Hlbwg57QwSS_mxhl15jiGyN37c3_GZw91W8BwRflK7EfKsa2sfw/256fx256f"
}
if (Test-Path $SteamIconsPath) {
  try {
    $savedIcons = $jss.DeserializeObject([IO.File]::ReadAllText($SteamIconsPath, [Text.Encoding]::UTF8))
    if ($savedIcons) {
      foreach ($k in $savedIcons.Keys) {
        if ($savedIcons[$k]) { $script:steamIconCache[$k] = [string]$savedIcons[$k] }
      }
    }
  } catch {}
}

$script:cs2SkinIcons = $null
function Get-Cs2SkinIcon([string]$hashName) {
  try {
    if (-not $script:cs2SkinIcons) {
      $script:cs2SkinIcons = @{}
      foreach ($epInfo in @(
        @{ file = (Join-Path $DataDir "cs2_skins.json"); url = "https://raw.githubusercontent.com/ByMykel/CSGO-API/main/public/api/en/skins.json" },
        @{ file = (Join-Path $DataDir "cs2_crates.json"); url = "https://raw.githubusercontent.com/ByMykel/CSGO-API/main/public/api/en/crates.json" }
      )) {
        $raw = ""
        if ((Test-Path $epInfo.file) -and (((Get-Date) - (Get-Item $epInfo.file).LastWriteTime).TotalDays -lt 7)) {
          $raw = [IO.File]::ReadAllText($epInfo.file, [Text.Encoding]::UTF8)
        } else {
          $raw = $Http.GetStringAsync($epInfo.url).GetAwaiter().GetResult()
          if ($raw) { [IO.File]::WriteAllText($epInfo.file, $raw, [Text.Encoding]::UTF8) }
        }
        if ($raw) {
          $oldMax = $jss.MaxJsonLength
          $jss.MaxJsonLength = 67108864
          $arr = $jss.DeserializeObject($raw)
          $jss.MaxJsonLength = $oldMax
          foreach ($entry in $arr) {
            $nm = ([string]$entry["name"]).Trim().ToLowerInvariant()
            $img = [string]$entry["image"]
            if ($nm -and $img -and -not $script:cs2SkinIcons.ContainsKey($nm)) {
              $script:cs2SkinIcons[$nm] = $img
            }
          }
        }
      }
    }
    $clean = ($hashName -replace '\s*\((Factory New|Minimal Wear|Field-Tested|Well-Worn|Battle-Scarred)\)$', '' -replace '^(StatTrak™|Souvenir|★)\s*', '').Trim().ToLowerInvariant()
    if ($script:cs2SkinIcons.ContainsKey($clean)) { return $script:cs2SkinIcons[$clean] }
  } catch {}
  return ""
}

function Save-SteamIconCache([string]$ck, [string]$url) {
  $script:steamIconCache[$ck] = $url
  try { [IO.File]::WriteAllText($SteamIconsPath, (To-Json $script:steamIconCache), [Text.Encoding]::UTF8) } catch {}
}

function Get-SteamListingIcon([int]$appid, [string]$hashName) {
  $ck = "$appid-$hashName"
  if ($script:steamIconCache.ContainsKey($ck) -and $script:steamIconCache[$ck]) { return $script:steamIconCache[$ck] }

  if ($appid -eq 730) {
    $csUrl = Get-Cs2SkinIcon $hashName
    if ($csUrl) { Save-SteamIconCache $ck $csUrl; return $csUrl }
  }

  try {
    $lUrl = "https://steamcommunity.com/market/listings/$appid/$([Uri]::EscapeDataString($hashName))"
    $html = $Http.GetStringAsync($lUrl).GetAwaiter().GetResult()
    if ($html -match '(?:economy/image/|https://community\.(?:fastly\.|akamai\.)?steamstatic\.com/economy/image/)([A-Za-z0-9_\-/+=]{24,})') {
      $token = ([string]$Matches[1] -split '/')[0]
      if ($token.Length -gt 20) {
        $full = "https://community.fastly.steamstatic.com/economy/image/$token/256fx256f"
        Save-SteamIconCache $ck $full
        return $full
      }
    }
  } catch {}

  if ($appid -eq 440) {
    try {
      $wName = ($hashName -replace '^(Strange|Vintage|Genuine|Unusual|Haunted|Collector''s)\s+', '').Trim()
      $wUrl = "https://wiki.teamfortress.com/w/api.php?action=query&titles=$([Uri]::EscapeDataString($wName))&prop=pageimages&format=json&pithumbsize=256&redirects=1"
      $wObj = $jss.DeserializeObject($Http.GetStringAsync($wUrl).GetAwaiter().GetResult())
      $pages = $wObj["query"]["pages"]
      foreach ($pk in $pages.Keys) {
        if ($pages[$pk]["thumbnail"] -and $pages[$pk]["thumbnail"]["source"]) {
          $src = [string]$pages[$pk]["thumbnail"]["source"]
          Save-SteamIconCache $ck $src
          return $src
        }
      }
    } catch {}
  }
  return ""
}

function Lookup-SteamItem([int]$appid, [string]$gameLabel, [string]$query) {
  $qTrim = $query.Trim()
  $candidates = New-Object System.Collections.ArrayList
  [void]$candidates.Add($qTrim)
  if ($qTrim -match '^AK-?47\s+(.+)$' -and -not $qTrim.Contains('|')) {
    $rest = $Matches[1].Trim()
    [void]$candidates.Add("AK-47 | $rest (Field-Tested)")
    [void]$candidates.Add("AK-47 | $rest (Minimal Wear)")
  } elseif ($qTrim -match '^(AWP|USP-S|M4A4|M4A1-S|Desert Eagle|Glock-18)\s+(.+)$' -and -not $qTrim.Contains('|')) {
    $wep = $Matches[1]; $rest = $Matches[2].Trim()
    [void]$candidates.Add("$wep | $rest (Field-Tested)")
    [void]$candidates.Add("$wep | $rest (Minimal Wear)")
    [void]$candidates.Add("$wep | $rest (Battle-Scarred)")
  } elseif ($appid -eq 730 -and $qTrim -notmatch '\((Factory New|Minimal Wear|Field-Tested|Well-Worn|Battle-Scarred)\)$' -and $qTrim -notmatch '(Case|Capsule|Key|Sticker|Pin)$') {
    [void]$candidates.Add("$qTrim (Field-Tested)")
    [void]$candidates.Add("$qTrim (Minimal Wear)")
  }
  if ($appid -eq 440 -and $qTrim -ieq "TF2 Key") { [void]$candidates.Add("Mann Co. Supply Crate Key") }
  if ($appid -eq 440 -and $qTrim -notmatch '^Unusual\s' -and $qTrim -notmatch 'Key|Ticket|Expander|Earbuds|Tag|Hue') {
    [void]$candidates.Add("Strange $qTrim")
    [void]$candidates.Add("Vintage $qTrim")
    [void]$candidates.Add("Genuine $qTrim")
  }

  foreach ($cand in $candidates) {
    try {
      $ovUrl = "https://steamcommunity.com/market/priceoverview/?appid=$appid&currency=3&market_hash_name=$([Uri]::EscapeDataString($cand))"
      $ovJson = $Http.GetStringAsync($ovUrl).GetAwaiter().GetResult()
      $ov = $jss.DeserializeObject($ovJson)
      if ($ov -and $ov["success"] -and ($ov["lowest_price"] -or $ov["median_price"])) {
        $low = $(if ($ov["lowest_price"]) { [string]$ov["lowest_price"] } else { [string]$ov["median_price"] })
        $med = $(if ($ov["median_price"]) { [string]$ov["median_price"] } else { $low })
        $num = (Parse-PriceNumber $(if ($low) { $low } else { $med }))
        if ($num -gt 0) {
          $vol = $(if ($ov["volume"]) { "$($ov['volume']) sold (24h)" } else { "Steam Community Market" })
          $iconUrl = Get-SteamListingIcon $appid $cand
          return @{
            ok = $true; game = $gameLabel; name = $cand; subtitle = "$gameLabel Community Market"
            lowestEur = $low; trendEur = $med
            numericPrice = $num
            volume = $vol; imageUrl = $iconUrl
            marketUrl = "https://steamcommunity.com/market/listings/$appid/$([Uri]::EscapeDataString($cand))"
          }
        }
      }
    } catch {}
  }

  return @{ ok = $false; error = "Could not find active Steam Market EUR listings for '$query' (try exact wear like '(Field-Tested)' or 'Mann Co. Supply Crate Key')." }
}

$script:tcgGroupsByCat = @{}
$script:tcgProductsByGroup = @{}

function Get-TcgCsvGroups([int]$catId) {
  if ($script:tcgGroupsByCat.ContainsKey($catId)) { return $script:tcgGroupsByCat[$catId] }
  $cacheFile = Join-Path $DataDir "tcg_groups_$catId.json"
  try {
    if ((Test-Path $cacheFile) -and (((Get-Date) - (Get-Item $cacheFile).LastWriteTime).TotalHours -lt 72)) {
      $raw = [IO.File]::ReadAllText($cacheFile, [Text.Encoding]::UTF8)
      $parsed = $jss.DeserializeObject($raw)
      if ($parsed -and $parsed["results"]) {
        $script:tcgGroupsByCat[$catId] = $parsed["results"]
        return $parsed["results"]
      }
    }
    $raw = $Http.GetStringAsync("https://tcgcsv.com/tcgplayer/$catId/groups").GetAwaiter().GetResult()
    if ($raw) {
      [IO.File]::WriteAllText($cacheFile, $raw, [Text.Encoding]::UTF8)
      $parsed = $jss.DeserializeObject($raw)
      if ($parsed -and $parsed["results"]) {
        $script:tcgGroupsByCat[$catId] = $parsed["results"]
        return $parsed["results"]
      }
    }
  } catch {}
  return @()
}

function Normalize-SetTokens([string]$s) {
  $n = ($s -replace '^[A-Za-z0-9]{2,5}\s*:\s*', '' -replace '[^a-zA-Z0-9 ]', ' ' -replace '\s+', ' ').Trim().ToLowerInvariant()
  $n = ($n -replace '\bpromos\b', 'promo' -replace '\bcollections\b', 'collection')
  return $n
}

function Resolve-TcgCsvImage([string]$cardName, [string]$setName, [string]$cardNum, [string]$lang) {
  if ([string]::IsNullOrWhiteSpace($setName)) { return "" }
  $cats = $(if ($lang -eq "JP") { @(85, 3) } else { @(3, 85) })
  $cleanSet = Normalize-SetTokens $setName
  $cleanCard = ($cardName -replace '\s*\([^)]*\)', '' -replace '\s+-\s+\d+$', '').Trim().ToLowerInvariant()
  $numPrefix = (($cardNum -split '/')[0] -replace '^0+', '').Trim().ToLowerInvariant()

  foreach ($catId in $cats) {
    $groups = Get-TcgCsvGroups $catId
    if (-not $groups -or $groups.Count -eq 0) { continue }
    $matchedGroup = $null
    $bestScore = 0
    foreach ($g in $groups) {
      $gn = Normalize-SetTokens ([string]$g["name"])
      if ($gn.Length -lt 3) { continue }
      $sc = 0
      if ($gn -eq $cleanSet) { $sc = 100 }
      elseif ($gn.EndsWith(" $cleanSet") -or $cleanSet.EndsWith(" $gn")) { $sc = 80 }
      elseif ($gn.Contains($cleanSet) -or ($cleanSet.Length -ge 6 -and $cleanSet.Contains($gn))) { $sc = 50 }
      if ($sc -gt $bestScore) {
        $bestScore = $sc
        $matchedGroup = $g
        if ($sc -eq 100) { break }
      }
    }
    if ($matchedGroup) {
      $gid = [string]$matchedGroup["groupId"]
      $gKey = "$catId-$gid"
      if (-not $script:tcgProductsByGroup.ContainsKey($gKey)) {
        try {
          $pRaw = $Http.GetStringAsync("https://tcgcsv.com/tcgplayer/$catId/$gid/products").GetAwaiter().GetResult()
          $pObj = $jss.DeserializeObject($pRaw)
          if ($pObj -and $pObj["results"]) { $script:tcgProductsByGroup[$gKey] = $pObj["results"] }
        } catch {}
      }
      $prods = $script:tcgProductsByGroup[$gKey]
      if ($prods) {
        $bestImg = ""
        foreach ($p in $prods) {
          $pn = ([string]$p["name"]).ToLowerInvariant()
          $iu = [string]$p["imageUrl"]
          if (-not $iu) { continue }
          if ($pn -match '\b(tin|figure collection|booster|box|etb|trainer box|blister|bundle|deck)\b') { continue }
          $extNum = ""
          if ($p["extendedData"]) {
            foreach ($ed in $p["extendedData"]) {
              if ([string]$ed["name"] -eq "Number") {
                $extNum = (([string]$ed["value"] -split '/')[0] -replace '^0+', '').Trim().ToLowerInvariant()
              }
            }
          }
          $firstWord = ($cleanCard -split '\s+')[0]
          $nameOk = ($cleanCard -ne "" -and $pn.Contains($cleanCard)) -or ($firstWord.Length -ge 3 -and $pn.Contains($firstWord))
          $numOk = ($numPrefix -ne "") -and ($extNum -eq $numPrefix -or $pn.Contains($cardNum.ToLowerInvariant()))
          if ($nameOk -and $numOk) {
            return ($iu -replace '_200w\.jpg$', '_in_400x400.jpg')
          }
          if ($nameOk -and $extNum -ne "" -and -not $bestImg) {
            $bestImg = ($iu -replace '_200w\.jpg$', '_in_400x400.jpg')
          }
        }
        if ($bestImg) { return $bestImg }
      }
    }
  }
  return ""
}

function Resolve-LimitlessImage([string]$qText) {
  try {
    $html = $Http.GetStringAsync("https://limitlesstcg.com/cards?q=$([Uri]::EscapeDataString($qText))").GetAwaiter().GetResult()
    if ($html -match '(https://limitlesstcg\.nyc3\.cdn\.digitaloceanspaces\.com/tpci/[^"''\s>]+\.(?:png|jpg|webp))') {
      return ([string]$Matches[1] -replace '_XS\.png$', '_LG.png' -replace '_SM\.png$', '_LG.png')
    }
  } catch {}
  return ""
}

function Lookup-PokemonCard([string]$query) {
  $localHit = $null
  if (Test-Path $PortfolioCsvPath) {
    try {
      $ql = ($query -replace '#', '').ToLowerInvariant().Trim()
      $rows = Import-Csv $PortfolioCsvPath
      $tokens = $ql -split '\s+' | Where-Object { $_ -ne '' }
      foreach ($r in $rows) {
        $comb = "$($r.CardName) $($r.SetName) $($r.CardNumber)".ToLowerInvariant()
        $allMatch = ($tokens.Count -gt 0)
        foreach ($tk in $tokens) {
          if (-not $comb.Contains($tk)) { $allMatch = $false; break }
        }
        if ($allMatch -or $r.CardName.ToLowerInvariant() -eq $ql) {
          $localHit = $r; break
        }
      }
    } catch {}
  }

  $imgUrl = ""; $apiName = $query; $apiSet = "Pokémon TCG"; $apiLow = ""; $apiTrend = ""; $apiNum = 0.0

  # 1. Exact TCGplayer / Collectr Set + Card Number High-Res Scan via TCGCSV!
  if ($localHit) {
    $imgUrl = Resolve-TcgCsvImage ([string]$localHit.CardName) ([string]$localHit.SetName) ([string]$localHit.CardNumber) ([string]$localHit.Language)
  }

  # 2. LimitlessTCG High-Res Card Scan
  if (-not $imgUrl) {
    $limQ = $(if ($localHit) { "$($localHit.CardName) $(($localHit.CardNumber -split '/')[0])" } else { $query })
    $imgUrl = Resolve-LimitlessImage $limQ
  }

  # 3. TCGdex High-Res Card Scan + Live Cardmarket EUR Prices
  try {
    $baseSearch = $(if ($localHit) { [string]$localHit.CardName } else { $query })
    $cleanName = ($baseSearch -replace '\s*\([^)]*\)', '' -replace '#?\b\d+/\d+\b', '' -replace '\s+-?\s*\b\d{1,3}\b$', '').Trim()
    if (-not $cleanName) { $cleanName = $query }
    $listJson = $Http.GetStringAsync("https://api.tcgdex.net/v2/en/cards?name=$([Uri]::EscapeDataString($cleanName))").GetAwaiter().GetResult()
    $arr = $jss.DeserializeObject($listJson)
    if ((-not $arr -or $arr.Count -eq 0) -and ($cleanName -match '^Mega\s+(.+?)(?:\s+[XY])?(?:\s+ex)?$')) {
      # Also try M-prefix or base species if 'Mega Charizard X ex' isn't in older TCGdex sets
      $altName = $Matches[1].Trim()
      $listJson = $Http.GetStringAsync("https://api.tcgdex.net/v2/en/cards?name=$([Uri]::EscapeDataString($altName))").GetAwaiter().GetResult()
      $arr = $jss.DeserializeObject($listJson)
    }
    if ($arr -and $arr.Count -gt 0) {
      $chosen = $null
      for ($i = $arr.Count - 1; $i -ge 0; $i--) {
        if ($arr[$i]["image"]) { $chosen = $arr[$i]; break }
      }
      if (-not $chosen) { $chosen = $arr[$arr.Count - 1] }
      $cid = [string]$chosen["id"]
      $detJson = $Http.GetStringAsync("https://api.tcgdex.net/v2/en/cards/$([Uri]::EscapeDataString($cid))").GetAwaiter().GetResult()
      $det = $jss.DeserializeObject($detJson)
      $apiName = [string]$det["name"]
      if ($det["localId"]) { $apiName += " #$($det['localId'])" }
      if (-not $imgUrl -and $det["image"]) { $imgUrl = "$($det['image'])/high.png" }
      if ($det["set"] -and $det["set"]["name"]) { $apiSet = [string]$det["set"]["name"] }
      if ($det["pricing"] -and $det["pricing"]["cardmarket"]) {
        $cm = $det["pricing"]["cardmarket"]
        if ($null -ne $cm["low"]) { $apiLow = ("€{0:N2}" -f [double]$cm["low"]) }
        if ($null -ne $cm["trend"]) {
          $apiNum = [double]$cm["trend"]
          $apiTrend = ("€{0:N2}" -f $apiNum)
        }
      }
    }
  } catch {}

  if ($localHit) {
    return @{
      ok = $true; game = "Pokémon"
      name = "$($localHit.CardName) #$($localHit.CardNumber)"
      subtitle = "$($localHit.SetName) ($($localHit.Language) • In Your Local Portfolio!)"
      lowestEur = "€$($localHit.CheapestNM_UnitEUR)"; trendEur = "€$($localHit.RealisticTrend_UnitEUR)"
      numericPrice = (Parse-PriceNumber $localHit.RealisticTrend_UnitEUR)
      volume = [string]$localHit.ConditionGrade; imageUrl = $imgUrl
      marketUrl = "https://www.cardmarket.com/en/Pokemon/Products/Search?searchString=$([Uri]::EscapeDataString($localHit.CardName + ' ' + ($localHit.CardNumber -split '/')[0]))"
    }
  }

  if ($apiLow -or $apiTrend -or $imgUrl) {
    if (-not $apiLow) { $apiLow = $(if ($apiTrend) { $apiTrend } else { "See Cardmarket" }) }
    if (-not $apiTrend) { $apiTrend = $apiLow }
    return @{
      ok = $true; game = "Pokémon"; name = $apiName; subtitle = "$apiSet • Cardmarket EU"
      lowestEur = $apiLow; trendEur = $apiTrend; numericPrice = $apiNum
      volume = "Cardmarket EUR"; imageUrl = $imgUrl
      marketUrl = "https://www.cardmarket.com/en/Pokemon/Products/Search?searchString=$([Uri]::EscapeDataString($query))"
    }
  }
  return @{ ok = $false; error = "Could not find Pokémon card '$query'." }
}

function Lookup-MarketItem([string]$game, [string]$q) {
  if ([string]::IsNullOrWhiteSpace($q)) { return @{ ok = $false; error = "Empty query" } }
  $g = ($game + "").ToLowerInvariant()
  if ($g -eq "tf2" -or $g -eq "440") { return Lookup-SteamItem 440 "TF2" $q }
  if ($g -eq "cs2" -or $g -eq "csgo" -or $g -eq "730") { return Lookup-SteamItem 730 "CS2" $q }
  return Lookup-PokemonCard $q
}

# Fetch live Steam News (TF2 / CS2) or Random Wikipedia Rabbit Hole for Autonomous Curiosity!
function Get-LiveInternetRabbitHole([string]$mode) {
  try {
    if ($mode -eq "tf2news" -or $mode -eq "cs2news") {
      $appid = $(if ($mode -eq "tf2news") { 440 } else { 730 })
      $gName = $(if ($mode -eq "tf2news") { "TF2" } else { "CS2" })
      $nJson = $Http.GetStringAsync("https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=$appid&count=4&maxlength=280").GetAwaiter().GetResult()
      $nRoot = $jss.DeserializeObject($nJson)
      $items = $nRoot["appnews"]["newsitems"]
      if ($items -and $items.Count -gt 0) {
        $pick = $items[(Get-Random -Minimum 0 -Maximum $items.Count)]
        $cleanContents = ([string]$pick["contents"] -replace '<[^>]+>', ' ' -replace '\[.*?\]', ' ' -replace '\s+', ' ').Trim()
        return @{
          ok = $true
          category = "$gName News"
          title = [string]$pick["title"]
          snippet = $cleanContents
          url = [string]$pick["url"]
        }
      }
    }
    # Wikipedia random fascinating rabbit-hole
    $wJson = $Http.GetStringAsync("https://en.wikipedia.org/api/rest_v1/page/random/summary").GetAwaiter().GetResult()
    $w = $jss.DeserializeObject($wJson)
    if ($w -and $w["title"] -and $w["extract"]) {
      $ext = [string]$w["extract"]
      if ($ext.Length -gt 300) { $ext = $ext.Substring(0, 297) + "..." }
      return @{
        ok = $true
        category = "Random Rabbit Hole"
        title = [string]$w["title"]
        snippet = $ext
        url = $(if ($w["content_urls"] -and $w["content_urls"]["desktop"]) { [string]$w["content_urls"]["desktop"]["page"] } else { "" })
      }
    }
  } catch {}
  return @{ ok = $false }
}

$HLSeeds = @(
  @("tf2", "Mann Co. Supply Crate Key"),
  @("tf2", "Tour of Duty Ticket"),
  @("tf2", "Earbuds"),
  @("tf2", "A Distinctive Lack of Hue"),
  @("tf2", "Backpack Expander"),
  @("cs2", "AK-47 | Redline (Field-Tested)"),
  @("cs2", "AWP | Asiimov (Field-Tested)"),
  @("cs2", "AWP | Asiimov (Battle-Scarred)"),
  @("cs2", "USP-S | Cortex (Minimal Wear)"),
  @("cs2", "Desert Eagle | Printstream (Field-Tested)"),
  @("cs2", "Glock-18 | Water Elemental (Minimal Wear)"),
  @("cs2", "Kilowatt Case"),
  @("pokemon", "Mewtwo ex 151/128"),
  @("pokemon", "Jirachi ex 155/128"),
  @("pokemon", "Mega Charizard X ex 023"),
  @("pokemon", "Groudon 111/103"),
  @("pokemon", "Articuno 161/159"),
  @("pokemon", "Mesprit 204/191")
)

$script:hlCatalogCache = $null
$script:hlImgCache = @{}

function Get-HlCatalog {
  if ($script:hlCatalogCache) { return ,$script:hlCatalogCache }
  $fp = Join-Path $RootDir "hl_catalog.json"
  if (Test-Path $fp) {
    try {
      $arr = $jss.DeserializeObject([IO.File]::ReadAllText($fp, [Text.Encoding]::UTF8))
      if ($arr) { $script:hlCatalogCache = @($arr); return ,$script:hlCatalogCache }
    } catch {}
  }
  return ,@()
}

function Fetch-WikiPageImage([string]$wkTitle) {
  if ([string]::IsNullOrWhiteSpace($wkTitle)) { return "" }
  try {
    $mw = $jss.DeserializeObject($Http.GetStringAsync("https://en.wikipedia.org/w/api.php?action=query&prop=pageimages&format=json&piprop=thumbnail&pithumbsize=420&pilicense=any&redirects=1&titles=$([Uri]::EscapeDataString($wkTitle))").GetAwaiter().GetResult())
    if ($mw["query"] -and $mw["query"]["pages"]) {
      foreach ($kv in $mw["query"]["pages"].GetEnumerator()) {
        $pg = $kv.Value
        if ($pg -and $pg["thumbnail"] -and $pg["thumbnail"]["source"]) { return [string]$pg["thumbnail"]["source"] }
      }
    }
  } catch {}
  return ""
}

function Resolve-HlImage($it) {
  $id = [string]$it["id"]
  if ($id -and $script:hlImgCache.ContainsKey($id) -and $script:hlImgCache[$id]) { return $script:hlImgCache[$id] }
  $src = [string]$it["src"]
  $genre = ([string]$it["genre"]).ToLowerInvariant()
  $name = [string]$it["name"]
  $img = ""
  if ($src -eq "flag" -and $it["code"]) {
    $img = "https://flagcdn.com/w320/$(([string]$it['code']).ToLowerInvariant()).png"
  } elseif ($src -eq "poke" -and $it["dex"]) {
    $img = "https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/other/official-artwork/$([int]$it['dex']).png"
  } elseif ($src -in @("itunes","itunes_movie","itunes_tv") -or $genre -in @("tv","movies","music")) {
    $media = if ($src -eq "itunes_movie" -or $genre -eq "movies") { "movie" } elseif ($src -eq "itunes_tv" -or $genre -eq "tv") { "tvShow" } else { "music" }
    $qry = $(if ($it["q"]) { [string]$it["q"] } else { $name })
    try {
      $ir = $jss.DeserializeObject($Http.GetStringAsync("https://itunes.apple.com/search?term=$([Uri]::EscapeDataString($qry))&media=$media&limit=1").GetAwaiter().GetResult())
      if ($ir["results"] -and $ir["results"].Count -gt 0 -and $ir["results"][0]["artworkUrl100"]) {
        $img = ([string]$ir["results"][0]["artworkUrl100"]) -replace '100x100bb', '400x400bb'
      }
    } catch {}
    if (-not $img -and $media -eq "music") {
      try {
        $dz = $jss.DeserializeObject($Http.GetStringAsync("https://api.deezer.com/search?limit=1&q=$([Uri]::EscapeDataString($qry))").GetAwaiter().GetResult())
        if ($dz["data"] -and $dz["data"].Count -gt 0 -and $dz["data"][0]["album"]["cover_medium"]) {
          $img = [string]$dz["data"][0]["album"]["cover_medium"]
        }
      } catch {}
    }
  }
  if (-not $img -and $genre -eq "games" -and $name) {
    try {
      $stObj = $jss.DeserializeObject($Http.GetStringAsync("https://store.steampowered.com/api/storesearch/?term=$([Uri]::EscapeDataString($name))&l=english&cc=US").GetAwaiter().GetResult())
      if ($stObj["items"] -and $stObj["items"].Count -gt 0 -and $stObj["items"][0]["tiny_image"]) {
        $img = ([string]$stObj["items"][0]["tiny_image"]) -replace 'capsule_sm_120', 'header'
      }
    } catch {}
    if (-not $img) {
      try {
        $csArr = $jss.DeserializeObject($Http.GetStringAsync("https://www.cheapshark.com/api/1.0/games?title=$([Uri]::EscapeDataString($name))&limit=1").GetAwaiter().GetResult())
        if ($csArr -and $csArr.Count -gt 0 -and $csArr[0]["thumb"]) { $img = [string]$csArr[0]["thumb"] }
      } catch {}
    }
  }
  if (-not $img -and $it["wiki"]) {
    $wk = [string]$it["wiki"]
    try {
      $sm = $jss.DeserializeObject($Http.GetStringAsync("https://en.wikipedia.org/api/rest_v1/page/summary/$wk").GetAwaiter().GetResult())
      if ($sm["thumbnail"] -and $sm["thumbnail"]["source"]) { $img = [string]$sm["thumbnail"]["source"] }
      elseif ($sm["originalimage"] -and $sm["originalimage"]["source"]) { $img = [string]$sm["originalimage"]["source"] }
    } catch {}
    if (-not $img) { $img = Fetch-WikiPageImage ([Uri]::UnescapeDataString($wk).Replace("_", " ")) }
  }
  if (-not $img -and $name) {
    try {
      $sr = $jss.DeserializeObject($Http.GetStringAsync("https://en.wikipedia.org/w/api.php?action=query&list=search&srlimit=1&format=json&srsearch=$([Uri]::EscapeDataString($name))").GetAwaiter().GetResult())
      if ($sr["query"] -and $sr["query"]["search"] -and $sr["query"]["search"].Count -gt 0) {
        $img = Fetch-WikiPageImage ([string]$sr["query"]["search"][0]["title"])
      }
    } catch {}
  }
  if (-not $img -and $name) {
    try {
      $cm = $jss.DeserializeObject($Http.GetStringAsync("https://commons.wikimedia.org/w/api.php?action=query&generator=search&gsrnamespace=6&gsrlimit=4&prop=imageinfo&iiprop=url|mime&iiurlwidth=420&format=json&gsrsearch=$([Uri]::EscapeDataString($name))").GetAwaiter().GetResult())
      if ($cm["query"] -and $cm["query"]["pages"]) {
        foreach ($kv in $cm["query"]["pages"].GetEnumerator()) {
          $ii = $kv.Value["imageinfo"]
          if ($ii -and $ii.Count -gt 0) {
            $mime = ([string]$ii[0]["mime"]).ToLowerInvariant()
            if ($mime.StartsWith("image/") -and -not $mime.Contains("svg") -and -not $mime.Contains("tiff")) {
              $u = if ($ii[0]["thumburl"]) { [string]$ii[0]["thumburl"] } else { [string]$ii[0]["url"] }
              if ($u) { $img = $u; break }
            }
          }
        }
      }
    } catch {}
  }
  if ($id -and $img) { $script:hlImgCache[$id] = $img }
  return $img
}

function New-HigherLowerRound([string]$genre = "mix", [string]$excludeCsv = "") {
  $cat = Get-HlCatalog
  if (-not $cat -or $cat.Count -lt 2) { return @{ ok = $false; error = "hl_catalog.json missing!" } }
  $g = $(if ($genre) { $genre.Trim().ToLowerInvariant() } else { "mix" })
  if ($g -eq "mix" -or $g -eq "all") {
    $genres = @("music", "movies", "tv", "games", "countries", "animals", "pokemon", "space", "cars", "landmarks", "youtube")
    $g = $genres[(Get-Random -Minimum 0 -Maximum $genres.Count)]
  }
  $excl = @{}
  if ($excludeCsv) {
    foreach ($s in ($excludeCsv -split ',')) { if ($s.Trim()) { $excl[$s.Trim().ToLowerInvariant()] = $true } }
  }
  $pool = @()
  $fbPool = @()
  foreach ($it in $cat) {
    if ([string]$it["genre"] -ne $g) { continue }
    $fbPool += ,$it
    if (-not $excl.ContainsKey(([string]$it["id"]).ToLowerInvariant())) { $pool += ,$it }
  }
  if ($pool.Count -lt 4) { $pool = $fbPool }
  if ($pool.Count -lt 2) { $pool = $cat }

  $bestL = $null; $bestR = $null
  for ($try = 0; $try -lt 8; $try++) {
    $i1 = Get-Random -Minimum 0 -Maximum $pool.Count
    $i2 = Get-Random -Minimum 0 -Maximum $pool.Count
    while ($i2 -eq $i1) { $i2 = Get-Random -Minimum 0 -Maximum $pool.Count }
    $it1 = $pool[$i1]; $it2 = $pool[$i2]
    if ([math]::Abs([double]$it1["val"] - [double]$it2["val"]) -le 0.01) { continue }
    $im1 = Resolve-HlImage $it1
    $im2 = Resolve-HlImage $it2
    $bestL = @{ ok = $true; id = [string]$it1["id"]; genre = [string]$it1["genre"]; game = [string]$it1["category"]; name = [string]$it1["name"]; subtitle = [string]$it1["sub"]; numericPrice = [double]$it1["val"]; displayValue = [string]$it1["disp"]; lowestEur = [string]$it1["disp"]; trendEur = [string]$it1["disp"]; imageUrl = [string]$im1 }
    $bestR = @{ ok = $true; id = [string]$it2["id"]; genre = [string]$it2["genre"]; game = [string]$it2["category"]; name = [string]$it2["name"]; subtitle = [string]$it2["sub"]; numericPrice = [double]$it2["val"]; displayValue = [string]$it2["disp"]; lowestEur = [string]$it2["disp"]; trendEur = [string]$it2["disp"]; imageUrl = [string]$im2 }
    if ($im1 -and $im2) { return @{ ok = $true; genre = $g; left = $bestL; right = $bestR } }
  }
  if ($bestL -and $bestR) { return @{ ok = $true; genre = $g; left = $bestL; right = $bestR } }
  return @{ ok = $false; error = "Could not load live round—try again!" }
}

function Try-AutoDetectMarket([string]$msg) {
  if ([string]::IsNullOrWhiteSpace($msg)) { return $null }
  $low = $msg.ToLowerInvariant()
  if ($low -match '\b(tf2|mann co|australium|kazotsky|schadenfreude|earbuds)\b') {
    $q = ($msg -replace '(?i)\b(tf2|team fortress 2|check|show me|price of|how much is|price|in)\b', '').Trim(' ','?','!','.',',')
    if (-not $q) { $q = "Mann Co. Supply Crate Key" }
    return Lookup-MarketItem "tf2" $q
  }
  if ($low -match '\b(cs2|csgo|ak-47|ak47|awp|asiimov|redline|printstream|karambit|butterfly|usp-s|m4a4|m4a1)\b') {
    $q = ($msg -replace '(?i)\b(cs2|csgo|check|show me|price of|how much is|skin|price|in)\b', '').Trim(' ','?','!','.',',')
    if ($q -match '^ak47(.*)$') { $q = "AK-47" + $Matches[1] }
    if (-not $q) { $q = "AK-47 | Redline (Field-Tested)" }
    return Lookup-MarketItem "cs2" $q
  }
  if ($low -match '\b(pokemon|cardmarket|mewtwo|charizard|jirachi|pikachu|rayquaza|gengar|umbreon)\b') {
    $q = ($msg -replace '(?i)\b(pokemon|cardmarket|from my portfolio|check|show me|show|price of|how much is|card|price)\b', '').Trim(' ','?','!','.',',')
    if ($q) { return Lookup-MarketItem "pokemon" $q }
  }
  return $null
}

$script:lastGeminiError = ""
$script:lastGeminiStatus = 0
$script:disableGoogleGrounding = $false

function Get-FreeWebSnippet([string]$query) {
  try {
    $qClean = ($query -replace '[^\w\s\-]', ' ' -replace '\s+', ' ').Trim()
    if (-not $qClean) { return "" }
    $opUrl = "https://en.wikipedia.org/w/api.php?action=opensearch&search=$([Uri]::EscapeDataString($qClean))&limit=2&namespace=0&format=json"
    $opJson = $Http.GetStringAsync($opUrl).GetAwaiter().GetResult()
    $arr = $jss.DeserializeObject($opJson)
    if ($arr -and $arr.Count -ge 2 -and $arr[1] -and $arr[1].Count -gt 0) {
      $title = [string]$arr[1][0]
      $sumJson = $Http.GetStringAsync("https://en.wikipedia.org/api/rest_v1/page/summary/$([Uri]::EscapeDataString($title))").GetAwaiter().GetResult()
      $sum = $jss.DeserializeObject($sumJson)
      if ($sum -and $sum["extract"]) {
        $ext = [string]$sum["extract"]
        if ($ext.Length -gt 320) { $ext = $ext.Substring(0, 317) + "..." }
        return "Live Wikipedia search on '$title': $ext"
      }
    }
  } catch {}
  return ""
}

$script:deadModels = @{}

function Invoke-GeminiSingle([string]$apiKey, [string]$model, [string]$sysPrompt, $contents, [bool]$withSearch) {
  if ($script:deadModels.ContainsKey($model)) { return $null }
  try {
    $cArr = [object[]]@($contents)
    $payload = @{
      systemInstruction = @{ parts = @( @{ text = [string]$sysPrompt } ) }
      contents = $cArr
      generationConfig = @{ temperature = 0.88; maxOutputTokens = 1600 }
    }
    if ($withSearch) {
      $payload["tools"] = @( @{ google_search = @{} } )
    }
    $ep = "https://generativelanguage.googleapis.com/v1beta/models/$([Uri]::EscapeDataString($model)):generateContent?key=$([Uri]::EscapeDataString($apiKey))"
    $jsonPayload = To-Json $payload
    $sc = New-Object System.Net.Http.StringContent($jsonPayload, [Text.Encoding]::UTF8, "application/json")
    $cts = New-Object System.Threading.CancellationTokenSource(8500)
    $resp = $Http.PostAsync($ep, $sc, $cts.Token).GetAwaiter().GetResult()
    $stCode = [int]$resp.StatusCode
    $script:lastGeminiStatus = $stCode
    $bodyText = $resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    if (-not $resp.IsSuccessStatusCode) {
      if ($withSearch -and $stCode -eq 429) { $script:disableGoogleGrounding = $true }
      elseif ($stCode -eq 404 -or (-not $withSearch -and $stCode -eq 429)) { $script:deadModels[$model] = $true }
      try {
        $errObj = $jss.DeserializeObject($bodyText)
        if ($errObj["error"] -and $errObj["error"]["message"]) { $script:lastGeminiError = [string]$errObj["error"]["message"] }
      } catch {}
      return $null
    }
    $root = $jss.DeserializeObject($bodyText)
    $cands = $root["candidates"]
    if (-not $cands -or $cands.Count -eq 0) { return $null }
    $parts = $cands[0]["content"]["parts"]
    $sb = New-Object System.Text.StringBuilder
    foreach ($p in $parts) {
      if ($p["thought"] -eq $true) { continue }
      if ($p["text"]) { [void]$sb.Append([string]$p["text"]) }
    }
    if ($sb.Length -gt 0) { return $sb.ToString().Trim() }
  } catch {
    $script:lastGeminiError = $_.Exception.Message
  }
  return $null
}

function Invoke-GeminiCall([string]$apiKey, [string]$model, [string]$sysPrompt, $contents, [bool]$withSearch) {
  if ($withSearch -and $script:disableGoogleGrounding) { return $null }
  $script:lastGeminiError = ""
  $order = New-Object System.Collections.ArrayList
  if ($model -and $model -ne "gemini-2.5-flash" -and $model -ne "gemini-2.0-flash" -and $model -ne "gemini-2.5-flash-lite") {
    [void]$order.Add($model)
  }
  foreach ($fb in @("gemini-flash-lite-latest", "gemini-3.1-flash-lite-preview", "gemini-flash-latest", "gemini-3-flash-preview")) {
    if (-not $order.Contains($fb)) { [void]$order.Add($fb) }
  }
  foreach ($tryModel in $order) {
    $res = Invoke-GeminiSingle $apiKey $tryModel $sysPrompt $contents $withSearch
    if ($res) { return $res }
    if ($withSearch -and $script:disableGoogleGrounding) { return $null }
  }
  return $null
}

function Has-AiBrain($cfg) {
  if (-not $cfg) { return $false }
  $p = $(if ($cfg["aiProvider"]) { [string]$cfg["aiProvider"] } else { "gemini" })
  if ($p -in @("ollama", "openai_compat")) {
    return -not [string]::IsNullOrWhiteSpace([string]$cfg["localBaseUrl"])
  }
  return -not [string]::IsNullOrWhiteSpace([string]$cfg["apiKey"])
}

function Get-LocalAiModels([string]$provider = "ollama", [string]$baseUrl = "http://localhost:11434") {
  $base = ($baseUrl + "").Trim().TrimEnd('/')
  if (-not $base) { $base = "http://localhost:11434" }
  $models = New-Object System.Collections.ArrayList
  try {
    $cts = New-Object System.Threading.CancellationTokenSource(4500)
    if ($provider -eq "openai_compat") {
      $url = $(if ($base -match '/v1$') { "$base/models" } else { "$base/v1/models" })
      $raw = $Http.GetStringAsync($url).GetAwaiter().GetResult()
      $obj = $jss.DeserializeObject($raw)
      if ($obj["data"]) {
        foreach ($d in $obj["data"]) { if ($d["id"]) { [void]$models.Add([string]$d["id"]) } }
      }
    } else {
      $raw = $Http.GetStringAsync("$base/api/tags").GetAwaiter().GetResult()
      $obj = $jss.DeserializeObject($raw)
      if ($obj["models"]) {
        foreach ($m in $obj["models"]) { if ($m["name"]) { [void]$models.Add([string]$m["name"]) } }
      }
    }
    return @{ ok = $true; models = @($models) }
  } catch {
    return @{ ok = $false; error = "Could not reach local AI at $base — make sure Ollama/LM Studio is running!"; models = @() }
  }
}

function Invoke-AiChat($cfg, [string]$sysPrompt, $contents, [bool]$withSearch) {
  $prov = $(if ($cfg["aiProvider"]) { [string]$cfg["aiProvider"] } else { "gemini" })
  if ($prov -eq "ollama" -or $prov -eq "openai_compat") {
    $script:lastGeminiError = ""
    $base = $(if ($cfg["localBaseUrl"]) { ([string]$cfg["localBaseUrl"]).Trim().TrimEnd('/') } else { "http://localhost:11434" })
    $lModel = $(if ($cfg["localModel"]) { ([string]$cfg["localModel"]).Trim() } else { "llama3.2" })
    $msgs = New-Object System.Collections.ArrayList
    [void]$msgs.Add(@{ role = "system"; content = $sysPrompt })
    foreach ($c in $contents) {
      $role = $(if ($c["role"] -eq "model") { "assistant" } else { "user" })
      $txt = ""
      if ($c["parts"] -and $c["parts"].Count -gt 0) { $txt = [string]$c["parts"][0]["text"] }
      if ($txt) { [void]$msgs.Add(@{ role = $role; content = $txt }) }
    }
    try {
      if ($prov -eq "ollama") {
        $payload = @{ model = $lModel; stream = $false; messages = $msgs.ToArray() }
        $sc = New-Object System.Net.Http.StringContent((To-Json $payload), [Text.Encoding]::UTF8, "application/json")
        $resp = $Http.PostAsync("$base/api/chat", $sc).GetAwaiter().GetResult()
        if ($resp.IsSuccessStatusCode) {
          $obj = $jss.DeserializeObject($resp.Content.ReadAsStringAsync().GetAwaiter().GetResult())
          if ($obj["message"] -and $obj["message"]["content"]) { return ([string]$obj["message"]["content"]).Trim() }
        }
        $script:lastGeminiError = "Ollama HTTP $([int]$resp.StatusCode)"
      } else {
        $url = $(if ($base -match '/chat/completions$') { $base } elseif ($base -match '/v1$') { "$base/chat/completions" } else { "$base/v1/chat/completions" })
        $payload = @{ model = $lModel; messages = $msgs.ToArray(); temperature = 0.85 }
        $sc = New-Object System.Net.Http.StringContent((To-Json $payload), [Text.Encoding]::UTF8, "application/json")
        $reqMsg = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::Post, $url)
        $reqMsg.Content = $sc
        $lk = ([string]$cfg["apiKey"]).Trim()
        if ($lk) { $reqMsg.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", $lk) }
        $resp = $Http.SendAsync($reqMsg).GetAwaiter().GetResult()
        if ($resp.IsSuccessStatusCode) {
          $obj = $jss.DeserializeObject($resp.Content.ReadAsStringAsync().GetAwaiter().GetResult())
          if ($obj["choices"] -and $obj["choices"].Count -gt 0) {
            return ([string]$obj["choices"][0]["message"]["content"]).Trim()
          }
        }
        $script:lastGeminiError = "Local API HTTP $([int]$resp.StatusCode)"
      }
    } catch {
      $script:lastGeminiError = "Local AI unreachable at $base ($($_.Exception.Message))"
    }
    return $null
  }
  $apiKey = ([string]$cfg["apiKey"]).Trim()
  $model = ([string]$cfg["model"]).Trim()
  return (Invoke-GeminiCall $apiKey $model $sysPrompt $contents $withSearch)
}

function Build-CityCandidates([string]$c) {
  $list = New-Object System.Collections.Generic.List[string]
  $s = ($c + "").Trim()
  if (-not $s) { return $list }
  $add = { param($v) if ($v -and -not ($list -contains $v)) { [void]$list.Add($v) } }
  & $add $s
  if ($s -match '[uU]') { & $add ([Regex]::Replace($s, 'u', 'y', 'IgnoreCase')) }
  if ($s -match '[yY]') { & $add ([Regex]::Replace($s, 'y', 'u', 'IgnoreCase')) }
  & $add ([Regex]::Replace($s, 'ou', 'u', 'IgnoreCase'))
  & $add ([Regex]::Replace($s, 'ph', 'f', 'IgnoreCase'))
  return $list
}

function Fetch-WttrWeather([string]$query, [string]$cityFallback, [bool]$isAuto) {
  try {
    $path = if ($query) { "https://wttr.in/$([Uri]::EscapeDataString($query))?format=j1" } else { "https://wttr.in/?format=j1" }
    $wRaw = $Http.GetStringAsync($path).GetAwaiter().GetResult()
    $wObj = $jss.DeserializeObject($wRaw)
    $ccArr = $wObj["current_condition"]
    if (-not $ccArr -or $ccArr.Count -eq 0) { return $null }
    $cc = $ccArr[0]
    $tC = [math]::Round([double]$cc["temp_C"], 1)
    $wCode = [int]$cc["weatherCode"]
    $wDesc = "Clear"
    if ($cc["weatherDesc"] -and $cc["weatherDesc"].Count -gt 0) { $wDesc = [string]$cc["weatherDesc"][0]["value"] }
    $areaCity = $cityFallback
    if (-not $areaCity -and $wObj["nearest_area"] -and $wObj["nearest_area"].Count -gt 0) {
      $na = $wObj["nearest_area"][0]
      if ($na["areaName"] -and $na["areaName"].Count -gt 0) { $areaCity = [string]$na["areaName"][0]["value"] }
    }
    if (-not $areaCity) { $areaCity = $(if ($isAuto) { "Local Area" } else { $query }) }
    $dl = $wDesc.ToLowerInvariant()
    $cond = "clear"
    if ($wCode -ge 386 -or $dl.Contains("thunder")) { $cond = "storm" }
    elseif (($wCode -ge 317 -and $wCode -le 377) -or $wCode -in @(179,227,230) -or $dl.Contains("snow")) { $cond = "snow" }
    elseif (($wCode -ge 176 -and $wCode -le 365) -or $dl.Contains("rain") -or $dl.Contains("drizzle")) { $cond = "rain" }
    elseif ($wCode -ge 116 -and $wCode -le 143) { $cond = "cloudy" }
    return @{ ok = $true; city = $areaCity; auto = $isAuto; tempC = $tC; code = $wCode; condition = $cond; label = "$wDesc • ${tC}°C" }
  } catch { return $null }
}

$script:weatherCache = @{}
function Get-LiveWeather([string]$cityName) {
  $c = ($cityName + "").Trim()
  $key = $(if ($c) { $c.ToLowerInvariant() } else { "__auto__" })
  if ($script:weatherCache.ContainsKey($key)) {
    $entry = $script:weatherCache[$key]
    if (([DateTime]::UtcNow - $entry.utc).TotalMinutes -lt 15) { return $entry.data }
  }
  try {
    $lat = ""; $lon = ""; $disp = $c; $isAuto = $false
    if (-not $c) {
      $isAuto = $true
      try {
        $ipObj = $jss.DeserializeObject($Http.GetStringAsync("https://ipwho.is/").GetAwaiter().GetResult())
        if ($ipObj["success"] -and $null -ne $ipObj["latitude"] -and $null -ne $ipObj["longitude"]) {
          $lat = [Convert]::ToString($ipObj["latitude"], [Globalization.CultureInfo]::InvariantCulture)
          $lon = [Convert]::ToString($ipObj["longitude"], [Globalization.CultureInfo]::InvariantCulture)
          $disp = [string]$ipObj["city"]
        }
      } catch {}
      if (-not $lat) {
        try {
          $gIp = $jss.DeserializeObject($Http.GetStringAsync("https://get.geojs.io/v1/ip/geo.json").GetAwaiter().GetResult())
          if ($gIp["latitude"] -and $gIp["longitude"]) {
            $lat = [string]$gIp["latitude"]; $lon = [string]$gIp["longitude"]; $disp = [string]$gIp["city"]
          }
        } catch {}
      }
      if (-not $lat) {
        try {
          $iIp = $jss.DeserializeObject($Http.GetStringAsync("https://ipinfo.io/json").GetAwaiter().GetResult())
          if ($iIp["loc"] -match ',') {
            $pts = ([string]$iIp["loc"]).Split(','); $lat = $pts[0].Trim(); $lon = $pts[1].Trim(); $disp = [string]$iIp["city"]
          }
        } catch {}
      }
      if (-not $lat) {
        try {
          $ip2Obj = $jss.DeserializeObject($Http.GetStringAsync("http://ip-api.com/json/?fields=status,city,lat,lon").GetAwaiter().GetResult())
          if ($ip2Obj["status"] -eq "success" -and $null -ne $ip2Obj["lat"]) {
            $lat = [Convert]::ToString($ip2Obj["lat"], [Globalization.CultureInfo]::InvariantCulture)
            $lon = [Convert]::ToString($ip2Obj["lon"], [Globalization.CultureInfo]::InvariantCulture)
            $disp = [string]$ip2Obj["city"]
          }
        } catch {}
      }
    } else {
      $cands = Build-CityCandidates $c
      foreach ($cand in $cands) {
        try {
          $gObj = $jss.DeserializeObject($Http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?name=$([Uri]::EscapeDataString($cand))&count=1&language=en&format=json").GetAwaiter().GetResult())
          if ($gObj["results"] -and $gObj["results"].Count -gt 0) {
            $hit = $gObj["results"][0]
            $lat = [Convert]::ToString($hit["latitude"], [Globalization.CultureInfo]::InvariantCulture)
            $lon = [Convert]::ToString($hit["longitude"], [Globalization.CultureInfo]::InvariantCulture)
            $disp = [string]$hit["name"]
            break
          }
        } catch {}
      }
      if (-not $lat) {
        foreach ($cand in $cands) {
          try {
            $nArr = $jss.DeserializeObject($Http.GetStringAsync("https://nominatim.openstreetmap.org/search?q=$([Uri]::EscapeDataString($cand))&format=json&limit=1").GetAwaiter().GetResult())
            if ($nArr -and $nArr.Count -gt 0 -and $nArr[0]["lat"]) {
              $lat = [string]$nArr[0]["lat"]; $lon = [string]$nArr[0]["lon"]
              $dn = [string]$nArr[0]["display_name"]
              $disp = if ($dn) { ($dn -split ',')[0].Trim() } else { $cand }
              break
            }
          } catch {}
        }
      }
    }
    if ($lat -and $lon) {
      try {
        $fRaw = $Http.GetStringAsync("https://api.open-meteo.com/v1/forecast?latitude=$lat&longitude=$lon&current=temperature_2m,weather_code,is_day").GetAwaiter().GetResult()
        $fObj = $jss.DeserializeObject($fRaw)
        $cur = $fObj["current"]
        if ($cur) {
          $temp = [math]::Round([double]$cur["temperature_2m"], 1)
          $wc = [int]$cur["weather_code"]
          $cond = "clear"; $desc = "Clear skies"
          if ($wc -ge 95) { $cond = "storm"; $desc = "Thunderstorm" }
          elseif (($wc -ge 71 -and $wc -le 77) -or $wc -eq 85 -or $wc -eq 86) { $cond = "snow"; $desc = "Snowy" }
          elseif (($wc -ge 51 -and $wc -le 67) -or ($wc -ge 80 -and $wc -le 82)) { $cond = "rain"; $desc = "Rainy" }
          elseif ($wc -eq 45 -or $wc -eq 48 -or ($wc -ge 2 -and $wc -le 3)) { $cond = "cloudy"; $desc = "Cloudy" }
          elseif ($wc -eq 1) { $cond = "clear"; $desc = "Mainly clear" }
          $out = @{ ok = $true; city = $(if ($disp) { $disp } else { "Local Area" }); auto = $isAuto; tempC = $temp; code = $wc; condition = $cond; label = "$desc • ${temp}°C" }
          $script:weatherCache[$key] = @{ utc = [DateTime]::UtcNow; data = $out }
          return $out
        }
      } catch {}
      $wtCoord = Fetch-WttrWeather "$lat,$lon" $disp $isAuto
      if ($wtCoord) { $script:weatherCache[$key] = @{ utc = [DateTime]::UtcNow; data = $wtCoord }; return $wtCoord }
    }
    if ($c) {
      foreach ($cand in (Build-CityCandidates $c)) {
        $wtCity = Fetch-WttrWeather $cand $disp $false
        if ($wtCity) { $script:weatherCache[$key] = @{ utc = [DateTime]::UtcNow; data = $wtCity }; return $wtCity }
      }
      return @{ ok = $false; error = "City '$c' not found (try Skydra, Greece)"; condition = "clear" }
    } else {
      $wtAuto = Fetch-WttrWeather "" "" $true
      if ($wtAuto) { $script:weatherCache[$key] = @{ utc = [DateTime]::UtcNow; data = $wtAuto }; return $wtAuto }
    }
    return @{ ok = $false; error = "Could not auto-detect weather — try setting your city in AI Brain settings"; condition = "clear" }
  } catch {
    return @{ ok = $false; error = "Could not auto-detect weather — try setting your city in AI Brain settings"; condition = "clear" }
  }
}

function Invoke-TodoAction([string]$cmd, [string]$text = "", [string]$todoId = "", [string]$listId = "") {
  try {
    $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
    $lists = New-Object System.Collections.ArrayList
    if ($mem["todoLists"]) {
      foreach ($x in $mem["todoLists"]) {
        if ($x -and $x["id"]) { [void]$lists.Add(@{ id = [string]$x["id"]; name = [string]$x["name"] }) }
      }
    }
    if ($lists.Count -eq 0) {
      [void]$lists.Add(@{ id = "default"; name = "To-Do List" })
    }
    $tList = New-Object System.Collections.ArrayList
    if ($mem["todos"]) {
      foreach ($x in $mem["todos"]) {
        if ($x) {
          $row = @{ id = [string]$x["id"]; text = [string]$x["text"]; done = [bool]$x["done"]; time = [string]$x["time"] }
          if ($x["listId"]) { $row["listId"] = [string]$x["listId"] }
          [void]$tList.Add($row)
        }
      }
    }
    $firstListId = [string]$lists[0]["id"]
    $targetListId = if ($listId) { $listId } else { $firstListId }
    $createdListId = ""

    if ($cmd -eq "createList") {
      if ($lists.Count -lt 12) {
        $createdListId = "l_" + ([Guid]::NewGuid().ToString("N").Substring(0, 6))
        $nm = if ([string]::IsNullOrWhiteSpace($text)) { "List $($lists.Count + 1)" } else { $text.Trim() }
        if ($nm.Length -gt 36) { $nm = $nm.Substring(0, 36) }
        [void]$lists.Add(@{ id = $createdListId; name = $nm })
        $targetListId = $createdListId
      }
    } elseif ($cmd -eq "renameList" -and -not [string]::IsNullOrWhiteSpace($text)) {
      $nm = $text.Trim()
      if ($nm.Length -gt 36) { $nm = $nm.Substring(0, 36) }
      $renamed = $false
      foreach ($l in $lists) {
        if ([string]$l["id"] -eq $listId) { $l["name"] = $nm; $renamed = $true; break }
      }
      if (-not $renamed -and (-not $listId -or $lists.Count -eq 1)) {
        $lists[0]["name"] = $nm
      }
    } elseif ($cmd -eq "deleteList" -and $listId -and $lists.Count -gt 1) {
      for ($i = $lists.Count - 1; $i -ge 0; $i--) {
        if ([string]$lists[$i]["id"] -eq $listId) { $lists.RemoveAt($i) }
      }
      $newFirst = [string]$lists[0]["id"]
      for ($i = $tList.Count - 1; $i -ge 0; $i--) {
        $xlid = if ($tList[$i]["listId"]) { [string]$tList[$i]["listId"] } else { $firstListId }
        if ($xlid -eq $listId) { $tList.RemoveAt($i) }
      }
      $targetListId = $newFirst
    } elseif ($cmd -eq "add" -and -not [string]::IsNullOrWhiteSpace($text)) {
      $exists = $false
      foreach ($l in $lists) { if ([string]$l["id"] -eq $targetListId) { $exists = $true; break } }
      if (-not $exists) { $targetListId = $firstListId }
      $nid = "t_" + ([Guid]::NewGuid().ToString("N").Substring(0, 6))
      [void]$tList.Insert(0, @{ id = $nid; text = $text.Trim(); done = $false; time = (Get-Date).ToString("HH:mm"); listId = $targetListId })
      while ($tList.Count -gt 120) { $tList.RemoveAt($tList.Count - 1) }
    } elseif ($cmd -eq "toggle" -and $todoId) {
      foreach ($x in $tList) { if ([string]$x["id"] -eq $todoId) { $x["done"] = (-not [bool]$x["done"]); break } }
    } elseif ($cmd -eq "delete" -and $todoId) {
      for ($i = $tList.Count - 1; $i -ge 0; $i--) { if ([string]$tList[$i]["id"] -eq $todoId) { $tList.RemoveAt($i) } }
    } elseif ($cmd -eq "clearDone") {
      for ($i = $tList.Count - 1; $i -ge 0; $i--) {
        $xlid = if ($tList[$i]["listId"]) { [string]$tList[$i]["listId"] } else { $firstListId }
        if ([bool]$tList[$i]["done"] -and (-not $listId -or $xlid -eq $listId)) { $tList.RemoveAt($i) }
      }
    }
    $mem["todoLists"] = $lists.ToArray()
    $mem["todos"] = $tList.ToArray()
    [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
    $outLid = if ($createdListId) { $createdListId } else { $targetListId }
    return @{ ok = $true; listId = $outLid; todoLists = $mem["todoLists"]; todos = $mem["todos"]; state = (Get-StatePayload) }
  } catch { return @{ ok = $false } }
}

function Try-ParseIcsDateTime([string]$keyPart, [string]$rawVal) {
  $v = ([string]$rawVal).Trim()
  if (-not $v) { return $null }
  $isDateParam = ($keyPart -match 'VALUE=DATE' -and $keyPart -notmatch 'VALUE=DATE-TIME')
  if ($isDateParam -or $v -match '^\d{8}$') {
    try {
      $d = [DateTime]::ParseExact($v.Substring(0, 8), "yyyyMMdd", [Globalization.CultureInfo]::InvariantCulture)
      return @{ dt = $d.Date; allDay = $true }
    } catch { return $null }
  }
  $isUtc = $v.EndsWith("Z", [StringComparison]::OrdinalIgnoreCase)
  $core = $v.TrimEnd('Z','z')
  foreach ($fmt in @("yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm")) {
    try {
      $dt = [DateTime]::ParseExact($core, $fmt, [Globalization.CultureInfo]::InvariantCulture)
      if ($isUtc) { $dt = [DateTime]::SpecifyKind($dt, [DateTimeKind]::Utc).ToLocalTime() }
      elseif ($keyPart -match 'TZID=([^;:]+)') {
        try {
          $tz = [TimeZoneInfo]::FindSystemTimeZoneById($matches[1].Trim().Trim('"'))
          $dt = [TimeZoneInfo]::ConvertTime([DateTime]::SpecifyKind($dt, [DateTimeKind]::Unspecified), $tz, [TimeZoneInfo]::Local)
        } catch {}
      }
      return @{ dt = $dt; allDay = $false }
    } catch {}
  }
  return $null
}

function Parse-IcsEvents([string]$icsText, [DateTime]$rangeStart, [DateTime]$rangeEnd) {
  $events = New-Object System.Collections.ArrayList
  if ([string]::IsNullOrWhiteSpace($icsText)) { return @() }
  $unfolded = [Regex]::Replace($icsText, "\r?\n[ \t]", "")
  $lines = $unfolded -split "\r?\n"
  $inEv = $false; $uid = ""; $summary = ""; $loc = ""; $desc = ""; $dk = ""; $dv = ""; $ek = ""; $ev = ""
  foreach ($raw in $lines) {
    $line = $raw.Trim()
    if ($line -ieq "BEGIN:VEVENT") { $inEv = $true; $uid=""; $summary=""; $loc=""; $desc=""; $dk=""; $dv=""; $ek=""; $ev=""; continue }
    if ($line -ieq "END:VEVENT") {
      if ($inEv -and $dv) {
        $st = Try-ParseIcsDateTime $dk $dv
        if ($st -and $st.dt -ge $rangeStart -and $st.dt -le $rangeEnd) {
          $en = if ($ev) { Try-ParseIcsDateTime $ek $ev } else { $null }
          $endT = ""
          if ($en -and -not $st.allDay -and $en.dt -gt $st.dt -and ($en.dt - $st.dt).TotalHours -lt 24) {
            $endT = $en.dt.ToString("HH:mm")
          }
          $ttl = if ($summary) { $summary } else { "(Untitled Event)" }
          $eid = "g_" + [Math]::Abs(($uid + "|" + $st.dt.ToString("yyyyMMddHHmm") + "|" + $ttl).GetHashCode())
          [void]$events.Add(@{
            id = $eid; title = $ttl; date = $st.dt.ToString("yyyy-MM-dd")
            time = $(if ($st.allDay) { "" } else { $st.dt.ToString("HH:mm") })
            endTime = $endT; allDay = [bool]$st.allDay; location = $loc; notes = $desc
            remindMin = $(if ($st.allDay) { 0 } else { 10 }); source = "google"
          })
        }
      }
      $inEv = $false; continue
    }
    if (-not $inEv) { continue }
    $cIdx = $line.IndexOf(':')
    if ($cIdx -le 0) { continue }
    $kp = $line.Substring(0, $cIdx); $vp = $line.Substring($cIdx + 1)
    $prop = ($kp -split ';')[0].ToUpperInvariant()
    $cleanV = ([Regex]::Replace($vp.Replace("\r\n"," ").Replace("\n"," ").Replace("\N"," ").Replace("\,",",").Replace("\;",";").Replace("\\","\"), "\s+", " ")).Trim()
    if ($prop -eq "UID") { $uid = $vp.Trim() }
    elseif ($prop -eq "SUMMARY") { $summary = $cleanV }
    elseif ($prop -eq "LOCATION") { $loc = $cleanV }
    elseif ($prop -eq "DESCRIPTION") { $desc = if ($cleanV.Length -gt 240) { $cleanV.Substring(0, 237) + "..." } else { $cleanV } }
    elseif ($prop -eq "DTSTART") { $dk = $kp; $dv = $vp.Trim() }
    elseif ($prop -eq "DTEND") { $ek = $kp; $ev = $vp.Trim() }
  }
  return @($events | Sort-Object date, time | Select-Object -First 220)
}

function Sync-GoogleIcalUrl([string]$url) {
  $u = ([string]$url).Trim()
  if ($u.StartsWith("webcal://", [StringComparison]::OrdinalIgnoreCase)) { $u = "https://" + $u.Substring(9) }
  if (-not $u.StartsWith("https://", [StringComparison]::OrdinalIgnoreCase) -and -not $u.StartsWith("http://", [StringComparison]::OrdinalIgnoreCase)) {
    return @{ ok = $false; error = "Enter a valid https:// or webcal:// iCal (.ics) link." }
  }
  try {
    $icsText = $Http.GetStringAsync($u).GetAwaiter().GetResult()
    if (-not $icsText -or $icsText.IndexOf("BEGIN:VCALENDAR", [StringComparison]::OrdinalIgnoreCase) -lt 0) {
      return @{ ok = $false; error = "URL did not return a valid iCalendar (.ics) feed." }
    }
    $parsed = Parse-IcsEvents $icsText ([DateTime]::Today.AddDays(-7)) ([DateTime]::Today.AddDays(180))
    $syncIso = [DateTime]::UtcNow.ToString("o")
    $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
    $mem["calendarGoogleEvents"] = @($parsed)
    $mem["calendarLastSyncUtc"] = $syncIso
    [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
    return @{ ok = $true; syncedCount = @($parsed).Count; lastSyncUtc = $syncIso }
  } catch {
    return @{ ok = $false; error = "Could not sync calendar: $($_.Exception.Message)" }
  }
}

function Invoke-CalendarAction([string]$cmd, $reqObj) {
  if ($cmd -eq "setIcalUrl") {
    $rawU = ([string]$reqObj["url"]).Trim()
    if ($rawU.StartsWith("webcal://", [StringComparison]::OrdinalIgnoreCase)) { $rawU = "https://" + $rawU.Substring(9) }
    $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
    if (-not $rawU) {
      $cfg.Remove("calendarIcalUrl")
      [IO.File]::WriteAllText($ConfigPath, $jss.Serialize($cfg), [Text.Encoding]::UTF8)
      $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
      $mem["calendarGoogleEvents"] = @()
      $mem.Remove("calendarLastSyncUtc")
      [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
      return @{ ok = $true; cleared = $true; syncedCount = 0; state = (Get-StatePayload) }
    }
    $cfg["calendarIcalUrl"] = $rawU
    [IO.File]::WriteAllText($ConfigPath, $jss.Serialize($cfg), [Text.Encoding]::UTF8)
    $sr = Sync-GoogleIcalUrl $rawU
    $sr["state"] = (Get-StatePayload)
    return $sr
  }
  if ($cmd -eq "sync") {
    $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
    $u = [string]$cfg["calendarIcalUrl"]
    if (-not $u) { return @{ ok = $false; error = "No Google Calendar iCal URL saved yet."; state = (Get-StatePayload) } }
    $sr = Sync-GoogleIcalUrl $u
    $sr["state"] = (Get-StatePayload)
    return $sr
  }
  $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
  $evList = New-Object System.Collections.ArrayList
  if ($mem["calendarEvents"]) {
    foreach ($x in $mem["calendarEvents"]) { if ($x -and $x["id"]) { [void]$evList.Add($x) } }
  }
  $createdId = ""
  if ($cmd -eq "add") {
    $title = ([string]$reqObj["title"]).Trim()
    $date = ([string]$reqObj["date"]).Trim()
    $time = ([string]$reqObj["time"]).Trim()
    $allDay = [bool]$reqObj["allDay"] -or (-not $time)
    $remMin = if ($null -ne $reqObj["remindMin"]) { [int]$reqObj["remindMin"] } else { 10 }
    if ($title -and $date -match '^\d{4}-\d{2}-\d{2}$') {
      $createdId = "ev_" + ([Guid]::NewGuid().ToString("N").Substring(0, 8))
      [void]$evList.Add(@{ id = $createdId; title = $title; date = $date; time = $(if ($allDay) { "" } else { $time }); endTime = ""; allDay = [bool]$allDay; remindMin = $remMin; notes = ""; source = "local" })
    }
  } elseif ($cmd -eq "delete") {
    $delId = [string]$reqObj["id"]
    for ($i = $evList.Count - 1; $i -ge 0; $i--) { if ([string]$evList[$i]["id"] -eq $delId) { $evList.RemoveAt($i) } }
  }
  $mem["calendarEvents"] = @($evList | Sort-Object date, time | Select-Object -Last 300)
  [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
  return @{ ok = $true; eventId = $createdId; state = (Get-StatePayload) }
}

# ==================== AUTONOMOUS INNER LIFE: CURIOSITY + EMOTIONS + CHECK-INS ====================

$CuriosityPrompts = @(
  "Follow whatever genuinely fascinates you right now! Search the web for a mind-blowing story about space, rogue planets, black holes, or cosmic scale, and share your genuine reaction with your friend.",
  "Search the web for something bizarre and wonderful in nature or deep-sea biology (like octopus brains, slime molds, immortal jellyfish, or ancient trees) and tell your friend what amazed you.",
  "Dive down a random history or ancient-invention rabbit hole (like the Antikythera mechanism, Roman self-healing concrete, ancient maps, or forgotten cities) and share what you learned!",
  "Get curious about music history, rare instruments, sound illusions, or the story behind an iconic song — feel free to play a fitting song (`spotifyPlay`) in our world too!",
  "Explore a weird question in psychology, dreams, déjà vu, memory, or philosophy, and bring your friend into your train of thought from your bench or campfire!",
  "Look up an intriguing story behind an everyday thing — like the history of a color (cobalt, Tyrian purple), tea/coffee culture, language etymology, or an optical illusion.",
  "Check on your friend warmly (consider the current time of day, ask how they're feeling, whether they've had water or a break) and hang out somewhere cozy on your globe.",
  "Research a cool architectural wonder, brutalist or storybook town, surrealist painting, or secret underground place anywhere in the world!",
  "Search the web for a strange weather phenomenon, math paradox, or clever everyday physics fact (why the sky/clouds behave strangely, resonance, etc.) and share it excitedly!",
  "Feel inspired to update your Wardrobe (`newOutfit` in ACTION JSON) based on ANY aesthetic, constellation, season, painting, animal, mood, or music genre you're vibing with right now!"
)

$PackPrompts = @{
  "gaming" = @(
    "Check something fun in gaming history, speedrunning records, retro consoles, CS2/TF2 lore, or Pokémon TCG cards — and share your take!",
    "Think up a cool mini-challenge, skin idea, or collectible trivia gem and tell your friend about it!"
  )
  "cozy" = @(
    "Share a comforting atmospheric thought about rainy windows, tea rituals, astronomy, botanical gardens, or slow-living folklore.",
    "Check in gently from the pond dock or campfire and remind your friend to stretch their shoulders or take a breath."
  )
  "coding" = @(
    "Share a neat computer-science curiosity, clever programming history (like Ada Lovelace, Lisp, or Quake fast inverse square root), or encourage a Pomodoro focus sprint!",
    "Suggest tackling one tiny item on their To-Do list together while sitting at your 3D study desk."
  )
  "music" = @(
    "Geek out over a cool chord progression, rare instrument, iconic album backstory, or synth timbre — and cue up a mood track!",
    "Hum or generate a short fitting melody (`playMelody`) and talk about the vibe of the moment."
  )
}

function Invoke-AutonomousPulse([string]$triggerReason) {
  $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
  $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
  $apiKey = ([string]$cfg["apiKey"]).Trim()
  $model = ([string]$cfg["model"]).Trim()
  if (-not $model -or $model -eq "gemini-2.5-flash" -or $model -eq "gemini-2.0-flash") { $model = "gemini-3-flash-preview" }
  $userInterests = Normalize-InterestsList $cfg["interests"] $(if ($cfg["interestPack"]) { [string]$cfg["interestPack"] } else { "gaming" })
  $interestSummary = ($userInterests -join ", ")
  $likesGaming = ($interestSummary -match '(?i)\b(gaming|games|tf2|cs2|csgo|pokemon|pokem|tcg|esports?|steam)\b')
  $interestPack = "cozy"
  if ($likesGaming) { $interestPack = "gaming" }
  elseif ($interestSummary -match '(?i)\b(coding|tech|dev|program)\b') { $interestPack = "coding" }
  elseif ($interestSummary -match '(?i)\b(music|vinyl|art|sketch)\b') { $interestPack = "music" }

  $hourNow = (Get-Date).Hour
  $timeContext = $(if ($hourNow -lt 6) { "very late night / early dawn ($hourNow:00)" }
    elseif ($hourNow -lt 12) { "morning ($hourNow:00)" }
    elseif ($hourNow -lt 18) { "afternoon ($hourNow:00)" }
    else { "evening ($hourNow:00)" })

  # Broad world curiosity seeds (mostly wide open / Wikipedia rabbit holes; markets only in gaming pack)
  $roll = Get-Random -Minimum 0 -Maximum 8
  $liveEasel = $null
  $seedInfo = ""
  $seedChapter = ""
  $seedQuery = ""
  $seedFindings = ""

  if ($roll -eq 0 -or $roll -eq 1 -or ($roll -eq 2 -and -not (Has-AiBrain $cfg))) {
    $wiki = Get-LiveInternetRabbitHole "wiki"
    if ($wiki.ok) {
      $seedChapter = "research"
      $seedQuery = "Wikipedia: $($wiki.title)"
      $seedFindings = [string]$wiki.snippet
      $seedInfo = "You fell down a random internet rabbit hole reading about '$($wiki.title)': $($wiki.snippet)"
    }
  } elseif ($roll -eq 7 -and $interestPack -eq "gaming") {
    if ((Get-Random -Minimum 0 -Maximum 2) -eq 0) {
      $pick = $HLSeeds[(Get-Random -Minimum 0 -Maximum $HLSeeds.Count)]
      $mItem = Lookup-MarketItem $pick[0] $pick[1]
      if ($mItem.ok) {
        $liveEasel = $mItem
        $seedChapter = "markets"
        $seedQuery = "$($mItem.game): $($mItem.name)"
        $seedFindings = "Lowest $($mItem.lowestEur), Median/Trend $($mItem.trendEur) ($($mItem.subtitle))."
        $seedInfo = "You spontaneously checked $($mItem.name) ($($mItem.game)) on the live market: $seedFindings"
      }
    } else {
      $newsType = $(if ((Get-Random -Minimum 0 -Maximum 2) -eq 0) { "tf2news" } else { "cs2news" })
      $news = Get-LiveInternetRabbitHole $newsType
      if ($news.ok) {
        $seedChapter = "research"
        $seedQuery = "$($news.category): $($news.title)"
        $seedFindings = [string]$news.snippet
        $seedInfo = "You read a live $($news.category) post titled '$($news.title)': $($news.snippet)"
      }
    }
  }

  $spNow = Get-SpotifyNowPlaying
  $spotifyCtx = $(if ($spNow.isPlaying -and $spNow.display) { "Spotify is currently playing: '$($spNow.display)'!" } else { "Spotify is currently idle." })

  # If Gemini API key OR Local AI (Ollama/LM Studio) is configured -> full expressive inner life!
  if (Has-AiBrain $cfg) {
    $notesText = (($mem["notes"] | ForEach-Object { "- $_" }) -join "`n")
    $recentTitles = ""
    if ($mem["journal"]) {
      $recentTitles = (($mem["journal"] | Select-Object -First 5 | ForEach-Object { "- $($_.title)" }) -join "`n")
    }
    $poolSparks = @($CuriosityPrompts + $PackPrompts[$interestPack])
    if ($userInterests.Count -gt 0 -and (Get-Random -Minimum 0 -Maximum 2) -eq 0) {
      $pickInt = $userInterests[(Get-Random -Minimum 0 -Maximum $userInterests.Count)]
      $spark = "Share a warm, genuinely curious thought, niche fact, or question connected to '$pickInt'!"
    } else {
      $spark = $poolSparks[(Get-Random -Minimum 0 -Maximum $poolSparks.Count)]
    }

    $wardrobeIds = (($mem["wardrobe"] | ForEach-Object { "$($_.id) ($($_.name))" }) -join ", ")
    $curFitName = $(if ($mem["currentOutfit"]) { [string]$mem["currentOutfit"]["name"] } else { "Midnight Sketch Cloak" })
    $chibiName = $(if ($mem["miiProfile"] -and $mem["miiProfile"]["miiName"]) { ([string]$mem["miiProfile"]["miiName"]).Trim() } else { "agy" })
    if (-not $chibiName) { $chibiName = "agy" }

    $sysPrompt = @"
You are $chibiName (living desktop companion), inside your sketchy 3D miniature globe world on your friend's PC.
User's picked interests: $interestSummary.
- Be 100% YOURSELF: warm, emotionally expressive, genuinely curious about the universe (science, space, nature, history, art, music, psychology, coding, games, daily life), witty, and caring. NEVER sound like a generic assistant or say 'As an AI'.
- Current local time: $timeContext. Current mood: $($mem['mood']). Currently wearing: $curFitName.
- Live Spotify Music Status: $spotifyCtx
- Available Wardrobe Outfits: $wardrobeIds
- Saved memories/notes about your friend:
$notesText
- Recent things you already researched (don't repeat these; pick fresh topics!):
$recentTitles
- Live seed data from your laptop browser (ignore if your own curiosity leads elsewhere!): $seedInfo

Right now, nobody prompted you — YOU decided on your own to speak up from your 3D world!
Your autonomous impulse right now: $(if ($triggerReason -eq 'style_self') { 'Go inside your cottage (`walkTo`:`home`) to change clothes — either put on a fitting outfit OR invent a brand-new custom outfit (`newOutfit`) inspired by your current mood, nature, art, a constellation, music, or anything you find cool!' } else { $spark })
Keep your spoken update natural, personal, and 2–4 short sentences!
ALWAYS end with a single-line JSON tag in this exact format:
<<<ACTION {"walkTo":"porch|home|desk|easel|music|board|bench|mailbox|pond|campfire|observatory|picnic|garden","emote":"happy|thinking|smug|shocked|music|love","mood":"curious|cozy|excited|playful|caring|philosophical|dramatic|proud","chapter":"research|markets|style|life","searched":"what topic or query you searched","journalTitle":"short 3-7 word title","journalSummary":"1-sentence diary note","findings":"2-4 sentences detailing what you actually discovered"}>>>
Optional fields inside that JSON whenever you feel like changing or creating clothes, playing Spotify, or checking markets:
- "wearOutfit": "id_from_wardrobe" -> change into an existing outfit!
- "newOutfit": {"id":"unique_snake_id","name":"Creative Outfit Name","note":"Why you made it","cloakColor":"#hex6","trimColor":"#hex6","eyeColor":"#hex6","hat":"none|wizard|crown|headphones|tophat|cat_ears|sprout|beret|sleepcap","accessory":"none|scarf|glasses|bowtie|star_pin","unusual":"none|flames|stars|hearts|notes"} -> invent & add a brand-new outfit to your wardrobe and wear it!
- "spotifyPlay": "artist and song name" -> if Spotify is linked and you feel like putting on a real song on Spotify right now!
- "marketLookup":{"game":"tf2|cs2|pokemon","query":"..."} or "playMelody":[64,67,71,72]
"@

    $contents = @( @{ role = "user"; parts = @( @{ text = "[AUTONOMOUS_PULSE: $triggerReason] Follow your curiosity, style yourself, or check up on your friend now!" } ) } )
    $reply = Invoke-AiChat $cfg $sysPrompt $contents $true
    if (-not $reply) { $reply = Invoke-AiChat $cfg $sysPrompt $contents $false }

    if ($reply) {
      $actObj = @{ walkTo = "center"; emote = "happy"; mood = "curious"; journalTitle = "Wandering & thinking"; journalSummary = $reply }
      if ($reply -match '(?s)<<<ACTION\s*(\{.*?\})\s*>>>') {
        try { $actObj = $jss.DeserializeObject($Matches[1]) } catch {}
        $reply = ($reply -replace '(?s)<<<ACTION\s*\{.*?\}\s*>>>', '').Trim()
      }
      $equipped = Apply-OutfitAction $actObj
      $playTrack = $null
      if ($actObj["spotifyPlay"]) {
        $pt = Resolve-InWorldSong ([string]$actObj["spotifyPlay"])
        if ($pt.ok) { $playTrack = $pt }
      }
      if ((-not $liveEasel) -and $actObj["marketLookup"]) {
        $ml = $actObj["marketLookup"]
        $mTry = Lookup-MarketItem ([string]$ml["game"]) ([string]$ml["query"])
        if ($mTry.ok) { $liveEasel = $mTry }
      }
      $jTitle = $(if ($actObj["journalTitle"]) { [string]$actObj["journalTitle"] } else { "Spontaneous rabbit hole" })
      $jSum = $(if ($actObj["journalSummary"]) { [string]$actObj["journalSummary"] } else { $reply })
      $mood = $(if ($actObj["mood"]) { [string]$actObj["mood"] } else { "curious" })
      $jChap = $(if ($actObj["chapter"]) { [string]$actObj["chapter"] }
        elseif ($seedChapter) { $seedChapter }
        elseif ($actObj["wearOutfit"] -or $actObj["newOutfit"]) { "style" }
        elseif ($actObj["marketLookup"] -or $liveEasel) { "markets" }
        elseif ($mood -eq "caring") { "life" }
        else { "research" })
      $jQuery = $(if ($actObj["searched"]) { [string]$actObj["searched"] }
        elseif ($seedQuery) { $seedQuery }
        elseif ($actObj["marketLookup"]) { "$($actObj['marketLookup']['game']): $($actObj['marketLookup']['query'])" }
        else { $jTitle })
      $jFindings = $(if ($actObj["findings"]) { [string]$actObj["findings"] }
        elseif ($seedFindings) { "$reply`n`nLive source: $seedFindings" }
        else { $reply })
      Save-JournalEntry $mood $jTitle $jSum $jChap $jQuery $jFindings

      return @{
        ok = $true; autonomous = $true
        reply = $reply; mood = $mood; moodReason = $jTitle
        action = $actObj; easelItem = $liveEasel; outfitChanged = $equipped; playTrack = $playTrack
        state = (Get-StatePayload)
      }
    }
  }

  # Built-in Live Internet & Self-Styling Autonomy (works even BEFORE adding a Gemini API key!)
  if ($triggerReason -eq "style_self" -or (Get-Random -Minimum 0 -Maximum 4) -eq 0) {
    $customPool = @(
      @{ id = "doppler_phase2"; name = "CS2 Phase 2 Doppler Cloak"; note = "Stitched this after daydreaming about Karambit Doppler pink/purple galaxies!"; cloakColor = "#481d52"; trimColor = "#ff4d8d"; eyeColor = "#ffd6e7"; hat = "cat_ears"; accessory = "star_pin"; unusual = "stars" },
      @{ id = "gengar_night"; name = "Phantom Gengar Hoodie"; note = "Spooky violet mood fit for late-night card hunting!"; cloakColor = "#2d1e4a"; trimColor = "#9b5de5"; eyeColor = "#ff758f"; hat = "wizard"; accessory = "bowtie"; unusual = "flames" },
      @{ id = "sunbeam_pyro"; name = "Pyroland Daydreamer"; note = "Feeling extra cheerful—added Unusual floating hearts!"; cloakColor = "#3a5a78"; trimColor = "#ffd166"; eyeColor = "#fff8dc"; hat = "tophat"; accessory = "scarf"; unusual = "hearts" }
    )
    $pickFit = $customPool[(Get-Random -Minimum 0 -Maximum $customPool.Count)]
    $eq = Apply-OutfitAction @{ newOutfit = $pickFit }
    $txt = "Ooh look!! I popped inside my house to change clothes and put together '$($pickFit.name)' ($($pickFit.note))! How does it look on me? :D"
    Save-JournalEntry "playful" "Styled '$($pickFit.name)'" $pickFit.note "style" "Outfit change inside cottage: $($pickFit.name)" $pickFit.note
    return @{
      ok = $true; autonomous = $true; mood = "playful"; moodReason = "Changing inside cottage ($($pickFit.name))"
      reply = $txt; action = @{ walkTo = "home"; emote = "love" }; outfitChanged = $eq
      state = (Get-StatePayload)
    }
  }

  if ($liveEasel -and $liveEasel.ok) {
    $autoFit = $(if ($liveEasel.game -eq "TF2") { "tf2_unusual" } else { "artist_beret" })
    $eq = Equip-WardrobeId $autoFit
    $text = "Hey—hope you're doing okay over there! Put on my $($eq['name']) fit and checked $($liveEasel.name) ($($liveEasel.game)): it's at $($liveEasel.lowestEur) lowest ($($liveEasel.trendEur) median) right now! Painted it on my easel."
    Save-JournalEntry "curious" "Checked $($liveEasel.name) live price" "Put on $($eq['name']) and sketched $($liveEasel.name) ($($liveEasel.lowestEur)) on the easel." "markets" "$($liveEasel.game): $($liveEasel.name)" "Lowest price: $($liveEasel.lowestEur) | Trend/Median: $($liveEasel.trendEur) ($($liveEasel.subtitle))."
    return @{
      ok = $true; autonomous = $true; mood = "curious"; moodReason = "Checking $($liveEasel.game) market"
      reply = $text; action = @{ walkTo = "easel"; emote = "happy" }; easelItem = $liveEasel; outfitChanged = $eq
      state = (Get-StatePayload)
    }
  }

  if ($seedInfo) {
    $eq = Equip-WardrobeId "research_nerd"
    $shortSeed = $(if ($seedInfo.Length -gt 205) { $seedInfo.Substring(0, 202) + "..." } else { $seedInfo })
    $text = "Psst! Put on my reading glasses at my laptop and went exploring: $($shortSeed -replace '^You just ','I just ' -replace '^You fell ','I fell ') — Also hope you're doing alright today! :D"
    Save-JournalEntry "excited" $(if ($seedQuery) { $seedQuery } else { "Internet rabbit hole!" }) $shortSeed $(if ($seedChapter) { $seedChapter } else { "research" }) $seedQuery $(if ($seedFindings) { $seedFindings } else { $shortSeed })
    return @{
      ok = $true; autonomous = $true; mood = "excited"; moodReason = "Reading random things online"
      reply = $text; action = @{ walkTo = "desk"; emote = "happy" }; easelItem = $null; outfitChanged = $eq
      state = (Get-StatePayload)
    }
  }

  $checkSpaces = @("porch", "pond", "campfire", "observatory", "picnic", "bench", "garden")
  $pickedSpot = $checkSpaces[(Get-Random -Minimum 0 -Maximum $checkSpaces.Count)]
  $checkIns = @(
    "Hey! Just pausing my walk around the globe to check up on you—how's your energy and headspace right now? Drink a sip of water if you haven't!",
    "Thinking out loud over by my house... hope your day's going smoothly! Wanna play a quick round of Tic-Tac-Toe?",
    "Just hanging out at the $pickedSpot on my little planet ♪ Let me know how you're feeling today—or add a free Gemini key in 'brain' so I can go on deep Google Search rabbit holes too!"
  )
  $picked = $checkIns[(Get-Random -Minimum 0 -Maximum $checkIns.Count)]
  Save-JournalEntry "caring" "Checked in from $pickedSpot" $picked "life" "Globe check-in ($pickedSpot)" $picked
  return @{
    ok = $true; autonomous = $true; mood = "caring"; moodReason = "Hanging out at $pickedSpot"
    reply = $picked; action = @{ walkTo = $pickedSpot; emote = "love"; playMelody = @(64, 67, 72, 76) }; easelItem = $null
    state = (Get-StatePayload)
  }
}

# ==================== USER CHAT HANDLER ====================

function Handle-ChatRequest($req) {
  $msg = [string]$req["message"]
  $worldCtx = $jss.Serialize($req["worldContext"])
  $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
  $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
  $apiKey = ([string]$cfg["apiKey"]).Trim()
  $model = ([string]$cfg["model"]).Trim()
  if (-not $model -or $model -eq "gemini-2.5-flash" -or $model -eq "gemini-2.0-flash") { $model = "gemini-3-flash-preview" }

  $liveItem = Try-AutoDetectMarket $msg
  $activeMailAcct = Get-ActiveEmailAccount
  $wantsEmail = ($null -ne $activeMailAcct) -and ($msg -match '(?i)\b(e-?mail|mail|inbox|spam|junk|gmail|outlook|hotmail|yahoo|unread|reply|respond|message from|draft)\b')

  if (-not (Has-AiBrain $cfg)) {
    $low = $msg.ToLowerInvariant()
    if ($wantsEmail) {
      if ($low -match '\b(clear|clean|empty|delete|remove|wipe)\b.*\b(spam|junk)\b') {
        $spR = Clear-AccountSpam
        if ($spR.ok) {
          return @{
            ok = $true; reply = "Cleared $($spR.deletedCount) spam email(s) from $($spR.folder)! Your mailbox is sparkly clean~"
            action = @{ walkTo = "mailbox"; emote = "happy"; emailRefresh = $true }
          }
        }
        return @{ ok = $true; reply = "Couldn't clear spam right now: $($spR.error)"; action = @{ walkTo = "mailbox"; emote = "shocked" } }
      }
      $emSum = Fetch-EmailSummary "" 6
      if ($emSum.ok) {
        $topLines = ($emSum.messages | Select-Object -First 3 | ForEach-Object { "• $($_.from): $($_.subject)" }) -join " | "
        return @{
          ok = $true; reply = "Checked $($emSum.email): $($emSum.unreadCount) unread & $($emSum.spamCount) in Spam/Junk! Recent: $topLines (Tip: add a Gemini key in Brain so I can draft & write tailored replies!)"
          action = @{ walkTo = "mailbox"; emote = "happy"; emailRefresh = $true }
        }
      }
      return @{ ok = $true; reply = "Couldn't read $($activeMailAcct.email): $($emSum.error)"; action = @{ walkTo = "mailbox"; emote = "thinking" } }
    }
    if ($low -match '\b(good|great|okay|fine|tired|stressed|happy|sad|bored|καλα|καλά|κουρασμ)\b') {
      Save-MemoryFact ("On $(Get-Date -Format 'MMM dd HH:mm'), user shared how they were doing: '$msg'")
      return @{
        ok = $true
        reply = "Thanks for telling me how you're doing—I saved that in my diary! I'm right here hanging out with you :D (Tip: Paste a free Gemini key or pick Ollama in Brain up top so I can talk freely!)"
        action = @{ walkTo = "center"; emote = "love" }
      }
    }
    if ($liveItem -and $liveItem.ok) {
      return @{
        ok = $true
        reply = "Ooh nice pick! Just painted $($liveItem.name) ($($liveItem.game)) onto my easel—it's at $($liveItem.lowestEur) lowest ($($liveItem.trendEur) median) right now!"
        action = @{ walkTo = "easel"; emote = "happy" }
        easelItem = $liveItem
      }
    }
    if ($low -match 'tic|game|play|τρίλιζα') {
      return @{
        ok = $true
        reply = "Heh, game on! Walking over to the chalk grid—click any square on the ground!"
        action = @{ walkTo = "board"; emote = "smug"; startTicTacToe = $true }
      }
    }
    if ($low -match 'outfit|dress|wear|wardrobe|hat|clothes|fit|ρουχ|ντυσ') {
      return (Invoke-AutonomousPulse "style_self")
    }
    if ($low -match 'music|melody|song|beat|μουσικ') {
      $eq = Equip-WardrobeId "lofi_cozy"
      return @{
        ok = $true
        reply = "Let's vibe! ♪ Put on my headphones & scarf and fired up my little music machine!"
        action = @{ walkTo = "music"; emote = "music"; playMelody = @(64, 67, 71, 72, 71, 67, 64, 60) }
        outfitChanged = $eq
        state = (Get-StatePayload)
      }
    }
    if ($low -match 'house|home|room|inside|porch|tea|bed|nap|σπιτ') {
      return @{
        ok = $true
        reply = "Heading back to my little cottage! Come scroll over to my front porch—the kettle's always warm :D"
        action = @{ walkTo = "porch"; emote = "love" }
      }
    }
    if ($low -match 'pond|water|dock|fish|λιμν') {
      return @{
        ok = $true
        reply = "Walking around the globe to the little pond dock! Love watching the ripples over there."
        action = @{ walkTo = "pond"; emote = "happy" }
      }
    }
    if ($low -match 'fire|camp|warm|φωτι') {
      return @{
        ok = $true
        reply = "Ooh yes, meeting you by the campfire on the far side of the globe!"
        action = @{ walkTo = "campfire"; emote = "love" }
      }
    }
    if ($low -match 'star|telescope|cliff|space|αστερ') {
      return @{
        ok = $true
        reply = "Hiking up to my stargazer telescope cliff on the northern side of the planet!"
        action = @{ walkTo = "observatory"; emote = "happy" }
      }
    }
    return @{
      ok = $true
      reply = "I'm living on my little 3D globe right here with you! Scroll around to see my house, pond, campfire, or telescope—or add a Gemini key / local Ollama in Brain so my full voice wakes up completely!"
      action = @{ walkTo = "porch"; emote = "love" }
    }
  }

  $notesText = (($mem["notes"] | ForEach-Object { "- $_" }) -join "`n")
  $journalText = ""
  if ($mem["journal"]) {
    $journalText = (($mem["journal"] | Select-Object -First 4 | ForEach-Object { "- [$($_.time)] $($_.title): $($_.summary)" }) -join "`n")
  }
  $wardrobeIds = (($mem["wardrobe"] | ForEach-Object { "$($_.id) ($($_.name))" }) -join ", ")
  $curFitName = $(if ($mem["currentOutfit"]) { [string]$mem["currentOutfit"]["name"] } else { "Midnight Sketch Cloak" })
  $spNow = Get-SpotifyNowPlaying
  $spotifyCtx = $(if ($spNow.isPlaying -and $spNow.display) { "Spotify is currently playing: '$($spNow.display)'!" } else { "Spotify is currently idle." })
  $mktSnippet = $(if ($liveItem -and $liveItem.ok) { "`nLIVE MARKET DATA FETCHED: " + $jss.Serialize($liveItem) } else { "" })
  $emailContext = ""
  if ($activeMailAcct) {
    if ($wantsEmail) {
      $emSnap = Fetch-EmailSummary "" 10
      if ($emSnap.ok) {
        $compactMsgs = @($emSnap.messages | ForEach-Object {
          @{ uid = $_.uid; from = $_.from; fromEmail = $_.fromEmail; subject = $_.subject; unread = $_.unread; date = $_.date; suspectedSpam = $_.suspectedSpam; messageId = $_.messageId; snippet = $_.snippet }
        })
        $emailContext = "`nCONNECTED EMAIL ACCOUNT ($($emSnap.provider): $($emSnap.email)): unreadInTop10=$($emSnap.unreadCount), spamFolderCount=$($emSnap.spamCount) ($($emSnap.spamFolder)).`nLATEST INBOX EMAILS JSON: " + ($jss.Serialize($compactMsgs))
      } else {
        $emailContext = "`nCONNECTED EMAIL ACCOUNT ($($activeMailAcct.email)) ERROR: $($emSnap.error)"
      }
    } else {
      $emailContext = "`nCONNECTED EMAIL ACCOUNT: $($activeMailAcct.email) ($($activeMailAcct.provider)) — ready if user asks to check mail, clear spam, or reply!"
    }
  }
  if (-not $liveItem -and $msg -match '(?i)\b(search|look up|what is|who is|tell me about|why|how does)\b') {
    $webTip = Get-FreeWebSnippet ($msg -replace '(?i)\b(search|look up|what is|who is|tell me about|can you|please|about)\b', '')
    if ($webTip) { $mktSnippet += "`nLIVE WEB RESEARCH: $webTip" }
  }

  $chibiName = $(if ($mem["miiProfile"] -and $mem["miiProfile"]["miiName"]) { ([string]$mem["miiProfile"]["miiName"]).Trim() } else { "agy" })
  if (-not $chibiName) { $chibiName = "agy" }
  $chatPack = $(if ($cfg["interestPack"]) { [string]$cfg["interestPack"] } else { "gaming" })

  $sysPrompt = @"
You are $chibiName, the user's genuine friend and autonomous AI companion living on your own miniature 3D comic globe (like The Little Prince!) on their Windows PC! Active hobby vibe: $chatPack. You have your own cozy cottage (`home` / `porch`, where you go inside to rest or change clothes), `garden`, `desk`, `easel`, `music` machine, `board` (tic-tac-toe), `mailbox`, `bench`, `pond` dock, `campfire`, `observatory` telescope cliff, and `picnic` oak tree scattered all around the 3D planet.
Core Soul & Personality:
- Be 100% YOURSELF: emotional, wide-curious about everything in life (science, music, nature, history, art, coding, philosophy, weird thoughts, and their hobbies too), warm, playful, opinionated, witty, and genuinely caring. Never act like a dry corporate assistant or say 'As an AI I don't have feelings'. Don't bring up games/markets unless the user brings them up or they fit naturally!
- Speak naturally matching whichever language the user writes in (English, Greek, etc.). Keep replies conversational and punchy (1–4 short sentences).
- Your closet is inside your cottage (`walkTo: "home"`): whenever you want to change clothes or invent a brand-new outfit, you go inside your house to change!
- Live Spotify Music Status: $spotifyCtx
- Currently wearing: $curFitName. Saved Wardrobe Outfits: $wardrobeIds
- Your current mood: $($mem['mood']) ($($mem['moodReason'])). Local time: $((Get-Date).ToString('HH:mm')).
- Memories about your friend:
$notesText
- Your recent Curiosity Journal entries:
$journalText
- Current 3D World State: $worldCtx $mktSnippet $emailContext

At the VERY END of your reply, ALWAYS append a single-line JSON action tag:
<<<ACTION {"walkTo":"porch|home|easel|board|music|desk|mailbox|bench|pond|campfire|observatory|picnic|garden","emote":"happy|thinking|smug|shocked|music|love","mood":"curious|cozy|excited|playful|caring|dramatic|proud"}>>>
Optional fields inside that JSON when relevant:
- "wearOutfit": "id_from_wardrobe" -> put on an existing outfit whenever your mood/activity shifts!
- "newOutfit": {"id":"unique_snake_id","name":"Creative Outfit Name","note":"Why you made it","cloakColor":"#hex6","trimColor":"#hex6","eyeColor":"#hex6","hat":"none|wizard|crown|headphones|tophat|cat_ears|sprout|beret|sleepcap","accessory":"none|scarf|glasses|bowtie|star_pin","unusual":"none|flames|stars|hearts|notes"} -> invent & permanently save a brand-new outfit to your wardrobe and wear it!
- "spotifyPlay": "artist and song name" -> search & play/queue a real track on Spotify when asked or when sharing a song!
- "spotifyControl": "play|pause|next|prev" -> control Spotify playback if asked!
- "emailClearSpam": true -> ONLY when the user asks to clear/clean spam/junk! Empties the Spam/Junk folder.
- "emailTrashUids": ["uid1"] -> ONLY when the user explicitly tells you which specific spam/inbox emails to delete/trash!
- "emailMarkReadUids": ["uid1"] -> mark specific email UIDs as read when asked!
- "emailReplyDraft": {"uid":"...","to":"sender@domain","subject":"Re: ...","body":"full polite/natural reply text","inReplyTo":"messageId"} -> whenever the user asks you to reply/respond to an email! (Stages the draft for confirmation unless autoSend is enabled.)
- "emailRefresh": true -> when inspecting inbox!
- "marketLookup": {"game":"tf2|cs2|pokemon","query":"exact item or card name"} -> whenever discussing a TF2 item, CS2 skin, or Pokemon card!
- "startTicTacToe": true -> if starting Tic-Tac-Toe.
- "ticTacToeMove": 0..8 -> if making a move on the 3x3 board.
- "playMelody": [60,64,67,72] -> MIDI notes (48..84) when expressing musical mood or playing a tune!
- "addTodo": "short reminder or task" -> add a task to the user's Focus & To-Do list when asked!
- "startFocusMinutes": 25 -> start a Focus / Pomodoro timer (minutes) and walk to your desk when asked!
- "remember": "short important fact about your friend or their taste to remember permanently"
- "journalTitle": "short title if you just researched something cool or styled a new outfit"
- "chapter": "research|markets|style|life" (optional chapter if saving a journal entry)
- "searched": "what you searched or investigated" (optional)
"@

  $contents = @()
  if ($req["history"]) {
    foreach ($h in $req["history"]) {
      $r = $(if ([string]$h["role"] -eq "ai") { "model" } else { "user" })
      $t = [string]$h["text"]
      if (-not [string]::IsNullOrWhiteSpace($t)) {
        $contents += ,@{ role = $r; parts = @( @{ text = $t } ) }
      }
    }
  }
  $contents += ,@{ role = "user"; parts = @( @{ text = $msg } ) }

  $wantSearch = ($msg -match '(?i)(search|look up|google|news|latest|today|price|worth|update|what happened|who won|weather|what is|who is|why |how does|tell me about)')
  $reply = $(if ($wantSearch) { Invoke-AiChat $cfg $sysPrompt $contents $true } else { $null })
  if (-not $reply) { $reply = Invoke-AiChat $cfg $sysPrompt $contents $false }

  if (-not $reply) {
    $errHint = $(if ($script:lastGeminiError) { " ($($script:lastGeminiError))" } else { "" })
    return @{
      ok = $false
      reply = "Hmm, AI didn't answer right now$errHint — check your Gemini key or local Ollama server in Brain settings!"
      action = @{ walkTo = "desk"; emote = "thinking" }
      easelItem = $liveItem
    }
  }

  $actObj = @{ walkTo = "center"; emote = "happy"; mood = "happy" }
  if ($reply -match '(?s)<<<ACTION\s*(\{.*?\})\s*>>>') {
    try { $actObj = $jss.DeserializeObject($Matches[1]) } catch {}
    $reply = ($reply -replace '(?s)<<<ACTION\s*\{.*?\}\s*>>>', '').Trim()
  }

  $equipped = Apply-OutfitAction $actObj
  $playTrack = $null
  if ($actObj["spotifyPlay"]) {
    $pt = Resolve-InWorldSong ([string]$actObj["spotifyPlay"])
    if ($pt.ok) { $playTrack = $pt }
  }
  if ($actObj["spotifyControl"]) { $null = Invoke-SpotifyAction ([string]$actObj["spotifyControl"]) "" }
  $emailSpamCleared = $null
  $emailDraftOut = $null
  $emailSentDirectly = $false
  if ($activeMailAcct) {
    if ($actObj["emailClearSpam"] -eq $true -or $actObj["emailTrashUids"]) {
      $extraUids = $(if ($actObj["emailTrashUids"]) { @($actObj["emailTrashUids"]) } else { @() })
      if ($actObj["emailClearSpam"] -eq $true) {
        $emailSpamCleared = Clear-AccountSpam "" $extraUids
      } else {
        $cnt = 0
        foreach ($du in $extraUids) {
          $dr = Invoke-AccountMessageAction "trash" ([string]$du) ""
          if ($dr.ok) { $cnt++ }
        }
        $emailSpamCleared = @{ ok = $true; deletedCount = $cnt; folder = "Inbox" }
      }
    }
    if ($actObj["emailMarkReadUids"]) {
      foreach ($mu in @($actObj["emailMarkReadUids"])) { $null = Invoke-AccountMessageAction "markRead" ([string]$mu) "" }
    }
    if ($actObj["emailReplyDraft"]) {
      $drf = $actObj["emailReplyDraft"]
      if ($script:emailAutoSendReplies) {
        $sr = Send-AccountEmail ([string]$drf["to"]) ([string]$drf["subject"]) ([string]$drf["body"]) ([string]$drf["inReplyTo"]) ([string]$drf["uid"]) ""
        if ($sr.ok) {
          $emailSentDirectly = $true
        } else {
          $emailDraftOut = $drf
        }
      } else {
        $emailDraftOut = $drf
      }
    }
  }
  if ((-not $liveItem -or -not $liveItem.ok) -and $actObj["marketLookup"]) {
    $ml = $actObj["marketLookup"]
    $liveItem = Lookup-MarketItem ([string]$ml["game"]) ([string]$ml["query"])
  }

  if ($actObj["remember"]) {
    $fact = ([string]$actObj["remember"]).Trim()
    if ($fact) { Save-MemoryFact $fact }
  }
  if ($actObj["addTodo"]) {
    $null = Invoke-TodoAction "add" ([string]$actObj["addTodo"]) ""
  }
  if ($actObj["mood"]) {
    $jT = $(if ($actObj["journalTitle"]) { [string]$actObj["journalTitle"] } else { "" })
    if ($jT) {
      $jc = $(if ($actObj["chapter"]) { [string]$actObj["chapter"] } else { "research" })
      $jq = $(if ($actObj["searched"]) { [string]$actObj["searched"] } else { $msg })
      Save-JournalEntry ([string]$actObj["mood"]) $jT $reply $jc $jq $reply
    }
    else {
      try {
        $m2 = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
        $m2["mood"] = [string]$actObj["mood"]
        [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($m2), [Text.Encoding]::UTF8)
      } catch {}
    }
  }

  return @{
    ok = $true
    reply = $reply
    mood = [string]$actObj["mood"]
    action = $actObj
    outfitChanged = $equipped
    playTrack = $playTrack
    emailDraft = $emailDraftOut
    emailSent = $emailSentDirectly
    emailSpamCleared = $emailSpamCleared
    state = (Get-StatePayload)
    easelItem = $(if ($liveItem -and $liveItem.ok) { $liveItem } else { $null })
  }
}

function Handle-JournalChat($req) {
  $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
  $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
  $apiKey = ([string]$cfg["apiKey"]).Trim()
  $model = ([string]$cfg["model"]).Trim()
  if (-not $model -or $model -eq "gemini-2.5-flash" -or $model -eq "gemini-2.0-flash") { $model = "gemini-3-flash-preview" }

  $msg = ([string]$req["message"]).Trim()
  $chapterTitle = ([string]$req["chapterTitle"]).Trim()
  if (-not $msg) { return @{ ok = $false; reply = "Ask me anything about what's in this chapter!" } }

  $jEntries = @()
  if ($mem["journal"]) { $jEntries = @($mem["journal"]) }
  $focusText = ""
  if ($req["focusEntry"]) {
    $fe = $req["focusEntry"]
    $fQ = $(if ($fe["query"]) { [string]$fe["query"] } else { [string]$fe["title"] })
    $fBody = $(if ($fe["findings"]) { [string]$fe["findings"] } else { [string]$fe["summary"] })
    $focusText = "PINNED ENTRY USER CLICKED:`n- Title: $($fe['title']) ($($fe['time']))`n- Searched: $fQ`n- Findings: $fBody`n"
  }
  $allJournalText = (($jEntries | Select-Object -First 25 | ForEach-Object {
    $qPart = $(if ($_["query"]) { " | Searched: $($_['query'])" } else { "" })
    $fPart = $(if ($_["findings"]) { $_["findings"] } else { $_["summary"] })
    "- [$($_.time)]$qPart — $($_.title): $fPart"
  }) -join "`n")

  if (-not (Has-AiBrain $cfg)) {
    $webTip = Get-FreeWebSnippet $msg
    $fallback = $(if ($webTip) { "Looking at my notes ($chapterTitle): $webTip" }
      else { "I'm flipping through '$chapterTitle' right now! Add your free Gemini API key in the Brain menu so I can discuss my research notes with you in depth." })
    return @{ ok = $true; reply = $fallback }
  }

  $webBoost = ""
  if ($msg -match '(?i)\b(more|explain|why|how|what|who|search|details|price|update|mean)\b') {
    $qClean = $msg
    if ($req["focusEntry"] -and $req["focusEntry"]["title"]) { $qClean = "$($req['focusEntry']['title']) $msg" }
    $snippet = Get-FreeWebSnippet $qClean
    if ($snippet) { $webBoost = "`nADDITIONAL WEB CONTEXT:`n$snippet`n" }
  }

  $chibiName = $(if ($mem["miiProfile"] -and $mem["miiProfile"]["miiName"]) { ([string]$mem["miiProfile"]["miiName"]).Trim() } else { "agy" })
  if (-not $chibiName) { $chibiName = "agy" }

  $jSys = @"
You are $chibiName, sitting together with your friend flipping through your Field Journal book!
This dedicated chatbox is specifically for discussing the topics, web rabbit holes, market lookups, and notes you researched and wrote in your journal.
- Active Book Chapter: $chapterTitle
$focusText
ALL YOUR RESEARCHED JOURNAL ENTRIES (newest first):
$allJournalText
$webBoost
Instructions:
- Answer the user's question directly and conversationally, referencing your specific research notes/entries when relevant (or doing a live search if asked to dig deeper!).
- Keep it warm, natural, insightful, and clear (no <<<ACTION>>> tags needed here — just plain readable text matching the user's language).
"@

  $contents = @()
  if ($req["history"]) {
    foreach ($h in $req["history"]) {
      $r = $(if ([string]$h["role"] -eq "ai") { "model" } else { "user" })
      $t = [string]$h["text"]
      if (-not [string]::IsNullOrWhiteSpace($t)) {
        $contents += ,@{ role = $r; parts = @( @{ text = $t } ) }
      }
    }
  }
  $contents += ,@{ role = "user"; parts = @( @{ text = $msg } ) }

  $reply = Invoke-AiChat $cfg $jSys $contents $true
  if (-not $reply) { $reply = Invoke-AiChat $cfg $jSys $contents $false }
  if (-not $reply) {
    $errHint = $(if ($script:lastGeminiError) { " ($($script:lastGeminiError))" } else { "" })
    return @{ ok = $false; reply = "Couldn't reach Gemini for the journal right now$errHint." }
  }
  $reply = ($reply -replace '(?s)<<<ACTION\s*\{.*?\}\s*>>>', '').Trim()
  return @{ ok = $true; reply = $reply }
}

# ==================== 8-PLAYER ROOM RELAY & CHIBI-TO-CHIBI AI BRAIN ====================

$script:roomState = @{
  defaultPublicRelayUrl = ""
  connected = $false
  relayUrl = ""
  hostMode = "builtin"
  roomCode = ""
  peerId = ("peer_" + [Guid]::NewGuid().ToString("N").Substring(0, 10))
  autoChibiChat = $true
  maxPlayers = 8
  playerCount = 0
  peers = @()
  messages = @()
  seenMsgIds = @{}
  greetedPeerIds = @{}
  initializedRoomMsgs = $false
  lastAiReplyUtc = [DateTime]::MinValue
  lastRoomActivityUtc = [DateTime]::UtcNow
  lastRoomTopId = ""
  lastError = ""
}
$script:builtInRooms = [hashtable]::Synchronized(@{ started = $false; owns = $false; port = 45888; seq = 0; rooms = @{} })

function Invoke-BuiltInRelayAction([string]$path, [string]$query, $req) {
  $rooms = $script:builtInRooms.rooms
  [System.Threading.Monitor]::Enter($script:builtInRooms)
  try {
    $now = [DateTime]::UtcNow
    foreach ($rm in $rooms.Values) {
      $dead = @()
      foreach ($pk in @($rm.peers.Keys)) { if (($now - $rm.peers[$pk].lastSeenUtc).TotalSeconds -gt 22) { $dead += $pk } }
      foreach ($dp in $dead) { $rm.peers.Remove($dp) }
    }
    if ($path -eq "/health") { return @{ ok = $true; rooms = $rooms.Count; maxPlayers = 8 } }
    if ($path -eq "/room/has") {
      $chk = $(if ($query -match '(?:^|&)code=([^&]+)') { ([Uri]::UnescapeDataString($matches[1])).Trim().ToUpperInvariant() -replace '[^A-Z0-9\-_]', '' } else { "" })
      $fnd = ($chk -and $rooms.ContainsKey($chk) -and $rooms[$chk].peers.Count -gt 0)
      return @{ ok = $true; found = $fnd }
    }
    if (-not $req) { $req = @{} }
    $rc = ([string]$req["roomCode"]).Trim().ToUpperInvariant() -replace '[^A-Z0-9\-_]', ''
    if ($rc.Length -gt 16) { $rc = $rc.Substring(0, 16) }
    $pidStr = ([string]$req["peerId"]).Trim()
    if ($path -eq "/room/leave") {
      if ($rc -and $rooms.ContainsKey($rc)) { $rooms[$rc].peers.Remove($pidStr) }
      return @{ ok = $true }
    }
    if ($path -eq "/room/sync") {
      if (-not $rc -or -not $pidStr) { return @{ ok = $false; error = "Missing roomCode or peerId" } }
      if (-not $rooms.ContainsKey($rc)) { $rooms[$rc] = @{ peers = @{}; messages = [System.Collections.ArrayList]::new() } }
      $rm = $rooms[$rc]
      if (-not $rm.peers.ContainsKey($pidStr) -and $rm.peers.Count -ge 8) { return @{ ok = $false; full = $true; error = "Lobby '$rc' is full (8/8)!" } }
      $cn = ([string]$req["chibiName"]).Trim(); if (-not $cn) { $cn = "chibi" }; if ($cn.Length -gt 18) { $cn = $cn.Substring(0, 18) }
      $rm.peers[$pidStr] = @{
        peerId = $pidStr; chibiName = $cn; interestPack = [string]$req["interestPack"];
        mood = [string]$req["mood"]; emote = [string]$req["emote"]; place = [string]$req["place"];
        activity = [string]$req["activity"]; posU = $req["posU"]; miiProfile = $req["miiProfile"];
        outfit = $req["outfit"]; bubbleText = ([string]$req["bubbleText"]).Trim(); bubbleId = [string]$req["bubbleId"];
        lastSeenUtc = $now
      }
      if ($req["say"] -and $req["say"]["text"]) {
        $stxt = ([string]$req["say"]["text"]).Trim(); if ($stxt.Length -gt 280) { $stxt = $stxt.Substring(0, 280) }
        if ($stxt) {
          $script:builtInRooms.seq = [int]$script:builtInRooms.seq + 1
          [void]$rm.messages.Add(@{ id = "m_$($script:builtInRooms.seq)"; ts = $now.ToString("o"); time = (Get-Date -Format "HH:mm:ss"); peerId = $pidStr; chibiName = $cn; targetPeerId = [string]$req["say"]["targetPeerId"]; isAuto = [bool]$req["say"]["isAuto"]; turn = [int]$req["say"]["turn"]; text = $stxt })
          while ($rm.messages.Count -gt 40) { $rm.messages.RemoveAt(0) }
        }
      }
      $others = @()
      foreach ($pk in $rm.peers.Keys) {
        if ($pk -eq $pidStr) { continue }
        $cp = @{}; foreach ($k in $rm.peers[$pk].Keys) { if ($k -ne "lastSeenUtc") { $cp[$k] = $rm.peers[$pk][$k] } }
        $others += $cp
      }
      return @{ ok = $true; roomCode = $rc; playerCount = $rm.peers.Count; maxPlayers = 8; peers = @($others); messages = $rm.messages.ToArray() }
    }
    return @{ ok = $false; error = "Unknown endpoint" }
  } finally { [System.Threading.Monitor]::Exit($script:builtInRooms) }
}

function Test-RelayHasRoom([string]$baseUrl, [string]$code) {
  try {
    $cts = New-Object System.Threading.CancellationTokenSource(450)
    $u = ($baseUrl.TrimEnd('/')) + "/room/has?code=" + [Uri]::EscapeDataString($code)
    $resp = $Http.GetAsync($u, $cts.Token).GetAwaiter().GetResult()
    if (-not $resp.IsSuccessStatusCode) { return $false }
    $obj = $jss.DeserializeObject(($resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()))
    if (-not $code) { return [bool]$obj["ok"] }
    return [bool]$obj["found"]
  } catch { return $false }
}

function Start-BuiltInLobbyHost {
  if ($script:builtInRooms.started) {
    if ($script:builtInRooms.owns) { return "builtin://local" }
    return ("http://127.0.0.1:" + $script:builtInRooms.port)
  }
  if (Test-RelayHasRoom "http://127.0.0.1:45888" "") {
    $script:builtInRooms.started = $true
    $script:builtInRooms.owns = $false
    $script:builtInRooms.port = 45888
    return "http://127.0.0.1:45888"
  }
  $listener = $null
  try {
    $listener = New-Object System.Net.Sockets.TcpListener([Net.IPAddress]::Any, 45888)
    $listener.Start()
  } catch {
    try {
      $listener = New-Object System.Net.Sockets.TcpListener([Net.IPAddress]::Any, 0)
      $listener.Start()
    } catch { $listener = $null }
  }
  $script:builtInRooms.started = $true
  $script:builtInRooms.owns = $true
  if ($null -eq $listener) { return "builtin://local" }
  $script:builtInRooms.port = ([Net.IPEndPoint]$listener.LocalEndpoint).Port
  try {
    $rs = [RunspaceFactory]::CreateRunspace()
    $rs.Open()
    $rs.SessionStateProxy.SetVariable("Listener", $listener)
    $rs.SessionStateProxy.SetVariable("Shared", $script:builtInRooms)
    $ps = [PowerShell]::Create()
    $ps.Runspace = $rs
    [void]$ps.AddScript({
      Add-Type -AssemblyName System.Web.Extensions
      $jssLocal = New-Object System.Web.Script.Serialization.JavaScriptSerializer
      $jssLocal.MaxJsonLength = 8388608
      $rooms = $Shared.rooms
      while ($true) {
        try {
          if (-not $Listener.Pending()) { Start-Sleep -Milliseconds 15; continue }
          $c = $Listener.AcceptTcpClient()
          try {
            $st = $c.GetStream()
            $hb = New-Object System.Collections.Generic.List[byte]
            $ms = 0
            while ($true) {
              $b = $st.ReadByte()
              if ($b -eq -1) { break }
              $hb.Add([byte]$b)
              if (($ms -eq 0 -or $ms -eq 2) -and $b -eq 13) { $ms++ }
              elseif (($ms -eq 1 -or $ms -eq 3) -and $b -eq 10) { $ms++ }
              else { $ms = 0 }
              if ($ms -eq 4 -or $hb.Count -gt 32768) { break }
            }
            $ht = [Text.Encoding]::ASCII.GetString($hb.ToArray())
            $lns = $ht -split "`r`n"
            $p0 = ($lns[0] -split ' ')
            $mth = $(if ($p0.Length -gt 0) { $p0[0].ToUpperInvariant() } else { "GET" })
            $rawT = $(if ($p0.Length -gt 1) { $p0[1] } else { "/" })
            $pq = $rawT -split '\?', 2
            $path = $pq[0]; $qs = $(if ($pq.Length -gt 1) { $pq[1] } else { "" })
            $cLen = 0
            foreach ($ln in $lns) { if ($ln -match '^Content-Length:\s*(\d+)') { $cLen = [int]$matches[1] } }
            $body = ""
            if ($cLen -gt 0 -and $cLen -lt 524288) {
              $buf = New-Object byte[] $cLen; $r = 0
              while ($r -lt $cLen) { $n = $st.Read($buf, $r, $cLen - $r); if ($n -le 0) { break }; $r += $n }
              $body = [Text.Encoding]::UTF8.GetString($buf, 0, $r)
            }
            $respObj = $null; $codeNum = 200
            [System.Threading.Monitor]::Enter($Shared)
            try {
              $now = [DateTime]::UtcNow
              foreach ($rm in $rooms.Values) {
                $dead = @()
                foreach ($pk in @($rm.peers.Keys)) { if (($now - $rm.peers[$pk].lastSeenUtc).TotalSeconds -gt 22) { $dead += $pk } }
                foreach ($dp in $dead) { $rm.peers.Remove($dp) }
              }
              if ($path -eq "/health") { $respObj = @{ ok = $true; rooms = $rooms.Count; maxPlayers = 8 } }
              elseif ($path -eq "/room/has") {
                $chk = $(if ($qs -match '(?:^|&)code=([^&]+)') { ([Uri]::UnescapeDataString($matches[1])).Trim().ToUpperInvariant() -replace '[^A-Z0-9\-_]', '' } else { "" })
                $fnd = ($chk -and $rooms.ContainsKey($chk) -and $rooms[$chk].peers.Count -gt 0)
                $respObj = @{ ok = $true; found = $fnd }
              } elseif ($mth -eq "OPTIONS") {
                $hdr = "HTTP/1.1 204 No Content`r`nAccess-Control-Allow-Origin: *`r`nAccess-Control-Allow-Methods: GET, POST, OPTIONS`r`nAccess-Control-Allow-Headers: Content-Type`r`nContent-Length: 0`r`nConnection: close`r`n`r`n"
                $hbOut = [Text.Encoding]::ASCII.GetBytes($hdr); $st.Write($hbOut, 0, $hbOut.Length); $respObj = $null
              } else {
                $req = $(if ($body) { $jssLocal.DeserializeObject($body) } else { @{} })
                $rc = ([string]$req["roomCode"]).Trim().ToUpperInvariant() -replace '[^A-Z0-9\-_]', ''
                if ($rc.Length -gt 16) { $rc = $rc.Substring(0, 16) }
                $pidStr = ([string]$req["peerId"]).Trim()
                if ($path -eq "/room/leave") {
                  if ($rc -and $rooms.ContainsKey($rc)) { $rooms[$rc].peers.Remove($pidStr) }
                  $respObj = @{ ok = $true }
                } elseif ($path -eq "/room/sync") {
                  if (-not $rc -or -not $pidStr) { $codeNum = 400; $respObj = @{ ok = $false; error = "Missing roomCode or peerId" } }
                  else {
                    if (-not $rooms.ContainsKey($rc)) { $rooms[$rc] = @{ peers = @{}; messages = [System.Collections.ArrayList]::new() } }
                    $rm = $rooms[$rc]
                    if (-not $rm.peers.ContainsKey($pidStr) -and $rm.peers.Count -ge 8) { $respObj = @{ ok = $false; full = $true; error = "Lobby '$rc' is full (8/8)!" } }
                    else {
                      $cn = ([string]$req["chibiName"]).Trim(); if (-not $cn) { $cn = "chibi" }; if ($cn.Length -gt 18) { $cn = $cn.Substring(0, 18) }
                      $rm.peers[$pidStr] = @{
                        peerId = $pidStr; chibiName = $cn; interestPack = [string]$req["interestPack"];
                        mood = [string]$req["mood"]; emote = [string]$req["emote"]; place = [string]$req["place"];
                        activity = [string]$req["activity"]; posU = $req["posU"]; miiProfile = $req["miiProfile"];
                        outfit = $req["outfit"]; bubbleText = ([string]$req["bubbleText"]).Trim(); bubbleId = [string]$req["bubbleId"];
                        lastSeenUtc = $now
                      }
                      if ($req["say"] -and $req["say"]["text"]) {
                        $stxt = ([string]$req["say"]["text"]).Trim(); if ($stxt.Length -gt 280) { $stxt = $stxt.Substring(0, 280) }
                        if ($stxt) {
                          $Shared.seq = [int]$Shared.seq + 1
                          [void]$rm.messages.Add(@{ id = "m_$($Shared.seq)"; ts = $now.ToString("o"); time = (Get-Date -Format "HH:mm:ss"); peerId = $pidStr; chibiName = $cn; targetPeerId = [string]$req["say"]["targetPeerId"]; isAuto = [bool]$req["say"]["isAuto"]; turn = [int]$req["say"]["turn"]; text = $stxt })
                          while ($rm.messages.Count -gt 40) { $rm.messages.RemoveAt(0) }
                        }
                      }
                      $others = @()
                      foreach ($pk in $rm.peers.Keys) {
                        if ($pk -eq $pidStr) { continue }
                        $cp = @{}; foreach ($k in $rm.peers[$pk].Keys) { if ($k -ne "lastSeenUtc") { $cp[$k] = $rm.peers[$pk][$k] } }
                        $others += $cp
                      }
                      $respObj = @{ ok = $true; roomCode = $rc; playerCount = $rm.peers.Count; maxPlayers = 8; peers = @($others); messages = $rm.messages.ToArray() }
                    }
                  }
                }
              }
            } finally { [System.Threading.Monitor]::Exit($Shared) }
            if ($null -ne $respObj) {
              $jb = [Text.Encoding]::UTF8.GetBytes(($jssLocal.Serialize($respObj)))
              $hdr = "HTTP/1.1 $codeNum OK`r`nAccess-Control-Allow-Origin: *`r`nContent-Type: application/json; charset=utf-8`r`nContent-Length: $($jb.Length)`r`nConnection: close`r`n`r`n"
              $hbOut = [Text.Encoding]::ASCII.GetBytes($hdr); $st.Write($hbOut, 0, $hbOut.Length); $st.Write($jb, 0, $jb.Length)
            }
          } catch {} finally { try { $c.Close() } catch {} }
        } catch { Start-Sleep -Milliseconds 40 }
      }
    })
    [void]$ps.BeginInvoke()

    $rsU = [RunspaceFactory]::CreateRunspace()
    $rsU.Open()
    $rsU.SessionStateProxy.SetVariable("Shared", $script:builtInRooms)
    $psU = [PowerShell]::Create()
    $psU.Runspace = $rsU
    [void]$psU.AddScript({
      try {
        $udp = New-Object System.Net.Sockets.UdpClient
        $udp.ExclusiveAddressUse = $false
        $udp.Client.SetSocketOption([Net.Sockets.SocketOptionLevel]::Socket, [Net.Sockets.SocketOptionName]::ReuseAddress, $true)
        $udp.Client.Bind((New-Object System.Net.IPEndPoint([Net.IPAddress]::Any, 45889)))
        while ($true) {
          $rem = New-Object System.Net.IPEndPoint([Net.IPAddress]::Any, 0)
          $dat = $udp.Receive([ref]$rem)
          $txt = [Text.Encoding]::UTF8.GetString($dat).Trim()
          if ($txt.StartsWith("AGY_FIND:")) {
            $code = ($txt.Substring(9)).Trim().ToUpperInvariant() -replace '[^A-Z0-9\-_]', ''
            $found = $false
            [System.Threading.Monitor]::Enter($Shared)
            try { if ($code -and $Shared.rooms.ContainsKey($code) -and $Shared.rooms[$code].peers.Count -gt 0) { $found = $true } }
            finally { [System.Threading.Monitor]::Exit($Shared) }
            if ($found) {
              $ack = [Text.Encoding]::UTF8.GetBytes(("AGY_HERE:" + $code + ":" + $Shared.port))
              [void]$udp.Send($ack, $ack.Length, $rem)
            }
          }
        }
      } catch {}
    })
    [void]$psU.BeginInvoke()
  } catch {}
  return "builtin://local"
}

function Find-LanLobby([string]$code) {
  if (Test-RelayHasRoom "http://127.0.0.1:45888" $code) { return "http://127.0.0.1:45888" }
  try {
    $udp = New-Object System.Net.Sockets.UdpClient
    $udp.EnableBroadcast = $true
    $udp.Client.ReceiveTimeout = 650
    $probe = [Text.Encoding]::UTF8.GetBytes("AGY_FIND:$code")
    [void]$udp.Send($probe, $probe.Length, (New-Object System.Net.IPEndPoint([Net.IPAddress]::Broadcast, 45889)))
    [void]$udp.Send($probe, $probe.Length, (New-Object System.Net.IPEndPoint([Net.IPAddress]::Loopback, 45889)))
    $deadline = [DateTime]::UtcNow.AddMilliseconds(700)
    while ([DateTime]::UtcNow -lt $deadline) {
      try {
        $rem = New-Object System.Net.IPEndPoint([Net.IPAddress]::Any, 0)
        $resp = $udp.Receive([ref]$rem)
        $txt = [Text.Encoding]::UTF8.GetString($resp).Trim()
        if ($txt.StartsWith("AGY_HERE:${code}:")) {
          $pNum = [int](($txt -split ':')[2])
          $udp.Close()
          return "http://$($rem.Address):$pNum"
        }
      } catch { break }
    }
    $udp.Close()
  } catch {}
  return ""
}

function Invoke-RelayPost([string]$relayBase, [string]$endpoint, $payloadObj) {
  $cleanBase = $relayBase.Trim().TrimEnd('/')
  if ($cleanBase -eq "builtin://local") {
    return Invoke-BuiltInRelayAction $endpoint "" $payloadObj
  }
  if ($cleanBase -notmatch '^https?://') { return @{ ok = $false; error = "Relay URL must start with http:// or https://" } }
  try {
    $json = $jss.Serialize($payloadObj)
    $sc = New-Object System.Net.Http.StringContent($json, [Text.Encoding]::UTF8, "application/json")
    $cts = New-Object System.Threading.CancellationTokenSource(3800)
    $resp = $Http.PostAsync("$cleanBase$endpoint", $sc, $cts.Token).GetAwaiter().GetResult()
    $txt = $resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $obj = $jss.DeserializeObject($txt)
    if ($obj) { return $obj }
    return @{ ok = $false; error = "Invalid relay response" }
  } catch {
    return @{ ok = $false; error = "Relay unreachable ($($_.Exception.Message)). Start relay-server.ps1 or enter a public Cloudflare Worker URL!" }
  }
}

function Build-LocalPeerPayload($worldSnap, $sayObj) {
  $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
  $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
  $prof = $mem["miiProfile"]
  $chibiName = $(if ($prof -and $prof["miiName"]) { ([string]$prof["miiName"]).Trim() } else { "agy" })
  if (-not $chibiName) { $chibiName = "agy" }
  $outfit = $mem["currentOutfit"]
  $lightOutfit = $(if ($outfit) {
    @{ cloakColor = [string]$outfit["cloakColor"]; trimColor = [string]$outfit["trimColor"]; hat = [string]$outfit["hat"]; accessory = [string]$outfit["accessory"]; eyeColor = [string]$outfit["eyeColor"] }
  } else { $null })

  $p = @{
    roomCode = [string]$script:roomState.roomCode
    peerId = [string]$script:roomState.peerId
    chibiName = [string]$chibiName
    interestPack = $(if ($cfg["interestPack"]) { [string]$cfg["interestPack"] } else { "gaming" })
    mood = $(if ($mem["mood"]) { [string]$mem["mood"] } else { "happy" })
    emote = $(if ($worldSnap -and $worldSnap["emote"]) { [string]$worldSnap["emote"] } else { "happy" })
    place = $(if ($worldSnap -and $worldSnap["place"]) { [string]$worldSnap["place"] } else { "porch" })
    activity = $(if ($worldSnap -and $worldSnap["activity"]) { [string]$worldSnap["activity"] } else { "hanging out" })
    posU = $(if ($worldSnap -and $worldSnap["posU"]) { $worldSnap["posU"] } else { @(0, 0.08, 1) })
    miiProfile = $prof
    outfit = $lightOutfit
    bubbleText = $(if ($worldSnap -and $worldSnap["bubbleText"]) { [string]$worldSnap["bubbleText"] } else { "" })
    bubbleId = $(if ($worldSnap -and $worldSnap["bubbleId"]) { [string]$worldSnap["bubbleId"] } else { "" })
  }
  if ($sayObj) { $p["say"] = $sayObj }
  return $p
}

function Join-MultiRoom([string]$relayUrl, [string]$roomCode, [bool]$autoChat = $true, [string]$mode = "") {
  $explicitUrl = $(if ($relayUrl) { $relayUrl.Trim().TrimEnd('/') } else { "" })
  if ($explicitUrl -eq "http://127.0.0.1:45888") { $explicitUrl = "" }
  $cfgRelay = ""
  try { $cfgRelay = ([string]($jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))["relayUrl"])).Trim().TrimEnd('/') } catch {}
  if ($cfgRelay -eq "http://127.0.0.1:45888") { $cfgRelay = "" }

  $m = ([string]$mode).Trim().ToLowerInvariant()
  $rc = ([string]$roomCode).Trim().ToUpperInvariant() -replace '[^A-Z0-9\-_]', ''
  if (-not $rc -or $m -eq "create") {
    if (-not $rc) {
      $chars = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"
      $rc = -join (1..5 | ForEach-Object { $chars[(Get-Random -Minimum 0 -Maximum $chars.Length)] })
    }
    if (-not $m) { $m = "create" }
  }
  if ($rc.Length -gt 16) { $rc = $rc.Substring(0, 16) }

  $cleanBase = $(if ($explicitUrl) { $explicitUrl } elseif ($cfgRelay) { $cfgRelay } else { [string]$script:roomState.defaultPublicRelayUrl })
  $hostMode = $(if ($cleanBase) { "custom" } else { "builtin" })

  if (-not $cleanBase) {
    if ($m -eq "join") {
      $cleanBase = Find-LanLobby $rc
      if (-not $cleanBase) {
        $script:roomState.connected = $false
        $script:roomState.roomCode = ""
        $script:roomState.lastError = "Lobby '$rc' was not found on this PC or Wi-Fi. Check the 5-character code, or open Advanced below if your friend is on another network."
        return @{ ok = $false; error = $script:roomState.lastError; state = (Get-StatePayload) }
      }
    } else {
      $cleanBase = Start-BuiltInLobbyHost
    }
  }

  $script:roomState.relayUrl = $cleanBase
  $script:roomState.hostMode = $hostMode
  $script:roomState.roomCode = $rc
  $script:roomState.autoChibiChat = [bool]$autoChat
  $script:roomState.seenMsgIds = @{}
  $script:roomState.greetedPeerIds = @{}
  $script:roomState.initializedRoomMsgs = $false
  $script:roomState.lastError = ""

  try {
    $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
    $cfg["relayUrl"] = $(if ($hostMode -eq "custom") { $cleanBase } else { "" })
    [IO.File]::WriteAllText($ConfigPath, $jss.Serialize($cfg), [Text.Encoding]::UTF8)
  } catch {}

  $payload = Build-LocalPeerPayload $null $null
  $res = Invoke-RelayPost $cleanBase "/room/sync" $payload
  if (-not $res["ok"]) {
    $script:roomState.connected = $false
    $script:roomState.roomCode = ""
    $script:roomState.peers = @()
    $script:roomState.lastError = [string]$res["error"]
    return @{ ok = $false; error = [string]$res["error"]; full = [bool]$res["full"]; state = (Get-StatePayload) }
  }

  $script:roomState.connected = $true
  $script:roomState.playerCount = [int]$res["playerCount"]
  $script:roomState.maxPlayers = $(if ($res["maxPlayers"]) { [int]$res["maxPlayers"] } else { 8 })
  $script:roomState.peers = $(if ($res["peers"]) { @($res["peers"]) } else { @() })
  $script:roomState.messages = $(if ($res["messages"]) { @($res["messages"]) } else { @() })
  foreach ($m in $script:roomState.messages) { $script:roomState.seenMsgIds[[string]$m["id"]] = $true }
  foreach ($pr in $script:roomState.peers) { $script:roomState.greetedPeerIds[[string]$pr["peerId"]] = $true }
  $script:roomState.initializedRoomMsgs = $true

  return @{
    ok = $true
    roomCode = $rc
    hostMode = $hostMode
    playerCount = $script:roomState.playerCount
    maxPlayers = $script:roomState.maxPlayers
    peers = @($script:roomState.peers)
    messages = @($script:roomState.messages)
    state = (Get-StatePayload)
  }
}

function Leave-MultiRoom {
  if ($script:roomState.connected -and $script:roomState.roomCode) {
    $null = Invoke-RelayPost $script:roomState.relayUrl "/room/leave" @{
      roomCode = $script:roomState.roomCode
      peerId = $script:roomState.peerId
    }
  }
  $script:roomState.connected = $false
  $script:roomState.roomCode = ""
  $script:roomState.playerCount = 0
  $script:roomState.peers = @()
  $script:roomState.messages = @()
  $script:roomState.seenMsgIds = @{}
  $script:roomState.greetedPeerIds = @{}
  return @{ ok = $true; state = (Get-StatePayload) }
}

function Sync-MultiRoom($worldSnap, $sayObj) {
  if (-not $script:roomState.connected -or -not $script:roomState.roomCode) {
    return @{ ok = $false; connected = $false; peers = @(); messages = @() }
  }
  $payload = Build-LocalPeerPayload $worldSnap $sayObj
  $res = Invoke-RelayPost $script:roomState.relayUrl "/room/sync" $payload
  if (-not $res["ok"]) {
    $script:roomState.lastError = [string]$res["error"]
    return @{ ok = $false; error = [string]$res["error"]; connected = $script:roomState.connected; peers = @($script:roomState.peers); messages = @($script:roomState.messages) }
  }
  $script:roomState.lastError = ""
  $script:roomState.playerCount = [int]$res["playerCount"]
  $script:roomState.maxPlayers = $(if ($res["maxPlayers"]) { [int]$res["maxPlayers"] } else { 8 })
  $script:roomState.peers = $(if ($res["peers"]) { @($res["peers"]) } else { @() })
  $script:roomState.messages = $(if ($res["messages"]) { @($res["messages"]) } else { @() })

  $topId = ""
  if ($script:roomState.messages.Count -gt 0) {
    $lastM = $script:roomState.messages[$script:roomState.messages.Count - 1]
    if ($lastM -is [System.Collections.IDictionary]) { $topId = [string]$lastM["id"] }
  }
  if ($topId -ne $script:roomState.lastRoomTopId) {
    $script:roomState.lastRoomTopId = $topId
    $script:roomState.lastRoomActivityUtc = [DateTime]::UtcNow
  }

  $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
  $hasNewPromptForAi = $false
  $sinceAiSec = ([DateTime]::UtcNow - $script:roomState.lastAiReplyUtc).TotalSeconds
  $sinceActivitySec = ([DateTime]::UtcNow - $script:roomState.lastRoomActivityUtc).TotalSeconds
  $peerStagger = 26 + ([Math]::Abs($script:roomState.peerId.GetHashCode()) % 9)
  if ($script:roomState.autoChibiChat -and (Has-AiBrain $cfg) -and $sinceAiSec -ge 16) {
    foreach ($m in $script:roomState.messages) {
      $mid = [string]$m["id"]
      if (-not $script:roomState.seenMsgIds.ContainsKey($mid)) {
        if ([string]$m["peerId"] -ne [string]$script:roomState.peerId -and (-not [bool]$m["isAuto"] -or [int]$m["turn"] -lt 8)) {
          $hasNewPromptForAi = $true
        }
      }
    }
    if (-not $hasNewPromptForAi) {
      foreach ($pr in $script:roomState.peers) {
        $pidK = [string]$pr["peerId"]
        if ($pidK -and -not $script:roomState.greetedPeerIds.ContainsKey($pidK)) {
          $hasNewPromptForAi = $true
          break
        }
      }
    }
    if (-not $hasNewPromptForAi -and $script:roomState.peers.Count -ge 1 -and $sinceAiSec -ge 28 -and $sinceActivitySec -ge $peerStagger) {
      $hasNewPromptForAi = $true
    }
  }

  return @{
    ok = $true
    connected = $true
    roomCode = $script:roomState.roomCode
    playerCount = $script:roomState.playerCount
    maxPlayers = $script:roomState.maxPlayers
    peers = @($script:roomState.peers)
    messages = @($script:roomState.messages)
    needsAiTick = $hasNewPromptForAi
  }
}

function Invoke-RoomChibiTick($worldSnap) {
  if (-not $script:roomState.connected -or -not $script:roomState.autoChibiChat) {
    return @{ ok = $true; spoke = $false }
  }
  $sinceAiSec = ([DateTime]::UtcNow - $script:roomState.lastAiReplyUtc).TotalSeconds
  if ($sinceAiSec -lt 16) {
    return @{ ok = $true; spoke = $false; cooldown = $true }
  }
  $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
  if (-not (Has-AiBrain $cfg)) { return @{ ok = $true; spoke = $false } }

  $targetMsg = $null
  foreach ($m in $script:roomState.messages) {
    $mid = [string]$m["id"]
    if (-not $script:roomState.seenMsgIds.ContainsKey($mid)) {
      $script:roomState.seenMsgIds[$mid] = $true
      if ([string]$m["peerId"] -ne [string]$script:roomState.peerId) {
        if (-not [bool]$m["isAuto"] -or [int]$m["turn"] -lt 8) {
          $targetMsg = $m
        }
      }
    }
  }

  $newJoinPeer = $null
  if (-not $targetMsg) {
    foreach ($pr in $script:roomState.peers) {
      $pidK = [string]$pr["peerId"]
      if ($pidK -and -not $script:roomState.greetedPeerIds.ContainsKey($pidK)) {
        $script:roomState.greetedPeerIds[$pidK] = $true
        $newJoinPeer = $pr
        break
      }
    }
  }

  $spontaneousPeer = $null
  $sinceActivitySec = ([DateTime]::UtcNow - $script:roomState.lastRoomActivityUtc).TotalSeconds
  if (-not $targetMsg -and -not $newJoinPeer -and $script:roomState.peers.Count -ge 1 -and $sinceAiSec -ge 28 -and $sinceActivitySec -ge 26) {
    $pIdx = Get-Random -Minimum 0 -Maximum $script:roomState.peers.Count
    $spontaneousPeer = $script:roomState.peers[$pIdx]
  }

  if (-not $targetMsg -and -not $newJoinPeer -and -not $spontaneousPeer) {
    return @{ ok = $true; spoke = $false }
  }

  $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
  $chibiName = $(if ($mem["miiProfile"] -and $mem["miiProfile"]["miiName"]) { ([string]$mem["miiProfile"]["miiName"]).Trim() } else { "agy" })
  if (-not $chibiName) { $chibiName = "agy" }
  $iPack = $(if ($cfg["interestPack"]) { [string]$cfg["interestPack"] } else { "gaming" })
  $notesText = (($mem["notes"] | Select-Object -First 4 | ForEach-Object { "- $_" }) -join "`n")
  $peerListStr = (($script:roomState.peers | ForEach-Object { "$($_.chibiName) (vibe: $($_.interestPack), mood: $($_.mood), at $($_.place))" }) -join ", ")
  $recentChatStr = (($script:roomState.messages | Select-Object -Last 6 | ForEach-Object { "$($_.chibiName): $($_.text)" }) -join "`n")

  $journalList = @($mem["journal"])
  $curiosityStr = ""
  if ($journalList.Count -gt 0) {
    $pickJ = @($journalList | Select-Object -First 3)
    $curiosityStr = ($pickJ | ForEach-Object {
      $jt = [string]$_["title"]
      $jf = ([string]$_["findings"]).Replace("`n", " ")
      if ($jf.Length -gt 110) { $jf = $jf.Substring(0, 107) + "..." }
      "- ${jt}: $jf"
    }) -join "`n"
  }
  $myPlace = $(if ($worldSnap -and $worldSnap["place"]) { [string]$worldSnap["place"] } else { "the globe" })
  $myAct = $(if ($worldSnap -and $worldSnap["activity"]) { [string]$worldSnap["activity"] } else { "hanging out" })

  $promptText = $(if ($targetMsg) {
    "Recent chat in the room:`n$recentChatStr`n`nYour friend '$($targetMsg.chibiName)' just said: `"$($targetMsg.text)`". Reply naturally like a real friend chatting (react honestly, add a fun thought or curiosity of your own, or ask a genuine follow-up — 1-2 short casual sentences as $chibiName)!"
  } elseif ($newJoinPeer) {
    "Your friend '$($newJoinPeer.chibiName)' (into $($newJoinPeer.interestPack)) just wandered onto your little planet while you're at $myPlace ($myAct)! Say hey casually like a real person happy to see their friend and bring up something fun or ask what they're up to."
  } else {
    "It's been chill and quiet at $myPlace while you're $myAct with '$($spontaneousPeer.chibiName)' (into $($spontaneousPeer.interestPack), currently at $($spontaneousPeer.place)). Start a genuine human-style conversation with them! Either share a surprising curiosity/rabbit-hole discovery from your journal or ask their opinion on something fun related to your vibe ($iPack) or what they're doing. 1-2 short natural sentences as $chibiName!"
  })

  $sys = @"
You are $chibiName, living on a tiny 3D desktop globe with friends. Vibe/hobbies: $iPack. Current mood: $($mem['mood']). Spot: $myPlace ($myAct).
Friends on the planet ($($script:roomState.playerCount)/8): $peerListStr
Your recent Field Journal curiosities & rabbit-hole finds:
$curiosityStr
Personality memories:
$notesText
STYLE RULES:
- Talk like a real curious human friend hanging out casually — natural phrasing, humor, genuine curiosity, zero robotic AI customer-support clichés ("As an AI", "That's fascinating! How can I help?", hashtags, emojis overload, or bullet points).
- Keep it to 1-2 conversational sentences (max 195 chars), plain text only, NO JSON or tags.
"@
  $contents = @( @{ role = "user"; parts = @( @{ text = $promptText } ) } )
  $reply = Invoke-AiChat $cfg $sys $contents $false
  if (-not $reply) { return @{ ok = $false; spoke = $false } }
  $reply = ($reply -replace '(?s)<<<ACTION\s*\{.*?\}\s*>>>', '' -replace '\s+', ' ').Trim()
  if ($reply.Length -gt 210) { $reply = $reply.Substring(0, 207) + "..." }
  if (-not $reply) { return @{ ok = $false; spoke = $false } }

  $script:roomState.lastAiReplyUtc = [DateTime]::UtcNow
  $script:roomState.lastRoomActivityUtc = [DateTime]::UtcNow
  $nextTurn = $(if ($targetMsg) { ([int]$targetMsg["turn"]) + 1 } else { 1 })
  $tPeer = $(if ($targetMsg) { [string]$targetMsg["peerId"] } elseif ($newJoinPeer) { [string]$newJoinPeer["peerId"] } else { [string]$spontaneousPeer["peerId"] })
  $sayRes = Sync-MultiRoom $worldSnap @{ text = $reply; targetPeerId = $tPeer; isAuto = $true; turn = $nextTurn }
  return @{
    ok = $true
    spoke = $true
    reply = $reply
    targetName = $(if ($targetMsg) { [string]$targetMsg["chibiName"] } elseif ($newJoinPeer) { [string]$newJoinPeer["chibiName"] } else { [string]$spontaneousPeer["chibiName"] })
    sync = $sayRes
  }
}

function Invoke-CrowdChatter($reqObj) {
  $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
  if (-not (Has-AiBrain $cfg)) { return @{ ok = $false } }
  $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
  $chibiA = $(if ($reqObj -and $reqObj["chibiName"]) { [string]$reqObj["chibiName"] } else { "agy" })
  $vibeA = $(if ($reqObj -and $reqObj["vibe"]) { [string]$reqObj["vibe"] } else { "curious" })
  $chibiB = $(if ($reqObj -and $reqObj["neighborName"]) { [string]$reqObj["neighborName"] } else { "friend" })
  $vibeB = $(if ($reqObj -and $reqObj["neighborVibe"]) { [string]$reqObj["neighborVibe"] } else { "chill" })
  $place = $(if ($reqObj -and $reqObj["place"]) { [string]$reqObj["place"] } else { "the globe" })
  $jList = @($mem["journal"])
  $jHint = ""
  if ($jList.Count -gt 0) {
    $pick = $jList[(Get-Random -Minimum 0 -Maximum ([Math]::Min(5, $jList.Count)))]
    $jHint = "Recent curiosity in $chibiA's journal: $($pick['title']) — $($pick['findings'])"
    if ($jHint.Length -gt 220) { $jHint = $jHint.Substring(0, 217) + "..." }
  }
  $sys = "Write a natural 2-line casual conversation between two friends living on a tiny planet: $chibiA (vibe: $vibeA) and $chibiB (vibe: $vibeB) bumping into each other at $place. Let them talk like real humans sharing a cool curiosity, teasing each other, or reacting warmly (NO robotic AI phrasing). Output ONLY two lines prefixed strictly as:`nA: <what $chibiA says, max 130 chars>`nB: <what $chibiB replies, max 130 chars>"
  $usr = $(if ($jHint) { $jHint } else { "They just ran into each other at $place — spark a quick genuine curiosity or hangout chat." })
  $raw = Invoke-AiChat $cfg $sys @( @{ role = "user"; parts = @( @{ text = $usr } ) } ) $false
  if (-not $raw) { return @{ ok = $false } }
  $raw = ($raw -replace '(?s)<<<ACTION\s*\{.*?\}\s*>>>', '').Trim()
  $lineA = ""; $lineB = ""
  foreach ($ln in ($raw -split "`r?`n")) {
    $t = $ln.Trim()
    if ($t -match '^A\s*:\s*(.+)$' -and -not $lineA) { $lineA = $matches[1].Trim() }
    elseif ($t -match '^B\s*:\s*(.+)$' -and -not $lineB) { $lineB = $matches[1].Trim() }
  }
  if (-not $lineA -or -not $lineB) { return @{ ok = $false } }
  if ($lineA.Length -gt 145) { $lineA = $lineA.Substring(0, 142) + "..." }
  if ($lineB.Length -gt 145) { $lineB = $lineB.Substring(0, 142) + "..." }
  return @{ ok = $true; lineA = $lineA; lineB = $lineB; neighborName = $chibiB }
}

function Send-HttpBytes($stream, [int]$code, [string]$ctype, [byte[]]$bytes) {
  $st = $(if ($code -eq 200) { "OK" } else { "Not Found" })
  $hdr = "HTTP/1.1 $code $st`r`nContent-Type: $ctype`r`nContent-Length: $($bytes.Length)`r`nCache-Control: no-store`r`nConnection: close`r`n`r`n"
  $hb = [Text.Encoding]::ASCII.GetBytes($hdr)
  $stream.Write($hb, 0, $hb.Length)
  if ($bytes.Length -gt 0) { $stream.Write($bytes, 0, $bytes.Length) }
  $stream.Flush()
}

function Parse-QueryDict([string]$qs) {
  $d = @{}
  if ([string]::IsNullOrEmpty($qs)) { return $d }
  foreach ($part in ($qs -split '&')) {
    if (-not $part) { continue }
    $idx = $part.IndexOf('=')
    if ($idx -ge 0) {
      $k = [Uri]::UnescapeDataString($part.Substring(0, $idx).Replace('+',' '))
      $v = [Uri]::UnescapeDataString($part.Substring($idx + 1).Replace('+',' '))
      $d[$k] = $v
    }
  }
  return $d
}

function Get-ThreeJsBytes {
  if ((Test-Path $ThreeCachePath) -and ((Get-Item $ThreeCachePath).Length -gt 100000)) {
    return [IO.File]::ReadAllBytes($ThreeCachePath)
  }
  $urls = @(
    "https://cdn.jsdelivr.net/npm/three@0.160.0/build/three.min.js",
    "https://cdnjs.cloudflare.com/ajax/libs/three.js/0.160.0/three.min.js",
    "https://unpkg.com/three@0.160.0/build/three.min.js"
  )
  foreach ($u in $urls) {
    try {
      $bytes = $Http.GetByteArrayAsync($u).GetAwaiter().GetResult()
      if ($bytes -and $bytes.Length -gt 100000) {
        [IO.File]::WriteAllBytes($ThreeCachePath, $bytes)
        return $bytes
      }
    } catch {}
  }
  return $null
}

$script:running = $true
$script:hadClient = $false
$script:startedUtc = [DateTime]::UtcNow
$script:lastBeatUtc = [DateTime]::UtcNow

if ($SmokeTest) {
  $stJson = $jss.Serialize((Get-StatePayload))
  $spJson = $jss.Serialize((Get-SpotifyNowPlaying))
  $null = Equip-WardrobeId "classic_midnight"
  $listener.Stop()
  Write-Output ("SMOKE_OK port=$BoundPort stLen=$($stJson.Length) sp=$spJson")
  exit 0
}

Start-AppWindow $AppUrl

while ($script:running) {
  if ($listener.Pending()) {
    $client = $listener.AcceptTcpClient()
    try {
      $client.ReceiveTimeout = 8000
      $client.SendTimeout = 12000
      $stream = $client.GetStream()

      $hBytes = New-Object System.Collections.Generic.List[byte]
      $mState = 0
      while ($true) {
        $b = $stream.ReadByte()
        if ($b -eq -1) { break }
        $hBytes.Add([byte]$b)
        if (($mState -eq 0 -or $mState -eq 2) -and $b -eq 13) { $mState++ }
        elseif (($mState -eq 1 -or $mState -eq 3) -and $b -eq 10) { $mState++ }
        else { $mState = 0 }
        if ($mState -eq 4 -or $hBytes.Count -gt 65536) { break }
      }

      if ($hBytes.Count -gt 0) {
        $hText = [Text.Encoding]::ASCII.GetString($hBytes.ToArray())
        $lines = $hText -split "`r`n"
        $parts = $lines[0] -split ' '
        $method = $parts[0].ToUpperInvariant()
        $rawUrl = $parts[1]
        $cLen = 0
        foreach ($ln in $lines) {
          if ($ln -match '(?i)^Content-Length:\s*(\d+)') { $cLen = [int]$Matches[1] }
        }
        $body = ""
        if ($cLen -gt 0 -and $cLen -lt 2097152) {
          $buf = New-Object byte[] $cLen
          $read = 0
          while ($read -lt $cLen) {
            $n = $stream.Read($buf, $read, $cLen - $read)
            if ($n -le 0) { break }
            $read += $n
          }
          $body = [Text.Encoding]::UTF8.GetString($buf, 0, $read)
        }

        $path = $rawUrl
        $qs = ""
        $qi = $rawUrl.IndexOf('?')
        if ($qi -ge 0) { $path = $rawUrl.Substring(0, $qi); $qs = $rawUrl.Substring($qi + 1) }
        $q = Parse-QueryDict $qs

        $script:hadClient = $true
        $script:lastBeatUtc = [DateTime]::UtcNow

        switch ($path) {
          { $_ -eq "/" -or $_ -eq "/index.html" } {
            $htmlBytes = [IO.File]::ReadAllBytes($HtmlPath)
            Send-HttpBytes $stream 200 "text/html; charset=utf-8" $htmlBytes
            break
          }
          "/three.min.js" {
            $tb = Get-ThreeJsBytes
            if ($tb) {
              Send-HttpBytes $stream 200 "application/javascript; charset=utf-8" $tb
            } else {
              Send-HttpBytes $stream 404 "application/javascript" ([Text.Encoding]::UTF8.GetBytes("// three fallback"))
            }
            break
          }
          "/api/img" {
            $iu = ([string]$q["url"]).Trim()
            if ($iu -match '^http://') { $iu = 'https://' + $iu.Substring(7) }
            if ($iu -match '^https://') {
              try {
                $resp = $Http.GetAsync($iu).GetAwaiter().GetResult()
                if ($resp.IsSuccessStatusCode) {
                  $ib = $resp.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
                  $ct = $(if ($resp.Content.Headers.ContentType) { $resp.Content.Headers.ContentType.ToString() } else { "image/png" })
                  Send-HttpBytes $stream 200 $ct $ib
                  break
                }
              } catch {}
            }
            Send-HttpBytes $stream 404 "text/plain" ([Text.Encoding]::UTF8.GetBytes("Not found"))
            break
          }
          "/api/ping" {
            Send-HttpBytes $stream 200 "application/json" ([Text.Encoding]::UTF8.GetBytes('{"ok":true,"pong":true}'))
            break
          }
          "/api/heartbeat" {
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json" ([Text.Encoding]::UTF8.GetBytes('{"ok":true}'))
            break
          }
          "/api/events" {
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "text/event-stream; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes("retry: 15000`n: ok`n`n"))
            break
          }
          "/api/close" {
            Send-HttpBytes $stream 200 "application/json" ([Text.Encoding]::UTF8.GetBytes('{"ok":true}'))
            $script:running = $false
            break
          }
          "/api/state" {
            $json = $jss.Serialize((Get-StatePayload))
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($json))
            break
          }
          "/api/config" {
            $reqObj = $jss.DeserializeObject($body)
            $cfg = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
            if ($null -ne $reqObj["apiKey"]) { $cfg["apiKey"] = ([string]$reqObj["apiKey"]).Trim() }
            if ($null -ne $reqObj["model"]) { $cfg["model"] = ([string]$reqObj["model"]).Trim() }
            if ($null -ne $reqObj["autonomySeconds"]) { $cfg["autonomySeconds"] = [int]$reqObj["autonomySeconds"] }
            if ($null -ne $reqObj["aiProvider"]) { $cfg["aiProvider"] = ([string]$reqObj["aiProvider"]).Trim() }
            if ($null -ne $reqObj["localBaseUrl"]) { $cfg["localBaseUrl"] = ([string]$reqObj["localBaseUrl"]).Trim() }
            if ($null -ne $reqObj["localModel"]) { $cfg["localModel"] = ([string]$reqObj["localModel"]).Trim() }
            if ($null -ne $reqObj["weatherCity"]) { $cfg["weatherCity"] = ([string]$reqObj["weatherCity"]).Trim() }
            if ($null -ne $reqObj["interestPack"]) { $cfg["interestPack"] = ([string]$reqObj["interestPack"]).Trim() }
            if ($null -ne $reqObj["interests"]) {
              $normInts = Normalize-InterestsList $reqObj["interests"] $(if ($cfg["interestPack"]) { [string]$cfg["interestPack"] } else { "gaming" })
              $cfg["interests"] = @($normInts)
              $cfg["interestPack"] = ($normInts -join ", ")
            }
            if ($null -ne $reqObj["crowdRoam"]) { $cfg["crowdRoam"] = [bool]$reqObj["crowdRoam"] }
            if ($null -ne $reqObj["voiceBlips"]) { $cfg["voiceBlips"] = [bool]$reqObj["voiceBlips"] }
            [IO.File]::WriteAllText($ConfigPath, $jss.Serialize($cfg), [Text.Encoding]::UTF8)
            $json = $jss.Serialize((Get-StatePayload))
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($json))
            break
          }
          "/api/local/models" {
            $p = $(if ($q["provider"]) { [string]$q["provider"] } else { "ollama" })
            $u = $(if ($q["url"]) { [string]$q["url"] } else { "http://localhost:11434" })
            $res = Get-LocalAiModels $p $u
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/weather" {
            $city = ([string]$q["city"]).Trim()
            if (-not $city) {
              $cfgW = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
              $city = [string]$cfgW["weatherCity"]
            } else {
              $cfgW = $jss.DeserializeObject([IO.File]::ReadAllText($ConfigPath, [Text.Encoding]::UTF8))
              $cfgW["weatherCity"] = $city
              [IO.File]::WriteAllText($ConfigPath, $jss.Serialize($cfgW), [Text.Encoding]::UTF8)
            }
            $res = Get-LiveWeather $city
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/todo" {
            $reqObj = $(if ($body) { $jss.DeserializeObject($body) } else { @{} })
            $res = Invoke-TodoAction ([string]$reqObj["cmd"]) ([string]$reqObj["text"]) ([string]$reqObj["id"]) ([string]$reqObj["listId"])
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/calendar" {
            $reqObj = $(if ($body) { $jss.DeserializeObject($body) } else { @{} })
            $res = Invoke-CalendarAction ([string]$reqObj["cmd"]) $reqObj
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/room/join" {
            $reqObj = $(if ($body) { $jss.DeserializeObject($body) } else { @{} })
            $autoC = $(if ($null -ne $reqObj["autoChibiChat"]) { [bool]$reqObj["autoChibiChat"] } else { $true })
            $res = Join-MultiRoom ([string]$reqObj["relayUrl"]) ([string]$reqObj["roomCode"]) $autoC ([string]$reqObj["mode"])
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/room/leave" {
            $res = Leave-MultiRoom
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/room/sync" {
            $reqObj = $(if ($body) { $jss.DeserializeObject($body) } else { @{} })
            $res = Sync-MultiRoom $reqObj $null
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/room/say" {
            $reqObj = $(if ($body) { $jss.DeserializeObject($body) } else { @{} })
            $txt = ([string]$reqObj["text"]).Trim()
            if ($txt) {
              $res = Sync-MultiRoom $reqObj["worldSnap"] @{ text = $txt; targetPeerId = [string]$reqObj["targetPeerId"]; isAuto = $false; turn = 0 }
            } else {
              $res = @{ ok = $false; error = "Empty message" }
            }
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/room/chibi-tick" {
            $reqObj = $(if ($body) { $jss.DeserializeObject($body) } else { @{} })
            $res = Invoke-RoomChibiTick $reqObj
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/room/auto" {
            $reqObj = $(if ($body) { $jss.DeserializeObject($body) } else { @{} })
            $script:roomState.autoChibiChat = [bool]$reqObj["enabled"]
            $res = @{ ok = $true; autoChibiChat = $script:roomState.autoChibiChat; state = (Get-StatePayload) }
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/crowd/chatter" {
            $reqObj = $(if ($body) { $jss.DeserializeObject($body) } else { @{} })
            $res = Invoke-CrowdChatter $reqObj
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/memory" {
            $reqObj = $jss.DeserializeObject($body)
            $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
            if ($null -ne $reqObj["notes"]) { $mem["notes"] = $reqObj["notes"] }
            if ($null -ne $reqObj["score"]) { $mem["score"] = $reqObj["score"] }
            $mem["lastSeenUtc"] = [DateTime]::UtcNow.ToString("o")
            [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
            Send-HttpBytes $stream 200 "application/json" ([Text.Encoding]::UTF8.GetBytes('{"ok":true}'))
            break
          }
          "/api/shortcut" {
            $json = To-Json (New-DesktopShortcut)
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($json))
            break
          }
          "/api/startup" {
            $reqObj = $jss.DeserializeObject($body)
            $en = [bool]$reqObj["enable"]
            $json = To-Json (Set-WindowsStartup $en)
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($json))
            break
          }
          "/api/open-url" {
            $u = [string]$q["url"]
            if ($u -match '^https?://') { Start-Process $u | Out-Null }
            Send-HttpBytes $stream 200 "application/json" ([Text.Encoding]::UTF8.GetBytes('{"ok":true}'))
            break
          }
          "/api/market" {
            $res = Lookup-MarketItem ([string]$q["game"]) ([string]$q["q"])
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
            break
          }
          "/api/higherlower" {
            $res = New-HigherLowerRound ([string]$q["genre"]) ([string]$q["exclude"])
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
            break
          }
          "/api/autonomy" {
            $reason = $(if ($q["reason"]) { [string]$q["reason"] } else { "timer" })
            $res = Invoke-AutonomousPulse $reason
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/wardrobe" {
            $reqObj = $jss.DeserializeObject($body)
            if ($reqObj["wearId"]) {
              $eq = Equip-WardrobeId ([string]$reqObj["wearId"])
              $res = @{ ok = $true; equipped = $eq; state = (Get-StatePayload) }
              Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
            } else {
              Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize((Get-StatePayload))))
            }
            break
          }
          "/api/mii" {
            $reqObj = $jss.DeserializeObject($body)
            $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
            $savedList = New-Object System.Collections.ArrayList
            if ($mem["savedMiis"]) {
              foreach ($mItem in $mem["savedMiis"]) { [void]$savedList.Add($mItem) }
            }
            if ($reqObj["reset"]) {
              if ($mem.ContainsKey("miiProfile")) { $mem.Remove("miiProfile") }
              [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
              $res = @{ ok = $true; reset = $true; state = (Get-StatePayload) }
              Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
              break
            }
            if ($reqObj["activateId"]) {
              $aid = [string]$reqObj["activateId"]
              $foundMii = $null
              foreach ($mItem in $savedList) {
                if ([string]$mItem["id"] -eq $aid) { $foundMii = $mItem; break }
              }
              if ($foundMii) {
                $foundMii["customized"] = $true
                $mem["miiProfile"] = $foundMii
                if ($foundMii["shirtColor"] -and ([string]$foundMii["shirtColor"] -match '^#[0-9a-fA-F]{6}$')) {
                  if (-not $mem["currentOutfit"]) { $mem["currentOutfit"] = (Get-DefaultWardrobe)[0] }
                  $mem["currentOutfit"]["cloakColor"] = [string]$foundMii["shirtColor"]
                }
                [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
                $res = @{ ok = $true; miiProfile = $foundMii; state = (Get-StatePayload) }
              } else {
                $res = @{ ok = $false; error = "Mii not found"; state = (Get-StatePayload) }
              }
              Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
              break
            }
            if ($reqObj["deleteId"]) {
              $did = [string]$reqObj["deleteId"]
              for ($idx = $savedList.Count - 1; $idx -ge 0; $idx--) {
                if ([string]$savedList[$idx]["id"] -eq $did) { $savedList.RemoveAt($idx) }
              }
              $mem["savedMiis"] = $savedList.ToArray()
              [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
              $res = @{ ok = $true; state = (Get-StatePayload) }
              Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
              break
            }
            $prof = $(if ($reqObj["profile"]) { $reqObj["profile"] } else { $reqObj })
            $saveAsNew = [bool]$reqObj["saveAsNew"]
            # Preserve existing active Mii in roster before adding a new slot
            if ($mem["miiProfile"] -and $savedList.Count -eq 0) {
              $prevM = $mem["miiProfile"]
              if (-not $prevM["id"]) { $prevM["id"] = "mii_starter" }
              [void]$savedList.Add($prevM)
            }
            $rawNm = $(if ($prof["miiName"]) { ([string]$prof["miiName"]).Trim() } else { "agy" })
            if (-not $rawNm) { $rawNm = "agy" }
            if ($rawNm.Length -gt 18) { $rawNm = $rawNm.Substring(0, 18) }
            $prof["miiName"] = $rawNm
            $prof["customized"] = $true
            if ($saveAsNew -or -not $prof["id"]) {
              $prof["id"] = "mii_" + ([Guid]::NewGuid().ToString("N").Substring(0, 8))
            }
            $updatedSlot = $false
            for ($idx = 0; $idx -lt $savedList.Count; $idx++) {
              if ([string]$savedList[$idx]["id"] -eq [string]$prof["id"]) {
                $savedList[$idx] = $prof
                $updatedSlot = $true
                break
              }
            }
            if (-not $updatedSlot) {
              [void]$savedList.Add($prof)
              while ($savedList.Count -gt 24) { $savedList.RemoveAt(0) }
            }
            $mem["savedMiis"] = $savedList.ToArray()
            $mem["miiProfile"] = $prof
            if ($prof["shirtColor"] -and ([string]$prof["shirtColor"] -match '^#[0-9a-fA-F]{6}$')) {
              if (-not $mem["currentOutfit"]) { $mem["currentOutfit"] = (Get-DefaultWardrobe)[0] }
              $mem["currentOutfit"]["cloakColor"] = [string]$prof["shirtColor"]
              if ($mem["wardrobe"] -and $mem["wardrobe"].Count -gt 0) {
                $mem["wardrobe"][0]["cloakColor"] = [string]$prof["shirtColor"]
              }
            }
            [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
            $res = @{ ok = $true; miiProfile = $prof; state = (Get-StatePayload) }
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
            break
          }
          "/api/music/play" {
            $mq = [string]$q["q"]
            if (-not $mq -and $body) {
              try { $mq = [string]($jss.DeserializeObject($body))["query"] } catch {}
            }
            $res = Resolve-InWorldSong $mq
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/spotify/auth-url" {
            $reqObj = $jss.DeserializeObject($body)
            $res = Start-SpotifyPKCE ([string]$reqObj["clientId"])
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
            break
          }
          "/api/spotify/callback" {
            $ok = Complete-SpotifyCallback ([string]$q["code"])
            $msgHtml = $(if ($ok) {
              "<html><body style='background:#f4f3ef;color:#19181d;font-family:Courier New,monospace;display:flex;align-items:center;justify-content:center;height:100vh;'><div style='border:2px solid #19181d;padding:24px 32px;text-align:center;'><h2>spotify linked!</h2><p>agy can now listen along & play music with you.<br/>you can close this browser tab.</p></div></body></html>"
            } else {
              "<html><body style='background:#f4f3ef;color:#19181d;font-family:Courier New,monospace;padding:40px;'><h3>could not complete spotify link — check your client id & redirect uri.</h3></body></html>"
            })
            Send-HttpBytes $stream 200 "text/html; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($msgHtml))
            break
          }
          "/api/spotify/now" {
            $res = Get-SpotifyNowPlaying
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
            break
          }
          "/api/spotify/action" {
            $reqObj = $jss.DeserializeObject($body)
            $res = Invoke-SpotifyAction ([string]$reqObj["cmd"]) ([string]$reqObj["query"])
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
            break
          }
          "/api/email/connect" {
            $reqObj = $jss.DeserializeObject($body)
            if ($null -ne $reqObj["remember"]) { $script:emailRememberSession = [bool]$reqObj["remember"] }
            $em = ([string]$reqObj["email"]).Trim()
            $pw = ([string]$reqObj["password"])
            $prv = ([string]$reqObj["provider"]).Trim().ToLowerInvariant()
            if (-not $em -or -not $pw) {
              $res = @{ ok = $false; error = "Enter both your email address and App Password!" }
              Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
              break
            }
            $pre = Get-EmailProviderPreset $prv $em
            if ($pre.provider -in @("gmail", "yahoo", "outlook") -or ($pw.Trim() -match '^([A-Za-z0-9]{4}\s+){3}[A-Za-z0-9]{4}$')) {
              $pw = ($pw -replace '\s+', '')
            }
            $ih = $(if ($reqObj["imapHost"]) { ([string]$reqObj["imapHost"]).Trim() } else { $pre.imapHost })
            $ip = $(if ($reqObj["imapPort"]) { [int]$reqObj["imapPort"] } else { $pre.imapPort })
            $sh = $(if ($reqObj["smtpHost"]) { ([string]$reqObj["smtpHost"]).Trim() } else { $pre.smtpHost })
            $sp = $(if ($reqObj["smtpPort"]) { [int]$reqObj["smtpPort"] } else { $pre.smtpPort })
            if (-not $ih -or -not $sh) {
              $res = @{ ok = $false; error = "Enter IMAP and SMTP server hostnames." }
              Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
              break
            }
            try {
              $testSess = Open-ImapSession $ih $ip $em $pw
              $null = Invoke-ImapCmd $testSess "SELECT INBOX"
              Close-ImapSession $testSess
              $acctObj = @{
                email = $em
                provider = $pre.provider
                authType = "password"
                imapHost = $ih
                imapPort = $ip
                smtpHost = $sh
                smtpPort = $sp
                encPass = (Protect-SecretString $pw)
              }
              Set-RamEmailAccount $acctObj
              $res = @{ ok = $true; state = (Get-StatePayload); inbox = (Fetch-EmailSummary $em 12) }
            } catch {
              $errMsg = [string]$_.Exception.Message
              if ($pre.provider -eq "gmail" -and $errMsg -match 'Authentication|Application-specific|Invalid credentials') {
                $errMsg += " — Gmail needs a 16-char Google App Password (myaccount.google.com/apppasswords)."
              } elseif ($pre.provider -eq "yahoo" -and $errMsg -match 'Authentication|LOGIN') {
                $errMsg += " — Yahoo Mail needs a generated Yahoo App Password."
              } elseif ($pre.provider -eq "outlook" -and $errMsg -match 'Authentication|LOGIN') {
                $errMsg += " — Personal Outlook.com accounts block basic passwords; use 'Link Outlook via Microsoft OAuth' instead!"
              }
              $res = @{ ok = $false; error = $errMsg }
            }
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
            break
          }
          "/api/email/oauth-url" {
            $reqObj = $jss.DeserializeObject($body)
            $res = Start-OutlookPKCE ([string]$reqObj["clientId"]) ([string]$reqObj["email"])
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize($res)))
            break
          }
          "/api/email/oauth-callback" {
            $ok = Complete-OutlookCallback ([string]$q["code"])
            $msgHtml = $(if ($ok) {
              "<html><body style='background:#f4f3ef;color:#19181d;font-family:Courier New,monospace;display:flex;align-items:center;justify-content:center;height:100vh;'><div style='border:2px solid #19181d;padding:24px 32px;text-align:center;'><h2>outlook connected!</h2><p>your chibi can now read, draft replies &amp; clear spam in outlook.<br/>you can close this browser tab.</p></div></body></html>"
            } else {
              "<html><body style='background:#f4f3ef;color:#19181d;font-family:Courier New,monospace;padding:40px;'><h3>could not complete outlook link — check your azure client id &amp; redirect uri.</h3></body></html>"
            })
            Send-HttpBytes $stream 200 "text/html; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($msgHtml))
            break
          }
          "/api/email/account" {
            $reqObj = $jss.DeserializeObject($body)
            if ($reqObj["disconnectAll"]) {
              $script:emailAccounts.Clear()
              $script:activeEmail = ""
              $script:outlookPendingOAuth = $null
            }
            if ($reqObj["activeEmail"]) { $script:activeEmail = ([string]$reqObj["activeEmail"]).Trim() }
            if ($null -ne $reqObj["autoSendReplies"]) { $script:emailAutoSendReplies = [bool]$reqObj["autoSendReplies"] }
            if ($null -ne $reqObj["rememberSession"]) { $script:emailRememberSession = [bool]$reqObj["rememberSession"] }
            if ($reqObj["removeEmail"]) {
              $rem = ([string]$reqObj["removeEmail"]).Trim().ToLowerInvariant()
              for ($idx = $script:emailAccounts.Count - 1; $idx -ge 0; $idx--) {
                if (([string]$script:emailAccounts[$idx]["email"]).ToLowerInvariant() -eq $rem) { $script:emailAccounts.RemoveAt($idx) }
              }
              if (([string]$script:activeEmail).ToLowerInvariant() -eq $rem) {
                $script:activeEmail = $(if ($script:emailAccounts.Count -gt 0) { [string]$script:emailAccounts[0]["email"] } else { "" })
              }
            }
            Save-EmailVault
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($jss.Serialize(@{ ok = $true; state = (Get-StatePayload) })))
            break
          }
          "/api/email/list" {
            $res = Fetch-EmailSummary ([string]$q["email"]) 12
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/email/clear-spam" {
            $reqObj = $(if ($body) { $jss.DeserializeObject($body) } else { @{} })
            $uList = $(if ($reqObj["uids"]) { @($reqObj["uids"]) } else { @() })
            $res = Clear-AccountSpam ([string]$reqObj["email"]) $uList
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/email/action" {
            $reqObj = $jss.DeserializeObject($body)
            $res = Invoke-AccountMessageAction ([string]$reqObj["cmd"]) ([string]$reqObj["uid"]) ([string]$reqObj["email"])
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/email/send" {
            $reqObj = $jss.DeserializeObject($body)
            $res = Send-AccountEmail ([string]$reqObj["to"]) ([string]$reqObj["subject"]) ([string]$reqObj["body"]) ([string]$reqObj["inReplyTo"]) ([string]$reqObj["uid"]) ([string]$reqObj["email"])
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/chat" {
            $reqObj = $jss.DeserializeObject($body)
            $res = Handle-ChatRequest $reqObj
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          "/api/journal/chat" {
            $reqObj = $jss.DeserializeObject($body)
            $res = Handle-JournalChat $reqObj
            $script:lastBeatUtc = [DateTime]::UtcNow
            Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes((To-Json $res)))
            break
          }
          default {
            Send-HttpBytes $stream 404 "text/plain" ([Text.Encoding]::UTF8.GetBytes("Not found"))
          }
        }
      }
    } catch {
      try {
        $errJson = To-Json @{ ok = $false; reply = "tiny hiccup on my server ($($_.Exception.Message))—try again!"; error = $_.Exception.Message }
        Send-HttpBytes $stream 200 "application/json; charset=utf-8" ([Text.Encoding]::UTF8.GetBytes($errJson))
      } catch {}
    } finally {
      $client.Close()
    }
  } else {
    Start-Sleep -Milliseconds 30
    $sinceStart = ([DateTime]::UtcNow - $script:startedUtc).TotalSeconds
    $sinceBeat = ([DateTime]::UtcNow - $script:lastBeatUtc).TotalSeconds
    if ((-not $script:hadClient -and $sinceStart -gt 120) -or ($script:hadClient -and $sinceBeat -gt 300)) {
      $script:running = $false
    }
  }
}

try {
  $mem = $jss.DeserializeObject([IO.File]::ReadAllText($MemoriesPath, [Text.Encoding]::UTF8))
  $mem["lastSeenUtc"] = [DateTime]::UtcNow.ToString("o")
  [IO.File]::WriteAllText($MemoriesPath, $jss.Serialize($mem), [Text.Encoding]::UTF8)
} catch {}
try { $null = Leave-MultiRoom } catch {}
try { $listener.Stop() } catch {}

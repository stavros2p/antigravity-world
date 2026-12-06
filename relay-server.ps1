param(
  [int]$Port = 45888,
  [string]$BindHost = "0.0.0.0",
  [int]$MaxPlayersPerRoom = 8,
  [switch]$SmokeTest
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Web.Extensions
$jss = New-Object System.Web.Script.Serialization.JavaScriptSerializer
$jss.MaxJsonLength = 8388608

$bindIp = if ($BindHost -eq "0.0.0.0" -or $BindHost -eq "*") { [System.Net.IPAddress]::Any } else { [System.Net.IPAddress]::Parse($BindHost) }
$listenerPort = if ($SmokeTest) { 0 } else { $Port }
$listener = [System.Net.Sockets.TcpListener]::new($bindIp, $listenerPort)
$listener.Start()
$BoundPort = ([System.Net.IPEndPoint]$listener.LocalEndpoint).Port

# Ephemeral RAM-only room store (no API keys, no passwords, auto-expires inactive peers after 20s)
$script:rooms = @{}
$script:msgSeq = 0

function To-Json($obj) { return $jss.Serialize($obj) }

function Clean-RoomCode([string]$code) {
  if ([string]::IsNullOrWhiteSpace($code)) { return "" }
  return (($code.Trim().ToUpperInvariant() -replace '[^A-Z0-9\-_]', '')).Substring(0, [math]::Min(16, ($code.Trim().ToUpperInvariant() -replace '[^A-Z0-9\-_]', '').Length))
}

function Prune-Rooms {
  $now = [DateTime]::UtcNow
  $deadRooms = @()
  foreach ($rc in @($script:rooms.Keys)) {
    $rm = $script:rooms[$rc]
    $deadPeers = @()
    foreach ($pidKey in @($rm.peers.Keys)) {
      $lastUtc = [DateTime]$rm.peers[$pidKey].lastSeenUtc
      if (($now - $lastUtc).TotalSeconds -gt 22) { $deadPeers += $pidKey }
    }
    foreach ($dp in $deadPeers) { $rm.peers.Remove($dp) }
    if ($rm.peers.Count -eq 0 -and ($now - [DateTime]$rm.updatedUtc).TotalMinutes -gt 10) {
      $deadRooms += $rc
    }
  }
  foreach ($dr in $deadRooms) { $script:rooms.Remove($dr) }
}

function Handle-RoomRequest([string]$method, [string]$path, [string]$body) {
  Prune-Rooms
  $req = @{}
  if ($body) {
    try { $req = $jss.DeserializeObject($body) } catch { return @{ ok = $false; error = "Invalid JSON" } }
  }

  if ($path -eq "/health") {
    return @{ ok = $true; rooms = $script:rooms.Count; maxPlayers = $MaxPlayersPerRoom; port = $BoundPort }
  }

  if ($path -eq "/room/sync" -and $method -eq "POST") {
    $rc = Clean-RoomCode ([string]$req["roomCode"])
    if (-not $rc) { return @{ ok = $false; error = "Missing roomCode" } }
    $peerId = ([string]$req["peerId"]).Trim()
    if (-not $peerId -or $peerId.Length -gt 64) { return @{ ok = $false; error = "Invalid peerId" } }

    if (-not $script:rooms.ContainsKey($rc)) {
      $script:rooms[$rc] = @{
        code = $rc
        createdUtc = [DateTime]::UtcNow
        updatedUtc = [DateTime]::UtcNow
        peers = @{}
        messages = New-Object System.Collections.ArrayList
      }
    }
    $rm = $script:rooms[$rc]
    if (-not $rm.peers.ContainsKey($peerId) -and $rm.peers.Count -ge $MaxPlayersPerRoom) {
      return @{ ok = $false; full = $true; error = "Room '$rc' is full ($MaxPlayersPerRoom/$MaxPlayersPerRoom chibis)!" }
    }

    $rm.updatedUtc = [DateTime]::UtcNow
    $chibiName = $(if ($req["chibiName"]) { ([string]$req["chibiName"]).Trim() } else { "chibi" })
    if ($chibiName.Length -gt 18) { $chibiName = $chibiName.Substring(0, 18) }

    $rm.peers[$peerId] = @{
      peerId = $peerId
      chibiName = $chibiName
      interestPack = $(if ($req["interestPack"]) { [string]$req["interestPack"] } else { "gaming" })
      mood = $(if ($req["mood"]) { [string]$req["mood"] } else { "happy" })
      emote = $(if ($req["emote"]) { [string]$req["emote"] } else { "happy" })
      place = $(if ($req["place"]) { [string]$req["place"] } else { "porch" })
      activity = $(if ($req["activity"]) { [string]$req["activity"] } else { "exploring" })
      posU = $(if ($req["posU"]) { $req["posU"] } else { @(0, 0.1, 1) })
      miiProfile = $req["miiProfile"]
      outfit = $req["outfit"]
      bubbleText = $(if ($req["bubbleText"]) { ([string]$req["bubbleText"]).Trim() } else { "" })
      bubbleId = $(if ($req["bubbleId"]) { [string]$req["bubbleId"] } else { "" })
      lastSeenUtc = [DateTime]::UtcNow
    }

    if ($req["say"] -and $req["say"]["text"]) {
      $sTxt = ([string]$req["say"]["text"]).Trim()
      if ($sTxt.Length -gt 280) { $sTxt = $sTxt.Substring(0, 280) }
      if ($sTxt) {
        $script:msgSeq++
        $msgItem = @{
          id = "m_$($script:msgSeq)"
          ts = ([DateTime]::UtcNow.ToString("o"))
          time = (Get-Date).ToString("HH:mm:ss")
          peerId = $peerId
          chibiName = $chibiName
          targetPeerId = $(if ($req["say"]["targetPeerId"]) { [string]$req["say"]["targetPeerId"] } else { "" })
          isAuto = [bool]$req["say"]["isAuto"]
          turn = $(if ($req["say"]["turn"]) { [int]$req["say"]["turn"] } else { 0 })
          text = $sTxt
        }
        [void]$rm.messages.Add($msgItem)
        while ($rm.messages.Count -gt 40) { $rm.messages.RemoveAt(0) }
      }
    }

    $otherPeers = @()
    foreach ($pk in $rm.peers.Keys) {
      if ($pk -ne $peerId) {
        $pObj = $rm.peers[$pk]
        $otherPeers += ,@{
          peerId = $pObj.peerId
          chibiName = $pObj.chibiName
          interestPack = $pObj.interestPack
          mood = $pObj.mood
          emote = $pObj.emote
          place = $pObj.place
          activity = $pObj.activity
          posU = $pObj.posU
          miiProfile = $pObj.miiProfile
          outfit = $pObj.outfit
          bubbleText = $pObj.bubbleText
          bubbleId = $pObj.bubbleId
        }
      }
    }
    $msgArr = @()
    foreach ($m in $rm.messages) { $msgArr += ,$m }

    return @{
      ok = $true
      roomCode = $rc
      playerCount = $rm.peers.Count
      maxPlayers = $MaxPlayersPerRoom
      peers = @($otherPeers)
      messages = @($msgArr)
    }
  }

  if ($path -eq "/room/leave" -and $method -eq "POST") {
    $rc = Clean-RoomCode ([string]$req["roomCode"])
    $peerId = ([string]$req["peerId"]).Trim()
    if ($rc -and $script:rooms.ContainsKey($rc)) {
      $script:rooms[$rc].peers.Remove($peerId)
    }
    return @{ ok = $true }
  }

  return @{ ok = $false; error = "Unknown endpoint" }
}

function Write-JsonResponse($stream, [int]$statusCode, $obj) {
  $json = To-Json $obj
  $bytes = [Text.Encoding]::UTF8.GetBytes($json)
  $statusText = $(if ($statusCode -eq 200) { "OK" } else { "Bad Request" })
  $hdr = "HTTP/1.1 $statusCode $statusText`r`nContent-Type: application/json; charset=utf-8`r`nAccess-Control-Allow-Origin: *`r`nAccess-Control-Allow-Methods: GET, POST, OPTIONS`r`nAccess-Control-Allow-Headers: Content-Type`r`nContent-Length: $($bytes.Length)`r`nConnection: close`r`n`r`n"
  $hBytes = [Text.Encoding]::ASCII.GetBytes($hdr)
  $stream.Write($hBytes, 0, $hBytes.Length)
  $stream.Write($bytes, 0, $bytes.Length)
}

if ($SmokeTest) {
  # Verify 8-player cap, chat broadcast, JSON round-trip, 9th rejection, and leave-then-join
  $h = Handle-RoomRequest "GET" "/health" ""
  $okCount = 0
  $peersOn8 = 0
  $msgsCount = 0
  for ($i = 1; $i -le 8; $i++) {
    $pl = @{ roomCode = "TEST-8"; peerId = "p$i"; chibiName = "chibi$i"; posU = @(0, 0.1, 1) }
    if ($i -eq 1) { $pl["say"] = @{ text = "hi from chibi1!"; isAuto = $true; turn = 1 } }
    $r = Handle-RoomRequest "POST" "/room/sync" (To-Json $pl)
    if ($r.ok) { $okCount++ }
    if ($i -eq 8) {
      $round = $jss.DeserializeObject((To-Json $r))
      $peersOn8 = $round["peers"].Count
      $msgsCount = $round["messages"].Count
    }
  }
  $r9 = Handle-RoomRequest "POST" "/room/sync" (To-Json @{ roomCode = "TEST-8"; peerId = "p9"; chibiName = "chibi9" })
  $lv = Handle-RoomRequest "POST" "/room/leave" (To-Json @{ roomCode = "TEST-8"; peerId = "p1" })
  $r9after = Handle-RoomRequest "POST" "/room/sync" (To-Json @{ roomCode = "TEST-8"; peerId = "p9"; chibiName = "chibi9" })
  $listener.Stop()
  if ($h.ok -and $okCount -eq 8 -and $peersOn8 -eq 7 -and $msgsCount -eq 1 -and -not $r9.ok -and $r9.full -and $lv.ok -and $r9after.ok -and $r9after.playerCount -eq 8) {
    Write-Output "RELAY_SMOKE_OK port=$BoundPort max=$MaxPlayersPerRoom joined=$okCount peersOn8=$peersOn8 msgs=$msgsCount rejected9th=true rejoin=$true"
    exit 0
  }
  Write-Error "RELAY_SMOKE_FAIL okCount=$okCount peersOn8=$peersOn8 msgs=$msgsCount r9=$(To-Json $r9)"
  exit 1
}

Write-Host "Antigravity World Room Relay running on http://${BindHost}:${BoundPort} (max $MaxPlayersPerRoom chibis per room, RAM-only)"
Write-Host "Tip: Share your LAN IP or expose port $BoundPort via 'cloudflared tunnel --url http://127.0.0.1:$BoundPort' for friends over the internet!"

while ($true) {
  if ($listener.Pending()) {
    $client = $listener.AcceptTcpClient()
    try {
      $client.ReceiveTimeout = 6000
      $client.SendTimeout = 8000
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
        if ($mState -eq 4 -or $hBytes.Count -gt 32768) { break }
      }
      if ($hBytes.Count -gt 0) {
        $hText = [Text.Encoding]::ASCII.GetString($hBytes.ToArray())
        $lines = $hText -split "`r`n"
        $parts = $lines[0] -split ' '
        $method = $parts[0].ToUpperInvariant()
        $path = ($parts[1] -split '\?')[0]
        if ($method -eq "OPTIONS") {
          $hdr = "HTTP/1.1 204 No Content`r`nAccess-Control-Allow-Origin: *`r`nAccess-Control-Allow-Methods: GET, POST, OPTIONS`r`nAccess-Control-Allow-Headers: Content-Type`r`nConnection: close`r`n`r`n"
          $hb = [Text.Encoding]::ASCII.GetBytes($hdr)
          $stream.Write($hb, 0, $hb.Length)
        } else {
          $cLen = 0
          foreach ($ln in $lines) { if ($ln -match '(?i)^Content-Length:\s*(\d+)') { $cLen = [int]$Matches[1] } }
          $body = ""
          if ($cLen -gt 0 -and $cLen -lt 524288) {
            $buf = New-Object byte[] $cLen
            $read = 0
            while ($read -lt $cLen) {
              $n = $stream.Read($buf, $read, $cLen - $read)
              if ($n -le 0) { break }
              $read += $n
            }
            $body = [Text.Encoding]::UTF8.GetString($buf, 0, $read)
          }
          $res = Handle-RoomRequest $method $path $body
          # PowerShell array unwrap protection for peers/messages
          $code = $(if ($res.ok -or $res.full) { 200 } else { 400 })
          Write-JsonResponse $stream $code $res
        }
      }
    } catch {} finally {
      try { $client.Close() } catch {}
    }
  } else {
    Start-Sleep -Milliseconds 12
  }
}

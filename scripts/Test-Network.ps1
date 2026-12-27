param([switch]$Headless, [switch]$Movement, [switch]$Combat,
    [ValidateSet('cn')][string]$HostRegion = 'cn')

$ErrorActionPreference = 'Stop'
$name = if ($Combat) { 'DuelCombo2' } elseif ($Movement) { 'DuelMovement' } else { 'NetworkTest' }
if ($Combat) { $Movement = $true }
$folder = Join-Path (Split-Path -Parent $PSScriptRoot) "Builds\$name"
$exe = Join-Path $folder "$name.exe"
if (!(Test-Path -LiteralPath $exe)) {
    if ($Combat) { throw 'In Unity run Tools > Networking > Build Windows Combat first.' }
    if ($Movement) { throw 'In Unity run Tools > Networking > Build Windows Movement first.' }
    throw 'In Unity run Tools > Networking > Build Windows Test first.'
}
$room = 'DuelTest-' + [guid]::NewGuid().ToString('N').Substring(0,12)

function Start-NetworkPeer([string]$role) {
    $log = Join-Path $folder "$room-$role.log"
    $flags = @('-networkRoom', $room, '-logFile', ('"' + $log + '"'))
    if ($Movement) {
        $flags += '-duelOnline'
        if ($Headless -and $Combat) { $flags += '-combatProbe' }
        elseif ($Headless) { $flags += '-movementProbe' }
    }
    if ($role -eq 'Host') { $flags += '-networkHost' }
    $flags += @('-networkRegion', $HostRegion.ToLowerInvariant())
    $options = @{ FilePath = $exe; WorkingDirectory = $folder; PassThru = $true }
    if ($Headless) {
        $flags += @('-batchmode','-nographics')
        $options.WindowStyle = 'Hidden'
    } else {
        $flags += @('-screen-fullscreen','0','-screen-width','800','-screen-height','450')
    }
    $process = Start-Process @options -ArgumentList $flags
    Write-Host "$role PID $($process.Id) log $log"
    return [pscustomobject]@{ Process = $process; Log = $log }
}

function Wait-NetworkLog($peer, [string]$pattern, [int]$timeoutSeconds = 65) {
    $limit = [DateTime]::UtcNow.AddSeconds($timeoutSeconds)
    do {
        if ($peer.Process.HasExited) { throw "Player exited. See $($peer.Log)" }
        if (Test-Path -LiteralPath $peer.Log) {
            $lines = Get-Content -LiteralPath $peer.Log -Encoding UTF8 -Tail 500
            $failure = $lines | Select-String 'Fusion 启动失败|Exception:|Failed to connect to NameServer' | Select-Object -Last 1
            if ($failure) { throw "$failure. See $($peer.Log)" }
            $result = $lines | Select-String $pattern | Select-Object -Last 1
            if ($result) { return $result.Line.Trim() }
        }
        Start-Sleep -Milliseconds 400
    } while ([DateTime]::UtcNow -lt $limit)
    throw "Timed out. See $($peer.Log)"
}

$server = $client = $null
try {
    $server = Start-NetworkPeer Host
    $ready = Wait-NetworkLog $server '\[Room\] Host ready'
    Write-Host $ready
    if ($ready -notmatch '\sregion=cn(\s|$)') { throw "Host did not connect to the China region (cn)." }
    if ($Movement) {
        Write-Host (Wait-NetworkLog $server '\[Duel\] spawned .*rate=60 role=P1')
    } else {
        Write-Host (Wait-NetworkLog $server '\[Room\] players=1 cubes=1')
    }
    $client = Start-NetworkPeer Client
    $ready = Wait-NetworkLog $client '\[Room\] Client ready'
    Write-Host $ready
    if ($ready -notmatch '\sregion=cn(\s|$)') { throw "Client did not connect to the China region (cn)." }
    if ($Movement) {
        Write-Host (Wait-NetworkLog $client '\[Duel\] spawned .*rate=60 role=P2')
        Write-Host (Wait-NetworkLog $server '\[Duel\] playing=True local=P1')
        Write-Host (Wait-NetworkLog $client '\[Duel\] playing=True local=P2')
        if ($Headless -and $Combat) {
            $results = foreach ($peer in @($server,$client)) {
                Wait-NetworkLog $peer '\[Fight\] rematch' -timeoutSeconds 120 | Out-Null
                $trace = Get-Content $peer.Log -Encoding UTF8
                foreach ($pattern in @('P1 Blocked Normal','P1 GuardBroken Normal','P2 Hit Kick',
                    'power .*level=1,0','P1 Hit Ultimate','P1 Hit Heavy','P1 Hit Kick','P1 Hit Roundhouse',
                    'P2 Hit Heavy .*combo=3 total=3440','P1 Hit Roundhouse .*combo=4 total=4848',
                    'P1 Hit Ultimate .*combo=4 total=5640',
                    'RoundEnded round=1 score=1-0','start round=2 score=1-0 hp=50000,50000 energy=0,0 .*level=1,0',
                    'MatchEnded round=2 score=2-0','rematch round=1 score=0-0 hp=50000,50000 energy=0,0 .*level=0,0')) {
                    if (!($trace -match $pattern)) { throw "Missing $pattern in $($peer.Log)" }
                }
                $events = $trace -match '\[Fight\] P[12] ' | ForEach-Object { $_ -replace ' energy=.*','' }
                if (($events | Group-Object | Where-Object Count -gt 1)) { throw 'Duplicate hit' }
                $end = $trace -match '\[Fight\] (RoundEnded|MatchEnded|rematch)'
                Write-Host ($end -join [Environment]::NewLine)
                ($events + $end) -join '|'
            }
            if ($results[0] -ne $results[1]) { throw 'Combat logs diverged' }
            Write-Host 'PASS combat, guard break, breakthrough, rounds, match and rematch'
            return
        }
        if ($Headless) {
            $poses = foreach ($peer in @($server, $client)) {
                Wait-NetworkLog $peer '\[Motion\] (3[1-9][0-9]|[4-9][0-9]{2}) P1=Idle' | Out-Null
                $trace = Get-Content -LiteralPath $peer.Log -Encoding UTF8
                foreach ($pattern in @('P1=Move,.* P2=Idle,1\.18,','P1=Idle,.* P2=Move,',
                    'P1=Jump,.* P2=Crouch,','P1=Crouch,.* P2=Jump,')) {
                    if (!($trace -match $pattern)) { throw "Missing motion $pattern in $($peer.Log)" }
                }
                $ended = $trace -match '\[Motion\] \d+ P1=Idle,.*,-1 P2=Idle,.*,1$'
                if (!$ended) { throw "Side switch failed: $($peer.Log)" }
                $ended[-1] -replace '^.*?P1=', 'P1='
            }
            if ($poses.Count -ne 2 -or $poses[0] -ne $poses[1]) { throw "Different final poses: $poses" }
            Write-Host "PASS movement, jump, crouch, side switch: $($poses[0])"
        }
        Write-Host "Connected $room - focus either window and use A/D, W, S."
        return
    }
    $pattern = '\[Room\] players=2 cubes=1 id=.+ position=.+'
    $first = Wait-NetworkLog $server $pattern
    $second = Wait-NetworkLog $client $pattern
    Write-Host "Host $first"
    Write-Host "Client $second"
    if ($first -ne $second) { throw 'Network ID or position differs across peers.' }
    Write-Host "PASS $room"
} finally {
    if ($Headless) {
        foreach ($peer in @($client, $server)) {
            if ($peer -and !$peer.Process.HasExited) { Stop-Process -InputObject $peer.Process }
        }
    }
}

<#
.SYNOPSIS
    Launches Dead Frequency for the presentation demo or for recording the backup video.

.DESCRIPTION
    Uses the builds in Builds/ (Dead Frequency -> Build -> Client / Dedicated Server).

    -Mode Server      Dedicated server in its own console window + two clients that join it.
                      Without -Bots the clients wait in the lobby so you can drive the demo by hand.
    -Mode Objectives  Host + client played by bots: they deliver orders, send the signals and evacuate.
                      Good for recording a full match for the backup video.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\DemoRun.ps1
    powershell -ExecutionPolicy Bypass -File tools\DemoRun.ps1 -Bots -MatchSeconds 120
    powershell -ExecutionPolicy Bypass -File tools\DemoRun.ps1 -Mode Objectives
#>
param(
    [ValidateSet('Server', 'Objectives')] [string] $Mode = 'Server',
    [switch] $Bots,
    [int] $MatchSeconds = 180,
    [int] $Port = 7777
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$clientDir = Join-Path $root 'Builds\Client'
$serverDir = Join-Path $root 'Builds\Server'
$client = Join-Path $clientDir 'DeadFrequency.exe'
$server = Join-Path $serverDir 'DeadFrequencyServer.exe'

if (-not (Test-Path $client)) { throw "Client build not found: $client (Dead Frequency -> Build -> Client)" }

$window = '-screen-fullscreen 0 -screen-width 1280 -screen-height 720'

function Start-Client([string] $arguments, [string] $log) {
    Start-Process -FilePath $client -WorkingDirectory $clientDir -ArgumentList "$arguments $window -logFile $log"
}

if ($Mode -eq 'Server') {
    if (-not (Test-Path $server)) { throw "Server build not found: $server (Dead Frequency -> Build -> Dedicated Server)" }

    # The console shows the server's status line every 15 s, worth showing on screen.
    $serverArgs = "-batchmode -nographics -server -port $Port -matchtime $MatchSeconds -logFile -"
    Start-Process -FilePath 'cmd.exe' -WorkingDirectory $serverDir -ArgumentList "/k title Dead Frequency server && DeadFrequencyServer.exe $serverArgs"
    Start-Sleep -Seconds 4

    $botArgs = if ($Bots) { '-bot -autoready' } else { '' }
    Start-Client "-join 127.0.0.1 -port $Port -name Alex -character 0 $botArgs" 'demo_client1.log'
    Start-Sleep -Seconds 3
    Start-Client "-join 127.0.0.1 -port $Port -name Sam -character 2 $botArgs" 'demo_client2.log'

    Write-Host "Server on port $Port, two clients joining."
    if (-not $Bots) { Write-Host "Pick characters and press READY in both windows: the server starts the match when everyone is ready." }
}
else {
    $common = "-bot -autoready -godmode -port $Port -matchtime $MatchSeconds"
    Start-Client "-host -name Alex -character 0 -autostart -minplayers 2 -testobjectives $common" 'demo_host.log'
    Start-Sleep -Seconds 4
    Start-Client "-join 127.0.0.1 -name Sam -character 2 $common" 'demo_client.log'
    Write-Host "Host + client with bots: they deliver orders, call the evac and should finish with VICTORY."
}

Write-Host "Logs: $clientDir\demo_*.log. Close the windows (and the server console) to stop."

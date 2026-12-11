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
    powershell -ExecutionPolicy Bypass -File tools\DemoRun.ps1 -Stop
#>
param(
    [ValidateSet('Server', 'Objectives')] [string] $Mode = 'Server',
    [switch] $Bots,
    [int] $MatchSeconds = 180,
    [int] $Port = 7777,
    [switch] $Stop
)

$ErrorActionPreference = 'Stop'

if ($Stop) {
    Get-Process DeadFrequency, DeadFrequencyServer -ErrorAction SilentlyContinue | Stop-Process -Force
    Write-Host 'Stopped the game and server processes.'
    return
}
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

    # The headless server writes to a log; a second window shows its [Server] lines (status every 15 s).
    $serverLog = Join-Path $serverDir 'server_demo.log'
    Remove-Item $serverLog -ErrorAction SilentlyContinue
    $serverProcess = Start-Process -FilePath $server -WorkingDirectory $serverDir -PassThru `
        -ArgumentList "-batchmode -nographics -server -port $Port -matchtime $MatchSeconds -logFile `"$serverLog`""
    $viewer = @"
`$host.UI.RawUI.WindowTitle = 'Dead Frequency server (port $Port)'
while (-not (Test-Path '$serverLog')) { Start-Sleep -Milliseconds 300 }
`$reader = New-Object IO.StreamReader([IO.File]::Open('$serverLog', 'Open', 'Read', 'ReadWrite'))
while (`$true) {
    `$line = `$reader.ReadLine()
    if (`$null -ne `$line) { if (`$line -like '[[]Server]*') { `$line } }
    elseif (Get-Process -Id $($serverProcess.Id) -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 300 }
    else { break }
}
'Server stopped. This window closes in 10 seconds.'
Start-Sleep -Seconds 10
"@
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($viewer))
    Start-Process -FilePath 'powershell.exe' -ArgumentList "-NoProfile -EncodedCommand $encoded"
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

Write-Host "Logs: $clientDir\demo_*.log. To stop everything: tools\DemoRun.ps1 -Stop"

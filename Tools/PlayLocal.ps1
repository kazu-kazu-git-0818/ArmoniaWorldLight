[CmdletBinding()]
param(
    [ValidateSet('ExpoHall','WideHall','ClubLivehouse')][string]$Venue = 'ExpoHall',
    [switch]$CheckOnly,
    [ValidatePattern('^\d{10}$')][string]$RoomId
)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$world = Join-Path $project ('Build\Worlds\' + $Venue + '.vrcw')

function Find-VRChat {
    $folders = @()
    foreach ($key in @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 438100',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 438100'
    )) {
        $entry = Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue
        if ($entry.InstallLocation) { $folders += $entry.InstallLocation }
    }

    $steamUser = Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue
    $steamRoots = @($steamUser.SteamPath, "${env:ProgramFiles(x86)}\Steam", "$env:ProgramFiles\Steam")
    foreach ($steam in ($steamRoots | Where-Object { $_ } | Select-Object -Unique)) {
        $folders += Join-Path $steam 'steamapps\common\VRChat'
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf -PathType Leaf) {
            foreach ($line in Get-Content -LiteralPath $vdf) {
                if ($line -match '^\s*"path"\s+"([^"]+)"') {
                    $library = $Matches[1].Replace('\\', '\')
                    $folders += Join-Path $library 'steamapps\common\VRChat'
                }
            }
        }
    }
    foreach ($folder in ($folders | Select-Object -Unique)) {
        $candidate = Join-Path $folder 'VRChat.exe'
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return (Get-Item -LiteralPath $candidate).FullName }
    }
    throw 'The Steam version of VRChat could not be found.'
}

try {
    $client = Find-VRChat
    if (!(Test-Path -LiteralPath $world -PathType Leaf)) { throw "Local world build not found: $world" }
    $stream = [IO.File]::OpenRead($world)
    try {
        $signature = New-Object byte[] 7
        if ($stream.Read($signature, 0, 7) -ne 7 -or [Text.Encoding]::ASCII.GetString($signature) -ne 'UnityFS') {
            throw "The local world file is not a Unity asset bundle: $world"
        }
    } finally { $stream.Dispose() }

    # Match the Worlds SDK desktop Build & Test URL including Unity's filename escaping.
    $room = $RoomId
    if (!$room) {
        $room = '{0:00000}{1:00000}' -f (Get-Random -Minimum 10000 -Maximum 100000), (Get-Random -Maximum 100000)
    }
    $localPath = [Uri]::EscapeDataString(([IO.Path]::GetFullPath($world)).Replace('\', '/'))
    $arguments = @("--url=create?roomId=$room&hidden=true&name=BuildAndRun&url=file:///$localPath",
        '--no-vr', '--enable-debug-gui', '--enable-sdk-log-levels', '--enable-udon-debug-logging')
    if ($CheckOnly) {
        Write-Output "Client: $client"
        Write-Output "World: $world"
        return
    }
    $process = Start-Process -FilePath $client -WorkingDirectory (Split-Path -Parent $client) -ArgumentList $arguments -PassThru
    Write-Output "Prism Live desktop test launched (PID $($process.Id), local room $room)."
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}

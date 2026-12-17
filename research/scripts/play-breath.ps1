# #131: try the breath prototype by feel. Start the script, then start PES6 yourself and play a match with your pad.
#   play-breath.ps1                 waits for the game, applies the "breath" patch of this branch's research/patches.json
#   play-breath.ps1 -K 150          drain multiplier in percent (default: the patch's own value)
#   play-breath.ps1 -Resume 12000   level (0 to 60000) at which sprinting comes back after running out of breath
#   play-breath.ps1 -Recovery 40    smallest meter gain per frame while out of breath
#   play-breath.ps1 -Revert         puts the original bytes back (the game keeps running)
# The game's own power bar shows the breath of the pad-controlled player of each side; it blinks when out
# of breath (a pass or shot charge still takes the bar). The patch lives in memory until the game closes. It fits the installed exe of patcher 1.48.0 only.
param([int]$K = 0, [int]$Resume = 0, [int]$Recovery = 0, [switch]$Revert)

$root = Split-Path $PSScriptRoot -Parent
$pes6r = Join-Path $root 'Pes6Research\bin\pes6r.exe'
$file = Join-Path $root 'patches.json'
if (-not (Test-Path $pes6r)) { throw "$pes6r not found: build research/Pes6Research first (dotnet build -c Release)" }
if ($Revert) { & $pes6r patch -File $file -Revert breath; exit $LASTEXITCODE }

function Set-Dword([int]$address, [int]$value) {
    $hex = ([BitConverter]::GetBytes($value) | ForEach-Object { $_.ToString('X2') }) -join ' '
    & $pes6r code -Address ('0x{0:X}' -f $address) -Hex $hex | Out-Null
}

Write-Host "Waiting for the game (start PES6 yourself)..."
while (-not (Get-Process PES6 -ErrorAction SilentlyContinue)) { Start-Sleep 2 }
Write-Host "Game found. Waiting for its code to be ready..."
# the sprint meter hook site reads as the game's own bytes once the code is unpacked
for ($i = 0; $i -lt 90; $i++) {
    $code = (& $pes6r code -Address 0x4CD6A4 -Length 7 2>&1) -join ' '
    if ($code -match '0F B6 0E 0F B6 56 FF') { break }
    Start-Sleep 2
}
Start-Sleep 10
& $pes6r patch -File $file -Apply breath
if ($K -gt 0) { Set-Dword 0xBC3448 $K }
if ($Resume -gt 0) { Set-Dword 0xBC344C $Resume }
if ($Recovery -gt 0) { Set-Dword 0xBC3454 $Recovery }
Write-Host "Done: it stays until you close the game. Revert: play-breath.ps1 -Revert"

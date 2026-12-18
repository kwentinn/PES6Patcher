#!/bin/bash
# Cramp (#134) pad test on PC 2: starts the game, applies Breath 1.49.0 (exe149-breath) and cramp4 at the title screen,
# then the HUD guide -GuideCramp (log research/Pes6Research/bin/hud-events.log). Usage: bash research/scripts/cramp/pad.sh [threshold %] [chance %]
th=${1:-100}; ch=${2:-100}
cd "$(dirname "$0")/../../.." || exit 1
P=research/Pes6Research/bin/pes6r.exe
hex() { printf '%02X %02X %02X %02X' $(($1&255)) $((($1>>8)&255)) 0 0; }
mode() { $P code -Address 0x3BECC60 -Length 1 2>/dev/null | cut -d' ' -f2; }
tasklist | grep -qi PES6.exe || powershell -NoProfile -Command "Start-Process -FilePath 'C:\Program Files (x86)\MagiPacks\Pro Evolution Soccer 6\PES6.exe' -WorkingDirectory 'C:\Program Files (x86)\MagiPacks\Pro Evolution Soccer 6'"
for i in $(seq 1 300); do m=$(mode); [ "$m" = "04" ] || [ "$m" = "05" ] || [ "$m" = "08" ] && break; sleep 1; done
echo "mode $(mode)"
$P patch -Apply exe149-breath && $P patch -Apply ${ENTRY:-cramp5} && $P code -Address 0xBC3300 -Hex "$(hex $th) $(hex $ch)"
$P hud -GuideCramp -Seconds 5400

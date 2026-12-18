#!/bin/bash
# Cramp (#134) in a real friendly match through the menus (real substitution limit), then "Rejouer ce match" to check the kick-off reset.
# Usage: [ENTRY=cramp4] bash research/scripts/cramp/comp.sh <log dir> <threshold %> <chance %> [minutes of the replayed match, default 3]
D=$1; th=$2; ch=$3; rep=${4:-3}; entry=${ENTRY:-cramp4}
cd "$(dirname "$0")/../../.." || exit 1
P=research/Pes6Research/bin/pes6r.exe; mkdir -p "$D"; L="$D/run.log"
hex() { printf '%02X %02X %02X %02X' $(($1&255)) $((($1>>8)&255)) 0 0; }
closegame() { powershell -NoProfile -Command 'Get-Process PES6 -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }; Start-Sleep 8; Get-Process PES6 -ErrorAction SilentlyContinue | Stop-Process -Force' > /dev/null 2>&1; }
b() { $P code -Address $1 -Length ${2:-1} 2>/dev/null | head -1 | cut -d' ' -f2-; }
i32() { $P dump -Address $1 -Length 4 2>/dev/null | tail -1 | sed 's/.*i32= *\(-\?[0-9]*\).*/\1/'; }
status() { echo "$(date +%T) state $(b 0x3BE0AA4) half $(b 0x3BE148C) timer $(i32 0x3A87258) limit $(b 0x3BE0953) subs $(b 0x3BE0A74 8) cramps $(i32 0xBC3308) forced $(i32 0xBC3320) nosub $(i32 0xBC3324) flags $(b 0xBC3340 64 | tr -d ' ' | sed 's/00//g')"; }
echo "== friendly France - England through the menus, entry $entry threshold $th chance $ch $(date +%T)" >> "$L"
mode() { b 0x3BECC60; }
if [ "$(tasklist | grep -ci PES6.exe)" = 1 ] && [ "$(mode)" = "08" ]; then echo "game already in a match" >> "$L"; else
  closegame
  timeout 400 $P startmatch -Home France -Away England >> "$L" 2>&1
  # on PC 2 a screen in mode 9 (black, after the match settings) waits for a key that startmatch does not send
  for i in 1 2 3; do [ "$(mode)" = "09" ] && { $P key -Scan 28 >> "$L" 2>&1; sleep 15; }; done
  [ "$(mode)" = "08" ] || { echo "no match (mode $(mode))" >> "$L"; closegame; exit 1; }
fi
until [ "$(b 0x3BE0AA4)" = "00" ] && [ "$(i32 0x3A87258)" -gt 0 ] 2>/dev/null; do sleep 2; done
$P patch -Apply exe149-breath >> "$L" 2>&1
$P patch -Apply speed-x2,$entry >> "$L" 2>&1
$P code -Address 0xBC3300 -Hex "$(hex $th) $(hex $ch)" >> "$L" 2>&1
$P dump -Address 0x3BCF558 -Length 0xD200 > "$D/stats-1.txt" 2>&1
timeout 1500 $P positions -Every 100 -Seconds 1400 -Out "$D/pos-1.csv" > "$D/pos-1.log" 2>&1 &
phase=1; last=0; t0=$(date +%s); rs=0
while [ $(( $(date +%s) - t0 )) -lt 1500 ]; do
  tasklist | grep -qi PES6.exe || { echo "GAME GONE $(date +%T)" >> "$L"; break; }
  s=$(status); echo "$s" >> "$L"
  st=$(b 0x3BE0AA4); tm=$(i32 0x3A87258); hf=$(b 0x3BE148C)
  if [ "$st" = "07" ]; then $P key -Scan 1 >> "$L" 2>&1; sleep 2; $P key -Scan 28 >> "$L" 2>&1; echo "keys Esc Enter (state 7)" >> "$L"; fi
  if [ $phase = 1 ] && [ "$hf" = "01" ] && [ "${tm:-0}" -gt 2000 ]; then phase=end1; fi
  if [ $phase = end1 ] && [ "$hf" = "00" ] && [ "${tm:-99999}" -lt 600 ]; then
    phase=2; rs=$(date +%s); echo "REPLAY STARTED $(date +%T)" >> "$L"
    $P dump -Address 0xBC3300 -Length 0x500 > "$D/cramp-1.txt" 2>&1
    $P patch -Apply speed-x2 >> "$L" 2>&1
  fi
  if [ $phase = 2 ] && [ $(( $(date +%s) - rs )) -gt $((rep*60)) ]; then break; fi
  sleep 5
done
$P dump -Address 0xBC3300 -Length 0x500 > "$D/cramp-2.txt" 2>&1
$P code -Address 0x3BE0A74 -Length 8 > "$D/subs-2.txt" 2>&1; $P players >> "$D/subs-2.txt" 2>&1
closegame
echo "done $(date +%T)" >> "$L"

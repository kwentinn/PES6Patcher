#!/bin/bash
# Unattended A/B of the AI corner target shift (#122, prototype corner-farpost of patches.json).
# Same as night-corner-farpost.sh, plus pes6r clearout (every 12 s a team puts the ball over its own goal line: almost only corners).
# Usage: bash night-corner-receiver-sparse.sh <log dir> <patches.json> [matches, default 4]
# Each match: close the game, startmatch -Fast, speed-x2, positions beside four phases of 90 s (the patch is toggled by
# patch -Apply / -Revert; parity (phase+match) odd = on, so odd and even matches start in opposite order). The toggle times,
# relative to the start of positions, go to <log dir>/run.log ("m<k> phase P on|off at T s").
D=$1; PJ=$2; n=${3:-4}
[ -n "$D" ] && [ -n "$PJ" ] || { echo "usage: night-corner-receiver-sparse.sh <log dir> <patches.json> [matches]"; exit 1; }
cd /c/dev/PES6Patcher || exit 1
P=/c/dev/PES6Patcher-night1215/research/Pes6Research/bin2/pes6r.exe; mkdir -p "$D"; patch=corner-receiver
closegame() {
  powershell -NoProfile -Command 'Get-Process PES6 -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }; Start-Sleep 8; Get-Process PES6 -ErrorAction SilentlyContinue | Stop-Process -Force' > /dev/null 2>&1
}
teams=("France England" "Italy Brazil" "Spain Argentina" "Netherlands France" "England Italy" "Brazil Spain" "Argentina Netherlands")
for k in $(seq 1 "$n"); do
  set -- ${teams[$(( (k - 1) % ${#teams[@]} ))]}
  echo "== match $k: $1 - $2, patch $patch $(date +%T)" >> "$D/run.log"
  closegame
  timeout 400 $P startmatch -Fast -Home "$1" -Away "$2" >> "$D/run.log" 2>&1 || { echo "startmatch failed $(date +%T)" >> "$D/run.log"; closegame; continue; }
  sleep 15
  $P patch -Apply speed-x2 >> "$D/run.log" 2>&1
  $P positions -Every 50 -Seconds 385 -Out "$D/pos-$k.csv" > "$D/pos-$k.log" 2>&1 &
  $P clearout -Every 30 -Seconds 385 -Out "$D/clearout-$k.log" > /dev/null 2>&1 &
  t0=$(date +%s)
  for ph in 0 1 2 3; do
    if [ $(( (ph + k) % 2 )) -eq 1 ]; then st=on; else st=off; fi
    if [ "$st" = on ]; then $P patch -File "$PJ" -Apply "$patch" >> "$D/run.log" 2>&1; else $P patch -File "$PJ" -Revert "$patch" >> "$D/run.log" 2>&1; fi
    echo "m$k phase $ph $st at $(( $(date +%s) - t0 )) s" >> "$D/run.log"
    sleep 90
  done
  $P patch -File "$PJ" -Revert "$patch" >> "$D/run.log" 2>&1
  wait
  closegame
done
closegame
echo "done $(date +%T)" >> "$D/run.log"

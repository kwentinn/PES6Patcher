#!/bin/bash
# Unattended A/B of the keeper hold-or-deflect threshold (#124, prototypes keeper-parry-75 / keeper-parry-50 of patches.json).
# Usage: bash night-keeper-parry.sh <log dir> <patches.json> [matches, default 12]
# Each match: close the game, startmatch -Fast, speed-x2, positions beside four phases of 90 s (the patch is toggled by
# patch -Apply / -Revert; odd matches start with the patch ON to cancel the order bias). The toggle times, relative to the
# start of positions, go to <log dir>/run.log ("phase K on|off at T s"). Matches 1-6 use keeper-parry-75, the others -50.
D=$1; PJ=$2; n=${3:-12}
[ -n "$D" ] && [ -n "$PJ" ] || { echo "usage: night-keeper-parry.sh <log dir> <patches.json> [matches]"; exit 1; }
cd /c/dev/PES6Patcher || exit 1
P=research/Pes6Research/bin/pes6r.exe; mkdir -p "$D"
closegame() {
  powershell -NoProfile -Command 'Get-Process PES6 -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }; Start-Sleep 8; Get-Process PES6 -ErrorAction SilentlyContinue | Stop-Process -Force' > /dev/null 2>&1
}
teams=("France England" "Italy Brazil" "Spain Argentina" "Netherlands France" "England Italy" "Brazil Spain")
for k in $(seq 1 "$n"); do
  set -- ${teams[$(( (k - 1) % ${#teams[@]} ))]}
  if [ "$k" -le 6 ]; then patch=keeper-parry-75; else patch=keeper-parry-50; fi
  echo "== match $k: $1 - $2, patch $patch $(date +%T)" >> "$D/run.log"
  closegame
  timeout 400 $P startmatch -Fast -Home "$1" -Away "$2" >> "$D/run.log" 2>&1 || { echo "startmatch failed $(date +%T)" >> "$D/run.log"; closegame; continue; }
  sleep 15
  $P patch -Apply speed-x2 >> "$D/run.log" 2>&1
  $P positions -Every 50 -Seconds 385 -Out "$D/pos-$k.csv" > "$D/pos-$k.log" 2>&1 &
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

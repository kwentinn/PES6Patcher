#!/bin/bash
# Night 2026-12-18 (PC 2): plain CPU-vs-CPU demos at x2, no research patch, positions every 30 ms (real), for #116, #48, #77, #79.
# Usage: [PATCH=entry] bash research/scripts/night1218/matches.sh <log dir> <first> <last> [seconds, default 450]  (PATCH: one more patches.json entry, applied with speed-x2 and checked)
D=$1; a=$2; b=$3; secs=${4:-450}
cd "$(dirname "$0")/../../.." || exit 1
P=research/Pes6Research/bin/pes6r.exe; mkdir -p "$D"; L="$D/run.log"
closegame() { powershell -NoProfile -Command 'Get-Process PES6 -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }; Start-Sleep 8; Get-Process PES6 -ErrorAction SilentlyContinue | Stop-Process -Force' > /dev/null 2>&1; }
teams=("France England" "Italy Brazil" "Spain Argentina" "Netherlands France" "England Italy" "Brazil Spain" "Argentina Netherlands" "France Italy")
for k in $(seq "$a" "$b"); do
  set -- ${teams[$(( (k - 1) % ${#teams[@]} ))]}
  echo "== match $k: $1 - $2 $(date +%T)" >> "$L"
  closegame
  timeout 400 $P startmatch -Fast -Home "$1" -Away "$2" >> "$L" 2>&1 || { echo "startmatch failed $(date +%T)" >> "$L"; closegame; continue; }
  $P patch -Apply speed-x2${PATCH:+,$PATCH} >> "$L" 2>&1
  [ -n "$PATCH" ] && $P patch -List 2>&1 | grep -i "$PATCH" >> "$L"
  timeout $((secs + 60)) $P positions -Every 30 -Seconds "$secs" -Out "$D/pos-$k.csv.gz" > "$D/pos-$k.log" 2>&1
  tasklist | grep -qi PES6.exe && echo "match $k end, game alive $(date +%T)" >> "$L" || echo "match $k: GAME GONE $(date +%T)" >> "$L"
  closegame
done
echo "done $(date +%T)" >> "$L"

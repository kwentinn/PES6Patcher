#!/bin/bash
# Cramp (#134) measure on PC 2: CPU-vs-CPU demos at x2 with Breath 1.49.0 (exe149-breath, in memory) and the cramp entry.
# Usage: [ENTRY=cramp2] [LIMIT=3] bash research/scripts/cramp/run-cramp.sh <log dir> <matches> <threshold %> <chance %> [extra entries, comma list]
# LIMIT: substitutions allowed (byte 0x3BE0953; the demos have 0)
D=$1; n=$2; th=$3; ch=$4; extra=$5; entry=${ENTRY:-cramp}
cd "$(dirname "$0")/../../.." || exit 1
P=research/Pes6Research/bin/pes6r.exe; mkdir -p "$D"
hex() { printf '%02X %02X %02X %02X' $(($1&255)) $((($1>>8)&255)) 0 0; }
closegame() { powershell -NoProfile -Command 'Get-Process PES6 -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }; Start-Sleep 8; Get-Process PES6 -ErrorAction SilentlyContinue | Stop-Process -Force' > /dev/null 2>&1; }
teams=("France England" "Italy Brazil" "Spain Argentina" "Netherlands France" "England Italy" "Brazil Spain" "Argentina Netherlands" "France Italy")
for k in $(seq 1 "$n"); do
  set -- ${teams[$(( (k - 1) % ${#teams[@]} ))]}
  echo "== match $k: $1 - $2, entry $entry limit ${LIMIT:-game} threshold $th chance $ch extra '$extra' $(date +%T)" >> "$D/run.log"
  closegame
  timeout 400 $P startmatch -Fast -Home "$1" -Away "$2" >> "$D/run.log" 2>&1 || { echo "startmatch failed $(date +%T)" >> "$D/run.log"; closegame; continue; }
  $P patch -Apply exe149-breath >> "$D/run.log" 2>&1
  $P patch -Apply speed-x2,$entry${extra:+,$extra} >> "$D/run.log" 2>&1
  $P code -Address 0xBC3300 -Hex "$(hex $th) $(hex $ch)" >> "$D/run.log" 2>&1
  [ -n "$LIMIT" ] && $P code -Address 0x3BE0953 -Hex "$(printf %02X $LIMIT)" >> "$D/run.log" 2>&1
  $P dump -Address 0x3BCF558 -Length 0xD200 > "$D/stats-$k.txt" 2>&1
  timeout 500 $P positions -Every 100 -Seconds 420 -Out "$D/pos-$k.csv" > "$D/pos-$k.log" 2>&1
  $P dump -Address 0xBC3300 -Length 0x500 > "$D/cramp-$k.txt" 2>&1
  $P code -Address 0x3BE0A74 -Length 8 > "$D/subs-$k.txt" 2>&1; $P players >> "$D/subs-$k.txt" 2>&1
  tasklist | grep -qi PES6.exe && echo "match $k end, game alive $(date +%T)" >> "$D/run.log" || echo "match $k: GAME GONE $(date +%T)" >> "$D/run.log"
  closegame
done
echo "done $(date +%T)" >> "$D/run.log"

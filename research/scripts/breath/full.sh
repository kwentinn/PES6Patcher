#!/bin/bash
# #131: whole CPU-vs-CPU demos at x2, alternating without (odd) and with (even) the breath prototype; positions every 50 ms
cd /c/dev/PES6Patcher-breath; P=research/Pes6Research/bin/pes6r.exe; D=/c/dev/PES6Patcher/research/logs/2026-12-16-breath-131/full
closegame() { powershell -NoProfile -Command 'Get-Process PES6 -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }; Start-Sleep 8; Get-Process PES6 -ErrorAction SilentlyContinue | Stop-Process -Force' > /dev/null 2>&1; }
teams=("France England" "France England" "Italy Brazil" "Italy Brazil" "Spain Argentina" "Spain Argentina" "Netherlands France" "Netherlands France")
for k in $(seq 1 ${1:-8}); do
  set -- ${teams[$(( (k - 1) % 8 ))]}
  with=$(( k % 2 == 0 ))
  echo "== match $k: $1 - $2, breath $with $(date +%T)" >> $D/run.log
  closegame
  timeout 400 $P startmatch -Fast -Window 800x600 -Home "$1" -Away "$2" >> $D/run.log 2>&1 || { echo "startmatch failed" >> $D/run.log; continue; }
  sleep 3; $P patch -Apply speed-x2 >> $D/run.log 2>&1
  [ $with = 1 ] && $P patch -Apply breath >> $D/run.log 2>&1
  timeout 500 $P positions -Every 50 -Seconds 400 -Patch breath -Out $D/pos-$k.csv > $D/pos-$k.log 2>&1
  closegame
done
echo "done $(date +%T)" >> $D/run.log

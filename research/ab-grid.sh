#!/bin/bash
# Unattended grid of A/B runs: for each patch, N rounds of `ab` (6 cycles of 90 s, one match per round) with `positions` beside it.
# Usage: research/ab-grid.sh <log folder> <rounds> <patch> [<patch> ...]   (run in the background; the game must not be used meanwhile)
# Logs: <folder>/<patch>-<round>.csv.gz (positions, patch column A/B), ab-<patch>-<round>.csv/.log, run.log.
# Read them with: pes6r summary -In <folder>/<patch>-1.csv.gz,<folder>/<patch>-2.csv.gz  (one column per arm)
cd "$(dirname "$0")/.." || exit 1
P=research/Pes6Research/bin2/pes6r.exe; D="$1"; N="$2"; shift 2
mkdir -p "$D"
first=1
for p in "$@"; do
  for k in $(seq 1 "$N"); do
    echo "== $p round $k $(date +%T)" >> "$D/run.log"
    if [ $first -eq 1 ]; then timeout 300 $P startmatch -Window 1024x768 >> "$D/run.log" 2>&1 || timeout 240 $P startmatch >> "$D/run.log" 2>&1
    else tasklist //FI "IMAGENAME eq PES6.exe" | grep -q PES6 || { echo "game gone $(date +%T)" >> "$D/run.log"; exit 1; }; timeout 240 $P startmatch >> "$D/run.log" 2>&1; fi
    first=0
    timeout 1300 $P positions -Every 50 -Seconds 1250 -StartDelay 0 -Patch "$p" -Out "$D/$p-$k.csv.gz" > /dev/null 2>&1 &
    timeout 1300 $P ab -Patch "$p" -Phase 90 -Cycles 6 -Out "$D/ab-$p-$k.csv" > "$D/ab-$p-$k.log" 2>&1
    echo "ab $p #$k exit $? $(date +%T)" >> "$D/run.log"
    powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='pes6r.exe'\" | Where-Object { \$_.CommandLine -like '*positions*$p-$k.csv.gz*' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }"; wait
  done
done
echo "done $(date +%T)" >> "$D/run.log"

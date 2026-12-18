#!/bin/bash
# Night 2026-12-18 (PC 2): #79 A/B in alternation, one match per arm in turn, until the stop time (HHMM, default 0645).
# Usage: bash research/scripts/night1218/ab-loop.sh <log dir> [stop HHMM] [first k, to resume: match p of arm A is k = 2p - 1]   (arm A: speed-x2 only, arm B: + shot-f8-height)
D=$1; stop=${2:-0645}; S="$(dirname "$0")/matches.sh"; k=${3:-1}
while :; do
  now=$(date +%H%M); [ "$now" -ge "$stop" ] && [ "$now" -lt 1200 ] && break
  p=$(( (k + 1) / 2 ))   # same teams for both arms of a pair
  if [ $((k % 2)) -eq 1 ]; then bash "$S" "$D/A" $p $p; else PATCH=shot-f8-height bash "$S" "$D/B" $p $p; fi
  k=$((k + 1))
done
echo "loop done $(date +%T) after $((k - 1)) matches" >> "$D/loop.log"

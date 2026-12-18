#!/bin/bash
# Cramp frequency of the port build (#134): N full friendlies through the menus (France - England), entry exe-cramps-port, its
# settings overwritten (energy %, chance %), one line per match in <dir>/freq.log: cramps, gauges emptied in play, players cramped.
# Usage: bash research/scripts/cramp/portfreq.sh <log dir> <energy %> <chance %> [matches, default 4]
D=$1; en=$2; ch=$3; n=${4:-4}
# Escape then Enter on state 7 also takes the end-of-match screen to "Rejouer ce match": one launch plays several matches, split them by the
# match timer falling back near 0 in run.log.
cd "$(dirname "$0")/../../.." || exit 1
P=research/Pes6Research/bin/pes6r.exe; mkdir -p "$D"; L="$D/run.log"
hex() { printf '%02X %02X %02X %02X' $(($1&255)) $((($1>>8)&255)) 0 0; }
closegame() { powershell -NoProfile -Command 'Get-Process PES6 -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }; Start-Sleep 8; Get-Process PES6 -ErrorAction SilentlyContinue | Stop-Process -Force' > /dev/null 2>&1; }
b() { $P code -Address $1 -Length ${2:-1} 2>/dev/null | head -1 | cut -d' ' -f2-; }
i32() { $P dump -Address $1 -Length 4 2>/dev/null | tail -1 | sed 's/.*i32= *\(-\?[0-9]*\).*/\1/'; }
mode() { b 0x3BECC60; }
for k in $(seq 1 $n); do
  echo "== match $k energy $en chance $ch $(date +%T)" >> "$L"
  closegame
  timeout 400 $P startmatch -Home France -Away England >> "$L" 2>&1
  # mode 9 (black screen after the match settings) lasted more than 3 min in comp1 before the match: wait up to 8 min, Enter every 30 s
  for i in $(seq 1 16); do [ "$(mode)" = "09" ] || break; $P key -Scan 28 >> "$L" 2>&1; sleep 30; done
  [ "$(mode)" = "08" ] || { echo "no match (mode $(mode))" >> "$L"; continue; }
  t0=$(date +%s); until [ "$(b 0x3BE0AA4)" = "00" ] && [ "$(i32 0x3A87258)" -gt 0 ] 2>/dev/null; do sleep 2; [ $(( $(date +%s) - t0 )) -gt 300 ] && break; done
  $P patch -Apply exe-cramps-port >> "$L" 2>&1
  $P patch -Apply speed-x2 >> "$L" 2>&1
  $P code -Address 0xBC3DC0 -Hex "$(hex $en) $(hex $ch)" >> "$L" 2>&1
  t0=$(date +%s); seen=""; gone=0
  while [ $(( $(date +%s) - t0 )) -lt 1800 ]; do
    tasklist | grep -qi PES6.exe || { echo "GAME GONE $(date +%T)" >> "$L"; break; }
    st=$(b 0x3BE0AA4); md=$(mode)
    tab=$(b 0xBC3D80 64 | tr -d ' ')
    for i in $(seq 0 63); do v=${tab:$((i*2)):2}; [ "$v" != "00" ] && [[ " $seen " != *" $i "* ]] && { seen="$seen $i"; echo "$(date +%T) cramp team $((i/32)) slot $((i%32)) timer $(i32 0x3A87258) half $(b 0x3BE148C)" >> "$L"; }; done
    echo "$(date +%T) mode $md state $st half $(b 0x3BE148C) timer $(i32 0x3A87258) cramps $(i32 0xBC3DCC) emptied $(i32 0xBC3DD0)" >> "$L"
    if [ "$st" = "07" ]; then $P key -Scan 1 >> "$L" 2>&1; sleep 2; $P key -Scan 28 >> "$L" 2>&1; fi
    if [ "$md" != "08" ]; then gone=$((gone+1)); [ $gone -ge 4 ] && break; else gone=0; fi
    sleep 10
  done
  echo "match $k energy $en chance $ch: cramps $(i32 0xBC3DCC) emptied $(i32 0xBC3DD0) players [$seen ] $(date +%T)" | tee -a "$L" >> "$D/freq.log"
done
closegame
echo "done $(date +%T)" >> "$L"

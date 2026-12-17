#!/bin/bash
# #131: one CPU-vs-CPU demo at x2, log per player: sprint meter (stats +0x78), energy (+0x70), speed [player+0x1C]
# usage: gauge.sh <tag> [patches to apply, comma list]
cd /c/dev/PES6Patcher
P=research/Pes6Research/bin/pes6r.exe; D=research/logs/2026-12-16-breath-131
tag=$1; patch=$2
$P startmatch -Fast -Window 800x600 > $D/$tag-startmatch.txt 2>&1 &
for i in $(seq 1 150); do grep -q "Match started" $D/$tag-startmatch.txt && break; sleep 1; done
grep -q "Match started" $D/$tag-startmatch.txt || { echo "$tag: no match"; exit 1; }
sleep 3
[ -n "$PRE" ] && eval "$PRE"
$P patch -Apply speed-x2 > /dev/null
[ -n "$patch" ] && $P patch -File ${PFILE:-research/patches.json} -Apply $patch
[ -n "$POST" ] && eval "$POST"
: > $D/$tag-players.txt; spec="0x3BE0AA4:1"
for id in $(seq 1 22); do
  pl=$((0x3BDC980 + id*0x240))
  b=$($P code -Address $(printf "0x%X" $((pl+0x11))) -Length 2 | awk '{print $2, $3}'); slot=$((16#${b% *})); team=$((16#${b#* }))
  st=$((0x3BCF5A8 + (team*32 + slot)*0x348))
  s=$($P code -Address $(printf "0x%X" $st) -Length 8 | cut -d' ' -f2-)
  mx=$($P code -Address $(printf "0x%X" $((st-0x50))) -Length 4 | cut -d' ' -f2-)
  echo "$id $team $slot $(printf "0x%X" $st) $s | $mx" >> $D/$tag-players.txt
  spec="$spec,$(printf "0x%X" $((st+0x70))):4,$(printf "0x%X" $((st+0x78))):4,$(printf "0x%X" $((pl+0x1C))):4"
done
[ -n "$EXTRA" ] && spec="$spec,$EXTRA"
$P memlog -Spec $spec -Seconds ${SECS:-400} -Out $D/$tag-memlog.txt > /dev/null 2>&1
[ -n "$patch" ] && $P patch -File ${PFILE:-research/patches.json} -Revert $patch
powershell -NoProfile -c "Get-Process PES6 -ErrorAction SilentlyContinue | % { \$_.CloseMainWindow() | Out-Null }"
sleep 8
echo "$tag done"

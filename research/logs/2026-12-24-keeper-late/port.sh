#!/bin/bash
# Checks the corner code built by the patcher in a second half of a real match (CPU vs CPU).
# usage: port.sh current.exe
cd "$(dirname "$0")"
PY=/c/Users/Quentin/AppData/Local/Programs/Python/Python315/python.exe
P=/c/dev/PES6Patcher/research/Pes6Research/bin/pes6r.exe
peek() { $PY -c "
exec(open('corner.py').read().split('KEEPER =')[0].split('\"\"\"',2)[2])
print(u(0x3BE0A93,'B'), u(0x3BE0AA4,'B'), u(0x3BE148C,'B'))" 2>/dev/null; }

powershell -NoProfile -Command '$g = Get-Process PES6 -ErrorAction SilentlyContinue; if ($g) { $null = $g.CloseMainWindow(); $null = $g.WaitForExit(20000) }'
sleep 5
timeout 260 $P startmatch -Home England -Away Brazil | tail -1
$P patch -Apply speed-x2 | tail -1
$PY load.py "$1" || exit 1
for i in $(seq 1 300); do
  tasklist | grep -q PES6 || { echo "game gone"; exit 1; }
  [ "$(peek)" = "1 7 0" ] && break
  sleep 3
done
echo "half-time: $(peek)"; [ "$(peek)" = "1 7 0" ] || { echo "half-time not reached"; exit 1; }
sleep 10; $P key -Scan 1; sleep 3; $P key -Scan 28
for i in $(seq 1 12); do
  sleep 8
  case "$(peek)" in *" 1") break;; esac
  [ $i = 5 ] && $P key -Scan 28
done
echo "after half-time: $(peek)"
case "$(peek)" in *" 1") ;; *) echo "no second half"; exit 1;; esac
run() { $P code -Address 0x3BE098C -Length 4 -Hex "28 23 00 00" >/dev/null; timeout 100 $PY -u corner.py "$@" | grep -v "no corner"; }
run "port, LEADING, 30 min left" 45 30 2 lead
run "port, behind, 30 min left" 45 30 2 behind
run "port, behind, 3 min left" 45 3 2 behind
run "port, LEADING, 3 min left" 45 3 1 lead
run "port, behind, added time" 45 0.02 1 behind
tasklist | grep -c PES6
echo end

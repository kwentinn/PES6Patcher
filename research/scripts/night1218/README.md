# Night 2026-12-18 (PC 2): #116, #48, #77, #79 on positions logs

Copies of the detectors (the originals live in `research/logs/scripts/`, not tracked) and the night's tools.

- `matches.sh`: plain CPU-vs-CPU demos at x2, positions every 30 ms; `PATCH=entry` adds a patches.json entry.
- `allrun.py <outdir> <workers> files...`: one json per log: `events.offpitch` (#116), `passes.analyse` (#48), `lofts.analyse` (#77), `shots79.analyse` (#79).
- `aggregate.py <outdir>`: the tables written in the vault (Placement et courses, Passes, Tirs).
- `offsens.py`: #116 with other thresholds. `inventory.py`: list of the positions logs.
- Game time: `passes.speed_of` (x1 or x2 from displacement / speed column), see the vault note "Événements de match (détecteurs)".

Measured on 2026-12-24 (current code, 1.56.0, CPU vs CPU, forced corners). Two causes:

1. **The keeper of the leading team goes up in the second half.** The two player blocks change teams at half-time and the score does not. The code reads the score by block, so from the second half it compares the scores the wrong way round (reproduced: 3 corners out of 3).
2. **The "from the 85th minute" test never filters the second half.** It compares the frame counter `0x3A87258` with 8040, but that counter runs over the whole match (about 9,500 at half-time in a 5-minute match, more with longer matches). So the whole second half counts as late.

Prototype (memory only, `keeper-late` in `research/patches.json`, branch `night/keeper-late-corner`): score read by the keeper's team byte; late = second half (or second half of extra time) with 5 game minutes or less left, or added time. Results: leading team, keeper stays; behind at minute 60, stays; behind with 3 minutes left or in added time, goes up; first half, stays.

Not explained: one report of a keeper going up in the **first** half (forum post 4361915). Not ported into the patcher yet.

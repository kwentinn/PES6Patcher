import json
exec(open('addentry.py').read())
P='C:/dev/PES6Patcher-cramp/research/patches.json'
out={}
for l in open('cramp2.out'):
    a,h=l.strip().split(':'); out[int(a,16)]=bytes.fromhex(h)
cave=out[0x413000]; cave2=out[0x413240]
blocks=[{'address':'0x413000','original':' '.join(['CC']*len(cave)),'patched':cave.hex(' ').upper()},
        {'address':'0x413240','original':' '.join(['CC']*len(cave2)),'patched':cave2.hex(' ').upper()},
        {'address':'0xBC3300','original':' '.join(['00']*0x40),'patched':out[0xBC3300].hex(' ').upper()},
        {'address':'0x4CD703','original':'8B BA 20 F6 BC 03','patched':out[0x4CD703].hex(' ').upper()},
        {'address':'0x4CD713','original':'C7 02 00 00 00 00','patched':out[0x4CD713].hex(' ').upper()}]
add(P,'cramp2','PROTOTYPE #134 (2026-12-18, PC 2): cramp with the user\'s choices (2026-12-17): the player falls and stays down; he is replaced at the next dead ball when his team has a substitution left, otherwise he is not injured but can hardly run. Needs exe149-breath first on PC 2 (Breath 1.49.0 flags at 0xBC3E00). Same trigger as cramp (hook 0x4CD713, cave 0x413000; meter just emptied, play on, energy below threshold dword 0xBC3300 (20), running, no injury pending, random_below(100) below dword 0xBC3304 (20); fall, injury-pending cells, state 70). Then cramped[team*32+slot] (0xBC3340, 64 bytes) = 1, and if done 0x3BE0A78[t] + pending 0x3BE0A76[t] < limit 0x3BE0953 (0 in the demos: set it to 3 to try): a pending substitution record written at 0x3BE1632 + t*0x8B + n*8 (in = first bench player of the lineup 0x3BE15E7 + t*0x8B from index 12, 11 for a keeper, not already substituted +0x6F, no red +0x6E, not already coming on; out = him; reason 5), pending += 1: the game applies it at the next dead ball (0x8D99D0 -> 0x497980). Hook 2 at 0x4CD703 (6 bytes, cave 0x413240), every frame for every player: a cramped player keeps sprint meter +0x78 and energy +0x70 at 0 and his Breath out-of-breath flag set (no sprint, target speed capped at Breath\'s 7000, slowed by the game under 50 % energy) and his speed [player+0x1C] capped at dword 0xBC3328 (3000) every frame. Counters as cramp, plus 0xBC3320 substitutions forced, 0xBC3324 cramps with no substitution left. Prototype limit: the cramped flags are not cleared between matches (one launch per match here). Source research/scripts/cramp/cramp2.py.',blocks)
print('ok')

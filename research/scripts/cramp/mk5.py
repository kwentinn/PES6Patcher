import json
exec(open('addentry.py').read())
P='C:/dev/PES6Patcher-cramp/research/patches.json'
out={}
for l in open('cramp5.out'):
    a,h=l.strip().split(':'); out[int(a,16)]=bytes.fromhex(h)
def fill(a,b): return {'address':f'0x{a:X}','original':' '.join([b]*len(out[a])),'patched':out[a].hex(' ').upper()}
caves=[a for a in out if a<0xB00000 and a not in (0x4CD703,0x4CD713,0x65D7D0)]
blocks=[fill(a,'CC') for a in sorted(caves)]+[fill(0xBC3300,'00'),fill(0xBC3380,'00'),
  {'address':'0x4CD703','original':'8B BA 20 F6 BC 03','patched':out[0x4CD703].hex(' ').upper()},
  {'address':'0x4CD713','original':'C7 02 00 00 00 00','patched':out[0x4CD713].hex(' ').upper()},
  {'address':'0x65D7D0','original':'E9 1B B2 DB FF','patched':out[0x65D7D0].hex(' ').upper()}]
add(P,'cramp5','PROTOTYPE #134 (2026-12-18, PC 2): cramp4 with a warning phase and the substitution switch, after the user\'s pad test (\"ralentir le joueur un peu avant sa crampe, histoire qu\'il ait le temps de passer la balle\"; \"je ne veux pas de remplacements auto\"). Needs exe149-breath first. On the trigger (threshold 0xBC3300, chance 0xBC3304, as cramp2) the player is cramped at once; with chance dword 0xBC3334 % (100) he does not fall yet: cramped byte 0xBC3340[team*32+slot] = frames + 2 (dword 0xBC3330 = 90 frames, about 3 s at normal speed; 150 measured as 2.7 s at speed-x2 and 150 timer units, about 5 s at normal speed; at most 253), counted down by the per-frame cave (hook 0x4CD703, cave 0x439Cxx) while the ball is in play; meanwhile he is slowed as a cramped player (meter and energy 0, out of breath, jog 1030 through anim_start, speed cap 0xBC3328). At 2 (and with the injury cell 0x3BDC7F0 free) the routine 0x439BA0 makes him fall (start_fall, injury cells), sets the byte to 1, then forces a substitution only if dword 0xBC3338 != 0 (0 by default: he stays on, slowed; counter 0xBC3324). Without the warning (the other 0xBC3334 %) he falls at once. Counter of warnings 0xBC333C. Kick-off reset of the whole table as cramp4. Old cave 0x413240 unused. Source research/scripts/cramp/cramp5.py.',blocks)
print('ok',[hex(a) for a in sorted(caves)])

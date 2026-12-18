import json
exec(open('addentry.py').read())
P='C:/dev/PES6Patcher-cramp/research/patches.json'
out={}
for l in open('cramp4.out'):
    a,h=l.strip().split(':'); out[int(a,16)]=bytes.fromhex(h)
def cc(a): return {'address':f'0x{a:X}','original':' '.join(['CC']*len(out[a])),'patched':out[a].hex(' ').upper()}
def zz(a): return {'address':f'0x{a:X}','original':' '.join(['00']*len(out[a])),'patched':out[a].hex(' ').upper()}
blocks=[cc(0x413000),cc(0x413240),cc(0x41E1E0),cc(0x41E340),{'address':'0x65D7D0','original':'E9 1B B2 DB FF','patched':out[0x65D7D0].hex(' ').upper()},zz(0xBC3300),zz(0xBC3380),
        {'address':'0x4CD703','original':'8B BA 20 F6 BC 03','patched':out[0x4CD703].hex(' ').upper()},
        {'address':'0x4CD713','original':'C7 02 00 00 00 00','patched':out[0x4CD713].hex(' ').upper()}]
add(P,'cramp4','PROTOTYPE #134 (2026-12-18, PC 2): cramp3 plus, at the entry of anim_start 0x65D7D0 (hook chained in front of the 1.49 pace jog cave 0x4189F0, original bytes E9 1B B2 DB FF of exe149-breath), a running animation (182, 191, 696, 704, 692, 196, 194, 43, 197, 195, 45) asked for a cramped player becomes word 0xBC332C (1030, the jog; 1166 the walk; 0 off), not restarted when already playing; cave 0x41E340. cramp3 is cramp2 with the substitute picked by position, and the cramped flags cleared at the kick-off. Needs exe149-breath first on PC 2. As cramp2 (trigger hook 0x4CD713 cave 0x413000, per-frame hook 0x4CD703 cave 0x413240, threshold 0xBC3300 = 20, chance 0xBC3304 = 20, speed cap 0xBC3328 = 3000), but the substitute comes from the routine at 0x41E1E0: bench = lineup indices 11 to roster count - 1 (byte 0x10177B3, read by 0x5CD1E0), not substituted (+0x6F), no red (+0x6E), not already coming on; each candidate scored from his positions (high bit of stats +0x02..+0x0D: bit 0 GK, 1 SW, 2 CB, 3 SB, 4 DMF, 5 WB, 6 CMF, 7 SMF, 8 AMF, 9 WF, 10 SS, 11 CF) against the outgoing player\'s registered position (stats +0x01 >> 4: 0 GK, 3 CB, 4 SB, 5 DMF, 7 CMF, 8 SMF, 9 AMF, 10 WF, 11 SS, 12 CF; bit = position - 1, 0 for GK): 3 = can play that position, 2 = same line (groups at 0xBC33A0: GK 1, defence 0x2E, midfield 0x1D0, attack 0xE00), 1 = any outfield player, 0 = a keeper; the first best one. Log of forced substitutions at 0xBC33D0 (12 x 4 bytes: team, out, in, score; index 0xBC339C). Per frame, while the match timer 0x3A87258 is under 60 in the first half (byte 0x3BE148C = 0), the player\'s cramped flag is cleared (a new match starts with no cramp). Source research/scripts/cramp/cramp3.py.',blocks)
print('ok')

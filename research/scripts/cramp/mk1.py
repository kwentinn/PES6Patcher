import json
exec(open('addentry.py').read())
P='C:/dev/PES6Patcher-cramp/research/patches.json'
rows=json.load(open('exe149breath.json'))
add(P,'exe149-breath','PC 2 (2026-12-17, #134): turns the running game of PC 2 (installed exe built by the patcher on 2026-12-10, PES6.exe.patcher.ini of that day) into the patcher 1.49.0 build of the same settings with Breath on (pes6r exevariant -Set Breath=True -SkipCheck -Out, then every differing byte; .rdata ranges past the raw size are in the page the loader maps). Apply at the menu, before a match. Only for that installed exe (the installed file could not be replaced: no admin rights).',rows)
out={}
for l in open('cramp1.out'):
    a,h=l.strip().split(':'); out[int(a,16)]=bytes.fromhex(h)
cave=out[0x413000]; hook=out[0x4CD713]; data=out[0xBC3300]
blocks=[{'address':'0x413000','original':' '.join(['CC']*len(cave)),'patched':cave.hex(' ').upper()},
        {'address':'0xBC3300','original':' '.join(['00']*0x20),'patched':data.hex(' ').upper()},
        {'address':'0x4CD713','original':'C7 02 00 00 00 00','patched':hook.hex(' ').upper()}]
add(P,'cramp','PROTOTYPE #134 (2026-12-17, PC 2): cramp. Hook at 0x4CD713 (sprint meter below 0 reset to 0, 6 bytes, back at 0x4CD719), cave 0x413000 (free CC run of the 1.49.0 build, apply exe149-breath first on PC 2). When the meter has just been emptied (before = EDI - EAX > 0), play on (0x3BE0AA4 = 0), energy stats +0x70 x 100 / max stats -0x50 below the threshold (dword 0xBC3300, 40), player (ESI - 0x12) running (state +0x16 in 2, 7, 19, 25), no injury pending (0x3BDC7F0 = 0) and random_below(100) (0x483EF0) below the chance (dword 0xBC3304, 30): start_fall(player, 0, side) (0x4ED310) and the injury-pending cells set (0x3BDC7F0 = 1, id, team, slot), so fall_get_up keeps him on the ground (state 70, about 8 s). Counters: 0xBC3308 cramps, 0xBC330C last player, 0xBC3310 his energy %, 0xBC3314 meters emptied in play, 0xBC3318 emptied while tired and running, 0xBC331C ring index; ring 0xBC3400 (128 x 8 bytes: match timer 0x3A87258, energy %, team x 32 + slot, state, flags 1 = tired and running, 2 = cramp) of every meter emptied in play. Source: scratchpad cramp1.py, copied to research/scripts/cramp/.',blocks)
print('ok')

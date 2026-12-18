# cramp4 (#134): cramp3, plus at the entry of anim_start (0x65D7D0) a run asked for a cramped player becomes the game's jog
# (or walk), so the feet follow the body. Chained in front of the 1.49 off-ball pace jog cave (0x4189F0), which the hook used to reach.
# cramp3's reset only cleared the flag of a player on the pitch: a cramped substitute who starts the next match on the bench
# kept it (seen 2026-12-18 on "Rejouer ce match"). cramp4 clears the whole table (64 bytes) during the first second.
src=open('cramp3.py').read()
oldreset="b.raw(0xC6,0x81).d(CRAMPED).raw(0)                          # cramped flags cleared"
assert oldreset in src
src=src.replace(oldreset,"b.raw(0x57,0x50,0x51, 0x31,0xC0, 0xBF).d(CRAMPED).raw(0xB9).d(16).raw(0xF3,0xAB, 0x59,0x58,0x5F)   # all cramped flags cleared (rep stosd)")
src=src.replace("open('cramp3.out','w')","open('cramp3-for4.out','w')")
exec(src)
CAVE3=0x41E340; ANIMSTART=0x65D7D0; PACETROT=0x4189F0; PLAYERS=0x3BDC980+0x240
RUNS=[182,191,696,704,692,196,194,43,197,195,45]; JOG=1030
c=A(CAVE3)
c.raw(0x50,0x51,0x52,0x56, 0x0F,0xB7,0x44,0x24,0x18)          # save ; eax = id asked
for r in RUNS: c.raw(0x66,0x3D,r&255,r>>8).jcc(E,'run')
c.jmp('out').mark('run')
c.raw(0x8B,0x54,0x24,0x14, 0xBE).d(PLAYERS).raw(0xB9).d(22)    # edx = animation struct ; esi = player 1 ; ecx = 22
c.mark('find').raw(0x39,0x56,0x04).jcc(E,'player').raw(0x81,0xC6).d(0x240).raw(0x49).jcc(NE,'find').jmp('out')
c.mark('player').raw(0x0F,0xB6,0x4E,0x12, 0xC1,0xE1,0x05, 0x0F,0xB6,0x76,0x11, 0x01,0xF1)   # ecx = team*32+slot
c.raw(0x80,0xB9).d(CRAMPED).raw(0).jcc(E,'out')
c.raw(0x66,0xA1).d(DATA+0x2C)                                  # ax = the animation for a cramped player (1030)
c.raw(0x66,0x85,0xC0).jcc(E,'out')                             # 0 = off
c.raw(0x66,0x89,0x44,0x24,0x18, 0x66,0x39,0x42,0x30).jcc(NE,'out')   # id asked := it ; already playing it?
c.raw(0x5E,0x5A,0x59,0x58,0xC3)                                # yes: return without restarting it
c.mark('out').raw(0x5E,0x5A,0x59,0x58).jmp(PACETROT)
cave3=c.build()
h3=A(ANIMSTART); h3.jmp(CAVE3); hook3=h3.build()
data=struct.pack('<II',20,20)+bytes(0x20)+struct.pack('<II',3000,JOG)+bytes(0x10)
print(len(cave3)); assert CAVE3+len(cave3) < 0x41E1D8+724 and PICK+len(pick) < CAVE3
open('cramp4.out','w').write(f'0x{CAVE:X}:{cave.hex()}\n0x{CAVE2:X}:{cave2.hex()}\n0x{HOOK:X}:{hook.hex()}\n0x{HOOK2:X}:{hook2.hex()}\n0x{DATA:X}:{data.hex()}\n0x{PICK:X}:{pick.hex()}\n0xBC3380:{data2.hex()}\n0x{CAVE3:X}:{cave3.hex()}\n0x{ANIMSTART:X}:{hook3.hex()}\n')

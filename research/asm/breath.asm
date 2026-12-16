; #131 breath prototype (2026-12-16). Assemble with research/scripts/AsmBytes.java (Ghidra, -readOnly).
; Hooks 2 to 4 chain to the caves the installed patcher 1.48.0 already put at those sites.
; Data (writable .rdata tail, zero in the installed exe): out flags [team*32+slot] 0xBC3400 (64 bytes),
; setup 0xBC3440, live 0xBC3441, debug 0xBC3442, KDrawText 0xBC3444, K drain percent 0xBC3448,
; resume level 0xBC344C, speed cap 0xBC3450, recovery floor 0xBC3454, y 0xBC3458, sheet offset 0xBC345C, text buffers 0xBC3460 (4 x 16).

org 0x483600
; ---- hook 1: sprint meter delta (0x4CD6A4, ESI = player+0x12, EAX = delta)
MOVZX ECX,byte ptr [ESI]
MOVZX EDX,byte ptr [ESI + -0x1]
PUSH ECX
PUSH EDX
PUSH EBX
PUSH EDI
MOV byte ptr [0xbc3441],0x8
SHL ECX,0x5
ADD ECX,EDX
MOV EBX,ECX
IMUL EDI,ECX,0x348
ADD EDI,0x3bcf5a8
PUSH EAX
MOV EAX,dword ptr [EDI + 0x70]
MOV ECX,0x64
IMUL ECX
MOV ECX,dword ptr [EDI + -0x50]
TEST ECX,ECX
JLE {nomax}
IDIV ECX
JMP {havee}
nomax:
MOV EAX,0x64
havee:
MOV ECX,EAX
POP EAX
TEST EAX,EAX
JGE {pos}
MOV EDX,0xc8
SUB EDX,ECX
IMUL EAX,EDX
IMUL EAX,dword ptr [0xbc3448]
CDQ
MOV ECX,0x2710
IDIV ECX
JMP {floor}
pos:
SHR ECX,0x1
ADD ECX,0x32
IMUL EAX,ECX
CDQ
MOV ECX,0x64
IDIV ECX
floor:
CMP byte ptr [EBX + 0xbc3400],0x0
JZ {flags}
CMP EAX,dword ptr [0xbc3454]
JGE {flags}
MOV EAX,dword ptr [0xbc3454]
flags:
MOV EDX,dword ptr [EDI + 0x78]
ADD EDX,EAX
CMP EDX,0x0
JG {notempty}
MOV byte ptr [EBX + 0xbc3400],0x1
notempty:
CMP byte ptr [EBX + 0xbc3400],0x0
JZ {done1}
CMP EDX,dword ptr [0xbc344c]
JL {done1}
MOV byte ptr [EBX + 0xbc3400],0x0
done1:
POP EDI
POP EBX
POP EDX
POP ECX
JMP 0x4cd6ab

; ---- hook 2: end of player_input_dispatch (0x474526, ESI = player): no R1 while out of breath; set-up once
h2:
PUSH ECX
MOVZX EAX,byte ptr [ESI + 0x12]
MOVZX ECX,byte ptr [ESI + 0x11]
SHL EAX,0x5
ADD EAX,ECX
CMP byte ptr [EAX + 0xbc3400],0x0
JZ {h2done}
AND dword ptr [ESI + 0xb0],0xfffff7ff
AND dword ptr [ESI + 0xb4],0xfffff7ff
h2done:
CMP byte ptr [0xbc3440],0x0
JNZ {h2ret}
PUSH EDX
CALL {setupfn}
POP EDX
h2ret:
POP ECX
JMP 0x5517000       ; installed patcher's cave there replays movzx eax,[esi+0x16]; jmp 0x4521a6

; ---- hook 3: anim_motion target speed (0x4D34F5, ESI = player, EDI = target)
h3:
PUSH EAX
PUSH ECX
MOVZX EAX,byte ptr [ESI + 0x12]
MOVZX ECX,byte ptr [ESI + 0x11]
SHL EAX,0x5
ADD EAX,ECX
CMP byte ptr [EAX + 0xbc3400],0x0
JZ {h3done}
CMP EDI,dword ptr [0xbc3450]
JLE {h3done}
MOV EDI,dword ptr [0xbc3450]
h3done:
POP ECX
POP EAX
JMP 0x40fbf0        ; installed patcher's cave (off-ball pace) replays the original

; ---- hook 4: move_speed_towards entry (0x48FEF0; [esp+4] player, [esp+8] target speed)
h4:
PUSH EAX
PUSH ECX
MOV ECX,dword ptr [ESP + 0xc]
MOVZX EAX,byte ptr [ECX + 0x12]
MOVZX ECX,byte ptr [ECX + 0x11]
SHL EAX,0x5
ADD EAX,ECX
CMP byte ptr [EAX + 0xbc3400],0x0
JZ {h4done}
MOV EAX,dword ptr [0xbc3450]
CMP dword ptr [ESP + 0x10],EAX
JLE {h4done}
MOV dword ptr [ESP + 0x10],EAX
h4done:
POP ECX
POP EAX
JMP 0x410400        ; installed patcher's cave, which ends in jmp [0x44603dc]

; ---- set-up: Kitserver's KDrawText and a Present hook (as the close dribbling message)
setupfn:
MOV byte ptr [0xbc3440],0x1
PUSH EBX
PUSH {kload}
CALL dword ptr [0xb7d08c]
TEST EAX,EAX
JZ {sdone}
MOV EBX,EAX
PUSH {kdraw}
PUSH EBX
CALL dword ptr [0xb7d0a4]
TEST EAX,EAX
JZ {sdone}
MOV dword ptr [0xbc3444],EAX
PUSH {khook}
PUSH EBX
CALL dword ptr [0xb7d0a4]
TEST EAX,EAX
JZ {sdone}
PUSH {present}
PUSH 0x3
CALL EAX
ADD ESP,0x8
sdone:
POP EBX
RET

; ---- Present hook (stdcall, 5 arguments): a bar per pad-controlled player (or the ball carrier when debug is on)
present:
PUSHAD
CMP byte ptr [0xbc3441],0x0
JZ {pdone}
DEC byte ptr [0xbc3441]
MOV ESI,0x3bdcbc0
MOV EBP,0x1
XOR EDI,EDI
ploop:
MOVZX EAX,byte ptr [ESI + 0x47]
CMP EAX,0x8
JC {show}
CMP byte ptr [0xbc3442],0x0
JZ {pnext}
MOVZX EAX,byte ptr [0x3be09cc]
CMP EAX,EBP
JNZ {pnext}
show:
CMP EDI,0x4
JNC {pnext}
MOVZX EAX,byte ptr [ESI + 0x12]
MOVZX ECX,byte ptr [ESI + 0x11]
SHL EAX,0x5
ADD EAX,ECX
MOV BL,byte ptr [EAX + 0xbc3400]
IMUL ECX,EAX,0x348
MOV dword ptr [0xbc345c],ECX
MOV EAX,dword ptr [ECX + 0x3bcf620]
CDQ
MOV ECX,0x1770
IDIV ECX
MOV EDX,EDI
SHL EDX,0x4
ADD EDX,0xbc3460
XOR ECX,ECX
fill:
CMP ECX,EAX
JGE {dot}
MOV byte ptr [EDX + ECX*0x1],0x7c
JMP {nextc}
dot:
MOV byte ptr [EDX + ECX*0x1],0x2e
nextc:
INC ECX
CMP ECX,0xa
JL {fill}
MOV byte ptr [EDX + 0xa],0x0
MOV ECX,0xff40ff40
CMP EAX,0x5
JGE {col}
MOV ECX,0xffffff40
CMP EAX,0x2
JGE {col}
MOV ECX,0xffff9040
col:
TEST BL,BL
JZ {col2}
MOV ECX,0xffff4040
col2:
MOV EAX,EDI
IMUL EAX,EAX,0x14
NEG EAX
ADD EAX,0x1b8
MOV dword ptr [0xbc3458],EAX
FILD dword ptr [0xbc3458]
FSTP float ptr [0xbc3458]
PUSH 0x1
PUSH EDX
PUSH 0x10
PUSH ECX
PUSH dword ptr [0xbc3458]
PUSH 0x41200000
CALL dword ptr [0xbc3444]
ADD ESP,0x18
PUSH 0x1
MOV EAX,dword ptr [0xbc345c]
ADD EAX,0x3bcf688
PUSH EAX
PUSH 0x10
PUSH -0x1
PUSH dword ptr [0xbc3458]
PUSH 0x42c80000
CALL dword ptr [0xbc3444]
ADD ESP,0x18
INC EDI
pnext:
ADD ESI,0x240
INC EBP
CMP EBP,0x16
JLE {ploop}
pdone:
POPAD
RET 0x14
kload:
db 0x6b 0x6c 0x6f 0x61 0x64 0x2e 0x64 0x6c 0x6c 0x00
kdraw:
db 0x4b 0x44 0x72 0x61 0x77 0x54 0x65 0x78 0x74 0x00
khook:
db 0x48 0x6f 0x6f 0x6b 0x46 0x75 0x6e 0x63 0x74 0x69 0x6f 0x6e 0x00

; ---- the hooks
org 0x4cd6a4
JMP 0x483600
NOP
NOP
org 0x474526
JMP {h2}
NOP
NOP
NOP
NOP
org 0x4d34f5
JMP {h3}
org 0x48fef0
JMP {h4}
NOP
; ---- data defaults: K drain 200 %, resume 12000 (20 %), speed cap 7000, recovery floor 40
org 0xbc3448
dd 0xc8
dd 0x2ee0
dd 0x1b58
dd 0x28

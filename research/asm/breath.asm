; #131 breath prototype (2026-12-16). Assemble with research/scripts/AsmBytes.java (Ghidra, -readOnly).
; Hooks 2 to 4 chain to the caves the installed patcher 1.48.0 already put at those sites.
; Data (writable .rdata tail, zero in the installed exe): out flags [team*32+slot] 0xBC3400 (64 bytes),
; HUD frame counter 0xBC3441, sides done 0xBC3443, K drain percent 0xBC3448,
; resume level 0xBC344C, speed cap 0xBC3450, recovery floor 0xBC3454, float scratch 0xBC3458.

org 0x483600
; ---- hook 1: sprint meter delta (0x4CD6A4, ESI = player+0x12, EAX = delta)
MOVZX ECX,byte ptr [ESI]
MOVZX EDX,byte ptr [ESI + -0x1]
PUSH ECX
PUSH EDX
PUSH EBX
PUSH EDI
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

; ---- hook 2: end of player_input_dispatch (0x474526, ESI = player): no R1 while out of breath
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

; ---- hook 5: HUD update, call of 0x45D030 at 0x782C35: the game's own power bar shows the breath of each
; side's pad-controlled player (fill = gauge / max); empty every other 16 frames while out of breath.
; The game's power bar, when it charges a pass or a shot, is written after this and wins for its side.
h5:
PUSHAD
MOV byte ptr [0xbc3443],0x0
MOV ESI,0x3bdcbc0
MOV EBP,0x1
hloop:
MOVZX EAX,byte ptr [ESI + 0x47]
CMP EAX,0x8
JNC {hnext}
MOVZX EDX,byte ptr [ESI + 0x12]
MOVZX EBX,byte ptr [0x3be148c]
XOR EBX,EDX
CMP EBX,0x2
JNC {hnext}
MOV ECX,EBX
MOV AL,0x1
SHL AL,CL
TEST byte ptr [0xbc3443],AL
JNZ {hnext}
OR byte ptr [0xbc3443],AL
MOVZX ECX,byte ptr [ESI + 0x11]
SHL EDX,0x5
ADD EDX,ECX
IMUL ECX,EDX,0x348
MOV EAX,dword ptr [ECX + 0x3bcf620]
MOV dword ptr [0xbc3458],EAX
FILD dword ptr [0xbc3458]
MOVZX EAX,byte ptr [0x3be12a4]
IMUL EAX,EAX,0x3e8
MOV dword ptr [0xbc3458],EAX
FIDIV dword ptr [0xbc3458]
FSTP float ptr [0xbc3458]
CMP byte ptr [EDX + 0xbc3400],0x0
JZ {hset}
TEST byte ptr [0xbc3441],0x10
JZ {hset}
MOV dword ptr [0xbc3458],0x0
hset:
PUSH dword ptr [0xbc3458]
PUSH EBX
CALL 0x780f60
ADD ESP,0x8
hnext:
ADD ESI,0x240
INC EBP
CMP EBP,0x16
JLE {hloop}
INC byte ptr [0xbc3441]
POPAD
JMP 0x45d030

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
org 0x782c35
CALL {h5}
; ---- data defaults: K drain 200 %, resume 12000 (20 %), speed cap 7000, recovery floor 40
org 0xbc3448
dd 0xc8
dd 0x2ee0
dd 0x1b58
dd 0x28

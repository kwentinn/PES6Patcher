; #131 breath prototype (2026-12-16). Assemble with research/scripts/AsmBytes.java (Ghidra, -readOnly).
; Hooks 2 to 4 chain to the caves the installed patcher 1.48.0 already put at those sites.
; Data (writable .rdata tail, zero in the installed exe): out flags [team*32+slot] 0xBC3400 (64 bytes),
; K drain percent 0xBC3448,
; resume level 0xBC344C, speed cap 0xBC3450, recovery floor 0xBC3454, breath bar sprites 0xBC3460-0xBC348B (see hook 5).

org 0x483600
; ---- hook 1: sprint meter delta (0x4CD6A4, ESI = player+0x12, EAX = delta)
; stamina st (stats +0x04 bits 8-14): drain x (135 - st)/50, gain and recovery floor x (st + 15)/100 (1 at 85)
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
MOV ECX,dword ptr [EDI + 0x4]
SHR ECX,0x8
AND ECX,0x7f
MOV EDX,0x87
SUB EDX,ECX
IMUL EAX,EDX
CDQ
MOV ECX,0x32
IDIV ECX
JMP {floor}
pos:
SHR ECX,0x1
ADD ECX,0x41
IMUL EAX,ECX
CDQ
MOV ECX,0x64
IDIV ECX
MOV ECX,dword ptr [EDI + 0x4]
SHR ECX,0x8
AND ECX,0x7f
ADD ECX,0xf
IMUL EAX,ECX
CDQ
MOV ECX,0x64
IDIV ECX
floor:
CMP byte ptr [EBX + 0xbc3400],0x0
JZ {flags}
PUSH EAX
MOV EAX,dword ptr [EDI + 0x4]
SHR EAX,0x8
AND EAX,0x7f
ADD EAX,0xf
IMUL EAX,dword ptr [0xbc3454]
CDQ
MOV ECX,0x64
IDIV ECX
MOV EDX,EAX
POP EAX
CMP EAX,EDX
JGE {flags}
MOV EAX,EDX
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

; ---- hook 2: end of player_input_dispatch (0x474526, ESI = player): no R1 while out of breath, unless L1 (0x400) is held
; (L1 + R1 combinations: super shot, quick free kick, ball push, second player)
h2:
PUSH ECX
MOVZX EAX,byte ptr [ESI + 0x12]
MOVZX ECX,byte ptr [ESI + 0x11]
SHL EAX,0x5
ADD EAX,ECX
CMP byte ptr [EAX + 0xbc3400],0x0
JZ {h2done}
TEST dword ptr [ESI + 0xb0],0x400
JNZ {h2done}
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

org 0x40d8a0
; (hooks 5 and 6 sit in another free CC run of the installed exe, 0x40D896-0x40DB81)
; ---- hook 5: HUD update, call of 0x45D030 at 0x782C35: a breath bar of our own under each side's energy bar.
; The energy bar is sprite 0x2C (panel side 0) / 0x3B (side 1) of the HUD sprite table 0x3D3759C, 2 px high, energy x 132 px wide.
; Our sprite (0xBC3460 + side*4, its list 0xBC3468 + side*4, the energy bar it was made for 0xBC3470 + side*4; a new energy
; bar frees ours if it is in the same list, then makes another) is made in the energy bar's list with its texture, and each frame takes
; its visibility, colour (fades), position, and the same rect moved down by dy (float 0xBC3488) with width = meter / max x 132;
; texture 0xBC3478 (u,v,w,h shorts), tint 0xBC348C, 0xBC3490 while out of breath. Side s shows team s xor byte 0x3BE148C.
h5:
PUSHAD
SUB ESP,0x40
; dead ball (restart state byte 0x3BE0AA4 not 0): the game does not run the sprint meter, so every player gains
; [0xBC3494] x (stamina + 15)/100 per frame up to the max, and gets his breath back at the resume level
CMP byte ptr [0x3be0aa4],0x0
JZ {rdone}
MOV ESI,0x3bdcbc0
MOV EDI,0x16
rloop:
MOVZX EBX,byte ptr [ESI + 0x12]
SHL EBX,0x5
MOVZX EAX,byte ptr [ESI + 0x11]
ADD EBX,EAX
IMUL EBP,EBX,0x348
ADD EBP,0x3bcf5a8
MOV EAX,dword ptr [EBP + 0x4]
SHR EAX,0x8
AND EAX,0x7f
ADD EAX,0xf
IMUL EAX,dword ptr [0xbc3494]
CDQ
MOV ECX,0x64
IDIV ECX
ADD EAX,dword ptr [EBP + 0x78]
MOVZX ECX,byte ptr [0x3be12a4]
IMUL ECX,ECX,0x3e8
CMP EAX,ECX
JLE {rcap}
MOV EAX,ECX
rcap:
MOV dword ptr [EBP + 0x78],EAX
CMP EAX,dword ptr [0xbc344c]
JL {rnext}
MOV byte ptr [EBX + 0xbc3400],0x0
rnext:
ADD ESI,0x240
DEC EDI
JNZ {rloop}
rdone:
XOR EDI,EDI
sloop:
MOV EAX,0x2c
TEST EDI,EDI
JZ {sid}
MOV EAX,0x3b
sid:
MOV EBX,dword ptr [EAX*0x4 + 0x3d3759c]
TEST EBX,EBX
JZ {snext}
MOV EBP,dword ptr [EDI*0x4 + 0xbc3460]
TEST EBP,EBP
JZ {make}
CMP EBX,dword ptr [EDI*0x4 + 0xbc3470]
JZ {have}
MOV EAX,dword ptr [EBX]
CMP EAX,dword ptr [EDI*0x4 + 0xbc3468]
JNZ {make}
PUSH EBP
PUSH EAX
CALL 0x94f420
ADD ESP,0x8
make:
MOV dword ptr [EDI*0x4 + 0xbc3460],0x0
MOV dword ptr [EDI*0x4 + 0xbc3470],EBX
PUSH dword ptr [EBX]
CALL 0x94f390
ADD ESP,0x4
TEST EAX,EAX
JZ {snext}
MOV EBP,EAX
MOV dword ptr [EDI*0x4 + 0xbc3460],EBP
MOV EAX,dword ptr [EBX]
MOV dword ptr [EDI*0x4 + 0xbc3468],EAX
PUSH dword ptr [EBX + 0xd0]
PUSH EBP
CALL 0x951e00
ADD ESP,0x8
have:
MOVZX EDX,byte ptr [0x3be148c]
XOR EDX,EDI
MOV ESI,0x3bdcbc0
MOV ECX,0x16
ploop:
CMP byte ptr [ESI + 0x47],0x8
JNC {pn}
MOVZX EAX,byte ptr [ESI + 0x12]
CMP EAX,EDX
JZ {found}
pn:
ADD ESI,0x240
DEC ECX
JNZ {ploop}
MOV byte ptr [EBP + 0x118],0x0
JMP {snext}
found:
SHL EDX,0x5
MOVZX EAX,byte ptr [ESI + 0x11]
ADD EDX,EAX
MOV ESI,EDX
MOV AL,byte ptr [EBX + 0x118]
MOV byte ptr [EBP + 0x118],AL
MOV ECX,dword ptr [0xbc348c]
CMP byte ptr [ESI + 0xbc3400],0x0
JZ {col}
MOV ECX,dword ptr [0xbc3490]
col:
MOV EAX,dword ptr [EBX + 0x9c]
AND EAX,0xff000000
OR EAX,ECX
MOV dword ptr [ESP + 0x38],EAX
LEA EAX,[ESP + 0x38]
PUSH EAX
PUSH EBP
CALL 0x951800
ADD ESP,0x8
PUSH 0xbc3478
PUSH EBP
CALL 0x951960
ADD ESP,0x8
LEA EAX,[ESP + 0x20]
PUSH EAX
PUSH EBX
CALL 0x9519f0
ADD ESP,0x8
LEA EAX,[ESP + 0x20]
PUSH EAX
PUSH EBP
CALL 0x951330
ADD ESP,0x8
PUSH 0x2
PUSH 0x0
LEA EAX,[ESP + 0x8]
PUSH EAX
MOV EAX,EDI
IMUL EAX,EAX,0x54
PUSH dword ptr [EAX + 0x10d2890]
CALL 0x957dc0
ADD ESP,0x10
FLD float ptr [ESP + 0x4]
FADD float ptr [0xbc3488]
FSTP float ptr [ESP + 0x4]
IMUL ECX,ESI,0x348
FILD dword ptr [ECX + 0x3bcf620]
MOVZX EAX,byte ptr [0x3be12a4]
IMUL EAX,EAX,0x3e8
MOV dword ptr [ESP + 0x30],EAX
FIDIV dword ptr [ESP + 0x30]
FMUL float ptr [0xb920b0]
FSTP float ptr [ESP + 0x8]
MOV dword ptr [ESP + 0xc],0x40000000
LEA EAX,[ESP]
PUSH EAX
PUSH EBP
CALL 0x951430
ADD ESP,0x8
snext:
INC EDI
CMP EDI,0x2
JL {sloop}
ADD ESP,0x40
POPAD
JMP 0x45d030

; ---- hook 6: entry of the HUD sprite free 0x7797B0 (id): freeing the energy bar (0x2C / 0x3B) frees our bar of that side too
hfree:
MOV EAX,dword ptr [ESP + 0x4]
XOR ECX,ECX
CMP EAX,0x2c
JZ {fside}
MOV ECX,0x1
CMP EAX,0x3b
JNZ {forig}
fside:
MOV EAX,dword ptr [ECX*0x4 + 0xbc3460]
TEST EAX,EAX
JZ {forig}
MOV dword ptr [ECX*0x4 + 0xbc3460],0x0
PUSH EAX
PUSH dword ptr [ECX*0x4 + 0xbc3468]
CALL 0x94f420
ADD ESP,0x8
forig:
PUSH ESI
MOV ESI,dword ptr [ESP + 0x8]
JMP 0x7797b5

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
org 0x7797b0
JMP {hfree}
; ---- data defaults: K drain 200 %, resume 12000 (20 %), speed cap 7000, recovery floor 50 (40 before the 2026-12-17 feel test)
org 0xbc3448
dd 0xc8
dd 0x2ee0
dd 0x1b58
dd 0x32
; ---- bar: one white texel of the HUD texture (u 0x20, v 0x58, 1 x 1) stretched, tinted with colour 0xBC348C (bytes R G B as
; the sprite's +0x9C; alpha kept from the energy bar), 0xBC3490 while out of breath, dead-ball gain 0xBC3494 (120); dy 3.0 added to the rect's y (y goes down; the sprite position +0xC does not move it)
org 0xbc3478
db 0x20 0x00 0x58 0x00 0x01 0x00 0x01 0x00
dd 0x0
dd 0x0
dd 0x40400000
dd 0xffc000
dd 0x3030ff
dd 0x78

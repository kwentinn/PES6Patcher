"""player_controller_kind 0x471770 sends players 1 and 12 to the keeper input (kind 0 -> keeper_input_ai 0x537720) by
their id alone, so a keeper made a forward (+0x10 = 40) still gets the keeper AI: in state 27 it asks for the keeper action
0x41, which ends in a header pass (state 37). This hooks the two id tests (0x471775: cmp dl,1 / je / cmp dl,0Ch / je,
18 bytes) to a cave that first checks the role: role != 0 -> the outfield path 0x471787.
usage: gkinput.py apply | revert"""
import ctypes, struct, sys
exec(open("natural.py").read().split("P = lambda")[0].split('"""', 2)[2])
k.VirtualAllocEx.restype = ctypes.c_void_p
k.VirtualAllocEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_ulong, ctypes.c_ulong]
k.VirtualProtectEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_ulong, ctypes.c_void_p]
SITE, BACK, KEEPER = 0x471775, 0x471787, 0x471890
ORIG = bytes.fromhex("80 fa 01 0f 84 12 01 00 00 80 fa 0c 0f 84 09 01 00 00")
def patch(a, data):
    old = ctypes.c_ulong()
    k.VirtualProtectEx(h, a, len(data), 0x40, ctypes.byref(old)); w(a, f"{len(data)}s", data)
    k.VirtualProtectEx(h, a, len(data), old.value, ctypes.byref(old))
rel = lambda frm, size, to: struct.pack("<i", to - (frm + size))
cur = read(SITE, len(ORIG))
if sys.argv[1] == "revert":
    if cur != ORIG:
        patch(SITE, ORIG)
    print("reverted"); sys.exit()
assert cur == ORIG, cur.hex(" ")
c = k.VirtualAllocEx(h, None, 0x100, 0x3000, 0x40)
s = b"\x80\x7e\x10\x00"                                   # cmp byte [esi+10h], 0   (role)
s += b"\x0f\x85" + rel(c + len(s), 6, BACK)               # jne outfield path
s += b"\x80\xfa\x01" ; s += b"\x0f\x84" + rel(c + len(s), 6, KEEPER)   # cmp dl,1 ; je keeper
s += b"\x80\xfa\x0c" ; s += b"\x0f\x84" + rel(c + len(s), 6, KEEPER)   # cmp dl,0Ch ; je keeper
s += b"\xe9" + rel(c + len(s), 5, BACK)                    # jmp outfield path
w(c, f"{len(s)}s", s)
patch(SITE, b"\xe9" + rel(SITE, 5, c) + b"\x90" * (len(ORIG) - 5))
print(f"applied, cave at {c:#x}")

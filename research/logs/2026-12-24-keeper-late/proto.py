"""Prototype "keeper up only when behind at the end of the second half", applied in the running game to the corner
cave of the current code (1.56.0, see load.py):
- the score compared is the one of the keeper's team byte (+0x12), not of his block: the blocks change teams at
  half-time and the score does not;
- "late" is the second half (or the second half of extra time) with 5 game minutes or less left (read from the
  game's own countdown), not the frame counter 0x3A87258 >= 8040.
usage: proto.py apply|revert|show. The original bytes are kept in proto-undo.txt."""
import ctypes, re, struct, subprocess, sys, pathlib

HOOK, HELPER, SCORE = 0x54F8A0, 0x413000, 0x3A873A0
KEEPERS = (0x3BDC980 + 0x240, 0x3BDC980 + 0x240 * 12)
k = ctypes.WinDLL("kernel32", use_last_error=True)
k.OpenProcess.restype = ctypes.c_void_p
for fn in (k.ReadProcessMemory, k.WriteProcessMemory):
    fn.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_void_p]
k.VirtualProtectEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_ulong, ctypes.c_void_p]
out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq PES6.exe", "/FO", "CSV", "/NH"]).decode("mbcs")
h = k.OpenProcess(0x38, False, int(out.split('","')[1]))
undo = pathlib.Path(__file__).with_name("proto-undo.txt")


def read(a, n):
    b = ctypes.create_string_buffer(n)
    if not k.ReadProcessMemory(h, a, b, n, None):
        raise OSError(ctypes.get_last_error())
    return b.raw


def write(a, data):
    old = ctypes.c_ulong()
    k.VirtualProtectEx(h, a, len(data), 0x40, ctypes.byref(old))
    if not k.WriteProcessMemory(h, a, data, len(data), None):
        raise OSError(ctypes.get_last_error())
    k.VirtualProtectEx(h, a, len(data), old.value, ctypes.byref(old))


def d(v):
    return struct.pack("<I", v)


def late():
    """CF clear when it is late, set otherwise. Keeps eax."""
    code = bytearray()
    code += b"\x50"                                                   # push eax (the defence keeps the players wanted in it)
    code += b"\x80\x3D" + d(0x3BE1480) + b"\x2D\x74\x09"              # cmp byte [start minute], 45 ; je check
    code += b"\x80\x3D" + d(0x3BE1480) + b"\x69\x75\x00"              # cmp byte [start minute], 105 ; jne no
    jne = len(code) - 1
    code += b"\xDB\x05" + d(0x3BE098C)                                # fild dword [frames left in the period]
    code += b"\xD8\x0D" + d(0x3BE147C)                                # fmul dword [game seconds per real second]
    code += b"\x0F\xB6\x05" + d(0x3BE12A4)                            # movzx eax, byte [frames a second]
    code += b"\x69\xC0" + d(300)                                      # imul eax, eax, 300   (5 game minutes)
    code += b"\x50\xDB\x04\x24\x58"                                   # push eax ; fild dword [esp] ; pop eax
    code += b"\xDE\xD9\xDF\xE0\xF6\xC4\x01\x75\x00"                   # fcompp ; fnstsw ax ; test ah, 1 ; jnz no
    jnz = len(code) - 1
    code += b"\x58\xF8\xC3"                                           # pop eax ; clc ; ret   (late)
    no = len(code)
    code += b"\x58\xF9\xC3"                                           # no: pop eax ; stc ; ret
    code[jne] = no - (jne + 1)
    code[jnz] = no - (jnz + 1)
    return bytes(code)


def behind_and_late(keeper):
    """CF clear when the keeper's team is behind and it is late. Clobbers eax and edx."""
    code = b"\x0F\xB6\x15" + d(keeper + 0x12)                         # movzx edx, byte [keeper's team]
    code += b"\x0F\xBF\x04\x55" + d(SCORE)                            # movsx eax, word [edx*2 + goals]
    code += b"\x83\xF2\x01"                                           # xor edx, 1
    code += b"\x66\x3B\x04\x55" + d(SCORE)                            # cmp ax, word [edx*2 + goals]
    code += b"\x7C\x02\xF9\xC3"                                       # jl late ; stc ; ret
    return code + late()


mode = sys.argv[1]
if mode == "revert":
    for line in undo.read_text().split():
        a, hexa = line.split(":")
        write(int(a, 16), bytes.fromhex(hexa))
    undo.unlink()
    print("reverted")
    sys.exit()

jump = read(HOOK, 5)
assert jump[0] == 0xE9, "no hook at the state-7 start: " + jump.hex()
at = HOOK + 5 + struct.unpack("<i", jump[1:])[0]
body = read(at, 0x400)
TIME = (re.escape(b"\x80\x3D" + d(0x3BE148C) + b"\x01\x0F\x82") + b"(....)"
        + re.escape(b"\x81\x3D" + d(0x3A87258) + d(8040) + b"\x0F\x82") + b"(....)")
keeper = []
for team in (0, 1):
    pattern = re.escape(b"\x0F\xBF\x05" + d(SCORE + 2 * team) + b"\x0F\xBF\x15" + d(SCORE + 2 * (1 - team))
                        + b"\x39\xD0\x0F\x8D") + b"....(?:" + TIME + b")"
    keeper += list(re.finditer(pattern, body, re.S))
defence = [m for m in re.finditer(TIME, body, re.S) if not any(k_.start() < m.start() < k_.end() for k_ in keeper)]
print("cave", hex(at), "keeper tests", [hex(at + m.start()) for m in keeper], "defence", [hex(at + m.start()) for m in defence])
if mode == "apply":
    assert len(keeper) == 2 and len(defence) == 1 and not undo.exists()
    blocks = [late(), behind_and_late(KEEPERS[0]), behind_and_late(KEEPERS[1])]
    code = b"".join(blocks)
    before = read(HELPER, len(code))
    assert before == b"\xCC" * len(code), "helper room not free: " + before.hex()
    saved = [f"{HELPER:X}:{before.hex()}"]
    write(HELPER, code)
    targets = [HELPER + len(blocks[0]), HELPER + len(blocks[0]) + len(blocks[1]), HELPER]
    for m, helper in zip(keeper + defence, targets):
        start = at + m.start()
        target = at + m.end() + struct.unpack("<i", m.group(m.lastindex))[0]     # where the last jb went
        new = b"\xE8" + struct.pack("<i", helper - (start + 5)) + b"\x0F\x82" + struct.pack("<i", target - (start + 11))
        new += b"\x90" * (len(m.group(0)) - len(new))
        saved.append(f"{start:X}:{m.group(0).hex()}")
        write(start, new)
    undo.write_text("\n".join(saved))
    print("applied, helpers", len(code), "bytes")

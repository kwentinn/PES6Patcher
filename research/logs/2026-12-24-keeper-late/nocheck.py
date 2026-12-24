"""Removes, in the corner cave loaded by load.py, the keeper's score and clock tests (jge .next ; call late ; jb .next) so that
he goes up on every corner. usage: nocheck.py [cave address, 0x5514800]"""
import sys
exec(open("natural.py").read().split("P = lambda")[0].split('"""', 2)[2])
at = int(sys.argv[1], 16) if len(sys.argv) > 1 else 0x5514800
body = bytearray(read(at, 821))
n, i = 0, 0
while True:
    i = body.find(b"\x0F\x8D", i)
    if i < 0:
        break
    if body[i + 6] == 0xE8 and body[i + 11:i + 13] == b"\x0F\x82" and body[i - 8:i - 4] == b"\x66\x3B\x04\x55":
        body[i:i + 17] = b"\x90" * 17
        n += 1
    i += 1
assert n == 2, n
k.VirtualProtectEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_ulong, ctypes.c_void_p]
old = ctypes.c_ulong()
k.VirtualProtectEx(h, at, len(body), 0x40, ctypes.byref(old))
w(at, f"{len(body)}s", bytes(body))
k.VirtualProtectEx(h, at, len(body), old.value, ctypes.byref(old))
print("keeper tests removed:", n)

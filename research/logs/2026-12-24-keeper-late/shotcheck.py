"""Records, for every call of cpu_first_time_shot_check 0x63F770 (the computer's "shoot first time?" test, reached from
cpu_chaser_state_update 0x641F20 in player state 27), the last checkpoint the player reached, so we know which condition
refuses the header at goal. Checkpoints (byte per player id, cave in VirtualAllocEx memory, stubs jumped to from the code):
 1 entry  (fails here: +0x24 zero, difficulty 0 or a carrier)      2 0x63F7A0 (fails: shooting zone or +0x124 >= 0x2400000)
 3 0x63F80F (fails: ball 2-6 m away, 0x40000 < d2 < 0x240000)        4 0x63F84E (fails: 0x3BE1266 zero or the ball path misses)
 5 0x63F8E7 trajectory ok (fails: cone to goal >= 0x3000 -> goes on at 8)   6 0x63F90E cone ok (lane / difficulty)
 7 0x63F969 returns 1 (shot)   8 0x63F97C second test (fails: +0x124 radius)   9 0x63F9AF radius ok (fails: facing cone)
usage: shotcheck.py SECONDS. Puts the original bytes back at the end; the cave memory is left allocated."""
import ctypes, struct, sys, time
exec(open("natural.py").read().split("P = lambda")[0].split('"""', 2)[2])
P = lambda i: 0x3BDC980 + 0x240 * i
k.VirtualAllocEx.restype = ctypes.c_void_p
k.VirtualAllocEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_ulong, ctypes.c_ulong]
k.VirtualProtectEx.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_ulong, ctypes.c_void_p]
base = k.VirtualAllocEx(h, None, 0x1000, 0x3000, 0x40)
CUR, FIN, CNT, code = base, base + 0x20, base + 0x40, base + 0x100
d32 = lambda v: struct.pack("<I", v & 0xFFFFFFFF)
rel = lambda frm, to: d32(to - (frm + 5))
SITES = [  # address, original bytes, checkpoint
    (0x63F779, "8a 46 24 57 33 ed", 1), (0x63F7A0, "56 e8 5a d2 e4 ff", 2), (0x63F80F, "d9 44 24 24 e8 d8 b4 dd ff", 3),
    (0x63F84E, "0f b6 05 66 12 be 03", 4), (0x63F8E7, "8b 7c 24 10 8b 4c 24 24", 5), (0x63F90E, "0f b6 46 12 0f b6 4e 11", 6),
    (0x63F969, "5b 5f 5e b0 01", 7), (0x63F97C, "0f b6 56 12 0f b6 46 11", 8), (0x63F9AF, "0f b6 56 12 0f b6 46 11", 9)]
def patch(a, data):
    old = ctypes.c_ulong()
    k.VirtualProtectEx(h, a, len(data), 0x40, ctypes.byref(old)); w(a, f"{len(data)}s", data)
    k.VirtualProtectEx(h, a, len(data), old.value, ctypes.byref(old))
stubs, at = b"", code
for a, hexb, n in SITES:
    orig = bytes.fromhex(hexb)
    assert read(a, len(orig)) == orig, hex(a)
    s = b"\x50\x0f\xb6\x06"                                    # push eax ; movzx eax, byte [esi] (player id)
    if n == 1:
        s += b"\x51\x8a\x88" + d32(CUR) + b"\x88\x88" + d32(FIN) + b"\x59"   # fin[id] = cur[id]
        s += b"\xff\x04\x85" + d32(CNT)                         # inc dword [cnt + id*4]
    s += b"\xc6\x80" + d32(CUR) + bytes([n]) + b"\x58"          # mov byte [cur + id], n ; pop eax
    rep = orig
    if orig[-5] == 0xE8:                                        # replay a call with its target
        tgt = a + len(orig) + struct.unpack("<i", orig[-4:])[0]
        rep = orig[:-5] + b"\xe8" + rel(at + len(s) + len(orig) - 5, tgt)
    s += rep + b"\xe9" + rel(at + len(s) + len(rep), a + len(orig))
    stubs += s; SITES[SITES.index((a, hexb, n))] = (a, orig, at); at += len(s)
w(code, f"{len(stubs)}s", stubs)
for a, orig, st in SITES:
    patch(a, b"\xe9" + rel(a, st) + b"\x90" * (len(orig) - 5))
print(f"cave at {base:#x}, {len(SITES)} checkpoints", flush=True)
t0 = time.time(); seen = [0] * 23; tally = {}
out = open(f"shotcheck-{int(t0)}.csv", "w")
out.write("t,id,role,state,restart,carrier,calls,fin,cur,kx,kz,bx,bh,bz\n")
try:
    while time.time() - t0 < float(sys.argv[1]):
        mem = read(base, 0xC0)
        cnt = struct.unpack("<23I", mem[0x40:0x40 + 92])
        for i in range(1, 23):
            if cnt[i] != seen[i]:
                seen[i] = cnt[i]; fin = mem[0x20 + i]
                K = P(i); role = u(K + 0x10, "B")
                keyk = ("keeper-up" if i in (1, 12) and role else "keeper" if i in (1, 12) else "other", fin)
                tally[keyk] = tally.get(keyk, 0) + 1
                if i in (1, 12):
                    B = u(0xBCCE94, "I")
                    out.write(f"{time.time() - t0:.3f},{i},{role},{u(K + 0x16, 'B')},{u(0x3BE0AA4, 'B')},{u(0x3BE09CC, 'B')},"
                              f"{cnt[i]},{fin},{mem[i]},{u(K + 0xE0, 'f'):.0f},{u(K + 0xE8, 'f'):.0f},"
                              f"{u(B + 0x10, 'f'):.0f},{u(B + 0x14, 'f'):.0f},{u(B + 0x18, 'f'):.0f}\n"); out.flush()
        time.sleep(0.002)
finally:
    for a, orig, st in SITES:
        patch(a, orig)
    print("original bytes back", flush=True)
    for key in sorted(tally):
        print(key, tally[key], flush=True)

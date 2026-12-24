"""Writes the patches.json entry "keeper-late" from the exe built by the current code (CornerBox + CornerKeeper
only on the reference exe), with the same edits as proto.py. usage: entry.py current.exe patches.json"""
import json, re, struct, sys
src = open("proto.py").read()
ns = {"struct": struct}
exec(src.split("def d(v):")[0].split("k = ctypes")[0].split("import ctypes, re, struct, subprocess, sys, pathlib")[1], ns)
exec("def d(v):" + src.split("def d(v):")[1].split("mode = sys.argv[1]")[0], ns)
d_, late, behind, SCORE, HELPER, KEEPERS = ns["d"], ns["late"], ns["behind_and_late"], ns["SCORE"], ns["HELPER"], ns["KEEPERS"]
exe = open(sys.argv[1], "rb").read()
pe = struct.unpack_from("<I", exe, 0x3C)[0]
n, opt = struct.unpack_from("<H", exe, pe + 6)[0], struct.unpack_from("<H", exe, pe + 20)[0]
base = struct.unpack_from("<I", exe, pe + 52)[0]
secs = [struct.unpack_from("<IIII", exe, pe + 24 + opt + 40 * i + 8) for i in range(n)]


def off(va):
    return next(ro + va - base - rva for vs, rva, rs, ro in secs if base + rva <= va < base + rva + max(vs, rs))


at = 0x54F8A0 + 5 + struct.unpack_from("<i", exe, off(0x54F8A0) + 1)[0]
body = exe[off(at):off(at) + 0x400]
TIME = (re.escape(b"\x80\x3D" + d_(0x3BE148C) + b"\x01\x0F\x82") + b"(....)"
        + re.escape(b"\x81\x3D" + d_(0x3A87258) + d_(8040) + b"\x0F\x82") + b"(....)")
keeper = [m for t in (0, 1) for m in re.finditer(re.escape(b"\x0F\xBF\x05" + d_(SCORE + 2 * t) + b"\x0F\xBF\x15" + d_(SCORE + 2 - 2 * t)
          + b"\x39\xD0\x0F\x8D") + b"....(?:" + TIME + b")", body, re.S)]
defence = [m for m in re.finditer(TIME, body, re.S) if not any(k.start() < m.start() < k.end() for k in keeper)]
assert len(keeper) == 2 and len(defence) == 1
blocks = [late(), behind(KEEPERS[0]), behind(KEEPERS[1])]
code = b"".join(blocks)
assert exe[off(HELPER):off(HELPER) + len(code)] == b"\xCC" * len(code)
hexa = lambda b: b.hex(" ").upper()
items = [{"address": f"0x{HELPER:X}", "original": hexa(b"\xCC" * len(code)), "patched": hexa(code)}]
targets = [HELPER + len(blocks[0]), HELPER + len(blocks[0]) + len(blocks[1]), HELPER]
for m, helper in zip(keeper + defence, targets):
    start = at + m.start()
    target = at + m.end() + struct.unpack("<i", m.group(m.lastindex))[0]
    new = b"\xE8" + struct.pack("<i", helper - (start + 5)) + b"\x0F\x82" + struct.pack("<i", target - (start + 11))
    new += b"\x90" * (len(m.group(0)) - len(new))
    items.append({"address": f"0x{start:X}", "original": hexa(m.group(0)), "patched": hexa(new)})
about = ("PROTOTYPE 2026-12-24 (#147, branch night/keeper-late-corner). For an exe built by 1.56.0 with CornerBox and CornerKeeper only "
         "(the original bytes are checked). (1) the keeper's score is read by his team byte (+0x12), not by his block: the blocks change teams "
         "at half-time, the score does not, so the keeper of the LEADING team went up in the second half; (2) late = second half (or second "
         "half of extra time) with 5 game minutes or less left, from the countdown 0x3BE098C, not the frame counter 0x3A87258 >= 8040 "
         "(minute 85 only in 5-minute matches). The same time test replaces the one of the defence's extra man.")
text = open(sys.argv[2], encoding="utf-8", newline="").read()
entry = json.dumps({"keeper-late": {"about": about, "bytes": items}}, indent=2)[1:-1].rstrip()
assert '"keeper-late"' not in text
end = text.rstrip().rfind("}")
new = text[:end].rstrip() + "," + entry.replace("\n", "\r\n" if "\r\n" in text else "\n") + ("\r\n}\r\n" if "\r\n" in text else "\n}\n")
json.loads(new)
open(sys.argv[2], "w", encoding="utf-8", newline="").write(new)
print("entry written:", len(items), "sites, helpers", len(code), "bytes")

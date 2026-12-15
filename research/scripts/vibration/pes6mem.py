"""Minimal ReadProcessMemory/WriteProcessMemory access to PES6 (no debugger)."""
import ctypes, ctypes.wintypes as w, struct, subprocess
k = ctypes.WinDLL("kernel32", use_last_error=True)
k.OpenProcess.restype = w.HANDLE
k.ReadProcessMemory.argtypes = [w.HANDLE, w.LPCVOID, w.LPVOID, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
k.WriteProcessMemory.argtypes = [w.HANDLE, w.LPVOID, w.LPCVOID, ctypes.c_size_t, ctypes.POINTER(ctypes.c_size_t)]
BALL_PTR, CARRIER = 0xBCCE94, 0x3BE09CC

def find_pid(name="PES6.exe"):
    out = subprocess.run(["tasklist", "/FI", f"IMAGENAME eq {name}", "/FO", "CSV", "/NH"], capture_output=True, text=True, encoding="mbcs", errors="replace").stdout
    for line in out.splitlines():
        p = line.strip('"').split('","')
        if len(p) > 1 and p[0].lower() == name.lower():
            return int(p[1])
    return None

class Game:
    def __init__(self, pid=None):
        pid = pid or find_pid()
        if not pid: raise SystemExit("PES6 not running")
        self.h = k.OpenProcess(0x0010 | 0x0020 | 0x0008 | 0x0400, False, pid)
        if not self.h: raise OSError(ctypes.get_last_error())
    def read(self, addr, n):
        buf = ctypes.create_string_buffer(n); got = ctypes.c_size_t()
        if not k.ReadProcessMemory(self.h, addr, buf, n, ctypes.byref(got)): return None
        return buf.raw
    def write(self, addr, data):
        got = ctypes.c_size_t()
        return k.WriteProcessMemory(self.h, addr, data, len(data), ctypes.byref(got))
    def u32(self, addr):
        b = self.read(addr, 4); return struct.unpack("<I", b)[0] if b else None
    def ball(self):
        return self.u32(BALL_PTR)

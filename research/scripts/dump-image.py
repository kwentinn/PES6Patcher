"""Read-only copy of the running game's exe image (and any other executable memory) to files.
Usage: python dump-image.py <out folder>   -> image.bin (0x400000.., zeros where not committed) and extra-<addr>.bin"""
import ctypes as C, ctypes.wintypes as W, os, subprocess, sys

LO, HI = 0x400000, 0x5513000

class MBI(C.Structure):
    _fields_ = [('base', C.c_void_p), ('alloc_base', C.c_void_p), ('alloc_protect', W.DWORD), ('pad', W.DWORD),
                ('size', C.c_size_t), ('state', W.DWORD), ('protect', W.DWORD), ('type', W.DWORD)]

k = C.windll.kernel32
k.OpenProcess.restype = W.HANDLE
k.VirtualQueryEx.argtypes = [W.HANDLE, C.c_void_p, C.POINTER(MBI), C.c_size_t]
k.ReadProcessMemory.argtypes = [W.HANDLE, C.c_void_p, C.c_void_p, C.c_size_t, C.POINTER(C.c_size_t)]

def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    line = subprocess.check_output(['tasklist', '/FI', 'IMAGENAME eq PES6.exe', '/FO', 'CSV', '/NH'], text=True, errors='replace')
    pid = int(line.split(',')[1].strip('"'))
    h = k.OpenProcess(0x0410, False, pid)  # query + vm read
    image = bytearray(HI - LO)
    addr, mbi, extra = 0x10000, MBI(), []
    while addr < 0x7FFF0000 and k.VirtualQueryEx(h, addr, C.byref(mbi), C.sizeof(mbi)):
        base, size = mbi.base or 0, mbi.size
        if mbi.state == 0x1000 and not mbi.protect & 0x101:  # committed, readable
            inside = LO <= base < HI
            executable = mbi.protect & 0xF0 and mbi.type != 0x1000000  # not another module's image
            if inside or executable:
                buf = (C.c_char * size)()
                got = C.c_size_t()
                if k.ReadProcessMemory(h, base, buf, size, C.byref(got)):
                    if inside:
                        image[base - LO:base - LO + got.value] = buf.raw[:got.value][:HI - base]
                    else:
                        open(os.path.join(out, f'extra-{base:08X}.bin'), 'wb').write(buf.raw[:got.value])
                        extra.append((base, size, mbi.protect))
        addr = base + size
    open(os.path.join(out, 'image.bin'), 'wb').write(image)
    print('pid', pid, 'extra executable regions:', ' '.join(f'{b:08X}+{s:X}({p:X})' for b, s, p in extra))

main()

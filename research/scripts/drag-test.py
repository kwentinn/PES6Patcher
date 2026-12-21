"""Fires the loose ball high in the air (out of reach) at several speeds and logs x, height, speed, vertical speed, to
check the air drag. Writes to the running game. Usage: python drag-test.py out.csv"""
import ctypes as C, struct, subprocess, sys, time
k = C.windll.kernel32
line = subprocess.check_output(['tasklist', '/FI', 'IMAGENAME eq PES6.exe', '/FO', 'CSV', '/NH'], text=True, errors='replace')
h = k.OpenProcess(0x0438, False, int(line.split(',')[1].strip('"')))
def read(a, n):
    b = (C.c_char * n)(); got = C.c_size_t()
    k.ReadProcessMemory(h, C.c_void_p(a), b, n, C.byref(got)); return b.raw
def write(a, data):
    got = C.c_size_t(); k.WriteProcessMemory(h, C.c_void_p(a), data, len(data), C.byref(got))
with open(sys.argv[1], 'w') as out:
    out.write('try,speed0,ms,x,y,z,speed,vy,spin\n')
    n = 0
    for speed0 in [12000, 20000, 26000, 30000, 36000] * 3:
        while read(0x3BE0AA4, 1)[0] != 0 or read(0x3BE09CC, 1)[0] != 0:
            time.sleep(0.05)
        ball = struct.unpack('<I', read(0xBCCE94, 4))[0]
        block = bytearray(read(ball + 0x10, 0x4A))
        pos = struct.pack('<fff', -9000.0, -3000.0, 0.0)
        block[0:12] = pos; block[0x10:0x1C] = pos
        struct.pack_into('<f', block, 0x20, -1500.0)   # +0x30 vertical speed (upwards)
        struct.pack_into('<i', block, 0x40, speed0)    # +0x50
        struct.pack_into('<H', block, 0x48, 0)         # +0x58 direction +x
        write(ball + 0x10, bytes(block))
        n += 1
        t0 = time.perf_counter(); last = None
        while (t := time.perf_counter() - t0) < 0.45:
            d = read(ball + 0x10, 0x70)
            x, y, z = struct.unpack_from('<fff', d, 0)
            vy = struct.unpack_from('<f', d, 0x20)[0]
            v = struct.unpack_from('<i', d, 0x40)[0]
            spin = struct.unpack_from('<i', d, 0x64)[0]
            if (x, v) != last:
                out.write(f'{n},{speed0},{t*1000:.1f},{x:.0f},{y:.0f},{z:.0f},{v},{vy:.0f},{spin}\n'); last = (x, v)
            time.sleep(0.004)
        time.sleep(3)
print('done', n)

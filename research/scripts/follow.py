"""Polls the order table 0x3BCE2FC of the running PES6 and writes one line per change of a counter-run order (type 7),
with its player's state. Read-only. Usage: python -I follow.py SECONDS OUT.tsv"""
import ctypes
import struct
import subprocess
import sys
import time

k32 = ctypes.WinDLL('kernel32', use_last_error=True)
k32.OpenProcess.restype = ctypes.c_void_p
k32.ReadProcessMemory.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t, ctypes.c_void_p]
pid = int(subprocess.check_output(['powershell', '-NoProfile', '-Command', '(Get-Process PES6).Id']).split()[0])
handle = k32.OpenProcess(0x0410, False, pid)


def read(address, size):
    buffer = ctypes.create_string_buffer(size)
    if not k32.ReadProcessMemory(handle, address, buffer, size, None):
        raise OSError(ctypes.get_last_error())
    return buffer.raw


end = time.perf_counter() + float(sys.argv[1])
last = {}
with open(sys.argv[2], 'w') as out:
    out.write('ms\tslot\ttype\tage\tleft\tplayer\tprio\tstate\tmode\tball_m\tmarker\tothers\tf201\n')
    while time.perf_counter() < end:
        table = read(0x3BCE2FC, 22 * 0x40)
        now = int(time.perf_counter() * 1000)
        orders = [struct.unpack_from('<III', table, i * 0x40) + (table[i * 0x40 + 0x10], table[i * 0x40 + 0x11]) for i in range(22)]
        for slot, (kind, age, left, player, priority) in enumerate(orders):
            previous = last.get(slot)
            if kind != 7 and previous is None:
                continue
            if kind != 7:
                pid_, _ = previous
                p = read(0x3BDC980 + (pid_ % 23) * 0x240, 0x240)
                distance = (struct.unpack_from('<I', p, 0x110)[0] ** 0.5) / 256
                out.write('%d\t%d\tEND(%d)\t\t\t%d\t\t%d\t%d\t%.1f\t%d\t\n' % (now, slot, kind, pid_, p[0x16], p[0x1DD], distance, p[0x1D9]))
                del last[slot]
                continue
            p = read(0x3BDC980 + (player % 23) * 0x240, 0x240)
            key = (player, (age, p[0x16], p[0x1DD], p[0x201]))
            if previous != key:
                distance = (struct.unpack_from('<I', p, 0x110)[0] ** 0.5) / 256
                others = ','.join('%d:%d' % (o[0], o[4]) for i, o in enumerate(orders) if i != slot and o[0] and o[3] == player)
                out.write('%d\t%d\t7\t%d\t%d\t%d\t%d\t%d\t%d\t%.1f\t%d\t%s\t%d\n' % (now, slot, age, left, player, priority, p[0x16], p[0x1DD], distance, p[0x1D9], others, p[0x201]))
                last[slot] = key
        time.sleep(0.001)

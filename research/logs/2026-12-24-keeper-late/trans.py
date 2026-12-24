import csv, sys
for f in sys.argv[1:]:
    r = list(csv.DictReader(open(f)))
    print(f)
    prev, last = None, -9
    for x in r:
        key = (x["restart"], x["state"], x["role"], x["mode"], x["sub"], int(x["kx"]) > 9216, x["carrier"])
        if key != prev or float(x["t"]) - last > 1:
            print("  t=%6s rs=%s kx=%6s kz=%5s state=%3s role=%2s mode=%2s sub=%s ballx=%6s carrier=%s" % tuple(x[k] for k in ("t", "restart", "kx", "kz", "state", "role", "mode", "sub", "ballx", "carrier")))
            prev, last = key, float(x["t"])

import ctypes, sys, time
x = ctypes.WinDLL("xinput1_4")
class GP(ctypes.Structure):
    _fields_=[("b",ctypes.c_ushort),("lt",ctypes.c_ubyte),("rt",ctypes.c_ubyte),("lx",ctypes.c_short),("ly",ctypes.c_short),("rx",ctypes.c_short),("ry",ctypes.c_short)]
class ST(ctypes.Structure):
    _fields_=[("pkt",ctypes.c_uint),("gp",GP)]
class VIB(ctypes.Structure):
    _fields_=[("l",ctypes.c_ushort),("r",ctypes.c_ushort)]
found=[]
for i in range(4):
    s=ST(); r=x.XInputGetState(i, ctypes.byref(s))
    print("slot",i,"connected" if r==0 else f"absent ({r})")
    if r==0: found.append(i)
if found and "rumble" in sys.argv:
    i=found[0]
    x.XInputSetState(i, ctypes.byref(VIB(40000,40000))); time.sleep(0.4)
    x.XInputSetState(i, ctypes.byref(VIB(0,0))); print("rumbled slot",i)

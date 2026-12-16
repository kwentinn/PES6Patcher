# Animations with a ball touch frame (descriptor word +8) whose follow-up (word +6) is a run of the
# 554 family; posture checks as in bvh-cross.py (pelvis sideways travel, ankles crossed, forward lean).
# Usage: python bvh-touch-runs.py research/scripts/bvh-fk.py research/reference/anims
import sys,math,glob,os,struct
src=open(sys.argv[1]).read().split("def curves")[0]; g={}; exec(src,g); load=g["load"]; fk=g["fk"]
base=sys.argv[2]; fam={554,555,562,692,650,696}
for b in sorted(glob.glob(f"{base}/anim_*.bin")):
    i=int(os.path.basename(b)[5:9]); d=open(b,'rb').read(16)
    if len(d)<10: continue
    fol,tch=struct.unpack_from('<H',d,6)[0],struct.unpack_from('<H',d,8)[0]
    if fol not in fam or not tch: continue
    bv=b[:-4]+'.bvh'
    if not os.path.exists(bv): print(f"{i:4} follow {fol} touch {tch*2} (no bvh)"); continue
    J,F=load(bv); P=[fk(J,f) for f in F]
    px=[p['pelvis'][0] for p in P]; gap=[p['ankle_r'][0]-p['ankle_l'][0] for p in P]
    s=1 if P[0]['hip_r'][0]-P[0]['hip_l'][0]>0 else -1
    lean=[math.degrees(math.atan2((p['shoulder_r'][2]+p['shoulder_l'][2])/2-p['pelvis'][2],(p['shoulder_r'][1]+p['shoulder_l'][1])/2-p['pelvis'][1])) for p in P]
    print(f"{i:4} follow {fol} touch {tch*2:2} byte0 {d[0]:02x} frames {len(F):3} pelvis x {px[0]:5.0f}->{px[-1]:4.0f} range {max(px)-min(px):3.0f} crossed {sum(1 for x in gap if x*s<0):2} mingap {min(x*s for x in gap):5.0f} lean {sum(lean)/len(lean):5.1f}")

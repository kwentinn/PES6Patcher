# Lateral checks of BVH animations: pelvis sideways travel, start pelvis x, forward lean,
# frames where the ankles cross (right ankle left of the left ankle: crossover step).
# Usage: python bvh-cross.py research/scripts/bvh-fk.py research/reference/anims 65,69,70
import sys,math
src=open(sys.argv[1]).read().split("def curves")[0]; g={}; exec(src,g); load=g["load"]; fk=g["fk"]
for i in sys.argv[3].split(','):
    J,F=load(f"{sys.argv[2]}/anim_{int(i):04d}.bvh"); P=[fk(J,f) for f in F]
    px=[p['pelvis'][0] for p in P]; gap=[p['ankle_r'][0]-p['ankle_l'][0] for p in P]
    hip=P[0]['hip_r'][0]-P[0]['hip_l'][0]; sign=1 if hip>0 else -1
    cross=sum(1 for d in gap if d*sign<0)
    lean=[math.degrees(math.atan2(((p['shoulder_r'][2]+p['shoulder_l'][2])/2-p['pelvis'][2]),((p['shoulder_r'][1]+p['shoulder_l'][1])/2-p['pelvis'][1]))) for p in P]
    print(f"{i:>4}: frames {len(F):3}  pelvis x {px[0]:6.0f} -> {px[-1]:5.0f} (range {max(px)-min(px):4.0f})  ankles crossed {cross:2}/{len(F)}  min gap {min(d*sign for d in gap):5.0f}  lean fwd {sum(lean)/len(lean):5.1f}")

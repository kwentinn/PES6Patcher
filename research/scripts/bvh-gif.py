# Animated GIFs of the BVH files from pes6r anims, rendered by Blender without a window, assembled by ffmpeg.
# blender --background --factory-startup --python research/scripts/bvh-gif.py -- <bvh dir> <out dir> <ffmpeg.exe> [selection]
# selection: "3,182,908" (ids) or "i/n" (every n-th file starting at the i-th, to run n Blenders in parallel); default all.
# Two views side by side: the left one from the front of the scene (as bvh-preview.py), the right one turned by 90 degrees.
# Right side red (_r), left side blue (_l), the rest grey; a dark line is the ground. Existing GIFs are skipped.
import sys, os, glob, math, time, shutil, subprocess, tempfile, bpy
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
bvh_dir, out_dir, ffmpeg = argv[0], argv[1], argv[2]
sel = argv[3] if len(argv) > 3 else ""
files = sorted(glob.glob(os.path.join(bvh_dir, "anim_*.bvh")))
if "/" in sel:
    i, n = (int(x) for x in sel.split("/")); files = files[i::n]
elif sel:
    ids = {int(x) for x in sel.split(",")}; files = [f for f in files if int(os.path.basename(f)[5:9]) in ids]
os.makedirs(out_dir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
mats = {}
for name, rgb in (("r", (0.9, 0.15, 0.1)), ("l", (0.1, 0.3, 0.95)), ("c", (0.75, 0.75, 0.75)), ("g", (0.2, 0.2, 0.2))):
    m = bpy.data.materials.new(name); m.diffuse_color = (*rgb, 1); mats[name] = m
order = list(mats)
curve = bpy.data.curves.new("poses", 'CURVE'); curve.dimensions = '3D'; curve.bevel_depth = 0.022; curve.bevel_resolution = 2
for m in mats.values(): curve.materials.append(m)
scene.collection.objects.link(bpy.data.objects.new("poses", curve))
cam_data = bpy.data.cameras.new("cam"); cam_data.type = 'ORTHO'
cam = bpy.data.objects.new("cam", cam_data); scene.collection.objects.link(cam); scene.camera = cam
cam.rotation_euler = (math.pi / 2, 0, 0)  # looks along +Y, like the default view of bvh-preview.py
scene.render.engine = 'BLENDER_WORKBENCH'
scene.display.shading.color_type = "MATERIAL"
scene.display.shading.light = 'STUDIO'
scene.render.resolution_x, scene.render.resolution_y = 640, 360
scene.render.image_settings.file_format = 'PNG'
scene.world = bpy.data.worlds.new("w"); scene.world.color = (1, 1, 1)

GAP = 1.0  # half distance between the two views
turn = Matrix.Rotation(math.pi / 2, 4, 'Z')

def segments(arm, pivot):
    """Bones of the current frame for both views: (head, tail, material)."""
    out = []
    for pb in arm.pose.bones:
        mat = order.index("r" if pb.name.endswith("_r") else "l" if pb.name.endswith("_l") else "c")
        h = arm.matrix_world @ pb.head - pivot; t = arm.matrix_world @ pb.tail - pivot
        out.append((h + Vector((-GAP, 0, 0)), t + Vector((-GAP, 0, 0)), mat))
        out.append((turn @ h + Vector((GAP, 0, 0)), turn @ t + Vector((GAP, 0, 0)), mat))
    return out

def draw(segs, ground):
    curve.splines.clear()
    for a, b, mat in segs + ground:
        sp = curve.splines.new('POLY'); sp.points.add(1)
        sp.points[0].co = (*a, 1); sp.points[1].co = (*b, 1); sp.material_index = mat

for path in files:
    name = os.path.splitext(os.path.basename(path))[0]
    gif = os.path.join(out_dir, name + ".gif")
    if os.path.exists(gif): continue
    t0 = time.time()
    before = set(bpy.data.objects)
    bpy.ops.import_anim.bvh(filepath=path, global_scale=0.002, rotate_mode='NATIVE')
    arm = next(o for o in bpy.data.objects if o not in before and o.type == 'ARMATURE')
    first, last = (int(x) for x in arm.animation_data.action.frame_range)
    scene.frame_set(first)
    root = arm.matrix_world @ arm.pose.bones[0].head
    pivot = Vector((root.x, root.y, 0))
    # bounds over all frames, so the camera does not move
    lo = Vector((1e9, 0, 1e9)); hi = Vector((-1e9, 0, -1e9))
    for f in range(first, last + 1):
        scene.frame_set(f)
        for a, b, _ in segments(arm, pivot):
            for p in (a, b):
                lo.x = min(lo.x, p.x); lo.z = min(lo.z, p.z); hi.x = max(hi.x, p.x); hi.z = max(hi.z, p.z)
    lo.z = min(lo.z, 0); lo.x = min(lo.x, -2 * GAP); hi.x = max(hi.x, 2 * GAP); hi.z = max(hi.z, 1.4)
    width = (hi.x - lo.x) + 0.3; height = (hi.z - lo.z) + 0.3
    cam_data.ortho_scale = max(width, height * 16 / 9)
    cam.location = ((lo.x + hi.x) / 2, -10, (lo.z + hi.z) / 2)
    g = order.index("g")
    ground = [(Vector((-GAP - 0.7, 0, 0)), Vector((-GAP + 0.7, 0, 0)), g), (Vector((GAP - 0.7, 0, 0)), Vector((GAP + 0.7, 0, 0)), g)]
    tmp = tempfile.mkdtemp(prefix=name + "_")
    for f in range(first, last + 1):
        scene.frame_set(f)
        draw(segments(arm, pivot), ground)
        scene.render.filepath = os.path.join(tmp, "f%04d.png" % (f - first))
        bpy.ops.render.render(write_still=True)
    fps = round(1 / float(open(path).read().split("Frame Time:")[1].split()[0]))
    subprocess.run([ffmpeg, "-v", "error", "-y", "-framerate", str(fps), "-i", os.path.join(tmp, "f%04d.png"),
                    "-vf", "scale=480:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=32[p];[b][p]paletteuse=dither=none",
                    "-loop", "0", gif], check=True)
    shutil.rmtree(tmp, ignore_errors=True)
    act = arm.animation_data.action; data = arm.data
    bpy.data.objects.remove(arm); bpy.data.armatures.remove(data); bpy.data.actions.remove(act)
    print("gif", name, last - first + 1, "frames", "%.1fs" % (time.time() - t0), flush=True)

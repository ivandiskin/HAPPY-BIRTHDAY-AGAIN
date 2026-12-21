"""Re-import exported FBX files and print hierarchy, materials, bounds (sanity check).
Usage: blender --background --factory-startup --python verify_fbx.py -- Name1 Name2 ..."""
import bpy, sys, os
from mathutils import Vector

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))).replace("\\", "/") + "/Assets/_Game/Art/Models/"
names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
for name in names:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=ROOT + name + ".fbx")
    bpy.context.view_layer.update()
    mats = sorted(m.name for m in bpy.data.materials)
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3); tris = 0
    for o in bpy.context.scene.objects:
        if o.type == "MESH":
            for v in o.data.vertices:
                w = o.matrix_world @ v.co
                lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
            tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
            nontri = sum(1 for p in o.data.polygons if len(p.vertices) != 3)
            if nontri:
                print("   NON-TRI polys in", o.name, nontri)

    def walk(o, d=0):
        r = o.rotation_euler
        print("   " + "  " * d + "%s [%s] loc=(%.3f,%.3f,%.3f) rot=(%.0f,%.0f,%.0f) scl=%.2f" % (
            o.name, o.type, *o.location, *(x * 57.3 for x in r), o.scale.x))
        for c in sorted(o.children, key=lambda c: c.name):
            walk(c, d + 1)
    print("FBX", name, "tris", tris, "mats", mats)
    print("   bounds(Z-up after import) lo=(%.3f,%.3f,%.3f) hi=(%.3f,%.3f,%.3f)" % (*lo, *hi))
    for o in bpy.context.scene.objects:
        if o.parent is None:
            walk(o)

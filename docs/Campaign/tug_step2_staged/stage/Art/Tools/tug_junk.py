"""Junk in Uncle Tug's yard (2026-12-27): bollard, barrels, old pallets, a tyre.   blender -b --factory-startup -P Art/Tools/tug_junk.py -- <outdir> [picture]"""
import bpy, bmesh, sys, os, math, random
from mathutils import Vector, Matrix
a = sys.argv[sys.argv.index('--') + 1:]; OUT = a[0]; PIC = a[1] if len(a) > 1 else None
bpy.ops.wm.read_factory_settings(use_empty=True); R = random.Random(4)
COL = dict(yellow=(226, 178, 40), black=(44, 44, 46), rust=(168, 86, 52), rust2=(132, 64, 44), blue=(74, 104, 122), wood=(176, 142, 100), wood2=(150, 118, 82), wood3=(196, 164, 122), tyre=(40, 40, 42), hub=(120, 118, 112))
names = list(COL); N = 16; img = bpy.data.images.new("j", N * 4, 4); px = []
for y in range(4):
    for x in range(N * 4): px += [v / 255 for v in (COL[names[x // 4]] if x // 4 < len(names) else (255, 0, 255))] + [1]
img.pixels = px; img.filepath_raw = os.path.join(OUT, "TugJunk.png"); img.file_format = 'PNG'; img.save()
mat = bpy.data.materials.new("TugJunk"); mat.use_nodes = True; t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img; t.interpolation = 'Closest'; mat.node_tree.links.new(t.outputs[0], mat.node_tree.nodes['Principled BSDF'].inputs[0])
def paint(bm, fs, col):
    uv = bm.loops.layers.uv.verify()
    for f in fs:
        for l in f.loops: l[uv].uv = ((names.index(col) + .5) / N, .5)
def ring(bm, z0, z1, r0, r1, col, n=12, top=False, M=Matrix()):
    A = [bm.verts.new(M @ Vector((math.cos(2 * math.pi * i / n) * r0, math.sin(2 * math.pi * i / n) * r0, z0))) for i in range(n)]; B = [bm.verts.new(M @ Vector((math.cos(2 * math.pi * i / n) * r1, math.sin(2 * math.pi * i / n) * r1, z1))) for i in range(n)]
    fs = [bm.faces.new((A[i], A[(i + 1) % n], B[(i + 1) % n], B[i])) for i in range(n)]
    if top: fs.append(bm.faces.new(B))
    paint(bm, fs, col)
def box(bm, c, s, col, M=Matrix()):
    g = bmesh.ops.create_cube(bm, size=1, matrix=M @ Matrix.Translation(c) @ Matrix.Diagonal((*s, 1))); paint(bm, {f for v in g['verts'] for f in v.link_faces}, col)
def done(name, bm):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(mat); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
bm = bmesh.new(); ring(bm, 0, .55, .11, .11, 'yellow'); ring(bm, .55, .72, .112, .112, 'black'); ring(bm, .72, .98, .11, .11, 'yellow'); ring(bm, .98, 1.05, .11, .05, 'yellow', top=True); done("Bollard", bm)
def barrel(name, col, dirty):
    bm = bmesh.new()
    for z0, z1, r0, r1, c in ((0, .28, .29, .29, dirty), (.28, .31, .29, .305, col), (.31, .34, .305, .29, col), (.34, .58, .29, .29, col), (.58, .61, .29, .305, col), (.61, .64, .305, .29, col), (.64, .88, .29, .29, dirty if name == "BarrelRusty" else col), (.88, .90, .30, .30, dirty)): ring(bm, z0, z1, r0, r1, c, 14)
    ring(bm, .90, .87, .30, .27, dirty, 14, top=True); done(name, bm)
barrel("BarrelRusty", 'rust', 'rust2'); barrel("BarrelBlue", 'blue', 'rust')
def pallet(bm, M, broken=False):
    for x in (-.5, 0, .5): box(bm, (x, 0, .06), (.05, 1.0, .09), 'wood2', M)
    for i in range(7):
        if broken and i in (2, 5): continue
        box(bm, (0, -.45 + i * .15, .115), (1.18 if not (broken and i == 3) else .7, .10, .02), R.choice(['wood', 'wood3', 'wood2']), M)
    for y in (-.45, 0, .45): box(bm, (0, y, .008), (1.18, .10, .016), 'wood2', M)
bm = bmesh.new()
for i in range(4): pallet(bm, Matrix.Translation((R.uniform(-.05, .05), R.uniform(-.05, .05), i * .128)) @ Matrix.Rotation(R.uniform(-.09, .09), 4, 'Z'), i == 3)
done("Pallets", bm)
bm = bmesh.new(); pallet(bm, Matrix.Translation((0, .12, .50)) @ Matrix.Rotation(math.radians(76), 4, 'X'), True); done("PalletLeaning", bm)
bm = bmesh.new()
for z0, z1, r0, r1, c in ((0, .05, .30, .37, 'tyre'), (.05, .19, .37, .37, 'tyre'), (.19, .24, .37, .30, 'tyre'), (.24, .21, .30, .20, 'tyre'), (.21, .02, .20, .20, 'black')): ring(bm, z0, z1, r0, r1, c, 16)
done("Tyre", bm)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "TugJunk.fbx"), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', path_mode='STRIP', bake_anim=False)
if PIC:
    for i, o in enumerate([o for o in bpy.data.objects if o.type == 'MESH']): o.location.x = i * 1.25
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.color_type = 'TEXTURE'; sc.display.shading.show_cavity = True; sc.render.resolution_x, sc.render.resolution_y = 1100, 380; w = bpy.data.worlds.new("w"); sc.world = w; w.color = (.6, .65, .6); sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.location = (3.1, -8, 3.6); cam.data.lens = 38; cam.rotation_euler = (Vector((3.1, 0, .4)) - cam.location).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = PIC; bpy.ops.render.render(write_still=True)

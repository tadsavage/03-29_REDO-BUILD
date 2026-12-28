"""Furgy, Uncle Tug's corgi (2026-12-27). Low-poly, loose parts with their joints as origins; TugDog.cs moves them.
blender -b --factory-startup -P Art/Tools/furgy.py -- <outdir> [picture.png]     nose = -Y here, +Z in Unity"""
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix
a = sys.argv[sys.argv.index('--') + 1:]; OUT = a[0]; PIC = a[1] if len(a) > 1 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
COL = dict(black=(38, 34, 36), tan=(205, 128, 62), white=(244, 238, 226), pink=(222, 150, 142), nose=(24, 22, 24), tongue=(226, 104, 112), red=(196, 40, 40), gold=(238, 190, 60), brown=(150, 84, 40), eye=(30, 22, 20), dark=(24, 21, 23), cream=(228, 190, 140))
names = list(COL); N = 16
img = bpy.data.images.new("Furgy", N * 4, 4)
px = []
for y in range(4):
    for x in range(N * 4):
        c = COL[names[x // 4]] if x // 4 < len(names) else (255, 0, 255); px += [v / 255 for v in c] + [1]
img.pixels = px; img.filepath_raw = os.path.join(OUT, "Furgy.png"); img.file_format = 'PNG'; img.save()
mat = bpy.data.materials.new("Furgy"); mat.use_nodes = True; t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img; t.interpolation = 'Closest'
b = mat.node_tree.nodes['Principled BSDF']; mat.node_tree.links.new(t.outputs[0], b.inputs['Base Color']); b.inputs['Roughness'].default_value = .85

def make(name, bm, pivot, parent=None):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); low = lambda p: Vector((p[0], p[1], p[2] * .58 if p[2] < .21 else p[2] - .088)); piv = low(pivot)   # a corgi: short legs
    for v in bm.verts: v.co = low(v.co) - piv
    bm.to_mesh(me); bm.free(); me.materials.append(mat)
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    if parent: o.parent = parent; o.location = piv - Vector(parent['w'])
    else: o.location = piv
    o['w'] = tuple(piv); return o

def paint(bm, f, col):
    uv = bm.loops.layers.uv.verify(); u = (names.index(col) + .5) / N
    for l in f.loops: l[uv].uv = (u, .5)

def loft(bm, rings, pick, n=10, caps=True):
    """rings = (centre, half width, half height, tilt) front to back; pick(centre of the face, normal) = colour."""
    rows = []
    for c, w, h, tilt in rings:
        r = []
        for i in range(n):
            g = 2 * math.pi * (i + .5) / n; p = Vector((math.cos(g) * w, 0, math.sin(g) * h)); p = Matrix.Rotation(tilt, 3, 'X') @ p; r.append(bm.verts.new(Vector(c) + p))
        rows.append(r)
    fs = []
    for j in range(len(rows) - 1):
        for i in range(n): fs.append(bm.faces.new((rows[j][i], rows[j][(i + 1) % n], rows[j + 1][(i + 1) % n], rows[j + 1][i])))
    if caps: fs += [bm.faces.new(rows[0]), bm.faces.new(rows[-1])]
    for f in fs: f.normal_update(); paint(bm, f, pick(f.calc_center_median(), f.normal))
def ball(bm, c, r, col, seg=8, squash=(1, 1, 1)):
    g = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(4, seg // 2 + 1), radius=r)
    for v in g['verts']: v.co = Vector((v.co.x * squash[0], v.co.y * squash[1], v.co.z * squash[2])) + Vector(c)
    for f in {f for v in g['verts'] for f in v.link_faces}: paint(bm, f, col)
def solid(bm, pts, faces):
    vs = [bm.verts.new(p) for p in pts]
    for idx, col in faces: paint(bm, bm.faces.new([vs[i] for i in idx]), col)

# ── body: long, low, a white shirt front, a black saddle ──
bm = bmesh.new()
def body(c, n):
    if c.y < -.30 or (c.y < -.2 and c.z < .42): return 'white'
    if c.z < .255: return 'white'
    if c.y < -.21: return 'white'
    if c.y > .37 and c.z < .40: return 'cream'
    return 'black' if c.z > .385 else 'tan'
loft(bm, [((0, -.395, .40), .055, .07, .2), ((0, -.36, .385), .115, .13, .15), ((0, -.29, .37), .165, .168, .05), ((0, -.20, .365), .178, .168, 0), ((0, -.05, .36), .172, .160, 0),
          ((0, .10, .355), .168, .156, 0), ((0, .24, .36), .182, .164, 0), ((0, .35, .365), .178, .160, 0), ((0, .42, .365), .130, .125, -.1), ((0, .455, .37), .05, .06, -.1)], body, 12)
Body = make("Body", bm, (0, 0, .36))

# ── neck and head ──
bm = bmesh.new()
loft(bm, [((0, -.45, .60), .098, .098, -.87), ((0, -.39, .52), .122, .122, -.8), ((0, -.31, .43), .150, .150, -.6)], lambda c, n: 'black' if n.y > .35 and c.z > .47 else 'white', 10)
loft(bm, [((0, -.43, .535), .122, .122, -.85), ((0, -.415, .513), .130, .130, -.85)], lambda c, n: 'red', 10)
ball(bm, (0, -.520, .432), .028, 'gold', 8, (1, .35, 1))
def head(c, n):
    if abs(c.x) < .032 and c.z > .60 and c.y < -.5: return 'white'      # blaze
    if c.y < -.605: return 'white'
    if c.z < .59: return 'white' if c.y < -.55 else 'tan'
    return 'black' if (c.z > .70 and c.y > -.56) or c.y > -.38 else 'tan'
loft(bm, [((0, -.735, .600), .030, .028, 0), ((0, -.715, .605), .050, .045, 0), ((0, -.64, .612), .064, .056, 0), ((0, -.60, .625), .092, .080, 0), ((0, -.555, .650), .128, .112, 0), ((0, -.48, .665), .142, .122, 0),
          ((0, -.41, .665), .128, .112, 0), ((0, -.36, .655), .075, .075, 0)], head, 12)
ball(bm, (0, -.742, .622), .026, 'nose', 8, (1.15, .8, .8))
for s in (-1, 1):
    ball(bm, (s * .062, -.608, .690), .0215, 'eye', 8); ball(bm, (s * .058, -.627, .699), .006, 'white', 6)
Head = make("Head", bm, (0, -.36, .50), Body)
bm = bmesh.new()                                                       # lower jaw with the tongue, opens for a bark or a pant
loft(bm, [((0, -.705, .570), .026, .012, 0), ((0, -.64, .567), .044, .018, 0), ((0, -.57, .568), .058, .024, 0)], lambda c, n: 'white', 8)
solid(bm, [(-.022, -.62, .588), (.022, -.62, .588), (.024, -.715, .586), (-.024, -.715, .586), (.018, -.742, .560), (-.018, -.742, .560)], [((0, 1, 2, 3), 'tongue'), ((3, 2, 4, 5), 'tongue')])
make("Jaw", bm, (0, -.57, .58), Body)   # Jaw and ears hang on the body here (the exporter turns parts nested three deep); TugDog.cs puts them on the head
for s, nm in ((-1, "EarR"), (1, "EarL")):                                # the famous ears
    bm = bmesh.new(); x = s
    base = [(x * .040, -.500, .755), (x * .135, -.480, .715), (x * .122, -.425, .715), (x * .048, -.435, .755)]; tip = (x * .150, -.470, .935); mid_f = [(x * .058, -.512, .845), (x * .165, -.490, .825)]; mid_b = [(x * .160, -.445, .825), (x * .066, -.450, .845)]
    solid(bm, base + mid_f + mid_b + [tip], [((0, 1, 5, 4), 'pink'), ((4, 5, 8), 'pink'), ((1, 2, 6, 5), 'black'), ((5, 6, 8), 'black'), ((2, 3, 7, 6), 'black'), ((6, 7, 8), 'black'), ((3, 0, 4, 7), 'black'), ((7, 4, 8), 'black'), ((3, 2, 1, 0), 'black')])
    make(nm, bm, (x * .085, -.465, .735), Body)

# ── four stubby legs ──
for nm, x, y, front in (("LegFL", 1, -.245, True), ("LegFR", -1, -.245, True), ("LegBL", 1, .285, False), ("LegBR", -1, .285, False)):
    bm = bmesh.new(); X = x * .098
    top, th = (.300, .072) if front else (.330, .092)
    loft(bm, [((X, y, top), th * .8, th, math.pi / 2), ((X + x * .008, y, .235), th * .85, th * 1.05, math.pi / 2), ((X + x * .006, y + (0 if front else .015), .150), .048, .050, math.pi / 2), ((X + x * .004, y + (0 if front else .020), .070), .040, .042, math.pi / 2), ((X + x * .004, y - .006, .045), .046, .056, math.pi / 2), ((X + x * .004, y - .014, .0), .050, .068, math.pi / 2)],
         lambda c, n: 'white' if c.z < (.20 if front else .12) else 'tan', 8)
    make(nm, bm, (X, y, top), Body)
bm = bmesh.new()                                                       # a stump of a tail
loft(bm, [((0, .43, .44), .050, .050, .7), ((0, .475, .485), .056, .056, .8), ((0, .515, .535), .040, .040, .9), ((0, .535, .565), .010, .010, .9)], lambda c, n: 'white' if c.z > .53 else 'black', 8)
make("Tail", bm, (0, .43, .44), Body)

tri = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == 'MESH' for p in o.data.polygons); print("TRIS", tri)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Furgy.fbx"), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', path_mode='STRIP', bake_anim=False)
if PIC:
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; sc.display.shading.show_cavity = True
    sc.render.resolution_x, sc.render.resolution_y = 700, 520; w = bpy.data.worlds.new("w"); sc.world = w; w.color = (.55, .62, .55); sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 60
    for i, p in enumerate([(1.5, -1.7, .95), (2.4, 0, .6), (.05, -2.4, .75), (-1.3, 1.9, 1.2)]):
        cam.location = p; cam.rotation_euler = (Vector((0, -.12, .36)) - Vector(p)).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = PIC.replace('.png', f'{i}.png'); bpy.ops.render.render(write_still=True)

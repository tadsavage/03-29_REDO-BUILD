"""Build menu pictures of the two stairs, from Mr Savage's own models.
blender -b --python Art/Tools/stair_icons.py -- <palette picture>"""
import bpy, sys, os, math
from mathutils import Vector
root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
palette = os.path.join(root, sys.argv[-1])
out = os.path.join(root, "Assets/_Project/Resources/UI/Icons/BuildItemsDrawn")
for fbx, name, yaw in (("Stairs_Industrial", "item_1003_industrial_stair", -50), ("Stairs_Spiral", "item_1004_spiral_stair", -50)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(root, "Assets/_Project/Models", fbx + ".fbx"))
    mat = bpy.data.materials.new("p"); mat.use_nodes = True
    t = mat.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(palette)
    mat.node_tree.links.new(t.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    pts = []
    for o in [o for o in bpy.data.objects if o.type == "MESH"]:
        o.data.materials.clear(); o.data.materials.append(mat)
        o.data.uv_layers.active_index = 0
        o.data.uv_layers[0].active_render = True
        pts += [o.matrix_world @ Vector(c) for c in o.bound_box]
    lo = Vector(map(min, zip(*pts))); hi = Vector(map(max, zip(*pts))); mid = (lo + hi) / 2
    s = bpy.context.scene
    w = bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.8, 0.88, 1, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 4; sun.rotation_euler = (0.7, 0.2, 0.6); s.collection.objects.link(sun)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); s.collection.objects.link(cam); s.camera = cam
    a, e = math.radians(yaw), math.radians(25)
    d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)))
    cam.location = mid + d * 30; cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    cam.data.type = "ORTHO"; cam.data.ortho_scale = (hi - lo).length * (0.92 if "Ind" in fbx else 0.98)
    s.render.film_transparent = True; s.render.resolution_x = s.render.resolution_y = 256
    s.view_settings.view_transform = "Standard"
    s.render.image_settings.file_format = "PNG"; s.render.image_settings.color_mode = "RGBA"
    s.render.filepath = os.path.join(sys.argv[-2] if len(sys.argv[-2]) > 3 and os.path.isdir(sys.argv[-2]) else out, name + ".png")
    bpy.ops.render.render(write_still=True)

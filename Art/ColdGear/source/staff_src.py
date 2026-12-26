"""Takes the twelve staff models out of the Polyperfect rig (which is only read): blender -b --factory-startup -P staff_src.py -- out.blend"""
import bpy,sys,os
R=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),*['..']*3,'Assets','polyperfect','Low Poly Animated People','- Models','_MainRig.fbx'))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=R)
W=[a+'_'+b for a in('man','woman') for b in('construction_worker','mechanic','police','reporter','business','casual')]
for o in list(bpy.data.objects):
    if o.type=='MESH' and o.name not in W: bpy.data.objects.remove(o,do_unlink=True)
for _ in range(2): bpy.ops.outliner.orphans_purge(do_recursive=True)
print('##',len([o for o in bpy.data.objects if o.type=='MESH'])); bpy.ops.wm.save_as_mainfile(filepath=sys.argv[-1],copy=True)

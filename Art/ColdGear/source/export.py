"""Exports every garment of one body, with its rig, to the FBX the AOD reads. blender -b ../Female_ColdGear.blend -P export.py -- Female [other.fbx]
For the staff's own heads and hands: -b ../Female_Staff.blend ... -- Female <Assets/_Project/Resources/ColdGear/Female_Staff.fbx>"""
import bpy,sys,os
H=os.path.dirname(os.path.abspath(__file__)); R=os.path.normpath(os.path.join(H,'..','..','..')); who=next(a for a in sys.argv if a in('Female','Male')); to=sys.argv[-1] if sys.argv[-1].endswith('.fbx') else None
D=dict(Female='Female/Regular_Body_Type',Male='Male')[who]
c=bpy.data.collections['ColdGear']; arm=bpy.data.objects['DeformationSystem']; keep=set(c.objects)|{arm}
for o in list(bpy.data.objects):
    if o not in keep: bpy.data.objects.remove(o,do_unlink=True)
for b in arm.pose.bones: b.matrix_basis.identity()
assert all(abs(arm.matrix_world[i][j]-(i==j))<1e-5 for i in range(4) for j in range(4)),arm.matrix_world
bpy.context.view_layer.update()
for o in keep:
    o.hide_set(False); o.hide_viewport=False; o.hide_select=False; o.select_set(True)
    if o is not arm: assert o.parent is arm and [m.type for m in o.modifiers]==['ARMATURE'] and o.modifiers[0].object is arm,o.name
bpy.context.view_layer.objects.active=arm
class Op: pass
op=Op()
for l in open(os.path.join(R,'BlenderPresets','Unity_Avatar.py')):
    if l.startswith('op.'): exec(l)
p=to or os.path.join(R,'Assets','_Project','__Avatar_System2.0',*D.split('/'),'2. FBX',who+'_ColdGear.fbx')
print('## selected',len(bpy.context.selected_objects)); bpy.ops.export_scene.fbx(filepath=p,**vars(op)); print('## wrote',p,os.path.getsize(p))

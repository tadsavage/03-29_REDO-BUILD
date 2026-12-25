import bpy,os
exec(open('rigfinal.py').read())
B="C:/Users/MURILLO/Documents/GitHub/03-29-26 REDO/Assets/_Project/__Avatar_System2.0/Female/Regular_Body_Type/"
B2='C:/Users/MURILLO/Documents/GitHub/03-29-26 REDO/_AvatarBackups/2026-12-24_before_Head_2.0-LowPoly/'
hd,hr=add()
exec(open('hair2.py').read()); hs=addhair(); assert len(hs)==12
arm=bpy.data.objects['DeformationSystem']
assert all(b.matrix_basis.is_identity for b in arm.pose.bones) or print('## pose not at rest')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath='new_master.blend',copy=True,relative_remap=True)
# export only: keep the game's current version of two parts that are cut down in the master .blend
TWO=('Female_Hair_Bob-Blk-2.0','Female_Head_2.0'); DST={n:bpy.data.objects[n] for n in TWO}
for n,o in DST.items(): o.name='zz_'+n
before=set(bpy.data.objects); mat=bpy.data.materials['AA_PP']
bpy.ops.import_scene.fbx(filepath=B2+'female_regular_body.fbx')
new=[o for o in bpy.data.objects if o not in before]; bpy.context.view_layer.update()
for n in('Female_Hair_Bob-Blk-2.0','Female_Head_2.0'):
    src=next(o for o in new if o.type=='MESH' and o.name==n); dst=DST[n]
    me=src.data.copy(); me.transform(src.matrix_world)
    for i in range(len(me.materials)): me.materials[i]=mat
    names=[g.name for g in src.vertex_groups]; dst.vertex_groups.clear(); dst.data=me
    for g in names: dst.vertex_groups.new(name=g)
    for m in list(dst.modifiers):
        if m.type=='DECIMATE': dst.modifiers.remove(m)
for o in new: bpy.data.objects.remove(o,do_unlink=True)
for n,o in DST.items(): o.name=n; assert o.name==n
for o in bpy.data.objects: o.select_set(True)
bpy.context.view_layer.objects.active=arm
print('## selected',len(bpy.context.selected_objects))
v={}
class Op: pass
op=Op()
for l in open("C:/Users/MURILLO/Documents/GitHub/03-29-26 REDO/BlenderPresets/Unity_Avatar.py"):
    if l.startswith('op.'): exec(l)
bpy.ops.export_scene.fbx(filepath=os.path.abspath('new3.fbx'),**vars(op))

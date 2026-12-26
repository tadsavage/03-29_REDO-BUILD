"""Builds every garment in every colour for one body, checks it, and saves a .blend to look at. blender -b base_X.blend -P save.py -- X"""
import bpy,sys,os
H=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,H)
from staff import *
g=sys.argv[-1]; b=Body(g); out=build(b); out.update(guard_gear(b)); bad=0; bones={x.name for x in b.arm.data.bones}
for n,o in sorted(out.items()):
    me=o.data; names=[v.name for v in o.vertex_groups]; e=[]
    if any(not v.groups for v in me.vertices): e.append('unweighted')
    if any(len(v.groups)>4 or abs(sum(x.weight for x in v.groups)-1)>.01 for v in me.vertices): e.append('weights')
    if set(names)-bones: e.append('bones')
    if len(me.materials)!=1 or me.materials[0].name!='AA_PP' or not me.uv_layers: e.append('material')
    if len(o.modifiers)!=1: e.append('modifier')
    if e: bad+=1; print('## BAD',o.name,e)
c=bpy.data.collections.new('ColdGear'); bpy.context.scene.collection.children.link(c)
for o in out.values(): c.objects.link(o); bpy.context.scene.collection.objects.unlink(o); o.hide_set(True); o.hide_render=True
t={n:len(o.data.polygons) for n,o in out.items()}
print('##',g,len(out),'garments, bad',bad,'max tris',max(t.items(),key=lambda x:x[1]))
bpy.context.preferences.filepaths.save_version=0; bpy.ops.wm.save_as_mainfile(filepath=os.path.join(H,'..',('Female' if g=='F' else 'Male')+'_ColdGear.blend'),copy=True)

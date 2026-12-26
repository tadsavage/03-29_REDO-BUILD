"""Every staff model's own head, hat and hands as one .blend, checked. blender -b base_X.blend -P staff_save.py -- X staff.blend"""
import bpy,sys,os
H=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,H)
from staff import *
g,src=sys.argv[-2:]; b=Body(g)
with bpy.data.libraries.load(src) as (s,d): d.objects=list(MODELS[g])
for o in d.objects: bpy.context.scene.collection.objects.link(o)
bpy.context.view_layer.update(); out=[]
for n in MODELS[g]: out+=pieces_of(b,n).values()
bones={x.name for x in b.arm.data.bones}; bad=0
for o in out:
    e=[k for k,v in dict(unweighted=any(not v.groups for v in o.data.vertices),weights=any(len(v.groups)>4 or abs(sum(x.weight for x in v.groups)-1)>.01 for v in o.data.vertices),bones=bool({v.name for v in o.vertex_groups}-bones),mat=[m.name for m in o.data.materials]!=['AA_PP']).items() if v]
    if e: bad+=1; print('## BAD',o.name,e)
c=bpy.data.collections.new('ColdGear'); bpy.context.scene.collection.children.link(c)
for o in out: c.objects.link(o); bpy.context.scene.collection.objects.unlink(o)
for n in MODELS[g]: bpy.data.objects.remove(bpy.data.objects[n],do_unlink=True)
print('##',g,len(out),'pieces, bad',bad); bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(H,'..',('Female' if g=='F' else 'Male')+'_Staff.blend'),copy=True)

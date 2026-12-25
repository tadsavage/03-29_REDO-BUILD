import bpy
n0={o.name for o in bpy.data.objects}
exec(open('rigfinal.py').read()); add(); exec(open('hair2.py').read()); hs=addhair()
for o in hs: o.hide_set(True)
for n in('Female_Hair_LongSwept-Black',): bpy.data.objects[n].hide_set(True)
bpy.ops.wm.save_mainfile(compress=bpy.data.use_autopack or True)
n1={o.name for o in bpy.data.objects}; print('##lost',n0-n1,'added',len(n1-n0),[i.filepath for i in bpy.data.images][:2])

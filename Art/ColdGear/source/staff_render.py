"""blender -b base_X.blend -P staff_render.py -- X staff.blend outdir pose views scale : every one-piece staff model in one freezer and one cooler outfit"""
import bpy,sys,os
H=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,H)
from staff import *
g,staff,out,pose,views,scale=sys.argv[sys.argv.index('--')+1:]; views=views.split(','); scale=float(scale)
b=Body(g)
with bpy.data.libraries.load(staff) as (s,d): d.objects=[n for n in MODELS[g]]
for o in d.objects: bpy.context.scene.collection.objects.link(o)
bpy.context.view_layer.update()
FZ={'Worker':[T+'FreezerParka-Yellow',L+'FreezerBib-Navy',H_+'FreezerGloves-Yellow',A+'Beanie-Black'],'Mechanic':[T+'FreezerBomber-Orange',L+'FreezerBib-Navy',H_+'FreezerGloves-Black',A+'Balaclava-Black'],
 'Guard':[T+'FreezerParka-Guard',L+'FreezerBib-Navy',H_+'FreezerGloves-Black',A+'Beanie-Black'],'Office':[T+'FreezerParkaOpen-Navy',L+'FreezerBib-Navy',H_+'FreezerMittens-Blue',A+'Beanie-Gray',N_+'Scarf-Gray'],
 'Boss':[T+'FreezerParkaOpen-Orange',L+'FreezerBib-Navy',H_+'FreezerMittens-Brown',A+'Beanie-Navy',N_+'Scarf-Navy'],'Clerk':[T+'FreezerBibOver-Yellow',L+'FreezerBibStriped-Yellow',H_+'FreezerMittens-Black',A+'BalaclavaThreeHole-Navy']}
CO={'Worker':[T+'CoolerJacketHiVis-Yellow',L+'CoolerCargo-Charcoal'],'Mechanic':[T+'CoolerHoodieZip-Orange',L+'CoolerCargo-Navy'],'Guard':[T+'CoolerJacket-Guard',L+'CoolerCargo-Navy',H_+'CoolerGloves-Black'],
 'Office':[T+'CoolerQuarterZip-Navy',L+'CoolerCargo-Khaki'],'Boss':[T+'CoolerJacketOpen-Navy',L+'CoolerCargo-Charcoal'],'Clerk':[T+'CoolerHoodieVest-GrayYellow',L+'CoolerJeans-Blue',A+'Beanie-Gray']}
for v in FZ.values(): v.append(F_+'FreezerBoots-Black')
for v in CO.values(): v.append(F_+'CoolerBoots-Brown')
made=build(b,{n for v in list(FZ.values())+list(CO.values()) for n in v if 'Guard' not in n}); made.update(guard_gear(b)); own={}
for n in MODELS[g]: own[KEY[n.split('_',1)[1]]]=pieces_of(b,n)
src=open(os.path.join(H,'render.py')).read(); setup=src[src.index("sc=bpy.context.scene;"):src.index("hats={}")]; setup=setup.replace("V={","V={'k':(-.5,1,.15),"); exec(setup)
for grp,D in(('fz',FZ),('co',CO)):
    for i,(k,parts) in enumerate(D.items()):
        o=own[k]; hat=next((n for n in parts if n.startswith(A)),''); show={made[n].name for n in parts}
        show.add(o['Face' if 'Balaclava' in hat else 'HeadKnit' if hat else 'Head'].name)
        if not hat and 'Hat' in o: show.add(o['Hat'].name)
        if not any(n.startswith(H_) for n in parts): show.add(o['Hands'].name)
        for q in bpy.data.objects:
            if q.type=='MESH': q.hide_render=q.name not in show and q.name!='zfloor'
        for vn in views:
            d=Vector(V[vn]).normalized(); hd=vn in 'hk'; z=1.58 if hd else .92; cam.data.ortho_scale=.62 if hd else 2.02
            cam.location=Vector((0,0,z))+d*6; cam.rotation_euler=d.to_track_quat('Z','Y').to_euler(); side=Vector((d.x,d.y,0)).normalized(); r=Vector((-side.y,side.x,0))
            key_=(side*1.0+r*-.75+Vector((0,0,1.1))).to_track_quat('Z','Y').to_euler(); bpy.data.objects['s'].rotation_euler=key_; fill.rotation_euler=(side+r*1.2+Vector((0,0,.2))).to_track_quat('Z','Y').to_euler()
            sc.render.filepath=os.path.join(os.path.abspath(out),f's_{g}_{grp}_{i}_{pose}_{vn}.png'); bpy.ops.render.render(write_still=True)

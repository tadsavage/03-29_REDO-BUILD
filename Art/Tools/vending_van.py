"""The vending company's van + hand truck (2026-12-24), made from the ambulance's body: lamps and crosses off, own colours, a sign on the sides.
blender -b --python Art/Tools/vending_van.py -- <Ambulance_Parts.fbx> <Ambulance_Albedo.png> <out folder> [preview.png]"""
import bpy,sys,math
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:];src,tex,out=a[:3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
for o in list(bpy.data.objects):
    if o.name.startswith('Light') or o.type!='MESH':
        if o.type=='MESH' or not o.children:bpy.data.objects.remove(o)
COL=dict(Van_Body='F4EBD9',Van_Stripe='E4572E',Van_Dark='3B3F47',Van_Glass='6FC3E8',Van_Lamp='FFD27A',Van_Grey='A9AEB6',Van_Red='C6281C',Van_Teal='1FA79A',Van_Yellow='FFC83D',Van_White='FFFFFF',Van_Box='B98A55',Van_Tape='E8D9B5')
def lin(h):
    v=[int(h[i:i+2],16)/255 for i in(0,2,4)];return [((c+.055)/1.055)**2.4 if c>.04045 else c/12.92 for c in v]+[1]
M={}
for n,h in COL.items():
    m=bpy.data.materials.new(n);m.use_nodes=True;m.diffuse_color=lin(h);m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=lin(h);M[n]=m
im=bpy.data.images.load(tex);W,H=im.size;px=im.pixels[:]
def colour(o,p):
    d=o.data.uv_layers.active.data;u=sum((d[l].uv for l in p.loop_indices),Vector((0,0)))/len(p.loop_indices)
    i=(int((u.y%1)*H)*W+int((u.x%1)*W))*4;return '%02x%02x%02x'%tuple(round(v*255) for v in px[i:i+3])
MAP={'ffffff':'Van_Body','787070':'Van_Dark','3bbff9':'Van_Glass','dcdcdc':'Van_Body','fda300':'Van_Lamp','a8a0a0':'Van_Grey','443b3b':'Van_Dark','ff5c02':'Van_Lamp','999999':'Van_Grey','d83b1a':'Van_Body'}
names=list(COL)
for o in [o for o in bpy.data.objects if o.type=='MESH']:
    c=[colour(o,p) for p in o.data.polygons]
    o.data.materials.clear()
    used=[]
    for p,k in zip(o.data.polygons,c):
        n=MAP.get(k,'Van_Grey' if int(k[:2],16)>120 else 'Van_Dark')
        if n not in used:used.append(n);o.data.materials.append(M[n])
        p.material_index=used.index(n)
def box(n,at,size,mat,bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=at);o=bpy.context.object;o.name=n;o.scale=size;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        b=o.modifiers.new('b','BEVEL');b.width=bevel;b.segments=2;bpy.ops.object.modifier_apply(modifier='b')
    o.data.materials.append(M[mat]);return o
extra=[]
for sx in(1,-1):
    x=.862*sx
    extra.append(box('s',(x,.80,1.52),(.05,1.36,.80),'Van_Teal',.012))
    extra.append(box('s',(x+.004*sx,.80,1.52),(.05,1.28,.72),'Van_White',.012))
    extra.append(box('s',(x-.004*sx,.02,.98),(.05,2.9,.13),'Van_Stripe'))
    for s,z,h,m in(('SNACK',1.60,.30,'Van_Red'),('ATTACK',1.35,.25,'Van_Teal')):
        bpy.ops.object.text_add();t=bpy.context.object;t.data.body=s;t.data.size=h*1.15;t.data.align_x='CENTER';t.data.extrude=.012;t.data.offset=.010
        t.location=(x+.032*sx,.80,z);t.rotation_euler=(math.pi/2,0,math.pi/2*sx)
        bpy.ops.object.convert(target='MESH');t=bpy.context.object;t.data.materials.clear();t.data.materials.append(M[m]);extra.append(t)
# a big soda can lying on the roof
bpy.ops.mesh.primitive_cylinder_add(radius=.27,depth=1.25,vertices=20,location=(0,.62,2.55),rotation=(math.pi/2,0,0));c=bpy.context.object;c.data.materials.append(M['Van_Red']);extra.append(c)
for y,r,d,m in((.62,.276,.42,'Van_White'),(-.02,.235,.05,'Van_Grey'),(1.26,.235,.05,'Van_Grey')):
    bpy.ops.mesh.primitive_cylinder_add(radius=r,depth=d,vertices=20,location=(0,y,2.55),rotation=(math.pi/2,0,0));c=bpy.context.object;c.data.materials.append(M[m]);extra.append(c)
for y in(.25,1.0):extra.append(box('s',(0,y,2.31),(.42,.07,.10),'Van_Dark'))
body=bpy.data.objects['Body'];bpy.ops.object.select_all(action='DESELECT')
for o in extra:o.select_set(True)
body.select_set(True);bpy.context.view_layer.objects.active=body;bpy.ops.object.join()
def export(objs,f):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f,use_selection=True,apply_scale_options='FBX_SCALE_ALL',object_types={'MESH','EMPTY'},bake_anim=False,mesh_smooth_type='FACE')
van=[o for o in bpy.data.objects if o.type=='MESH'];export(van,out+'/VendingVan.fbx')
# hand truck: front = -Y like the van; the man walks behind it at +Y
T=[box('p',(0,-.18,.045),(.46,.30,.02),'Van_Grey')]
for sx in(.17,-.17):
    T.append(box('p',(sx,.0,.60),(.03,.03,1.14),'Van_Red'))
    bpy.ops.mesh.primitive_cylinder_add(radius=.10,depth=.05,vertices=16,location=(sx*1.45,.05,.10),rotation=(0,math.pi/2,0));w=bpy.context.object;w.data.materials.append(M['Van_Dark']);T.append(w)
for z in(.35,.7):T.append(box('p',(0,0,z),(.34,.025,.03),'Van_Red'))
T.append(box('p',(0,.05,1.13),(.40,.04,.04),'Van_Dark'))
bpy.ops.object.select_all(action='DESELECT')
for o in T:o.select_set(True)
bpy.context.view_layer.objects.active=T[0];bpy.ops.object.join();tr=bpy.context.object;tr.name='Frame'
boxes=[]
for i,(w,z,h) in enumerate(((.44,.055,.30),(.40,.355,.26),(.34,.615,.20))):
    b=box('Box%d'%(i+1),(0,-.19,z+h/2),(w,.32,h),'Van_Box',.006);t=box('t',(0,-.19,z+h/2),(.06,.325,h+.004),'Van_Tape')
    bpy.ops.object.select_all(action='DESELECT');t.select_set(True);b.select_set(True);bpy.context.view_layer.objects.active=b;bpy.ops.object.join();b.name='Box%d'%(i+1);boxes.append(b)
g=bpy.data.objects.new('Grip',None);bpy.context.scene.collection.objects.link(g);g.location=(0,.05,1.13)
cart=[tr,g]+boxes
export(cart,out+'/HandTruck.fbx')
if len(a)>3:
    for o in cart:o.location.x+=1.9
    sc=bpy.context.scene;sc.render.engine='BLENDER_WORKBENCH';sc.display.shading.color_type='MATERIAL';sc.render.resolution_x=900;sc.render.resolution_y=700
    cam=bpy.data.objects.new('c',bpy.data.cameras.new('c'));sc.collection.objects.link(cam);sc.camera=cam
    for i,ang in enumerate((-35,130)):
        d=Vector((math.cos(math.radians(ang)),math.sin(math.radians(ang)),.35)).normalized();cam.location=Vector((.5,0,1.2))+d*8;cam.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler()
        sc.render.filepath=a[3].replace('.png',f'_{i}.png');bpy.ops.render.render(write_still=True)

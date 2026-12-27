"""The fire engine (2026-12-26), in the van's low-poly style. Front = -Y.
blender -b --python Art/Tools/fire_truck.py -- <out folder> [preview.png]   then Tools > Fire > Build Fire Pieces"""
import bpy,sys,math
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:];out=a[0]
bpy.ops.wm.read_factory_settings(use_empty=True)
COL=dict(Fire_Red='C4161C',Fire_Dark='2B2E34',Fire_Glass='6FC3E8',Fire_Chrome='C9CFD6',Fire_White='F4F2EA',Fire_Gold='F2B632',Fire_Tyre='1B1C1F',Fire_Shutter='A7ADB5',Fire_Hose='CDB36B',Fire_LampRed='E8392B',Fire_LampBlue='2F6BE8',Fire_Head='FFF0B8')
def lin(h):
    v=[int(h[i:i+2],16)/255 for i in(0,2,4)];return [((c+.055)/1.055)**2.4 if c>.04045 else c/12.92 for c in v]+[1]
M={}
for n,h in COL.items():
    m=bpy.data.materials.new(n);m.use_nodes=True;m.diffuse_color=lin(h);m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=lin(h);M[n]=m
B=[]
def add(o,mat,to=B):
    o.data.materials.clear();o.data.materials.append(M[mat]);to.append(o);return o
def box(at,size,mat,bevel=0.0,to=B):
    bpy.ops.mesh.primitive_cube_add(size=1,location=at);o=bpy.context.object;o.scale=size;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        b=o.modifiers.new('b','BEVEL');b.width=bevel;b.segments=2;bpy.ops.object.modifier_apply(modifier='b')
    return add(o,mat,to)
def cyl(at,r,d,mat,axis='X',v=16,to=B):
    rot={'X':(0,math.pi/2,0),'Y':(math.pi/2,0,0),'Z':(0,0,0)}[axis]
    bpy.ops.mesh.primitive_cylinder_add(radius=r,depth=d,vertices=v,location=at,rotation=rot);return add(bpy.context.object,mat,to)
def text(s,at,size,mat,side,ext=.012):
    bpy.ops.object.text_add();t=bpy.context.object;t.data.body=s;t.data.size=size;t.data.align_x='CENTER';t.data.extrude=ext;t.data.offset=.008
    t.location=at;t.rotation_euler=(math.pi/2,0,{'R':math.pi/2,'L':-math.pi/2,'F':0,'B':math.pi}[side]);bpy.ops.object.convert(target='MESH');return add(bpy.context.object,mat)
W=1.18                                                     # half width
# frame, cab, body
box((0,.1,.62),(1.9,7.1,.28),'Fire_Dark')
box((0,-2.55,1.62),(2*W,2.15,1.75),'Fire_Red',.10)
box((0,-2.50,2.56),(2*W-.08,2.0,.22),'Fire_White',.07)
box((0,1.22,1.55),(2*W,4.75,1.62),'Fire_Red',.05)
box((0,-1.32,1.35),(2*W-.2,.45,1.15),'Fire_Chrome',.03)   # pump panel between them
for sx in(1,-1):
    for i,y in enumerate((-1.42,-1.24)):
        cyl((W-.06)*sx and ((W-.06)*sx,y,1.15+.3*(i%2)),.09,.14,'Fire_Gold')
    cyl(((W-.07)*sx,-1.33,1.72),.10,.10,'Fire_White')
# windscreen, side windows
box((0,-3.60,1.98),(2*W-.26,.10,.80),'Fire_Glass',.03);box((0,-3.63,1.98),(.06,.10,.82),'Fire_Red')
for sx in(1,-1):
    box(((W-.02)*sx,-2.98,1.98),(.08,.74,.66),'Fire_Glass',.02);box(((W-.02)*sx,-2.06,1.98),(.08,.72,.66),'Fire_Glass',.02)
    for y in(-2.52,-1.62):box(((W+.005)*sx,y,1.50),(.03,.03,1.35),'Fire_Dark')
    for y in(-2.62,-1.74):box(((W+.03)*sx,y+.06,1.42),(.05,.18,.05),'Fire_Chrome')
    box(((W+.16)*sx,-3.42,1.95),(.10,.10,.42),'Fire_Dark',.02);box(((W+.06)*sx,-3.42,2.1),(.18,.05,.05),'Fire_Dark')
# nose
box((0,-3.64,1.22),(1.25,.10,.46),'Fire_Chrome',.02)
for z in(1.08,1.18,1.28,1.38):box((0,-3.70,z),(1.15,.03,.035),'Fire_Dark')
box((0,-3.82,.66),(2*W+.06,.34,.34),'Fire_Chrome',.05)
box((0,-3.98,.66),(2*W-.5,.06,.10),'Fire_Dark')
for sx in(1,-1):
    box((.90*sx,-3.65,1.22),(.36,.10,.34),'Fire_Chrome',.03)
    for dx in(-.08,.08):cyl(((.90+dx)*sx,-3.71,1.24),.07,.05,'Fire_Head','Y',12)
    cyl((.90*sx,-3.71,1.09),.035,.05,'Fire_LampRed','Y',10)
text('FIRE',(0,-3.67,1.485),.17,'Fire_White','F')
# stripe and the shutters, lettering
for sx in(1,-1):
    x=(W+.006)*sx
    box((x,-2.55,1.13),(.02,2.13,.17),'Fire_White');box((x,-2.55,1.02),(.02,2.13,.035),'Fire_Gold')
    box((x,1.22,.93),(.02,4.72,.15),'Fire_White');box((x,1.22,.835),(.02,4.72,.03),'Fire_Gold')
    for y,w in((-.42,1.15),(3.02,.98)):
        box((x,y,1.52),(.04,w+.09,.98),'Fire_Chrome')
        for k in range(8):box((x+.018*sx,y,1.11+k*.118),(.03,w,.095),'Fire_Shutter')
        box((x+.04*sx,y,1.08),(.03,.3,.035),'Fire_Dark')
    text('FIRE',((W+.0)*sx,1.30,1.60),.66,'Fire_White','R' if sx>0 else 'L',.02)
    text('RESCUE',((W+.0)*sx,1.30,1.33),.23,'Fire_Gold','R' if sx>0 else 'L',.02)
    text('911',((W+.0)*sx,-2.07,1.30),.24,'Fire_Gold','R' if sx>0 else 'L',.02)
    # hand rail along the top
    for y in(-.9,.5,1.9,3.3):cyl(((W-.12)*sx,y,2.46),.022,.22,'Fire_Chrome','Z',8)
    cyl(((W-.12)*sx,1.2,2.56),.024,4.3,'Fire_Chrome','Y',8)
# back: step, lamps, stripes, folded hose
box((0,3.70,.60),(2*W,.32,.10),'Fire_Chrome',.02);box((0,3.61,1.5),(1.3,.04,1.3),'Fire_Chrome')
for k in range(6):box((0,3.635,.95+k*.21),(1.22,.03,.17),'Fire_Shutter')
for sx in(1,-1):
    for z,m in((2.05,'Fire_LampRed'),(1.80,'Fire_Head'),(1.0,'Fire_LampRed')):box((.92*sx,3.62,z),(.22,.06,.17),m,.02)
    for k in range(4):
        o=box((.92*sx,3.605,1.2+k*.13),(.34,.02,.06),'Fire_Gold');o.rotation_euler=(0,.6*sx,0)
for i in range(7):box((-.42+i*.14,2.35,2.42),(.10,1.9,.13+.03*(i%2)),'Fire_Hose',.03)
# deck gun, ladder on the roof
cyl((0,-.75,2.5),.16,.32,'Fire_Dark','Z');o=cyl((0,-1.05,2.78),.075,.75,'Fire_Chrome','Y');o.rotation_euler=(math.pi/2-.35,0,0)
for sx in(1,-1):
    box((.62+.2*sx,.85,2.70),(.05,5.1,.09),'Fire_Chrome')
for k in range(13):cyl((.62,-1.55+k*.40,2.70),.02,.40,'Fire_Chrome','X',8)
for y in(-1.2,2.6):box((.62,y,2.58),(.56,.08,.16),'Fire_Dark')
# light bar
box((0,-2.75,2.70),(1.7,.34,.07),'Fire_Dark',.02);box((0,-2.75,2.80),(.36,.26,.15),'Fire_White',.03)
L=[];R_=[]
box((.52,-2.75,2.81),(.62,.28,.17),'Fire_LampRed',.04,L);box((-.52,-2.75,2.81),(.62,.28,.17),'Fire_LampBlue',.04,R_)
# arches and wheels
AX=(-2.55,1.95)
for y in AX:
    for sx in(1,-1):cyl(((W-.10)*sx,y,.60),.66,.26,'Fire_Dark',v=20)
wheels=[]
for n,y in(('F',AX[0]),('R',AX[1])):
    for s,sx in(('A',1),('B',-1)):
        P=[];cyl(((W-.12)*sx,y,.53),.53,.32,'Fire_Tyre',v=20,to=P);cyl(((W+.03)*sx,y,.53),.31,.06,'Fire_Chrome',v=14,to=P);cyl(((W+.07)*sx,y,.53),.12,.07,'Fire_Red',v=10,to=P)
        for k in range(6):cyl(((W+.065)*sx,y+.21*math.cos(k*math.pi/3),.53+.21*math.sin(k*math.pi/3)),.028,.03,'Fire_Dark',v=6,to=P)
        wheels.append(('Wheel_'+n+s,P))
def join(name,parts):
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:o.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    if len(parts)>1:bpy.ops.object.join()
    o=bpy.context.object;o.name=o.data.name=name;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);return o
objs=[join('Body',B),join('LampLeft',L),join('LampRight',R_)]+[join(n,p) for n,p in wheels]
bpy.ops.object.select_all(action='DESELECT')
for o in objs:o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out+'/FireTruck.fbx',use_selection=True,apply_scale_options='FBX_SCALE_ALL',object_types={'MESH'},bake_anim=False,mesh_smooth_type='FACE')
print('TRIS',sum(len(p.vertices)-2 for o in objs for p in o.data.polygons))
if len(a)>1:
    sc=bpy.context.scene;sc.render.engine='BLENDER_WORKBENCH';sc.display.shading.color_type='MATERIAL';sc.display.shading.show_cavity=True;sc.display.shading.show_shadows=True;sc.render.resolution_x=1100;sc.render.resolution_y=640
    for i,(p,t) in enumerate((((7.5,-7.5,4.2),(0,-.2,1.3)),((-8,6.5,4.6),(0,.4,1.3)))):
        bpy.ops.object.camera_add(location=p);c=bpy.context.object;c.rotation_euler=(Vector(t)-Vector(p)).to_track_quat('-Z','Y').to_euler();c.data.lens=42;sc.camera=c
        sc.render.filepath=a[1].replace('.png',f'{i}.png');bpy.ops.render.render(write_still=True)

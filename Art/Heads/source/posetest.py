import bpy,math,sys
from mathutils import Vector,Matrix,Quaternion
from mathutils.bvhtree import BVHTree
exec(open('rigparts.py').read()); hd,hr=add()
O='C:/Users/MURILLO/AppData/Local/Temp/claude/s/723464956528/scratchpad/'
part=sys.argv[-1]; arm=bpy.data.objects['DeformationSystem']; sc=bpy.context.scene
if part=='A':
    dg=bpy.context.evaluated_depsgraph_get()
    for n in [o.name for o in bpy.data.objects if o.name.startswith('Female_Torso')]:
        o=bpy.data.objects[n]; b=BVHTree.FromObject(o,dg); bad=[]
        for v in hr.data.vertices:
            q,nn,_,d=b.find_nearest(v.co)
            if (v.co-q).dot(nn)<0 and d<.05: bad.append((tuple(round(x,3) for x in v.co),round(d,4)))
        if bad: print('## hair inside',n,bad)
sc.render.engine='BLENDER_EEVEE';sc.eevee.taa_render_samples=12;sc.view_settings.view_transform='Standard'
wd=bpy.data.worlds.new('w');sc.world=wd;wd.use_nodes=True;n=wd.node_tree.nodes['Background'];n.inputs[0].default_value=(.62,.64,.68,1);n.inputs[1].default_value=.5
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('c'));sc.collection.objects.link(cam);sc.camera=cam;cam.data.type='ORTHO'
s_=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN'));sc.collection.objects.link(s_);s_.data.energy=2;s_.rotation_euler=Vector((.5,-1,.9)).to_track_quat('Z','Y').to_euler()
sc.render.resolution_x=sc.render.resolution_y=460
def show(*k):
    for o in bpy.data.objects: o.hide_render=o.type=='MESH' and o.name not in k
def rot(b,ax,deg):
    pb=arm.pose.bones[b]; bpy.context.view_layer.update(); M=pb.matrix.copy(); h=M.translation.copy()
    pb.matrix=Matrix.Translation(h)@Matrix.Rotation(math.radians(deg),4,ax)@Matrix.Translation(-h)@M; bpy.context.view_layer.update()
def mv(b,v):
    pb=arm.pose.bones[b]; bpy.context.view_layer.update(); M=pb.matrix.copy(); M.translation+=Vector(v); pb.matrix=M; bpy.context.view_layer.update()
def reset():
    for b in arm.pose.bones: b.matrix_basis=Matrix()
    bpy.context.view_layer.update()
def shot(n,d,z=1.65,sc_=.27):
    d=Vector(d).normalized();cam.location=Vector((0,-.03,z))+d*3;cam.rotation_euler=d.to_track_quat('Z','Y').to_euler();cam.data.ortho_scale=sc_
    sc.render.filepath=O+'p_'+n+'.png';bpy.ops.render.render(write_still=True)
FR=(0,-1,0);Q=(-.8,-1,.15)
NEW=('Female_Head_2.0-LowPoly','Female_Hair_LongSwept-Black')
# +rotation about world X: front (-Y) point moves DOWN
def lids(u,l):
    for k in 'LR': rot('EyelidUpper_'+k,'X',u); rot('EyelidLower_'+k,'X',-l)
if part=='A':
    show(*NEW)
    lids(76,42); shot('blink',FR); shot('blinkq',Q); reset()
    lids(41,6); shot('tired',FR); reset()
    for k in 'LR': rot('Eye_'+k,'Z',32)
    shot('eyeL',FR); shot('eyeLq',Q); reset()
    for k in 'LR': rot('Eye_'+k,'X',26)
    shot('eyeD',FR); reset()
elif part=='B':
    show(*NEW)
    rot('Jaw_M','X',6)
    for k,g in(('L',1),('R',-1)):
        mv('EyebrowInner_'+k,(0,0,.015));mv('EyebrowMid_'+k,(0,0,.015));mv('EyebrowOuter_'+k,(0,0,.012))
    shot('surprise',FR); reset()
    for k,g in(('L',1),('R',-1)): mv('OuterMouth_'+k,(g*.0255,0,.0315));mv('Cheek_'+k,(0,0,.0225))
    shot('smile',FR); reset()
    for k,g in(('L',1),('R',-1)): mv('EyebrowInner_'+k,(-g*.01,0,-.012));mv('EyebrowMid_'+k,(0,0,-.007));mv('EyebrowOuter_'+k,(0,0,.008))
    shot('anger',FR); reset()
    rot('Jaw_M','X',24); shot('jaw24',Q); reset()
    show(*NEW,'Female_Torso_Tshirt-White')
    rot('Neck_M','X',8);rot('Head_M','X',14); shot('down',Q,1.6,.45); reset()
    rot('Neck_M','Z',10);rot('Head_M','Z',19); shot('turn',FR,1.6,.45); reset()
else:
    show(NEW[0],NEW[1],'Female_Torso_Body'); shot('nude',FR,1.6,.45)
    show(NEW[0],NEW[1],'Female_Torso_CoverallsBlue'); shot('cover',(.8,-1,.7),1.6,.45)
    show(NEW[0],NEW[1],'Female_Torso_Tshirt-White'); shot('top',(.5,-1,1.1),1.6,.45)
    for i,h in enumerate(('Female_Hair_Mem_Red','Female_Hair_BobBlonde','Female_Hair_Bob-Red-2.0','Female_Hair_Harley')): show(NEW[0],h); shot(f'h{i}',Q)
    for i,h in enumerate(('Female_Head_Body','Female_Head_Hot','Female_Head_Vanilla','Female_Head_2.0')): show(h,NEW[1]); shot(f'o{i}',(.7,-1,.15))
    show(NEW[0],NEW[1],'Neutral_Hat_CapBlueYellow'); shot('cap',Q)

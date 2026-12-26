"""blender -b base_X.blend -P render.py -- X group outdir scale [views] [look numbers] [pose]"""
import bpy,sys,os,math
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from outfits import *
a=sys.argv[sys.argv.index('--')+1:]; g,grp,out,scale=a[0],a[1],a[2],float(a[3]); views=a[4].split(',') if len(a)>4 else ['q','b']; nums=[int(x) for x in a[5]] if len(a)>5 and a[5]!='all' else None; pose=a[6] if len(a)>6 else 'A'
b=Body(g); looks=LOOKS[g][grp]; sel=[(i,l) for i,l in enumerate(looks) if nums is None or i in nums]
made=build(b,{n for _,l in sel for n in l[1]}); miss={n for _,l in sel for n in l[1]}-set(made); assert not miss,miss
for n,o in made.items(): print('##',o.name,len(o.data.polygons),'tris')
sc=bpy.context.scene; sc.render.engine='BLENDER_EEVEE'; sc.eevee.taa_render_samples=16; sc.view_settings.view_transform='Standard'
mt=b.mat; mt.use_nodes=True; mt.use_backface_culling=True
nt=mt.node_tree; nt.nodes.clear(); im=next(i for i in bpy.data.images if 'albedo' in i.name); tx=nt.nodes.new('ShaderNodeTexImage'); tx.image=im; tx.interpolation='Closest'
bs=nt.nodes.new('ShaderNodeBsdfPrincipled'); bs.inputs['Roughness'].default_value=.85; ou=nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(tx.outputs[0],bs.inputs['Base Color']); nt.links.new(bs.outputs[0],ou.inputs[0])
wd=bpy.data.worlds.new('w'); sc.world=wd; wd.use_nodes=True; n=wd.node_tree.nodes['Background']; n.inputs[0].default_value=(.66,.70,.74,1); n.inputs[1].default_value=.75
def sun(d,e,ang=.15):
    s=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); sc.collection.objects.link(s); s.data.energy=e; s.data.angle=ang; s.rotation_euler=Vector(d).to_track_quat('Z','Y').to_euler(); return s
key=sun((1,-1,1),2.4); fill=sun((1,-1,.4),.5)
fl=bpy.data.meshes.new('fl'); fl.from_pydata([(-90,-90,0),(90,-90,0),(90,90,0),(-90,90,0)],[],[(0,1,2,3)]); fo=bpy.data.objects.new('zfloor',fl); sc.collection.objects.link(fo)
fm=bpy.data.materials.new('fl'); fm.use_nodes=True; fm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.58,.62,.65,1); fm.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=1; fl.materials.append(fm)
arm=b.arm
def rot(bn,ax,deg):
    pb=arm.pose.bones[bn]; bpy.context.view_layer.update(); M=pb.matrix.copy(); h=M.translation.copy(); pb.matrix=Matrix.Translation(h)@Matrix.Rotation(math.radians(deg),4,ax)@Matrix.Translation(-h)@M; bpy.context.view_layer.update()
from mathutils import Matrix
def arms(d,el=0):
    for s,k in((1,'L'),(-1,'R')): rot('Scapula_'+k,'Y',s*d*.12); rot('Shoulder_'+k,'Y',s*d*.88); rot('Elbow_'+k,'Y',s*8)
if pose=='A': arms(48)
elif pose=='idle': arms(74)
elif pose=='walk':
    arms(72); rot('Hip_L','X',-28); rot('Knee_L','X',12); rot('Hip_R','X',22); rot('Knee_R','X',38); rot('Shoulder_L','X',24); rot('Shoulder_R','X',-26); rot('Elbow_R','X',-30); rot('Elbow_L','X',-14)
elif pose=='sit':
    arms(66); 
    for k in 'LR': rot('Hip_'+k,'X',-82); rot('Knee_'+k,'X',80); rot('Shoulder_'+k,'X',-28); rot('Elbow_'+k,'X',-50)
elif pose=='reach':
    arms(40)
    for s,k in((1,'L'),(-1,'R')): rot('Shoulder_'+k,'Z',-s*62); rot('Elbow_'+k,'Z',-s*15)
    rot('Spine1_M','X',22)
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.type='ORTHO'
W,Hh=int(520*scale),int(760*scale); sc.render.resolution_x,sc.render.resolution_y=W,Hh
V={'f':(0,-1,.10),'q':(.62,-1,.12),'s':(1,-.05,.08),'b':(-.35,1,.12),'B':(0,1,.10),'h':(.5,-1,.15),'u':(.7,-1,-.35)}
hats={}
for i,(hair,parts) in sel:
    P=b.P; show={made[n].name for n in parts}|{P+b.head}
    if not any(n.startswith('Hands_') for n in parts): show.add(P+'Hands_Body')
    hr=None
    if hair:
        o=bpy.data.objects[P+hair]; hr=o.copy(); hr.data=o.data.copy(); hr.name='zhair'; sc.collection.objects.link(hr); show.add(hr.name)
        if any('Beanie' in n for n in parts):
            import bmesh
            bm=bmesh.new(); bm.from_mesh(hr.data)
            for v in bm.verts:
                k=min(1,max(0,(v.co.z-1.68)/.012))
                if k>0:   # squeeze the crown under the knit, as the game does for full hairstyles
                    v.co.z=min(v.co.z,1.79); dy=v.co.y+.03; f=max(0,(v.co.z-1.73)/.10); m=math.hypot(v.co.x/(.092*(1-f*.5)),dy/((.102 if dy<0 else .116)*(1-f*.5)))
                    if m>1: v.co.x=lerp(v.co.x,v.co.x/m,k); v.co.y=lerp(v.co.y,dy/m-.03,k)
            bm.to_mesh(hr.data); bm.free()
    for o in bpy.data.objects:
        if o.type=='MESH': o.hide_render=o.name not in show and o.name!='zfloor'
    for vn in views:
        d=Vector(V[vn]).normalized(); hd=vn=='h'; z=1.52 if hd else .90; cam.data.ortho_scale=(.62 if hd else 2.02)*max(1,1)
        cam.location=Vector((0,0,z))+d*6; cam.rotation_euler=d.to_track_quat('Z','Y').to_euler(); side=Vector((d.x,d.y,0)).normalized(); r=Vector((-side.y,side.x,0))
        key.rotation_euler=(side*1.0+r*-.75+Vector((0,0,1.1))).to_track_quat('Z','Y').to_euler(); fill.rotation_euler=(side+r*1.2+Vector((0,0,.2))).to_track_quat('Z','Y').to_euler()
        sc.render.filepath=os.path.join(os.path.abspath(out),f'{g}_{grp}_{i}_{pose}_{vn}.png'); bpy.ops.render.render(write_still=True)
    if hr: bpy.data.objects.remove(hr)

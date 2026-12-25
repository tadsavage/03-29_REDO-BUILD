src=open('hat.py').read(); exec(src[:src.index("H=[next(")])
import mathutils
sc.render.resolution_x=sc.render.resolution_y=300
H=['Neutral_Hat_HardhatOrange','Neutral_Hat_CapBlueYellow']
new=[n for n in hairs if any(k in n for k in('StackedBob','ShortBobF','BettieW','BluntB','CenterP','HighPony','Pigtails','FlipLob','AsymBob','Shag','PoodleC','Pageboy','LongSwept'))]
SQ0,SQ1,K=1.650,1.690,.10
def dn(p):  # 1 = on the hair dome
    x,y,z=p.x/.112,(p.y+.02)/.120,(p.z-1.685)/.122; return (x*x+y*y+z*z)**.5
for n in new:
  me0=bpy.data.objects[n].data
  for k,hh in enumerate(H):
    o=bpy.data.objects[n]; o.data=me=me0.copy(); CUT=1.688 if k or 'Poodle' in n else 1.722; V=[v.co.copy() for v in me.vertices]; tail='tail' in n.lower()
    kill=[p.index for p in me.polygons if all(V[i].z>CUT for i in p.vertices) and (not tail or dn(sum((V[i] for i in p.vertices),Vector())/len(p.vertices))<1.13)]
    for v in me.vertices:
        if tail and dn(v.co)>1.13: continue
        w=min(1,max(0,(v.co.z-SQ0)/(SQ1-SQ0))); f=1-K*w; v.co.x*=f; v.co.y=-.02+(v.co.y+.02)*f
    import bmesh
    b=bmesh.new(); b.from_mesh(me); b.faces.ensure_lookup_table(); bmesh.ops.delete(b,geom=[b.faces[i] for i in kill],context='FACES_ONLY'); b.to_mesh(me); b.free()
    show('Female_Head_2.0-LowPoly','Female_Torso_Tshirt-White',n,hh); shot(f'hat_{n[12:]}_{k}',(.62,-1,.25),1.68,.36); shot(f'hbt_{n[12:]}_{k}',(.7,1,.25),1.68,.36)

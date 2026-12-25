import bpy, bmesh, math, sys
from mathutils import Vector
K=0.000558
def W(p): return Vector((p[0]*K, -0.15+(1222-p[1])*K, 1.80-(p[2]-95)*K))   # (dx from centre, side px, height px)
ROOT="C:/Users/MURILLO/Documents/GitHub/03-29-26 REDO/"
UV=dict(skin=(.688,.938),skinbody=(.688,.938),shade=(.5290,.930),ear=(.5290,.930),lip=(.2544,.6206),dark=(.0344,.7256),
        hair=(.0344,.7256),white=(.8794,.2426),iris=(.2544,.3676),pupil=(.038,.082))
WP=W
FIT=.97
class M:
    def __init__(s): s.v=[];s.i={};s.f=[];s.c=[];s.d=[]
    def vert(s,p):
        k=tuple(round(x,3) for x in p)
        if k not in s.i: s.i[k]=len(s.v); s.v.append(k)
        return s.i[k]
    def face(s,pts,col,out=None):
        ids=[]
        for p in pts:
            j=s.vert(p)
            if j not in ids: ids.append(j)
        if len(ids)<3: return
        # wind so the normal points to 'out' (world vector) 
        w=[W(s.v[j]) for j in ids]; n=Vector()
        for a in range(len(w)):
            p,q=w[a],w[(a+1)%len(w)]; n+=p.cross(q)
        c=sum(w,Vector())/len(w)
        o=out(c) if callable(out) else out
        if n.dot(o)<0: ids.reverse()
        s.f.append(ids); s.c.append(col)
    def build(s,name,coll,mat):
        me=bpy.data.meshes.new(name); me.from_pydata([WP(p) for p in s.v],[],s.f); me.materials.append(mat)
        u=me.uv_layers.new(name='UVMap')
        for p,c in zip(me.polygons,s.c):
            p.use_smooth=False
            for l in p.loop_indices: u.data[l].uv=UV[c]
        o=bpy.data.objects.new(name,me); coll.objects.link(o); return o
def mir(p): return (-p[0],p[1],p[2])
H=M()
CEN=W((0,1010,330)); outw=lambda c:c-CEN
def both(pts,col,out=outw):
    H.face(pts,col,out)
    o2=out if callable(out) else Vector((-out[0],out[1],out[2]))
    H.face([mir(p) for p in pts],col,o2)
F=Vector((0,-1,0))
def mid(half,col,out=outw):
    a=[p for p in half if p[0]==0]; b=[p for p in half if p[0]!=0]
    H.face([a[0]]+b+a[1:]+[mir(p) for p in reversed(b)],col,out)
# --- face, half (dx>=0) ---
FT0=(0,1166,196);FT1=(66,1157,190);FT2=(110,1140,245);FS=(136,1095,290)
M1=(0,1187,288);M2=(0,1178,341);M3=(0,1206,386);M4=(0,1224,403);M5=(0,1217,419);M6=(0,1198,428)
BI=(31,1184,301);BP=(102,1157,284);BT=(130,1125,300);T=(138,1108,333)
N2=(13,1176,341);N3=(12,1203,386);N4=(15,1217,405);A1=(26,1186,396);A2=(32,1188,420);A3=(26,1192,426);CL=(8,1197,428);NI=(8,1213,420);NO=(20,1207,416)
CR1=(42,1165,324);CR2=(93,1150,307)
EI=(33,1159,353);u1=(57,1165,323);u2=(94,1154,313);eo=(131,1116,332);l2=(102,1146,360);l1=(76,1157,364)
CH=(122,1142,396);CM=(79,1163,477);MS=(62,1172,459);K0=(0,1177,543);K1=(36,1167,538)
E1=(145,1016,344);E2=(141,1016,405);J3=(134,1010,424);J2=(108,1035,486);J1=(83,1092,511)
U0=(0,1201,451);U1=(12,1203,443);U1b=(27,1195,450);Lc=(49,1180,471);R0=(0,1208,454);R1=(14,1210,448)
X0=(0,1206,467);X1=(18,1206,461);I0=(0,1195,470);I1=(20,1194,467);B0=(0,1204,490);B1=(23,1202,485);I0b=(0,1195,470.6);I1b=(20,1194,467.6);C0=(0,1187,499);C1=(25,1184,496)
for f in [(FT0,FT1,BI,M1),(FT1,FT2,BP,BI),(FT2,FS,BT,BP),(FS,E1,T,BT),
 (M1,BI,N2,M2),(BI,CR1,EI,N2),(BI,BP,CR2,CR1),(BP,BT,T,CR2),(CR1,CR2,u2,u1),(EI,CR1,u1),(CR2,T,eo,u2),
 (EI,l1,A1),(l1,l2,CH,A1),(l2,eo,T,CH),(A1,CH,A2),(A2,CH,CM,MS),(MS,CM,Lc),(A3,A2,MS,Lc,U1b),(CL,A3,U1b,U1),(M6,CL,U1,U0),
 (M2,N2,N3,M3),(M3,N3,N4,M4),(N2,EI,A1,N3),(N3,A1,N4),(N4,A1,A2,NO),
 (Lc,CM,K1,C1),(C0,C1,K1,K0),(T,E1,E2,CH),(CH,E2,J3,J2,CM),(CM,J2,J1,K1)]: both(f,'skin')
DN=Vector((0,-.3,-1))
both((M4,N4,NI,M5),'skin',Vector((0,-1,-.6))); both((N4,NO,NI),'skin',DN); both((M5,NI,CL,M6),'skin',DN); both((A2,A3,NO),'skin',DN)
both((NO,A3,CL,NI),'shade',DN)
# lips
for f,c in [((U0,U1,R1,R0),'lip'),((U1,U1b,Lc,R1),'lip'),((R0,R1,X1,X0),'lip'),((R1,Lc,X1),'lip'),((X0,X1,I1,I0),'lip'),((X1,Lc,I1),'lip'),
            ((I0b,I1b,B1,B0),'lip'),((I1b,Lc,B1),'lip'),((I0,I1,Lc,I1b,I0b),'dark'),((B0,B1,C1,C0),'lip'),((B1,Lc,C1),'lip')]: both(f,c,F)
# under chin + neck
T0=(0,1072,540);T1=(62,1026,506);NS=(78,975,480);NB1=(62,900,455);NB0=(0,888,460)
t0=(0,1058,657);t1=(52,1046,650);t2=(98,985,626);b1=(80,880,600);b0=(0,862,597)
NC=lambda c:c-Vector((0,W((0,980,0)).y,c.z))
W2=(112,925,385);W1=(66,865,385);W0=(0,852,390)
mid((K0,K1,T0),'skin',DN); both((K1,J1,J2,T1,T0),'skin',DN); both((J2,J3,NS,T1),'skin',Vector((.5,0,-1))); both((J3,W2,NS),'skin',Vector((1,0,-.6))); both((W2,W1,NB1,NS),'skin',Vector((.3,.5,-1))); mid((W0,W1,NB1,NB0),'skin',Vector((0,.5,-1)))
for f in [(T0,T1,t1,t0),(T1,NS,t2,t1),(NS,NB1,b1,t2)]: both(f,'skin',NC)
mid((NB0,NB1,b1,b0),'skin',Vector((0,1,0)))
# skull (under the hair, so other hair styles and hats fit)
S0=(0,1070,143);S1=(62,1066,150);S2=(130,1050,205);Q0=(0,900,143);Q1=(62,905,150);Q2=(128,935,215);Z0=(0,832,240);Z1=(70,845,245);Z2=(118,905,300);EB=(134,970,350)
for f in [(S0,S1,FT1,FT0),(Q0,Q1,S1,S0),(Z0,Z1,Q1,Q0),(W0,W1,Z1,Z0)]: mid(f,'skin')
for f in [(FT1,FT2,S2,S1),(FT2,FS,E1,S2),(S1,S2,Q2,Q1),(S2,E1,EB,Q2),(Q1,Q2,Z2,Z1),(Q2,EB,W2,Z2),(Z1,Z2,W2,W1),(E1,E2,J3,W2,EB)]: both(f,'skin')
# --- ears ---
o=[(145,1016,344),(160,993,318),(170,970,313),(180,957,320),(187,948,359),(172,963,406),(152,996,424),(141,1016,405)]
n=[(150,1008,357),(159,984,331),(169,966,330),(174,957,362),(163,971,399),(149,1003,399)]
c0=(143,992,372)
bk=[(136,988,320),(126,964,316),(126,947,325),(126,938,360),(126,954,410),(130,985,427)]
SD=Vector((1,-.5,0)); BKV=Vector((.2,1,0))
for f in [(o[0],o[1],n[1],n[0]),(o[1],o[2],n[2],n[1]),(o[2],o[3],n[3],n[2]),(o[3],o[4],n[3]),(o[4],o[5],n[4],n[3]),(o[5],o[6],n[5],n[4]),(o[6],o[7],o[0],n[0],n[5])]: both(f,'skin',SD)
c1=(145,993,381);c0=(146,991,361)
for f,c in [((n[0],n[1],c0),'ear'),((n[1],n[2],c0),'ear'),((n[2],n[3],c0),'skin'),((n[3],n[4],c1,c0),'skin'),((n[4],n[5],c1),'ear'),((n[5],n[0],c0,c1),'skin')]: both(f,c,SD)
EC=W((130,985,365)); eo_=lambda c:(c-Vector((EC.x*(1 if c.x>0 else -1),EC.y,EC.z)))+Vector((0,.02,0))
both((o[0],o[1],bk[0]),'skin',Vector((0,0,1))); both((o[6],o[7],bk[5]),'skin',Vector((0,0,-1)))
for a in range(5): both((o[a+1],o[a+2],bk[a+1],bk[a]),'skin',eo_)
# --- eyes ---
def off(p,s,dx=0,dy=0): return (p[0]+dx,p[1]+s,p[2]+dy)
wh=[off(EI,-5),off(u1,-7),off(u2,-7),off(eo,-5),off(l2,-6),off(l1,-6)]
ec=(76,1146,340)
both((wh[0],wh[1],wh[2],ec),'white',F); both((wh[2],wh[3],wh[4],ec),'white',F); both((wh[4],wh[5],wh[0],ec),'white',F)
def disc(r,s0,cnt,rot,yaw):
    return [(76+r*math.cos(rot+2*math.pi*a/cnt), s0-yaw*r*math.cos(rot+2*math.pi*a/cnt), 340+r*math.sin(rot+2*math.pi*a/cnt)) for a in range(cnt)]
both(disc(22.5,1155.5,8,math.pi/8,.12),'iris',F); both(disc(11,1156.8,6,math.pi/6,.12),'pupil',F)
# eyeliner: upper edge sits on the lid, lower edge stands proud
tp=off(eo,3,3,-1);a0=off(EI,2);a1=off(u1,3);a2=off(u2,3);d1=(59,1170,329);d2=(91,1160,320);d3=(116,1130,338);d4=(104,1147,356)
for f in [(a0,a1,d1),(a1,a2,d2,d1),(a2,tp,d3,d2),(tp,d4,d3)]: both(f,'dark',F)
# brows: solid bars
P=[(30,1189,302),(37,1189,287),(102,1163,277),(101,1164,288),(130,1129,302)]
Pb=[off(p,-11) for p in P]
both((P[0],P[1],P[2],P[3]),'dark',F); both((P[3],P[2],P[4]),'dark',F)
both((P[1],P[2],Pb[2],Pb[1]),'dark',Vector((0,0,1))); both((P[2],P[4],Pb[2]),'dark',Vector((.3,0,1)))
both((P[0],P[3],Pb[3],Pb[0]),'dark',Vector((0,0,-1))); both((P[0],P[1],Pb[1],Pb[0]),'dark',Vector((-1,0,0)))
# --- hair ---
R=M(); HC=W((0,985,330)); ho=lambda c:Vector((c.x,c.y-HC.y,max(0,c.z-HC.z)*1.0))
def side(g,A):
    def q(d,s,y): return (g*d,s,y)
    A0=(0,1174,190);A1,A2,A3,A5=[q(*p) for p in A['h']]
    B0=(0,1169,157);B1=q(*A['b1']);B2=q(143,1098,206);B3=q(166,1044,260);B4=q(158,972,312)
    C0=(0,1130,125);C1=q(84,1100,130);C2=q(144,1052,170)
    D0=(0,1015,95);D1=q(83,1005,108);D2=q(152,1000,158);D3=q(180,983,224)
    E0_=(0,930,103);E1_=q(83,918,118);E2_=q(150,903,163);E3_=q(181,902,218)
    F0=(0,865,138);F1=q(80,866,150);F2=q(136,862,192)
    G0=(0,818,214);G1=q(85,830,228);G2=q(152,850,246)
    H0=(0,799,288);H1=q(95,812,300);H2=q(166,852,335);H3=q(191,905,352);H4=q(187,934,316)
    I0_=(0,812,446);I1_=q(95,824,458);I2_=q(168,877,472);I3_=q(184,972,498)
    J0=(0,801,623);J1_=q(95,812,634);J2_=q(178,850,636);J3_=q(204,985,623)
    V1=q(130,936,335);V2=q(129,975,510);V3=q(160,990,636)
    m1t=q(68,872,340);m1b=q(68,872,622);m0t=(0,862,340);m0b=(0,846,620)
    h='hair'; f=lambda *p,out=ho:R.face(p,h,out)
    f(A0,A1,B1,B0);f(A1,A2,B1);f(A2,A3,B2,B1);f(A3,B3,B2);f(A3,A5,B3);f(A5,B4,B3)
    f(B0,B1,C1,C0);f(B1,B2,C2,C1);f(B2,B3,D3,C2);f(B3,B4,D3);f(C0,C1,D1,D0);f(C1,C2,D2,D1);f(C2,D3,D2)
    f(D0,D1,E1_,E0_);f(D1,D2,E2_,E1_);f(D2,D3,E3_,E2_);f(D3,B4,H4,E3_);f(E3_,H4,H3)
    f(E0_,E1_,F1,F0);f(E1_,E2_,F2,F1);f(E2_,E3_,G2,F2);f(F0,F1,G1,G0);f(F1,F2,G2,G1);f(G0,G1,H1,H0);f(G1,G2,H2,H1);f(G2,E3_,H3,H2)
    f(H0,H1,I1_,I0_);f(H1,H2,I2_,I1_);f(H2,H3,I2_);f(H3,H4,I3_,I2_);f(I0_,I1_,J1_,J0);f(I1_,I2_,J2_,J1_);f(I2_,I3_,J3_,J2_)
    f(H4,V1,V2,I3_,out=F);f(I3_,V2,V3,J3_,out=F)
    f(V1,V2,V3,m1b,m1t,out=Vector((-g,-1,0)));f(m1t,m1b,m0b,m0t,out=F)
    d=Vector((0,0,-1)); f(J3_,V3,J2_,out=d);f(J2_,V3,m1b,J1_,out=d);f(J1_,m1b,m0b,J0,out=d)
    f(B4,H4,V1,out=F)
    # underside of the fringe
    Z=[(0,1148,199)]+[q(p[0]-9,p[1]-26,p[2]+8) for p in A['h'][:3]]
    L=[A0,A1,A2,A3]
    for a in range(3): f(L[a],L[a+1],Z[a+1],Z[a],out=Vector((0,-.4,-1)))
    f(A3,A5,Z[3],out=Vector((0,-.4,-1)))
side(-1,dict(h=[(58,1170,214),(108,1158,243),(140,1096,291),(151,1016,345)],b1=(95,1150,186)))
side(1,dict(h=[(67,1170,182),(113,1150,227),(137,1094,287),(151,1016,345)],b1=(84,1148,150)))

HN,RN='Female_Head_2.0-LowPoly','Female_Hair_LongSwept-Black'
WT={}
def w(pts,**k):
    for p in pts: WT[tuple(round(x,3) for x in p)]=k
w([K0,K1,C0,C1,B0,B1,I0b,I1b],Jaw_M=1); w([J1],Jaw_M=.6,Head_M=.4); w([J2],Jaw_M=.25,Head_M=.75); w([CM],Jaw_M=.35,LowerCheek_=.1,Head_M=.55)
w([Lc],Jaw_M=.3,OuterMouth_=.25,Head_M=.45); w([U1b],OuterMouth_=.12,Head_M=.88); w([MS],OuterMouth_=.14,Cheek_=.12,Jaw_M=.1,Head_M=.64)
w([A2,A3],Cheek_=.06,Head_M=.94); w([CH],Cheek_=.18,Head_M=.82)
w([BI,P[0],P[1],Pb[0],Pb[1]],EyebrowInner_=.5,Head_M=.5); w([BP,P[2],P[3],Pb[2],Pb[3]],EyebrowMid_=.35,EyebrowOuter_=.15,Head_M=.5); w([BT,P[4],Pb[4]],EyebrowOuter_=.45,Head_M=.55)
w([M1],EyebrowCenter_M=.4,Head_M=.6)
w([u1,u2,a1,a2,d1,d2],EyelidUpper_=.75,Head_M=.25); w([l1,l2],EyelidLower_=1); w([d3],EyelidUpper_=.45,Head_M=.55)
w([wh[1],wh[2]],EyelidUpper_=.0,Head_M=1)
w(disc(22.5,1155.5,8,math.pi/8,.12)+disc(11,1156.8,6,math.pi/6,.12),Eye_=.5,Head_M=.5)
w([T0],Jaw_M=.15,Head_M=.35,Neck_M=.5); w([T1,NS,NB1,NB0],Head_M=.45,Neck_M=.55); w([t0,t1,t2,b1,b0],Neck_M=.4,Chest_M=.6)
def skin(ob,m,fn,arm):
    for i,p in enumerate(m.v):
        for n,x in fn(p).items():
            if x<=0: continue
            n=n+('L' if p[0]>0 else 'R') if n.endswith('_') else n
            (ob.vertex_groups.get(n) or ob.vertex_groups.new(name=n)).add([i],x,'REPLACE')
    ob.parent=arm; md=ob.modifiers.new('Armature','ARMATURE'); md.object=arm
def headw(p):
    return WT.get(p) or WT.get((-p[0],p[1],p[2])) or dict(Head_M=1)
def hairw(p):
    t=min(1,max(0,(p[2]-400)/220)); return dict(Head_M=1-.72*t,Neck_M=.45*t,Chest_M=.27*t)
def add():
    arm=bpy.data.objects['DeformationSystem']; mat=bpy.data.materials['AA_PP']; col=arm.users_collection[0]
    UVN=bpy.data.objects['Female_Head_Body'].data.uv_layers.active.name
    from mathutils.bvhtree import BVHTree
    ob=bpy.data.objects['Female_Head_Body']; bv=BVHTree.FromPolygons([v.co for v in ob.data.vertices],[p.vertices for p in ob.data.polygons]); C=Vector((0,-.02,1.66))
    SK=[FT0,FT1,FT2,FS,S0,S1,S2,Q0,Q1,Q2,Z0,Z1,Z2]; keys=[tuple(round(x,3) for x in p) for p in SK]
    global WP
    base=WP
    fix={}
    for k in keys:
        for q in (k,(-k[0],k[1],k[2])):
            c=base(q); d=c-C; L=d.length; h=None; o=C+d.normalized()*.3
            hit=bv.ray_cast(o,-d.normalized(),.3)[0]
            if hit is not None:
                m=(hit-C).length*FIT
                if m<L: fix[q]=C+d.normalized()*m
    print('## skull points pulled in',len(fix),'most %.1f mm'%(1000*max([(base(k)-v).length for k,v in fix.items()] or [0])))
    WP=lambda p:fix.get(tuple(p)) or base(p)
    out=[]
    for n,m,f in((HN,H,headw),(RN,R,hairw)):
        assert n not in bpy.data.objects
        o=m.build(n,col,mat); o.data.uv_layers[0].name=UVN; skin(o,m,f,arm); out.append(o)
        print('##',n,'verts',len(o.data.vertices),'faces',len(o.data.polygons),'tris',sum(len(p.vertices)-2 for p in o.data.polygons),'maxz %.3f'%max(v.co.z for v in o.data.vertices))
        for v in o.data.vertices: assert abs(sum(g.weight for g in v.groups)-1)<1e-4 and len(v.groups)<=4
    return out

import bpy,math,json
from math import sin,cos,radians as rad
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
HC=json.load(open('haircol.json')); CY=-.02; Z0=1.69
class HB:
    def __init__(s): s.v=[];s.f=[];s.c=[]
    def add(s,p): s.v.append(Vector(p)); return len(s.v)-1
    def face(s,ids,c,out=None):
        if out is not None:
            n=Vector()
            for a in range(len(ids)): n+=s.v[ids[a]].cross(s.v[ids[(a+1)%len(ids)]])
            ce=sum((s.v[i] for i in ids),Vector())/len(ids)
            if n.dot(out(ce) if callable(out) else out)<0: ids=ids[::-1]
        s.f.append(list(ids)); s.c.append(c)
    def make(s,name,coll,mat,uvn,arm):
        me=bpy.data.meshes.new(name); me.from_pydata(s.v,[],s.f); me.materials.append(mat); u=me.uv_layers.new(name=uvn)
        for p,c in zip(me.polygons,s.c):
            p.use_smooth=False
            for l in p.loop_indices: u.data[l].uv=HC[c]
        o=bpy.data.objects.new(name,me); coll.objects.link(o)
        g={n:o.vertex_groups.new(name=n) for n in('Head_M','Neck_M','Chest_M')}
        for i,p in enumerate(s.v):
            t=min(1,max(0,(1.62-p.z)/.13)); t=t*t*(3-2*t)
            for n,w in(('Head_M',1-.72*t),('Neck_M',.45*t),('Chest_M',.27*t)):
                if w>0: g[n].add([i],w,'REPLACE')
        o.parent=arm; m=o.modifiers.new('Armature','ARMATURE'); m.object=arm; return o
def bvh(names,ears=True):
    vs=[];fs=[]
    for n in names:
        o=bpy.data.objects[n]; b=len(vs); vs+= [v.co.copy() for v in o.data.vertices]
        for p in o.data.polygons:
            if ears or max(abs(o.data.vertices[i].co.x) for i in p.vertices)<.0815: fs.append([b+i for i in p.vertices])
    return BVHTree.FromPolygons(vs,fs)
def hitr(b,t,z,R=.3):
    d=Vector((sin(rad(t)),-cos(rad(t)),0)); c=Vector((0,CY,z)); h=b.ray_cast(c+d*R,-d,R)[0]
    return (h-c).length if h else 0
def lerpt(tab,x):
    ks=sorted(tab)
    if x<=ks[0]: return tab[ks[0]]
    for a,b in zip(ks,ks[1:]):
        if x<=b: return tab[a]+(tab[b]-tab[a])*(x-a)/(b-a)
    return tab[ks[-1]]
def setup():
    global BA,BN,BL,BT
    H_=('Female_Head_Body','Female_Head_Hot','Female_Head_2.0-LowPoly'); BA=bvh(H_); BN=bvh(H_,False); BL=bvh(H_[2:],False); BT=bvh(('Female_Torso_Body','Female_Torso_Tshirt-White'))
def P(t,r,z): return Vector((r*sin(rad(t)),CY-r*cos(rad(t)),z))
HEADS=('Female_Head_Body','Female_Head_Hot','Female_Head_2.0-LowPoly','Female_Head_Vanilla','Female_Head_2.0')
def samples(tight):
    out=[]
    for n in HEADS:
        me=bpy.data.objects[n].data
        for p in me.polygons:
            v=[me.vertices[i].co for i in p.vertices]; c=sum(v,Vector())/len(v); pts=[c]+v+[(v[i]+v[i-1])/2 for i in range(len(v))]+[(a+c)/2 for a in v]
            for q in pts:
                ear=abs(q.x)>.0815
                if q.z>1.70 and not ear: out.append((q.copy(),Vector((0,CY,1.66))))
                elif ear and not tight and q.z>1.55: out.append((q.copy(),Vector((0,CY,q.z))))
                elif q.z>1.60 and q.y>.02 and not ear: out.append((q.copy(),Vector((0,CY,q.z))))
    return out
def poke(vs,fs,smp,gap):
    b=BVHTree.FromPolygons(vs,fs); r=[]
    for p,C in smp:
        d=p-C; L=d.length
        if L<.01: continue
        d/=L; o=C; last=None
        for _ in range(14):
            h=b.ray_cast(o,d,.4)
            if h[0] is None: break
            last=h; o=h[0]+d*1e-4
        if last and (last[0]-C).length<L+gap: r.append((last[2],d,L+gap-(last[0]-C).length))
    return r
def fit(m,outer,tight):
    smp=samples(tight); ok=set(outer)
    for it in range(14):
        bad=poke(m.v,m.f,smp,.003)
        if not bad: break
        mv={}
        for f,d,e in bad:
            for i in m.f[f]:
                if i in ok and (i not in mv or e>mv[i][1]): mv[i]=(d,e)
        for i,(d,e) in mv.items(): m.v[i]=m.v[i]+d*min(e+.0005,.02)
def tube(m,c,pts,rs,sides=6,flat=1.0,tip=True,roll=0):
    pts=[Vector(p) for p in pts]; rings=[]; up=Vector((0,1,.2))
    for i,p in enumerate(pts):
        d=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized(); x=d.cross(up).normalized(); y=x.cross(d).normalized()
        if i==len(pts)-1 and tip: rings.append([m.add(p)]); break
        rings.append([m.add(p+x*rs[i]*cos(2*math.pi*a/sides+roll)+y*rs[i]*flat*sin(2*math.pi*a/sides+roll)) for a in range(sides)])
    for i,(A,B_) in enumerate(zip(rings,rings[1:])):
        ce=(pts[i]+pts[i+1])/2
        for a in range(sides):
            b=(a+1)%sides
            m.face([A[a],A[b],B_[0]] if len(B_)==1 else [A[a],A[b],B_[b],B_[a]],c,lambda q,ce=ce:q-ce)
    m.face(rings[0],c,pts[0]-pts[1])
    if not tip: m.face(rings[-1],c,pts[-1]-pts[-2])
def ico(m,c,p,r,seed):
    g=(1+5**.5)/2; vs=[(-1,g,0),(1,g,0),(-1,-g,0),(1,-g,0),(0,-1,g),(0,1,g),(0,-1,-g),(0,1,-g),(g,0,-1),(g,0,1),(-g,0,-1),(-g,0,1)]
    fs=[(0,11,5),(0,5,1),(0,1,7),(0,7,10),(0,10,11),(1,5,9),(5,11,4),(11,10,2),(10,7,6),(7,1,8),(3,9,4),(3,4,2),(3,2,6),(3,6,8),(3,8,9),(4,9,5),(2,4,11),(6,2,10),(8,6,7),(9,8,1)]
    M_=Matrix.Rotation(seed*1.7,3,'X')@Matrix.Rotation(seed*2.3,3,'Z'); p=Vector(p); b=[m.add(p+M_@Vector(v).normalized()*r) for v in vs]
    for f in fs: m.face([b[i] for i in f],c,lambda q:q-p)
def _tail(m,c,base,pts,rs,n=3,spread=.02,ln=.05):
    tube(m,c,pts,rs,tip=False,flat=.75); e=Vector(pts[-1]); d=(e-Vector(pts[-2])).normalized()
    for i in range(n):
        a=(i-(n-1)/2)*spread; s=e-d*.02+Vector((a*.6,abs(a)*.4,0)); tube(m,c,[s,s+d*ln*.5+Vector((a*.5,0,0)),s+d*ln*(1.1-.25*(i%2))+Vector((a,.006,0))],[rs[-1]*.62,rs[-1]*.5,0],sides=4)

C0=Vector((0,CY,1.685)); AX,FR,BK,UP=.102,.112,.113,.116
def D(t,e): return Vector((sin(rad(t))*cos(rad(e)),-cos(rad(t))*cos(rad(e)),sin(rad(e))))
def dome(d,m=1,ax=None,fr=None,up=None,bk=None):
    d=d.normalized(); f=(fr or FR) if d.y<0 else (bk or BK); q=(abs(d.x/(ax or AX))**2.18+abs(d.y/f)**2.18+abs(d.z/(up or UP))**2.18)**(1/2.18); return C0+d*(m/q)
def elv(z,up=UP): return math.degrees(math.asin(min(.97,(z-C0.z)/up))) if z>C0.z else math.degrees(math.atan2(z-C0.z,.088))
def J(i,k=0): return (sin(i*12.9898+k*78.233)*43758.5453)%1*2-1
def clear(p,ears=True,gap=.005):
    """push a point outward (horizontally) so it clears heads and shirt"""
    q=p-Vector((0,CY,p.z)); r=q.length; t=math.degrees(math.atan2(q.x,-q.y)); B=BA if ears else BN; h=0
    if p.z<1.74: h=max(hitr(B,t+d,p.z+e_) for d in(-9,-4,0,4,9) for e_ in(-.012,0,.012)); h=h+gap if h else 0
    if p.z<1.53: h=max([h]+[x+.012 for x in(hitr(BT,t+d,p.z+e_,.24) for d in(-6,0,6) for e_ in(-.012,0)) if x])
    return Vector((0,CY,p.z))+q*(max(r,h)/r)
def solid(m,c,S,th=.013,innerfrom=0,taper=True):
    """S = strands (lists of points, same length). Closed sheet with thickness; all four edges are walled."""
    n,K=len(S),len(S[0]); O=[[m.add(p) for p in s] for s in S]; I=[]; m.o=getattr(m,'o',[])+[x for s in O for x in s]
    for i,s in enumerate(S):
        r=[]
        for k,p in enumerate(s):
            a=s[min(k+1,K-1)]-s[max(k-1,0)]; b=S[min(i+1,n-1)][k]-S[max(i-1,0)][k]; nn=a.cross(b)
            ref=p-Vector((0,CY,min(p.z,1.68)))
            nn=nn.normalized() if nn.length>1e-9 else ref.normalized()
            if nn.dot(ref)<0 and k<K*.75: nn=-nn
            elif k>=K*.75 and r: 
                if nn.dot(last)<0: nn=-nn
            last=nn; r.append(m.add(p-nn*th*(.35 if taper and k==K-1 else 1)))
        I.append(r)
    for i in range(n-1):
        for k in range(K-1):
            q=[O[i][k],O[i][k+1],O[i+1][k+1],O[i+1][k]]; mid=sum((m.v[I[a][b]] for a,b in((i,k),(i,k+1),(i+1,k+1),(i+1,k))),Vector())/4
            m.face(q,c,lambda ce,mid=mid:ce-mid)
            if k>=innerfrom:
                qo=sum((m.v[x] for x in q),Vector())/4; m.face([I[i][k],I[i+1][k],I[i+1][k+1],I[i][k+1]],c,lambda ce,qo=qo:ce-qo)
        x=(m.v[O[i][-1]]+m.v[O[i+1][-1]])/2-(m.v[O[i][-2]]+m.v[O[i+1][-2]])/2; m.face([O[i][-1],O[i+1][-1],I[i+1][-1],I[i][-1]],c,x)
    for i,j in((0,1),(n-1,n-2)):
        for k in range(K-1):
            x=(m.v[O[i][k]]+m.v[O[i][k+1]])/2-(m.v[O[j][k]]+m.v[O[j][k+1]])/2; m.face([O[i][k],O[i][k+1],I[i][k+1],I[i][k]],c,x)
def strand(S,tq,te,ze,ridge=True,lift=.35,Kd=4,Kf=4,prof=None,fall=None,ears=True,rv=.075,puff=.035,seed=0,ctl=None,zq=0,gap=.005,jit=1):
    """S = start direction on the part, over the dome to azimuth tq at ear-top height, then down to (te,ze)"""
    E=D(tq,zq); S=S.normalized(); Cn=ctl or ((S+E).normalized()+Vector((0,0,lift*max(0,1-abs(tq)/115)))+Vector((E.x,E.y,0))*.12).normalized(); out=[]
    for k in range(Kd+1):
        v=k/Kd; d=S*(1-v)**2+Cn*(2*v*(1-v))+E*v*v
        mu=1+puff*sin(min(1,v*1.6)*math.pi)-.02*(1-v)**4*(1 if puff else 0)
        if not ridge: mu-=rv*.8*v**1.3
        mu+=.010*J(seed,k)*jit*v; out.append(dome(d,mu))
    p0=out[-1]; z0=p0.z; r0=(p0-Vector((0,CY,p0.z))).length/(1 if ridge else 1-rv*.8)
    for k in range(1,Kf+1):
        u=k/Kf; t=tq+(te-tq)*u; rm,zf=fall(t,u) if fall else ((prof(t,u) if prof else 1),u)
        base=(abs(sin(rad(t))/AX)**2.18+abs(cos(rad(t))/(FR if cos(rad(t))>0 else BK))**2.18)**(-1/2.18)
        r=base*rm*(1 if ridge else 1-rv*(.8+.4*u))*(1+.012*J(seed,k+9)*jit); z=z0+(ze-z0)*zf
        out.append(clear(P(t,r,z),ears,gap))
    return out
def cover_ears(m,sides=(-1,1)):
    smp=[x for x in samples(False) if abs(x[0].x)>.0815 and (1 if x[0].x>0 else -1) in sides]; ok=set(m.o)
    for it in range(40):
        bad=poke(m.v,m.f,smp,.003)
        if not bad: break
        mv={}
        for f,d,e in bad:
            for i in m.f[f]:
                if i in ok and (i not in mv or e>mv[i][1]): mv[i]=(d,e)
        for i,(d,e) in mv.items(): m.v[i]=m.v[i]+d*min(e+.0005,.012)
def pline(s,x=0,a0=32,a1=125): 
    a=a0+(a1-a0)*s; return Vector((x*(1-.35*s),-cos(rad(a)),sin(rad(a))))
def side(m,c,sg,ths,hem,px=0,a0=32,a1=128,tuck=False,notch=.022,sweep=False,**kw):
    """one side of the head. ths = azimuths of the strands, ridge / valley alternating. tuck = hair goes behind the ear"""
    lo,hi=min(ths),max(ths); grp=[[]]
    for i,t in enumerate(ths):
        s=((t-lo)/(hi-lo))**.85; rg=i%2==0; z=hem(t)+(0 if rg else notch)+.005*J(i,5+sg)
        k=dict(kw); tq=t; k.setdefault('zq',0)
        if sweep and t<sweep: f=(t-lo)/(sweep-lo); tq=68+(sweep-68)*f; k['zq']=17-13*f; k['rv']=.02; k['jit']=0
        st=strand(pline(s,px,a0,a1),sg*tq,sg*(t+k.pop('drift',0)*(1-(t-lo)/(hi-lo))),z,ridge=rg,seed=i+(20 if sg>0 else 0),**k)
        grp[-1].append((t,st))
    G=grp[0]
    def pinch(X,w=.42):
        X=[(t,list(s)) for t,s in X]
        if len(X)>2:
            for e,o in((0,1),(-1,-2)): X[e][1][-1]=X[e][1][-1].lerp(X[o][1][-1],w); X[e][1][-2]=X[e][1][-2].lerp(X[o][1][-2],w*.4)
        elif len(X)==2: X[1][1][-1]=X[1][1][-1].lerp(X[0][1][-1],w)
        return X
    if tuck:
        A=[x for x in G if x[0]<=tuck[0]+.1]; B=[x for x in G if x[0]>=tuck[1]-.1]; Mi=[x for x in G if tuck[0]-.1<=x[0]<=tuck[1]+.1]; Kd=kw.get('Kd',4)
        if len(A)>1 and not sweep: solid(m,c,[x[1] for x in (pinch(A) if notch>.005 else A)],innerfrom=3)
        solid(m,c,[x[1] for x in B],innerfrom=3)
        solid(m,c,[x[1][:Kd+1] for x in (G if sweep else Mi) if x[0]<=tuck[1]+.1],innerfrom=3,taper=False)
    else: solid(m,c,[x[1] for x in G],innerfrom=3)
def bangs(m,c,ths,zend,a=78,px=0,rv=.03,notch=.014,sweep=0,fr=.119,slit=(),blunt=False,K=4,out=.0,ax=.1055):
    st=[]
    for i,t in enumerate(ths):
        rg=i%2==0; s=[]; S=Vector((px+.10*sin(rad(t)),-cos(rad(a)),sin(rad(a)))).normalized(); z=zend(t)+(0 if rg or blunt else notch)
        el=math.degrees(math.asin(min(.9,(z-C0.z)/UP))); E=D(t+sweep,el); Cn=(S+E).normalized()+Vector((0,-.30,.22)); Cn.normalize()
        for k in range(K+1):
            v=k/K; d=S*(1-v)**2+Cn*2*v*(1-v)+E*v*v; mu=1+.03*sin(v*math.pi)-(0 if rg else rv*min(1,v*2))+out*v**3+.006*J(i,k+3)
            p=dome(d,mu,fr=fr,ax=ax); s.append(clear(p,False,.007) if k>1 else p)
        st.append(s)
    cut=[0]+[j for j in slit]+[len(st)-1]
    for a_,b_ in zip(cut,cut[1:]):
        seg=[list(s) for s in st[a_:b_+1]]
        for e_,sg in((0,1),(-1,-1)):
            if (e_==0 and a_) or (e_==-1 and b_!=len(st)-1):
                o=seg[e_+sg] if len(seg)>1 else seg[e_]
                for k,w in((K-1,.04),(K,.16)): seg[e_][k]=seg[e_][k].lerp(o[k],w)
        solid(m,c,seg,innerfrom=1,taper=not blunt)
def scalp(m,c,line,step=20,K=3):
    """close-fitting cap under the locks: no skin shows between them"""
    ts=[i*step for i in range(-180//step,180//step)]; ap=m.add((0,CY,1.785)); O={}; b=len(m.v)
    for i,t in enumerate(ts):
        zl=line(t); e=math.degrees(math.asin(min(.98,(zl-1.66)/.128))) if zl>1.66 else math.degrees(math.atan2(zl-1.66,.090))
        for k in range(1,K+1):
            el=90+(e-90)*k/K; d=D(t,el); r=.0
            h=None; c_=Vector((0,CY,1.66)); hh=BN.ray_cast(c_+d*.3,-d,.3)[0]; r=min(.118,(hh-c_).length+.0045) if hh else .06; O[i,k]=m.add(c_+d*r)
    fs=[]
    for i in range(len(ts)):
        j=(i+1)%len(ts); fs.append([ap,O[i,1],O[j,1]])
        for k in range(1,K): fs.append([O[i,k],O[i,k+1],O[j,k+1],O[j,k]])
    for f in fs: m.face(f,c,lambda q:q-Vector((0,CY,1.66)))
    fit(m,list(O.values())+[ap],True); m.sc=set(O.values())|{ap}
def lock(m,c,pts,w,fl=.5,sides=5,up=None):
    """chunky tapered lock along a smooth curve through pts"""
    pts=[Vector(p) for p in pts]; n=(len(pts)-1)*2+1; cu=[]
    for i in range(n):
        x=i/2; j=min(int(x),len(pts)-2); u=x-j; g=lambda a:pts[max(0,min(len(pts)-1,a))]
        a,b_,c_,d=g(j-1),g(j),g(j+1),g(j+2); cu.append(.5*((2*b_)+(c_-a)*u+(2*a-5*b_+4*c_-d)*u*u+(3*b_-a-3*c_+d)*u**3))
    tube(m,c,cu,[lerpt(w,i/(n-1)) for i in range(n)],sides=sides,flat=fl)
def swept(m,c,line,tie,ts,K=5,rv=.05,puff=.05,ax=.088,fr=.106,up=.106,bk=.103,closed=True,lift=.15,sg=1):
    """hair pulled from the hairline to a tie point"""
    st=[]
    for i,t in enumerate(ts):
        z=line(t); el=elv(z,up); S=D(t,el); E=tie.normalized(); Cn=((S+E).normalized()+Vector((S.x*.3,S.y*.3,lift))).normalized(); s=[]
        for k in range(K+1):
            v=k/K; d=S*(1-v)**2+Cn*2*v*(1-v)+E*v*v; mu=1+puff*sin(v*math.pi)-(0 if i%2==0 else rv*sin(v*math.pi)); p=dome(d,mu,ax=ax,fr=fr,up=up,bk=bk)
            hh=BN.ray_cast(p+(p-C0).normalized()*.2,-(p-C0).normalized(),.35)[0]
            if hh and (hh-C0).length+.011>(p-C0).length: p=C0+(p-C0).normalized()*((hh-C0).length+.011)
            if k==K: p=dome(E,.99,ax=ax,fr=fr,up=up,bk=bk)+(p-dome(E,1,ax=ax,fr=fr,up=up,bk=bk))
            s.append(p)
        st.append(s)
    for i in range(len(st)): st[i][-1]=st[i][-1].lerp(st[i][-2],.10)
    if closed: st.append(st[0])
    solid(m,c,st,th=.010,innerfrom=99,taper=False)
S={}
def style(n): return lambda f:S.setdefault(n,f)
full=[48,62,76,90,104,118,132,146,160,172,180]
hairline=lambda t:lerpt({0:1.742,30:1.735,55:1.705,75:1.70,95:1.70,112:1.65,140:1.60,180:1.59},abs(t))
low=lambda z:(lambda t:z)
EAR=(76,104)
# ---- version 4: every loose hairdo is ONE thick sheet of hair (bangs, crown, sides and back share the same surface) ----
def clear2(p,ears,gap,tg=.016):
    q=p-Vector((0,CY,p.z)); r=q.length; t=math.degrees(math.atan2(q.x,-q.y)); B=BA if ears else BN; h=0
    if p.z<1.76: h=max(hitr(B,t+d,p.z+e_) for d in(-8,0,8) for e_ in(-.010,0,.010)); h=h+gap if h else 0
    if p.z<1.53: h=max([h]+[x+tg for x in(hitr(BT,t+d,p.z+e_,.24) for d in(-8,0,8) for e_ in(-.015,0,.01)) if x])
    return Vector((0,CY,p.z))+q*(max(r,h)/r)
def tabf(F): return lambda t,u:(lerpt({k:v[0] for k,v in F.items()},u),lerpt({k:v[1] for k,v in F.items()},u))
def shell(m,c,ts,start,zb,hem,fall,gone=lambda t,k:False,V=(0,.3,.58,.82,1),U=(.34,.67,1),slit={},th=.015,ax=.106,fr=.114,bk=.116,up=.118,puff=.03,rd=.018,lift=.35,closed=True,drift=lambda t:0,ears=lambda t:False,jit=.004,innerfrom=2,gap=None,fg=None,taper=.45):
    """ts = azimuths going round the head once. start(t) = direction where that column leaves the parting. zb(t) = height of the bangs / ear line.
    hem(t) = height of the lower end. gone(t_mid,k) = no hair in that piece (k = row below the bangs line, 0 first).
    slit = {t:(row,half width,lift)} = V notch in the bangs hem."""
    gap=gap or (lambda T:.013); fg=fg or th*.5; G=[]
    for i,t in enumerate(ts):
        T=(t+180)%360-180; S=start(T).normalized(); z=zb(T); f=lambda d:d
        E=D(T,math.degrees(math.atan2(z-C0.z,.108))); Cn=((S+E).normalized()+Vector((0,0,lift*max(0,1-abs(T)/130)))+Vector((E.x,E.y,0))*.14).normalized(); s=[]; vy=rd if i%2 else 0
        for k,v in enumerate(V):
            d=S*(1-v)**2+Cn*2*v*(1-v)+E*v*v; p=dome(d,1+puff*sin(min(1,v*1.5)*math.pi)*(1 if v<.67 else 1)-vy*min(1,v*1.6)+jit*J(i,k)*(0<k),ax=ax,fr=fr,up=up,bk=bk)
            if v==1: p.z=z
            if v>.5: p=clear2(p,ears(T) and v==1,gap(T))
            s.append(p)
        rr=lambda p:(p-Vector((0,CY,p.z))).length
        p0=s[-1]; r0=rr(p0); h=hem(T)
        for k_,w_ in((-2,.985),(-3,.90)):          # the last part of the bangs hangs straight down, no brim
            q=s[k_]
            if rr(q)<r0*w_: q.xy=((Vector((0,CY,q.z))+(q-Vector((0,CY,q.z)))*(r0*w_/rr(q)))).xy
        for tr in range(40):                       # hair ends above the shoulder instead of being pushed out over it
            F_=[]; push=0
            for k,u in enumerate(U):
                rm,zf=fall(T,u); q=P(T+drift(T)*u,r0*rm*(1+jit*J(i,k+9)),z+(h-z)*zf); q2=clear2(q,ears(T),fg,.012); push=max(push,rr(clear2(q,False,0,.012))-rr(q)); F_.append(q2)
            if push<.018 or h>1.62: break
            h+=.006
        s+=F_
        G.append(s)
    ids={}
    def vid(p):
        k=tuple(round(x,5) for x in p)
        if k not in ids: ids[k]=m.add(p)
        return ids[k]
    n=len(ts); K0=len(V)-1; Q=[]; near={}
    for i in range(n if closed else n-1):
        j=(i+1)%n; a=ts[i]; b=ts[j]+(360 if ts[j]<a else 0); tm=((a+b)/2+180)%360-180
        for k in range(K0+len(U)):
            if k>=K0 and gone(tm,k-K0): continue
            q=[G[i][k],G[i][k+1],G[j][k+1],G[j][k]]
            for col,side_,o in((i,1,j),(j,-1,i)):
                T=(ts[col]+180)%360-180
                if T in slit:
                    row,w,l=slit[T][:3]; l=slit[T][3] if side_==-1 and len(slit[T])>3 else l
                    if k+1==row:
                        x=1 if side_==1 else 2; d=(G[o][k+1]-G[col][k+1]).normalized(); q[x]=q[x]+d*w+Vector((0,0,l))
            v=[vid(p) for p in q]; v=[x for a_,x in enumerate(v) if x!=v[a_-1]]
            if len(v)>2: Q.append((v,k))
    N={}
    for v,k in Q:
        nn=Vector()
        for a in range(len(v)): nn+=m.v[v[a]].cross(m.v[v[(a+1)%len(v)]])
        for x in v: N[x]=N.get(x,Vector())+nn.normalized()
    hemv={ids[tuple(round(x,5) for x in g[-1])] for g in G if tuple(round(x,5) for x in g[-1]) in ids}
    I={x:m.add(m.v[x]-nn.normalized()*th*(taper if x in hemv else 1)) for x,nn in N.items()}; E_={}
    for v,k in Q:
        for a in range(len(v)): e=(v[a],v[(a+1)%len(v)]); E_[e]=k
        m.face(v,c)
        if k>=innerfrom: m.face([I[x] for x in v[::-1]],c)
    for (a,b),k in E_.items():
        if (b,a) not in E_: m.face([b,a,I[a],I[b]],c)
    m.o=getattr(m,'o',[])+list(N)
def flicks(m,c,L):
    b=BVHTree.FromPolygons(m.v,m.f)
    for t,z,w,l,o in L:
        f=lambda a,z_,e:P(a,hitr(b,a,z_)+e,z_)
        A=m.add(f(t,z+l*.55,-.003)); B=m.add(f(t-w,z,-.003)); C=m.add(f(t+w,z,-.003)); M_=m.add(f(t,z,.010)); T=m.add(f(t+w*.4,z,o)+Vector((0,0,-l*.6)))
        ce=(m.v[A]+m.v[B]+m.v[C]+m.v[T])/4-(P(t,.01,0)-P(t,0,0))
        for q in((A,B,M_),(A,M_,C),(B,T,M_),(M_,T,C),(B,C,T)): m.face(list(q),c,lambda x,ce=ce:x-ce)
def ring(front,sidet): return front+[t for t in sidet]+[180]+[360-t for t in sidet[::-1]]
def crown(px=0,a0=66,a1=118,f=58,fx=.0):
    """front columns fan out from one point, the rest leave a short parting that runs to the back"""
    def g(t):
        s=max(0,(abs(t)-f)/(180-f))**.9; a=a0+(a1-a0)*s; return Vector((px*(1-.6*s),-cos(rad(a)),sin(rad(a))))
    return g
def ball(m,c,p,r,seed,L):
    import bmesh
    b=bmesh.new(); bmesh.ops.create_icosphere(b,subdivisions=2,radius=1); M_=Matrix.Rotation(seed*1.7,3,'X')@Matrix.Rotation(seed*2.3,3,'Z'); p=Vector(p); vs=[p+(M_@v.co)*r*(1+.05*J(seed,v.index)) for v in b.verts]; fs=[[v.index for v in f.verts] for f in b.faces]; b.free(); L.append((p,r,vs,fs))
def balls(m,c,L,core):
    """add the curls without the faces nobody can see"""
    for i,(p,r,vs,fs) in enumerate(L):
        hid=[core(v) or any(j!=i and (v-q).length<R*.93 for j,(q,R,_,_) in enumerate(L)) for v in vs]; mp={}
        for f in fs:
            if all(hid[x] for x in f): continue
            for x in f:
                if x not in mp: mp[x]=m.add(vs[x])
            m.face([mp[x] for x in f],c,lambda q,p=p:q-p)
def scroll(m,c,t,z,r,R0,w,sg=1,turns=1.3,lead=(),n=12,start=90,tilt=.0):
    """fat strand that comes down from the crown and winds up in a flat swirl"""
    o=P(t,r,z); N_=(o-Vector((0,CY,z-.02))).normalized(); X=Vector((0,0,1)).cross(N_).normalized(); Y=N_.cross(X); pts=[Vector(p) for p in lead]
    for i in range(n+1):
        u=i/n; a=rad(start)+sg*turns*2*math.pi*u; q=R0*(1-.45*u); pts.append(o+X*q*cos(a)+Y*q*sin(a)+N_*.010*u)
    L=len(lead); tube(m,c,pts,[w*(.75+.25*i/max(1,L)) for i in range(L)]+[w*(1-.45*i/n) for i in range(n+1)],sides=6,tip=False)
SD=[58,74,90,106,122,138,152,166]
def tucked(lo=74,hi=106,sides=(-1,1)): return lambda t,k:(1 if t>0 else -1) in sides and lo<abs(t)<hi
def nofront(a): return lambda t,k:abs(t)<a
def both(*g): return lambda t,k:any(x(t,k) for x in g)
THIN=lambda s=(-1,1):(lambda T:.007 if (1 if T>0 else -1) in s and 66<abs(T)<112 else .013)
@style('StackedBob-DkBrown')
def _(m):
    c='brown'; ts=[44]+SD+[180]+[360-t for t in SD[::-1]]+[316]
    pf=lambda t,u:(1+.06*sin(u*2.8)-.30*u*u*max(0,(abs(t)-95)/85)-(.10*u if 100<t<125 else 0),u)
    hem=lambda t:lerpt({-180:1.605,-152:1.590,-122:1.566,-90:1.548,-58:1.520,-44:1.482,106:1.500,122:1.553,138:1.580,166:1.600,180:1.605},t)
    shell(m,c,ts,crown(px=.22,a0=34,a1=122,f=44),lambda t:lerpt({44:1.712,58:1.700,74:1.692,106:1.690,138:1.695},t) if t>0 else 1.695,hem,pf,gone=both(nofront(44),tucked(40,106,(1,))),closed=False,ears=lambda t:-115<t<-60,ax=.108,gap=THIN((1,)),drift=lambda t:-14 if t==106 else -5 if t==122 else 0)
    solid(m,c,[[clear(P(t,.080,1.64),False),clear(P(t,.070,1.605),False),clear(P(t,.060,1.578+(.012 if i%2 else 0)),False,.004)] for i,t in enumerate(range(125,240,10))],th=.006)
@style('ShortBobFringe-Brown')
def _(m):
    c='dkbrown'; F=[-58,-44,-31,-19,-7,6,19,32,45]; pf=lambda t,u:(1+(.03 if abs(t)<80 else .10)*sin(u*2.5)-.06*u*u,u)
    zf=lambda t:lerpt({-58:1.694,-44:1.697,-31:1.699,-7:1.703,19:1.702,45:1.697,58:1.693},t) if abs(t)<=58 else 1.695
    hem=lambda t:{58:1.590,74:1.553,90:1.56,106:1.560,122:1.548,138:1.566,152:1.550,166:1.566}.get(int(abs(t)),1.552)
    shell(m,c,ring(F,SD),crown(px=-.06),zf,hem,pf,gone=both(nofront(58),tucked()),slit={-31:(4,.004,-.004,.016),-7:(4,.0055,-.004,.022),19:(4,.0045,-.004,.018)},th=.017,gap=THIN(),rd=.012)
@style('BettieWaves-Black')
def _(m):
    c='black'; F=[-60,-45,-30,-15,0,15,30,45]; sd=[60]+SD[1:]
    fa=lambda t,u:(1.02+.13*u+.085*sin(u*13.2-.6),u)
    shell(m,c,ring(F,sd),crown(f=60),lambda t:1.702 if abs(t)<=60 else 1.698,lambda t:1.482+(.014 if int(abs(t))in(74,106,138,166) else 0),fa,gone=nofront(60),U=[i/8 for i in range(1,9)],slit={15:(4,.0045,0)},th=.018,ax=.110,ears=lambda t:60<abs(t)<115,rd=.012,jit=.002)
@style('BluntBangsLong-Black')
def _(m):
    c='black'; F=[-60,-46,-32,-16,0,16,32,46]; sd=[60]+SD[1:]
    hem=lambda t:lerpt({60:1.486,74:1.488,106:1.510,122:1.500,138:1.480,152:1.445,180:1.415},abs(t))
    shell(m,c,ring(F,sd),crown(f=60),lambda t:1.702,hem,lambda t,u:(1+.03*sin(u*3),u),gone=both(nofront(60),tucked()),U=(.25,.5,.75,1),slit={-16:(4,.0075,0),16:(4,.0075,0)},th=.019,rd=.008,jit=.002,gap=THIN())
@style('CenterPart-Blonde')
def _(m):
    c='blonde'; ts=[42]+SD+[180]+[360-t for t in SD[::-1]]+[318]
    pf=lambda t,u:(1+.03*sin(u*3)+.20*max(0,u-.3)-.32*max(0,u-.75),u)
    shell(m,c,ts,crown(a0=36,a1=122,f=42),lambda t:1.695,lambda t:{42:1.560,58:1.515,74:1.535,106:1.530,138:1.525,166:1.522}.get(int(abs(t)),1.502),pf,gone=nofront(42),closed=False,U=(.25,.5,.75,1),ears=lambda t:60<abs(t)<115,ax=.110,rd=.028,puff=.05,lift=.5)
def tie_back(m,c,tie,p,q): tube(m,'band' if c!='black' else 'red',[p,q],[.022,.022],sides=6,tip=False)
def ptail(m,c,o,sg=0,L=1.0,back=1):
    o=Vector(o)
    if not sg: 
        W=lambda x,y,z:o+Vector((x,y,z))
        L_=[((0,0,0),(0,.034,.022),(0,.066,-.002),(.004,.078,-.075),(.010,.066,-.150),(.004,.080,-.232)),((-.004,0,0),(-.022,.026,.018),(-.034,.052,-.006),(-.036,.060,-.080),(-.028,.052,-.150),(-.042,.058,-.205)),((.004,0,0),(.022,.026,.018),(.034,.050,-.008),(.038,.058,-.078),(.034,.050,-.140),(.050,.062,-.188)),((0,-.002,0),(0,.020,.010),(0,.036,-.020),(0,.038,-.085),(.012,.034,-.150),(.020,.030,-.215))]
        ws=(.042,.036,.036,.034)
    else:
        W=lambda x,y,z:o+Vector((sg*x,y,z))
        L_=[((0,0,0),(.026,0,.018),(.052,0,-.002),(.062,.002,-.070),(.054,.004,-.135),(.066,.006,-.205)),((0,-.004,0),(.020,-.022,.014),(.038,-.034,-.008),(.044,-.036,-.070),(.038,-.030,-.125),(.050,-.040,-.172)),((0,.004,0),(.020,.022,.014),(.038,.034,-.008),(.044,.036,-.075),(.036,.032,-.135),(.044,.044,-.190))]
        ws=(.036,.030,.030)
    for pts,w in zip(L_,ws): lock(m,c,[W(*p) for p in pts],{0:w*.5,.2:w*.9,.45:w,.75:w*.85,.9:w*.5,1:0},fl=.72)
upline=lambda t:lerpt({0:1.745,20:1.741,40:1.722,58:1.698,72:1.672,80:1.700,96:1.704,110:1.655,130:1.612,180:1.598},abs(t))
@style('HighPonytail-Chestnut')
def _(m):
    c='chestnut'; scalp(m,c,lambda t:upline(t)+.004); T=D(180,48); ts=[-168,-150,-132,-114,-96,-80,-66,-50,-34,-17,0,17,34,50,66,80,96,114,132,150,168,180]
    swept(m,c,upline,T,ts); p=dome(T,.88,up=.106,bk=.103); d=(T+Vector((0,.1,.2))).normalized(); tie_back(m,c,T,p,p+d*.034); ptail(m,c,p+d*.027)
@style('Pigtails-DkBrown')
def _(m):
    c='brown'; scalp(m,c,lambda t:upline(t)+.004)
    for sg in(-1,1):
        T=D(sg*100,38); up_=[(sg*t) for t in(20,40,58,72,86,100,114,130,148,164,180)]
        # front to back round the hairline, then back along the centre part
        st=[]
        def dirz(t,z): return D(t,elv(z,.106))
        starts=[D(0,34)]+[dirz(t,upline(t)) for t in up_]+[D(180,-15),D(180,15),D(180,50),D(0,88),D(0,60),D(0,34)]
        for i,A in enumerate(starts):
            s=[]
            for k in range(5):
                v=k/4; Cn=((A+T).normalized()*1.0+(A+T).normalized()*.1).normalized(); q=A*(1-v)**2+Cn*2*v*(1-v)+T*v*v
                mu=1+.045*sin(v*math.pi)-(0 if i%2==0 else .045*sin(v*math.pi))-(.012 if i>=len(starts)-6 and k==0 else 0); p=dome(q,mu,ax=.090,fr=.106,up=.106,bk=.103)
                dd=(p-C0).normalized(); hh=BN.ray_cast(p+dd*.2,-dd,.35)[0]
                if hh and (hh-C0).length+.011>(p-C0).length: p=C0+dd*((hh-C0).length+.011)
                s.append(p)
            s[-1]=s[-1].lerp(s[-2],.10); st.append(s)
        solid(m,c,st,th=.010,innerfrom=99,taper=False)
        p=dome(T,.88,ax=.090,up=.106); d=(T+Vector((0,0,.15))).normalized(); tie_back(m,c,T,p,p+d*.034); ptail(m,c,p+d*.027,sg)

@style('FlipLob-DkBrown')
def _(m):
    c='brown'; F=[-58,-42,-26,-14,0,16,32,45]
    zf=lambda t:lerpt({-58:1.692,-42:1.706,-26:1.713,-14:1.722,0:1.724,16:1.718,32:1.709,45:1.703,58:1.698},t) if abs(t)<=58 else 1.693
    A=tabf({0:(1,0),.25:(.98,.36),.5:(.95,.70),.65:(.98,.88),.8:(1.10,1.0),.92:(1.27,.98),1:(1.42,.80)}); B=tabf({0:(1,0),.25:(.98,.36),.5:(.95,.70),.65:(.98,.88),.8:(1.09,1.0),.92:(1.20,1.0),1:(1.27,.93)})
    fa=lambda t,u:(A if int(abs(t))in(74,106,138,166,180) else B)(t,u)
    shell(m,c,ring(F,SD),crown(px=-.24,a0=58),zf,lambda t:1.528,fa,gone=both(nofront(58),tucked(50,106,(1,)),tucked(74,106,(-1,))),U=(.25,.5,.65,.8,.92,1),slit={-26:(4,.0075,-.006,.014)},th=.018,rd=.008,jit=.002,gap=THIN())
@style('AsymBob-Brown')
def _(m):
    c='dkbrown'; ts=[44]+SD+[180]+[360-t for t in SD[::-1]]+[316]
    pf=lambda t,u:(1+.07*sin(u*2.8)-.20*u*u*max(0,(abs(t)-100)/80)-(.08*u if 100<t<125 else 0),u)
    hem=lambda t:lerpt({-180:1.585,-138:1.562,-106:1.545,-74:1.520,-58:1.500,-44:1.462,106:1.512,122:1.548,152:1.572,180:1.585},t)
    shell(m,c,ts,crown(px=.16,a0=34,a1=122,f=44),lambda t:lerpt({44:1.712,58:1.700,74:1.692,106:1.690,138:1.695},t) if t>0 else 1.695,hem,pf,gone=both(nofront(44),tucked(40,106,(1,))),closed=False,ears=lambda t:-115<t<-60,ax=.108,rd=.022,gap=THIN((1,)),drift=lambda t:-14 if t==106 else -5 if t==122 else 0)
@style('Shag-Black')
def _(m):
    c='black'; F=[-60,-50,-40,-30,-20,-10,0,10,20,30,40,50]; sd=[60]+SD[1:]
    pf=lambda t,u:(1+.04*sin(u*3)+(.14 if int(abs(t))in(122,152,180,74) else .04)*u*u,u)
    hem=lambda t:{60:1.610,74:1.560,106:1.545,122:1.500,138:1.545,152:1.497,166:1.540}.get(int(abs(t)),1.495)
    shell(m,c,ring(F,sd),crown(f=60),lambda t:(1.690 if int(t/10)%2 else 1.698) if abs(t)<60 else 1.695,hem,pf,gone=both(nofront(60),tucked()),slit={-40:(4,.006,.002,.018),-20:(4,.007,.010,.020),0:(4,.006,.002,.022),20:(4,.007,.012,.018),40:(4,.006,.002,.016)},th=.017,rd=.016,gap=THIN())
    flicks(m,c,[(sg*t,z,w,l,o) for sg in(-1,1) for t,z,w,l,o in((67,1.672,5,.055,.022),(120,1.668,8,.070,.034),(130,1.690,9,.065,.030),(146,1.640,9,.070,.034),(164,1.675,9,.065,.030),(122,1.600,8,.060,.028),(174,1.600,8,.060,.028))])
@style('PoodleCurls-Gold')
def _(m):
    c='gold'; F=[-54,-36,-18,0,18,36]; sd=[54,72,90,108,126,144,162]
    shell(m,c,ring(F,sd),crown(px=.05,a0=70),lambda t:lerpt({0:1.750,36:1.738,54:1.715,90:1.690,180:1.680},abs(t)),lambda t:1.60,lambda t,u:(.92,u),gone=nofront(54),U=(1,),th=.018,puff=.03,rd=.024,ears=lambda t:60<abs(t)<115,ax=.108,up=.122,jit=.006)
    L=[];n=50; core=lambda v:(v-Vector((0,CY,v.z))).length<.092 and 1.57<v.z<1.75
    n=0
    for z,r,ts,rr in((1.718,.110,(62,88,114,140,166,-168,-142,-116,-90,-64),.036),(1.668,.118,(-72,-97,-122,-147,-172,163,138,113,88,68),.036),(1.618,.114,(-68,-94,-120,-147,-174,158,132,106,80),.036),(1.575,.096,(-76,-108,-142,-176,150,116,82),.033)):
        for t in ts: n+=1; ball(m,c,P(t+4*J(n),r+.004*J(n,2),z+.006*J(n,1)),rr*(1+.10*J(n,3)),n,L)
    for t,z in((34,1.735),(-44,1.728),(-11,1.742)): n+=1; ball(m,c,P(t,.103,z),.021,n,L)
    balls(m,c,L,core)
    for t,z,R0,w,sg,st in((34,1.735,.027,.0150,-1,100),(-44,1.728,.025,.0145,1,80),(-11,1.742,.024,.0140,1,80)):
        a=t+(16 if sg>0 else -16); scroll(m,c,t,z,.116,R0,w,sg=sg,start=st,turns=.86,n=9,lead=[P(a,.086,1.778)])
@style('Pageboy-Chestnut')
def _(m):
    c='chestnut'; ts=[46]+SD+[180]+[360-t for t in SD[::-1]]+[314]
    pts=[(1,0),(1.03,.20),(1.11,.40),(1.22,.57)]+[(1.12+.21*cos(rad(a)),.77-.23*sin(rad(a))) for a in(10,-35,-80,-125,-170,-215,-260)]; fa=tabf({i/10:p for i,p in enumerate(pts)})
    shell(m,c,ts,crown(px=-.20,a0=36,a1=122,f=46),lambda t:1.695,lambda t:1.535,fa,gone=nofront(46),closed=False,U=[i/10 for i in range(1,11)],ears=lambda t:60<abs(t)<115,th=.012,ax=.108,rd=.010,jit=.002,puff=.045,fg=.003,taper=1,drift=lambda t:{46:13,58:7,74:2}.get(int(abs(t)),0)*(1 if t>0 else -1))
def cover_skull(m):
    smp=[x for x in samples(True)]; 
    for it in range(25):
        bad=poke(m.v,m.f,smp,.002)
        if not bad: break
        mv={}
        for f,d,e in bad:
            for i in m.f[f]:
                if i not in mv or e>mv[i][1]: mv[i]=(d,e)
        for i,(d,e) in mv.items(): m.v[i]=m.v[i]+d*min(e+.0005,.006)
def tuck_scalp(m):
    """keep the under-cap on the skull and lift the locks clear of it, so it never shows through them"""
    sc=getattr(m,"sc",set())
    if not sc: return
    C=Vector((0,CY,1.66)); fs=[f for f in m.f if not(set(f)&sc)]; sf=[f for f in m.f if set(f)<=sc]
    for i in sc:
        d=(m.v[i]-C).normalized(); hh=BN.ray_cast(C+d*.3,-d,.3)[0]
        if hh: m.v[i]=C+d*min((m.v[i]-C).length,(hh-C).length+.003)
    fit(m,list(sc),True)
    smp=[]
    for f in sf:
        v=[m.v[i] for i in f]; n=len(v); ce=sum(v,Vector())/n
        for q in [ce]+v+[(v[a]+v[a-1])/2 for a in range(n)]+[(a+ce)/2 for a in v]: smp.append((q.copy(),C))
    for it in range(30):
        bad=poke(m.v,fs,smp,.0015)
        if not bad: break
        mv={}
        for f,d,e in bad:
            for i in fs[f]:
                if i not in mv or e>mv[i][1]: mv[i]=(d,e)
        for i,(d,e) in mv.items(): m.v[i]=m.v[i]+d*min(e+.0005,.006)
def roll(m,c,cs,rs,sides=8):
    """rolled-under hem: a tube along cs with a hollow curl at both ends"""
    n=len(cs); R=[]
    for i,p in enumerate(cs):
        d=(cs[min(i+1,n-1)]-cs[max(i-1,0)]).normalized(); x=Vector((0,0,1)); y=d.cross(x).normalized()
        R.append([m.add(p+x*rs[i]*cos(2*math.pi*a/sides)+y*rs[i]*sin(2*math.pi*a/sides)) for a in range(sides)])
    for i in range(n-1):
        ce=(cs[i]+cs[i+1])/2
        for a in range(sides): b_=(a+1)%sides; m.face([R[i][a],R[i][b_],R[i+1][b_],R[i+1][a]],c,lambda q,ce=ce:q-ce)
    for e,o in((0,1),(n-1,n-2)):
        out=(cs[e]-cs[o]).normalized(); I=[m.add(cs[e]+(m.v[j]-cs[e])*.55) for j in R[e]]; K=[m.add(cs[e]-out*.022+(m.v[j]-cs[e])*.45) for j in R[e]]; mid=m.add(cs[e]-out*.026)
        for a in range(sides):
            b_=(a+1)%sides; m.face([R[e][a],R[e][b_],I[b_],I[a]],c,out); m.face([I[a],I[b_],K[b_],K[a]],c,lambda q:cs[e]-q); m.face([K[a],K[b_],mid],c,out)
def spiral(m,c,t,z,r,R0,w,turns=1.4,sg=1,start=90,n=9):
    """flat pin curl lying on the head"""
    o=P(t,r,z); N=(o-Vector((0,CY,z-.03))).normalized(); X=Vector((0,0,1)).cross(N).normalized(); Y=N.cross(X); pts=[]
    for i in range(n+1):
        u=i/n; a=rad(start)+sg*turns*2*math.pi*u; q=R0*(1-.80*u); pts.append(o+X*q*cos(a)+Y*q*sin(a)+N*.012*u)
    tube(m,c,pts,[w*(1-.35*i/n) for i in range(n+1)],sides=5,tip=False)
def addhair(names=None):
    setup(); arm=bpy.data.objects['DeformationSystem']; mat=bpy.data.materials['AA_PP']; uvn=bpy.data.objects['Female_Head_Body'].data.uv_layers.active.name; o=[]
    for n,f in S.items():
        if names and n not in names: continue
        m=HB(); f(m); tuck_scalp(m); cover_skull(m); nm='Female_Hair_'+n; assert nm not in bpy.data.objects; ob=m.make(nm,arm.users_collection[0],mat,uvn,arm); o.append(ob)
        me=ob.data; assert not me.validate(verbose=False)
        print('##',nm,'verts',len(me.vertices),'tris',sum(len(p.vertices)-2 for p in me.polygons),'z',round(min(v.co.z for v in me.vertices),3),round(max(v.co.z for v in me.vertices),3))
    return o

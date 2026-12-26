"""Cold gear for the Avatar 2.0 bodies, built from measured cross-sections of the real body meshes.
Everything is a new mesh skinned to DeformationSystem, coloured from the shared palette atlas (AA_PP)."""
import bpy, math, random
from mathutils import Vector
from mathutils.bvhtree import BVHTree

PAL=dict(navy=(0,5),blue=(1,5),denim=(2,5),orange=(3,3),rust=(2,3),lime=(6,4),silver=(4,2),lsilver=(5,2),gray=(2,2),mgray=(3,2),
 dgray=(1,2),black=(0,2),dkbrown=(0,1),brown=(1,1),leather=(2,1),tan=(3,1),khaki=(4,1),yellow=(5,3),amber=(4,3),ink=(7,7))
def sp(v,e): return math.copysign(abs(v)**e,v)
def lerp(a,b,t): return a+(b-a)*t
def table(tb,x):
    if x<=tb[0][0]: return tb[0][1:]
    for a,b in zip(tb,tb[1:]):
        if x<=b[0]:
            t=(x-a[0])/(b[0]-a[0]); return tuple(lerp(p,q,t) for p,q in zip(a[1:],b[1:]))
    return tb[-1][1:]

class Body:
    def __init__(s,g):
        s.g=g; s.P='Female_' if g=='F' else 'Male_'
        s.legs='Legs_Reg' if g=='F' else 'Legs_Body'; s.head='Head_2.0-LowPoly' if g=='F' else 'Head_Body'
        s.arm=bpy.data.objects['DeformationSystem']; s.mat=bpy.data.materials['AA_PP']
        vs=[];fs=[];s.w=[]
        for n in ('Torso_Body',s.legs,'Hands_Body','Feet_Body'):
            o=bpy.data.objects[s.P+n]; k=len(vs); names={x.index:x.name for x in o.vertex_groups}
            vs+=[v.co.copy() for v in o.data.vertices]
            s.w+=[{names[x.group]:x.weight for x in v.groups if x.weight>0} for v in o.data.vertices]
            o.data.calc_loop_triangles(); fs+=[tuple(k+i for i in t.vertices) for t in o.data.loop_triangles]
        s.vs,s.fs=vs,fs; s.bvh=BVHTree.FromPolygons(vs,fs)
        h=bpy.data.objects[s.P+s.head].data; h.calc_loop_triangles()
        hs=[h]
        if g=='F':   # the women in the game have several heads: headgear has to go over all of them
            import os
            M=os.path.join(os.path.dirname(os.path.abspath(__file__)),*['..']*3,'Assets','_Project','__Avatar_System2.0','Female','Regular_Body_Type','1. Blender','Female_Body_Reg-White.blend')
            with bpy.data.libraries.load(os.path.normpath(M)) as (src,dst): dst.objects=[n for n in ('Female_Head_Body','Female_Head_Hot','Female_Head_Vanilla') if n in src.objects]
            hs+=[o.data for o in dst.objects]
        hv=[];hf=[]
        for m in hs: m.calc_loop_triangles(); k=len(hv); hv+=[v.co.copy() for v in m.vertices]; hf+=[tuple(k+i for i in t.vertices) for t in m.loop_triangles]
        s.hbvh=BVHTree.FromPolygons(hv,hf)
        T=[];
        for i in range(36):
            z=.80+.02*i; p=s.sec(('Torso_Body',s.legs),2,z,lambda p:abs(p.x)<.17)
            if p: T.append((z,max(q.x for q in p),-min(q.y for q in p),max(q.y for q in p)))
        s.T=[t for t in T if t[0]<=1.485]
        s.D=[]
        for t in s.T:
            n=[u for u in s.T if abs(u[0]-t[0])<=.10 and u[0]<=1.37] or [t]
            s.D.append((t[0],)+tuple(max(max(u[i] for u in n),0) if t[0]<1.40 else t[i] for i in (1,2,3)))
        s.L=[]
        for i in range(38):
            z=.10+.02*i; p=s.sec((s.legs,'Feet_Body'),2,z,lambda p:p.x>0)
            if p and z<.80: s.L.append((z,min(q.x for q in p),max(q.x for q in p),min(q.y for q in p),max(q.y for q in p)))
        s.A=[]
        for i in range(37):
            x=.20+.02*i
            if x>.93: break
            p=s.sec(('Torso_Body','Hands_Body'),0,x)
            if p: s.A.append((x,min(q.y for q in p),max(q.y for q in p),min(q.z for q in p),max(q.z for q in p)))
    def sec(s,names,ax,v,flt=lambda p:True):
        pts=[]
        for n in names:
            me=bpy.data.objects[s.P+n].data
            for e in me.edges:
                a,b=[me.vertices[i].co for i in e.vertices]
                if (a[ax]-v)*(b[ax]-v)<=0 and a[ax]!=b[ax]:
                    p=a.lerp(b,(v-a[ax])/(b[ax]-a[ax]))
                    if flt(p): pts.append(p)
        return pts
    def prof(s,z,th,dr=0.):
        a=table(s.T,z); d=table(s.D,z); return [lerp(p,q,dr)+th for p,q in zip(a,d)]
    def surf(s,z,th,dr=0.,t=None,x=None,back=False,e=.78):
        hw,yf,yb=s.prof(z,th,dr)
        if x is not None:
            c=max(0.,1-min(1,abs(x)/hw)**(2/e))**(e/2); y=(yb if back else -yf)*c; return Vector((x,y,z))
        c=sp(math.cos(math.pi*t),e); return Vector((hw*math.sin(math.pi*t)**e,(yb if c<0 else yf)*-c,z))

def bary(p,a,b,c):
    v0,v1,v2=b-a,c-a,p-a; d00,d01,d11,d20,d21=v0.dot(v0),v0.dot(v1),v1.dot(v1),v2.dot(v0),v2.dot(v1); dn=d00*d11-d01*d01
    if abs(dn)<1e-14: return (1,0,0)
    v=(d11*d20-d01*d21)/dn; w=(d00*d21-d01*d20)/dn; r=[max(0,1-v-w),max(0,v),max(0,w)]; t=sum(r); return [q/t for q in r]
def mixw(ws,ks):
    r={}
    for w,k in zip(ws,ks):
        for n,v in w.items(): r[n]=r.get(n,0)+v*k
    return r

class G:
    def __init__(s,body,seed=1): s.b=body; s.v=[];s.f=[];s.c=[];s.w=[];s.uvf={};s.r=random.Random(seed)
    def add(s,p): s.v.append(Vector(p)); return len(s.v)-1
    def face(s,ix,c):
        if len(set(ix))>=3: s.f.append(tuple(dict.fromkeys(ix))); s.c.append(c)
    def nrm(s,f):
        n=Vector(); q=[s.v[i] for i in f]
        for i in range(len(q)): n+=q[i].cross(q[(i+1)%len(q)])
        return n
    def orient(s,f0,ref):
        """flip faces f0.. together so that they look away from ref(face centre)"""
        t=0
        for f in s.f[f0:]:
            c=sum((s.v[i] for i in f),Vector())/len(f); t+=s.nrm(f).dot(c-ref(c))
        if t<0: s.f[f0:]=[tuple(reversed(f)) for f in s.f[f0:]]
    def loft(s,rows,col,closed=True,main=None,skip=None,ref=None):
        """rows = list of point lists (or index lists); col(row,column) = colour name"""
        ix=[[p if isinstance(p,int) else s.add(p) for p in r] for r in rows]; n=len(ix[0]); f0=len(s.f); fm=None
        for j in range(len(ix)-1):
            if main is not None and j==main: fm=len(s.f)
            for i in range(n if closed else n-1):
                if skip and skip(j,i): continue
                k=(i+1)%n; s.face((ix[j][i],ix[j][k],ix[j+1][k],ix[j+1][i]),col(j,i))
        cen=[sum((s.v[i] for i in r),Vector())/n for r in ix]
        rf=ref or (lambda c:min(cen,key=lambda q:(q-c).length))
        t=0; end=fm if fm else len(s.f)
        for f in s.f[f0:end]:
            c=sum((s.v[i] for i in f),Vector())/len(f); t+=s.nrm(f).dot(c-rf(c))
        if t<0: s.f[f0:]=[tuple(reversed(f)) for f in s.f[f0:]]
        return ix
    def jitter(s,a,i0=0,keep=()):
        for i in range(i0,len(s.v)):
            if i not in keep: s.v[i]+=Vector([s.r.uniform(-a,a) for _ in range(3)])
    def pushout(s,mn,i0=0):
        for i in range(i0,len(s.v)):
            if .87<s.v[i].z<1.09 and abs(s.v[i].x)<.26: continue
            for _ in range(3):
                q,n,_i,d=s.b.bvh.find_nearest(s.v[i])
                sd=(s.v[i]-q).dot(n)
                if d<.09 and sd<mn*.95 and (sd<0 or d<mn): s.v[i]=q+n*mn
                else: break
    def skin(s,i0=0,smooth=3,rigid=None,fix=None):
        b=s.b; s.w=s.w[:i0]
        for p in s.v[i0:]:
            if rigid: s.w.append({rigid:1.}); continue
            q,n,fi,d=b.bvh.find_nearest(p); t=b.fs[fi]; s.w.append(mixw([b.w[k] for k in t],bary(q,*[b.vs[k] for k in t])))
        if not rigid:
            nb={i:set() for i in range(i0,len(s.v))}
            for f in s.f:
                for a in f:
                    if a>=i0: nb[a]|={k for k in f if k!=a and k>=i0}
            for _ in range(smooth):
                new=[mixw([s.w[i]]+[s.w[k] for k in nb[i]],[.5]+[.5/max(1,len(nb[i]))]*len(nb[i])) for i in range(i0,len(s.v))]
                s.w[i0:]=new
        if fix:
            for i in range(i0,len(s.v)): s.w[i]=fix(s.v[i],s.w[i])
    # ---- details that sit on what is already built -------------------------------------------------
    def base(s):
        s.nb=(len(s.v),len(s.f)); tr=[]
        for f in s.f: tr+=[(f[0],f[i],f[i+1]) for i in range(1,len(f)-1)]
        s.tr=tr; s.bv=BVHTree.FromPolygons([v.copy() for v in s.v],tr)
    def on(s,p,lift=0.,dr=None):
        p=Vector(p)
        if dr is not None:
            q,n,fi,d=s.bv.ray_cast(p-Vector(dr).normalized()*.5,Vector(dr).normalized())
            if q is None: q,n,fi,d=s.bv.find_nearest(p)
            elif n.dot(Vector(dr))>0: n=-n
        else: q,n,fi,d=s.bv.find_nearest(p)
        t=s.tr[fi]; w=mixw([s.w[k] for k in t],bary(q,*[s.v[k] for k in t])) if s.w else {}
        return q+n*lift,n,w
    def addw(s,p,w):
        while len(s.w)<len(s.v): s.w.append({})
        s.v.append(Vector(p)); s.w.append(dict(w)); return len(s.v)-1
    def box(s,c,u,v,w,h,d,col,dr,rim=None,taper=.92):
        """padded patch on the surface: centre c, u = across, v = up"""
        c,u,v=Vector(c),Vector(u).normalized(),Vector(v).normalized(); D=Vector(dr); f0=len(s.f); nu=3 if w>.07 else 1; nv=2 if h>.07 else 1; hi=[];lo={}
        for j in range(nv+1):
            r=[]
            for i in range(nu+1):
                a,b_=2*i/nu-1,2*j/nv-1; q,n,wt=s.on(c+u*a*w/2+v*b_*h/2,0,dr); q2=q-(u*a*w/2+v*b_*h/2)*(1-taper)*(abs(a)==1 or abs(b_)==1)
                r.append(s.addw(q2+n*d,wt))
                if abs(a)==1 or abs(b_)==1: lo[r[-1]]=s.addw(q-n*.006,wt)
            hi.append(r)
        def out(ref,c0):
            f=s.f[-1]; m=sum((s.v[i] for i in f),Vector())/len(f)
            if s.nrm(f).dot(ref if ref else m-c0)<0: s.f[-1]=tuple(reversed(f))
        for j in range(nv):
            for i in range(nu): s.face((hi[j][i],hi[j][i+1],hi[j+1][i+1],hi[j+1][i]),col); out(-D,None)
        lp=hi[0]+[r[-1] for r in hi[1:]]+hi[-1][-2::-1]+[r[0] for r in hi[-2:0:-1]]; c0=sum((s.v[i] for i in lp),Vector())/len(lp)+D*.02
        for k in range(len(lp)): a,b_=lp[k],lp[(k+1)%len(lp)]; s.face((a,b_,lo[b_],lo[a]),rim or col); out(None,c0)
    def ribbon(s,pts,width,col,lift=.004,dr=None,side=None,ends=True,dense=True):
        """flat band laid over the surface along pts; dr = look direction of the projection (or per point)"""
        P=[Vector(p) for p in pts]
        if dense:
            Q=[];Dq=[]
            for i in range(len(P)-1):
                n=max(1,math.ceil((P[i+1]-P[i]).length/.032))
                for k in range(n): Q.append(P[i].lerp(P[i+1],k/n)); Dq.append(Vector(dr[i]).lerp(Vector(dr[i+1]),k/n) if isinstance(dr,list) else dr)
            Q.append(P[-1]); Dq.append(dr[-1] if isinstance(dr,list) else dr); P=Q; dr=Dq
        L=[];R=[];L0=[];R0=[];f0=len(s.f); ns=[]
        for i,p in enumerate(P):
            t=(P[min(i+1,len(P)-1)]-P[max(i-1,0)]).normalized(); d=dr[i] if isinstance(dr,list) else dr
            q,n,w=s.on(p,lift,d); sd=(side and Vector(side)) or t.cross(n).normalized()
            for lst,lst0,k in((L,L0,-1),(R,R0,1)):
                q2,n2,w2=s.on(q+sd*k*width/2,0,d if d is not None else None)
                e=q+sd*k*width/2
                if (q2-e).length<.03: e=q2+n2*lift
                lst.append(s.addw(e,w)); lst0.append(s.addw(e-n*(lift+.004),w))
            ns.append(n)
        for i in range(len(P)-1):
            s.face((L[i],R[i],R[i+1],L[i+1]),col)
            if s.nrm(s.f[-1]).dot(ns[i])<0: s.f[-1]=tuple(reversed(s.f[-1]))
            fl=s.f[-1][0]!=L[i]
            for a,b_,o in((L,L0,True),(R,R0,False)):
                f=(a[i],a[i+1],b_[i+1],b_[i]) ; s.face(f,col)
                out=(s.v[a[i]]-s.v[(R if o else L)[i]])
                if s.nrm(s.f[-1]).dot(out)<0: s.f[-1]=tuple(reversed(s.f[-1]))
        if ends:
            for i,j in((0,1),(-1,-2)):
                s.face((L[i],R[i],R0[i],L0[i]),col)
                if s.nrm(s.f[-1]).dot(s.v[L[i]]-s.v[L[j]])<0: s.f[-1]=tuple(reversed(s.f[-1]))
    # ---- output ------------------------------------------------------------------------------------
    def make(s,name,swap=None):
        swap=swap or {}; b=s.b; me=bpy.data.meshes.new(name); tris=[];cs=[];uf=[]
        for fi,(f,c) in enumerate(zip(s.f,s.c)):
            if len(f)==3: ts=[f]
            elif len(f)==4:
                a,b_,c_,d=[s.v[i] for i in f]
                ts=[(f[0],f[1],f[2]),(f[0],f[2],f[3])] if (a-c_).length<=(b_-d).length else [(f[0],f[1],f[3]),(f[1],f[2],f[3])]
            else: ts=[(f[0],f[i],f[i+1]) for i in range(1,len(f)-1)]
            tris+=ts; cs+=[swap.get(c,c)]*len(ts)
        good=[(t,c) for t,c in zip(tris,cs) if (s.v[t[1]]-s.v[t[0]]).cross(s.v[t[2]]-s.v[t[0]]).length>1e-8]
        used=sorted({i for t,_ in good for i in t}); mp={o:i for i,o in enumerate(used)}
        me.from_pydata([s.v[i] for i in used],[],[tuple(mp[i] for i in t) for t,_ in good]); uv=me.uv_layers.new(name='map1')
        for p,(t,c) in zip(me.polygons,good):
            u=c if isinstance(c[0],float) else ((PAL[c][0]+.5)/8,1-(PAL[c][1]+.5)/8)
            for l in p.loop_indices: uv.data[l].uv=u
        me.materials.append(b.mat); o=bpy.data.objects.new(name,me); bpy.context.scene.collection.objects.link(o)
        for i,oi in enumerate(used):
            w=sorted(((v,n) for n,v in s.w[oi].items() if v>.01),reverse=True)[:4]; t=sum(v for v,_ in w)
            for v,n in w: (o.vertex_groups.get(n) or o.vertex_groups.new(name=n)).add([i],v/t,'REPLACE')
        o.parent=b.arm; m=o.modifiers.new('Armature','ARMATURE'); m.object=b.arm; return o

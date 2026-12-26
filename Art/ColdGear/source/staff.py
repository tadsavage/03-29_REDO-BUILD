"""Cold gear for the one-piece staff models (guards, supervisors, cleaners, mechanics, techs, office). They share the crew's skeleton, so they wear the
crew's garments; what is made here is each person's own head / hat / hands, cut off their everyday model, plus the guards' coats with a badge.
Pieces per model: Head (own hair, no hat), HeadKnit (hair pressed flat under a stocking cap), Face (what a ski mask leaves open), Hat, Hands."""
from outfits import *
import bmesh
MODELS={'M':['man_construction_worker','man_mechanic','man_police','man_reporter','man_business','man_casual'],
        'F':['woman_construction_worker','woman_mechanic','woman_police','woman_reporter','woman_business','woman_casual']}
KEY=dict(construction_worker='Worker',mechanic='Mechanic',police='Guard',reporter='Office',business='Boss',casual='Clerk')
HATTED=('Worker','Mechanic','Guard')
def key(n): return KEY[n.split('_',1)[1]]

def press(p,lo=1.638):
    """the hair's crown goes inside a stocking cap (same shape as in the game)"""
    k=min(1,max(0,(p.z-lo)/.016)); p=p.copy()
    if k>0:
        p.z=min(p.z,1.79); dy=p.y+.03; f=max(0,(p.z-1.73)/.10); m=math.hypot(p.x/(.092*(1-f*.5)),dy/((.102 if dy<0 else .116)*(1-f*.5)))
        if m>1: p.x=lerp(p.x,p.x/m,k); p.y=lerp(p.y,dy/m-.03,k)
    return p

def pieces_of(b,src):
    o=bpy.data.objects[src]; K=key(src); me=o.data; M=o.matrix_world; P='Female_' if b.g=='F' else 'Male_'
    co=[M@v.co for v in me.vertices]; nm={g.index:g.name for g in o.vertex_groups}; w=[{nm[x.group]:x.weight for x in v.groups if x.weight>0} for v in me.vertices]
    uv=me.uv_layers.active.data; polys=[(tuple(p.vertices),tuple(uv[p.loop_indices[0]].uv)) for p in me.polygons]
    cell=cell_
    par=list(range(len(co)))
    def root(i):
        while par[i]!=i: par[i]=par[par[i]]; i=par[i]
        return i
    for f,_ in polys:
        for i in f[1:]: par[root(i)]=root(f[0])
    isl={}
    for i in range(len(co)): isl.setdefault(root(i),[]).append(i)
    zr={r:(min(co[i].z for i in v),max(co[i].z for i in v)) for r,v in isl.items()}
    cen=lambda f:sum((co[i] for i in f),Vector())/len(f)
    c_={}   # skin = the most used colour of the face itself (glasses, eyes and lips are small)
    for f,u in polys:
        c=cen(f); r=root(f[0])
        if zr[r][1]-zr[r][0]>.2 and c.y<-.05 and 1.56<c.z<1.75 and abs(c.x)<.08:
            ar=sum(((co[f[i]]-co[f[0]]).cross(co[f[i+1]]-co[f[0]]).length for i in range(1,len(f)-1))); q=c_.setdefault(cell(u),[0,u]); q[0]+=ar
    skin=max(c_.values(),key=lambda q:q[0])[1]
    big=max(isl,key=lambda r:len(isl[r])); head=[];hat=[];hands=[]
    for f,u in polys:
        r=root(f[0]); lo,hi=zr[r]; c=cen(f)
        if K in HATTED and hi>1.82 and lo>1.64 or (K=='Guard' and lo>1.78 and hi<1.85): hat.append((f,u)); continue
        if abs(c.x)>.70: hands.append((f,u)); continue
        if lo>1.52 or (lo<1.52 and hi>1.6 and r!=big and not lo<.5 and max(abs(co[i].x) for i in isl[r])<.16 and len(isl[r])>40): 
            if c.z>1.585 or lo<1.52 and hi>1.6 and (cell(u)==cell(skin) or K in('Clerk','Office','Boss','Mechanic')) or lo>1.52: head.append((f,u))
            continue
        if r==big and hi>1.6 and abs(c.x)<.17 and (c.z>1.60 or (c.y<-.075 and c.z>1.57) or (c.z>1.512 and (cell(u)==cell(skin) or (c.y>.03 and u_hair(cell(u),polys,cen,zr,root,big))))): head.append((f,u))
    out={}
    def mk(name,fs,fix=None,plug=False):
        g=G(b); mp={}
        for f,u in fs:
            for i in f:
                if i not in mp: mp[i]=g.add(fix(co[i]) if fix else co[i]); g.w.append(dict(w[i]))
            q=[mp[i] for i in f]
            if len(set(q))>=3: g.f.append(tuple(q)); g.c.append((float(u[0]),float(u[1])))
        if plug:   # the neck goes on down inside the collar
            rows=[[Vector((rx*math.sin(a),cy-ry*math.cos(a),z)) for a in [2*math.pi*i/10 for i in range(10)]] for z,rx,ry,cy in((1.455,.056,.046,.006),(1.50,.052,.050,-.001),(1.545,.049,.050,-.008),(1.60,.046,.044,-.014))]
            g.loft(rows,lambda j,i:(float(skin[0]),float(skin[1])))
            while len(g.w)<len(g.v):
                k=min(1,max(0,(g.v[len(g.w)].z-1.44)/.10)); g.w.append({'Neck_M':k,'Chest_M':1-k} if k<1 else {'Neck_M':1.})
        if not g.f: return
        out[name]=g.make(f'{P}Staff{K}_{name}'); return out[name]
    mk('Head',head,plug=True); mk('HeadKnit',head,fix=lambda p:press(p,1.638 if b.g=='M' else 1.654),plug=True)
    small=[(f,u) for f,u in head if (lambda c:c.y<-.03 and 1.575<c.z<1.735 and abs(c.x)<.09 and (c.y<-.09 or cell(u)==cell(skin)))(cen(f)) and not(zr[root(f[0])][0]>1.6 and len(isl[root(f[0])])>30)]
    mk('Face',small,fix=lambda p:Vector((p.x*.96,p.y+.004,min(p.z,1.74))))
    if hat: mk('Hat',hat)
    mk('Hands',hands)
    print('##',src,{k:len(v.data.polygons) for k,v in out.items()})
    return out
def u_hair(c,polys,cen,zr,root,big):
    return any(cell_(u)==c for f,u in polys if root(f[0])==big and cen(f).z>1.70 and cen(f).y>.03)
def cell_(u): return (int(u[0]*8),int(u[1]*8))

def guard_gear(b):
    P='Female_' if b.g=='F' else 'Male_'; F=(0,1,0)
    def badge(g):
        n=len(g.v); out=[g.on((.092+x,-.3,1.335+z),0,F) for x,z in((0,-.032),(.021,-.012),(.024,.017),(.011,.024),(0,.030),(-.011,.024),(-.024,.017),(-.021,-.012))]
        for q,nn,w in out: g.addw(q-nn*.004,w)
        for q,nn,w in out: g.addw(q+nn*.010,w)
        cc=sum((g.v[i] for i in range(n,n+16)),Vector())/16; f0=len(g.f)
        for i in range(8): k=(i+1)%8; g.face((n+i,n+k,n+8+k,n+8+i),'amber')
        for i in range(1,7): g.face((n+8,n+8+i,n+9+i),'amber')
        g.orient(f0,lambda c:cc)
        g.box(g.on((-.092,-.3,1.335),0,F)[0],(1,0,0),(0,0,1),.062,.018,.010,'silver',F); return g
    p=coat(b,open_=False,body='ink',zipc='dgray',lining='dgray',stripes='h',seed=51); hood(p,'ink','dgray'); pocket(p,.112,.985,.088,.085,'ink','ink'); badge(p)
    c=coat(b,body='ink',hip=.012,th=.021,arm=.018,hem=.90,dr=.8,puff=.004,hem_stripe=False,stripes='',arm_stripes='one',seed=52,zipc='mgray',lining='navy'); slash(c,'mgray'); badge(c)
    return {'Torso_FreezerParka-Guard':p.make(P+'Torso_FreezerParka-Guard'),'Torso_CoolerJacket-Guard':c.make(P+'Torso_CoolerJacket-Guard')}

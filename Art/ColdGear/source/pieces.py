"""The garments. All sizes in metres; th = how far a layer sits off the body."""
from gearlib import *

def chestfix(p,w):
    # coat, bib and straps must move as one on the chest, or the straps show through when the arms reach forward
    k=min(1,max(0,(.155-abs(p.x))/.045)); r=dict(w); m=0
    for a in('Scapula_L','Scapula_R','Shoulder_L','Shoulder_R'):
        if a in r: m+=r[a]*k; r[a]*=1-k
    if m: r['Chest_M']=r.get('Chest_M',0)+m
    return r
def skirtfix(p,w):
    w=chestfix(p,w)
    # below the waist a coat hangs from the pelvis, it must not split with the legs
    if p.z<1.0:
        k=min(1,(1.0-p.z)/.16)*.10; r={n:v*(1-k) for n,v in w.items() if True}
        for a in('Hip_L','Hip_R'):
            if a in r:
                mv=r[a]*.12; r[a]-=mv; r['Root_M']=r.get('Root_M',0)+mv
        r['Root_M']=r.get('Root_M',0)+k
        return r
    return w

NECKA=[0,22,46,62,80,97,115,130,143,162,180]
def coat(b,th=.030,arm=.022,hem=.84,dr=.75,open_=False,collar='stand',body='navy',yoke=None,lower=None,sleeve=None,sleeve_lo=None,cuff=None,
         stripes='hv',arm_stripes=True,hem_stripe=True,lining='dgray',rib=None,vest=False,puff=.005,shirt='gray',shirt_hem=1.12,zipc='dgray',seed=1,st='silver',jit=.0025,cut=.5,hip=.012):
    g=G(b,seed); yoke=yoke or body; lower=lower or body; sleeve=sleeve or body; sleeve_lo=sleeve_lo or sleeve; cuff=cuff or sleeve_lo; rib=rib
    ay0,ay1,az0,az1=table(b.A,.20); zc=(az0+az1)/2; rz=(az1-az0)/2+arm; ry=(ay1-ay0)/2+arm; yc=(ay0+ay1)/2
    zs=[hem,hem+.038,hem+.075] if (hem_stripe or rib) else [hem,hem+.05]
    lo=[z for z in (.99,1.055) if z>zs[-1]+.03]; hz=(1.115,1.165)
    zs+=lo+list(hz)+[1.235]; arms=[zc+rz*k for k in(-.98,-.5,0,.5,.92)]; ia=len(zs); zs+=arms
    def cols(z,x1):
        r=[]
        for t,x,bk in((None,0,0),(None,x1,0),(None,max(x1+.018,.078),0),(None,.118,0),(.41,None,0),(.555,None,0),(.70,None,0),(None,.112,1),(None,.072,1),(None,.036,1),(None,0,1)):
            r.append(b.surf(z,th+hip*min(1,max(0,(1.12-z)/.08)),dr,t=t,x=x,back=bool(bk)))
        return r
    rows=[]
    def full(r): return r+[Vector((-p.x,p.y,p.z)) for p in reversed(r[1:-1])]
    top=arms[-1]
    for j,z in enumerate(zs):
        x1=lerp(.062,.040,(z-hem)/(top-hem)) if open_ else .045
        r=cols(z,x1); bul=puff*(1 if j%2 else -.4) if j<ia else 0
        r=[p+Vector((p.x,p.y,0)).normalized()*bul for p in r]
        if rib and j==0: r=[Vector((p.x*.975,p.y*.975,p.z)) for p in r]
        rows.append(full(r))
    nz=1.507 if b.g=='F' else 1.517
    def neck(rx,ryf,ryb,z,tilt,grow=0):
        r=[]; ryb+=.020 if b.g=='M' else .006
        for a in NECKA:
            a=math.radians(a); c=math.cos(a); r.append(Vector((math.sin(a)*rx,-.012-(ryf if c>0 else ryb)*c,z+tilt*(-c))))
        if open_: r[0].x=0; r[1].x=max(r[1].x,.036)
        return full(r)
    N=neck(.078,.072,.066,nz,.013); last=rows[-1]
    rows.append([p.lerp(q,.5)+Vector((0,0,.010)) for p,q in zip(last,N)])
    rows.append(N); iN=len(rows)-1
    if collar=='stand': rows+=[neck(.083,.080,.072,nz+.045,.016),neck(.072,.068,.062,nz+.043,.016),neck(.066,.060,.055,nz-.005,.013)]
    elif collar=='low': rows+=[neck(.074,.066,.062,nz+.018,.013),neck(.064,.056,.054,nz+.016,.013),neck(.060,.052,.050,nz-.01,.013)]
    else: rows+=[neck(.066,.060,.056,nz-.004,.013)]
    n=20
    def side(i): return i if i<10 else 19-i   # face column between c_i and c_i+1
    def col(j,i):
        k=side(i)
        if j>=iN: return lining if j>iN else yoke
        if j>=len(zs)-1: return st if ('v' in stripes and k in(2,7)) else yoke
        z=zs[j]
        if rib and j==0: return rib
        if hem_stripe and j==1: return st
        if 'h' in stripes and abs(z-hz[0])<1e-4: return st
        if 'v' in stripes and z>hz[0] and k in(2,7): return st
        if 'f' in stripes and z>hz[0] and k==2: return st
        return yoke if z>hz[0]+.001 else lower
    def skip(j,i):
        k=side(i)
        if k in(4,5) and ia<=j<ia+4: return True
        if vest and k in (3,4,5,6) and j>=ia+3 and j<iN-1: return False
        return open_ and k==0
    ix=g.loft(rows,col,skip=skip,ref=lambda c:Vector((0,-.01,min(c.z,1.44))))
    # hem turned in
    f0=len(g.f); cap=[g.add(Vector((g.v[i].x*.965,g.v[i].y*.965,g.v[i].z+.006))) for i in ix[0]]; cap2=[g.add(Vector((g.v[i].x*(.92 if hem<.9 else .90),g.v[i].y*(.92 if hem<.9 else .90),g.v[i].z+(.12 if hem<.9 else .035)))) for i in ix[0]]
    for i in range(n):
        if open_ and side(i)==0: continue
        k=(i+1)%n; g.face((ix[0][i],ix[0][k],cap[k],cap[i]),lining)
    g.orient(f0,lambda c:c+Vector((0,0,.1))); f0=len(g.f)
    for i in range(n):   # lining, seen from below when the wearer sits
        if open_ and side(i)==0: continue
        k=(i+1)%n; g.face((cap[i],cap[k],cap2[k],cap2[i]),lining)
    g.orient(f0,lambda c:Vector((c.x*2,c.y*2,c.z)))
    # sleeves
    for s in(1,-1):
        cx=(lambda c:c) if s>0 else (lambda c:(20-c)%20)
        per=[ix[ia+r][cx(4)] for r in range(5)]+[ix[ia+4][cx(5)]]+[ix[ia+r][cx(6)] for r in(4,3,2,1,0)]+[ix[ia][cx(5)]]
        if vest:
            f0=len(g.f); inn=[g.add(Vector((g.v[i].x-s*.022,g.v[i].y,g.v[i].z)) ) for i in per]
            for i in range(12): k=(i+1)%12; g.face((per[i],per[k],inn[k],inn[i]),cuff)
            c0=sum((g.v[i] for i in per),Vector())/12; g.orient(f0,lambda c:2*c-c0); continue
        ang=[-50,-24,0,24,50,90,130,156,180,204,230,270]
        xs=[(.215,0),(.275,.3),(.335,1),(.375,1),(.425,-.6),(.475,.4),(.535,1),(.575,1),(.625,.2),(.668,-.2),(.705,-1.3)]
        rr=[per]
        for x,pf in xs:
            y0,y1,z0,z1=table(b.A,x); k=lerp(1,.80,(x-.2)/.5); ca,cz=(y0+y1)/2,(z0+z1)/2
            a=(y1-y0)/2+arm*k+pf*puff; c=(z1-z0)/2+arm*k*1.05+pf*puff; m=max(a,c)*.86; a=max(a,m); c=max(c,m)
            rr.append([Vector((s*x,ca-sp(math.cos(math.radians(t)),.92)*a,cz+sp(math.sin(math.radians(t)),.92)*c)) for t in ang])
        e=rr[-1]; ec=sum(e,Vector())/12; rr.append([ec+(p-ec)*.72 for p in e]); rr.append([ec+(p-ec)*.68-Vector((s*.04,0,0)) for p in e])
        def sc(j,i):
            if j>=len(xs): return lining
            if arm_stripes and j in((7,) if arm_stripes=='one' else (3,7)): return st
            if j>=9: return cuff
            return sleeve if j<5 else sleeve_lo
        g.loft(rr,sc)
    main=len(g.v); g.jitter(jit); g.pushout(max(.006,th*.55 if not vest else th*.8)); 
    if open_:
        # shirt in the opening, and the coat's front edges turned in down to it
        sh=.008; zz=[max(shirt_hem,hem-.0)]+[z for z in(1.0,1.08,1.16,1.24,1.30,1.35,1.40,1.44) if z>max(shirt_hem,hem)+.02]
        gr=[]
        for z in zz:
            t2=sh+(.022*max(0,(1.06-z)/.1) if z<1.06 else 0); gr.append([b.surf(z,t2,.15,x=x) for x in(-.105,-.055,0,.055,.105)])
        zt=nz-.012; gr.append([Vector((x,-.062+abs(x)*.25,zt+abs(x)*.12)) for x in(-.072,-.042,0,.042,.072)])
        gr.append([Vector((x*.86,-.050+abs(x)*.3,zt+.018+abs(x)*.12)) for x in(-.072,-.042,0,.042,.072)])
        k0=len(g.v); g.loft(gr,lambda j,i:shirt,closed=False,ref=lambda c:Vector((0,.05,c.z))); g.pushout(.006,k0)
        for s in(1,-1):
            edge=[ix[j][1 if s>0 else 19] for j in range(iN+(2 if collar!='none' else 1))]; f0=len(g.f)
            inn=[g.add(g.v[i]+Vector((s*.012,min(.045,th+.012),0))) for i in edge]
            for j in range(len(edge)-1): g.face((edge[j],edge[j+1],inn[j+1],inn[j]),lining)
            g.orient(f0,lambda c:c+Vector((s*.1,0,0)))
    g.skin(smooth=6,fix=skirtfix); g.base(); g.ix=ix; g.iN=iN; g.th=th; g.dr=dr; g.hem=hem; g.nz=nz
    F=(0,1,0)
    if open_ and zipc:
        for s in(1,-1):
            pts=[g.v[ix[j][1 if s>0 else 19]]+Vector((s*.006,0,0)) for j in range(iN+1)]; g.ribbon(pts,.011,zipc,.0045,F,side=(1,0,0),dense=False)
    elif zipc:
        js=[j for j in range(iN+1) if cut<=.5 or g.v[ix[j][0]].z>1.29]; g.ribbon([g.v[ix[j][0]] for j in js],.013,zipc,.0045,F,side=(1,0,0),dense=False)
    return g

def hood(g,col,lining,big=1.0):
    b=g.b; rows=[]; nz=g.nz; n=11; front=.36
    for i in range(n):
        a=lerp(-math.pi+front,math.pi-front,i/(n-1)); k=(math.cos(a)+1)/2; k=k**1.1   # k: 1 at the back, 0 at the throat
        o=Vector((math.sin(a),math.cos(a),0)); c=Vector((o.x*.088,-.012+o.y*(.080 if o.y>0 else .088),nz+.012+.012*k)); up=Vector((0,0,1))
        w=lerp(.024,.062,k)*big; h=lerp(.036,.052,k)*big; dn=lerp(.020,.105,k)*big; t=1 if 0<i<n-1 else .55
        rows.append([c-o*.012-up*.02, c-o*.010*t+up*h*.75*t, c+o*w*.42*t+up*h*t, c+o*w*.95*t+up*h*.35*t, c+o*w*1.1*t-up*dn*.45*t, c+o*w*.62*t-up*dn*t, c+o*.004-up*dn*.55*t])
    k0=len(g.v); f0=len(g.f)
    ix=g.loft(rows,lambda j,i:lining if i in(0,1) else col)
    for r in(ix[0],ix[-1]):
        f1=len(g.f); g.face(tuple(r),col); cc=sum((v for v in rows[n//2]),Vector())/7; g.orient(f1,lambda c:cc)
    for i in range(k0,len(g.v)): g.v[i]+=Vector([g.r.uniform(-.002,.002) for _ in range(3)])
    w0=[]
    for i in range(k0,len(g.v)): 
        k=min(1,max(0,(g.v[i].z-1.44)/.12)); w0.append({'Chest_M':1-.35*k,'Neck_M':.35*k})
    while len(g.w)<k0: g.w.append({})
    g.w=g.w[:k0]+w0
    return g

def strings(g,col='lsilver',L=.13):
    for s in(1,-1): g.ribbon([(s*.034,-.2,g.nz-.03-L*k/4) for k in range(5)],.008,col,.006,(0,1,0),side=(1,0,0))
def pocket(g,x,z,w,h,col,flap=None,d=.012,back=False):
    dr=(0,-1,0) if back else (-math.copysign(.35,x) if abs(x)>.02 else 0,1,0); y=.2 if back else -.2
    for s in((1,-1) if abs(x)>.02 else (1,)):
        D=(dr[0]*s,dr[1],0); u=Vector((0,0,1)).cross(Vector(D)); c=g.on((x*s,y,z),0,(0,dr[1],0))[0]
        g.box(c,u,(0,0,1),w,h,d,col,D)
        if flap: c=g.on((x*s,y,z+h*.42),0,(0,dr[1],0))[0]; g.box(c,u,(0,0,1),w*1.08,h*.34,d+.006,flap,D)
def kangaroo(g,col):
    pocket(g,0,1.045,.20,.105,col,d=.015)
def slash(g,col,x=.105,z=1.03,L=.09):
    for s in(1,-1): g.ribbon([(s*(x-.018*(k/3)),-.2,z-L/2+L*k/3) for k in range(4)],.011,col,.006,(0,1,0))
def chest_stripe(g,col,z=1.34):
    for s in(1,-1): g.ribbon([(s*lerp(.05,.150,k/4),-.2,z-.012*(k/4)) for k in range(5)],.018,col,.006,(0,1,0),side=(0,0,1))
def xback(g,col):
    for s in(1,-1): g.ribbon([(s*lerp(-.115,.100,k/7),.25,lerp(1.165,1.468,k/7)) for k in range(8)],.034,col,.006+.003*(s>0),(0,-1,0))
def patch(g,col): # small tab on the left upper arm
    pass

# ---------------------------------------------------------------- pants and bibs
def pants(b,th=.012,col='denim',top=1.03,bottom=.115,flare=0.,tuck=.0,puff=.003,belt=None,stripe=None,seed=5,st='silver',tz=.33,cuffc=None,jit=.002):
    g=G(b,seed); m=8; rows=[]; pz=[top,1.0,.95,.895,.84] if top>1.01 else [top,.95,.895,.84]
    for j,z in enumerate(pz):
        r=[b.surf(z,th if (top>1.05 or z<.93) else min(th,.007),.15,t=k/m) for k in range(m+1)]; rows.append(r+[Vector((-p.x,p.y,p.z)) for p in reversed(r[1:-1])])
    lipi=[Vector((p.x*.86,p.y*.86,p.z-.004)) for p in rows[0]]
    ix=g.loft([lipi]+rows,lambda j,i:(col if j else 'dgray') if not(belt and j==1) else belt)
    # crotch
    bot=ix[-1]; fc,bc=bot[0],bot[m]; a,c=g.v[fc],g.v[bc]
    cr=[g.add((0,lerp(a.y,c.y,t),.84-dz)) for t,dz in((.25,.034),(.5,.046),(.75,.034))]
    # the seat: legs start from half the hip ring plus the crotch seam
    zz=[.775,.70,.62,.545,.49,.435,.38,.34,.30,.24,.18,bottom] 
    if top>1.05: zz=[.775,.70,.62,.545,.49,.445,.405,.364,.344,.25,.18,bottom]
    if cuffc: zz=[.775,.70,.62,.545,.49,.435,.38,.32,.262,.215,.20,bottom]
    for s in(1,-1):
        half=[bot[k if s>0 else (16-k)%16] for k in range(m+1)]+[cr[2],cr[1],cr[0]]
        ang=[-122,-92,-61,-30,0,30,61,92,122,151,180,209]; rr=[half]
        for j,z in enumerate(zz):
            x0,x1,y0,y1=table(b.L,z); t=th+(puff if j%2 else -puff)
            if z<tz: t=tuck
            elif z<tz+.10 and tuck<th: t+=flare
            t2=min(t,.018); x0=max(x0-t2,.007); x1+=t; cx=(x0+x1)/2; cy=(y0+y1)/2; rx=(x1-x0)/2; ry=(y1-y0)/2+t
            rr.append([Vector((s*(cx+rx*sp(math.cos(math.radians(q)),.88)),cy+ry*sp(math.sin(math.radians(q)),.88),z)) for q in ang])
        def lc(j,i):
            if stripe and j==6: return st
            if cuffc and j==9: return cuffc
            return col
        g.loft(rr,lc)
    g.jitter(jit); g.pushout(max(.004,th*.45)); g.skin(smooth=2); g.base(); g.th=th
    return g
def cargo(g,col,flap=None,z=.665,d=.016):
    for s in(1,-1):
        D=(-s,0,0); c=g.on((s*.3,-.005,z),0,D)[0]
        g.box(c,(0,1,0),(0,0,1),.115,.125,d,col,D); c=g.on((s*.3,-.005,z+.062),0,D)[0]; g.box(c,(0,1,0),(0,0,1),.122,.042,d+.007,flap or col,D)
def jean_bits(g,col):
    for s in(1,-1): g.box(g.on((s*.075,.3,.915),0,(0,-1,0))[0],(1,0,0),(0,0,1),.082,.085,.005,col,(0,-1,0))
def kneepads(g,col):
    for s in(1,-1): g.box(g.on((s*.107,-.3,.50),0,(0,1,0))[0],(1,0,0),(0,0,1),.095,.13,.010,col,(0,1,0))
def bib(b,col='navy',strap='dgray',trim=None,th=.020,stripe=False,seed=6,st='silver',**k):
    """pants that go on up into a chest panel and straps; fits under every freezer coat"""
    g=pants(b,th=th,col=col,top=1.09,flare=.016,tuck=.0,puff=.006,tz=.355,stripe=stripe,seed=seed,st=st,jit=.003,**k); t2=.017
    def panel(zs,ws,back):
        gr=[[b.surf(z,t2 if z>1.1 else th*.97,.1,x=x*w,back=back) for x in(-1,-.5,0,.5,1)] for z,w in zip(zs,ws)]
        k0=len(g.v); top=[p+Vector((0,(-.012 if back else .012),-.002)) for p in gr[-1]]
        g.loft(gr+[top],lambda j,i:col if j<len(gr)-2 else (trim or col),closed=False,ref=lambda c:Vector((0,0,c.z)))
        g.pushout(.012,k0)
        for i in range(k0,len(g.v)):
            q,n,fi,d=b.bvh.find_nearest(g.v[i]); t=b.fs[fi]; w=mixw([b.w[a] for a in t],bary(q,*[b.vs[a] for a in t]))
            while len(g.w)<i: g.w.append({})
            g.w.append(chestfix(g.v[i],w))
        return k0
    panel([1.075,1.14,1.20,1.26,1.315,1.335],[.125,.118,.108,.100,.096,.095],False)
    panel([1.075,1.14,1.20,1.25,1.27],[.115,.095,.075,.062,.060],True)
    # straps run over the shoulders, measured on the body itself
    sv=(g.bv,g.tr,g.v,g.w); 
    for s in(1,-1):
        way=[(.085,-.2,1.325),(.088,-.2,1.37),(.090,-.2,1.42),(.090,-.06,1.52),(.088,.02,1.56),(.082,.12,1.50),(.072,.2,1.42),(.062,.2,1.35),(.050,.2,1.262)]
        D=[(0,1,0),(0,1,0),(0,1,0),(0,.55,-1),(0,0,-1),(0,-.6,-1),(0,-1,0),(0,-1,0),(0,-1,0)]
        pts=[];ws=[];ns=[]
        for p,d in zip(way,D):
            d=Vector(d).normalized(); p=Vector((s*p[0],p[1],p[2])); q,n,fi,_=b.bvh.ray_cast(p-d*.3,d)
            if q is None: q,n,fi,_=b.bvh.find_nearest(p)
            t=b.fs[fi]; ws.append(chestfix(p*1.0,mixw([b.w[a] for a in t],bary(q,*[b.vs[a] for a in t])))); pts.append(q+n*(.012 if p.y>.05 else .019)); ns.append(n)
        L=[g.addw(p-Vector((.017,0,0)),w) for p,w in zip(pts,ws)]; R=[g.addw(p+Vector((.017,0,0)),w) for p,w in zip(pts,ws)]
        for i in range(len(pts)-1):
            for flip in(0,1):
                f=(L[i],R[i],R[i+1],L[i+1]); g.face(f,strap)
                want=(g.nrm(g.f[-1]).dot(ns[i]+ns[i+1])>0)!=bool(flip)
                if not want: g.f[-1]=tuple(reversed(g.f[-1]))
    g.base()
    for s in(1,-1): g.box(g.on((s*.085,-.3,1.318),0,(0,1,0))[0],(1,0,0),(0,0,1),.044,.034,.010,'black',(0,1,0))
    g.box(g.on((0,-.3,1.235),0,(0,1,0))[0],(1,0,0),(0,0,1),.115,.085,.008,col,(0,1,0)); g.box(g.on((0,-.3,1.268),0,(0,1,0))[0],(1,0,0),(0,0,1),.122,.028,.013,trim or col,(0,1,0))
    return g
def bibsuit(b,col='lime',strap='black',seed=8,**k):
    """hooded thermal jacket with the bib worn over it (one torso piece; goes with the bib pants)"""
    g=coat(b,th=.022,arm=.020,hem=.985,dr=.45,collar='low',body=col,stripes='',hem_stripe=False,zipc='dgray',cut=.6,seed=seed,**k)
    k0=len(g.v); F=(0,1,0)
    ring=[]
    for z,t in((.965,.031),(1.03,.033),(1.10,.032),(1.115,.031)):
        r=[b.surf(z,t,.45,t=i/8) for i in range(9)]; ring.append(r+[Vector((-p.x,p.y,p.z)) for p in reversed(r[1:-1])])
    ring.append([Vector((p.x*.93,p.y*.93,p.z-.002)) for p in ring[-1]]); ring.insert(0,[Vector((p.x*.86,p.y*.86,p.z+.01)) for p in ring[0]])
    g.loft(ring,lambda j,i:col)
    for back,zs,ws in((False,[1.10,1.17,1.24,1.30,1.32],[.128,.115,.105,.100,.099]),(True,[1.10,1.17,1.23,1.25],[.11,.085,.066,.064])):
        gr=[[b.surf(z,.032,.45,x=x*w,back=back) for x in(-1,-.5,0,.5,1)] for z,w in zip(zs,ws)]
        s_=1 if back else -1; top=[p-Vector((0,s_*.016,0)) for p in gr[-1]]; sd=[[r[i]-Vector((0,s_*.016,0)) for r in gr] for i in(0,-1)]
        g.loft(gr+[top],lambda j,i:col,closed=False,ref=lambda c:Vector((0,0,c.z)))
        for i,sg in((0,-1),(-1,1)):
            f0=len(g.f); g.loft([[r[i] for r in gr],[r[i]-Vector((0,s_*.016,0)) for r in gr]],lambda j,i:col,closed=False,ref=lambda c:Vector((0,c.y,c.z)))
    for i in range(k0,len(g.v)): 
        q,n,fi,d=b.bvh.find_nearest(g.v[i]); t=b.fs[fi]; g.addw_ = None; w=mixw([b.w[a] for a in t],bary(q,*[b.vs[a] for a in t])); 
        while len(g.w)<=i: g.w.append({})
        g.w[i]=skirtfix(g.v[i],w)
    g.base()
    for s in(1,-1):
        way=[(.085,-.2,1.31),(.090,-.2,1.37),(.094,-.2,1.43),(.095,-.07,1.52),(.092,.02,1.56),(.086,.12,1.50),(.075,.2,1.42),(.064,.2,1.34),(.052,.2,1.24)]
        D=[(0,1,0)]*3+[(0,.55,-1),(0,0,-1),(0,-.6,-1)]+[(0,-1,0)]*3
        g.ribbon([(s*x,y,z) for x,y,z in way],.034,strap,.005,D,side=(1,0,0))
        g.box(g.on((s*.085,-.3,1.312),0,F)[0],(1,0,0),(0,0,1),.046,.036,.012,'black',F)
    g.box(g.on((0,-.3,1.225),0,F)[0],(1,0,0),(0,0,1),.115,.085,.008,col,F); g.box(g.on((0,-.3,1.258),0,F)[0],(1,0,0),(0,0,1),.122,.028,.013,col,F)
    return g

# ---------------------------------------------------------------- hats, face, neck
def capring(z,rx,f,bk,tilt,n=16,cy=-.030):
    r=[]
    for i in range(n):
        a=2*math.pi*i/n; c=math.cos(a); y=cy-(f if c>0 else bk)*sp(c,.95); r.append(Vector((rx*sp(math.sin(a),.95),y,z+tilt*c)))
    return r
def beanie(b,col='navy',cuff=None,nub=True,seed=3):
    g=G(b,seed); cuff=cuff or col
    R=[capring(1.690,.100,.108,.112,.012),capring(1.682,.107,.116,.120,.012),capring(1.708,.113,.121,.126,.010),capring(1.735,.110,.118,.123,.008),capring(1.739,.102,.110,.115,.008),
       capring(1.775,.095,.101,.106,.004),capring(1.806,.075,.079,.084,0),capring(1.826,.043,.045,.048,0)]
    if nub: R+=[capring(1.832,.020,.02,.022,0,cy=-.028),capring(1.846,.019,.019,.021,0,cy=-.027),capring(1.852,.004,.004,.004,0,cy=-.027)]
    else: R+=[capring(1.832,.004,.004,.004,0)]
    g.loft(R,lambda j,i:cuff if j<4 else col); g.jitter(.0022); g.skin(rigid='Head_M'); return g
def balaclava(b,col='ink',mouth=False,seed=4):
    g=G(b,seed); n=28; ax=Vector((0,-.036,0)); zs=[1.485,1.515,1.542,1.562,1.582,1.606,1.625,1.643,1.690,1.708,1.732,1.755]; Rr=[]
    def hit(a,z,off=.009):
        best=0; side=abs(math.sin(a))>.8 or math.cos(a)<0
        for dz in((-.02,-.013,-.006,0,.006,.013,.02) if side and z>1.57 else (-.008,0,.008)):
            for da in((-.11,-.055,0,.055,.11) if side else (0,)):
                d=Vector((math.sin(a+da),-math.cos(a+da),0)); q,_,_,_=b.hbvh.ray_cast(Vector((0,-.036,z+dz))+d*.4,-d,.4)
                if q: best=max(best,(q-Vector((0,-.036,q.z))).dot(d)+(.004 if side else 0))
        return best
    for z in zs:
        r=[hit(2*math.pi*i/n,z) for i in range(n)]
        if z<1.53: r=[max(q,.058) for q in r]
        # no dents: a stretched knit bridges hollows
        for _ in range(3): r=[max(r[i],(r[i-1]+r[(i+1)%n])/2) for i in range(n)]
        Rr.append(r)
    for i in range(n):
        for j in range(3,len(zs)-1): Rr[j][i]=max(Rr[j][i],(Rr[j-1][i]+Rr[j+1][i])/2 if 1.62>zs[j] else Rr[j][i])
    Rr[0]=[max(q+.016,.076) for q in Rr[0]]; Rr[1]=[max(q,.066) for q in Rr[1]]
    for j in(0,1,2):   # behind, the mask goes down inside the collar
        for i in range(n):
            c=-math.cos(2*math.pi*i/n)
            if c>.1: Rr[j][i]=min(Rr[j][i],(.066+.005*j)/c,.060+.004*j)
    rows=[[Vector((0,-.036,z))+Vector((math.sin(2*math.pi*i/n),-math.cos(2*math.pi*i/n),0))*(q+.009) for i,q in enumerate(r)] for z,r in zip(zs,Rr)]
    top=b.g=='M' and 1.802 or 1.784
    c=Vector((0,-.036,top)); k=1 if b.g=='F' else .90
    rows[-1]=[Vector((0,-.036,p.z))+(p-Vector((0,-.036,p.z)))*k for p in rows[-1]]; rows.append([c+(p-Vector((0,-.036,p.z)))*.64-Vector((0,0,.010)) for p in rows[-1]]); rows.append([c+(p-c)*.02 for p in rows[-1]])
    eye=lambda j,i:zs[j]==1.643 and (i<4 or i>=n-4) if j<len(zs) else False
    mo=lambda j,i:mouth and j<len(zs) and zs[j]==1.582 and (i<2 or i>=n-2)
    # the opening narrows over the nose
    ix=g.loft(rows,lambda j,i:col,skip=lambda j,i:eye(j,i) or mo(j,i))
    for i in(-3,-2,2,3): g.v[ix[7][i%n]].z-=.006
    for i in(-4,4): g.v[ix[7][i%n]].z+=.012; g.v[ix[8][i%n]].z-=.010
    if mouth:
        for i in(-2,2): g.v[ix[4][i%n]].z+=.009; g.v[ix[5][i%n]].z-=.009
    def rim(j0,h):
        lo=[ix[j0][i%n] for i in range(-h,h+1)]; up=[ix[j0+1][i%n] for i in range(h,-h-1,-1)]; lp=lo+up; f0=len(g.f)
        cc=sum((g.v[i] for i in lp),Vector())/len(lp)
        inn=[g.add(g.v[i]+(Vector((0,-.036,g.v[i].z))-g.v[i]).normalized()*.012) for i in lp]
        for i in range(len(lp)): k=(i+1)%len(lp); g.face((lp[i],lp[k],inn[k],inn[i]),col)
        g.orient(f0,lambda c:2*c-cc)
    rim(7,4)
    if mouth: rim(4,2)
    g.jitter(.0012); g.w=[]
    for p in g.v:
        k=min(1,max(0,(p.z-1.50)/.07)); g.w.append({'Head_M':k,'Neck_M':1-k} if p.z>1.50 else {'Neck_M':.7,'Chest_M':.3})
    return g
def scarf(b,col='ink',seed=9,off=.046,side=1):
    g=G(b,seed); n=16; m=7
    for zc,rx,ryf,ryb,r,ph in((1.520,.108,.106,.092,.028,0),(1.556,.097,.098,.086,.026,1)):
        rows=[]
        for i in range(n):
            a=2*math.pi*i/n; o=Vector((math.sin(a),-math.cos(a),0)); c=Vector((o.x*rx,-.012+(o.y*(ryf if o.y<0 else ryb)),zc+.012*math.sin(a*2+ph*2)-(.016 if o.y<-.5 else 0)))
            rows.append([c+(o*math.cos(q)*.82+Vector((0,0,1))*math.sin(q)*1.12)*r*(1+.12*math.sin(5*a+ph)) for q in[2*math.pi*k/m for k in range(m)]])
        rows.append(None); ix=[[g.add(p) for p in r_] for r_ in rows[:-1]]; f0=len(g.f); cen=[sum((g.v[k] for k in r_),Vector())/m for r_ in ix]
        for i in range(n):
            for k in range(m): g.face((ix[i][k],ix[(i+1)%n][k],ix[(i+1)%n][(k+1)%m],ix[i][(k+1)%m]),col)
        g.orient(f0,lambda c:min(cen,key=lambda q:(q-c).length))
    g.jitter(.002); g.w=[{'Neck_M':.45,'Chest_M':.55} for _ in g.v]
    # tail
    rows=[]; zs=[1.515,1.46,1.40,1.33,1.26,1.225]
    for j,z in enumerate(zs):
        w=lerp(.026,.038,j/5); p=b.surf(min(z,1.45),off,.75,x=side*.045); y=min(p.y,-.098) if z>1.45 else p.y
        x=side*lerp(.030,.050,j/5); rows.append([Vector((x-w,y,z)),Vector((x+w,y+.006,z)),Vector((x+w,y+.020,z)),Vector((x-w,y+.014,z))])
    k0=len(g.v); ix=g.loft(rows,lambda j,i:col); f0=len(g.f); g.face(tuple(ix[-1]),col); g.orient(f0,lambda c:c+Vector((0,0,.1)))
    x0,x1=rows[-1][0].x,rows[-1][1].x; y=rows[-1][0].y+.008; z=zs[-1]
    for k in range(5):
        x=lerp(x0+.007,x1-.007,k/4); g.loft([[Vector((x+a*.0052,y+c*.005,z+.004)) for a,c in((-1,-1),(1,-1),(1,1),(-1,1))],[Vector((x+a*.004,y+c*.004,z-.028)) for a,c in((-1,-1),(1,-1),(1,1),(-1,1))]],lambda j,i:col)
    for i in range(k0,len(g.v)): g.w.append({'Chest_M':1.})
    return g

# ---------------------------------------------------------------- hands
def gauntlet(g,s,col,x0=.655,r=(.060,.055),x1=.735,band=None):
    b=g.b; ang=[2*math.pi*i/10 for i in range(10)]; rows=[]
    def ring(x,a,c):
        y0,y1,z0,z1=table(b.A,x); cy,cz=(y0+y1)/2+(.0 if x<.74 else .008),(z0+z1)/2; return [Vector((s*x,cy+math.cos(q)*a,cz+math.sin(q)*c)) for q in ang]
    k=[(x0+.02,r[0]*.78,r[1]*.78),(x0,r[0]*.95,r[1]*.95),(x0+.004,r[0],r[1]),(x0+.028,r[0]*.98,r[1]*.98),(x1-.018,r[0]*.90,r[1]*.86),(x1,r[0]*.74,r[1]*.70)]
    return g.loft([ring(*q) for q in k],lambda j,i:(band or col) if j in(1,2) else col)
def mitten(b,col='black',cuff=None,seed=11):
    g=G(b,seed); cuff=cuff or col
    for s in(1,-1):
        ix=gauntlet(g,s,cuff); last=ix[-1]; ang=[2*math.pi*i/10 for i in range(10)]
        rows=[last]
        for x,cy,a,cz,c in((.765,.018,.050,1.414,.036),(.80,.018,.056,1.408,.039),(.845,.020,.062,1.399,.038),(.885,.022,.060,1.389,.034),(.920,.022,.050,1.379,.028),(.943,.022,.032,1.372,.018),(.950,.022,.006,1.370,.004)):
            rows.append([Vector((s*x,cy+sp(math.cos(q),.9)*a,cz+sp(math.sin(q),.9)*c)) for q in ang])
        g.loft(rows,lambda j,i:col)
        A=Vector((s*.758,-.004,1.402)); tip=Vector((s*.872,-.064,1.362)); d=(tip-A).normalized(); u=d.cross(Vector((0,0,1))).normalized(); w=u.cross(d); R=[]
        for t,r in((0,.026),(.3,.030),(.65,.027),(.9,.019),(1.0,.004)): R.append([A.lerp(tip,t)+(u*math.cos(2*math.pi*i/7)+w*math.sin(2*math.pi*i/7))*r for i in range(7)])
        g.loft(R,lambda j,i:col)
    g.jitter(.0018); g.skin(smooth=2); return g
def glove(b,col='black',palm=None,cuff=None,d=.0055,gaunt=False,fingerless=False,band=None,seed=12):
    g=G(b,seed); o=bpy.data.objects[b.P+'Hands_Body']; me=o.data; import bmesh
    bm=bmesh.new(); bm.from_mesh(me); uvl=bm.loops.layers.uv.active; dl=bm.verts.layers.deform.active; names={x.index:x.name for x in o.vertex_groups}
    if fingerless:
        for s in(1,-1): bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=(s*.862,0,0),plane_no=(1,0,0))
    bm.normal_update(); bm.verts.index_update()
    skinv=lambda p:fingerless and (abs(p.x)>.8625 or (p.y<-.030 and abs(p.x)>.826))
    mp={}
    for f in bm.faces:
        c=f.calc_center_median(); sk=skinv(c); ids=[]
        for v in f.verts:
            key=(v.index,sk)
            if key not in mp:
                k=0 if sk else d*(1.25 if fingerless else 1); mp[key]=g.add(v.co+v.normal*k); g.w.append({names[a]:w for a,w in v[dl].items() if w>0})
            ids.append(mp[key])
        n=f.normal
        if sk: u=f.loops[0][uvl].uv; cl=(float(u[0]),float(u[1]))
        else: cl=palm if (palm and n.z<-.25 and abs(c.x)>.745) else col
        g.f.append(tuple(ids)); g.c.append(cl)
    bm.free(); k0=len(g.v)
    for s in((1,-1) if gaunt else ()): gauntlet(g,s,cuff or col,band=band)
    sv=g.w[:]; g.w=sv+[{'Wrist_L' if p.x>0 else 'Wrist_R':.6,'Elbow_L' if p.x>0 else 'Elbow_R':.4} for p in g.v[k0:]]
    return g

# ---------------------------------------------------------------- boots
def boots(b,col='black',sole='ink',tall=True,cuff=None,seed=13,laces=None):
    g=G(b,seed); cuff=cuff or col; f=-.158 if b.g=='F' else -.166; n=14
    def ring(z,yf,yb,w,cx=.107,e=.80):
        cy=(yf+yb)/2; h=(yb-yf)/2; r=[]
        for i in range(n):
            a=2*math.pi*i/n; r.append((cx+w*sp(math.sin(a),e),cy-h*sp(math.cos(a),e),z))
        return r
    K=[(0,f-.012,.104,.056),(.030,f-.016,.108,.059),(.031,f-.008,.100,.054),(.062,f-.006,.099,.055),(.090,f+.022,.099,.054),(.118,-.092,.099,.053),(.148,-.058,.100,.054)]
    if tall: K+=[(.20,-.056,.102,.060),(.262,-.062,.106,.066),(.318,-.066,.110,.070),(.322,-.073,.117,.076),(.352,-.073,.117,.077),(.354,-.062,.106,.066),(.30,-.056,.10,.060)]
    else: K+=[(.178,-.052,.101,.055),(.182,-.058,.107,.060),(.206,-.058,.108,.061),(.208,-.048,.098,.052),(.16,-.042,.092,.047)]
    m=len(K)
    for s in(1,-1):
        rows=[[Vector((s*x,y,z)) for x,y,z in ring(*k)] for k in K]
        ix=g.loft(rows,lambda j,i:sole if j<2 else (cuff if j>=m-4 else col)); f0=len(g.f); g.face(tuple(ix[0]),sole); g.orient(f0,lambda c:c+Vector((0,0,.1))); f0=len(g.f); g.face(tuple(ix[-1]),'dgray'); g.orient(f0,lambda c:c-Vector((0,0,.1)))
    g.jitter(.0012); g.skin(smooth=1); g.base()
    for s in(1,-1):
        if tall:  # tread lugs line and a pull band
            g.box(g.on((s*.107,.3,.20),0,(0,-1,0))[0],(1,0,0),(0,0,1),.05,.05,.006,col,(0,-1,0))
        elif laces:
            for k in range(4): z=.098+.024*k; g.ribbon([(s*(.107+q),-.3,z) for q in(-.026,0,.026)],.008,laces,.004,(0,1,.0 if z>.12 else -.6),side=(0,0,1))
    return g

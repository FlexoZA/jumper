"""Sculpts the second body of the brawler from scratch: a hunched heavyweight that only exists to fight. Huge shoulders, long thick arms, big fists, a low head without a neck, short strong legs. No horns, no mouth.
The bones have the same names as those of the first brawler (make_brawler.py), so the same movements work. Uses the tools from make_character.py.
Usage: make_brawler2.py <out.bin> <shades.png>"""
import sys, json, struct, numpy as np
from PIL import Image
from concurrent.futures import ProcessPoolExecutor
from make_character import V, rc, ell, smin, smax, grad, fix, merge, slab
mn=np.minimum; mx=np.maximum
def sym(p): q=p.copy(); q[:,0]=abs(q[:,0]); return q
def oell(p,c,r,ax,n):
    """Ellipsoid along an axis: r = (along ax, along n, along the third direction)."""
    ax=V(*ax)/np.linalg.norm(ax); n=V(*n)-ax*(V(*n)@ax); n/=np.linalg.norm(n); b=np.cross(ax,n); d=p-V(*c)
    return ell(np.stack([d@ax,d@n,d@b],1),(0,0,0),r)
def chain(p,pts,rs,k=0.):
    d=None
    for a,b,ra,rb in zip(pts,pts[1:],rs,rs[1:]): e=rc(p,a,b,ra,rb); d=e if d is None else (smin(d,e,k) if k else mn(d,e))
    return d
# ---- skeleton (x right, y up, z forward)
SIZE=1.36   # everything below is in the sizes he was sculpted in; he is written out this much bigger (K in BuildBrawler2)
BO=[("Hips",None,(0,.93,-.04)),("Spine","Hips",(0,1.06,-.05)),("Chest","Spine",(0,1.28,-.05)),("Neck","Chest",(0,1.70,.08)),("Head","Neck",(0,1.79,.19)),("Jaw","Head",(0,1.77,.24))]
S,E,W=V(.50,1.62,-.03),V(.915,1.195,-.07),V(1.30,.785,.0)
AD=(W-E)/np.linalg.norm(W-E); AZ=V(0,0,1)-AD*AD[2]; AZ/=np.linalg.norm(AZ); AN=np.cross(AZ,AD); AN=AN if AN[1]<0 else -AN   # along the arm, towards the thumb, out of the palm
fr=lambda a,n,z:tuple(W+a*AD+n*AN+z*AZ)
mir=lambda c,s:(c[0]*s,c[1],c[2])
HP,KN,AK,TO=(.175,.89,-.03),(.265,.505,.070),(.300,.125,-.070),(.325,.055,.135)
for s,n in((-1,"Left"),(1,"Right")):
    P=lambda c:mir(c,s)
    BO+=[(n+"Shoulder","Chest",P((.13,1.64,-.03))),(n+"UpperArm",n+"Shoulder",P(S)),(n+"LowerArm",n+"UpperArm",P(E)),(n+"Hand",n+"LowerArm",P(W)),
     (n+"Fingers1",n+"Hand",P(fr(.235,.0,0))),(n+"Fingers2",n+"Fingers1",P(fr(.385,.028,0))),(n+"Thumb",n+"Hand",P(fr(.075,.030,.110))),
     (n+"UpperLeg","Hips",P(HP)),(n+"LowerLeg",n+"UpperLeg",P(KN)),(n+"Foot",n+"LowerLeg",P(AK)),(n+"Toes",n+"Foot",P(TO))]
BI={b[0]:i for i,b in enumerate(BO)}; BP={b[0]:b[2] for b in BO}
# ---- the sculpture
FING=((.105,.205,.0475),(.035,.230,.0500),(-.037,.218,.0485),(-.104,.185,.0440))
def joints(z,L): return fr(.220,.0,z*.97),fr(.225+L*.64,.030,z*1.08),fr(.225+L*1.10,.085,z*1.10)
def fingers(q):
    d=None
    for z,L,r in FING:
        a,b,c=joints(z,L); e=smin(rc(q,a,b,r,r*.95),rc(q,b,c,r*.98,r*.84),.012); e=smin(e,ell(q,b,(r*1.10,)*3),.014); e=smin(e,ell(q,fr(.222,-.024,z),(r*1.18,)*3),.014)
        d=e if d is None else smin(d,e,.007)
    return d
TH=(fr(.060,.030,.095),fr(.170,.070,.172),fr(.275,.115,.180))
def hand(q):
    h=oell(q,fr(.125,0,0),(.150,.064,.132),AD,AN); h=smin(h,rc(q,fr(-.04,0,0),fr(.06,0,0),.078,.080),.045)
    h=smin(h,oell(q,fr(.095,.045,.080),(.095,.044,.056),AD,AN),.025); h=smin(h,fingers(q),.018); return smin(h,chain(q,TH,(.058,.050,.040),.014),.025)
def arm(q):
    u=(E-S)/np.linalg.norm(E-S); m=lambda t:S+(E-S)*t; f=lambda t:E+(W-E)*t; N=V(-.715,-.70,0)
    d=rc(q,S,E,.140,.104)
    d=smin(d,oell(q,m(.54)+V(0,0,.072)+N*.018,(.215,.108,.100),u,(0,0,1)),.014)         # biceps
    d=smin(d,oell(q,m(.48)+V(0,0,-.075)-N*.016,(.245,.112,.104),u,(0,0,1)),.014)        # triceps
    d=smin(d,oell(q,m(.80)-N*.066,(.150,.054,.064),u,N),.025)
    a=rc(q,E,W,.108,.078)
    a=smin(a,oell(q,f(.30)-N*.046+V(0,0,.040),(.255,.104,.100),AD,N),.014); a=smin(a,oell(q,f(.33)+N*.044-V(0,0,.026),(.250,.098,.102),AD,N),.014)
    a=smin(a,oell(q,f(.36)-V(0,0,.070),(.225,.050,.056),AD,(0,0,1)),.014)
    d=smin(d,a,.04); d=smin(d,ell(q,E+V(.022,.0,-.085),(.056,.056,.050)),.035)
    return smin(d,hand(q),.035)
def torso(p,q):
    d=ell(p,(0,1.38,-.030),(.355,.335,.265)); d=smin(d,ell(p,(0,1.08,-.035),(.235,.235,.180)),.09); d=smin(d,ell(p,(0,.905,-.040),(.245,.135,.175)),.07)
    d=smin(d,oell(q,(.300,1.36,-.105),(.310,.135,.155),(-.36,-1,0),(1,0,0)),.028)              # lats
    d=smin(d,ell(p,(0,1.600,-.165),(.300,.215,.170)),.07); d=smin(d,ell(q,(.215,1.645,-.115),(.250,.165,.170)),.05)   # the hump of the upper back
    d=smin(d,rc(q,(.070,1.755,.010),(.44,1.665,-.050),.128,.110),.05)                          # traps, up to the ears he does not have
    d=smin(d,oell(q,(.068,1.22,-.200),(.30,.058,.054),(0,1,.02),(1,0,0)),.018)                # along the spine
    d=smin(d,oell(q,(.215,1.47,-.262),(.180,.110,.060),(.40,1,.10),(1,0,0)),.018)              # shoulder blades
    d=smin(d,oell(q,(.195,1.455,.165),(.235,.135,.095),(1,.20,-.34),(0,1,0)),.016)             # pecs
    for y,z,w,h in((1.245,.170,.070,.054),(1.130,.148,.068,.054),(1.015,.130,.062,.054)): d=smin(d,ell(q,(.068,y,z),(w,h,.050)),.008)
    d=smin(d,ell(p,(0,.895,.100),(.090,.085,.050)),.03)
    for x,y,z in((.290,1.290,.110),(.276,1.215,.105),(.255,1.142,.098)): d=smin(d,oell(q,(x,y,z),(.105,.030,.055),(.60,.44,-.66),(0,1,0)),.010)   # along the ribs
    return smin(d,oell(q,(.200,1.040,.040),(.165,.064,.100),(.12,1,0),(1,0,0)),.022)
def delt(q):
    d=ell(q,(.545,1.625,-.030),(.180,.200,.155)); d=smin(d,oell(q,(.505,1.590,.090),(.205,.098,.084),(.60,-1,0),(1,0,0)),.012); return smin(d,oell(q,(.515,1.590,-.150),(.200,.098,.084),(.60,-1,0),(1,0,0)),.012)
TOES=((.215,.262,.050),(.300,.285,.046),(.378,.268,.043),(.447,.232,.039))
def leg(q):
    K,A=V(*KN),V(*AK); d=rc(q,(.180,.865,-.03),KN,.184,.112)
    d=smin(d,oell(q,(.180,.640,.060),(.150,.078,.078),(.28,-1,.12),(1,0,0)),.012); d=smin(d,oell(q,(.312,.690,.050),(.210,.092,.094),(.10,-1,.14),(1,0,0)),.012); d=smin(d,oell(q,(.240,.725,.105),(.215,.076,.070),(.20,-1,.06),(1,0,0)),.012)
    d=smin(d,oell(q,(.235,.700,-.110),(.215,.120,.092),(.20,-1,.24),(1,0,0)),.026); d=smin(d,ell(q,(.165,.880,-.085),(.140,.140,.105)),.055)
    d=smin(d,ell(q,K+V(.003,.004,.058),(.064,.070,.046)),.022)
    s=rc(q,K,A,.102,.076); s=smin(s,oell(q,(.245,.375,-.050),(.165,.070,.082),(.05,-1,-.22),(1,0,0)),.012); s=smin(s,oell(q,(.325,.385,-.045),(.155,.066,.078),(.05,-1,-.22),(1,0,0)),.012); s=smin(s,rc(q,K+V(0,-.05,.030),A+V(0,.05,.040),.040,.034),.02)
    s=smin(s,ell(q,A+V(.060,.004,.0),(.034,.040,.038)),.02); s=smin(s,ell(q,A+V(-.056,.012,.0),(.032,.038,.036)),.02)
    f=smin(rc(q,A+V(0,.01,.01),(.325,.070,.120),.082,.066),ell(q,(.298,.058,-.115),(.070,.072,.078)),.04); f=smin(f,oell(q,(.325,.062,.090),(.150,.115,.060),(0,0,1),(1,0,0)),.03)
    for x,z,r in TOES: f=smin(f,chain(q,((.325+(x-.325)*.78,.066,.130),(.325+(x-.325)*.95,.078,.130+(z-.13)*.58),(x,r*1.02,z)),(r*1.02,r*1.0,r*.92),.014),.010)
    return smax(smin(smin(d,s,.03),f,.035),-q[:,1],.010)
EA=((.066,1.834,.352),(1,.46,-.60),(-.42,1,.10))   # the eyes: narrow, and down towards the middle
def skull(p,q):
    d=ell(p,(0,1.860,.200),(.140,.130,.170)); d=smin(d,ell(p,(0,1.775,.285),(.108,.090,.100)),.05)                    # a round skull and a heavy closed chin
    d=smin(d,oell(p,(0,1.722,.345),(.074,.036,.050),(1,0,0),(0,1,0)),.030); d=smin(d,rc(q,(.112,1.835,.240),(.060,1.738,.325),.046,.036),.020)   # chin and the edge of the jaw
    d=smin(d,rc(q,(0,1.862,.378),(.108,1.912,.270),.032,.030),.030); d=smin(d,rc(p,(0,1.865,.366),(0,1.790,.374),.024,.016),.030)             # a thick brow that hangs over the eyes, and a ridge down the middle
    return smax(d,-oell(q,EA[0],(.060,.018,.050),*EA[1:]),.012)
def neck(p,q): return rc(p,(0,1.66,.0),(0,1.80,.150),.190,.130)
def body(p):
    q=sym(p); d=torso(p,q); d=smin(d,delt(q),.030); d=smin(d,arm(q),.030); d=smin(d,leg(q),.050); d=smin(d,ell(p,(0,.835,-.070),(.150,.110,.115)),.06); return smin(d,smin(skull(p,q),neck(p,q),.04),.04)
def eyes(p): return oell(sym(p),(.066,1.833,.343),(.050,.0125,.026),*EA[1:])
def claws(p):
    """Short blunt nails."""
    q=sym(p); d=None
    for z,L,r in FING:
        a,b,c=(V(*x) for x in joints(z,L)); u=(c-b)/np.linalg.norm(c-b); o=np.cross(u,AZ); o=o if o@AN<0 else -o; e=oell(q,c+u*r*.42+o*r*.40,(r*.80,r*.42,r*.66),u,o); d=e if d is None else mn(d,e)
    b,c=V(*TH[1]),V(*TH[2]); u=(c-b)/np.linalg.norm(c-b); o=np.cross(u,AZ); o=o if o@AN<0 else -o; d=mn(d,oell(q,c+u*.018+o*.017,(.032,.017,.027),u,o))
    for x,z,r in TOES: d=mn(d,oell(q,(x,r*1.30,z+r*.42),(r*.72,r*.42,r*.62),(0,-.35,1),(0,1,.35)))
    return smax(d,-q[:,1],.003)
JOB={"body":(body,(-1.80,-.02,-.44),(1.80,2.06,.46),.0098),"eyes":(eyes,(-.13,1.78,.27),(.13,1.89,.40),.0055),"claws":(claws,(-1.80,-.02,-.22),(1.80,.62,.40),.0062)}
def fmesh(f,lo,hi,s):
    """Like mesh() but only looks closely near the surface."""
    lo,hi=V(*lo),V(*hi); n=np.ceil((hi-lo)/s).astype(int)+1; K=5; ax=[lo[i]+s*np.arange(n[i]) for i in range(3)]
    ca=[np.append(a[::K],a[-1]+s*K) for a in ax]; G=np.stack(np.meshgrid(*ca,indexing='ij'),-1); C=f(G.reshape(-1,3)).reshape(G.shape[:3])
    ci=[np.minimum((np.arange(n[i])+K//2)//K,len(ca[i])-1) for i in range(3)]; F=C[np.ix_(*ci)]; near=np.argwhere(abs(F)<s*K*2.2)
    P=np.stack([ax[i][near[:,i]] for i in range(3)],1); vals=np.concatenate([f(P[i:i+400000]) for i in range(0,len(P),400000)]) if len(P) else np.zeros(0); F=F.copy(); F[tuple(near.T)]=vals; I=F<0
    c=n-1; act=np.zeros(c,bool); sl=lambda o:tuple(slice(o[d],o[d]+c[d]) for d in range(3)); acc=np.zeros((*c,3)); cnt=np.zeros(c)
    for o in [(i,j,k) for i in(0,1) for j in(0,1) for k in(0,1)]:
        for d in range(3):
            if o[d]: continue
            q=list(o); q[d]=1; a,b=F[sl(o)],F[sl(q)]; m=(a<0)!=(b<0); t=np.where(m,a/np.where(m,a-b,1),0)
            for e in range(3): acc[...,e]+=m*(o[e]+(t if e==d else 0))
            cnt+=m
    act=cnt>0; idx=-np.ones(c,int); idx[act]=np.arange(act.sum()); v=lo+s*(np.argwhere(act)+acc[act]/cnt[act][:,None])
    for _ in range(3): g=grad(f,v); v=v-np.clip(f(v)[:,None]*g/np.maximum((g*g).sum(1),.2)[:,None],-s*.5,s*.5)
    N=grad(f,v,2e-3); N/=np.linalg.norm(N,axis=1)[:,None]+1e-9; T=[]
    for d in range(3):
        u,w=[x for x in range(3) if x!=d]; a=[slice(None)]*3; b=[slice(None)]*3; a[d]=slice(0,-1); b[d]=slice(1,None); e=np.argwhere(I[tuple(a)]!=I[tuple(b)]); e=e[(e[:,u]>0)&(e[:,w]>0)&(e[:,u]<c[u])&(e[:,w]<c[w])]
        def at(du,dw): q=e.copy(); q[:,u]-=du; q[:,w]-=dw; return idx[tuple(q.T)]
        q=[at(1,1),at(0,1),at(0,0),at(1,0)]; T+=[np.stack([q[0],q[1],q[2]],1),np.stack([q[0],q[2],q[3]],1)]
    return fix(v,N,np.concatenate(T))
def run(k):
    m=fmesh(*JOB[k]); v,n,_=m
    # how deep in a fold each spot is, for the darker lines between the muscles
    cav=np.zeros(len(v))
    if k=="body":
        f=JOB[k][0]; cav=np.clip(np.maximum(1-f(v+n*.016)/.016,.8*(1-f(v+n*.040)/.040)),0,1)
    return k,m,cav
# ---- which bone moves what: the nearest bone, measured in "thicknesses" of that limb
SEG={"Hips":([((-.09,.90,-.04),(.09,.90,-.04)),((0,.90,-.04),(0,1.00,-.04))],.23),"Spine":([((-.07,1.10,-.04),(.07,1.10,-.04)),((0,1.05,-.04),(0,1.21,-.04))],.23),"Chest":([((-.20,1.38,-.04),(.20,1.38,-.04)),((-.20,1.56,-.06),(.20,1.56,-.06)),((0,1.28,-.04),(0,1.62,-.10))],.27),"Neck":([((0,1.71,.08),(0,1.76,.13))],.15),"Head":([((0,1.82,.18),(0,1.88,.20)),((0,1.84,.30),(0,1.77,.29))],.14)}
for s,n in((-1,"Left"),(1,"Right")):
    P=lambda c:mir(c,s); g=lambda k:BP[n+k]
    SEG.update({n+"Shoulder":([(P((.21,1.66,-.06)),P((.38,1.64,-.05)))],.16),n+"UpperArm":([(P((.545,1.58,-.03)),g("LowerArm"))],.170),n+"LowerArm":([(g("LowerArm"),g("Hand"))],.135),n+"Hand":([(g("Hand"),P(fr(.185,0,0))),(P(fr(.160,0,-.08)),P(fr(.160,0,.08)))],.085),
     n+"Fingers1":([(P(fr(.262,.006,z)),P(joints(z,L)[1])) for z,L,r in FING],.050),n+"Fingers2":([(P(fr(.225+L*.70,.036,z*1.08)),P(fr(.225+L*1.10+.03,.10,z*1.10))) for z,L,r in FING],.050),n+"Thumb":([(P(fr(.115,.050,.135)),P(TH[2]))],.056),
     n+"UpperLeg":([(P((.190,.80,-.03)),g("LowerLeg"))],.175),n+"LowerLeg":([(g("LowerLeg"),g("Foot"))],.105),n+"Foot":([(P((.300,.09,-.10)),P((.325,.07,.085)))],.080),n+"Toes":([(P((.325+(x-.325)*.85,.06,.175)),P((x,.045,z))) for x,z,r in TOES],.055)})
ALL=[b[0] for b in BO if b[0]!="Jaw"]
def weights(v,names=ALL,pw=7):
    D=np.stack([np.min([rc(v,a,b,0,0) for a,b in SEG[n][0]],0)/SEG[n][1] for n in names],1); w=1/np.maximum(D,.05)**pw
    for j,n in enumerate(names):
        if n.startswith("Left"): w[:,j]*=np.clip(.5-v[:,0]/.10,0,1)
        if n.startswith("Right"): w[:,j]*=np.clip(.5+v[:,0]/.10,0,1)
    o=np.argsort(-w,1)[:,:4]; ww=np.take_along_axis(w,o,1); ww/=ww.sum(1)[:,None]; ii=np.array([BI[n] for n in names])[o]
    if ii.shape[1]<4: k=4-ii.shape[1]; ii=np.pad(ii,((0,0),(0,k))); ww=np.pad(ww,((0,0),(0,k)))
    return ii,ww
def only(v,name): i=np.zeros((len(v),4),int); w=np.zeros((len(v),4)); i[:,0]=BI[name]; w[:,0]=1; return i,w
def shades(path):
    """Across: how deep in a fold. Up: 0 = plain colour, higher = paler belly and palms."""
    n=256; u=np.linspace(0,1,n)[None,:].repeat(n,0); a=np.clip((u-.20)/.34,0,1); a=a*a*(3-2*a); im=np.zeros((n,n,4),np.uint8); im[...,:3]=(34,34,41); im[...,3]=(a*225).astype(np.uint8); Image.fromarray(im).save(path)
if __name__=="__main__":
    out,png=sys.argv[1:3]; shades(png)
    with ProcessPoolExecutor(5) as ex: R={k:(m,c) for k,m,c in ex.map(run,JOB)}
    mats=["Hide","Eyes","Claws"]; mat={"body":"Hide","eyes":"Eyes","claws":"Claws"}
    A=[[] for _ in range(5)]; tri={m:[] for m in mats}; O=0
    for k,((v,n,t),cav) in R.items():
        if k=="eyes": bi,bw=only(v,"Head")
        else: bi,bw=weights(v)
        if k=="body": # the skull does not bend
            H=np.clip(1-(skull(v,sym(v))-.004)/.060,0,1)*np.clip((v[:,2]-.02)/.14,0,1); H=H*H*(3-2*H); bw=bw*(1-H[:,None]); i=np.argmin(bw,1); a=np.arange(len(v)); same=(bi==BI["Head"]); i=np.where(same.any(1),same.argmax(1),i); bw[a,i]=np.where(same.any(1),bw[a,i],0)+H; bi[a,i]=np.where(H>0,BI["Head"],bi[a,i]); bw/=bw.sum(1)[:,None]
        uv=np.stack([cav,np.zeros(len(v))+.5],1)
        for a,x in zip(A,(v,n,uv,bi,bw)): a.append(x)
        tri[mat[k]].append(t+O); O+=len(v); print(k,len(v),len(t))
    Vv,Nn,UV,BX,BW=map(np.concatenate,A); assert all(np.isfinite(x).all() for x in(Vv,Nn,UV,BW))
    Vv=Vv*SIZE
    with open(out,"wb") as f:
        h=json.dumps({"names":[b[0] for b in BO],"parents":[BI.get(b[1],-1) for b in BO],"pos":[float(c)*SIZE for b in BO for c in b[2]],"mats":mats}).encode(); f.write(struct.pack("<i",len(h))+h+struct.pack("<i",O))
        for a,ty in((Vv,"<f4"),(Nn,"<f4"),(UV,"<f4"),(BX,"<i4"),(BW,"<f4")): f.write(a.astype(ty).tobytes())
        for m in mats: T=np.concatenate(tri[m]); f.write(struct.pack("<i",T.size)+T.astype("<i4").tobytes())
    print("total",O,"height",Vv[:,1].max(),"width",Vv[:,0].max()*2)

"""Sculpts Pyro from scratch: a lean predator that only exists to fight. Long arms, clawed feet, no horns, no mouth.
The bones have the same names as those of the first brawler (make_brawler.py), so the same movements work. Uses the tools from make_character.py.
Usage: make_pyro.py <out.bin> <shades.png>"""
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
# ---- skeleton (x right, y up, z forward). He walks on his toes: the "Foot" bone runs from the raised heel down to the ball of the foot.
BO=[("Hips",None,(0,1.12,-.05)),("Spine","Hips",(0,1.30,-.05)),("Chest","Spine",(0,1.54,-.04)),("Neck","Chest",(0,1.95,.03)),("Head","Neck",(0,2.10,.12)),("Jaw","Head",(0,2.12,.18))]
S,E,W=V(.385,1.80,-.03),V(.735,1.385,-.06),V(1.06,.985,.0)
SIZE=1.12   # everything below is in the sizes he was sculpted in; he is written out this much bigger (K in BuildPyro)
AD=(W-E)/np.linalg.norm(W-E); AZ=V(0,0,1)-AD*AD[2]; AZ/=np.linalg.norm(AZ); AN=np.cross(AZ,AD); AN=AN if AN[1]<0 else -AN   # along the arm, towards the thumb, out of the palm
fr=lambda a,n,z:tuple(W+a*AD+n*AN+z*AZ)
mir=lambda c,s:(c[0]*s,c[1],c[2])
HP,KN,AK,TO=(.150,1.06,-.03),(.225,.665,.075),(.240,.285,-.165),(.265,.075,.035)
for s,n in((-1,"Left"),(1,"Right")):
    P=lambda c:mir(c,s)
    BO+=[(n+"Shoulder","Chest",P((.10,1.84,-.02))),(n+"UpperArm",n+"Shoulder",P(S)),(n+"LowerArm",n+"UpperArm",P(E)),(n+"Hand",n+"LowerArm",P(W)),
     (n+"Fingers1",n+"Hand",P(fr(.185,.0,0))),(n+"Fingers2",n+"Fingers1",P(fr(.325,.022,0))),(n+"Thumb",n+"Hand",P(fr(.06,.02,.075))),
     (n+"UpperLeg","Hips",P(HP)),(n+"LowerLeg",n+"UpperLeg",P(KN)),(n+"Foot",n+"LowerLeg",P(AK)),(n+"Toes",n+"Foot",P(TO))]
BI={b[0]:i for i,b in enumerate(BO)}; BP={b[0]:b[2] for b in BO}
# ---- the sculpture
FING=((.066,.200,.0285),(.022,.228,.030),(-.023,.218,.029),(-.066,.180,.0265))
def joints(z,L): return fr(.170,.0,z*.95),fr(.175+L*.62,.022,z*1.16),fr(.175+L*1.12,.075,z*1.22)
def fingers(q):
    d=None
    for z,L,r in FING:
        a,b,c=joints(z,L); e=smin(rc(q,a,b,r,r*.90),rc(q,b,c,r*.95,r*.72),.010); e=smin(e,ell(q,b,(r*1.12,)*3),.012); e=smin(e,ell(q,fr(.180,-.012,z),(r*1.22,)*3),.016)
        d=e if d is None else smin(d,e,.006)
    return d
TH=(fr(.045,.018,.060),fr(.130,.050,.118),fr(.220,.085,.128))
def hand(q):
    h=oell(q,fr(.100,0,0),(.112,.040,.086),AD,AN); h=smin(h,rc(q,fr(-.03,0,0),fr(.05,0,0),.046,.046),.035)
    h=smin(h,oell(q,fr(.070,.026,.050),(.070,.028,.036),AD,AN),.02); h=smin(h,fingers(q),.014); return smin(h,chain(q,TH,(.037,.031,.024),.010),.02)
def arm(q):
    u=(E-S)/np.linalg.norm(E-S); m=lambda t:S+(E-S)*t; f=lambda t:E+(W-E)*t; N=V(-.76,-.65,0)
    d=rc(q,S,E,.082,.060)
    d=smin(d,oell(q,m(.50)+V(0,0,.045)+N*.014,(.185,.066,.062),u,(0,0,1)),.012)         # biceps
    d=smin(d,oell(q,m(.46)+V(0,0,-.050)-N*.012,(.215,.070,.066),u,(0,0,1)),.012)        # triceps
    d=smin(d,oell(q,m(.76)-N*.040,(.12,.034,.040),u,N),.02)
    a=rc(q,E,W,.066,.043)
    a=smin(a,oell(q,f(.27)-N*.026+V(0,0,.026),(.215,.066,.064),AD,N),.012); a=smin(a,oell(q,f(.30)+N*.028-V(0,0,.018),(.205,.060,.064),AD,N),.012)
    a=smin(a,rc(q,f(.45)+N*.012,f(.98)+N*.020,.024,.013),.012)                              # tendon to the palm
    d=smin(d,a,.03); d=smin(d,ell(q,E+V(.012,.0,-.050),(.040,.040,.038)),.025)
    return smin(d,hand(q),.025)
def torso(p,q):
    d=ell(p,(0,1.635,-.025),(.255,.315,.205)); d=smin(d,ell(p,(0,1.32,-.045),(.150,.25,.118)),.075); d=smin(d,ell(p,(0,1.105,-.05),(.190,.125,.140)),.06)
    d=smin(d,oell(q,(.220,1.60,-.085),(.285,.085,.110),(-.34,-1,0),(1,0,0)),.022)              # lats, a long narrow V
    d=smin(d,ell(q,(.130,1.83,-.130),(.190,.130,.105)),.05); d=smin(d,rc(q,(.035,2.00,-.03),(.33,1.86,-.045),.092,.070),.035)   # upper back and traps
    d=smin(d,oell(q,(.050,1.42,-.150),(.30,.042,.046),(0,1,.02),(1,0,0)),.014)                # along the spine
    d=smin(d,oell(q,(.160,1.72,-.205),(.145,.080,.046),(.45,1,.12),(1,0,0)),.014)              # shoulder blades
    d=smin(d,oell(q,(.140,1.735,.125),(.170,.098,.070),(1,.22,-.32),(0,1,0)),.014)             # pecs
    d=smin(d,oell(q,(.062,1.575,.138),(.10,.050,.045),(.25,1,0),(1,0,0)),.018)
    for y,z,w,h in((1.490,.108,.050,.040),(1.402,.092,.048,.040),(1.314,.083,.045,.040)): d=smin(d,ell(q,(.050,y,z),(w,h,.036)),.006)
    d=smin(d,ell(q,(.036,1.205,.073),(.042,.070,.032)),.014)
    for x,y,z in((.215,1.595,.085),(.206,1.540,.082),(.192,1.485,.078),(.176,1.432,.070)): d=smin(d,oell(q,(x,y,z),(.085,.019,.040),(.62,.42,-.66),(0,1,0)),.008)   # ribs
    return smin(d,oell(q,(.142,1.27,.030),(.145,.042,.070),(.12,1,0),(1,0,0)),.018)            # obliques
def delt(q):
    d=ell(q,(.418,1.805,-.030),(.110,.150,.092)); d=smin(d,oell(q,(.392,1.775,.055),(.150,.062,.050),(.55,-1,0),(1,0,0)),.010); return smin(d,oell(q,(.398,1.775,-.110),(.145,.060,.050),(.55,-1,0),(1,0,0)),.010)
TOES=((.150,.262,.040),(.272,.305,.043),(.390,.250,.039))
def leg(q):
    K,A,B=V(*KN),V(*AK),V(*TO); d=rc(q,(.150,1.03,-.03),KN,.138,.072)
    d=smin(d,oell(q,(.135,.790,.040),(.160,.064,.064),(.30,-1,.18),(1,0,0)),.010); d=smin(d,oell(q,(.258,.840,.034),(.215,.074,.076),(.06,-1,.18),(1,0,0)),.010); d=smin(d,oell(q,(.194,.880,.086),(.220,.060,.056),(.18,-1,.10),(1,0,0)),.010)
    d=smin(d,oell(q,(.195,.860,-.090),(.225,.098,.076),(.16,-1,.40),(1,0,0)),.022); d=smin(d,ell(q,(.150,1.070,-.075),(.110,.130,.080)),.05)
    d=smin(d,ell(q,K+V(.002,.005,.040),(.046,.056,.034)),.018)
    h=(A-K)/np.linalg.norm(A-K); g=lambda t:K+(A-K)*t; k=np.cross(h,V(1,0,0)); k=k if k[2]<0 else -k
    s=rc(q,K,A,.062,.036); s=smin(s,oell(q,g(.30)+k*.046-V(.026,0,0),(.160,.052,.062),h,(1,0,0)),.010); s=smin(s,oell(q,g(.28)+k*.044+V(.030,0,0),(.150,.050,.060),h,(1,0,0)),.010)
    s=smin(s,rc(q,g(.55)+k*.050,A+k*.030,.022,.018),.014); s=smin(s,ell(q,A+V(0,.012,-.026),(.036,.044,.040)),.018)             # the long tendon and the heel
    f=smin(rc(q,A,B,.040,.050),rc(q,A+V(0,-.02,.012),B+V(0,.022,.030),.032,.036),.015); f=smin(f,ell(q,(.268,.062,.045),(.088,.052,.068)),.02)
    for x,z,r in TOES: f=smin(f,chain(q,((.268+(x-.268)*.45,.070,.060),(.268+(x-.268)*.85,.088,.060+(z-.06)*.52),(x,.046,z)),(r*1.05,r,r*.86),.012),.010)
    f=smin(f,chain(q,((.255,.075,.0),(.225,.060,-.070),(.212,.040,-.115)),(.036,.029,.024),.01),.012)                                    # a toe at the back, for grip
    return smax(smin(smin(d,s,.03),f,.02),-q[:,1],.010)
def skull(p,q):
    d=ell(p,(0,2.205,.115),(.112,.108,.170)); d=smin(d,rc(p,(0,2.215,.06),(0,2.200,-.085),.092,.050),.04)                              # long and narrow, swept back
    d=smin(d,rc(p,(0,2.170,.205),(0,2.085,.300),.088,.042),.035)                                                                       # the face is a closed wedge
    d=smin(d,rc(q,(.080,2.165,.150),(.030,2.075,.288),.036,.026),.018)                                                               # edge of the cheek
    d=smin(d,rc(q,(.0,2.222,.292),(.088,2.240,.200),.020,.012),.014); d=smin(d,rc(p,(0,2.24,.285),(0,2.10,.338),.014,.016),.018)       # brow, and a keel down the middle
    return smax(d,-oell(q,(.052,2.183,.288),(.050,.015,.036),(1,.40,-.72),(0,1,0)),.008)                                                # where the eyes sit
def neck(p,q): d=rc(p,(0,1.92,-.02),(0,2.13,.075),.112,.080); return smin(d,chain(q,((.105,1.93,.06),(.062,2.02,.085),(.070,2.13,.085)),(.028,.026,.024),.01),.014)
def head(p,q): return smin(skull(p,q),neck(p,q),.03)
def body(p):
    q=sym(p); d=torso(p,q); d=smin(d,delt(q),.022); d=smin(d,arm(q),.024); d=smin(d,leg(q),.045); d=smin(d,ell(p,(0,1.035,-.080),(.120,.120,.090)),.05); return smin(d,head(p,q),.035)
# ---- hard plates, grown where he hits and gets hit
def face(p):
    q=sym(p); d=abs(skull(p,q)-.006)-.007; lim=smax(.145+.55*abs(p[:,1]-2.17)-p[:,2],p[:,1]-2.300,.01)
    d=smax(d,lim,.006); return smax(d,-oell(q,(.054,2.183,.290),(.052,.0125,.070),(1,.40,-.72),(0,1,0)),.004)
def crown(p):
    d=None
    for y,z,L in((2.302,.120,.085),(2.298,.025,.080),(2.282,-.060,.070)): e=oell(p,(0,y,z),(L,.024,.034),(0,-.02-.12*(.12-z)/.18,-1),(0,1,0)); d=e if d is None else mn(d,e)
    return d
def spines(p):
    d=None
    for i in range(11):
        t=i/11; y=2.02-.86*t; z=-.118-.128*np.sin(np.pi*min(1,.10+t*.95))**.8+(.045*t); L=.070-.022*t; e=oell(p,(0,y,z),(L,.030-.008*t,.030),(0,-1,-.42),(1,0,0)); d=e if d is None else mn(d,e)
    return d
def rump(p,q):
    d=None; B=smin(torso(p,q),smin(leg(q),ell(p,(0,1.035,-.080),(.120,.120,.090)),.05),.045)
    for i in range(3):
        y=1.150-.075*i; w=.150-.034*i; e=smax(abs(B-.008-.010*np.clip((y+.05-p[:,1])/.10,0,1))-.009,smax(abs(p[:,1]-y+.35*q[:,0])-.048,q[:,0]-w,.014),.007); e=smax(e,p[:,2]+.07,.01); d=e if d is None else mn(d,e)
    return d
def guard(q):
    """Forearm: a plate on the outside, running out into a blade at the elbow."""
    f=lambda t:E+(W-E)*t; N=V(.76,.65,0); a=arm(q); t=(q-E)@AD/np.linalg.norm(W-E); side=(q-E-np.outer((q-E)@AD,AD))@N
    d=smax(smax(abs(a-.007)-.009,abs(t-.50)-.40+.9*abs((q-E)@AZ),.008),.020-side,.006); b=chain(q,(f(.22)+N*.062,f(-.02)+N*.074-V(0,0,.030),f(-.36)+N*.066-V(0,0,.070)),(.026,.025,.004),.01)
    return smin(d,b,.016)
def shin(q):
    K,A=V(*KN),V(*AK); h=(A-K); L=np.linalg.norm(h); h/=L; t=(q-K)@h/L; k=np.cross(h,V(1,0,0)); k=k if k[2]>0 else -k; side=(q-K-np.outer((q-K)@h,h))@k
    d=smax(smax(abs(leg(q)-.006)-.009,abs(t-.36)-.44+1.3*abs(q[:,0]-.232),.008),.012-side,.006); return smin(d,oell(q,K+V(0,.045,.066),(.075,.030,.040),(0,1,.18),(0,0,1)),.014)
def pauldron(q):
    """Three overlapping scales over the top of the shoulder; each one lifts off a little towards its lower edge."""
    r=q-V(.405,1.775,-.035); a=np.arccos(np.clip(r@V(.50,.866,0)/np.maximum(np.linalg.norm(r,axis=1),1e-6),-1,1)); side=np.arctan2(r[:,2],r@V(.866,-.50,0)); D=smin(delt(q),arm(q),.03); d=None
    for i in range(3):
        lo,hi=-.30+.36*i,.22+.36*i; t=np.clip((r@V(.866,-.50,0)/.13-lo)/(hi-lo),0,1); x=r@V(.866,-.50,0); e=smax(abs(D-.008-.016*t)-.009,smax(abs(x-.13*(lo+hi)/2)-.13*(hi-lo)/2+.45*abs(r[:,2])**1.0*.35,abs(r[:,2])-.100+.010*i,.016),.007)
        d=e if d is None else mn(d,smax(e,r@V(.50,.866,0)*-1+.0,.01))
    return smax(d,.02-r@V(.50,.866,0),.01)
def knuckles(q):
    d=None
    for z,L,r in FING: e=oell(q,fr(.172,-.034,z*1.02),(.046,.020,r*.92),AD,AN); d=e if d is None else mn(d,e)
    return d
def plates(p): q=sym(p); return mn(mn(mn(crown(p),rump(p,q)),mn(spines(p),pauldron(q))),mn(mn(guard(q),knuckles(q)),shin(q)))
def eyes(p): return oell(sym(p),(.054,2.183,.279),(.050,.0105,.022),(1,.40,-.72),(0,1,0))
def claws(p):
    q=sym(p); d=None
    for z,L,r in FING:
        a,b,c=joints(z,L); e=chain(q,(c,fr(.175+L*1.12+.075,.118,z*1.26),fr(.175+L*1.12+.118,.200,z*1.28)),(r*.74,r*.58,.005),.006); d=e if d is None else mn(d,e)
    d=mn(d,chain(q,(TH[2],fr(.285,.125,.130),fr(.320,.185,.124)),(.022,.016,.005),.006))
    for x,z,r in TOES: d=mn(d,chain(q,((x,.050,z+.012),(x+(x-.268)*.10,.052,z+.062),(x+(x-.268)*.16,.010,z+.108)),(r*.66,r*.52,.005),.006))
    d=mn(d,chain(q,((.212,.042,-.122),(.206,.040,-.155),(.202,.008,-.185)),(.017,.013,.002),.006)); return smax(d,-q[:,1],.003)
JOB={"body":(body,(-1.50,-.02,-.36),(1.50,2.36,.42),.0115),"plates":(plates,(-1.50,.10,-.36),(1.50,2.36,.40),.0066),"face":(face,(-.17,2.00,.08),(.17,2.34,.38),.0042),"eyes":(eyes,(-.13,2.13,.20),(.13,2.24,.34),.0055),"claws":(claws,(-1.60,-.02,-.22),(1.60,.98,.46),.0056)}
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
    if k in("body","plates"):
        f=JOB[k][0]; cav=np.clip(np.maximum(1-f(v+n*.016)/.016,.8*(1-f(v+n*.040)/.040)),0,1)
    return k,m,cav
# ---- which bone moves what: the nearest bone, measured in "thicknesses" of that limb
SEG={"Hips":([((-.07,1.10,-.05),(.07,1.10,-.05)),((0,1.10,-.05),(0,1.22,-.05))],.17),"Spine":([((-.05,1.34,-.04),(.05,1.34,-.04)),((0,1.28,-.05),(0,1.47,-.04))],.16),"Chest":([((-.15,1.64,-.04),(.15,1.64,-.04)),((-.16,1.78,-.03),(.16,1.78,-.03)),((0,1.54,-.04),(0,1.86,-.05))],.19),"Neck":([((0,1.97,.02),(0,2.08,.06))],.115),"Head":([((0,2.17,.12),(0,2.22,.10)),((0,2.16,.24),(0,2.12,.28)),((0,2.2,-.05),(0,2.2,.1))],.12)}
for s,n in((-1,"Left"),(1,"Right")):
    P=lambda c:mir(c,s); g=lambda k:BP[n+k]
    SEG.update({n+"Shoulder":([(P((.16,1.86,-.05)),P((.30,1.83,-.04)))],.11),n+"UpperArm":([(P((.415,1.77,-.03)),g("LowerArm"))],.105),n+"LowerArm":([(g("LowerArm"),g("Hand"))],.085),n+"Hand":([(g("Hand"),P(fr(.145,0,0))),(P(fr(.125,0,-.05)),P(fr(.125,0,.05)))],.055),
     n+"Fingers1":([(P(fr(.205,.005,z)),P(joints(z,L)[1])) for z,L,r in FING],.032),n+"Fingers2":([(P(fr(.175+L*.68,.028,z*1.16)),P(fr(.175+L*1.12+.05,.10,z*1.22))) for z,L,r in FING],.032),n+"Thumb":([(P(fr(.085,.032,.090)),P(TH[2]))],.036),
     n+"UpperLeg":([(P((.150,.98,-.03)),g("LowerLeg"))],.125),n+"LowerLeg":([(g("LowerLeg"),g("Foot"))],.075),n+"Foot":([(g("Foot"),P((.262,.10,.0))),(P((.262,.10,.0)),P((.21,.05,-.13)))],.055),n+"Toes":([(P((.268+(x-.268)*.6,.07,.10)),P((x,.04,z+.05))) for x,z,r in TOES],.045)})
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
    with ProcessPoolExecutor(4) as ex: R={k:(m,c) for k,m,c in ex.map(run,JOB)}
    mats=["Hide","Plate","Eyes","Claws"]; mat={"body":"Hide","plates":"Plate","face":"Plate","eyes":"Eyes","claws":"Claws"}
    A=[[] for _ in range(5)]; tri={m:[] for m in mats}; O=0
    for k,((v,n,t),cav) in R.items():
        if k in("eyes","face"): bi,bw=only(v,"Head")
        else: bi,bw=weights(v)
        if k in("body","plates"): # the skull does not bend
            H=np.clip((v[:,1]-2.055+.45*np.clip(v[:,2]-.08,0,.2))/.09,0,1); H=H*H*(3-2*H); bw=bw*(1-H[:,None]); i=np.argmin(bw,1); a=np.arange(len(v)); same=(bi==BI["Head"]); has=same.any(1); i=np.where(has,same.argmax(1),i); bw[a,i]=np.where(has,bw[a,i],0)+H; bi[a,i]=np.where(H>0,BI["Head"],bi[a,i]); bw/=bw.sum(1)[:,None]
        if k=="plates": # so do the plates on the elbow blade: they go with the lower arm
            u=(sym(v)-E)@AD; el=(sym(v)[:,0]>.55)&(v[:,1]>1.0)&(guard(sym(v))<.01)
            for s,n_ in((-1,"Left"),(1,"Right")): m=el&(v[:,0]*s>0); bi[m]=0; bw[m]=0; bi[m,0]=BI[n_+"LowerArm"]; bw[m,0]=1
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

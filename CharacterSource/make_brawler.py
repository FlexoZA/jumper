"""Sculpts the brawler from scratch: a big, dark grey, muscular creature. Uses the tools from make_character.py.
Usage: make_brawler.py <out.bin> <shades.png>"""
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
BO=[("Hips",None,(0,1.17,-.05)),("Spine","Hips",(0,1.36,-.05)),("Chest","Spine",(0,1.62,-.04)),("Neck","Chest",(0,2.10,.06)),("Head","Neck",(0,2.24,.17)),("Jaw","Head",(0,2.27,.20))]
S,E,W=V(.54,1.98,-.03),V(.90,1.56,-.05),V(1.20,1.21,.0)
AD=(W-E)/np.linalg.norm(W-E); AZ=V(0,0,1)-AD*AD[2]; AZ/=np.linalg.norm(AZ); AN=np.cross(AZ,AD); AN=AN if AN[1]<0 else -AN   # along the arm, towards the thumb, out of the palm
fr=lambda a,n,z:tuple(W+a*AD+n*AN+z*AZ)
HS=1.30; fs=lambda a,n,z:fr(a*HS,n*HS,z*HS)                                                  # his hands are this much bigger
big=lambda f,q:f(W+(q-W)/HS)*HS
mir=lambda c,s:(c[0]*s,c[1],c[2])
for s,n in((-1,"Left"),(1,"Right")):
    P=lambda c:mir(c,s)
    BO+=[(n+"Shoulder","Chest",P((.14,2.0,-.02))),(n+"UpperArm",n+"Shoulder",P(S)),(n+"LowerArm",n+"UpperArm",P(E)),(n+"Hand",n+"LowerArm",P(W)),
     (n+"Fingers1",n+"Hand",P(fs(.205,.0,0))),(n+"Fingers2",n+"Fingers1",P(fs(.305,.022,0))),(n+"Thumb",n+"Hand",P(fs(.07,.02,.10))),
     (n+"UpperLeg","Hips",P((.20,1.08,-.03))),(n+"LowerLeg",n+"UpperLeg",P((.27,.61,.03))),(n+"Foot",n+"LowerLeg",P((.29,.15,-.05))),(n+"Toes",n+"Foot",P((.32,.05,.15)))]
BI={b[0]:i for i,b in enumerate(BO)}; BP={b[0]:b[2] for b in BO}
# ---- the sculpture
FING=((.080,.150,.043),(.027,.170,.045),(-.027,.163,.044),(-.079,.135,.040))
def fingers(q):
    d=None
    for z,L,r in FING:
        a,b,c=fr(.185,.0,z*.95),fr(.20+L*.62,.020,z*1.10),fr(.20+L*1.12,.075,z*1.10); e=smin(rc(q,a,b,r,r*.95),rc(q,b,c,r*.97,r*.80),.012); e=smin(e,ell(q,fr(.195,-.016,z),(r*1.05,)*3),.02)
        d=e if d is None else smin(d,e,.007)
    return d
def thumb(q): return chain(q,(fr(.05,.02,.075),fr(.125,.045,.135),fr(.215,.075,.150)),(.055,.047,.036),.012)
def hand(q):
    h=oell(q,fr(.115,0,0),(.125,.056,.115),AD,AN); h=smin(h,rc(q,fr(-.03,0,0),fr(.05,0,0),.075,.072),.04)
    h=smin(h,oell(q,fr(.085,.035,.065),(.085,.040,.050),AD,AN),.025); h=smin(h,fingers(q),.018); return smin(h,thumb(q),.025)
def arm(q):
    u=(E-S)/np.linalg.norm(E-S); m=lambda t:S+(E-S)*t; f=lambda t:E+(W-E)*t; N=V(-.76,-.65,0)
    d=rc(q,S,E,.135,.105)
    d=smin(d,oell(q,m(.52)+V(0,0,.075)+N*.02,(.185,.118,.112),u,(0,0,1)),.018)          # biceps
    d=smin(d,oell(q,m(.50)+V(0,0,-.085)-N*.02,(.23,.125,.118),u,(0,0,1)),.018)          # triceps
    d=smin(d,oell(q,m(.74)-N*.075,(.13,.06,.07),u,N),.03)                                   # brachialis
    a=rc(q,E,W,.125,.098)
    a=smin(a,oell(q,f(.30)-N*.05+V(0,0,.045),(.24,.130,.120),AD,N),.018)                    # outer forearm
    a=smin(a,oell(q,f(.32)+N*.05-V(0,0,.03),(.23,.118,.125),AD,N),.018)                      # inner forearm
    d=smin(d,a,.05); d=smin(d,ell(q,E+V(.03,.0,-.09),(.06,.06,.055)),.04)                   # elbow
    return smin(d,big(hand,q),.035)
def torso(p,q):
    d=ell(p,(0,1.77,-.03),(.40,.38,.285)); d=smin(d,ell(p,(0,1.40,-.04),(.285,.30,.215)),.10); d=smin(d,ell(p,(0,1.15,-.05),(.30,.17,.225)),.08)
    d=smin(d,oell(q,(.375,1.70,-.13),(.34,.16,.17),(-.30,-1,0),(1,0,0)),.03)                   # lats
    d=smin(d,ell(q,(.20,2.02,-.18),(.28,.18,.16)),.08)                                       # upper back
    d=smin(d,rc(q,(.05,2.19,-.06),(.44,2.07,-.06),.150,.125),.05)                           # traps
    d=smin(d,oell(q,(.078,1.52,-.245),(.33,.075,.075),(0,1,.02),(1,0,0)),.02)                 # along the spine
    d=smin(d,oell(q,(.245,1.86,-.285),(.17,.125,.07),(.45,1,.12),(1,0,0)),.018); d=smin(d,oell(q,(.095,1.98,-.300),(.22,.085,.07),(.25,1,.1),(1,0,0)),.018)   # shoulder blades
    d=smin(d,oell(q,(.215,1.875,.185),(.235,.150,.115),(1,.16,-.28),(0,1,0)),.022)           # pecs
    for y,z,w,h in((1.632,.212,.084,.058),(1.505,.205,.082,.056),(1.385,.184,.078,.054)): d=smin(d,ell(q,(.084,y,z),(w,h,.062)),.009)
    d=smin(d,ell(q,(.066,1.235,.135),(.072,.085,.055)),.02)
    for i,(x,y,z) in enumerate(((.345,1.665,.10),(.325,1.590,.105),(.300,1.515,.105))): d=smin(d,oell(q,(x,y,z),(.090,.034,.055),(.55,.35,-.75),(0,1,0)),.012)   # serratus
    d=smin(d,oell(q,(.235,1.36,.06),(.15,.075,.11),(.1,1,0),(1,0,0)),.03)                    # obliques
    return d
def delt(q):
    d=ell(q,(.590,1.995,-.035),(.190,.225,.145)); d=smin(d,oell(q,(.545,1.960,.100),(.21,.105,.085),(.45,-1,0),(1,0,0)),.012); return smin(d,oell(q,(.555,1.960,-.17),(.20,.10,.085),(.45,-1,0),(1,0,0)),.012)
def leg(q):
    d=rc(q,(.19,1.05,-.04),(.27,.62,.015),.185,.115)
    d=smin(d,oell(q,(.172,.775,.085),(.165,.090,.085),(.18,-1,.02),(1,0,0)),.012); d=smin(d,oell(q,(.318,.81,.070),(.20,.095,.095),(.05,-1,0),(1,0,0)),.012); d=smin(d,oell(q,(.245,.88,.115),(.23,.075,.085),(.12,-1,-.02),(1,0,0)),.012)      # front of the thigh
    d=smin(d,oell(q,(.24,.85,-.14),(.24,.13,.09),(.1,-1,.1),(1,0,0)),.035); d=smin(d,ell(q,(.15,1.10,-.19),(.155,.15,.11)),.04)                                # back of the thigh, seat
    d=smin(d,ell(q,(.272,.61,.095),(.068,.075,.05)),.025)                                                                                                       # kneecap
    s=rc(q,(.27,.60,.01),(.29,.16,-.05),.110,.080); s=smin(s,oell(q,(.226,.43,-.080),(.17,.088,.105),(.02,-1,.02),(1,0,0)),.012); s=smin(s,oell(q,(.346,.45,-.070),(.17,.085,.098),(.0,-1,.02),(1,0,0)),.012)
    d=smin(d,s,.05); f=rc(q,(.29,.095,-.12),(.32,.085,.10),.095,.100); f=smin(f,rc(q,(.29,.17,-.05),(.315,.10,.10),.085,.085),.05)
    for x0,x1,z,r in((.255,.235,.285,.058),(.325,.335,.315,.054),(.390,.425,.265,.049)): f=smin(f,rc(q,(x0,.07,.13),(x1,.052,z),r*1.1,r),.014)
    return smax(smin(d,f,.04),-q[:,1],.015)
MY=lambda q:2.238-.35*q[:,0]**2*4+0*q[:,2]                                                    # height of the mouth
def head(p,q):
    d=ell(p,(0,2.375,.155),(.150,.165,.175))
    d=smin(d,rc(p,(0,2.06,-.02),(0,2.24,.12),.185,.150),.07)                                 # neck
    d=smin(d,ell(q,(.095,2.300,.235),(.075,.055,.085)),.03)                                   # cheekbones
    d=smin(d,rc(p,(0,2.29,.27),(0,2.275,.305),.085,.070),.03)                                 # muzzle
    j=ell(p,(0,2.195,.235),(.150,.075,.150)); j=smin(j,rc(q,(.125,2.235,.12),(.075,2.175,.29),.062,.058),.03); j=smin(j,ell(p,(0,2.180,.355),(.075,.052,.040)),.03)
    d=smin(d,j,.03)
    d=smin(d,rc(q,(0,2.384,.308),(.118,2.428,.222),.046,.042),.016)                           # brow
    d=smin(d,rc(q,(.012,2.385,.330),(.055,2.392,.315),.020,.022),.012)                        # frown
    d=smin(d,ell(q,(.022,2.305,.378),(.030,.024,.024)),.012); d=smin(d,rc(p,(0,2.37,.315),(0,2.32,.375),.022,.026),.02)   # broad flat nose
    d=smax(d,-ell(q,(.022,2.293,.398),(.010,.008,.014)),.006)                                  # nostrils
    d=smax(d,-oell(q,(.068,2.343,.316),(.042,.018,.040),(1,.36,-.35),(0,1,0)),.012)           # eye sockets
    m=np.sqrt((q[:,0]/.112)**2+((p[:,2]-.27)/.125)**2)-1; d=smax(d,-mx(m*.1,abs(p[:,1]-MY(q))-.0135),.008)   # mouth, a little open
    e=chain(q,((.140,2.345,.13),(.195,2.375,.095),(.250,2.405,.055)),(.034,.026,.006),.01); e=smax(e,-ell(q,(.190,2.368,.125),(.045,.014,.020)),.008)
    return smin(d,e,.015)                                                                      # ears
def body(p):
    q=sym(p); d=torso(p,q); d=smin(d,delt(q),.030); d=smin(d,arm(q),.035); d=smin(d,leg(q),.045); return smin(d,head(p,q),.05)
def horn(p):
    q=sym(p); d=chain(q,((.085,2.480,.17),(.135,2.545,.175),(.180,2.600,.215),(.190,2.640,.275)),(.046,.038,.026,.006),.02); t=(q-V(.085,2.48,.17))@V(.55,.75,.3)
    return d+.0025*np.sin(t*165)
def teeth(p):
    q=sym(p); d=chain(q,((.074,2.205,.335),(.083,2.255,.362),(.078,2.318,.362)),(.021,.0185,.004),.01)     # tusks
    y=MY(q)
    for x,z in((.017,.372),(.047,.360)): d=mn(d,rc(q,(x,2.222,z-.012),(x,2.244,z-.010),.0135,.008))
    for x,z in((.017,.366),(.050,.352)): d=mn(d,rc(q,(x,2.262,z-.010),(x,2.232,z-.010),.013,.005))
    return d
def eyes(p): return oell(sym(p),(.067,2.341,.302),(.030,.0125,.024),(1,.38,-.35),(0,1,0))
def claws(q):
    d=None
    for z,L,r in FING: e=oell(q,fr(.20+L*1.17,.060,z*1.10),(r*.72,r*.42,r*.66),V(*fr(.20+L*1.12,.075,z))-V(*fr(.20+L*.62,.020,z)),AN); d=e if d is None else mn(d,e)
    return mn(d,oell(q,fr(.232,.068,.158),(.030,.018,.027),AD,AN))
def nails(p):
    q=sym(p); d=big(claws,q)
    for x1,z,r in((.235,.285,.058),(.335,.315,.054),(.425,.265,.049)): d=mn(d,ell(q,(x1,.068,z+r*.72),(r*.62,r*.42,r*.62)))
    return smax(d,-q[:,1],.004)
def cloth(p):
    q=sym(p); d=mn(smin(torso(p,q),leg(q),.045)-.024,rc(q,(.19,1.05,-.04),(.27,.62,.015),.222,.200)); a=np.arctan2(q[:,0]-.23,p[:,2])
    hem=.735+.030*abs(((a*2.55+.3*np.sign(p[:,0]))%2)-1)+.018*np.sin(a*7+p[:,0]*5)
    return smax(smax(d,hem-p[:,1],.006),p[:,1]-1.235,.006)
def belt(p):
    q=sym(p); d=torso(p,q)-.034; return smax(smax(d,abs(p[:,1]-1.225)-.047,.010),-(torso(p,q)-.002),.004)
def straps(p):
    q=sym(p); t=(q-W)@AD; a=arm(q)-.016; g=.006*np.sin(t*2*np.pi/.045); return mx(smax(a+g,abs(t+.095)-.072,.008),.9-q[:,0])
def metal(p):
    q=sym(p); z=torso(p,q); b=smax(abs(z-.038)-.012,ell(p,(0,1.225,.17),(.088,.070,.2)),.008); b=smax(b,-ell(p,(0,1.225,.17),(.046,.032,.3)),.006); return mx(b,-p[:,2])
JOB={"body":(body,(-1.74,-.02,-.46),(1.74,2.62,.46),.0145),"horn":(horn,(-.24,2.40,.08),(.24,2.68,.32),.009),"teeth":(teeth,(-.13,2.16,.24),(.13,2.35,.42),.0058),"eyes":(eyes,(-.13,2.31,.24),(.13,2.39,.35),.0065),
 "nails":(nails,(-1.74,-.02,-.20),(1.74,1.12,.42),.0100),"cloth":(cloth,(-.50,.66,-.36),(.50,1.27,.30),.017),"belt":(belt,(-.42,1.15,-.36),(.42,1.30,.26),.015),"straps":(straps,(-1.36,1.08,-.19),(1.36,1.50,.19),.0125),"metal":(metal,(-.12,1.13,.0),(.12,1.32,.30),.008)}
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
    if k in("body","cloth","straps","horn"):
        f=JOB[k][0]; cav=np.clip(np.maximum(1-f(v+n*.022)/.022,.8*(1-f(v+n*.055)/.055)),0,1)
    return k,m,cav
# ---- which bone moves what: the nearest bone, measured in "thicknesses" of that limb
SEG={"Hips":([((-.10,1.15,-.05),(.10,1.15,-.05)),((0,1.15,-.05),(0,1.28,-.05))],.24),"Spine":([((-.08,1.40,-.04),(.08,1.40,-.04)),((0,1.34,-.05),(0,1.54,-.04))],.25),"Chest":([((-.22,1.75,-.04),(.22,1.75,-.04)),((-.24,1.90,-.02),(.24,1.90,-.02)),((0,1.62,-.04),(0,2.0,-.05))],.27),"Neck":([((0,2.12,.05),(0,2.2,.12))],.18),"Head":([((0,2.30,.17),(0,2.42,.16)),((0,2.32,.3),(0,2.33,.3))],.15)}
for s,n in((-1,"Left"),(1,"Right")):
    P=lambda c:mir(c,s); g=lambda k:BP[n+k]
    SEG.update({n+"Shoulder":([(P((.20,2.05,-.06)),P((.42,2.01,-.05)))],.17),n+"UpperArm":([(P((.58,1.95,-.03)),g("LowerArm"))],.17),n+"LowerArm":([(g("LowerArm"),g("Hand"))],.14),n+"Hand":([(g("Hand"),P(fs(.16,0,0))),(P(fs(.14,0,-.06)),P(fs(.14,0,.06)))],.08),
     n+"Fingers1":([(P(fs(.225,.005,z)),P(fs(.20+L*.60,.020,z*1.1))) for z,L,r in FING],.045),n+"Fingers2":([(P(fs(.20+L*.66,.022,z*1.1)),P(fs(.20+L*1.12,.075,z*1.1))) for z,L,r in FING],.045),n+"Thumb":([(P(fs(.10,.035,.115)),P(fs(.215,.075,.150)))],.05),
     n+"UpperLeg":([(P((.20,.99,-.03)),g("LowerLeg"))],.18),n+"LowerLeg":([(g("LowerLeg"),g("Foot"))],.12),n+"Foot":([(g("Foot"),P((.31,.08,.08))),(P((.29,.09,-.12)),P((.31,.08,.08)))],.09),n+"Toes":([(P((x0,.06,.18)),P((x1,.05,.30))) for x0,x1 in((.25,.235),(.33,.335),(.40,.425))],.055)})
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
    n=256; u=np.linspace(0,1,n)[None,:].repeat(n,0); a=np.clip((u-.20)/.36,0,1); a=a*a*(3-2*a); im=np.zeros((n,n,4),np.uint8); im[...,:3]=(34,34,41); im[...,3]=(a*225).astype(np.uint8); Image.fromarray(im).save(path)
if __name__=="__main__":
    out,png=sys.argv[1:3]; shades(png)
    with ProcessPoolExecutor(9) as ex: R={k:(m,c) for k,m,c in ex.map(run,JOB)}
    mats=["Hide","Horn","Eyes","Cloth","Leather","Metal","Claws"]; mat={"body":"Hide","horn":"Horn","teeth":"Horn","eyes":"Eyes","nails":"Claws","cloth":"Cloth","belt":"Leather","straps":"Leather","metal":"Metal"}
    A=[[] for _ in range(5)]; tri={m:[] for m in mats}; O=0
    for k,((v,n,t),cav) in R.items():
        if k=="horn" or k=="eyes": bi,bw=only(v,"Head")
        elif k=="teeth": bi,bw=only(v,"Head"); up=v[:,1]>2.24; comp=(v[:,0]!=9); tusk=(abs(abs(v[:,0])-.08)<.028)&(v[:,2]>.33)|(v[:,1]<MY(sym(v))); bi[tusk,0]=BI["Jaw"]
        elif k in("belt","metal"): bi,bw=weights(v,["Hips","Spine"])
        elif k=="cloth": bi,bw=weights(v,["Hips","Spine","LeftUpperLeg","RightUpperLeg","LeftLowerLeg","RightLowerLeg"])
        elif k=="straps": bi,bw=weights(v,["LeftLowerArm","RightLowerArm","LeftHand","RightHand"])
        else: bi,bw=weights(v)
        if k=="body": # the skull is stiff, and everything below the mouth belongs to the jaw
            H=np.clip((v[:,1]-2.27+.35*np.clip(v[:,2]-.10,0,.12))/.13,0,1); H=H*H*(3-2*H); H=np.where((v[:,2]>.24)&(v[:,1]>2.08),1,H); H*=v[:,2]>-.05; bw=bw*(1-H[:,None]); i=np.argmin(bw,1); a=np.arange(len(v)); same=(bi==BI["Head"]); has=same.any(1); i=np.where(has,same.argmax(1),i); bw[a,i]=np.where(has,bw[a,i],0)+H; bi[a,i]=np.where(H>0,BI["Head"],bi[a,i]); bw/=bw.sum(1)[:,None]; r=H>.98
            jw=r&(v[:,1]<MY(sym(v)))&(v[:,2]>.10); f=np.clip((v[jw,2]-.10)/.10,0,1); bi[jw]=np.stack([np.full(jw.sum(),BI["Jaw"]),np.full(jw.sum(),BI["Head"]),0*f,0*f],1); bw[jw]=np.stack([f,1-f,0*f,0*f],1)
            inside=(abs(v[:,1]-MY(sym(v)))<.02)&(v[:,2]>.15)&(sym(v)[:,0]<.13)&(cav>.35); cav=np.where(inside,1,cav)
        uv=np.stack([cav,np.zeros(len(v))+.5],1); 
        for a,x in zip(A,(v,n,uv,bi,bw)): a.append(x)
        tri[mat[k]].append(t+O); O+=len(v); print(k,len(v),len(t))
    Vv,Nn,UV,BX,BW=map(np.concatenate,A); assert all(np.isfinite(x).all() for x in(Vv,Nn,UV,BW))
    with open(out,"wb") as f:
        h=json.dumps({"names":[b[0] for b in BO],"parents":[BI.get(b[1],-1) for b in BO],"pos":[float(c) for b in BO for c in b[2]],"mats":mats}).encode(); f.write(struct.pack("<i",len(h))+h+struct.pack("<i",O))
        for a,ty in((Vv,"<f4"),(Nn,"<f4"),(UV,"<f4"),(BX,"<i4"),(BW,"<f4")): f.write(a.astype(ty).tobytes())
        for m in mats: T=np.concatenate(tri[m]); f.write(struct.pack("<i",T.size)+T.astype("<i4").tobytes())
    print("total",O,"height",Vv[:,1].max(),"width",Vv[:,0].max()*2)

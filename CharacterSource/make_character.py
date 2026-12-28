import numpy as np, struct, json
from PIL import Image, ImageDraw, ImageFilter
from concurrent.futures import ProcessPoolExecutor
V=lambda *a:np.array(a,float)
def rc(p,a,b,ra,rb,sc=None):
    a,b=V(*a),V(*b)
    if sc is not None: s=V(*sc); p=p/s; a=a/s; b=b/s
    ba=b-a; h=np.clip((p-a)@ba/(ba@ba),0,1); return np.linalg.norm(p-a-h[:,None]*ba,axis=1)-(ra+(rb-ra)*h)
def ell(p,c,r):
    q=(p-V(*c)); r=V(*r); k0=np.linalg.norm(q/r,axis=1); k1=np.linalg.norm(q/r**2,axis=1)+1e-9; return k0*(k0-1)/k1
def smin(a,b,k): h=np.maximum(k-abs(a-b),0)/k; return np.minimum(a,b)-h*h*k/4
def smax(a,b,k): return -smin(-a,-b,k)
def grad(f,p,e=1e-3):
    g=np.stack([f(p+e*np.eye(3)[i])-f(p-e*np.eye(3)[i]) for i in range(3)],1)/(2*e); return g
def mesh(f,lo,hi,s):
    lo,hi=V(*lo),V(*hi); n=np.ceil((hi-lo)/s).astype(int)+1
    ax=[lo[i]+s*np.arange(n[i]) for i in range(3)]
    P=np.stack(np.meshgrid(*ax,indexing='ij'),-1).reshape(-1,3); F=f(P).reshape(n); I=F<0
    c=n-1; acc=np.zeros((*c,3)); cnt=np.zeros(c); 
    cor=[(i,j,k) for i in(0,1) for j in(0,1) for k in(0,1)]
    sl=lambda o:tuple(slice(o[d],o[d]+c[d]) for d in range(3))
    for o in cor:
        for d in range(3):
            if o[d]: continue
            q=list(o); q[d]=1; a,b=F[sl(o)],F[sl(q)]; m=(a<0)!=(b<0); t=np.where(m,a/np.where(m,a-b,1),0)
            for e in range(3): acc[...,e]+=m*(o[e]+(t if e==d else 0))
            cnt+=m
    act=cnt>0; idx=-np.ones(c,int); idx[act]=np.arange(act.sum())
    ijk=np.argwhere(act); v=lo+s*(ijk+acc[act]/cnt[act][:,None])
    for _ in range(3):
        g=grad(f,v); st=f(v)[:,None]*g/np.maximum((g*g).sum(1),.2)[:,None]; v=v-np.clip(st,-s*.5,s*.5)
    N=grad(f,v); N/=np.linalg.norm(N,axis=1)[:,None]+1e-9
    T=[]
    for d in range(3):
        u,w=[x for x in range(3) if x!=d]; a=[slice(None)]*3; b=[slice(None)]*3
        a[d]=slice(0,-1); b[d]=slice(1,None); e=np.argwhere(I[tuple(a)]!=I[tuple(b)])
        e=e[(e[:,u]>0)&(e[:,w]>0)&(e[:,u]<c[u])&(e[:,w]<c[w])]
        def at(du,dw): q=e.copy(); q[:,u]-=du; q[:,w]-=dw; return idx[tuple(q.T)]
        q=[at(1,1),at(0,1),at(0,0),at(1,0)]; T+= [np.stack([q[0],q[1],q[2]],1),np.stack([q[0],q[2],q[3]],1)]
    return fix(v,N,np.concatenate(T))
def fix(v,N,T):
    g=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]]); m=(g*N[T].sum(1)).sum(1)<0; T=T.copy(); T[m]=T[m][:,[0,2,1]]
    return v,N,T
def merge(*ms):
    o=0; vs,ns,ts=[],[],[]
    for v,n,t in ms: vs.append(v);ns.append(n);ts.append(t+o);o+=len(v)
    return np.concatenate(vs),np.concatenate(ns),np.concatenate(ts)
# ---- skeleton (x right, y up, z forward); every bone has identity bind rotation
BO=[("Hips",None,(0,.93,0))
,("Spine","Hips",(0,1.04,0)),("Chest","Spine",(0,1.18,0)),("Neck","Chest",(0,1.41,-.01)),("Head","Neck",(0,1.49,0))]
for s,n in((-1,"Left"),(1,"Right")):
    BO+=[(n+"Shoulder","Chest",(s*.04,1.375,0)),(n+"UpperArm",n+"Shoulder",(s*.158,1.365,0)),(n+"LowerArm",n+"UpperArm",(s*.342,1.181,0)),(n+"Hand",n+"LowerArm",(s*.512,1.011,0)),
    (n+"UpperLeg","Hips",(s*.085,.90,0)),(n+"LowerLeg",n+"UpperLeg",(s*.09,.49,0)),(n+"Foot",n+"LowerLeg",(s*.092,.09,-.015)),(n+"Toes",n+"Foot",(s*.095,.03,.095))]
for s,n in((-1,"Left"),(1,"Right")):
    BO+=[(n+"Scarf1","Chest",(s*.035,1.40,-.115)),(n+"Scarf2",n+"Scarf1",(s*.05,1.27,-.165)),(n+"Scarf3",n+"Scarf2",(s*.06,1.13,-.185))]
BI={b[0]:i for i,b in enumerate(BO)}; BP={b[0]:b[2] for b in BO}
SEG={"Hips":[((-.05,.93,0),(.05,.93,0)),((0,.93,0),(0,1.03,0))],"Spine":[((-.05,1.04,0),(.05,1.04,0)),((0,1.04,0),(0,1.17,0))],"Chest":[((-.07,1.2,0),(.07,1.2,0)),((0,1.18,0),(0,1.4,0)),((-.1,1.33,0),(.1,1.33,0))],"Neck":[((0,1.42,-.01),(0,1.49,0))],"Head":[((0,1.52,0),(0,1.7,0))]}
for s,n in((-1,"Left"),(1,"Right")):
    g=lambda k:BP[n+k]
    SEG.update({n+"Shoulder":[(g("Shoulder"),(s*.125,1.37,0))],n+"UpperArm":[(g("UpperArm"),g("LowerArm"))],n+"LowerArm":[(g("LowerArm"),g("Hand"))],n+"Hand":[(g("Hand"),(s*.63,.893,0))],n+"UpperLeg":[((s*.09,.84,0),g("LowerLeg"))],n+"LowerLeg":[(g("LowerLeg"),g("Foot"))],n+"Foot":[(g("Foot"),(s*.095,.04,.08))],n+"Toes":[((s*.095,.03,.10),(s*.095,.03,.17))],
    n+"Scarf1":[(g("Scarf1"),g("Scarf2"))],n+"Scarf2":[(g("Scarf2"),g("Scarf3"))],n+"Scarf3":[(g("Scarf3"),(s*.07,.98,-.2))]})
def weights(v,names,pw=6):
    D=np.stack([np.min([rc(v,a,b,0,0) for a,b in SEG[n]],0) for n in names],1); w=1/np.maximum(D,.004)**pw
    # keep left bones off the right half and vice versa
    for j,n in enumerate(names):
        if n.startswith("Left"): w[:,j]*=np.clip(.5-v[:,0]/.03,0,1)
        if n.startswith("Right"): w[:,j]*=np.clip(.5+v[:,0]/.03,0,1)
    o=np.argsort(-w,1)[:,:4]; ww=np.take_along_axis(w,o,1); ww/=ww.sum(1)[:,None]; ii=np.array([BI[n] for n in names])[o]
    if ii.shape[1]<4: k=4-ii.shape[1]; ii=np.pad(ii,((0,0),(0,k))); ww=np.pad(ww,((0,0),(0,k)))
    return ii,ww
LR=lambda *k:[s+x for s in("Left","Right") for x in k]
# ---- shapes
HC=V(0,1.632,-.012); HR=V(.106,.122,.122)
def head(p):
    q=p.copy(); q[:,0]=abs(q[:,0])
    d=ell(p,HC,HR)
    d=smin(d,rc(p,(0,1.585,.026),(0,1.512,.058),.082,.029),.04)
    d=smin(d,rc(q,(.058,1.570,.004),(.010,1.511,.060),.040,.026),.035)
    d=smin(d,rc(q,(.0,1.575,.03),(.046,1.565,.03),.05,.044),.05)
    d=smin(d,rc(p,(0,1.578,.108),(0,1.567,.119),.004,.0035),.018)      # nose
    ear=smax(ell(q,(.108,1.59,-.012),(.012,.030,.019)),-ell(q,(.121,1.592,-.006),(.008,.018,.010)),.006)
    d=smin(d,ear,.012)
    return smin(d,rc(p,(0,1.38,-.012),(0,1.53,-.01),.05,.044),.03)
def armsym(p): q=p.copy(); q[:,0]=abs(q[:,0]); return q
S_,E_,W_=BP["RightUpperArm"],BP["RightLowerArm"],BP["RightHand"]
AD=V(.707,-.707,0); AN=V(-.707,-.707,0); Z=V(0,0,1)
def hand(p):
    w=V(*W_); fr=lambda a,n,z:tuple(w+a*AD+n*AN+z*Z)
    l=np.stack([(p-w)@AD,(p-w)@AN,(p-w)@Z],1)
    d=ell(l,(.052,0,0),(.045,.0165,.037)); d=smin(d,rc(p,fr(-.03,0,0),fr(.03,0,0),.024,.022),.02)
    for z,L in((.028,.062),(.0095,.070),(-.0095,.066),(-.027,.052)):
        a,b,c=fr(.082,0,z),fr(.082+L*.55,.008,z*1.05),fr(.082+L*.95,.026,z*1.05)
        d=smin(d,np.minimum(rc(p,a,b,.0100,.0092),rc(p,b,c,.0092,.0075)),.006)
    a,b,c=fr(.025,.006,.026),fr(.055,.014,.052),fr(.082,.022,.058)
    return smin(d,np.minimum(rc(p,a,b,.0125,.0108),rc(p,b,c,.0108,.0085)),.012)
def jacket(p):
    q=armsym(p); sc=(1,1,.70)
    d=rc(p,(0,1.29,0),(0,1.07,0),.142,.118,sc)*.75
    d=smin(d,rc(p,(0,1.07,0),(0,.93,0),.118,.150,sc)*.75,.05)
    d=smin(d,rc(q,(.03,1.355,-.005),(.14,1.352,-.003),.062,.052),.05)
    a=np.minimum(rc(q,S_,E_,.057,.050),rc(q,E_,tuple(V(*W_)-.02*AD),.050,.050))
    d=smin(d,a,.035)
    d=smin(d,rc(p,(0,1.36,-.01),(0,1.44,-.015),.072,.066),.03)           # collar
    d=smax(d,.885-p[:,1],.012)
    e=(q-V(*W_))@AD+.012
    return smax(d,np.where(q[:,0]>.3,e,-1.),.008)
def slab(q,o,n,a,b): t=(q-V(*o))@V(*n); return np.maximum(a-t,t-b)
def trim(p):
    q=armsym(p); j=jacket(p)-.0035
    r=np.maximum(abs(p[:,0])-.011,-p[:,2]); r=np.minimum(r,np.maximum(p[:,1]-.918,np.where(q[:,0]<.24,-1,1.)))
    arm=np.where(q[:,0]>.2,-1,1.)
    r=np.minimum(r,np.maximum(slab(q,W_,AD,-.05,-.010),arm))
    r=np.minimum(r,np.maximum(slab(q,S_,AD,.085,.105),np.where(q[:,0]>.17,-1,1.)))
    return smax(j,r,.003)
def pants(p):
    q=armsym(p)
    d=ell(p,(0,.92,-.003),(.122,.09,.080)); l=np.minimum(rc(q,(.074,.86,0),(.09,.49,.004),.076,.063),rc(q,(.09,.49,.004),(.092,.20,-.01),.063,.060))
    d=smin(d,l,.03)
    return smax(d,-(q[:,0]-.004)*1. if False else .16-p[:,1],.01)
def foot(q): 
    f=rc(q,(.090,.052,-.045),(.096,.040,.125),.047,.043,(1,1,1)); f=smin(f,rc(q,(.092,.07,-.015),(.094,.05,.06),.055,.045),.03); return smax(f,-q[:,1],.012)
def boots(p):
    q=armsym(p); d=smin(foot(q),rc(q,(.092,.09,-.015),(.091,.29,-.004),.056,.072),.03); return smax(d,q[:,1]-.305,.01)
def sole(p):
    q=armsym(p); s=smax(foot(q)-.007,q[:,1]-.026,.006)
    b=boots(p)-.005; t=smax(b,abs(q[:,1]-.288)-.014,.005); return np.minimum(np.maximum(s,-q[:,1]),t)
def scarf(p):
    a=np.arctan2(p[:,0],p[:,2]); out=1e9
    for y,R,r,tl in((1.418,.082,.034,.10),(1.452,.074,.029,-.12)):
        c=np.stack([R*1.06*np.sin(a),y+tl*.12*np.cos(a)+.006*np.sin(3*a+y*50),R*.95*np.cos(a)-.008],1); q=p-c
        rad=np.stack([np.sin(a),0*a,np.cos(a)],1); u=(q*rad).sum(1); w=q[:,1]
        d=np.sqrt((u/.8)**2+w**2)-r-.0035*np.sin(5*a+w*90); out=smin(out,d*.8,.008) if not np.isscalar(out) else d*.8
    return smin(out,ell(p,(0.0,1.405,-.105),(.045,.03,.028)),.015)
def hcap(p):
    d=ell(p,HC+V(0,.004,-.004),HR*1.075); cut=ell(p,(0,1.565,.135),(.099,.112,.14)); d=smax(d,-cut,.01)
    return smax(d,1.545-p[:,1]+np.maximum(p[:,2],0)*.3,.02)
def sweep(P,W,H,N0,k=10):
    n=len(P); T=np.gradient(P,axis=0); T/=np.linalg.norm(T,axis=1)[:,None]; N=N0-(N0*T).sum(1)[:,None]*T; N/=np.linalg.norm(N,axis=1)[:,None]; B=np.cross(T,N)
    a=np.arange(k)*2*np.pi/k; ca,sa=np.cos(a),np.sin(a); sa=np.sign(sa)*abs(sa)**1.25
    v=(P[:,None]+W[:,None,None]*ca[None,:,None]*B[:,None]+H[:,None,None]*sa[None,:,None]*N[:,None]).reshape(-1,3)
    m=((ca/np.maximum(W[:,None],1e-4))[...,None]*B[:,None]+(np.sin(a)/np.maximum(H[:,None],1e-4))[...,None]*N[:,None]).reshape(-1,3); m/=np.linalg.norm(m,axis=1)[:,None]
    i=np.arange((n-1)*k).reshape(n-1,k); j=np.roll(i,-1,1); t=np.concatenate([np.stack([i,j,j+k],-1).reshape(-1,3),np.stack([i,j+k,i+k],-1).reshape(-1,3)]); return fix(v,m,t)
def strand(a0,a1,f0,f1,o0,o1,w,h=.014,pw=1.6,tip=0):
    t=np.linspace(0,1,14); a=np.radians(a0+(a1-a0)*t); f=np.radians(f0+(f1-f0)*t); o=1+o0+(o1-o0)*t**pw
    u=np.stack([np.sin(f)*np.sin(a),np.cos(f),np.sin(f)*np.cos(a)],1); P=HC+u*HR*o[:,None]; P[:,1]+=tip*t**2
    pr=np.minimum(1,.45+2.2*t)*(1-t**2.4)+.012; return sweep(P,w*pr,h*pr,u)
def hair(_=0):
    m=[]
    for a0,a1,f1,w in((-52,-62,100,.026),(-34,-40,92,.027),(-16,-24,95,.026),(2,-7,100,.024),(18,22,90,.027),(36,42,97,.027),(54,64,100,.025)): m.append(strand(a0*.8,a1,12,f1,.07,.20,w,.013,1.3))
    for s in(-1,1):
        m+=[strand(s*72,s*80,25,122,.07,.13,.024,.013),strand(s*88,s*97,25,112,.09,.26,.028),strand(s*62,s*76,5,70,.10,.42,.030,.018)]
    for a,f,o in((112,128,.24),(134,134,.28),(157,130,.24),(180,137,.30),(203,130,.24),(226,134,.28),(248,128,.24)): m.append(strand(a,a+6*np.sign(180-a+.1),35,f,.06,o,.032,.017))
    for a,f,o in((100,92,.46),(128,98,.5),(155,92,.46),(180,100,.54),(205,92,.46),(232,98,.5),(260,92,.46)): m.append(strand(a,a,15,f,.08,o,.036,.021))
    for a,f,o in((25,44,.36),(-30,48,.38),(80,54,.46),(-85,52,.44),(130,60,.52),(-135,62,.52),(180,62,.56),(40,20,.42),(-60,24,.44),(120,28,.46),(200,26,.48)): m.append(strand(a,a+14,-12,f,.08,o,.036,.022,1.5,.012))
    return merge(*m)
def hair_rival(_=0):
    m=[]
    # fringe swept to one side
    for a0,a1,f1,w in((-58,-30,92,.026),(-40,-6,100,.029),(-20,16,96,.028),(2,36,103,.028),(24,58,98,.027),(46,74,108,.026)): m.append(strand(a0*.7,a1,10,f1,.08,.22,w,.014,1.3))
    for s in(-1,1): m+=[strand(s*74,s*84,25,140,.07,.16,.026,.014),strand(s*90,s*100,25,126,.09,.24,.030)]
    for a in(112,134,157,180,203,226,248): m.append(strand(a,a,35,140,.06,.20,.034,.018))
    # big spikes all over, swept up and back, like he is charged with electricity
    for a,f0,f1,o in((0,34,10,.62),(-34,46,30,.60),(36,46,28,.66),(72,58,46,.62),(-74,58,46,.60),(110,60,52,.74),(-112,60,52,.72),(150,56,46,.86),(-150,56,46,.84),(180,40,26,.92),(180,78,74,.78),(140,86,84,.66),(-140,86,84,.66),(100,84,80,.54),(-100,84,80,.54),(180,104,106,.52),(150,108,112,.44),(-150,108,112,.44),(90,30,6,.74),(-90,30,8,.70)): m.append(strand(a,a,f0,f1,.0,o,.052,.034,1.0))
    return merge(*m)
def tail(s):
    n="Left" if s<0 else "Right"; K=[V(s*.02,1.42,-.095),V(*BP[n+"Scarf1"]),V(*BP[n+"Scarf2"]),V(*BP[n+"Scarf3"]),V(s*.075,.97 if s<0 else 1.03,-.2)]
    t=np.linspace(0,4,26); P=np.stack([np.interp(t,range(5),[k[i] for k in K]) for i in range(3)],1)
    for _ in range(6): P[1:-1]=(P[:-2]+2*P[1:-1]+P[2:])/4
    w=np.interp(t,[0,1,3.9,4],[.022,.034,.046,.044]); return sweep(P,w,np.full(26,.007),np.tile(V(0,0,-1.),(26,1)))
def cap_end(m,k=10): # close last ring
    v,n,t=m; c=v[-k:].mean(0); i=len(v); r=np.arange(i-k,i); v=np.vstack([v,c]); n=np.vstack([n,[0,-1,0]]); return fix(v,n,np.vstack([t,np.stack([r,np.roll(r,-1),np.full(k,i)],1)]))
JOB={"head":(head,(-.14,1.36,-.16),(.14,1.78,.16),.005),"hand":(hand,(.45,.80,-.07),(.72,1.06,.10),.0033),"jacket":(jacket,(-.62,.86,-.17),(.62,1.50,.17),.0075),"trim":(trim,(-.62,.86,-.18),(.62,1.50,.18),.0042),
"pants":(pants,(-.19,.13,-.13),(.19,1.05,.13),.010),"boots":(boots,(-.19,-.02,-.13),(.19,.33,.2),.008),"sole":(sole,(-.19,-.02,-.13),(.19,.33,.2),.0052),"scarf":(scarf,(-.16,1.33,-.17),(.16,1.53,.13),.0055),"hcap":(hcap,(-.14,1.5,-.16),(.14,1.79,.15),.0055)}
def run(k): return k,mesh(*JOB[k])
def face(path,rival=False):
    S=2048; img=Image.new("RGBA",(S,S),(120,60,50,0)); X=lambda x:(x/.24+.5)*S; Y=lambda y:(1-(y-1.46)/.24)*S; px=S/.24
    def poly(pts,col): 
        l=Image.new("RGBA",(S,S),col[:3]+(0,)); ImageDraw.Draw(l).polygon([(X(a),Y(b)) for a,b in pts],fill=col); img.alpha_composite(l)
    def ellp(cx,cy,rx,ry,n=60): return [(cx+rx*np.cos(t),cy+ry*np.sin(t)) for t in np.linspace(0,2*np.pi,n)]
    def curve(pts,n=40):
        pts=np.array(pts,float); t=np.linspace(0,1,n)[:,None]; q=pts
        q=[np.repeat(p[None],n,0) for p in pts]
        while len(q)>1: q=[a*(1-t)+b*t for a,b in zip(q,q[1:])]
        return q[0]
    def stroke(pts,ws,col):
        c=curve(pts); T=np.gradient(c,axis=0); N=np.stack([-T[:,1],T[:,0]],1)/np.linalg.norm(T,axis=1)[:,None]; w=np.interp(np.linspace(0,1,len(c)),np.linspace(0,1,len(ws)),ws)[:,None]/2
        poly([tuple(x) for x in np.vstack([c+N*w,(c-N*w)[::-1]])],col)
    for s in(-1,1):
        bl=Image.new("RGBA",(S,S),(235,120,105,0)); ImageDraw.Draw(bl).ellipse([X(s*.058)-.016*px,Y(1.556)-.007*px,X(s*.058)+.016*px,Y(1.556)+.007*px],fill=(235,120,105,0 if rival else 95)); img.alpha_composite(bl.filter(ImageFilter.GaussianBlur(24)))
        cx,cy=s*.043,1.590; ink=(38,26,44,255)
        up=curve([(cx-s*.021,cy+.004),(cx-s*.012,cy+.028),(cx+s*.014,cy+.026),(cx+s*.024,cy+.004)]); lo=curve([(cx+s*.024,cy+.004),(cx+s*.019,cy-.022),(cx-s*.012,cy-.022),(cx-s*.021,cy+.004)])
        shape=[tuple(q) for q in np.vstack([up,lo])]; mask=Image.new("L",(S,S),0); ImageDraw.Draw(mask).polygon([(X(a),Y(b)) for a,b in shape],fill=255)
        eye=Image.new("RGBA",(S,S),(250,250,252,255)); d=ImageDraw.Draw(eye); el=lambda x,y,rx,ry,c:d.ellipse([X(x)-rx*px,Y(y)-ry*px,X(x)+rx*px,Y(y)+ry*px],fill=c)
        d.rectangle([0,0,S,Y(cy+.0125)],fill=(196,200,222,255)); ix=cx+s*.0005; iy=cy+.001
        el(ix,iy,.0142,.0192,(52,18,84,255) if rival else (16,52,78,255))
        for i in range(40): 
            u=i/39; el(ix,iy-.0032*u,.0126*(1-.35*u),.0176*(1-.42*u),(int(110+110*u),int(48+110*u),int(170+80*u),255) if rival else (int(22+70*u),int(96+120*u),int(130+95*u),255))
        d.rectangle; el(ix,iy+.0085,.0118,.0080,(76,28,124,255) if rival else (18,66,98,255)); el(ix,iy+.001,.0058,.0085,(10,24,42,255))
        el(ix-.0052,iy+.0088,.0043,.0055,(255,255,255,255)); el(ix+.0052,iy-.0085,.0024,.0029,(225,250,255,255))
        img.paste(eye,(0,0),mask)
        stroke([(cx-s*.022,cy+.003),(cx-s*.012,cy+.0295),(cx+s*.014,cy+.0275),(cx+s*.028,cy+.001)],[.002,.0050,.0060,.0066,.0018],ink)
        stroke([(cx+s*.022,cy-.003),(cx+s*.016,cy-.0185),(cx+s*.002,cy-.0180)],[.0022,.0018,.0006],ink)
        stroke([(cx-s*.014,cy+.026),(cx+s*.004,cy+.034),(cx+s*.022,cy+.021)],[.0004,.0013,.0004],(150,84,70,255))
        stroke([(cx-s*.024,cy+.026),(cx+s*.004,cy+.040),(cx+s*.029,cy+.045)],[.0060,.0052,.0012],(120,92,30,255)) if rival else stroke([(cx-s*.022,cy+.033),(cx+s*.002,cy+.045),(cx+s*.027,cy+.034)],[.0052,.0046,.0010],(30,36,66,255))
    stroke([(-.012,1.5205),(.002,1.5175),(.019,1.5290)] if rival else [(-.015,1.5245),(0,1.5185),(.016,1.5265)],[.0008,.0020,.0008],(122,48,46,255)); stroke([(-.004,1.513),(.004,1.513)],[.0005,.0010,.0005],(196,128,106,255))
    img.resize((1024,1024),Image.LANCZOS).save(path)
if __name__=="__main__":
    import sys; out,tex=sys.argv[1:3]; rival='rival' in sys.argv
    with ProcessPoolExecutor(6) as ex: M=dict(ex.map(run,JOB))
    face(tex,rival)
    v,n,t=M["head"]; e=(v-HC)/HR**2; e/=np.linalg.norm(e,axis=1)[:,None]; b=np.clip((v[:,1]-1.47)/.03,0,1)[:,None]*.75; n2=n*(1-b)+e*b; n2/=np.linalg.norm(n2,axis=1)[:,None]; M["head"]=(v,n2,t)
    v,n,t=M["hand"]; fl=V(-1,1,1); hl=fix(v*fl,n*fl,t)
    parts=[("Skin",M["head"],["Neck","Head","Chest"]),("Skin",M["hand"],["RightLowerArm","RightHand"]),("Skin",hl,["LeftLowerArm","LeftHand"]),
     ("Hair",M["hcap"],["Head"]),("Hair",hair_rival() if rival else hair(),["Head"]),("Jacket",M["jacket"],["Hips","Spine","Chest"]+LR("Shoulder","UpperArm","LowerArm")),("Trim",M["trim"],["Hips","Spine","Chest"]+LR("Shoulder","UpperArm","LowerArm")),
     ("Trousers",M["pants"],["Hips"]+LR("UpperLeg","LowerLeg")),("Boots",M["boots"],LR("LowerLeg","Foot","Toes")),("Trim",M["sole"],LR("LowerLeg","Foot","Toes")),
     ("Scarf",M["scarf"],["Chest","Neck"]),("Scarf",cap_end(tail(-1)),["LeftScarf1","LeftScarf2","LeftScarf3"]),("Scarf",cap_end(tail(1)),["RightScarf1","RightScarf2","RightScarf3"])]
    mats=["Skin","Hair","Jacket","Trim","Trousers","Boots","Scarf"]; O=0; Vv,Nn,UV,BIx,BW=[],[],[],[],[]; tri={m:[] for m in mats}
    for i,(m,(v,n,t),names) in enumerate(parts):
        bi,bw=weights(v,names,4 if m in("Trousers","Scarf") else 6)
        if i==0: # head is rigid above the chin
            r=np.clip((v[:,1]-1.44)/.05,0,1); H=(v[:,1]>1.485)|(v[:,2]>.055); bi[H]=[BI["Head"],0,0,0]; bw[H]=[1,0,0,0]
        uv=np.zeros((len(v),2))
        if i==0: f=v[:,2]>.0; uv[f]=np.stack([v[f,0]/.24+.5,(v[f,1]-1.46)/.24],1); uv=np.clip(uv,0,1)
        Vv.append(v);Nn.append(n);UV.append(uv);BIx.append(bi);BW.append(bw);tri[m].append(t+O);O+=len(v); print(m,len(v),len(t))
    Vv,Nn,UV,BIx,BW=map(np.concatenate,(Vv,Nn,UV,BIx,BW)); assert np.isfinite(Vv).all() and np.isfinite(Nn).all() and np.isfinite(BW).all()
    with open(out,"wb") as f:
        h=json.dumps({"names":[b[0] for b in BO],"parents":[BI.get(b[1],-1) for b in BO],"pos":[c for b in BO for c in b[2]],"mats":mats}).encode()
        f.write(struct.pack("<i",len(h))+h+struct.pack("<i",O)); 
        for a,ty in((Vv,"<f4"),(Nn,"<f4"),(UV,"<f4"),(BIx,"<i4"),(BW,"<f4")): f.write(a.astype(ty).tobytes())
        for m in mats: T=np.concatenate(tri[m]); f.write(struct.pack("<i",T.size)+T.astype("<i4").tobytes())
    print("total",O)

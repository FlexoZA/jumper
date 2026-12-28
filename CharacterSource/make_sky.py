# Paints the clouds: a ring of cumulus around the horizon and a tile for the sea of clouds below. Usage: make_sky.py <out folder>
import numpy as np, sys
from PIL import Image
def gaussian_filter(a,sigma,mode=None):
    """Blur that wraps round at the edges."""
    sy,sx=sigma if isinstance(sigma,tuple) else (sigma,sigma)
    g=np.exp(-2*np.pi**2*((np.fft.fftfreq(a.shape[0])[:,None]*sy)**2+(np.fft.rfftfreq(a.shape[1])[None]*sx)**2))
    return np.fft.irfft2(np.fft.rfft2(a)*g,s=a.shape)
out=sys.argv[1]; rng=np.random.default_rng(11)
def stamp(H,N,x,y,z,r,wrapY=False):
    """Adds one round puff to the height map H and remembers its normal in N."""
    h,w=H.shape; X=np.arange(int(x-r),int(x+r)+2); Y=np.arange(int(y-r),int(y+r)+2)
    if not wrapY: Y=Y[(Y>=0)&(Y<h)]
    if len(Y)==0: return
    gx,gy=np.meshgrid((X-x)/r,(Y-y)/r); d=1-gx*gx-gy*gy; s=np.sqrt(np.clip(d,0,1)); top=z+s*r
    ix=np.ix_(Y%h,X%w); win=(d>0)&(top>H[ix])
    a=H[ix]; a[win]=top[win]; H[ix]=a
    for k,v in enumerate((gx,gy,s)):
        a=N[k][ix]; a[win]=v[win]; N[k][ix]=a
def puffs(H,N,x,y,z,r,depth,wrapY=False,up=True):
    stamp(H,N,x,y,z,r,wrapY)
    if depth==0 or r<5: return
    n=rng.integers(6,10)
    for i in range(n):
        a=rng.uniform(-.15,1.15)*np.pi if up else rng.uniform(0,2*np.pi); k=rng.uniform(.3,.52)
        puffs(H,N,x+np.cos(a)*r*.86,y-np.sin(a)*r*.8 if up else y+np.sin(a)*r*.86,z+r*rng.uniform(.05,.5),r*k,depth-1,wrapY,up)
# --- ring: 8192 wide = 360 degrees, 1024 high = from -10 to +50 degrees
W,Hh=4096,1024; py=Hh/60; px=W/360; back=np.full((Hh,W),-1e9); N=[np.zeros((Hh,W)) for _ in range(3)]
def cloud(H,N,az,base,width,height,depth=3):
    n=int(width/height*3.2)+3
    for i in range(n):
        t=(i+.5)/n*2-1; hh=height*(1-abs(t)**1.7)*rng.uniform(.65,1.1)+height*.12
        r=hh*py*.42
        for j in range(3): puffs(H,N,(az+t*width/2+rng.normal(0,height*.06))*px,Hh-(base+10+hh*(.18+.27*j))*py,j*4+rng.uniform(0,30),r*(1-.17*j),depth)
az=0
while az<356:
    big=rng.random()<.36; w=rng.uniform(34,52) if big else rng.uniform(14,28); h=rng.uniform(15,25) if big else rng.uniform(4,9)
    cloud(back,N,az+w/2,-4 if big else -3,w,h); az+=w*rng.uniform(.8,1.15)
for a in range(12): cloud(back,N,rng.uniform(0,360),rng.uniform(18,34),rng.uniform(9,17),rng.uniform(2,3.6),2)
alpha=(back>-1e8).astype(float); n=np.array(N); n/=np.maximum(np.linalg.norm(n,axis=0),1e-6)
big=[gaussian_filter(k*alpha,14,mode=('nearest','wrap'))/np.maximum(gaussian_filter(alpha,14,mode=('nearest','wrap')),.05) for k in n]
light=.62*(-n[1])+.18*n[0]+.2*n[2]; broad=.75*(-big[1])+.2*big[0]
shade=np.clip(.42+.36*light+.5*broad,0,1)
elev=np.linspace(50,-10,Hh)[:,None]*np.ones((1,W))
save=np.stack([shade,alpha,np.zeros_like(shade)],-1)
save[...,0]=np.where(alpha>0,shade,gaussian_filter(shade*alpha,6)/np.maximum(gaussian_filter(alpha,6),.02).clip(0,1))
Image.fromarray((save.clip(0,1)*255).astype('uint8')).resize((8192,1024),Image.LANCZOS).save(out+'/CloudRing.png')
# --- tile seen from above, for the sea of clouds; blue = thin high streaks
M=1024; H2=np.zeros((M,M)); N2=[np.zeros((M,M)) for _ in range(3)]; N2[2][:]=1
for i in range(95): puffs(H2,N2,rng.uniform(0,M),rng.uniform(0,M),rng.uniform(0,30),rng.uniform(26,85),2,True,False)
n=np.array(N2); s=np.clip(.45+.3*(n[0]*.6-n[1]*.8)+.25*(H2-gaussian_filter(H2,60,mode='wrap'))/45,0,1); a=np.clip((H2-6)/22,0,1)
q=rng.normal(size=(M,M)); st=gaussian_filter(q,(5,95),mode='wrap'); st/=st.std(); mask=gaussian_filter(q[::-1],90,mode='wrap'); mask/=mask.std()
st=np.clip((st-.35)/1.6,0,1)*np.clip(mask+.4,0,1)
Image.fromarray((np.stack([s,a,st],-1).clip(0,1)*255).astype('uint8')).save(out+'/CloudSea.png')

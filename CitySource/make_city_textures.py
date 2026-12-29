# Paints the textures for the destroyed city. They are light, because the models tint them.
# Usage: make_city_textures.py <out folder>
import numpy as np, sys
from PIL import Image, ImageDraw
out=sys.argv[1]; rng=np.random.default_rng(5); S=1024
def blur(a,s):
    g=np.exp(-2*np.pi**2*((np.fft.fftfreq(S)[:,None]*s)**2+(np.fft.rfftfreq(S)[None]*s)**2))
    return np.fft.irfft2(np.fft.rfft2(a)*g,s=a.shape)
def noise(s):
    a=blur(rng.normal(size=(S,S)),s); return (a-a.mean())/a.std()
def steps(a,n): return np.round(a*n)/n                    # flat tones, like paint
def lines(draws,width):
    """Draws wrapped lines and gives back 0..1."""
    im=Image.new('L',(S*2,S*2),0); d=ImageDraw.Draw(im)
    for p in draws:
        for ox in (-S,0,S):
            for oy in (-S,0,S): d.line([(2*(x+ox),2*(y+oy)) for x,y in p],fill=255,width=width)
    return np.asarray(im.resize((S,S),Image.LANCZOS))/255.
def crack(n,length,branch=.25):
    r=[]
    def go(x,y,a,l):
        p=[(x,y)]
        while l>0:
            a+=rng.normal(0,.55); s=rng.uniform(8,26); x+=np.cos(a)*s; y+=np.sin(a)*s; p.append((x,y)); l-=s
            if rng.random()<branch*.25 and l>60: go(x,y,a+rng.choice([-1,1])*rng.uniform(.6,1.2),l*.5)
        r.append(p)
    for i in range(n): go(rng.uniform(0,S),rng.uniform(0,S),rng.uniform(0,6.3),rng.uniform(.5,1)*length)
    return r
def save(n,a):
    if a.ndim==2: a=np.repeat(a[...,None],3,2)
    Image.fromarray((a.clip(0,1)*255).astype('uint8')).save(f'{out}/{n}.png')
def wash(big,small,k1=.05,k2=.03): return steps(noise(big)*k1,24)+steps(noise(small)*k2,24)
Y,X=np.mgrid[0:S,0:S]

# Concrete: soft patches, lines of the boards it was cast in, holes and cracks. 4 m wide.
c=.84+wash(70,14); c-=.10*lines([[(0,k),(S,k)] for k in (0,S//2)],5)+.10*lines([[(k,0),(k,S)] for k in (0,)],5)
c-=.22*lines(crack(7,420),4)*1.1
for x in (128,384,640,896):
    for y in (128,384,640,896): c-=.22*(np.hypot(X-x,Y-y)<7)
save('Concrete',c)

# Bricks: 8 rows a metre, every brick its own tone. 2 m wide.
rows,cols=16,8; h,w=S//rows,S//cols; row=Y//h; xs=(X+(row%2)*w//2)%S; col=xs//w
tone=rng.normal(0,.07,(rows,cols)); u=np.minimum(xs%w,w-1-xs%w); v=np.minimum(Y%h,h-1-Y%h); edge=np.minimum(u,v)+noise(5)*1.1
b=.80+tone[row,col]+wash(40,8,.03,.03); b+=.06*((Y%h)<14)*(edge>5); b=np.where(edge<4.5,.62+noise(6)*.02,b)
save('Brick',np.stack([b,b*np.where(edge<4.5,1.0,.96),b*np.where(edge<4.5,1.0,.93)],-1))

# Plaster: smooth paint with streaks from the rain and a few hairline cracks. 4 m wide.
g=np.exp(-2*np.pi**2*((np.fft.fftfreq(S)[:,None]*90)**2+(np.fft.rfftfreq(S)[None]*7)**2)); st=np.fft.irfft2(np.fft.rfft2(rng.normal(size=(S,S)))*g,s=(S,S)); st/=st.std()
p=.88+wash(90,20,.035,.02)-.05*np.clip(st-.6,0,1.5); p-=.20*lines(crack(6,500),3); hole=noise(26)
p=np.where(hole>2.05,.62+noise(6)*.03,p); p=np.where((hole>1.95)&(hole<=2.05),.97,p); save('Plaster',p)

# Asphalt: grain, patches and long cracks. 8 m wide.
a=.62+wash(80,18,.045,.03)+noise(1.2)*.018; a=np.where(noise(75)>1.35,a-.08,a); a-=.26*lines(crack(9,900,.6),5); save('Asphalt',a)

# Paving: slabs of half a metre, some darker, some cracked. 4 m wide.
k=S//8; gx,gy=X//k,Y//k; t=rng.normal(0,.045,(8,8))[gy,gx]; e=np.minimum(np.minimum(X%k,k-1-X%k),np.minimum(Y%k,k-1-Y%k))+noise(6)*.8
q=.80+t+wash(60,12,.035,.02); q=np.where(e<3,.5,q); q-=.22*lines(crack(9,300),4); save('Paving',q)

# Metal: paint that comes off, with rust below it and scratches. 2 m wide.
m=.86+wash(60,10,.03,.02); m-=.09*lines([[(x,y),(x+rng.uniform(-120,120),y+rng.uniform(-30,30))] for x,y in rng.uniform(0,S,(26,2))],3)
r=noise(34)+.55*noise(9); rust=np.stack([.50+noise(10)*.05,.29+noise(10)*.03,.17+noise(10)*.02],-1); mm=np.repeat(m[...,None],3,2)
mm=np.where((r>1.85)[...,None],rust,mm); mm=np.where(((r>1.7)&(r<=1.85))[...,None],mm*.82,mm); save('Metal',mm)

# Wood: planks with grain. 1 m wide.
pl=S//5; t=rng.normal(0,.06,5)[np.minimum(Y//pl,4)]; gr=np.fft.irfft2(np.fft.rfft2(rng.normal(size=(S,S)))*np.exp(-2*np.pi**2*((np.fft.fftfreq(S)[:,None]*3)**2+(np.fft.rfftfreq(S)[None]*110)**2)),s=(S,S)); gr/=gr.std()
wd=.8+t+steps(gr*.055,24); wd=np.where((Y%pl)<7,.38,wd); save('Wood',np.stack([wd,wd*.95,wd*.88],-1))

# Dirt and dust between the rubble. 4 m wide.
d=.80+wash(60,9,.06,.05); d=np.where(noise(7)>1.9,d+.1,d); d=np.where(noise(6)>2.1,d-.16,d); save('Dirt',d)

# Paint on the road: worn away in places (alpha). 2 m wide.
al=np.clip((1.25-noise(16)*.5-noise(4)*.55-.9*lines(crack(9,500),9))*3,0,1); rp=.92+wash(40,8,.03,.03)
Image.fromarray((np.stack([rp,rp,rp,al],-1).clip(0,1)*255).astype('uint8')).save(out+'/RoadPaint.png')

# One soft puff of smoke, in three tones.
P=256; yy,xx=np.mgrid[0:P,0:P]/P*2-1; H=np.full((P,P),-1.); L=np.zeros((P,P))
for i in range(46):
    an=rng.uniform(0,6.3); ra=rng.uniform(0,.5); cx,cy,cr=np.cos(an)*ra,np.sin(an)*ra,rng.uniform(.16,.36); q=1-((xx-cx)**2+(yy-cy)**2)/cr**2
    z=np.sqrt(np.clip(q,0,1))*cr+rng.uniform(0,.2); w_=(q>0)&(z>H); H[w_]=z[w_]; L[w_]=(-(yy-cy)/cr*.6+(xx-cx)/cr*.25+.5)[w_]
al=np.clip((1-np.hypot(xx,yy))*3.2,0,1)*(H>-1); sh=np.asarray(Image.fromarray(((.68+.32*np.clip(L,0,1))*255).astype('uint8')).resize((40,40),Image.LANCZOS).resize((P,P),Image.BICUBIC))/255.
im=Image.fromarray((np.stack([sh,sh,sh,al],-1)*255).astype('uint8')); im.save(out+'/Smoke.png')

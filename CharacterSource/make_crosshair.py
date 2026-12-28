# White crosshair with a dark edge, so it shows on bright clouds and on dark ground.
import numpy as np, sys
from PIL import Image
n=128; k=4; y,x=np.mgrid[0:n*k,0:n*k]; x=(x+.5)/k-n/2; y=(y+.5)/k-n/2; r=np.hypot(x,y); a=np.minimum(abs(x),abs(y)); b=np.maximum(abs(x),abs(y))
d=np.minimum(np.minimum(abs(r-34)-2.6,r-4.2),np.maximum(a-2.8,abs(b-49)-6)); f=lambda v:np.clip(.5-v,0,1).reshape(n,k,n,k).mean((1,3))
w=f(d); o=f(d-4); al=np.maximum(w,o*.85); m=np.where(al>0,w/np.maximum(al,1e-6),0)[...,None]
c=np.array([.07,.1,.22])*(1-m)+m; Image.fromarray((np.dstack([c,al])*255).round().astype('uint8')).save(sys.argv[1])

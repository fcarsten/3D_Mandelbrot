import sys, numpy as np
from PIL import Image
from proto import field, mis, f
mode,w=sys.argv[1],float(sys.argv[2]); sg=1 if mode=="valley" else -1; K=.6
C0=mis(-0.77568377+0.13646737j,23,2)
W,Hh,ND=640,360,620
mi=int(600+500*max(0,-np.log10(w)))
cam=C0+w*(-.9-.7j)            # stand back from the target
look=np.angle(C0-cam); fov=1.2
F=(W/2)/np.tan(fov/2); th=np.arctan((np.arange(W)-W/2)/F)
r=np.geomspace(.03*w,25*w,ND)
P=cam+np.exp(1j*(look-th))[None,:]*r[:,None]
d,nu=field(P,mi); H=sg*K*d*f(nu)/w
d0,n0=field(np.array([[cam]]),mi); y=max(sg*K*(d0*f(n0))[0,0]/w,0)+.45
# normals from polar differences (units of w)
rr=(r/w)[:,None]; hr=np.gradient(H,axis=0)/np.gradient(rr,axis=0); ht=np.gradient(H,axis=1)/(np.gradient(th)[None,:]*rr)
nrm=np.sqrt(1+hr**2+ht**2); a=th[None,:]+.9
sh=np.clip((.75+.65*(hr*np.cos(a)+ht*np.sin(a)))/nrm,0.08,1.2)
t=2*np.pi*(nu/24)[...,None]+np.array([0,.9,2.0]); col=.5+.33*np.cos(t)
near=np.exp(-d/w/ .02)[...,None]; col=col*(1-near)+near*np.array([.95,.9,.75])
col=np.where((d==0)[...,None],np.array([.08,.2,.4]),col*sh[...,None])
fog=(1-np.exp(-rr/9))[...,None]; sky=np.array([.62,.74,.88]); col=col*(1-fog)+sky*fog
img=np.tile(sky,(Hh,W,1)); hor=Hh*.22
sy=hor+(y-H)/(rr*np.cos(th)[None,:])*F
top=np.full(W,Hh); rows=np.arange(Hh)[:,None]
for i in range(ND):            # front-to-back column fill
    s=np.clip(sy[i],0,Hh).astype(int); m=(rows>=s)&(rows<top)
    img[m]=np.broadcast_to(col[i],(Hh,W,3))[m]; top=np.minimum(top,s)
Image.fromarray((np.clip(img,0,1)*255).astype('uint8')).save(f"{mode}_{w:.0e}.png")

"""Focus zoom test: scale s = horizontal distance to a focus point snapped to the set boundary.
Altitude is held constant in units of s. Reports whether the scenery stays flyable."""
import numpy as np
from proto import field, f
K=.6
def D(c,mi): return field(np.atleast_1d(np.asarray(c,complex)),mi)
def snap(c,mi=6000,tol=1e-13):
    """Walk downhill in d until it is negligible, i.e. onto the boundary."""
    for n in range(200):
        d=D(c,mi)[0][0]
        if d<tol: return c,n,d
        ring=c+.5*d*np.exp(2j*np.pi*np.arange(16)/16)
        c=ring[np.argmin(D(ring,mi)[0])]
    return c,n,d
rng=np.random.default_rng(1); done=0
print("start point            snap steps  snap move/d0 | terrain height within view / s: median, max over dive | iters mean at 1e-10")
while done<8:
    c0=complex(rng.uniform(-2,.5),rng.uniform(-1.1,1.1)); d0=D(c0,2000)[0][0]
    if not 1e-3<d0<.05: continue
    P,n,dP=snap(c0); u=(c0-P)/abs(c0-P); md=[];mx=[]
    for e in np.arange(-2,-10.1,-1):
        s=10.**e; g=np.linspace(-1.5,1.5,48); X,Y=np.meshgrid(g,g)
        d,nu=field(P+s*(X+1j*Y),6000); h=K*d*f(nu)/s; md.append(np.median(h)); mx.append(h.max())
    print(f"{c0:.4f}  {n:4d}  {abs(P-c0)/d0:6.2f} | {np.median(md):.2f}, {max(mx):.2f} | {np.minimum(nu,6000).mean():.0f}  residual d {dP:.0e}",flush=True); done+=1

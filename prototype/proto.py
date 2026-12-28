import numpy as np, time
from PIL import Image
def field(c,maxit,R=1e6):
    s=c.shape; c=c.ravel(); n=c.size
    d=np.zeros(n); nu=np.full(n,float(maxit)); idx=np.arange(n)
    z=np.zeros(n,complex); dz=np.zeros(n,complex); cc=c
    for i in range(maxit):
        dz=2*z*dz+1; z=z*z+cc
        a=np.abs(z); e=a>R
        if e.any():
            j=idx[e]; ae=a[e]
            d[j]=2*ae*np.log(ae)/np.abs(dz[e]); nu[j]=i+1-np.log2(np.log(ae)/np.log(R))
            k=~e; idx=idx[k]; z=z[k]; dz=dz[k]; cc=cc[k]
            if idx.size==0: break
    return d.reshape(s),nu.reshape(s)
def f(nu): return 1+0.35*np.sin(2*np.pi*nu/4)
# boundary target: Misiurewicz point, refined by Newton on z_{n+p}-z_n
def mis(c,pre,p):
    for _ in range(60):
        z=0;dz=0;zs=[];ds=[]
        for i in range(pre+p):
            dz=2*z*dz+1; z=z*z+c; zs.append(z);ds.append(dz)
        g=zs[-1]-zs[pre-1]; c-=g/(ds[-1]-ds[pre-1])
    return c
if __name__=="__main__":
    C0=mis(-0.77568377+0.13646737j,23,2); print("target",C0)
    N=384
    print("width | model: median |slope|, p99 |slope| (slope 1 = 45deg)")
    for w in [1,1e-2,1e-4,1e-6,1e-8,1e-10]:
        x=(np.arange(N)/N-.5)*w; X,Y=np.meshgrid(x,x)
        mi=int(600+500*max(0,-np.log10(w)))
        d,nu=field(C0+X+1j*Y,mi); h=w/N; out=(d==0)
        G=np.exp2(-nu)*np.log(1e6)
        ms={"smooth-iter/100":nu/100,"DE d":d,"d*f(nu)":d*f(nu)}
        row=[]
        for k,H in ms.items():
            gy,gx=np.gradient(H,h); s=np.hypot(gx,gy); m=(d>3*h)
            row.append(f"{k}: {np.median(s[m]):.2g}, {np.percentile(s[m],99):.2g}")
        print(f"{w:.0e} | "+" | ".join(row)+f" | interior {out.mean():.1%} maxd/w {d.max()/w:.2f}",flush=True)

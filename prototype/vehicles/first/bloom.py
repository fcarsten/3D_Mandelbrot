import sys,glob,os
from PIL import Image,ImageFilter,ImageChops
import numpy as np
d=os.path.dirname(os.path.abspath(__file__))
for n in range(1,11):
    for v in range(3):
        a=f'{d}/out_{n:02d}_{v}.png'
        if not os.path.exists(a): continue
        im=np.asarray(Image.open(a).convert('RGB')).astype(float)/255; e=Image.open(f'{d}/out_{n:02d}_{v+3}.png').convert('RGB')
        s=1.5 if v==2 else .45; g=sum(np.asarray(e.filter(ImageFilter.GaussianBlur(r))).astype(float)/255*w for r,w in ((6,.5),(22,.7),(60,.9)))
        out=1-(1-im)*(1-np.clip(g*s,0,1)); Image.fromarray((out*255).astype('uint8')).resize((960,640),Image.LANCZOS).save(f'{d}/fin_{n:02d}_{v}.png')

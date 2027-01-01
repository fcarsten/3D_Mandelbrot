import os
from PIL import Image,ImageFilter
import numpy as np
d=os.path.dirname(os.path.abspath(__file__))
for z in ('00','01','02','10','11','12'):
    for v in range(4):
        a=f'{d}/out_{z}_{v}.png'
        if not os.path.exists(a): continue
        f=f'{d}/fin_{z}_{v}.png'
        if os.path.exists(f) and os.path.getmtime(f)>os.path.getmtime(a): continue
        im=np.asarray(Image.open(a).convert('RGB')).astype(float)/255; e=Image.open(f'{d}/out_{z}_{v+4}.png').convert('RGB')
        g=sum(np.asarray(e.filter(ImageFilter.GaussianBlur(r))).astype(float)/255*w for r,w in ((5,.4),(20,.6),(55,.8)))
        Image.fromarray(((1-(1-im)*(1-np.clip(g*(1.3 if v==3 else .5),0,1)))*255).astype('uint8')).resize((960,640),Image.LANCZOS).save(f)

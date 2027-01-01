import sys,glob,os
from PIL import Image,ImageFilter
import numpy as np
d=os.path.dirname(os.path.abspath(__file__))
for a in glob.glob(d+'/out_*_[01].png'):
    b=a[:-5]+str(int(a[-5])+2)+'.png'; f=a.replace('out_','fin_')
    if os.path.exists(f) and os.path.getmtime(f)>os.path.getmtime(a): continue
    im=np.asarray(Image.open(a).convert('RGB')).astype(float)/255; e=Image.open(b).convert('RGB')
    g=sum(np.asarray(e.filter(ImageFilter.GaussianBlur(r))).astype(float)/255*w for r,w in ((5,.4),(20,.6),(55,.8)))
    Image.fromarray(((1-(1-im)*(1-np.clip(g*.7,0,1)))*255).astype('uint8')).resize((960,640),Image.LANCZOS).save(f)

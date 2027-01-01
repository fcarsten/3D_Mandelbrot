import os,sys
from PIL import Image,ImageDraw,ImageFont
d=os.path.dirname(os.path.abspath(__file__)); o=sys.argv[1]; os.makedirs(o,exist_ok=True)
big=ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',36); small=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',24)
V=['from the front','while flying','from the side','at night, headlights on']; sh=Image.new('RGB',(1926,4*646-6),(18,20,26))
for z in range(2):
    for v in range(4):
        im=Image.open(f'{d}/fin_{z}_{v}.png'); g=ImageDraw.Draw(im); k=dict(fill='white',stroke_fill=(0,0,0))
        if v==0: g.text((20,12),['D3  small','D3  large'][z],font=big,stroke_width=3,**k)
        g.text((20,60 if v==0 else 14),V[v],font=small,stroke_width=2,**k); sh.paste(im,(z*966,v*646))
sh.save(f'{o}/solarpunk-dragonfly.jpg',quality=87)

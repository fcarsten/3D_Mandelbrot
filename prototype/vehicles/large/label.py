import os,sys
from PIL import Image,ImageDraw,ImageFont
d=os.path.dirname(os.path.abspath(__file__)); o=sys.argv[1]; os.makedirs(o,exist_ok=True)
big=ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',36); small=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',24)
V=['in flight','while flying','from the side','at night','the cockpit','landed, cargo door open','from the pilot\'s seat','from straight ahead']; sh=Image.new('RGB',(1926,4*646-6),(18,20,26)); k=dict(fill='white',stroke_fill=(0,0,0))
for i,v in enumerate([0,4,2,5,7,6,1,3]):
    im=Image.open(f'{d}/fin_{v}.png'); g=ImageDraw.Draw(im)
    if i==0: g.text((20,12),'Large dragonfly, head as cockpit',font=big,stroke_width=3,**k)
    g.text((20,60 if i==0 else 14),V[v],font=small,stroke_width=2,**k); sh.paste(im,((i%2)*966,(i//2)*646))
sh.save(f'{o}/large-dragonfly.jpg',quality=87)

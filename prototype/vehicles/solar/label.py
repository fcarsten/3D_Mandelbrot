import os,sys
from PIL import Image,ImageDraw,ImageFont
d=os.path.dirname(os.path.abspath(__file__)); o=sys.argv[1]; os.makedirs(o,exist_ok=True)
big=ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',36); small=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',24)
k=dict(fill='white',stroke_fill=(0,0,0))
def sheet(name,title,rows): # rows: landing gear, view, text
    sh=Image.new('RGB',(1926,len(rows)*646-6),(18,20,26))
    for z in range(2):
        for y,(l,v,t) in enumerate(rows):
            im=Image.open(f'{d}/fin_{z}{l}_{v}.png'); g=ImageDraw.Draw(im)
            if y==0: g.text((20,12),['D3  small','D3  large'][z]+title,font=big,stroke_width=3,**k)
            g.text((20,60 if y==0 else 14),t,font=small,stroke_width=2,**k); sh.paste(im,(z*966,y*646))
    sh.save(f'{o}/{name}.jpg',quality=87)
sheet('solarpunk-dragonfly','',[(0,0,'from the front'),(0,1,'while flying'),(0,2,'from the side'),(0,3,'at night, headlights on')])
sheet('solarpunk-dragonfly-legs',', with legs',[(1,0,'in flight, legs folded'),(2,0,'landing, legs out'),(1,2,'in flight'),(2,2,'landing'),(1,1,'while flying')])

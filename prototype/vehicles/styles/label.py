import os,sys
from PIL import Image,ImageDraw,ImageFont
d=os.path.dirname(os.path.abspath(__file__)); o=sys.argv[1]; os.makedirs(o,exist_ok=True)
T=['Steampunk','Shinto pastoral','Solarpunk','Old-World cosy','Iyashikei']; C=['Dragonfly','Crystal swarm']; L='DS'
big=ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',30); small=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',20)
def cell(c,z,s,v,t,u,w=640):
    im=Image.open(f'{d}/fin_{c}{z}{s}_{v}.png').resize((w,w*2//3),Image.LANCZOS); g=ImageDraw.Draw(im); k=dict(fill='white',stroke_fill=(0,0,0))
    if t: g.text((16,10),t,font=big,stroke_width=3,**k)
    g.text((16,48 if t else 12),u,font=small,stroke_width=2,**k); return im
def sheet(name,rows):
    w,h=rows[0][0].size; sh=Image.new('RGB',(len(rows[0])*(w+6)-6,len(rows)*(h+6)-6),(18,20,26))
    for y,r in enumerate(rows):
        for x,i in enumerate(r): sh.paste(i,(x*(w+6),y*(h+6)))
    sh.save(f'{o}/{name}.jpg',quality=86)
for c in (0,1):
    sheet('styles-'+['dragonfly','swarm'][c],[[cell(c,z,s,v,f'{L[c]}{s+1}  {T[s]}' if z+v==0 else '',['small','with pilot'][z]+[', from the front',', while flying'][v]) for z in (0,1) for v in (0,1)] for s in range(5)])
sheet('styles-overview',[[cell(c,z,s,0,f'{L[c]}{s+1}  {T[s]}',C[c]+[', small',', with pilot'][z],560) for c in (0,1) for z in (0,1)] for s in range(5)])

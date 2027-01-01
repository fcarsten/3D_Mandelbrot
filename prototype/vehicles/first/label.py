import os,sys
from PIL import Image,ImageDraw,ImageFont
d=os.path.dirname(os.path.abspath(__file__)); o=sys.argv[1]; os.makedirs(o,exist_ok=True)
N={1:'Ducted quadcopter',2:'Ring wing',3:'Twin-fan flyer',4:'Dragonfly',5:'Manta ray',6:'Jellyfish',7:'Mandelbrot craft',8:'Armillary sphere',9:'Crystal swarm',10:'Paper crane'}
big=ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',34); small=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',22)
def lab(im,t,s=''):
    g=ImageDraw.Draw(im); g.text((20,14),t,font=big,fill='white',stroke_width=3,stroke_fill=(0,0,0))
    if s: g.text((20,58),s,font=small,fill='white',stroke_width=2,stroke_fill=(0,0,0))
    return im
V=['from the front','as seen while flying','at night']
def rows(name,ids):
    W,H=800,533; sh=Image.new('RGB',(W*3+12,(H+6)*len(ids)))
    for y,n in enumerate(ids):
        for v in range(3):
            im=Image.open(f'{d}/fin_{n:02d}_{v}.png').resize((W,H),Image.LANCZOS)
            sh.paste(lab(im,f'{n}  {N[n]}' if v==0 else '',V[v]) if v==0 else lab(im,V[v]) ,(v*(W+6),y*(H+6)))
    sh.save(f'{o}/{name}.png')
rows('technical',[1,2,3]); rows('biological',[4,5,6]); rows('abstract',[7,8,9,10])
W,H=720,480; sh=Image.new('RGB',(W*4+18,(H+6)*3),(18,20,26))
for i,n in enumerate([1,2,3,0,4,5,6,0,7,8,9,10]):
    if n: sh.paste(lab(Image.open(f'{d}/fin_{n:02d}_{0 if n!=6 and n!=10 else 2}.png').resize((W,H),Image.LANCZOS),f'{n}  {N[n]}'),((i%4)*(W+6),(i//4)*(H+6)))
sh.save(f'{o}/overview.png')

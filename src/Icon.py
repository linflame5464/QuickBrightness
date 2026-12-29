from PIL import Image,ImageDraw
from pathlib import Path
from math import cos, sin, pi

def draw(n):
    s=6
    w=n*s
    im=Image.new('RGBA',(w,w))
    d=ImageDraw.Draw(im)
    xy=lambda a:tuple(round(x*w) for x in a)
    d.rounded_rectangle((0,0,w-1,w-1),radius=w*.24,fill='#452776')
    d.rounded_rectangle(xy((.025,.025,.975,.975)),radius=w*.22,fill='#6840B3',outline='#BFA1F5',width=max(1,round(w*.018)))
    for i in range(8):
        c,t=cos(i*pi/4),sin(i*pi/4)
        r1,r2=.28,.375
        x1,y1,x2,y2=xy((.5+r1*c,.5+r1*t,.5+r2*c,.5+r2*t))
        v=round(w*(.075 if n<=24 else .062))
        d.line((x1,y1,x2,y2),fill='#FFF6E1',width=v)
        for x,y in ((x1,y1),(x2,y2)):
            d.ellipse((x-v//2,y-v//2,x+v//2,y+v//2),fill='#FFF6E1')
    d.ellipse(xy((.31,.31,.69,.69)),fill='#FFE094')
    return im.resize((n,n),Image.Resampling.LANCZOS)

sizes=[16,20,24,32,40,48,64,128,256]
draw(256).save(Path(__file__).with_name('QuickBrightness.ico'),sizes=[(s,s) for s in sizes],append_images=[draw(s) for s in sizes[:-1]])

from PIL import Image, ImageDraw, ImageFilter
from pathlib import Path
import random, math, numpy as np, sys
if len(sys.argv) != 3: raise SystemExit("Usage: python paint_fence.py <unpainted-wall.png> <output-directory>")
src=Path(sys.argv[1])
out=Path(sys.argv[2]); out.mkdir(exist_ok=True,parents=True)
im=Image.open(src).convert('RGB')
w,h=im.size
r=random.Random(5931)
rng=np.random.default_rng(382)
fence=Image.new('RGBA',(w,h))
d=ImageDraw.Draw(fence)
# rails barely visible between boards
for y in (h-159,h-49):
    d.rectangle((0,y,w,y+23),fill=(103,67,40,255))
    d.line((0,y+2,w,y+2),fill=(155,104,57,255),width=4)
# 28 planks across 10m tile: about 36cm wide; 1m high
count=28;step=w/count
for i in range(count):
    x0=round(i*step)+4;x1=round((i+1)*step)-4
    bw=x1-x0
    top=h-r.randint(192,220);tip=(x0+x1)//2+r.randint(-4,4)
    sideL=top+r.randint(24,36);sideR=top+r.randint(23,36)
    # narrow dark seam / silhouettes
    poly=[(x0,sideL),(tip,top),(x1,sideR),(x1-1,h+4),(x0+1,h+4)]
    d.polygon([(x-2 if x<tip else x+2,y-2) for x,y in poly], fill=(89,60,35,255))
    shadow=r.randint(-11,13)
    base=(183+shadow,126+shadow,68+shadow//2)
    bw2=bw+10;bh=h-top+10
    a=np.zeros((bh,bw2,4),dtype=np.uint8)
    # warm hand-painted broad vertical brush swathes
    yy,xx=np.mgrid[0:bh,0:bw2]
    n=rng.normal(0,1,(bh,bw2))
    v=4*np.sin(xx/4+r.random()*4+yy/70)+2*np.sin(xx/1.5+yy/23)+n*1.4
    shade=6*np.sin(xx/bw2*math.pi)-5*(xx/bw2)
    for c in range(3):a[:,:,c]=np.clip(np.array(base[c])+v+shade,0,255)
    a[:,:,3]=255
    p=Image.fromarray(a,'RGBA')
    pd=ImageDraw.Draw(p)
    # broken, painterly facets; tiny angular changes rather than a straight glossy gradient
    for j in range(7):
      cx=r.randint(7,bw2-8);y=r.randint(16,bh-4);ll=r.randint(18,85);wid=r.randint(2,8)
      c=tuple(min(255,max(0,k+r.randint(-13,17))) for k in base)+(210,)
      pd.polygon([(cx,y),(cx+wid,y-r.randint(1,7)),(cx+wid//2+1,min(bh,y+ll)),(cx-1,min(bh,y+ll-r.randint(0,9)))],fill=c)
    for j in range(r.randint(2,4)):
      xx0=r.randint(10,bw2-11);y0=r.randint(25,bh-38);length=r.randint(26,80)
      pts=[(xx0+round(1.7*math.sin(q/16+j)),min(bh-1,y0+q)) for q in range(0,length,5)]
      pd.line(pts,fill=tuple(max(0,j-23) for j in base)+(240,),width=r.choice([1,2]))
    if r.random()<.24:
      kx=r.randint(15,bw2-15);ky=r.randint(50,bh-30)
      pd.ellipse((kx-4,ky-10,kx+4,ky+10),outline=(base[0]-25,base[1]-24,base[2]-17,255),width=2)
      pd.ellipse((kx-1,ky-4,kx+1,ky+4),fill=(base[0]-28,base[1]-25,base[2]-17,255))
    # Mask is irregular plank silhouette, slight underlying painted grain retained.
    mask=Image.new('L',(bw2,bh));md=ImageDraw.Draw(mask)
    local=[(xx-x0+4,yy-top+2) for xx,yy in poly]
    md.polygon(local,fill=255)
    fence.paste(p,(x0-4,top-2),mask)
    # thin highlight strokes along left edge and point, very subdued
    d.line([(x0+2,sideL+4),(tip,top+3),(x1-2,sideR+4)],fill=(min(255,base[0]+26),base[1]+25,base[2]+16,255),width=2)
    d.line((x0+2,sideL+9,x0+2,h-15),fill=(base[0]+13,base[1]+12,base[2]+7,255),width=2)
    d.line((x1-2,sideR+1,x1-2,h-10),fill=(base[0]-25,base[1]-22,base[2]-14,255),width=2)
    for y in (h-151,h-42):
      nx=(x0+x1)//2+r.randint(-4,4)
      d.ellipse((nx-3,y-3,nx+3,y+3),fill=(76,72,57,255))
      d.point((nx-1,y-1),fill=(158,145,108,255))
im=Image.alpha_composite(im.convert('RGBA'),fence)
# grass layer: broad jagged paint clumps conceal bottoms, not individual realistic blades
grass=Image.new('RGBA',(w,h))
gd=ImageDraw.Draw(grass)
def polywrap(points,color):
 for dx in (-w,0,w):gd.polygon([(x+dx,y) for x,y in points],fill=color)
for i in range(220):
    x=r.randrange(w);base=h+r.randint(-6,8);hh=r.randint(10,44);wid=r.randint(8,27)
    col=r.choice([(47,115,41,255),(58,138,45,255),(67,148,48,255),(83,163,53,255),(36,99,37,255)])
    pts=[(x-wid,base),(x-wid//2,base-hh//2),(x-wid//3,base-hh),(x+2,base-hh//2),(x+wid//2,base-hh-r.randint(0,9)),(x+wid,base)]
    polywrap(pts,col)
for i in range(350):
    x=r.randrange(w);y=h-r.randint(0,19);l=r.randint(6,22);col=r.choice([(70,150,47,255),(44,116,40,255),(91,167,57,255),(53,130,42,255)])
    polywrap([(x-3,y+6),(x+l//2,y-l),(x+l//2+4,y-l+1),(x+3,y+7)],col)
# subtle small isolated flowers on three clumps; painted warm ivory/pink with dark green stems.
for x,c in [(254,(234,218,137,255)),(1106,(232,181,155,255)),(1741,(238,221,157,255))]:
    y=h-r.randint(25,39)
    gd.line((x,y+16,x+2,y),fill=(39,106,43,255),width=2)
    gd.polygon([(x,y+11),(x-7,y+5),(x-1,y+5)],fill=(69,143,48,255))
    for dx,dy in [(0,-4),(-4,0),(4,0),(0,4)]:
      gd.ellipse((x+dx-3,y+dy-3,x+dx+3,y+dy+3),fill=c)
    gd.ellipse((x-2,y-2,x+2,y+2),fill=(193,134,53,255))
im=Image.alpha_composite(im,grass).convert('RGB')
a=np.asarray(im).copy()
# preserve edge seam pixel equality for exact texture repeat.
a[:,0]=((a[:,0].astype(float)+a[:,-1].astype(float))/2).astype(np.uint8);a[:,-1]=a[:,0]
im=Image.fromarray(a);im.save(out/'Mural_Wall.png')
p=Image.new('RGB',(1280,810),(26,31,36));d=ImageDraw.Draw(p)
d.text((10,10),'WALL / TWO REPEATS',fill='white')
tile=im.resize((640,320),Image.Resampling.LANCZOS)
p.paste(tile,(0,30));p.paste(tile,(640,30))
d.text((10,366),'FENCE DETAIL / painting',fill='white')
p.paste(im.crop((80,h-275,880,h)).resize((1200,412),Image.Resampling.LANCZOS),(35,388))
p.save(out/'Preview.png')

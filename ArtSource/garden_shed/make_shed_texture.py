from pathlib import Path
from PIL import Image, ImageDraw
import numpy as np, random, math
out=Path(__file__).parent;random.seed(723);rng=np.random.default_rng(723)
n=256;atlas=Image.new("RGB",(1024,1024))
palette=[(181,117,61),(191,132,70),(167,104,55),(200,141,77),
         (175,104,49),(194,121,56),(159,93,45),(181,111,52),
         (81,60,52),(99,73,58),(72,57,52),(91,65,52),
         (113,67,41),(87,50,31),(95,105,108),(128,119,101)]
for i,c in enumerate(palette):
 y,x=np.mgrid[0:n,0:n];u=x/n;v=y/n
 if i<12 or i<14:
  wave=math.pi*2*v
  grain=(np.sin(wave*9+np.sin(u*8+wave*2)*.7)*.52+np.sin(wave*23+np.sin(u*12+wave*4))*.2+np.sin(wave*4+u*5)*.28)
  mult=[14,11,9] if i<8 else [11,9,7]
  a=np.zeros((n,n,3))+np.array(c)+grain[:,:,None]*mult
  a+=np.sin(u[:,:,None]*7+v[:,:,None]*9)*[3,2,1]
  a+=rng.normal(0,.9,(n,n,1))
 else:
  a=np.zeros((n,n,3))+np.array(c)+rng.normal(0,2,(n,n,1))
 im=Image.fromarray(np.uint8(np.clip(a,0,255)),'RGB');d=ImageDraw.Draw(im)
 if i<14:
  for _ in range(20):
   y0=random.randint(8,248);x0=random.randint(8,170);length=random.randint(23,86);pts=[(x0+k,y0+int(math.sin(k/18)*1.8)) for k in range(0,length,3)]
   d.line(pts,fill=tuple(max(0,int(v-random.randint(8,16))) for v in c),width=1)
  if i in (0,2,5,7,9,12):
   cx=random.randint(50,190);cy=random.randint(55,195)
   for j in range(3):
    d.ellipse((cx-12-j*8,cy-3-j*2,cx+12+j*8,cy+3+j*2),outline=tuple(max(0,k-17-j*4) for k in c),width=1)
   d.ellipse((cx-5,cy-2,cx+6,cy+2),fill=tuple(max(0,k-32) for k in c))
 atlas.paste(im,((i%4)*n,(i//4)*n))
atlas.save(out/'ShedAtlas.png')

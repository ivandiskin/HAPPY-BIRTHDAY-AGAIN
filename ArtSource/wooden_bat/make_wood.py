from PIL import Image, ImageDraw
import numpy as np, math
from pathlib import Path
p=Path(__file__).parent;n=512; rng=np.random.default_rng(144)
y,x=np.mgrid[0:n,0:n];u=x/n;v=1-y/(n-1)
# cylindrical, tileable wood grain; irregular long growth streaks and carved handle shade
theta=u*math.tau
grain=np.sin(theta*19+2*np.sin(v*10+theta*3))*.5+np.sin(theta*41+.8*np.sin(v*21+theta*5))*.22+np.sin(theta*8+1.5*np.sin(v*7))*.28
base=np.zeros((n,n,3))+[187,126,65]
base+=grain[:,:,None]*[23,20,14]
base+=np.sin(v[:,:,None]*11)*[5,2,1]
# grip darkens near lower base; carved parallel bands, no plastic
grip=np.clip((.30-v)*8,0,1)
base-=grip[:,:,None]*[37,29,16]
for a in [.018,.04,.097,.12,.145,.17,.195,.22]:
 m=np.exp(-((v-a)/.004)**2);base-=m[:,:,None]*[18,15,9]
base+=rng.normal(0,1.9,(n,n,1))
im=Image.fromarray(np.uint8(np.clip(base,0,255)),'RGB');d=ImageDraw.Draw(im)
for center,vy,rx,ry in [(90,122,3,18),(320,210,4,22),(445,301,3,15)]:
 for i in range(3):
  d.ellipse((center-rx-i*3,vy-ry-i*5,center+rx+i*3,vy+ry+i*5),outline=(139+i*5,87+i*4,43+i*3),width=1)
 d.ellipse((center-2,vy-8,center+2,vy+9),fill=(112,68,31))
im.save(p/'WoodenBatWood.png')

from PIL import Image, ImageDraw, ImageFilter
import numpy as np, math, random, os, sys
from pathlib import Path
OUT=Path(sys.argv[1] if len(sys.argv)>1 else Path(__file__).parent); OUT.mkdir(parents=True, exist_ok=True)
random.seed(3827)
rng=np.random.default_rng(436)
SKY=np.array([77,153,220],float)
def periodic_noise(w,h,gx,gy,wrap_y=True):
    a=rng.random((gy+1,gx+1)).astype(np.float32)
    a[:,-1]=a[:,0]
    if wrap_y:a[-1,:]=a[0,:]
    # cubic interpolating periodic lattice in a grid; bicubic on padded image then crop
    a=np.concatenate((a[:,-3:-1],a,a[:,1:3]),axis=1)
    a=np.concatenate((a[-3:-1],a,a[1:3]),axis=0)
    img=Image.fromarray(a,'F').resize((int(w*(gx+5)/gx),int(h*(gy+5)/gy)),Image.Resampling.BICUBIC)
    im=np.asarray(img)
    x=int(w*2.5/gx);y=int(h*2.5/gy)
    return im[y:y+h,x:x+w].copy()-.5
def var_noise(w,h):
    return periodic_noise(w,h,7,5)*.55+periodic_noise(w,h,24,18)*.30+periodic_noise(w,h,95,80)*.15
def curve(x):
    return np.clip(x,0,1)**2*(3-2*np.clip(x,0,1))
def rgba(im):return Image.fromarray(np.uint8(np.clip(im,0,255)),'RGB')
def sky(w,h,wall):
    y=np.arange(h,dtype=float)[:,None]/(h-1)
    n=var_noise(w,h)
    # wall upper boundary stays precisely same sky-blue as ceiling border
    strength=curve(y/.105) if wall else np.ones((h,1))
    base=np.zeros((h,w,3),float)+SKY
    base += strength[:,:,None]*(n[:,:,None]*np.array([12,10,16])+curve(y/.62)[:,:,None]* (np.array([-13,35,-6]) if wall else 0))
    if not wall:
        dist=np.minimum(np.arange(w),np.arange(w)[::-1])[None,:]
        dist=np.minimum(dist,np.minimum(np.arange(h),np.arange(h)[::-1])[:,None])
        base=SKY+(base-SKY)*curve(dist[:,:,None]/70)
    return rgba(base)
def brush(im,x,y,L,W,angle,color,opacity=.9,wrap_x=True,wrap_y=False):
    L=max(5,int(L));W=max(3,int(W))
    # Flat bristle brush: angled strokes with broken dry edges, long narrow fiber gaps,
    # imperfect crimped tips, pressure variation, not rounded ellipse.
    stamp=Image.new('L',(L+8,W+8))
    dr=ImageDraw.Draw(stamp)
    pts=[(4+int(random.uniform(0,.14)*L),4+i) for i in range(0,W+1,max(1,W//13))]
    pts += [(L+3-int(random.uniform(0,.12)*L),4+i) for i in reversed(range(0,W+1,max(1,W//13)))]
    dr.polygon(pts,fill=255)
    a=np.asarray(stamp).astype(float)
    bands=rng.uniform(.55,1.05,(W+8,1))
    bands[rng.random(W+8)<.10]*=.35
    # coarse streaks flowing along brush direction
    f=np.asarray(Image.fromarray(np.uint8(rng.uniform(125,255,(max(2,W//3),max(3,L//19))))).resize((L+8,W+8),Image.Resampling.BILINEAR))/255
    a*= bands * f * opacity
    a=np.uint8(np.clip(a,0,255))
    mask=Image.fromarray(a,'L').rotate(angle,resample=Image.Resampling.BICUBIC,expand=True)
    ix=int(x-mask.width/2);iy=int(y-mask.height/2)
    for dx in ([-im.width,0,im.width] if wrap_x else [0]):
      for dy in ([-im.height,0,im.height] if wrap_y else [0]):
       if ix+dx<im.width and ix+dx+mask.width>0 and iy+dy<im.height and iy+dy+mask.height>0:
        im.paste(tuple(int(c) for c in color),(ix+dx,iy+dy,ix+dx+mask.width,iy+dy+mask.height),mask)
def choose(c,spread=6):
    f=random.uniform(-spread,spread)
    return [max(0,min(255,x+f)) for x in c]
# Build clouds in irregular groupings of flat broad brush strokes. Underpainting mottled tinted white,
# top highlights deliberately overlapping and flat diagonal, not vector outlines.
def cloud(im,x,y,rx,ry,wall=True):
    # ellipse of loosely connected billows (different sizes and centers)
    lobes=[]
    count=random.randint(5,7)
    for j in range(count):
        t=j/(count-1)*2-1
        lobes.append((x+t*rx*.81,y+random.uniform(-.35,.32)*ry+abs(t)*ry*.22,
                      rx*random.uniform(.27,.48),ry*random.uniform(.48,.85)))
    for layer,(col,n,alpha) in enumerate([((143,211,226),45,.62),((204,236,238),72,.75),((243,249,242),85,.9),((254,253,244),38,.86)]):
        for i in range(n):
            cx,cy,lx,ly=random.choice(lobes)
            r=math.sqrt(random.random());t=random.random()*math.tau
            # good painterly shape, sparse edges and bright dominant center
            px=cx+math.cos(t)*lx*r*(1-.08*layer)
            py=cy+math.sin(t)*ly*r*(1-.10*layer)-layer*ry*.07
            L=random.uniform(.18,.44)*rx; W=random.uniform(.09,.27)*ry
            brush(im,px,py,L,W,random.uniform(24,43),choose(col,4),alpha,wall,False)
# wall, full height covers 0..H, bottom green 24% approx
W,H=2048,1024
im=sky(W,H,True)
# Deliberate subtle painted sky bands across the middle of the wall.
for cy,colors in [(220,[(65,159,218),(66,168,219),(77,163,222)]),(393,[(63,177,216),(68,185,214),(64,170,218)]),(516,[(69,187,210),(59,181,210),(63,191,215)])]:
 for _ in range(130):
    brush(im,random.randrange(W),cy+random.uniform(-70,67),random.uniform(85,210),random.uniform(24,60),random.uniform(19,36),choose(random.choice(colors),4),random.uniform(.28,.55),True)
# large broken cloud masses (same brush scale, different sizes)
for p in [(107,242,215,86),(660,173,238,86),(1240,310,216,90),(1696,173,197,80),(1960,419,136,46)]:
    cloud(im,*p)
# irregular but fairly low vegetation horizon with no hills: periodic multilayer bands.
# The horizon edge is broken at paint strokes rather than clean silhouettes.
xx=np.arange(W)/W*math.tau
def green_layer(im,level,base,stroke,n,seed):
    ph=seed
    hline=level + 9*np.sin(3*xx+ph)+5*np.sin(7*xx+ph*2)+4*np.sin(19*xx+ph*.7)
    # color fills underneath, top edge scumbled into sky
    a=np.array(im)
    yy=np.arange(H)[:,None]
    n1=var_noise(W,H)
    alpha=curve((yy-hline[None,:]+3+n1*20)/16)
    target=np.array(base)[None,None,:]+n1[:,:,None]*np.array([40,42,28])
    a=a*(1-alpha[:,:,None])+target*alpha[:,:,None]
    im.paste(rgba(a))
    for i in range(n):
        x=random.randrange(W);y=hline[x]+random.uniform(-24,40)
        brush(im,x,y,random.uniform(48,145),random.uniform(15,39),random.uniform(23,41),
              choose(random.choice(stroke),7),random.uniform(.63,.94),True,False)
    for i in range(n//2):
        x=random.randrange(W);y=random.uniform(level+30,H+8)
        brush(im,x,y,random.uniform(48,140),random.uniform(9,29),random.uniform(17,37),
              choose(random.choice(stroke),7),random.uniform(.63,.94),True,False)
green_layer(im,583,[94,183,57],[(104,188,60),(117,200,63),(81,172,52),(129,205,65)],195,1)
green_layer(im,694,[68,151,49],[(82,163,52),(66,151,57),(53,141,46),(89,169,60)],190,3)
green_layer(im,801,[43,126,49],[(53,138,57),(33,110,42),(43,130,52),(64,146,59)],175,5)
green_layer(im,913,[28,91,41],[(34,103,49),(25,86,41),(20,81,35),(45,117,46)],173,7)
# enforce exact flat top boundary and horizontal repeat by sym blending 5px
arr=np.array(im)
arr[:6]=SKY.astype(np.uint8)
mix=(arr[:,:5].astype(float)+arr[:,-5:][:,::-1].astype(float))/2
for i in range(5):
 a=1-i/5
 arr[:,i]=arr[:,i]*(1-a)+mix[:,i]*a;arr[:,-1-i]=arr[:,-1-i]*(1-a)+mix[:,i]*a
Image.fromarray(arr).save(OUT/'Mural_Wall.png')
# Ceiling: flat coherent sky along borders (tile = 4m), centralized abstract painterly clouds.
im=sky(1024,1024,False)
cloud(im,268,362,160,83,False); cloud(im,696,635,180,94,False); cloud(im,736,238,101,49,False)
a=np.asarray(im).astype(float)
xx=np.minimum(np.arange(1024),np.arange(1024)[::-1])[None,:]
yy=np.minimum(np.arange(1024),np.arange(1024)[::-1])[:,None]
fade=curve(np.minimum(xx,yy)/120)
a=SKY+(a-SKY)*fade[:,:,None]
rgba(a).save(OUT/'Mural_Ceiling.png')
# Verdant turf: scattered flat dry-brush paint stamps, irregular hard-edge silhouette.
W=H=1024
n=periodic_noise(W,H,18,18)*.50+periodic_noise(W,H,54,54)*.3
base=np.zeros((H,W,3))+[65,139,49]+n[:,:,None]*np.array([25,24,15])
im=rgba(base)
# Each stroke has a hard splintered mask, with limited bristle texture and fine broken tips.
def turf_stamp(im,x,y,l,w,angle,col):
    l=int(l);w=int(w);mask=Image.new("L",(l+8,w+8));d=ImageDraw.Draw(mask)
    pts=[]
    for yy in range(3,w+4,2):pts.append((int(random.uniform(0,l*.25))+3,yy))
    for yy in reversed(range(3,w+4,2)):pts.append((l+3-int(random.uniform(0,l*.24)),yy))
    d.polygon(pts,fill=245)
    for i in range(random.randint(2,4)):
        yy=random.randrange(4,w+4)
        end=random.choice([0,l+7])
        d.line((random.randrange(l//3,max(2,l*2//3)),yy,end,yy),fill=random.choice([0,25,75]),width=1)
    mask=mask.rotate(angle,resample=Image.Resampling.BICUBIC,expand=True)
    x=int(x-mask.width/2);y=int(y-mask.height/2)
    for dx in (-1024,0,1024):
      for dy in (-1024,0,1024):
       if x+dx<1024 and x+dx+mask.width>0 and y+dy<1024 and y+dy+mask.height>0:im.paste(tuple(col),(x+dx,y+dy,x+dx+mask.width,y+dy+mask.height),mask)
for count,l,w,palette in [
 (590,(29,76),(9,18),[(47,123,42),(82,155,48),(58,128,47),(94,166,56)]),
 (660,(14,48),(5,12),[(98,170,54),(52,124,43),(79,155,52),(39,108,41),(111,176,65)]),
 (320,(8,23),(3,7),[(106,176,55),(50,122,42),(36,103,39),(125,183,64)])]:
  for i in range(count):
    turf_stamp(im,random.randrange(W),random.randrange(H),random.uniform(*l),random.uniform(*w),random.uniform(28,86),random.choice(palette))
arr=np.array(im);avg=(arr[:,0].astype(float)+arr[:,-1])/2;arr[:,0]=avg;arr[:,-1]=avg
avg=(arr[0].astype(float)+arr[-1])/2;arr[0]=avg;arr[-1]=avg
Image.fromarray(arr).save(OUT/'Turf_Albedo.png')
# contact sheet with tiling preview
preview=Image.new('RGB',(1280,985),(26,32,37))
d=ImageDraw.Draw(preview)
d.text((10,8),'WALL / 2 x seamless horizontal repeat',fill='white')
wall=Image.open(OUT/'Mural_Wall.png').resize((640,320),Image.Resampling.LANCZOS)
preview.paste(wall,(0,30));preview.paste(wall,(640,30))
d.text((12,367),'CEILING / blue paint edge',fill='white')
d.text((653,367),'TURF / seamless 2 x 2 repeat',fill='white')
ceil=Image.open(OUT/'Mural_Ceiling.png').resize((600,600),Image.Resampling.LANCZOS)
preview.paste(ceil,(10,385))
tile=Image.open(OUT/'Turf_Albedo.png').resize((300,300),Image.Resampling.LANCZOS)
for y in range(2):
 for x in range(2):preview.paste(tile,(650+x*300,385+y*300))
preview.save(OUT/'Preview.png')

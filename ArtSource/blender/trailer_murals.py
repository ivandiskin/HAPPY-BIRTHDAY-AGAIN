# Варианты Mural_Wall для новых дворов: тот же рисунок, другой свет, забор и соседские дома. Только numpy внутри Blender.
import bpy, numpy as np, sys, math
T="G:/Projects/HAPPY-BIRTHDAY-AGAIN/Assets/_Game/Art/Textures/"
def load(n):
    im=bpy.data.images.load(T+n); w,h=im.size
    a=np.empty(w*h*4,dtype=np.float32); im.pixels.foreach_get(a)
    return a.reshape(h,w,4)[::-1,:,:3].copy()     # row 0 = top, sRGB values (byte image)
def save(a,n):
    h,w=a.shape[:2]
    im=bpy.data.images.new(n,w,h,alpha=False)
    o=np.ones((h,w,4),np.float32); o[:,:,:3]=np.clip(a,0,1)[::-1]
    im.pixels.foreach_set(o.ravel()); im.filepath_raw=T+n; im.file_format='PNG'; im.save(); print('saved',n)
def ss(a,b,x):
    t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
src=load('Mural_Wall.png'); H,W=src.shape[:2]
Y,X=np.mgrid[0:H,0:W].astype(np.float32)
r,g,b=src[...,0],src[...,1],src[...,2]
v=src.max(-1); mn=src.min(-1); sat=(v-mn)/np.maximum(v,1e-3)
sky=ss(.02,.14,b-g*.72-r*.12)*ss(640,560,Y)
cloud=ss(.42,.12,sat)*ss(.7,.85,v)*(Y<520)
sky_or=np.clip(sky+cloud,0,1)
wood=ss(.05,.14,r-g)*ss(.08,.2,r-b)*(Y>780)     # доски и щели
rng=np.random.default_rng(4)
def noise(gx,gy):
    a=rng.random((gy+3,gx+1)); a[:,-1]=a[:,0]
    xi=X/W*gx; yi=Y/H*gy; x0=xi.astype(int); y0=yi.astype(int); fx=xi-x0; fy=yi-y0
    fx=fx*fx*(3-2*fx); fy=fy*fy*(3-2*fy); x1=np.minimum(x0+1,gx)
    return (a[y0,x0]*(1-fx)+a[y0,x1]*fx)*(1-fy)+(a[y0+1,x0]*(1-fx)+a[y0+1,x1]*fx)*fy-.5
# мазок под тем же углом, что и у оригинала
def brush():
    n=np.zeros((H,W),np.float32)
    gx,gy=rng.random((64,257)),0
    u=(X*.86-Y*.5); w=(X*.5+Y*.86)
    a=rng.random((512,64)); ui=u/90; wi=w/7
    u0=np.floor(ui).astype(int); w0=np.floor(wi).astype(int); fu=ui-u0; fw=wi-w0
    s=lambda p,q:a[q%512,p%64]
    return (s(u0,w0)*(1-fu)+s(u0+1,w0)*fu)*(1-fw)+(s(u0,w0+1)*(1-fu)+s(u0+1,w0+1)*fu)*fw-.5
st=brush()
def mix(a,c,m): return a*(1-m[...,None])+np.asarray(c,np.float32)*m[...,None] if np.ndim(c)==1 else a*(1-m[...,None])+c*m[...,None]
def grad(stops):
    out=np.zeros((H,W,3),np.float32)
    ys=[s[0]*H for s in stops]
    for i in range(3): out[...,i]=np.interp(Y[:,0],ys,[s[1][i]/255 for s in stops])[:,None]
    return out
def poly(im,pts,col,jag=3.0,tone=.10):
    # выпуклый многоугольник с рваным мазковым краем
    m=np.full((H,W),1e9,np.float32); n=len(pts)
    area=sum(pts[i][0]*pts[(i+1)%n][1]-pts[(i+1)%n][0]*pts[i][1] for i in range(n)); sg=1 if area>0 else -1
    for i in range(n):
        (x0,y0),(x1,y1)=pts[i],pts[(i+1)%n]; L=math.hypot(x1-x0,y1-y0)
        m=np.minimum(m,sg*((x1-x0)*(Y-y0)-(y1-y0)*(X-x0))/L)
    a=ss(-1.2,1.2,m+st*jag*2)
    c=np.asarray(col,np.float32)/255*(1+st[...,None]*tone*2)
    return im*(1-a[...,None])+c*a[...,None]
def house(im,x,base,w,h,wall,roof,win=(255,240,190)):
    im=poly(im,[(x-w/2,base),(x+w/2,base),(x+w/2,base-h),(x-w/2,base-h)],wall)
    im=poly(im,[(x+w*.22,base-h-10),(x+w*.33,base-h-10),(x+w*.33,base-h-h*.95),(x+w*.22,base-h-h*.95)],(176,92,78))
    im=poly(im,[(x-w*.60,base-h+8),(x+w*.60,base-h+8),(x+w*.12,base-h-h*.85),(x-w*.12,base-h-h*.85)],roof)
    for k in(-.24,.22):
        cx=x+w*k; ww=w*.09; hh=h*.24; cy=base-h*.56
        im=poly(im,[(cx-ww-5,cy+hh+5),(cx+ww+5,cy+hh+5),(cx+ww+5,cy-hh-5),(cx-ww-5,cy-hh-5)],(255,253,246),1)
        im=poly(im,[(cx-ww,cy+hh),(cx+ww,cy+hh),(cx+ww,cy-hh),(cx-ww,cy-hh)],win,1)
        im=poly(im,[(cx-2.5,cy+hh),(cx+2.5,cy+hh),(cx+2.5,cy-hh),(cx-2.5,cy-hh)],(255,253,246),0)
    return im
lum=(r*.3+g*.59+b*.11)
def scene(skystops,cloudcol,houses,hedge,plank):
    sk=grad(skystops)*(1+st[...,None]*.07)
    base=mix(sk,np.clip(np.asarray(cloudcol,np.float32)/255*(.9+.1*v[...,None]),0,1),cloud)
    for hs in houses: base=house(base,*hs)
    green=1-sky_or
    hed=np.clip(src*np.asarray(hedge,np.float32),0,1)
    im=mix(base,hed,green)
    # доски: свой цвет для каждой, рисунок дерева сохраняется
    det=np.clip(lum/.55,0,1.25)
    idx=np.floor(X/(W/28)).astype(int)
    pal=np.asarray(plank,np.float32)/255
    pc=pal[idx%len(pal)]*(det[...,None]*.42+.60)
    seam=ss(.33,.22,lum)
    pc=pc*(1-seam[...,None]*.55)
    return mix(im,np.clip(pc,0,1),wood*(Y>800))
# двор с барбекю: тёплый полдень, белый штакетник, соседские крыши
save(scene([(0,(98,176,232)),(.22,(120,200,240)),(.42,(196,232,236)),(.56,(255,232,190)),(1,(255,232,190))],(255,253,246),
  [(250,640,250,120,(255,221,150),(222,92,84)),(1010,640,290,130,(190,226,240),(86,120,186)),(1650,640,250,115,(255,190,196),(150,104,160))],
  (1.12,1.05,.80),[(255,253,247),(250,246,240)]),'Mural_WallBBQ.png')
# площадка: сиренево-розовое небо, разноцветный забор
save(scene([(0,(126,132,232)),(.25,(170,150,240)),(.42,(240,170,220)),(.56,(255,205,190)),(1,(255,205,190))],(255,244,250),[],
  (.80,1.05,1.05),[(255,104,120),(255,176,66),(255,226,92),(112,206,112),(84,182,240),(176,128,236)]),'Mural_WallPlay.png')
# небо без земли: комната с лестницей
a=grad([(0,(77,153,220)),(.45,(112,188,232)),(.75,(190,226,238)),(1,(244,232,226))])*(1+st[...,None]*.06)
a[0:6]=np.array([77,153,220])/255
def puff(im,cx,cy,s,k):
    for i in range(k):
        t=rng.uniform(-1,1); x=cx+t*s; y=cy+rng.uniform(-.25,.2)*s*(1-abs(t)*.6); L=rng.uniform(.18,.42)*s; Wd=rng.uniform(.07,.15)*s
        for o in(-W,0,W):
            if abs(x+o-W/2)>W/2+L: continue
            dx=X-x-o; dy=Y-y; u=dx*.87-dy*.5; w=dx*.5+dy*.87
            m=ss(1.05,.8,np.maximum(np.abs(u)/L,np.abs(w)/Wd)+st*.5)*.75
            im=mix(im,np.array([255,253,247])/255*(1-.05*rng.random()),m)
    return im
for c in[(230,300,190,34),(800,560,240,40),(1330,250,170,30),(1760,640,230,40),(480,850,260,42),(1200,880,300,46),(1980,420,120,20)]: a=puff(a,*c)
save(a,'Mural_WallSky.png')
# картон
S=512; yy,xx=np.mgrid[0:S,0:S].astype(np.float32)
f=np.sin(xx/S*2*np.pi*32)*.030
gr=rng.normal(0,.012,(S,S))
c=np.array([232,192,142],np.float32)/255
card=np.clip(c*(1+f[...,None]+gr[...,None]),0,1); 
H,W=S,S
save(card.astype(np.float32),'Cardboard.png')

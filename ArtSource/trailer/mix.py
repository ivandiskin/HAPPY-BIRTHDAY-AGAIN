# Временная музыка + звуки игры из журналов съёмки -> trailer.wav
import numpy as np, wave, os, glob, sys
import aud
SR=44100; P=os.path.abspath(os.path.dirname(__file__)+"/../..").replace("\\","/")+"/"; R=P+"Recordings/trailer/"
START={"01":0,"02":4,"03":12,"04":17,"05":24,"06":30,"07":36,"08":41,"09":47,"10":53,"11":58}
END=61.5; N=int(END*SR)
rng=np.random.default_rng(7)
def buf(): return np.zeros((N+SR*4,2),np.float32)
def add(b,x,t,g=1.,pan=0.):
    i=int(t*SR)
    if x.ndim==1:
        a=(pan+1)*np.pi/4; x=np.stack([x*np.cos(a),x*np.sin(a)],1)*1.2
    if i<0: x=x[-i:]; i=0
    n=min(len(x),len(b)-i)
    if n>0: b[i:i+n]+=x[:n]*g
def T(d): return np.arange(int(d*SR))/SR
def hz(m): return 440*2**((m-69)/12)
def fadeout(x,d=.01):
    k=min(len(x),int(d*SR)); x=x.copy(); x[-k:]*=np.linspace(1,0,k); return x
# ---------- инструменты ----------
def toy(m,d=1.2,det=0.):
    t=T(d); f=hz(m+det); x=0
    for r,a,k in((1,1,3.2),(2.0,.35,5),(3.01,.28,7),(5.43,.16,12),(8.9,.07,22)): x=x+a*np.sin(2*np.pi*f*r*t)*np.exp(-k*t)
    x+=rng.normal(size=len(t))*np.exp(-t*240)*.12
    return fadeout(x*.45)
def glock(m,d=1.4):
    t=T(d); f=hz(m); return fadeout((np.sin(2*np.pi*f*t)*np.exp(-3.5*t)+.4*np.sin(2*np.pi*f*2.76*t)*np.exp(-8*t)+.2*np.sin(2*np.pi*f*5.4*t)*np.exp(-16*t))*.4)
def pluck(m,d=.8,bright=.5,det=0.):
    f=hz(m+det); L=max(2,int(SR/f)); n=int(d*SR); b=rng.uniform(-1,1,L); 
    b=np.convolve(np.r_[b,b],[1-bright*.5,bright*.5],'same')[:L]
    out=np.empty(n+L); out[:L]=b; i=L; dec=.996
    while i<n+L:                       # Карплус—Стронг блоками по периоду
        prev=out[i-L:i]; s=np.r_[out[i-L-1] if i>L else 0,prev[:-1]]
        blk=dec*(.5*prev+.5*s); k=min(L,n+L-i); out[i:i+k]=blk[:k]; i+=k
    return fadeout(out[L:]*.5,.05)
def whistle(m,d,det=0.):
    t=T(d); f=hz(m+det)*(1+.006*np.sin(2*np.pi*5.5*t)*np.clip(t*3-.3,0,1)); ph=2*np.pi*np.cumsum(f)/SR
    e=np.minimum(1,t/.03)*np.minimum(1,(d-t)/.07)
    return (np.sin(ph)+.12*np.sin(2*ph)+.03*rng.normal(size=len(t)))*e*.3
def kick():
    t=T(.3); return np.sin(2*np.pi*(50*t+ 9*(1-np.exp(-t*28))))*np.exp(-t*13)*.9
def clap():
    t=T(.22); x=rng.normal(size=len(t)); x=np.diff(np.r_[0,x]); e=sum(np.exp(-np.maximum(t-o,0)*(170 if o<.02 else 26))*(t>=o) for o in(0,.011,.022)); 
    return np.convolve(x*e,np.ones(3)/3,'same')*.3
def shaker(a=1):
    t=T(.07); return np.diff(np.r_[0,rng.normal(size=len(t))])*np.exp(-t*60)*np.minimum(1,t/.006)*.14*a
def reverb(x,d=1.6,wet=.25,lp=6):
    n=int(d*SR); t=np.arange(n)/SR; ir=rng.normal(size=(n,2))*np.exp(-t*6.9/d)[:,None]
    ir=np.apply_along_axis(lambda c:np.convolve(c,np.ones(lp)/lp,'same'),0,ir); ir/=np.sqrt((ir**2).sum(0))
    L=len(x)+n; F=1<<int(np.ceil(np.log2(L)))
    y=np.fft.irfft(np.fft.rfft(x,F,0)*np.fft.rfft(ir,F,0),F,0)[:len(x)]
    return (x*(1-wet*.4)+y*wet).astype(np.float32)
# ---------- мелодия «С днём рождения» (общественное достояние), 4/4 ----------
PH=[[(-1,.5,67),(-.5,.5,67),(0,1,69),(1,1,67),(2,2,72),(4,3,71)],
    [(-1,.5,67),(-.5,.5,67),(0,1,69),(1,1,67),(2,2,74),(4,3,72)],
    [(-1,.5,67),(-.5,.5,67),(0,1,79),(1,1,76),(2,1,72),(3,1,71),(4,3,69)],
    [(-1,.5,77),(-.5,.5,77),(0,1,76),(1,1,72),(2,2,74),(4,3,72)]]
C,G,F,G7=(60,64,67,72),(59,62,67,71),(60,65,69,72),(59,62,65,67)
CH=[(C,G),(G7,C),(C,F),((F,C),C)]
ROOT={C:36,G:43,F:41,G7:43}
B=.5
def minor(m): return m-1 if m%12 in(4,9,11) else m
def band(b,ph,t0,lvl=1.,lead='whistle',drums=True,mn=False,det=0.,upto=99,wob=0.):
    M=(lambda m:minor(m)) if mn else (lambda m:m)
    end=t0+upto
    for o,d,m in PH[ph]:
        t=t0+o*B
        if t>=end: continue
        dd=det+wob*np.sin(t*3.1)
        if lead=='whistle': add(b,whistle(M(m)+12,d*B*.95,dd),t,.5*lvl,-.1)
        add(b,toy(M(m)+12,1.,dd),t,.55*lvl,.2)
        if d>=1 and lead=='whistle': add(b,glock(M(m)+24),t,.16*lvl,.45)
    for bar,ch in enumerate(CH[ph]):
        for q in range(8):
            t=t0+bar*2+q*.25
            if t>=end: continue
            c=ch if isinstance(ch[0],int) else ch[q//4]
            if q in(0,2,3,5,6,7):          # укулеле
                notes=c if q in(0,2,5,7) else c[::-1]
                for i,m in enumerate(notes): add(b,pluck(M(m)+7*0+12*0,.45,.6,det),t+i*.011,(.34 if q%2==0 else .22)*lvl,-.35)
            if q in(0,3,4): add(b,pluck(M(ROOT[c]) + (12 if ROOT[c]<40 else 0),.6,.95,det),t,.85*lvl)
            if drums:
                add(b,shaker(1 if q%2 else .6),t,lvl,.5)
                if q in(0,4): add(b,kick(),t,.8*lvl)
                if q in(2,6): add(b,clap(),t,.85*lvl,.1)
mus=buf()
# 0–4: одно игрушечное пианино
for t,m in((.35,67),(.72,67),(1.0,69),(1.55,67),(2.1,72),(2.75,71)): add(mus,toy(m+12,1.6),t,.6,.1); add(mus,glock(m+24),t,.1,-.3)
for t,c in((1.0,C),(2.75,G)):
    for i,m in enumerate(c): add(mus,pluck(m,1.6,.7),t+i*.05,.3,-.3)
band(mus,0,4); band(mus,1,8); band(mus,2,12); band(mus,3,16,upto=3.0)
t=T(.7); riser=rng.normal(size=len(t))*t**2; add(mus,np.diff(np.r_[0,riser])*.35,18.55)
band(mus,0,20,1.08); band(mus,1,24,1.08); band(mus,2,28,1.08)
# 31.25: плёнка останавливается
a=int(31.25*SR); L=int(1.15*SR); sp=np.linspace(1,0,L)**1.3; pos=a+np.cumsum(sp); i0=pos.astype(int); fr=(pos-i0)[:,None]
seg=mus[i0]*(1-fr)+mus[i0+1]*fr; seg*=np.linspace(1,.55,L)[:,None]; seg[-400:]*=np.linspace(1,0,400)[:,None]
mus[a:]=0; mus[a:a+L]=seg
# 33.9–40.5: пианино пробует снова, но не строит
q=buf()
for t,m,d in((33.9,67,-.15),(34.25,67,-.2),(34.62,69,-.25),(35.3,67,-.4),(36.4,71,-.6),(38.2,67,-.3),(38.7,67,-.35),(39.3,68,-.5),(40.2,66,-.7)): add(q,toy(m+12,2.,d),t,.2,.15)
mus+=reverb(q,2.6,.6)
# 41–47.5: снова весело, но в миноре и чуть плывёт; обрыв на свече
k=buf(); band(k,0,41,1.08,mn=True,det=-.12,wob=.12); band(k,1,45,1.08,mn=True,det=-.18,wob=.2,upto=2.5)
c=int(47.52*SR); k[c-300:c]*=np.linspace(1,0,300)[:,None]; k[c:]=0
mus+=k
mus=reverb(mus,1.1,.16)
# ---------- фоны и низ ----------
low=buf()
def drone(t0,d,f,g,a=1.5,r=1.):
    t=T(d); e=np.minimum(1,t/a)*np.minimum(1,(d-t)/r); x=(np.sin(2*np.pi*f*t)+.6*np.sin(2*np.pi*f*1.006*t+1)+.35*np.sin(2*np.pi*f*2.01*t)+.12*np.sin(2*np.pi*f*3.02*t))*e; add(low,x,t0,g)
drone(32.2,8.7,49,.10,2.5,.4); drone(47.6,5.4,41,.20,1.2,.15); drone(54.7,1.9,46,.13,.8,.7)
for t0 in np.arange(48.4,52.9,.92):                    # сердце
    t=T(.22); th=np.sin(2*np.pi*46*t)*np.exp(-t*20)*np.minimum(1,t/.006); add(low,th,t0,.55); add(low,th,t0+.24,.34)
t=T(1.9); e=(t/1.9)**2                                 # свист к щелчку лампы
CLICK=float(os.environ.get("CLICK","51.2"))
x=sum(np.sin(2*np.pi*f*(1+.02*t)*t) for f in(1180,1251,1337))*e*.03; add(low,x,CLICK-1.9)
t=T(1.6); add(low,np.sin(2*np.pi*(38*t+5*(1-np.exp(-t*9))))*np.exp(-t*2.6),CLICK,.45)
low=reverb(low,2.2,.3)
# ---------- звуки игры ----------
_c={}
def load(p):
    if p not in _c:
        s=aud.Sound(p).resample(SR,2 if hasattr(aud,'RESAMPLE_QUALITY_MEDIUM') else False) if False else aud.Sound(p)
        d=np.array(s.data(),np.float32); sr=s.specs[0]
        if d.ndim==1: d=d[:,None]
        if sr!=SR:
            n=int(len(d)*SR/sr); xi=np.arange(n)*sr/SR; d=np.stack([np.interp(xi,np.arange(len(d)),d[:,c]) for c in range(d.shape[1])],1)
        _c[p]=d
    return _c[p]
def pitch(d,p):
    n=int(len(d)/p); xi=np.arange(n)*p; return np.stack([np.interp(xi,np.arange(len(d)),d[:,c]) for c in range(d.shape[1])],1)
sfx=buf(); cnt=0; miss=set()
for s,t0 in START.items():
    f=R+s+"/sounds.tsv"
    if not os.path.exists(f): continue
    for line in open(f,encoding="utf-8"):
        w=line.rstrip("\n").split("\t")
        if len(w)<5: continue
        t,file,g,p,pan=float(w[0]),w[1],float(w[2]),float(w[3]),float(w[4])
        if not os.path.exists(P+file): miss.add(file); continue
        if s=="06" and "thud" in file: g*=2.6              # стук из сарая — главное в сцене
        d=pitch(load(P+file),p); add(sfx,d.mean(1).astype(np.float32),t0+t,g,pan); cnt+=1
print("звуков",cnt,"не найдено",miss)
def bed(file,t0,t1,g,fi=.3,fo=.3,p=1.,off=0.):
    d=pitch(load(P+"Assets/_Game/Audio/"+file),p); n=int((t1-t0)*SR); o=int(off*SR); d=np.resize(np.tile(d,(2+(n+o)//len(d),1)),((2+(n+o)//len(d))*len(d),d.shape[1]))[o:o+n].copy()
    if d.shape[1]==1: d=np.repeat(d,2,1)
    e=np.minimum(1,np.arange(n)/SR/max(fi,.001))*np.minimum(1,(n-np.arange(n))/SR/max(fo,.001)); return d*e[:,None]*g,t0
beds=buf()
for a in(("day_ambience.wav",0,31.6,.20,.4,.5),("day_ambience.wav",31.6,41,.07,.2,.3,.96,10),("day_ambience.wav",41,47.5,.14,.1,.01,1,20),("room_tone.wav",47.6,53,.32,.8,.05),("room_tone.wav",53,58,.11,.05,.02,.7,8)): x,t0=bed(*a); add(beds,x,t0)
mb=buf(); x,t0=bed("music_box.mp3",53.4,58.,.20,.6,.03,.74); add(mb,x,t0); mb=reverb(mb,3.,.55); mb[int(58.*SR):]=0
end=buf()                                               # титул
for t,m in((58.45,67),(58.8,67),(59.5,68)): add(end,toy(m+12,2.4,-.25),t,.42)
t=T(2.2); add(end,np.sin(2*np.pi*(41*t+7*(1-np.exp(-t*8))))*np.exp(-t*2),59.5,.6)
end=reverb(end,2.6,.5)
# музыка уступает место сильным ударам
env=np.abs(sfx).max(1); w=int(.05*SR); h=np.r_[env,np.zeros((-len(env))%w)].reshape(-1,w).max(1)
for i in range(1,len(h)): h[i]=max(h[i],h[i-1]*.82)
duck=1-np.clip(np.interp(np.arange(len(env)),np.arange(len(h))*w,h),0,1)*.38
mixd=mus*.62*duck[:,None]+low*.8+sfx*.85+beds+mb+end
mixd=mixd[:N]; mixd[-int(.4*SR):]*=np.linspace(1,0,int(.4*SR))[:,None]
mixd=np.tanh(mixd*1.15)*.89
for n,v in(("музыка",mus*.62),("звуки",sfx*.85),("итог",mixd)):
    r=[20*np.log10(np.sqrt((v[int(i*SR):int((i+3)*SR)]**2).mean())+1e-6) for i in range(0,60,3)]; print(n," ".join("%.0f"%z for z in r),"пик %.2f"%np.abs(v).max())
w=wave.open(R+"trailer.wav","wb"); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((mixd*32767).astype("<i2").tobytes()); w.close(); print("OK")

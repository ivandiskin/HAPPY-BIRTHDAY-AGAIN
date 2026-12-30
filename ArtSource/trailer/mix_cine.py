# Музыкальная шкатулка + звуки игры из журналов съёмки -> cine.wav
# blender --background --factory-startup --python mix_cine.py
import numpy as np, wave, os, json, aud
SR=44100; D=os.path.dirname(os.path.abspath(__file__)); P=os.path.abspath(D+"/../..").replace("\\","/")+"/"; R=P+"Recordings/trailer/"
S={}; LEN={}; t=0.
for s,d in json.load(open(D+"/cine.json"))["shots"]: S[s]=t; LEN[s]=d; t+=d
END=t; N=int(END*SR); rng=np.random.default_rng(7)
def buf(): return np.zeros((N+SR*4,2),np.float32)
def add(b,x,t,g=1.,pan=0.):
    i=int(t*SR)
    if x.ndim==1:
        a=(pan+1)*np.pi/4; x=np.stack([x*np.cos(a),x*np.sin(a)],1)*1.2
    if i<0: x=x[-i:]; i=0
    n=min(len(x),len(b)-i)
    if n>0: b[i:i+n]+=x[:n]*g
def T(d): return np.arange(int(d*SR))/SR
def reverb(x,d=1.6,wet=.25,lp=6):
    n=int(d*SR); t=np.arange(n)/SR; ir=rng.normal(size=(n,2))*np.exp(-t*6.9/d)[:,None]
    ir=np.apply_along_axis(lambda c:np.convolve(c,np.ones(lp)/lp,'same'),0,ir); ir/=np.sqrt((ir**2).sum(0))
    F=1<<int(np.ceil(np.log2(len(x)+n))); y=np.fft.irfft(np.fft.rfft(x,F,0)*np.fft.rfft(ir,F,0),F,0)[:len(x)]
    return (x*(1-wet*.4)+y*wet).astype(np.float32)
_c={}
def load(p):
    if p not in _c:
        s=aud.Sound(p); d=np.array(s.data(),np.float32); sr=s.specs[0]
        if d.ndim==1: d=d[:,None]
        if sr!=SR: d=pitch(d,sr/SR)
        _c[p]=d
    return _c[p]
def pitch(d,p):
    xi=np.arange(int(len(d)/p))*p; return np.stack([np.interp(xi,np.arange(len(d)),d[:,c]) for c in range(d.shape[1])],1)
# ---------- шкатулка: одна лента на весь ролик, меняется только её скорость ----------
box=load(P+"Assets/_Game/Audio/music_box.mp3"); L=int(16*SR); loop=box[:L].copy(); loop[:len(box)-L]+=box[L:]
if loop.shape[1]==1: loop=np.repeat(loop,2,1)
n33,n32,n34,n36=S["33"],S["32"],S["34"],S["36"]; out=n32+7.5
K=[(0,1),(n33-.02,1),(n33+.35,.72),(n32-.05,.72),(n32,1),(n32+3,1.08),(n32+6,1.5),(n32+7.3,2.),(out,2.),(out+.45,0),(n34,0),(n34+.01,.6),(n34+9,.6),(n36,.6),(n36+.01,.8),(n36+3.4,.72),(n36+4.8,.3),(END+4,.3)]
tm=np.arange(N+SR*4)/SR; sp=np.interp(tm,[k[0] for k in K],[k[1] for k in K]); pos=np.cumsum(sp)
V=[(0,.0),(.25,1),(n33,1),(n33+.4,.8),(n32,.8),(n32+.1,1),(out,1.1),(out+.45,.5),(out+.46,0),(n34,0),(n34+.4,.7),(S["35"]+2.8,.75),(S["35"]+3.6,.0),(n36+.3,0),(n36+.5,.95),(END-1,.8),(END,0),(END+4,0)]
vol=np.interp(tm,[k[0] for k in V],[k[1] for k in V])
i0=pos.astype(np.int64); fr=(pos-i0)[:,None]; mus=(loop[i0%L]*(1-fr)+loop[(i0+1)%L]*fr)*vol[:,None]
night=((tm>n33)&(tm<n32))|(tm>n34); wetm=reverb(mus*night[:,None],3.2,.65); mus=reverb(mus*~night[:,None],1.4,.22)+wetm
# ---------- низ и фоны ----------
low=buf()
def drone(t0,d,f,g,a=1.5,r=.5):
    t=T(d); e=np.minimum(1,t/a)*np.minimum(1,(d-t)/r); add(low,(np.sin(2*np.pi*f*t)+.6*np.sin(2*np.pi*f*1.006*t+1)+.35*np.sin(2*np.pi*f*2.01*t)+.15*np.sin(2*np.pi*f*3.02*t))*e,t0,g)
drone(n33,6,41,.16,1.2,.1); drone(n32+4,3.5,49,.08,3,.1); drone(n34,8.2,43,.14,1.,.6)
for t0 in np.arange(n34+.5,S["35"]+3,1.):
    t=T(.22); th=np.sin(2*np.pi*46*t)*np.exp(-t*20)*np.minimum(1,t/.006); add(low,th,t0,.4); add(low,th,t0+.24,.25)
for t0,g in((n33+3.9,.35),(n36+.5,.3),(n36+2,.6)):
    t=T(2.); add(low,np.sin(2*np.pi*(40*t+6*(1-np.exp(-t*8))))*np.exp(-t*2.2),t0,g)
low=reverb(low,2.2,.3)
beds=buf()
def bed(file,t0,t1,g,fi=.3,fo=.3,p=1.,off=0.):
    d=pitch(load(P+"Assets/_Game/Audio/"+file),p); n=int((t1-t0)*SR); o=int(off*SR); k=2+(n+o)//len(d); d=np.tile(d,(k,1))[o:o+n].copy()
    if d.shape[1]==1: d=np.repeat(d,2,1)
    add(beds,d*(np.minimum(1,np.arange(n)/SR/fi)*np.minimum(1,(n-np.arange(n))/SR/fo))[:,None],t0,g)
bed("day_ambience.wav",0,n33,.17,.8,.1); bed("room_tone.wav",n33,n32,.28,.4,.05); bed("day_ambience.wav",n32,out,.12,.1,.05,1.6); bed("room_tone.wav",n34,n36,.28,.3,.3)
# ---------- звуки игры ----------
sfx=buf(); cnt=0; miss=set()
for s,t0 in S.items():
    f=R+s+"/sounds.tsv"
    if not os.path.exists(f): continue
    seen={}
    for line in open(f,encoding="utf-8"):
        w=line.rstrip("\n").split("\t")
        if len(w)<5: continue
        t,file,g,p,pan=float(w[0]),w[1],float(w[2]),float(w[3]),float(w[4])
        if s=="36" or t>=LEN[s]: continue
        if t<.7 and s not in("26",) and "thud" in file and g>.5: continue      # игрок «приземляется» в начале дубля
        if not os.path.exists(P+file): miss.add(file); continue
        k=int(t/.05); seen[k]=seen.get(k,0)+1
        if seen[k]>4: g*=4/seen[k]                                             # лавина одинаковых звуков в горе конфет
        if s=="33" and "thud" in file: g*=2.4
        if s=="30": g*=.7
        add(sfx,pitch(load(P+file),p).mean(1).astype(np.float32),t0+t,g,pan); cnt+=1
print("звуков",cnt,"не найдено",miss)
env=np.abs(sfx).max(1); w=int(.05*SR); h=np.r_[env,np.zeros((-len(env))%w)].reshape(-1,w).max(1)
for i in range(1,len(h)): h[i]=max(h[i],h[i-1]*.82)
duck=1-np.clip(np.interp(np.arange(len(env)),np.arange(len(h))*w,h),0,1)*.3
M,X=mus*1.1*duck[:,None],sfx*.95
mix=(M+low*.8+X+beds)[:N]; mix[-int(.5*SR):]*=np.linspace(1,0,int(.5*SR))[:,None]; mix=np.tanh(mix*1.15)*.89
for n,v in(("музыка",M),("звуки ",X),("итог  ",mix)):
    print(n," ".join("%s:%.0f"%(s,20*np.log10(np.sqrt((v[int(a*SR):int((a+4)*SR)]**2).mean())+1e-6)) for s,a in S.items()),"пик %.2f"%np.abs(v).max())
w=wave.open(R+"cine.wav","wb"); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((mix*32767).astype("<i2").tobytes()); w.close(); print("OK",END)

# Третий трейлер: музыкальная шкатулка + только нужные звуки игры -> Recordings/trailer/third.wav
# python mix_third.py ffmpeg   (python от Blender: внутри есть numpy)
import numpy as np, wave, os, json, subprocess, sys
FF=sys.argv[1]; SR=48000; D=os.path.dirname(os.path.abspath(__file__)); P=os.path.abspath(D+"/../..").replace("\\","/")+"/"; R=P+"Recordings/trailer/"; A=P+"Assets/_Game/Audio/"
S={}; LEN={}; OFF={}; t=0.
for s,d,o in json.load(open(D+"/third.json"))["shots"]: S[s]=t; LEN[s]=d; OFF[s]=o; t+=d
END=t; N=int(END*SR); PAD=SR*4; rng=np.random.default_rng(7); tm=np.arange(N+PAD)/SR
# Фон, шаги, скрипы, погремушки, подбор предметов и клики в ролик не идут.
KEEP=("hit_","break_","crunch","candy_","balloon_pop","candle_out","blow","buy","swing_bat","thump")
def buf(): return np.zeros((N+PAD,2),np.float32)
def add(b,x,t,g=1.,pan=0.):
    i=int(t*SR)
    if x.ndim==1:
        a=(pan+1)*np.pi/4; x=np.stack([x*np.cos(a),x*np.sin(a)],1)*1.2
    if i<0: x=x[-i:]; i=0
    n=min(len(x),len(b)-i)
    if n>0: b[i:i+n]+=x[:n]*g
def reverb(x,d=1.6,wet=.25,lp=6):
    n=int(d*SR); t=np.arange(n)/SR; ir=rng.normal(size=(n,2))*np.exp(-t*6.9/d)[:,None]
    ir=np.apply_along_axis(lambda c:np.convolve(c,np.ones(lp)/lp,'same'),0,ir); ir/=np.sqrt((ir**2).sum(0))
    F=1<<int(np.ceil(np.log2(len(x)+n))); y=np.fft.irfft(np.fft.rfft(x,F,0)*np.fft.rfft(ir,F,0),F,0)[:len(x)]
    return (x*(1-wet*.4)+y*wet).astype(np.float32)
def lowpass(x,f):
    X=np.fft.rfft(x,axis=0); fr=np.fft.rfftfreq(len(x),1/SR); h=1/(1+(fr/f)**4); return np.fft.irfft(X*(h[:,None] if x.ndim>1 else h),len(x),axis=0).astype(np.float32)
_c={}
def load(p):
    if p not in _c: _c[p]=np.frombuffer(subprocess.run([FF,"-v","error","-i",p,"-f","f32le","-ac","2","-ar",str(SR),"-"],capture_output=True,check=True).stdout,np.float32).reshape(-1,2)
    return _c[p]
def pitch(d,p):
    xi=np.arange(int(len(d)/p))*p; return np.stack([np.interp(xi,np.arange(len(d)),d[:,c]) for c in range(d.shape[1])],1)
def curve(K): return np.interp(tm,[k[0] for k in K],[k[1] for k in K])
# ---------- шкатулка ----------
box=load(A+"music_box.mp3"); L=int(16*SR); loop=box[:L].copy(); loop[:max(0,len(box)-L)]+=box[L:L*2]
out=S["32"]+5.5; blow=S["35"]+3.; tree=S["24"]; dark=S["47"]+6.1; n48=S["48"]; ti=S["36"]
sp=curve([(0,1),(out-2.5,1),(out,1.22),(out+.5,.72),(blow,.7),(blow+.5,.15),(tree-.01,.15),(tree,1),(dark,1),(dark+.35,.55),(n48+1.2,.5),(n48+1.7,.08),(ti,.08),(ti+.01,.8),(ti+3.4,.72),(ti+4.8,.35),(END+4,.35)])
pos=np.cumsum(sp); i=int(tree*SR); pos[i:]+=i%L-pos[i]%L           # утром мелодия снова попадает в доли
vol=curve([(0,0),(.25,1),(out,1),(out+.4,.72),(blow,.72),(blow+.5,0),(tree-.05,0),(tree,1),(dark,1.02),(dark+.35,.6),(n48+1.2,.5),(n48+1.7,0),(ti+.3,0),(ti+.5,.95),(END-1,.8),(END,0),(END+4,0)])
i0=pos.astype(np.int64); fr=(pos-i0)[:,None]; mus=(loop[i0%L]*(1-fr)+loop[(i0+1)%L]*fr)*vol[:,None]
night=((tm>out)&(tm<tree-.02))|(tm>dark); mus=reverb(mus*~night[:,None],1.4,.2)+reverb(mus*night[:,None],3.2,.6)
# ---------- звуки игры ----------
sfx=buf(); heart=buf(); cnt=0; skip={}
for s,t0 in S.items():
    f=R+s+"/sounds.tsv"
    if not os.path.exists(f): continue
    seen={}
    for line in open(f,encoding="utf-8"):
        w=line.rstrip("\n").split("\t")
        if len(w)<5: continue
        t,file,g,p,pan=float(w[0])-OFF[s],w[1],float(w[2]),float(w[3]),float(w[4]); name=os.path.basename(file)
        if s=="36" or t<0 or t>=LEN[s] or not os.path.exists(P+file): continue
        switch="thud" in name and (s=="48" and p>1.5 or s=="47" and t>6 and p<.8)       # щелчок света
        if not (name.startswith(KEEP) or switch): skip[name]=skip.get(name,0)+1; continue
        k=int(t/.05); seen[k]=seen.get(k,0)+1
        if seen[k]>3: g*=3/seen[k]
        if name.startswith("swing_bat"): g*=.55
        if name.startswith("candy_") and s=="47": g*=.6
        x=pitch(load(P+file),p).mean(1).astype(np.float32)
        if name.startswith("thump") and s=="48": add(heart,x,t0+t,g*1.5)
        else: add(sfx,x,t0+t,g,pan)
        cnt+=1
sys.stdout.reconfigure(encoding='utf-8'); print("звуков",cnt,"убрано",dict(sorted(skip.items(),key=lambda k:-k[1])))
heart=reverb(lowpass(heart,170),1.2,.18)*2.4
# ---------- ночь ----------
low=buf()
add(low,pitch(load(A+"rope_strain_2.wav"),.8),n48+1.15,.45)
n=int(1.75*SR); x=pitch(loop[:int(SR*1.2)],.5)[:n][::-1].copy(); x*=(np.arange(len(x))/len(x))[:,None]**2; add(low,x,n48+10.24-len(x)/SR,.55)   # шкатулка задом наперёд
add(low,pitch(load(A+"break_boom_1.wav"),.5),n48+10.24,.9)
low=reverb(low,2.2,.35); low*=curve([(0,1),(n48+10.72,1),(n48+10.76,0),(END+4,0)])[:,None]; heart*=curve([(0,1),(n48+10.72,1),(n48+10.76,0),(END+4,0)])[:,None]
# ---------- сведение ----------
env=np.abs(sfx).max(1); w=int(.05*SR); h=np.r_[env,np.zeros((-len(env))%w)].reshape(-1,w).max(1)
for i in range(1,len(h)): h[i]=max(h[i],h[i-1]*.82)
duck=1-np.clip(np.interp(np.arange(len(env)),np.arange(len(h))*w,h),0,1)*.25
M,X=mus*1.15*duck[:,None],reverb(sfx,.7,.1)*.8
mix=(M+X+low+heart)[:N]; mix[-int(.5*SR):]*=np.linspace(1,0,int(.5*SR))[:,None]; mix=np.tanh(mix*1.15)*.89
for n,v in(("музыка",M),("звуки ",X),("сердце",heart),("итог  ",mix)):
    print(n," ".join("%s:%.0f"%(s,20*np.log10(np.sqrt((v[int(a*SR):int((a+LEN[s])*SR)]**2).mean())+1e-6)) for s,a in S.items()),"пик %.2f"%np.abs(v).max())
w=wave.open(R+"third.wav","wb"); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((mix*32767).astype("<i2").tobytes()); w.close(); print("OK",END)

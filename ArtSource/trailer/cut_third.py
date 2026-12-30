# Кадры + звук -> mp4 по списку из third.json.  python cut_third.py ffmpeg выход.mp4 [высота] [fps_кадров]
# Каждая сцена кодируется отдельно (все сразу не влезают в память), потом склейка без перекодирования.
import json,os,subprocess,sys,tempfile
from concurrent.futures import ThreadPoolExecutor
FF,OUT=sys.argv[1:3]; D=os.path.dirname(os.path.abspath(__file__)); C=json.load(open(D+"/third.json")); R=os.path.abspath(D+"/../..").replace("\\","/")+"/Recordings/trailer/"
H=int(sys.argv[3]) if len(sys.argv)>3 else C["height"]; NEW=int(sys.argv[4]) if len(sys.argv)>4 else C["fps"]; F=min(C["fps"],NEW) if H<1080 else C["fps"]
with tempfile.TemporaryDirectory() as T:
    def seg(i):
        s,d,o=C["shots"][i]; r=NEW if s[0]=="4" else C["fps"]; n=len([x for x in os.listdir(R+s) if x.endswith(".jpg")]); assert n>=round((d+o)*r),(s,n,(d+o)*r)
        g=C["lift"].get(s); b=C["black"].get(s); p=f"{T}/{i:02d}.mp4".replace("\\","/")
        vf=(f"eq=gamma={g}," if g else "")+f"scale=-2:{H}:flags=lanczos:out_color_matrix=bt709:out_range=tv,fps={F},setsar=1,format=yuv420p"+(f",drawbox=c=black:t=fill:enable='gte(t,{b})'" if b else "")
        subprocess.run([FF,"-v","error","-y","-threads","3","-framerate",str(r),"-start_number",str(round(o*r)),"-i",R+s+"/f_%04d.jpg","-vf",vf,"-frames:v",str(round(d*F)),
            "-c:v","libx264","-preset","fast" if H>=1080 else "veryfast","-crf","17" if H>=1080 else "21","-threads","6","-colorspace","bt709","-color_primaries","bt709","-color_trc","bt709","-color_range","tv","-video_track_timescale","15360",p],check=True)
        return p
    with ThreadPoolExecutor(2) as e: ps=list(e.map(seg,range(len(C["shots"]))))
    open(T+"/list.txt","w").write("".join(f"file '{p}'\n" for p in ps))
    subprocess.run([FF,"-v","error","-y","-f","concat","-safe","0","-i",T+"/list.txt","-i",R+"third.wav","-map","0:v","-map","1:a","-c:v","copy","-c:a","aac","-b:a","256k","-movflags","+faststart",OUT],check=True)
print("OK",OUT)

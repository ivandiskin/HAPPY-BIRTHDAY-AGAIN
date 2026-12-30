# Кадры + звук -> mp4 по списку из cine.json
# blender --background --factory-startup --python cut_cine.py -- выход.mp4 [первый_кадр последний_кадр]
import bpy, sys, os, json
a=sys.argv[sys.argv.index("--")+1:]; D=os.path.dirname(os.path.abspath(__file__)); C=json.load(open(D+"/cine.json")); FPS,H=C["fps"],C["height"]
R=os.path.abspath(D+"/../..").replace("\\","/")+"/Recordings/trailer/"
sc=bpy.context.scene; r=sc.render; r.fps=FPS; r.resolution_x,r.resolution_y,r.resolution_percentage=H*16//9,H,100
sc.view_settings.view_transform='Standard'
se=sc.sequence_editor_create(); st=se.strips if hasattr(se,"strips") else se.sequences
f=1
for s,d in C["shots"]:
    fs=sorted(x for x in os.listdir(R+s) if x.endswith(".jpg")); n=int(d*FPS)
    assert len(fs)>=n,(s,len(fs),n)
    fs=fs[:n]
    im=st.new_image(s,R+s+"/"+fs[0],1,f)
    for x in fs[1:]: im.elements.append(x)
    if s in C["lift"]:                      # ночь в темноте кинозала видно, на телефоне — нет
        m=im.modifiers.new("lift",'CURVES'); c=m.curve_mapping.curves[3]; g=C["lift"][s]
        for x in(.06,.15,.35,.65): c.points.new(x,x**(1/g))
        m.curve_mapping.update()
    f+=n
st.new_sound("a",R+"cine.wav",2,1)
sc.frame_start,sc.frame_end=(int(a[1]),int(a[2])) if len(a)>2 else (1,f-1)
try: r.image_settings.media_type='VIDEO'
except Exception: pass
r.image_settings.file_format='FFMPEG'
r.ffmpeg.format='MPEG4'; r.ffmpeg.codec='H264'; r.ffmpeg.constant_rate_factor='HIGH'; r.ffmpeg.ffmpeg_preset='GOOD'
r.ffmpeg.audio_codec='AAC'; r.ffmpeg.audio_bitrate=256; r.filepath=a[0]; r.use_file_extension=False
bpy.ops.render.render(animation=True); print("DONE",f-1,(f-1)/FPS)

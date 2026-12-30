# Кадры + звук -> mp4
import bpy, sys, os
a=sys.argv[sys.argv.index("--")+1:]; FPS=int(a[0]); out=a[1]
R=os.path.abspath(os.path.dirname(__file__)+"/../..").replace("\\","/")+"/Recordings/trailer/"
sc=bpy.context.scene; sc.render.fps=FPS; sc.render.resolution_x,sc.render.resolution_y,sc.render.resolution_percentage=1280,720,100
sc.view_settings.view_transform='Standard'
se=sc.sequence_editor_create(); st=se.strips if hasattr(se,"strips") else se.sequences
f=1
for s in ("01","02","03","04","05","06","07","08","09","10","11"):
    fs=sorted(x for x in os.listdir(R+s) if x.endswith(".jpg"))
    im=st.new_image(s,R+s+"/"+fs[0],1,f)
    for x in fs[1:]: im.elements.append(x)
    f+=len(fs)
st.new_sound("a",R+"trailer.wav",2,1)
sc.frame_start,sc.frame_end=1,f-1
r=sc.render
try: r.image_settings.media_type='VIDEO'
except Exception: pass
r.image_settings.file_format='FFMPEG'
r.ffmpeg.format='MPEG4'; r.ffmpeg.codec='H264'; r.ffmpeg.constant_rate_factor='HIGH'; r.ffmpeg.ffmpeg_preset='GOOD'
r.ffmpeg.audio_codec='AAC'; r.ffmpeg.audio_bitrate=256; r.filepath=out; r.use_file_extension=False
bpy.ops.render.render(animation=True); print("DONE",f-1,(f-1)/FPS)

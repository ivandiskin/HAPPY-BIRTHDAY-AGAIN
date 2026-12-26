"""Author a distinct, physically checked four-finger bat hold on the child arm rig.
Load BirthdayHands.blend, set finger bones to a measured circular grip in Blender
rest-space, export only fixed local rotations (not a second skeleton).
Usage: blender -b -P build_bat_grip.py -- <repo> [--stage <output root>]
"""
import bpy,math,json,sys,bmesh
from pathlib import Path
from mathutils import Vector,Matrix
args=sys.argv[sys.argv.index('--')+1:]
root=Path(args[0]);out=Path(args[args.index('--stage')+1]) if '--stage' in args else root
art=out/'ArtSource/child_hands';art.mkdir(parents=True,exist_ok=True)
resources=out/'Assets/_Game/Resources/ChildArms';resources.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(root/'ArtSource/child_hands/BirthdayHands.blend'))
rig=bpy.data.objects['ArmsRig'];skin=bpy.data.objects['ChildArms_Skin'];scene=bpy.context.scene
bpy.context.view_layer.update()
scene.frame_set(5)
hand=rig.pose.bones['hand.R'];handSpace=hand.matrix.copy();inverse=handSpace.inverted()
scale=.8*.92*.98
# In this rig X is mirrored by the FBX importer; Blender -X is the curled side.
CX=float(args[args.index('--grip-center-x')+1]) if '--grip-center-x' in args else -.055
CY=float(args[args.index('--grip-center-y')+1]) if '--grip-center-y' in args else .095
gripRadius=float(args[args.index('--grip-radius')+1]) if '--grip-radius' in args else .018
localRadius=gripRadius/scale
# Actual lathed bat profile with a comfortable child-size grip; the barrel remains unchanged.
profile=[(-.075,.011),(-.070,.026),(-.061,.030),(-.046,.028),(-.038,.020),(-.02,gripRadius),
         (.025,gripRadius),(.075,max(gripRadius,.019)),(.13,.026),(.20,.032),(.29,.039),(.40,.045),(.49,.048),(.535,.047),(.553,.038),(.563,.015)]
def radius(z):
    z=z*scale
    if z<profile[0][0] or z>profile[-1][0]:return 0
    for (a,ra),(b,rb) in zip(profile,profile[1:]):
        if a<=z<=b:return (ra+(rb-ra)*(z-a)/(b-a))/scale
    return 0
def clamp(x,a,b):return min(b,max(a,x))
def rotate_joint(name,target_local):
    b=rig.pose.bones[name];h=b.head.copy();direction=handSpace@target_local-h
    current=(b.tail-b.head)
    if direction.length<1e-7:return
    q=current.rotation_difference(direction)
    b.matrix=Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ b.matrix
    bpy.context.view_layer.update()

# Evaluate skin with pose frozen to an editable standalone action; later keyframe finger rotation.
rotNames=['palm.01.R','palm.02.R','palm.03.R','palm.04.R']
def author_finger(prefix,steps,side):
    for j in range(3):
        name=f'{prefix}.{j+1:02}.R'
        b=rig.pose.bones[name]; current=inverse@b.head; tail=inverse@b.tail
        length=(tail-current).length; zstep=steps[j]
        length2=math.sqrt(max(.0000001,length*length-zstep*zstep))
        dx,dy=current.x-CX,current.y-CY; r0=math.hypot(dx,dy); ang=math.atan2(dy,dx)
        # Aim each joint around, not through, the cylinder. The extra radius includes
        # the measured finger pads and chord sagitta between the joints.
        margin=(.0155,.0130,.0115)[j] if prefix!='thumb' else (.0200,.0200,.0180)[j]
        r1=max(localRadius+margin,r0-length2+.0001)
        r1=min(r0+length2-.0001,r1)
        omega=math.acos(clamp((r0*r0+r1*r1-length2*length2)/(2*r0*r1),-1,1))
        # Prevent a tip from winding an entire extra turn on short last segments.
        angle=ang+side*omega
        target=Vector((CX+r1*math.cos(angle),CY+r1*math.sin(angle),current.z+zstep))
        rotate_joint(name,target);rotNames.append(name)

for name,steps in [
 ('f_index',(-.002,-.001,-.001)),
 ('f_middle',(-.002,0,0)),
 ('f_ring',(.001,.001,0)),
 ('f_pinky',(.002,.002,.001)),
]: author_finger(name,steps,1)
# The thumb opposes the four fingers and hooks over the proximal/index side.
author_finger('thumb',(.014,-.004,-.021),-1)

# Export quaternion orientations matching Unity's imported local X reflection.
rot=[]
for name in rotNames:
 b=rig.pose.bones[name];q=(b.parent.matrix.inverted()@b.matrix).to_quaternion().normalized()
 rot.append(dict(bone=name,x=round(q.x,8),y=round(-q.y,8),z=round(-q.z,8),w=round(q.w,8)))
data={'pocketX':round(-CX*.01,8),'pocketY':round(CY*.01,8),'pocketZ':0.,'handleRadius':gripRadius,'joints':rot,'profileZ':[z for z,r in profile],'profileRadius':[r for z,r in profile]}
(resources/'BatGripPose.json').write_text(json.dumps(data,indent=2),encoding='utf8')

# Measure the *deformed skin surface* against the bat—not its attachment transform.
# Sample triangle centers and edge midpoints in addition to vertices.
evaluated=skin.evaluated_get(bpy.context.evaluated_depsgraph_get());ev=evaluated.to_mesh()
coords=[inverse@(skin.matrix_world@v.co) for v in ev.vertices];ev.calc_loop_triangles()
samples=coords[:]
for tri in ev.loop_triangles:
    a,b,c=(coords[i] for i in tri.vertices)
    if max(abs(a.z),abs(b.z),abs(c.z))>.35:continue
    samples.extend([(a+b)*.5,(b+c)*.5,(c+a)*.5,(a+b+c)/3])
def clearance(p):
    r=radius(p.z)
    if r<=0:return 99
    return (math.hypot(p.x-CX,p.y-CY)-r)*scale
samp=[(clearance(v),v) for v in samples if -.12<v.y<.23 and abs(v.x)<.18 and abs(v.z)<.15]
samp.sort(key=lambda x:x[0])
wrist=[(x,v) for x,v in samp if v.y<.035]
for name,result in [('GRIP',samp),('WRIST',wrist)]:
 if not result:continue
 print(name,'min clearance mm',round(result[0][0]*1000,3),'intersection samples',sum(x<-.001 for x,v in result),'of',len(result),'nearest',tuple(round(x,5)for x in result[0][1]))
 print(name,'contact samples (<3mm)',sum(-.001<=x<.003 for x,v in result))
# Save an actual editable Blender pose. Retain a key for each driven right finger.
pose={b.name:b.matrix_basis.copy() for b in rig.pose.bones}
rig.animation_data_clear()
for b in rig.pose.bones: b.matrix_basis=pose[b.name]
bpy.context.view_layer.update()
for name in rotNames:
 b=rig.pose.bones[name];b.rotation_mode='QUATERNION';b.keyframe_insert(data_path='rotation_quaternion',frame=1)
rig.animation_data.action.name='BirthdayBat_Grip'
scene.frame_set(1)
# Add a dimensionally faithful grip section for visual inspection in the file.
N=40;V=[];F=[]
# Include knob, neck and lower shaft. Full radius profile used in intersection checks.
preview=[z for z in profile if z[0]<=.13]
for z,r in preview:
 for j in range(N):
  phi=2*math.pi*j/N
  V.append(handSpace@Vector((CX+r/scale*math.cos(phi),CY+r/scale*math.sin(phi),z/scale)))
for i in range(len(preview)-1):
 for j in range(N):a=i*N+j;b=i*N+(j+1)%N;F.append((a,b,b+N,a+N))
F.append(tuple(reversed(range(N))));F.append(tuple((len(preview)-1)*N+j for j in range(N)))
me=bpy.data.meshes.new('Grip clearance reference');me.from_pydata(V,[],F);me.update()
obj=bpy.data.objects.new('Wooden bat handle - dimension reference',me);scene.collection.objects.link(obj)
mt=bpy.data.materials.new('Warm wooden handle');mt.diffuse_color=(.46,.23,.10,1);me.materials.append(mt)
for face in me.polygons:face.use_smooth=True
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(art/'BatGrip.blend'),compress=True)
# Three comparable closeups of the actual evaluated skin plus measured wooden handle.
scene.render.engine='BLENDER_WORKBENCH';sh=scene.display.shading;sh.light='STUDIO';sh.color_type='TEXTURE';sh.show_shadows=False;sh.show_cavity=True
sh.background_type='WORLD';scene.world=scene.world or bpy.data.worlds.new('Preview background');scene.world.color=(.13,.17,.20)
scene.render.resolution_x=540;scene.render.resolution_y=540;scene.render.resolution_percentage=100
camData=bpy.data.cameras.new('Grip preview');cam=bpy.data.objects.new('Grip preview',camData);scene.collection.objects.link(cam);scene.camera=cam
camData.type='ORTHO';camData.ortho_scale=.285
look=handSpace@Vector((CX*.6,.07,-.005))
for name,pos in [('Thumb',(-.34,.22,.12)),('Fingers',(-.25,.22,-.21)),('Wrist',(.25,-.32,.16)),('Cross',(-.22,.30,.04))]:
 cam.location=handSpace@Vector(pos);cam.rotation_euler=(look-cam.location).to_track_quat('-Z','Y').to_euler()
 scene.render.filepath=str(art/('BatGrip_'+name+'.png'));bpy.ops.render.render(write_still=True)
evaluated.to_mesh_clear()

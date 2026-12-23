import bpy, math, random
from pathlib import Path
from mathutils import Vector
OUT=Path(__file__).parent;random.seed(1678)
bpy.ops.wm.read_factory_settings(use_empty=True);scene=bpy.context.scene
# Blender local front is -Y. Root ground-level at center. Units metres.
W,D,E,R=1.52,1.38,1.62,2.19
root=bpy.data.objects.new('GardenShed',None);scene.collection.objects.link(root)
door=bpy.data.objects.new('Door',None);scene.collection.objects.link(door);door.parent=root;door.location=(-.435,-D/2-.04,.095)
mat=bpy.data.materials.new('Shed • painted wood atlas');mat.use_nodes=True
node=mat.node_tree.nodes['Principled BSDF'];node.inputs['Roughness'].default_value=.88
im=bpy.data.images.load(str(OUT/'ShedAtlas.png'));im.pack();tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=im;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],node.inputs['Base Color'])
groups={'Shell':[],'Roof':[],'DoorPanel':[]}
def uvrect(s):
    # 4x4 atlas; leave generous gutters to avoid bleeding at lower mips.
    x=s%4;y=s//4
    return ((x+.018)/4,(3-y+.018)/4,(x+.982)/4,(3-y+.982)/4)
def meshobj(name,verts,faces,swatch,grain_axis=0,group='Shell',parent=None):
    m=bpy.data.meshes.new(name);m.from_pydata(verts,[],faces);m.update()
    o=bpy.data.objects.new(name,m);scene.collection.objects.link(o);o.parent=parent or root;m.materials.append(mat)
    uv=m.uv_layers.new(name='Atlas')
    u0,v0,u1,v1=uvrect(swatch)
    for p in m.polygons:
        # grain on the face follows the longest projected dimension unless an axis is specified
        vs=[Vector(verts[i]) for i in p.vertices]
        spans=[max(v[a] for v in vs)-min(v[a] for v in vs) for a in range(3)]
        a=grain_axis if spans[grain_axis]>.00001 else spans.index(max(spans))
        rem=[i for i in range(3) if i!=a];b=max(rem,key=lambda j:spans[j])
        mina=min(v[a] for v in vs);minb=min(v[b] for v in vs)
        for li,vi in zip(p.loop_indices,p.vertices):
            v=verts[vi];u=(v[a]-mina)/max(.00001,spans[a]);vv=(v[b]-minb)/max(.00001,spans[b])
            uv.data[li].uv=(u0+u*(u1-u0),v0+vv*(v1-v0))
    groups[group].append(o);return o
def box(name,center,size,swatch,grain=0,group='Shell',parent=None,bevel=.004):
    x,y,z=center;a,b,c=[v*.5 for v in size]
    v=[(x-a,y-b,z-c),(x+a,y-b,z-c),(x+a,y+b,z-c),(x-a,y+b,z-c),(x-a,y-b,z+c),(x+a,y-b,z+c),(x+a,y+b,z+c),(x-a,y+b,z+c)]
    f=[(3,2,1,0),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)]
    o=meshobj(name,v,f,swatch,grain,group,parent)
    if bevel>0:
        mod=o.modifiers.new('Small carved edge','BEVEL');mod.width=bevel;mod.segments=1
        bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.modifier_apply(modifier=mod.name);o.select_set(False)
    return o
def prism(name,a,b,thick,depth,swatch,group='Roof'):
    # fascia from segment in X/Z, thick perpendicular to roof surface
    x,z=a;X,Z=b;dx=X-x;dz=Z-z;l=math.hypot(dx,dz);nx=-dz/l*thick/2;nz=dx/l*thick/2
    y=depth[0];Y=depth[1]
    v=[(x+nx,y,z+nz),(X+nx,y,Z+nz),(X-nx,y,Z-nz),(x-nx,y,z-nz),(x+nx,Y,z+nz),(X+nx,Y,Z+nz),(X-nx,Y,Z-nz),(x-nx,Y,z-nz)]
    return meshobj(name,v,[(3,2,1,0),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)],swatch,0,group)
# base + structural posts; actual empty doorway with interior floor.
box('Floor', (0,0,.06),(W-.055,D-.05,.12),12,0)
for x in (-W/2+.035,W/2-.035):
 for y in (-D/2+.035,D/2-.035):
  box('Corner timber',(x,y,.84),(.105,.105,1.59),random.choice([12,13]),2,bevel=.007)
# horizontal broad lapped planks: use seven courses plus small header.
rows=7;zbase=.12;rowH=(E-zbase)/rows
for k in range(rows):
 z=zbase+(k+.5)*rowH
 boardH=rowH-.012
 for side in (-1,1):
  x=side*(W/2-.066)
  box('Side siding',(x,0,z),(.065,D-.16,boardH),random.randrange(4),1)
 box('Rear siding',(0,D/2-.066,z),(W-.16,.065,boardH),random.randrange(4),0)
 # front side narrow flanks maintaining doorway width .87
 for side in (-1,1):
  bw=(W-.88)/2-.08
  x=side*(.44+bw/2)
  box('Front siding',(x,-D/2+.035,z),(bw,.075,boardH),random.randrange(4),0)
# Above door cross header
box('Door header',(0,-D/2+.035,1.55),(.91,.092,.14),12,0)
# durable trim at jambs and sill
for x in (-.449,.449):box('Jamb',(x,-D/2-.025,.805),(.085,.11,1.41),12,2,bevel=.008)
box('Jamb top',(0,-D/2-.034,1.57),(1.02,.11,.12),12,0,bevel=.004)
box('Header backing',(0,-D/2+.043,1.57),(1.03,.07,.12),12,0,bevel=0)
box('Threshold',(0,-D/2-.075,.10),(.92,.22,.085),12,0,bevel=.008)
# gables (horizontal tapering planks)
for j in range(4):
 z=E+.07+j*.125
 half=(W/2)*(1-(z+.054-E)/(R-E));width=max(.10,2*half)
 for y in (-D/2+.035,D/2-.035):
  box('Gable course',(0,y,z),(width,.075,.113),random.randrange(4),0)
# small triangle fill behind boards, no gaping ridge
for y in (-D/2+.06,D/2-.06):
 v=[(-W/2,y,E),(W/2,y,E),(0,y,R)]
 meshobj('Gable backing',v,[(0,1,2),(2,1,0)],1,0)
# Roof structural panels, slightly curved silhouette at outer eaves.
xs=[0,.20,.39,.58,.78,.92]
zs=[R,R-.14,R-.285,R-.43,R-.55,R-.59]
for side in (-1,1):
 for row in range(len(xs)-1):
  x0,x1=side*xs[row],side*xs[row+1];z0,z1=zs[row],zs[row+1]
  # continuous substrate
  v=[(x0,-.82,z0),(x1,-.82,z1),(x1,.82,z1),(x0,.82,z0),(x0,-.82,z0-.052),(x1,-.82,z1-.052),(x1,.82,z1-.052),(x0,.82,z0-.052)]
  meshobj('Roof substrate',v,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],13,1,'Roof')
  # Staggered broad dark wooden shingles, each overlaps the adjacent course.
  count=5;edge=-.83;span=1.66/count
  edges=[edge]+[edge+j*span+(.05 if row%2 else -.02) for j in range(1,count)]+[.83]
  for j in range(count):
   y0=edges[j]+.008;y1=edges[j+1]-.008
   zz=random.uniform(-.006,.006);over=.022
   xa=x0-side*.018;xb=x1+side*over
   za=z0+.034+zz;zb=z1+.034+zz
   v=[(xa,y0,za),(xb,y0,zb),(xb,y1,zb),(xa,y1,za),(xa,y0,za-.025),(xb,y0,zb-.025),(xb,y1,zb-.025),(xa,y1,za-.025)]
   # flip negative side winding
   f=[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)]
   if side<0:f=[tuple(reversed(p)) for p in f]
   meshobj('Dark shingle',v,f,random.randint(8,11),1,'Roof')
# One continuous carved fascia per gable, shared miter vertices instead of intersecting
# segment boxes. This removes coplanar holes and shadow artifacts at every change of slope.
path=[(-xs[i],zs[i]-.018) for i in reversed(range(1,len(xs)))]+[(xs[i],zs[i]-.018) for i in range(len(xs))]
for y in (-.85,.85):
 verts=[];faces=[]
 for i,(x,z) in enumerate(path):
  ax,az=path[max(0,i-1)];bx,bz=path[min(len(path)-1,i+1)]
  dx=bx-ax;dz=bz-az;length=math.hypot(dx,dz);nx=-dz/length*.055;nz=dx/length*.055
  verts.extend([(x+nx,y-.045,z+nz),(x-nx,y-.045,z-nz),(x+nx,y+.045,z+nz),(x-nx,y+.045,z-nz)])
 for i in range(len(path)-1):
  a=4*i;b=a+4
  faces.extend([(a,b,b+1,a+1),(a+2,a+3,b+3,b+2),(a,a+2,b+2,b),(a+1,b+1,b+3,a+3)])
 faces.extend([(0,1,3,2),(len(verts)-4,len(verts)-2,len(verts)-1,len(verts)-3)])
 meshobj('Continuous fascia',verts,faces,13,0,'Roof')
# ridge cap, two long rough boards over the peak
for side in (-1,1):prism('Ridge cap',(0,R+.04),(side*.14,R-.056),.065,(-.865,.865),13)
# Door attached to hinge pivot; all positions local to Door empty.
for i in range(5):
 x=(i+.5)*.852/5
 box('Door vertical plank',(x,0,.705),(.852/5-.009,.082,1.41),random.randint(4,7),2,'DoorPanel',door,bevel=.004)
# interior bracing and an understated diagonal brace (inside, hidden when shut)
for z in (.20,1.20):
 box('Interior cross brace',(.426,.058,z),(.82,.07,.11),12,0,'DoorPanel',door)
# Two chunky gray iron hinge straps, attached to door, rivets
for z in (.30,1.08):
 box('Iron strap',(.13,-.057,z),(.26,.035,.065),14,0,'DoorPanel',door,bevel=.006)
 box('Hinge barrel',(.013,-.073,z),(.047,.050,.116),14,2,'DoorPanel',door,bevel=.007)
 for x in (.061,.20):
  box('Iron pin',(x,-.077,z),(.031,.014,.030),15,0,'DoorPanel',door,bevel=.006)
# Small forged pull handle and mounting plates (not glamorous)
for z in (.65,.83):
 box('Handle plate',(.70,-.058,z),(.095,.027,.062),14,0,'DoorPanel',door,bevel=.007)
 box('Handle mount',(.70,-.095,z),(.035,.068,.035),14,2,'DoorPanel',door,bevel=.006)
box('Handle grip',(.70,-.124,.74),(.04,.035,.18),14,2,'DoorPanel',door,bevel=.009)
# Join by logical group for efficient runtime. Preserve Door empty hinge position.
def combine(group,parent):
 objs=groups[group];bpy.ops.object.select_all(action='DESELECT')
 for o in objs:o.select_set(True)
 bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.join()
 o=bpy.context.object;o.name=group;o.parent=parent
 # join object origin is zero relative to its parent because geometry is authored directly in local coordinates.
 return o
shell=combine('Shell',root);roof=combine('Roof',root);panel=combine('DoorPanel',door)
# Correct normals on all closed mesh pieces after assembly / mirrored roof surfaces.
for o in (shell,roof,panel):
 bpy.context.view_layer.objects.active=o;o.select_set(True);bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT');o.select_set(False)
# export selected hierarchy before adding render-only camera/light
bpy.ops.object.select_all(action='DESELECT')
for o in (root,door,shell,roof,panel):o.select_set(True)
bpy.context.view_layer.objects.active=root
bpy.ops.export_scene.fbx(filepath=str(OUT/'GardenShed.fbx'),use_selection=True,object_types={'EMPTY','MESH'},apply_unit_scale=True,axis_forward='-Z',axis_up='Y',bake_anim=False,path_mode='COPY',embed_textures=False)
# render inspection
scene.world=bpy.data.worlds.new('Shed Studio');scene.world.use_nodes=True
scene.world.node_tree.nodes.get('Background').inputs['Color'].default_value=(.22,.25,.28,1);scene.world.node_tree.nodes.get('Background').inputs['Strength'].default_value=.4
bpy.ops.object.camera_add(location=(3.4,-5.5,3.0));cam=bpy.context.object;cam.rotation_euler=(Vector((0,0,1.05))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=3.15;scene.camera=cam
for pos,power,size in [((2.0,-3.5,5),440,4),((-3,-1.5,2.4),160,3),((1,3,4),280,3)]:
 bpy.ops.object.light_add(type='AREA',location=pos);l=bpy.context.object;l.data.energy=power;l.data.shape='DISK';l.data.size=size;l.rotation_euler=(Vector((0,0,1))-l.location).to_track_quat('-Z','Y').to_euler()
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True;scene.render.resolution_x=700;scene.render.resolution_y=700;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.filepath=str(OUT/'ShedPreview.png')
bpy.ops.render.render(write_still=True)
# open door preview confirms proper pivot / geometry separation
door.rotation_euler.z=math.radians(-55);scene.render.filepath=str(OUT/'ShedDoorPreview.png');bpy.ops.render.render(write_still=True)
door.rotation_euler.z=0;scene.render.filepath=str(OUT/'ShedPreview.png')
bpy.ops.object.select_all(action='DESELECT');root.select_set(True);bpy.context.view_layer.objects.active=root
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'GardenShed.blend'))
print('SHED_OK',[(o.name,len(o.data.vertices),len(o.data.polygons)) for o in (shell,roof,panel)],'door',tuple(door.location))

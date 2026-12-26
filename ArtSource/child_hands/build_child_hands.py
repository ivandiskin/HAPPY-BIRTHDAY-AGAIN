"""Rebuild the child hand viewmodel from the already-licensed PSX animation rig.
Usage: blender -b -P ArtSource/child_hands/build_child_hands.py -- <project root> [--preview]
The original FBX, animation curves, punch hit timing, and colliders are never overwritten.
The .hbaskin interchange stores Blender rest-space vertices and weights; its Unity importer
maps them to the exact bind-pose basis/ordered bones of the existing in-game renderer.
"""
import bpy,bmesh,sys,os,math,json,zlib,struct
from mathutils import Vector
from pathlib import Path
argv=sys.argv[sys.argv.index('--')+1:]
base=Path(argv[0]); root=Path(argv[argv.index('--stage')+1]) if '--stage' in argv else base; out=root/'Assets/_Game/Resources/ChildArms'; out.mkdir(parents=True,exist_ok=True)
art=root/'ArtSource/child_hands'; art.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(base/'Assets/_Game/Art/Models/PSXArms/arms_rig.fbx'))
scene=bpy.context.scene; rig=bpy.data.objects['ArmsRig']; skin=bpy.data.objects['ArmsMesh']
rig.animation_data_clear(); rig.data.pose_position='REST'
for p in rig.pose.bones: p.matrix_basis.identity()
for a in list(bpy.data.actions):
    if not any(a.name.endswith(x) for x in ('guard_idle','jab.R','jab.L')): bpy.data.actions.remove(a)
    else:a.use_fake_user=True
# Softened anatomy: deliberately smooth knuckles, fuller finger pads, no adult vein map.
# Collapse UV split vertices before subdivision: soft continuous surface when the hand curls.
bm=bmesh.new();bm.from_mesh(skin.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000015);bm.to_mesh(skin.data);bm.free()
def clamp(x):return max(0.,min(1.,x))
def bone(n):return rig.data.bones[n]
def axis(n):
    b=bone(n);return b.head_local.copy(), (b.tail_local-b.head_local).normalized(),b.length
for v in skin.data.vertices:
    side='L' if v.co.x>0 else 'R'
    name=skin.vertex_groups[max(v.groups,key=lambda g:g.weight).group].name if v.groups else ''
    p=v.co.copy()
    if name.startswith(('f_','thumb.')):
        o,d,l=axis(name); along=(p-o).dot(d); radial=p-o-d*along
        # Finger pads are thick relative to finger length, without exaggerated knuckle ridges.
        p+=radial*.11
        if '.03.' in name and along>0:p-=d*(along*.19)
    elif name.startswith('forearm.'):
        o,d,l=axis('forearm.'+side); along=(p-o).dot(d); t=clamp(along/l)
        p-=(p-o-d*along)*(.15-.08*t)
    v.co=p
sub=skin.modifiers.new('Soft silhouette, one pass','SUBSURF');sub.levels=1;sub.render_levels=1
bpy.context.view_layer.objects.active=skin
while list(skin.modifiers).index(sub)>0:bpy.ops.object.modifier_move_up(modifier=sub.name)
bpy.ops.object.modifier_apply(modifier=sub.name)
# The arm behind the sleeve is invisible by design. Remove the buried upper arm and elbow,
# not the wrist overlap. This also eliminates exposed shoulder cut faces at wide FOV.
bm=bmesh.new();bm.from_mesh(skin.data)
def covered(v):
    side='L' if v.co.x>0 else 'R'
    e,d,l=axis('forearm.'+side)
    return (v.co-e).dot(d)<l*.50
bmesh.ops.delete(bm,geom=[f for f in bm.faces if all(covered(v) for v in f.verts)],context='FACES')
bm.to_mesh(skin.data);bm.free()
mesh=skin.data
uv=mesh.uv_layers.active or mesh.uv_layers.new();uv.name="BirthdayPaintUV"
for face in mesh.polygons:
    face.use_smooth=True
    for li in face.loop_indices:
        v=mesh.vertices[mesh.loops[li].vertex_index];side='L' if v.co.x>0 else 'R'
        o,d,l=axis('hand.'+side)
        # Skin area of atlas has broad washes, not pores. Knuckle and finger end gently warm up.
        u=clamp((v.co-o).dot(d)/.20); height=clamp(.50+v.normal.z*.40)
        uv.data[li].uv=(.03+.41*u,.06+.87*height)
# Tapered cloth silhouette, with separate gathered cuff. Rings move with elbow/wrist;
# broad folds are modeled, the piping and sparse star/speck motifs live in the one painted atlas.
N=20
for side,s in [('L',1),('R',-1)]:
    u,ax1,l1=axis('upper_arm.'+side); elbow,ax2,l2=axis('forearm.'+side)
    # t<0 upper arm; positive t forearm. Hem ends before the nighttime rope fastening.
    rings=[(-.61,.049,.048),(-.36,.055,.054),(-.08,.055,.055),
           (.06,.056,.056),(.23,.058,.057),(.45,.054,.055),(.58,.052,.050),
           (.61,.055,.052),(.64,.046,.044),(.66,.046,.044),(.70,.045,.043),
           (.72,.042,.041),(.725,.033,.032)]
    verts=[];faces=[]; tex=[]
    for i,(t,rx,ry) in enumerate(rings):
        center=elbow+(ax1*l1*t if t<0 else ax2*l2*t)
        mix=clamp((t+.18)/.4); axisD=ax1.lerp(ax2,mix).normalized()
        x=Vector((0,1,0));x=(x-axisD*x.dot(axisD)).normalized();z=axisD.cross(x)
        for j in range(N):
            a=2*math.pi*j/N;fold=1+(.034*math.cos(3*a+t*.55)+.02*math.sin(5*a-t*.9))*(1.0 if t<.63 else .5)
            verts.append(center + fold*(x*rx*math.cos(a)+z*ry*math.sin(a)))
    for i in range(len(rings)-1):
        for j in range(N):
            k=(j+1)%N;faces.append((i*N+j,i*N+k,(i+1)*N+k,(i+1)*N+j))
            # Whole width of folded cloth wraps once. Use different motif orientation per sleeve.
            y0=.06+(rings[i][0]+.61)/1.335*.88;y1=.06+(rings[i+1][0]+.61)/1.335*.88
            x0=.52+j/N*.46;x1=.52+(j+1)/N*.46;tex.append(((x0,y0),(x1,y0),(x1,y1),(x0,y1)))
    # Both hand-authored sleeves have a closed shoulder end (important at wide FOV).
    faces.append(tuple(range(N-1,-1,-1)));tex.append(tuple((.74,.22) for j in range(N)))
    me=bpy.data.meshes.new('Cotton sleeve '+side);me.from_pydata(verts,[],faces);me.update()
    ob=bpy.data.objects.new('Pajama sleeve '+side,me);scene.collection.objects.link(ob)
    gu=ob.vertex_groups.new(name='upper_arm.'+side);gf=ob.vertex_groups.new(name='forearm.'+side)
    for i,(t,_,__) in enumerate(rings):
        w=clamp((t+.16)/.31);ids=list(range(i*N,(i+1)*N))
        if 1-w>.0001:gu.add(ids,1-w,'REPLACE')
        if w>.0001:gf.add(ids,w,'REPLACE')
    lu=me.uv_layers.new(name='BirthdayPaintUV')
    for poly,coords in zip(me.polygons,tex):
        poly.use_smooth=True
        for li,c in zip(poly.loop_indices,coords):lu.data[li].uv=c
    # Give the sleeve the same deform as skin. Joins preserve group names.
    bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);skin.select_set(True)
    bpy.context.view_layer.objects.active=skin;bpy.ops.object.join()
skin.name='ChildArms_Skin';skin.data.name='ChildArms_Skin'
# Draw the color sheet directly: matte peach skin, watercolor blue cloth,
# pale yellow piping, a few hand-cut four-pointed stars. PNG is a lossless editable source.
W,H=256,128
def lerp(a,b,t):return tuple(round(x+(y-x)*clamp(t)) for x,y in zip(a,b))
def pngrgb(path,data):
 def chunk(n,v):return struct.pack('!I',len(v))+n+v+struct.pack('!I',zlib.crc32(n+v)&0xffffffff)
 hdr=struct.pack('!2I5B',W,H,8,2,0,0,0)
 path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',hdr)+chunk(b'IDAT',zlib.compress(data,9))+chunk(b'IEND',b''))
pixels=bytearray()
stars=[(.07,.28,.040),(.26,.67,.034),(.45,.41,.036),(.70,.75,.041),(.87,.48,.032),(.56,.15,.027),(.93,.17,.025)]
for row in range(H):
    pixels.append(0);v=1-(row+.5)/H
    for col in range(W):
        u=(col+.5)/W; stroke=(math.sin(35*v+u*11)+.5*math.sin(17*u-8*v))*.014
        if u<.50:
            t=clamp((u-.03)/.41);h=clamp((v-.06)/.87)
            c=lerp((209,144,122),(255,218,185),.24+.70*h+stroke)
            c=lerp(c,(237,157,144),.21*t*t)
        else:
            t=clamp((u-.52)/.46);h=clamp((v-.06)/.88)
            c=lerp((97,141,161),(157,199,206),.41+.19*math.cos(t*math.tau-.5)+.14*h+stroke)
            for x,y,r in stars:
                dx=(t-x)/r;dy=(h-y)/r
                if abs(dx)**.65+abs(dy)**.65<1.: c=(230,206,144);break
                if (dx-1.35)**2+(dy+.28)**2<.045:c=(184,209,202);break
            if h>.925:c=(73,111,129)
            if .941<h<.965:c=(221,197,139)
            if h>.965:c=lerp((103,147,157),(134,173,175),.5+.38*math.cos(t*math.tau*20))
        pixels.extend(c)
png=out/'PajamaPaint.png';pngrgb(png,pixels)
img=bpy.data.images.load(str(png));img.name='Pajama blue & peach';img.pack()
mat=bpy.data.materials.new('Child hands | painted cotton');mat.use_nodes=True
bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.93
t=mat.node_tree.nodes.new('ShaderNodeTexImage');t.image=img;t.interpolation='Closest';mat.node_tree.nodes.active=t;mat.node_tree.links.new(t.outputs['Color'],bs.inputs['Base Color'])
skin.data.materials.clear();skin.data.materials.append(mat)
for poly in skin.data.polygons:poly.material_index=0
# Interchange for the native Unity skin. Split mirrored / wrapped texture seams only.
m=skin.data;m.calc_loop_triangles();uv=m.uv_layers.active
names=[g.name for g in skin.vertex_groups]; idx=[]; p=[]; n=[];uvs=[];w=[];bi=[];cache={}
for tri in m.loop_triangles:
    for li in tri.loops:
        vi=m.loops[li].vertex_index;v=m.vertices[vi];tc=uv.data[li].uv;key=(vi,round(tc.x,5),round(tc.y,5))
        if key not in cache:
            cache[key]=len(cache);p.extend(round(z,6) for z in v.co);n.extend(round(z,5) for z in v.normal);uvs.extend(key[1:])
            weights=sorted(((g.weight,g.group) for g in v.groups if g.weight>.00001),reverse=True)[:4];total=sum(z[0] for z in weights)
            assert total>0
            for k in range(4):
                weight,grp=weights[k] if k<len(weights) else (0.,weights[0][1]);w.append(round(weight/total,6));bi.append(grp)
        idx.append(cache[key])
anchor=['upper_arm.L','upper_arm.R','forearm.L','hand.L']
coords=[round(z,8) for name in anchor for z in bone(name).head_local]
data=dict(points=p,normals=n,uv=uvs,indices=idx,weights=w,groups=bi,bones=names,anchorNames=anchor,anchorPositions=coords)
(out/'BirthdayHands.hbaskin').write_text(json.dumps(data,separators=(',',':')),encoding='utf-8')
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);skin.select_set(True);bpy.context.view_layer.objects.active=skin
rig.data.pose_position='POSE';anim=rig.animation_data_create();anim.action=next(x for x in bpy.data.actions if x.name.endswith('|guard_idle'));anim.action_slot=anim.action.slots[0];scene.frame_set(5)
# New source borrows animation data from the supplied PSX asset. Keep only the 3 used clips.
for strip in rig.animation_data.nla_tracks[:]:rig.animation_data.nla_tracks.remove(strip)
for mtl in list(bpy.data.materials):
    if mtl.users==0:bpy.data.materials.remove(mtl)
for im in list(bpy.data.images):
    if im!=img and im.users==0:bpy.data.images.remove(im)
scene.render.fps=30
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(art/'BirthdayHands.blend'),compress=True)
print('CHILD SKIN',len(p)//3,'vertices',len(idx)//3,'triangles;',len(names),'bone groups')
if '--preview' in argv:
    import mathutils
    def cam_at(loc,at):
        c=bpy.data.cameras.new('Preview');o=bpy.data.objects.new('Preview',c);scene.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector(at)-Vector(loc)).to_track_quat('-Z','Y').to_euler();c.lens=24;c.clip_start=.015;scene.camera=o
        return o
    scene.render.engine='BLENDER_WORKBENCH'
    shading=scene.display.shading;shading.light='STUDIO';shading.color_type='TEXTURE';shading.show_shadows=False;shading.show_cavity=False;shading.background_type='WORLD'
    scene.world=bpy.data.worlds.new('Backdrop') if not scene.world else scene.world;scene.world.color=(.13,.17,.20)
    scene.render.resolution_x=864;scene.render.resolution_y=432;scene.render.resolution_percentage=100
    c=cam_at((0,.27,1.81),(0,-.50,1.72)); c.data.lens=18;shading.show_specular_highlight=False
    scene.render.filepath=str(art/'GuardPreview.png');bpy.ops.render.render(write_still=True)

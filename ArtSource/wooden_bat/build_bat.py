import bpy, math, json
from pathlib import Path
from mathutils import Vector
OUT=Path(__file__).parent
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.fps=60;scene.frame_start=0;scene.frame_end=32
# Original lathed PSX bat; short and blunt, not a blade. Grip centered at model origin.
# Narrower child-sized handle and knob; the barrel/length/flex are unchanged.
profile=[(-.075,.011),(-.070,.026),(-.061,.030),(-.046,.028),(-.038,.020),(-.02,.018),
         (.025,.018),(.075,.019),(.13,.026),(.20,.032),(.29,.039),(.40,.045),(.49,.048),(.535,.047),(.553,.038),(.563,.015)]
N=12;verts=[];faces=[];uvs=[]
for k,(z,r) in enumerate(profile):
 for i in range(N):
  a=math.tau*i/N
  # tiny organic radius variation deliberately not perfectly cylindrical
  rr=r*(1+.013*math.sin(a*3+.2)*math.sin(k*1.18))
  verts.append((rr*math.cos(a),rr*math.sin(a),z))
for k in range(len(profile)-1):
 for i in range(N):
  j=(i+1)%N;faces.append((k*N+i,k*N+j,(k+1)*N+j,(k+1)*N+i))
  v0=(profile[k][0]+.075)/.638;v1=(profile[k+1][0]+.075)/.638
  uvs.append(((i/N,v0),((i+1)/N,v0),((i+1)/N,v1),(i/N,v1)))
faces.append(tuple(reversed(range(N))));uvs.append(tuple((.5+.1*math.cos(math.tau*i/N),.5+.1*math.sin(math.tau*i/N)) for i in reversed(range(N))))
faces.append(tuple((len(profile)-1)*N+i for i in range(N)));uvs.append(tuple((.5+.1*math.cos(math.tau*i/N),.5+.1*math.sin(math.tau*i/N)) for i in range(N)))
mesh=bpy.data.meshes.new('Wooden Bat • low-poly lathe');mesh.from_pydata(verts,[],faces);mesh.update()
obj=bpy.data.objects.new('WoodenBat',mesh);scene.collection.objects.link(obj)
uv=mesh.uv_layers.new(name='WoodGrain')
for poly,coords in zip(mesh.polygons,uvs):
 for li,coord in zip(poly.loop_indices,coords):uv.data[li].uv=coord
mat=bpy.data.materials.new('Honeyed wood');mat.diffuse_color=(.58,.29,.10,1);mat.use_nodes=True
nodes=mat.node_tree.nodes;bsdf=nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=.85
tex=nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(OUT/'WoodenBatWood.png'));tex.image.pack();mat.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color'])
mesh.materials.append(mat)
# Subtle shaft flex. A wooden bat bends by a few centimeters, not like rubber.
obj.shape_key_add(name='Basis')
for name,sign in [('FlexLeft',-1),('FlexRight',1)]:
 key=obj.shape_key_add(name=name)
 for p,co in zip(key.data,verts):
  x,y,z=co;t=max(0.,z)/.563
  p.co=(x+sign*.035*t*t,y,z-.0015*t*t)
# Export clean stationary mesh (no animation transform embedded in runtime prefab).
bpy.context.view_layer.objects.active=obj;obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(OUT/'WoodenBat.fbx'),use_selection=True,object_types={'MESH'},apply_unit_scale=True,
 axis_forward='-Z',axis_up='Y',use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=False)
root=bpy.data.objects.new('BatSwing',None);scene.collection.objects.link(root);obj.parent=root
root.rotation_mode='QUATERNION'
def bvec(v):return Vector((v[0],-v[2],v[1]))
# Cam-space grip and axis. Keyed in Blender then sampled into the Unity data asset.
# Grip lies in the hand; point of contact at frame 12 (200ms), finish at 32 (533ms).
keys=[
 (0,(.234,-.245,.465),(.20,.81,.55),0),
 (4,(.275,-.222,.411),(.47,.84,.24),-.10),
 (8,(.338,-.196,.365),(.70,.64,.21),-.35),
 (10,(.292,-.209,.420),(.38,.48,.79),-.76),
 (12,(.123,-.221,.520),(-.68,.22,.69),-.96),
 (15,(-.046,-.304,.480),(-.88,-.34,.33),.86),
 (19,(.036,-.348,.440),(-.38,-.55,.74),.32),
 (24,(.200,-.263,.457),(.08,.63,.77),-.36),
 (28,(.246,-.239,.470),(.25,.85,.45),.19),
 (32,(.234,-.245,.465),(.20,.81,.55),0)]
for f,pos,direction,flex in keys:
 root.location=bvec(pos);root.rotation_quaternion=bvec(direction).normalized().to_track_quat('Z','Y')
 root.keyframe_insert(data_path='location',frame=f);root.keyframe_insert(data_path='rotation_quaternion',frame=f)
 for k,v in [('FlexLeft',max(-flex,0)),('FlexRight',max(flex,0))]:
  block=obj.data.shape_keys.key_blocks[k];block.value=v;block.keyframe_insert(data_path='value',frame=f)
root.animation_data.action.name='WoodenBat_Swing_Elastic'
obj.data.shape_keys.animation_data.action.name='WoodenBat_Flex'
# Blender action evaluation: write baked motion as position/axis/side & signed flex. The runtime uses these
# exact Blender-authored samples, not reconstructed easing or Unity-specific animation retargeting.
motion={'duration':32/60,'contact':12/32,'frames':[]}
for f in range(33):
 scene.frame_set(f)
 q=root.rotation_quaternion.normalized();p=root.location
 z=q@Vector((0,0,1));x=q@Vector((1,0,0))
 def uc(v):return [round(v[0],6),round(v[2],6),round(-v[1],6)]
 flex=obj.data.shape_keys.key_blocks['FlexRight'].value-obj.data.shape_keys.key_blocks['FlexLeft'].value
 motion['frames'].append({'px':uc(p)[0],'py':uc(p)[1],'pz':uc(p)[2],
  'dx':uc(z)[0],'dy':uc(z)[1],'dz':uc(z)[2],'sx':uc(x)[0],'sy':uc(x)[1],'sz':uc(x)[2],'flex':round(flex,5)})
(OUT/'WoodenBatMotion.json').write_text(json.dumps(motion,indent=2))
scene.frame_set(0)
bpy.ops.object.select_all(action='DESELECT');root.select_set(True);obj.select_set(True);bpy.context.view_layer.objects.active=root
bpy.ops.export_scene.fbx(filepath=str(OUT/'WoodenBatSwing.fbx'),use_selection=True,object_types={'EMPTY','MESH'},apply_unit_scale=True,
 axis_forward='-Z',axis_up='Y',use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_step=1,bake_anim_simplify_factor=0,path_mode='COPY',embed_textures=False)
# Set source workbench to a readable material preview, choose model for easy inspection.
scene.frame_set(0);bpy.context.view_layer.objects.active=obj
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'WoodenBat.blend'))
print('BAT_OK verts',len(mesh.vertices),'polys',len(mesh.polygons),'keys',len(mesh.shape_keys.key_blocks),'frames',len(motion['frames']))

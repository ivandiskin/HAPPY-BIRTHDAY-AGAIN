"""Portable original painterly albedo generation; preserves Tree/HangPoint and material order."""
import bpy, math, os
import numpy as np
N=512
def rgb(a):return np.array(a,dtype=np.float32)/255
def coords():
    y,x=np.mgrid[0:N,0:N].astype(np.float32)/N
    return x,y
def fbm(x,y,seed,scales=(3,7,13,31)):
    rng=np.random.default_rng(seed);out=np.zeros_like(x)
    for i,f in enumerate(scales):
        p=rng.uniform(0,2*math.pi,4)
        out+=(np.sin(2*np.pi*(x*f+y*(f+2))+p[0])+np.cos(2*np.pi*(x*(f+1)-y*f)+p[1]))*(.5**i)*.5
    return out
def bark():
    x,y=coords()
    w=x+.023*np.sin(2*np.pi*y)+.009*np.sin(6*np.pi*y)+.011*fbm(x,y,129,(1,3,6))
    broad=(np.sin(w*2*np.pi*8+.4*np.sin(y*4*np.pi))+.38*np.sin(w*2*np.pi*17))*.55
    grain=np.sin(2*np.pi*(w*27+.25*np.sin(y*4*np.pi)))
    fine=np.sin(2*np.pi*(w*61+.3*np.cos(y*6*np.pi)))
    u=(w*12+.15*np.sin(y*2*np.pi*2))%1
    groove=np.exp(-((u-.14)/.088)**2)*(.45+.55*(.5+.5*np.sin(2*np.pi*y*3+np.floor(w*12)*1.77)))
    ridge=np.exp(-((u-.29)/.13)**2)
    a=rgb([139,84,46])+(.045*broad+.013*grain+.006*fine+.013*fbm(x,y,16,(5,11,26,49)))[:,:,None]*rgb([255,196,135])
    a-=groove[:,:,None]*rgb([31,22,15]);a+=ridge[:,:,None]*rgb([29,23,12])
    for cx,cy,rx,ry in [(0.19,.26,.067,.102),(.67,.66,.053,.081),(.84,.12,.036,.058),(.39,.86,.04,.064)]:
        dx=((x-cx+.5)%1-.5)+.02*np.sin((y-cy)*13);dy=(y-cy+.5)%1-.5
        r=np.sqrt((dx/rx)**2+(dy/ry)**2)
        ring=(np.exp(-((r-.72)/.135)**2)+.5*np.exp(-((r-1.14)/.1)**2))*(.75+.25*np.sin(dy*38+dx*11))
        center=np.exp(-r*r*9)
        a-=ring[:,:,None]*rgb([31,23,15])+center[:,:,None]*rgb([30,19,12])
        hl=np.exp(-((r-.93)/.1)**2)*(.55+.45*np.sin(np.arctan2(dy,dx)))
        a+=hl[:,:,None]*rgb([25,16,8])
    return np.clip(a,0,1)
def leaves(seed,light):
    x,y=coords();rng=np.random.default_rng(seed)
    base=np.zeros((N,N,3),dtype=np.float32)+rgb([66,119,44] if not light else [102,145,48])
    base+=fbm(x,y,seed,(3,6,12,25))[:,:,None]*rgb([18,22,11])
    for i in range(420):
        cx,cy=rng.random(2);ang=rng.uniform(-math.pi,math.pi);l=rng.uniform(.022,.065);w=l*rng.uniform(.35,.63)
        dx=(x-cx+.5)%1-.5;dy=(y-cy+.5)%1-.5
        s=(dx*math.cos(ang)+dy*math.sin(ang))/l;t=(-dx*math.sin(ang)+dy*math.cos(ang))/w
        d=np.sqrt(s*s+(t/(.82+.18*np.cos(np.clip(s,-1,1)*math.pi)))**2)
        alpha=np.clip((1-d)*4,0,1)*rng.uniform(.38,.88)
        color=rgb(([117,161,61] if not light else [174,196,73]))+rng.uniform(-.065,.075)
        color=np.clip(color[None,None,:]+(np.clip(-t,-1,1)*.024+np.clip(s,-1,1)*.015)[:,:,None],0,1)
        base=base*(1-alpha[:,:,None])+color*alpha[:,:,None]
        if i%5==0:
            mid=np.clip((.12-np.abs(t))*6,0,1)*np.clip(1-np.abs(s),0,1)*alpha*.3
            base+=mid[:,:,None]*rgb([62,60,25])
    base+=fbm(x,y,seed+45,(31,56,89))[:,:,None]*rgb([4,5,3])
    return np.clip(base,0,1)
def save_tex(name,array,dest):
    im=bpy.data.images.new(name,width=N,height=N,alpha=False)
    pixels=np.ones((N,N,4),dtype=np.float32);pixels[:,:,:3]=array
    im.pixels.foreach_set(pixels.ravel())
    im.filepath_raw=os.path.join(dest,name+".png");im.file_format='PNG';im.save()
    destpath=im.filepath_raw;bpy.data.images.remove(im);im=bpy.data.images.load(destpath,check_existing=False);im.pack()
    return im
def assign_uv(root):
    mesh=root.data;edges=[[] for _ in mesh.vertices]
    for e in mesh.edges:
        a,b=e.vertices;edges[a].append(b);edges[b].append(a)
    comp=[-1]*len(edges);centers=[];extents=[]
    for i in range(len(edges)):
        if comp[i]>=0:continue
        no=len(centers);ids=[];q=[i];comp[i]=no
        while q:
            v=q.pop();ids.append(v)
            for a in edges[v]:
                if comp[a]<0:comp[a]=no;q.append(a)
        vv=np.array([tuple(mesh.vertices[n].co) for n in ids]);lo=vv.min(axis=0);hi=vv.max(axis=0)
        centers.append((lo+hi)/2);extents.append(hi-lo)
    uv=mesh.uv_layers.active or mesh.uv_layers.new(name="UVMap")
    for p in mesh.polygons:
        mid=p.material_index;c=comp[p.vertices[0]];center=centers[c];extent=extents[c];uvs=[]
        for idx in p.loop_indices:
            v=np.array(mesh.vertices[mesh.loops[idx].vertex_index].co);d=v-center
            if mid==0:
                if extent[0]>extent[2]*1.4:
                    u=math.atan2(d[2],d[1])/(2*math.pi)+.5;t=-v[0]/2+.13*c
                else:u=math.atan2(d[1],d[0])/(2*math.pi)+.5;t=v[2]/2.5+.13*c
            else:
                n=np.linalg.norm(d);u=math.atan2(d[1],d[0])/(2*math.pi)+.5
                t=math.asin(np.clip(d[2]/max(n,1e-5),-1,1))/math.pi+.5
            uvs.append((idx,u,t))
        us=[q[1] for q in uvs];seam=max(us)-min(us)>.5
        for idx,u,t in uvs:
            if seam and u<.5:u+=1
            if mid!=0:u=u*2+.237*c;t=t*1.4+.183*c
            uv.data[idx].uv=(u,t)
    mesh.update()
def apply_tree_paint(root,project_root):
    dest=os.path.join(project_root,"Assets","_Game","Art","Textures");os.makedirs(dest,exist_ok=True)
    tex=[save_tex("TreeBarkPaint",bark(),dest),save_tex("TreeLeavesShadePaint",leaves(3141,False),dest),save_tex("TreeLeavesSunPaint",leaves(6172,True),dest)]
    assign_uv(root)
    expected=["M_TreeBrown","M_TreeGreen","M_TreeGreenLight"]
    assert [m.name for m in root.data.materials]==expected,[m.name for m in root.data.materials]
    for mat,im in zip(root.data.materials,tex):
        mat.use_nodes=True;bsdf=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        bsdf.inputs["Roughness"].default_value=.97
        node=mat.node_tree.nodes.new("ShaderNodeTexImage");node.image=im;node.interpolation="Linear";node.extension="REPEAT"
        mat.node_tree.links.new(node.outputs["Color"],bsdf.inputs["Base Color"]);mat.node_tree.nodes.active=node
    bpy.context.scene.display.shading.color_type="TEXTURE"

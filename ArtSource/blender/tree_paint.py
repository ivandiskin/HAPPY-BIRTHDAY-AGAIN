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
    """Opaque broken-brush strokes, related to the painted yard turf.
    Grain runs along the trunk, not a smooth repeating laminated wood pattern."""
    x,y=coords()
    rng=np.random.default_rng(88314)
    a=np.zeros((N,N,3),dtype=np.float32)+rgb([151,91,49])
    a+=fbm(x,y,154,(2,5,9,16))[:,:,None]*rgb([14,11,7])

    def stroke(cx,cy,length,width,angle,color,opacity,seed):
        # Work in a small local patch; wrap both axes for seamless cylindrical UV.
        rad=int(math.ceil(math.sqrt(length**2+width**2)*N))+3
        ix=np.arange(int(cx*N)-rad,int(cx*N)+rad+1)
        iy=np.arange(int(cy*N)-rad,int(cy*N)+rad+1)
        dx=(ix[None,:]+.5)/N-cx
        dy=(iy[:,None]+.5)/N-cy
        ca,sa=math.cos(angle),math.sin(angle)
        s=(dx*ca+dy*sa)/length
        t=(-dx*sa+dy*ca)/width
        # Jagged ends and brush fibers; nearly opaque swatches instead of smooth gradients.
        tip=1-.11*np.sin(17*t+seed)-.08*np.cos(33*t+.7*seed)
        edge=.88+.12*np.sin(11*s+seed)+.07*np.sin(23*s)
        taper=1-.19*np.clip(s,0,1)**2
        mask=np.clip((tip-np.abs(s))*12,0,1)*np.clip((edge*taper-np.abs(t))*12,0,1)
        bristles=.85+.15*np.cos(t*48+seed)
        mask*=np.clip(bristles,0,1)*opacity
        yy,xx=np.ix_(iy%N,ix%N)
        patch=a[yy,xx]
        a[yy,xx]=patch*(1-mask[:,:,None])+rgb(color)*mask[:,:,None]
    # Underpainting: larger translucent vertical swatches with varied hues.
    palette=[(128,77,44),(137,82,45),(160,99,56),(170,108,62),(181,119,69),(143,81,45)]
    for i in range(180):
        cx,cy=rng.random(2);l=rng.uniform(.045,.165);w=rng.uniform(.012,.036)
        col=palette[rng.integers(len(palette))]
        stroke(cx,cy,l,w,math.pi/2+rng.uniform(-.13,.13),col,rng.uniform(.30,.60),rng.uniform(0,6))
    # Mid and fine strokes provide visible expressive paint texture in first person.
    brush_palette=[(123,71,43),(135,78,43),(170,101,54),(187,119,65),(203,139,79),(150,87,45),(163,96,51)]
    for i in range(370):
        cx,cy=rng.random(2);l=rng.uniform(.019,.083);w=rng.uniform(.005,.016)
        col=brush_palette[rng.integers(len(brush_palette))]
        stroke(cx,cy,l,w,math.pi/2+rng.uniform(-.22,.22),col,rng.uniform(.40,.81),rng.uniform(0,6))
    # Broken bark creases: uneven dark brush edges, not full-length parallel stripes.
    for i in range(36):
        cx,cy=rng.random(2); angle=math.pi/2+rng.uniform(-.13,.13)
        stroke(cx,cy,rng.uniform(.045,.115),rng.uniform(.002,.0045),angle,(104,60,39),rng.uniform(.45,.72),rng.uniform(0,6))
        stroke((cx+.009)%1,(cy+.003)%1,rng.uniform(.025,.055),rng.uniform(.0018,.0033),angle,(195,128,72),.55,rng.uniform(0,6))
    # A few compact painterly knot eyes rendered with overlapping arcs, no perfect rings.
    for cx,cy,rx,ry in [(0.19,.27,.025,.059),(.67,.66,.023,.049),(.39,.86,.016,.035)]:
        for ring in range(2):
            for k in range(9):
                ang=2*math.pi*k/9 + rng.uniform(-.12,.12)
                dx=rx*(1+.53*ring)*math.cos(ang)
                dy=ry*(1+.3*ring)*math.sin(ang)
                tangent=math.atan2(ry*math.cos(ang),-rx*math.sin(ang))
                stroke((cx+dx)%1,(cy+dy)%1,.014 if ring else .011,.0032,tangent,(113,64,39) if ring==0 else (184,115,61),.66,rng.uniform(0,6))
        stroke(cx,cy,.014,.0055,math.pi/2+.21,(102,60,37),.7,2.2)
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

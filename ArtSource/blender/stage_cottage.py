"""The plywood birthday cottage. Authored in metres around existing house pivots.
Run in Blender background with --python .../stage_cottage.py. For isolated preview:
-- <output-directory> <atlas-path>. A scene regeneration is neither needed nor wanted."""
import sys, math, os, random
from collections import defaultdict
from pathlib import Path
import bpy
from mathutils import Vector
from mathutils.geometry import tessellate_polygon
from mathutils.bvhtree import BVHTree
BASE=Path(__file__).resolve().parents[2]
LEGACY=BASE/'ArtSource'/'blender'
if not (LEGACY/'common.py').exists(): LEGACY=Path(os.environ['HBA_ART_SOURCE']) # isolated preview
sys.path.insert(0,str(LEGACY))
import common as C
import house as H
TMPARGS=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
isolated=bool(TMPARGS and TMPARGS[0]!='dressed')
out=Path(TMPARGS[0]) if isolated else None
atlas=Path(TMPARGS[1]) if isolated else BASE/'Assets/_Game/Art/Textures/PaintedCottage.png'
def dest(name,kind):
    if isolated: return out/name
    return BASE/({'art':'ArtSource/blend','mdl':'Assets/_Game/Art/Models','pic':'ArtSource/renders','stat':'ArtSource/stats'}[kind])/name
def uv(tile,u,v):
    # v=0 at material bottom. Solids use a small patch from the palette tile.
    u=max(0,min(1,u));v=max(0,min(1,v))
    if tile>=16:
        k=tile-16;u=((k%4)+.28+.44*u)/4;v=(3-k//4+.28+.44*v)/4;tile=15
    return ((tile%4*256+5+246*u)/1024,1-(tile//4*256+5+246*(1-v))/1024)
def vec(x):return Vector(x)
def tri_normal(points):
    n=vec((0,0,0))
    for i,p in enumerate(points):n+=vec(p).cross(vec(points[(i+1)%len(points)]))
    return n
class Geo:
    def __init__(self):self.v=[];self.f=[];self.t=[];self.cache={};self.faceset=set()
    def face(self,pts,tile,tex=None,normal=None):
        pts=[vec(p) for p in pts]
        if tex is None:tex=[(0,0),(1,0),(1,1),(0,1)][:len(pts)]
        if normal and tri_normal(pts).dot(vec(normal))<0:pts.reverse();tex=list(reversed(tex))
        if tri_normal(pts).length_squared<1e-14:return
        idx=[]
        for p in pts:
            key=tuple(round(float(c),7) for c in p)
            if key not in self.cache: self.cache[key]=len(self.v);self.v.append(key)
            idx.append(self.cache[key])
        tt=[uv(tile,*q) for q in tex]
        # Explicit triangulation for FBX/importer parity. Convex quads only; all irregular
        # arches are split into vertical strips below.
        for i in range(1,len(idx)-1):
            a,b,c=0,i,i+1
            if len({idx[a],idx[b],idx[c]})<3: continue
            if (pts[b]-pts[a]).cross(pts[c]-pts[a]).length_squared<1e-14:continue
            key=tuple(sorted((idx[a],idx[b],idx[c])))
            if key in self.faceset:continue
            self.faceset.add(key);self.f.append((idx[a],idx[b],idx[c]));self.t.append((tt[a],tt[b],tt[c]))
    def clean_coplanar(self):
        # Only remove positive-area exact-plane overlaps. Adjacent faces, opposing
        # normals, opening edges and noncoplanar intersections are left unchanged.
        groups=defaultdict(list); record=[]
        def cr(a,b,c):return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
        def signed(poly):return .5*sum(poly[j][0]*poly[(j+1)%len(poly)][1]-poly[j][1]*poly[(j+1)%len(poly)][0] for j in range(len(poly)))
        def area(poly):return abs(signed(poly)) if len(poly)>2 else 0.0
        def split(poly,a,b,ori):
            inside=[];outside=[]
            for j,p in enumerate(poly):
                q=poly[(j+1)%len(poly)];u=cr(a,b,p)*ori;v=cr(a,b,q)*ori
                if abs(u)<1e-10:u=0
                if abs(v)<1e-10:v=0
                if u>=0:inside.append(p)
                if u<=0:outside.append(p)
                if u*v<0:
                    t=u/(u-v);pt=tuple(p[k]+(q[k]-p[k])*t for k in range(2))
                    inside.append(pt);outside.append(pt)
            return inside,outside
        def bounds(poly):return [(min(v[a] for v in poly),max(v[a] for v in poly)) for a in range(2)]
        def overlaps(a,b):return all(a[i][0]<b[i][1]-1e-9 and b[i][0]<a[i][1]-1e-9 for i in range(2))
        def subtract(poly,tri):
            # Collect disjoint outside fragments; if intersection has no area,
            # return the untouched polygon instead of introducing a new edge.
            orig=poly;pieces=[];ori=1 if signed(tri)>0 else -1
            for i in range(3):
                poly,out=split(poly,tri[i],tri[(i+1)%3],ori)
                if area(out)>1e-10:pieces.append(out)
                if area(poly)<1e-9:return [orig]
            return pieces
        for i,ix in enumerate(self.f):
            pts=[vec(self.v[j]) for j in ix];n=(pts[1]-pts[0]).cross(pts[2]-pts[0]).normalized()
            ax=max(range(3),key=lambda k:abs(n[k]));other=[k for k in range(3) if k!=ax]
            key=tuple(round(v,5) for v in [*n,n.dot(pts[0])])
            poly=[tuple(p[k] for k in other) for p in pts]
            groups[key].append(i);record.append((pts,n,ax,other,poly,bounds(poly)))
        # Overlay concerns are small: no more than a few hundred faces share a plane.
        fragments={};count=0
        for indices in groups.values():
            for k,i in enumerate(indices):
                pts,n,ax,other,poly,bb=record[i];pieces=[poly];changed=False
                for j in indices[k+1:]:
                    _,_,_,_,q,qb=record[j]
                    if not overlaps(bb,qb):continue
                    next=[]
                    for piece in pieces:
                        if not overlaps(bounds(piece),qb):next.append(piece);continue
                        diff=subtract(piece,q)
                        if len(diff)!=1 or diff[0] is not piece:changed=True
                        next.extend(diff)
                    pieces=next
                    if not pieces:break
                if changed:
                    fragments[i]=pieces;count+=1
        if not count:return 0
        oldf=self.f;oldt=self.t;self.f=[];self.t=[];self.faceset=set()
        def vertex(p):
            key=tuple(round(float(c),7) for c in p)
            if key not in self.cache:self.cache[key]=len(self.v);self.v.append(key)
            return self.cache[key]
        for i,ix in enumerate(oldf):
            if i not in fragments:
                self.f.append(ix);self.t.append(oldt[i]);self.faceset.add(tuple(sorted(ix)));continue
            pts,n,ax,other,t,_=record[i]
            den=cr(*t);aa,ab,ac=oldt[i]
            for poly in fragments[i]:
                # Poly is a convex fragment of the original triangle. Interpolate
                # the source UVs barycentrically to preserve the painted details.
                vv=[];uvs=[]
                for p in poly:
                    v=cr(t[0],p,t[2])/den;w=cr(t[0],t[1],p)/den;u=1-v-w
                    pos=pts[0]*u+pts[1]*v+pts[2]*w
                    vid=vertex(pos);tex=(aa[0]*u+ab[0]*v+ac[0]*w,aa[1]*u+ab[1]*v+ac[1]*w)
                    if not vv or vv[-1]!=vid:vv.append(vid);uvs.append(tex)
                if len(vv)>2 and vv[0]==vv[-1]:vv.pop();uvs.pop()
                for j in range(1,len(vv)-1):
                    ids=(vv[0],vv[j],vv[j+1])
                    if len(set(ids))<3:continue
                    a,b,c=[vec(self.v[k]) for k in ids];normal=(b-a).cross(c-a)
                    if normal.length_squared<1e-14:continue
                    tex=(uvs[0],uvs[j],uvs[j+1])
                    if normal.dot(n)<0:ids=(ids[0],ids[2],ids[1]);tex=(tex[0],tex[2],tex[1])
                    key=tuple(sorted(ids))
                    if key in self.faceset:continue
                    self.faceset.add(key);self.f.append(ids);self.t.append(tex)
        print('Cleaned coplanar triangles:',count)
        return count
    def obj(self,name,mat,root,origin=(0,0,0)):
        me=bpy.data.meshes.new(name);me.from_pydata([vec(p)-vec(origin) for p in self.v],[],self.f);me.materials.append(mat)
        u=me.uv_layers.new(name='Stage paint')
        for p,tri in zip(me.polygons,self.t):
            for li,tex in zip(p.loop_indices,tri):u.data[li].uv=tex
        assert not me.validate(verbose=True,clean_customdata=False),name+': invalid topology'
        me.update();o=bpy.data.objects.new(name,me);bpy.context.scene.collection.objects.link(o);o.parent=root;o.location=origin;return o
    def panel(self,p0,p1,p2,p3,t,faceN=None,tex=None):self.face([p0,p1,p2,p3],t,tex,faceN)
    def box(self,c,s,t,angle=0,axis=None):
        cx,cy,cz=c;w,h,d=[v*.5 for v in s]; vv=[(-w,-h,-d),(w,-h,-d),(w,h,-d),(-w,h,-d),(-w,-h,d),(w,-h,d),(w,h,d),(-w,h,d)]
        ca,sa=math.cos(angle),math.sin(angle)
        vs=[(cx+x*ca+z*sa,cy+y,cz-x*sa+z*ca) for x,y,z in vv]
        for f in [(3,2,1,0),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)]:
            pts=[vv[i] for i in f]
            spans=[max(q[i] for q in pts)-min(q[i] for q in pts) for i in range(3)]
            free=sorted(range(3),key=lambda i:spans[i],reverse=True);a,b=free[:2]
            # Optional x-z front atlas, otherwise grain follows longest axis.
            if axis and axis[0] in (a,b) and axis[1] in (a,b):a,b=axis
            tex=[((q[a]-min(v[a] for v in pts))/max(spans[a],1e-6),(q[b]-min(v[b] for v in pts))/max(spans[b],1e-6)) for q in pts]
            self.face([vs[i] for i in f],t,tex)
    def stick(self,p,q,width,depth,t):
        p,q=vec(p),vec(q);dx=q.x-p.x;dz=q.z-p.z
        if abs(p.y-q.y)<1e-4:
            self.box((p+q)/2,(math.hypot(dx,dz),depth,width),t,-math.atan2(dz,dx))
        else:
            # ribbon with square cross section along an arbitrary segment
            l=(q-p).normalized();u=l.cross(vec((1,0,0))) if abs(l.x)<.9 else l.cross(vec((0,1,0)))
            u.normalize();v=l.cross(u);a=u*width/2;b=v*depth/2
            r=[p+a+b,p-a+b,p-a-b,p+a-b];s=[q+a+b,q-a+b,q-a-b,q+a-b]
            self.face(r,t,normal=-l);self.face(s,t,normal=l)
            for i in range(4):
                j=(i+1)%4;self.face([r[i],r[j],s[j],s[i]],t,normal=(r[i]+r[j])*.5-p)
    def ringxz(self,cx,y,cz,rx,rz,t,n=12):
        for i in range(n):
            th=2*math.pi*i/n;ph=2*math.pi*(i+1)/n
            self.face([(cx,y,cz),(cx+rx*math.cos(th),y,cz+rz*math.sin(th)),(cx+rx*math.cos(ph),y,cz+rz*math.sin(ph))],t,[(.5,.5),(0,0),(1,0)],(0,-1,0))
    def roof(self,pts,top,edge):
        # Face N enforced independently: reflected gables get correct sidedness.
        self.face(pts,top,normal=(0,0,1))
        bot=[(p[0],p[1],p[2]-.085) for p in pts]
        self.face(bot,edge,normal=(0,0,-1))
        center=sum([vec(p) for p in pts],vec((0,0,0)))/4
        for i in range(4):
            j=(i+1)%4;m=(vec(pts[i])+vec(pts[j]))*.5-center
            self.face([bot[i],bot[j],pts[j],pts[i]],edge,normal=(m.x,m.y,0))
def rectXZ(g,y,x0,x1,z0,z1,t,n=(0,-1,0),uvbox=None):
    if uvbox is None: uvbox=(0,0,1,1)
    u,v,U,V=uvbox;g.panel((x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1),t,n,[(u,v),(U,v),(U,V),(u,V)])
def rectYZ(g,x,y0,y1,z0,z1,t,s):
    g.panel((x,y0,z0),(x,y1,z0),(x,y1,z1),(x,y0,z1),t,(s,0,0))
def crest(z,x,h=.55):return z+math.sqrt(max(0,h*h-x*x))
def shell():
    g=Geo(); w=2.45;d0=-.075;d1=3.825;ei=2.55;ridge=4.00;yc=1.87;th=.075;floor=.012;rw=2.30
    hw=.545;spring=1.625;win=-1.61;ws=.32;wz=1.49
    # Two-sided structural wall with the exact original arched cut, not a black decal.
    for y,width,height,n,t in [(d0,w,ei,(0,-1,0),0),(.075,rw,2.5,(0,1,0),4)]:
        knots=sorted(set([-width,-hw,hw,width]+[hw*math.cos(math.pi*k/16) for k in range(1,16)]+[win-ws,win+ws]))
        for a,b in zip(knots,knots[1:]):
            mid=(a+b)/2; inside=abs(mid)<hw
            lo0=crest(spring,a,hw) if inside else 0;lo1=crest(spring,b,hw) if inside else 0
            spans=[(lo0,lo1,height,height)]
            if win-ws<mid<win+ws:spans=[(0,0,wz-ws,wz-ws),(wz+ws,wz+ws,height,height)]
            for la,lb,ta,tb in spans:
                pts=[(a,y,la),(b,y,lb),(b,y,tb),(a,y,ta)]
                g.face(pts,t,[((p[0]+width)/(2*width),p[2]/height) for p in pts],n)
    # thickness following arch; no geometry across the threshold
    arc=[(-hw,0)]+[(hw*math.cos(math.pi*(1-i/16)),spring+hw*math.sin(math.pi*(1-i/16))) for i in range(17)]+[(hw,0)]
    for (a,z),(b,q) in zip(arc,arc[1:]):
        g.panel((a,d0,z),(b,d0,q),(b,.075,q),(a,.075,z),2,(-.5*(a+b),0,min(spring-.5*(z+q),0)))
    rectXZ(g,d1,-w,w,0,ei,0,(0,1,0));rectXZ(g,3.675,-rw,rw,0,2.5,4)
    for s in (-1,1):
        x=s*w
        rectYZ(g,x,d0,d1,0,ei,0,s)
        g.face([(x,d0,ei),(x,d1,ei),(x,yc,ridge)],2,[(0,0),(1,0),(.5,1)],(s,0,0))
        rectYZ(g,s*rw,.075,3.675,0,2.5,4,-s)
        g.box((s*(w+.008),yc,.63),(.09,d1-d0+.04,.12),2);g.box((s*(w+.012),yc,.09),(.105,d1-d0+.12,.18),8)
        for yy in (d0,d1):g.box((s*(w-.046),yy,1.23),(.155,.16,2.46),2)
        g.box((s*w,yc,2.435),(.115,d1-d0+.12,.10),2)
    g.panel((-rw,.075,floor),(rw,.075,floor),(rw,3.675,floor),(-rw,3.675,floor),5,(0,0,1))
    g.panel((-rw,.075,2.5),(rw,.075,2.5),(rw,3.675,2.5),(-rw,3.675,2.5),9,(0,0,-1))
    g.box((0,0,.006),(2*hw,.16,.014),2)
    for a,b in ((-w,-.79),(.79,w)):
        for z,h,t in ((.09,.18,8),(.63,.12,2),(2.435,.10,2)):
            g.box(((a+b)/2,d0-.029,z),(b-a,.105,h),t)
    for z,h,t in ((.09,.18,8),(.63,.12,2),(2.435,.10,2)):
        g.box((0,d1+.03,z),(2*w,.105,h),t)
    # Main gable spans across the facade, with a slight rise at the ends and
    # a different breadth than the projecting steep little porch.
    for sign in (-1,1):
        sideLen=(yc-d0 if sign<0 else d1-yc)+.28
        for k in range(2):
            a,b=k*.5,(k+1)*.5
            def z(v):return ridge-(ridge-2.42)*v-.13*math.sin(v*math.pi)
            # long faces carry contiguous hand-painted shingle rows
            pts=[(-2.69,yc+sign*sideLen*a,z(a)),(2.69,yc+sign*sideLen*a,z(a)),(2.69,yc+sign*sideLen*b,z(b)),(-2.69,yc+sign*sideLen*b,z(b))]
            g.face(pts,1,[(0,1-a),(1,1-a),(1,1-b),(0,1-b)],(0,0,1));g.face([(x,y,h-.10) for x,y,h in pts],8,normal=(0,0,-1))
            for i,j in ((0,3),(1,2),(2,3) if k==1 else (0,1)):
                p,q=pts[i],pts[j];dx,dy=(q[0]+p[0])/2,(q[1]+p[1])/2-yc
                g.face([p,q,(q[0],q[1],q[2]-.10),(p[0],p[1],p[2]-.10)],2,normal=(dx,dy,0))
            for sx in (-1,1):
                g.stick((sx*2.58,yc+sign*sideLen*a,z(a)-.155),(sx*2.58,yc+sign*sideLen*b,z(b)-.155),.115,.095,2)
    g.box((0,yc,ridge+.013),(5.43,.12,.09),10)
    # Porch. Compact deep entry, no volume in the player's walking aperture.
    pf=-.655;pr=1.46;px=1.08;pz=3.43;pedge=2.29
    for s in (-1,1):
        # Keep the eaves outside the room. Higher ridge continues until it
        # disappears under the main roof, but its low slopes stop at the facade.
        def p(x,y):return (s*x,y,pz+(y-pf)/(pr-pf)*.05-(pz-pedge)*x/px)
        cut=.073; inner=.76
        g.roof([p(0,pf),p(0,cut),p(px,cut),p(px,pf)],1,2)
        g.roof([p(0,cut),p(0,pr),p(inner,pr),p(inner,cut)],1,2)
        g.stick((s*px,pf-.047,pedge-.045),(0,pf-.047,pz-.045),.115,.09,2)
        g.box((s*.885,-.25,1.13),(.145,.77,2.26),2);g.box((s*.885,-.25,.115),(.194,.81,.23),8)
        g.stick((s*.87,pf+.05,1.90),(s*.64,pf+.05,2.25),.085,.09,2)
    g.face([(-1.0,pf+.07,2.29),(1.0,pf+.07,2.29),(0,pf+.07,pz-.11)],2,[(0,0),(1,0),(.5,1)],(0,-1,0))
    # Narrow, recessed cottage tracery above the arch.
    for s in (-1,1):
        g.stick((s*.77,pf+.028,2.32),(0,pf+.028,2.94),.065,.055,9)
        for i in range(3):
            x=s*(.10+i*.092);g.box((x,pf+.016,2.98-.061*i),(.034,.025,.13),8)
    g.box((0,pf+.015,2.31),(1.86,.09,.08),2)
    # Continuous mitered casing instead of a ring of intersecting boxes.
    # The inner jamb preserves clearance for the existing door and hinge.
    hi=.538;ho=.629
    def jamb(r):
        return [(-r,0)]+[(r*math.cos(math.pi*(1-i/16)),spring+r*math.sin(math.pi*(1-i/16))) for i in range(17)]+[(r,0)]
    ai,ao=jamb(hi),jamb(ho);yf=-.163;yb=-.067
    for i in range(len(ai)-1):
        a,b=ai[i],ai[i+1];c,d=ao[i],ao[i+1]
        g.face([(a[0],yf,a[1]),(b[0],yf,b[1]),(d[0],yf,d[1]),(c[0],yf,c[1])],2,[(0,0),(1,0),(1,1),(0,1)],(0,-1,0))
        for u,v,n in [(a,b,(-a[0]-b[0],0,2*spring-a[1]-b[1])),(c,d,(c[0]+d[0],0,c[1]+d[1]-2*spring))]:
            g.face([(u[0],yf,u[1]),(v[0],yf,v[1]),(v[0],yb,v[1]),(u[0],yb,u[1])],2,normal=n)
    for i in (0,-1):
        a,c=ai[i],ao[i]
        g.face([(a[0],yf,a[1]),(c[0],yf,c[1]),(c[0],yb,c[1]),(a[0],yb,a[1])],2,normal=(0,0,-1))
    # Small warm window. Glass is double-sided in wall aperture; casing does
    # not protrude into walk route. Back/inside glow is from painted glass.
    def winFront(cx,y,cz,s,inside=False):
        sign=1 if inside else -1; n=(0,sign,0)
        rectXZ(g,y,cx-s,cx+s,cz-s,cz+s,6,n)
        for side in (-1,1):
            g.box((cx+side*(s+.043),y+sign*.008,cz),(.081,.105,2*s+.16),9)
            g.box((cx,y+sign*.008,cz+side*(s+.04)),(2*s+.165,.10,.075),9)
        g.box((cx,y+sign*.025,cz),(.029,.038,2*s),2)
        g.box((cx,y+sign*.025,cz+.035),(2*s,.038,.035),2)
        g.box((cx,y+sign*.048,cz-s-.095),(2*s+.25,.21,.075),2)
    winFront(win,-.085,wz,ws);winFront(win,.071,wz,ws,True)
    for s in (-1,):
        x=s*(w+.015);cy=.87;sz=.28;cz=1.49
        rectYZ(g,x,cy-sz,cy+sz,cz-sz,cz+sz,6,s)
        for sg in (-1,1):
            g.box((x,cy+sg*(sz+.034),cz),(.10,.072,sz*2+.12),2)
            g.box((x,cy,cz+sg*(sz+.032)),(.10,sz*2+.14,.066),9)
        g.box((x+s*.018,cy,cz),(.05,.034,sz*2),2)
    # Exterior lamp by the entry. Actual luminous Unity material applied only
    # to the atlas lamp/window paint; no extra real-time light or shadows.
    lx=-1.04;ly=-.43;lz=1.84
    g.box((lx,-.12,lz+.25),(.075,.18,.12),8);g.box((lx,-.31,lz+.28),(.045,.42,.05),8)
    g.box((lx,ly,lz+.18),(.045,.05,.15),8)
    g.box((lx,ly,lz),(.145,.13,.20),24);g.box((lx,ly,lz+.126),(.205,.19,.05),8);g.box((lx,ly,lz-.113),(.17,.15,.035),8)
    for sx in (-1,1):
        for sy in (-1,1):g.box((lx+sx*.072,ly+sy*.065,lz),(.015,.015,.22),8)
    # Bedroom: waist-high furniture against walls, mattress and mirror stay
    # in their authored positions, central route to the bed is empty.
    for sx in (-1,1):
        g.box((sx*(rw-.018),1.868,.35),(.036,3.6,.69),14)
        g.box((sx*(rw-.028),1.868,.715),(.056,3.6,.055),9)
    for y in (.09,3.66):
        for a,b in ((-rw,-.65),(.65,rw)) if y<1 else ((-rw,rw),):
            g.box(((a+b)/2,y,.35),(b-a,.036,.69),14)
            g.box(((a+b)/2,y,.715),(b-a,.055,.055),9)
    # A low spruce-green cupboard, one painted panel and brass turns.
    g.box((-1.18,3.455,.58),(1.18,.40,1.12),14)
    rectXZ(g,3.247,-1.72,-.64,.09,1.09,11)
    g.box((-1.18,3.43,1.17),(1.26,.46,.075),2)
    # The child's toy train parked on top: engine, one wagon and 4 wooden wheels.
    for x,w,col in [(-1.48,.24,19),(-1.15,.26,20)]:
        g.box((x,3.42,1.28),(w,.13,.092),col)
        for dx in (-.074,.074):g.ringxz(x+dx,3.344,1.24,.04,.04,27)
    g.box((-1.56,3.42,1.38),(.105,.13,.13),20);g.box((-1.38,3.42,1.365),(.031,.04,.105),27)
    # Two taped crayon drawings; the gaps are intentionally quiet.
    for cx,cz,sz,t in [(-1.39,1.79,.45,12),(-.69,1.77,.34,13)]:
        rectXZ(g,3.655,cx-sz*.52,cx+sz*.52,cz-sz*.62,cz+sz*.62,t)
        g.box((cx-.10,3.649,cz+sz*.62),(.10,.012,.035),26,-.15)
        g.box((cx+.10,3.649,cz+sz*.62),(.10,.012,.035),26,.13)
    # Pinned garland with only five flags, painted colours and slack cord.
    for i in range(7):
        a=i/7;b=(i+1)/7
        def gar(v): return (.09+1.94*v,3.628,2.27-.20*math.sin(math.pi*v))
        g.stick(gar(a),gar(b),.011,.013,27)
        if i not in (0,6):
            x,y,z=gar((a+b)/2);g.face([(x-.087,y,z),(x+.087,y,z+.015),(x-.02,y-.015,z-.16)],16+[3,4,2,6,3][i-1],normal=(0,-1,0))
    # Curtains, growth marks at the entrance. All simple and legible at PSX
    # resolution; oversized ribbons instead of micro-detail.
    for s in (-1,1):
        x=win+s*.31
        g.face([(x-s*.115,.135,1.93),(x+s*.15,.135,1.93),(x+s*.075,.16,1.22),(x-s*.035,.19,1.26)],10,normal=(0,1,0))
    g.box((win,.143,1.956),(.99,.066,.055),2)
    for j,h in enumerate((.64,.83,1.00,1.12,1.26)):
        g.box((.686,.114,h),(.055+j%2*.031,.013,.011),27)
    # Rug, painted flat to avoid dozens of geometry pom-poms.
    g.panel((-1.0,1.40,.024),(.55,1.40,.024),(.55,2.91,.024),(-1.0,2.91,.024),7,(0,0,1))
    # Dome (faceted warm enamel), no lights are added to the scene.
    rz=2.48;rad=.18;n=12
    for j in range(n):
        a=2*math.pi*j/n;b=2*math.pi*(j+1)/n
        p=(rad*math.cos(a),1.87+rad*math.sin(a),rz);q=(rad*math.cos(b),1.87+rad*math.sin(b),rz)
        g.face([p,q,(0,1.87,rz-.10)],17,normal=(math.cos(a),math.sin(a),-1))
    return g
def door():
    g=Geo();hw=.525;spring=1.625;z0=.020
    arcs=[(hw*math.cos(math.pi*(1-i/20)),spring+hw*math.sin(math.pi*(1-i/20))) for i in range(21)]
    for (x,z),(xx,zz) in zip(arcs,arcs[1:]):
        for y,n in [(-.030,(0,-1,0)),(.03,(0,1,0))]:
            pts=[(x,y,z0),(xx,y,z0),(xx,y,zz),(x,y,z)]
            g.face(pts,3,[((p[0]+hw)/(2*hw),p[2]/(spring+hw)) for p in pts],n)
        g.face([(x,-.03,z),(xx,-.03,zz),(xx,.03,zz),(x,.03,z)],2,normal=((x+xx)/2,0,(z+zz)/2-spring))
    # Flush side end caps, rather than extra boxes sharing front/back faces.
    for s in (-1,1):
        x=s*hw
        g.face([(x,-.03,z0),(x,.03,z0),(x,.03,spring),(x,-.03,spring)],2,normal=(s,0,0))
    g.face([(-hw,-.03,z0),(hw,-.03,z0),(hw,.03,z0),(-hw,.03,z0)],2,normal=(0,0,-1))
    for sy in (-1,1):
        for z in (.32,1.50):g.box((-.37,sy*.038,z),(.29,.016,.035),8)
        g.box((.382,sy*.042,1.00),(.066,.024,.14),8)
        g.box((.358,sy*.071,1.016),(.126,.083,.045),18,-.06)
    return g

def render_preview(stem,path,position,target,energy,world):
    sc=bpy.context.scene
    sc.render.engine='BLENDER_EEVEE';sc.render.resolution_x=880;sc.render.resolution_y=540;sc.render.resolution_percentage=100
    sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False;sc.view_settings.view_transform='Standard'
    sc.world=bpy.data.worlds.new('Preview '+stem);sc.world.use_nodes=True
    sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(*world,1)
    sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.85
    camD=bpy.data.cameras.new('Camera '+stem);camD.lens=26;cam=bpy.data.objects.new(camD.name,camD);sc.collection.objects.link(cam);cam.location=position
    cam.rotation_euler=(vec(target)-cam.location).to_track_quat('-Z','Y').to_euler();sc.camera=cam
    temps=[cam]
    def light(where,aim,power,color,size):
        dat=bpy.data.lights.new('Preview lamp','AREA');dat.energy=power;dat.color=color;dat.shape='DISK';dat.size=size
        ob=bpy.data.objects.new(dat.name,dat);sc.collection.objects.link(ob);ob.location=where;ob.rotation_euler=(vec(aim)-ob.location).to_track_quat('-Z','Y').to_euler();temps.append(ob)
    for arg in energy:light(*arg)
    sc.render.filepath=str(path);bpy.ops.render.render(write_still=True)
    for o in temps:bpy.data.objects.remove(o,do_unlink=True)

def build():
    C.reset_scene();root=C.empty('House',(0,0,0),size=.5);H.patch_export()
    mat=bpy.data.materials.new('Gen_PaintedCottage');mat.use_nodes=True
    bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.94
    tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(atlas));tex.image.pack();tex.image.filepath='//../../Assets/_Game/Art/Textures/PaintedCottage.png'
    tex.interpolation='Linear';mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
    glow=mat.node_tree.nodes.new('ShaderNodeTexImage'); glow.image=bpy.data.images.load(str(atlas.with_name('PaintedCottageGlow.png')));glow.image.pack();glow.image.filepath='//../../Assets/_Game/Art/Textures/PaintedCottageGlow.png'
    mat.node_tree.links.new(glow.outputs['Color'],bs.inputs['Emission Color']);bs.inputs['Emission Strength'].default_value=.65
    g=shell();g.clean_coplanar();sh=g.obj('Shell',mat,root);dg=door();dg.clean_coplanar();dh=dg.obj('Door',mat,root,(-.525,0,0))
    for n,(loc,yaw) in H.SPOTS.items():
        e=C.empty(n,loc,parent=root,size=.25);e.empty_display_type='ARROWS';e.rotation_euler=(0,0,math.radians(yaw))
    e=C.empty('SideCamSpot',H.SIDECAM_LOC,parent=root,size=.25);e.rotation_euler=(H.SIDECAM_TARGET-H.SIDECAM_LOC).to_track_quat('-Y','Z').to_euler()
    bpy.context.view_layer.update()
    # No editor scene construction here. Verify stable hinge + clear walkable passage, and walls.
    bvh=BVHTree.FromPolygons(g.v,g.f,all_triangles=True)
    for x in [-.35,0,.35]:
        for z in [.15,.80,1.55,1.80]:
            p,_,_,_=bvh.ray_cast(vec((x,-1,z)),vec((0,1,0)),2.2)
            assert p is None,('blocked passage',x,z,p)
    assert bvh.ray_cast(vec((1.69,-1,1.20)),vec((0,1,0)),2.0)[0] is not None
    for x,y in [(0,.30),(.6,2.2),(-.8,.8)]:
        hit=bvh.ray_cast(vec((x,y,.30)),vec((0,0,-1)),1)[0]; assert hit and 0<hit.z<.04
    # From the interior the ceiling, not any decorative roof, is first hit.
    for x in [-1.1,-.97,-.82,-.62,.62,.82,.97,1.1]:
        for y in [.18,.55,1.1,1.4]:
            hit,_,_,_=bvh.ray_cast(vec((x,y,2.15)),vec((0,0,1)),1)
            assert hit and abs(hit.z-2.5)<.01,('porch intrusion',x,y,hit)
    assert len(sh.data.materials)==len(dh.data.materials)==1
    for ob in [sh,dh]:
        assert ob.data.uv_layers.active
        assert all(len(p.vertices)==3 for p in ob.data.polygons)
    bpy.context.preferences.filepaths.save_version=0
    # Texture mode shows the editable painted material even without rendered viewport.
    for scr in bpy.data.screens:
        for area in scr.areas:
            if area.type=='VIEW_3D':area.spaces.active.shading.color_type='TEXTURE'
    bpy.ops.wm.save_as_mainfile(filepath=str(dest('House.blend','art')),relative_remap=False)
    C.FBX_DIR=str(dest('House.fbx','mdl').parent);C.export_fbx(root)
    print('SHELL AND DOOR TRIANGLES',len(g.f),len(dg.f))
    with open(dest('House.txt','stat'),'w',encoding='utf-8') as f:
        f.write('Painted stage cottage. Shell: %d tris; Door: %d tris. One common material, two meshes.\n'%(len(g.f),len(dg.f)))
        for a in H.SPOTS:f.write('%s: %s\n'%(a,H.SPOTS[a][0]))
    # Draw the actual FBX geometry with the same painted atlas used in Unity.
    render_preview('Front',dest('House_ThreeQuarter.png','pic'),(-5.65,-6.46,3.18),(0,1.03,1.64),[
       ((-3.6,-4.2,5.3),(0,1,1.4),760,(1,.90,.77),5.5),
       ((4,-1,5.6),(0,1,1.5),480,(.82,.86,1),5.2)],
       (.32,.38,.38))
    # Bedroom preview dresses the existing, separate Bed/Mirror at their exact
    # scene anchors. These previews are not exported or added to the source .blend.
    C.FBX_DIR=str(LEGACY.parent.parent/'Assets/_Game/Art/Models')
    for model,spot in [('Bed','BedSpot'),('Mirror','MirrorSpot')]:
        H.import_at(model,bpy.data.objects[spot].matrix_world.copy())
    dh.rotation_euler.z=math.radians(-100)
    render_preview('Room',dest('House_Dressed_Overview.png','pic'),(1.20,.39,1.60),(-.51,2.82,1.08),[
       ((0,1.32,2.31),(-.25,2.6,.70),64,(1,.88,.72),1.1),
       ((1.7,.23,1.70),(-.8,2,1.22),31,(.73,.84,1),1.1)],
       (.22,.23,.22))
if __name__=='__main__':build()

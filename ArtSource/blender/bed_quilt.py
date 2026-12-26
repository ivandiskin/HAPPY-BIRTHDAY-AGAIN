"""Night-sky quilt: a single cut-and-sewn surface in developed cloth coordinates.
The applique and flat stitching divide existing faces (no overlay, depth fighting,
extra renderer, texture dependency or cloth simulation). Blender X = across bed.
"""
import math
from mathutils import Vector, geometry
import common as C

BASE, ROSE, BUTTER, TEAL, PLUM, CREAM = (
    "M_QuiltBase", "M_QuiltPink", "M_QuiltYellow", "M_QuiltMint",
    "M_QuiltLilac", "M_Cream")
PI = math.pi
W = .704


def quilt():
    verts, edges, contours = [], [], []

    def vert(p):
        verts.append(Vector(p))
        return len(verts) - 1

    def chain(points, closed=False):
        ids = [vert(p) for p in points]
        edges.extend(zip(ids[:-1], ids[1:]))
        if closed:
            edges.append((ids[-1], ids[0]))

    def region(points, mat):
        chain(points, True)
        contours.append((points, mat, (min(p[0] for p in points), max(p[0] for p in points),
                                      min(p[1] for p in points), max(p[1] for p in points))))

    def sparkle(cx, cy, rx, ry, turn, mat):
        pts = []
        for k in range(8):
            a = PI * k / 4
            x, y = math.cos(a) * rx, math.sin(a) * ry
            if k % 2: x, y = x * .33, y * .33
            pts.append((cx + x * math.cos(turn) - y * math.sin(turn),
                        cy + x * math.sin(turn) + y * math.cos(turn)))
        region(pts, mat)

    # Grid edges lock the broad folds to the mattress even across the inlay.
    across = [-W, -.64, -.57, -.512, -.478, -.44, -.403, -.35,
              -.27, -.16, -.054, .066, .175, .275, .35, .403,
              .44, .478, .512, .57, .64, W]
    along = [0, .045, .09, .14, .205, .27, .34, .41, .48, .6, .68,
             .76, .82, .875, .92, .97, 1.0]
    for x in across:
        chain([(x, 0), (x, 1)])
    for y in along:
        chain([(-W, y), (W, y)])

    def band(center, width, mat, slope=0, wav=.003, phase=.0):
        xs = [-W + 2 * W * k / 16 for k in range(17)]
        pts = [(x, center + slope*x + wav*math.sin(7*x + phase)) for x in xs]
        region([(x, y-width*.5) for x,y in pts] + [(x, y+width*.5) for x,y in reversed(pts)], mat)

    # Blankets in this room should read like something one person sewed.
    # A washed teal folded cuff, a narrow berry welt, and a striped foot.
    band(.932, .122, TEAL, -.004, .003, .7)
    band(.866, .010, BUTTER, -.004, .003, .7)
    band(.855, .008, PLUM, -.004, .003, .7)
    band(.074, .080, ROSE, .003, .005)
    band(.119, .013, BUTTER, .003, .005)
    band(.029, .009, PLUM, .003, .005)
    # Curved sleeping moon cut from one piece, slightly askew.
    outer = []
    for k in range(25):
        a = math.radians(60 + 234 * k / 24)
        outer.append((.156*math.cos(a), .126*math.sin(a)))
    # Same exact tips, a softer elliptical scoop between them.
    p, q = outer[-1], outer[0]
    inner = []
    for k in range(1, 18):
        t = k/18
        inner.append(((1-t)**2*p[0] + 2*(1-t)*t*(-.17) + t*t*q[0],
                      (1-t)**2*p[1] + 2*(1-t)*t*(.012) + t*t*q[1]))
    a = -.38
    def moonpt(p):
        x,y = p
        return (-.078+x*math.cos(a)-y*math.sin(a), .525+x*math.sin(a)+y*math.cos(a))
    region([moonpt(p) for p in outer+inner], BUTTER)
    # Implied constellation rather than a wallpaper repeat.
    for sx,sy,rx,ry,angle,mat in [
        (.115,.59,.036,.047,-.18,CREAM), (.216,.683,.021,.030,.15,BUTTER),
        (.07,.36,.020,.026,-.15,ROSE), (-.242,.68,.023,.032,-.2,CREAM),
        (-.178,.30,.014,.020,.15,BUTTER), (.288,.464,.012,.018,-.22,BUTTER),
        (.30,.27,.024,.034,.20,ROSE), (-.31,.446,.011,.015,0,ROSE)]:
        sparkle(sx,sy,rx,ry,angle,mat)

    # Sparse running stitch at the turned cuff, concentrated on one seam.
    for k in range(22):
        x = -.66 + k * .062
        y = .895 - .004*x + .003*math.sin(7*x+.7) + .0015*math.sin(k*2)
        length = .026 + .003*math.sin(k)
        region([(x-length*.5,y), (x-length*.5+.003,y-.0025), (x+length*.5,y+.001),
                (x+length*.5-.003,y+.0035)], CREAM)
    # Grain of the hand: seam only, no floating trim. A tiny border frames both dropped sides.
    for sign in (-1,1):
        xl,xr=sorted((sign*.672,sign*.684))
        region([(xl,0),(xr,0),(xr,1),(xl,1)],ROSE)

    vs, _, fs, _, _, _ = geometry.delaunay_2d_cdt(verts, edges, [], 0, 1e-6)
    def inside(poly, x, y):
        state=False; prev=poly[-1]
        for curr in poly:
            if (curr[1]>y)!=(prev[1]>y) and x < (prev[0]-curr[0])*(y-curr[1])/(prev[1]-curr[1])+curr[0]:
                state=not state
            prev=curr
        return state
    def surface(u,v):
        t,sign=abs(u),(-1 if u<0 else 1)
        cos,sin,exp=math.cos,math.sin,math.exp
        if t <= .35:
            x=t; height=.496+.018*(1-(t/.35)**2)
        elif t < .512:
            # angle turns from a mattress top to the vertical fall of the quilt.
            a=(t-.35)/.162*PI/2
            x=.35+.144*sin(a)
            height=.496-.091*(1-cos(a))
        else:
            d=t-.512
            x=.494 + .038*d
            height=.405 - d*.77
        drop=max(0,min(1,(t-.35)/(.704-.35)))
        hem=cos(v*PI*4.55 - .62+sign*.4)
        x+=drop*(.009+.022*hem+.009*cos(PI*v*7.2+sign))
        # Broad folds with slight diagonal runout, not a repeating sine corrugation.
        fold1=.26+.076*u+.024*sin(6*u)
        fold2=.695-.12*u+.02*sin(5*u+.2)
        crown=(.024*exp(-((v-fold1)/.047)**2)-.009*exp(-((v-fold1-.043)/.04)**2)
               +.021*exp(-((v-fold2)/.065)**2)-.006*exp(-((v-fold2-.055)/.046)**2))
        height += crown*(1-drop*.55) + drop*(.014*hem+.006*sin(v*PI*7+sign))
        height += .008*exp(-((v-.875)/.063)**2)
        # The fabric lies on the mattress at the turned head edge instead of
        # leaving an air gap at the neckline when seen from the pillow.
        end=min(1,max(0,(v-.936)/.064))
        end=end*end*(3-2*end)
        height-=max(0,height-.458)*end
        y = -.883 + 1.26*v + .016*sin(6*u-1.1)*(.2+.8*v) + .007*drop*hem
        return Vector((sign*x,y,height))
    g=C.Geo()
    g.verts=[surface(p.x,p.y) for p in vs]
    for f in fs:
        x=sum(vs[i].x for i in f)/len(f); y=sum(vs[i].y for i in f)/len(f)
        mat=BASE
        for poly,col,(l,r,b,t) in contours:
            if l<=x<=r and b<=y<=t and inside(poly,x,y): mat=col
        g.faces.append(tuple(f));g.mats.append(mat)
    # Binding returns under the surface: eliminates the paper-thin silhouette at head/foot.
    boundary=sorted([i for i,p in enumerate(vs) if abs(float(p.y))<1e-5],key=lambda i:vs[i].x)
    boundary+=sorted([i for i,p in enumerate(vs) if abs(float(p.x)-W)<1e-5 and p.y>1e-5],key=lambda i:vs[i].y)
    boundary+=sorted([i for i,p in enumerate(vs) if abs(float(p.y)-1)<1e-5 and p.x<W-1e-5],key=lambda i:-vs[i].x)
    boundary+=sorted([i for i,p in enumerate(vs) if abs(float(p.x)+W)<1e-5 and 1e-5<p.y<1-1e-5],key=lambda i:-vs[i].y)
    under=[]
    for i in boundary:
        loc=g.verts[i]; under.append(len(g.verts))
        g.verts.append(Vector((loc.x*.984,loc.y*.993,loc.z-.012)))
    for k,i in enumerate(boundary):
        n=(k+1)%len(boundary)
        g.faces.append((boundary[n],i,under[k],under[n]));g.mats.append(PLUM)
    return g


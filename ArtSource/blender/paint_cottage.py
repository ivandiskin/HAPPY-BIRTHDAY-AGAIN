"""Paint the 4x4 colour atlas for the stage cottage. Run with Pillow + NumPy.
No downloaded assets. Every patch, textile motif, and drawing is generated here."""
from pathlib import Path
import math,random,sys
from PIL import Image,ImageDraw,ImageFilter
import numpy as np
N=248;G=4; U=N/248
rng=random.Random(1625)
Y,X=np.mgrid[0:N,0:N]
def rgb(s): return tuple(bytes.fromhex(s))
def tone(c,v): return tuple(max(0,min(255,round(k+v))) for k in c)
def base(s): return Image.new('RGB',(N,N),rgb(s))
def paint(s,amp=2.4):
    im=base(s); d=ImageDraw.Draw(im); c=rgb(s)
    for _ in range(220):
        x,y=rng.randrange(-22,N),rng.randrange(N); L=rng.randrange(8,38)
        d.line((x,y,x+L,y+rng.choice([-1,0,0,1])),fill=tone(c,rng.uniform(-amp,amp)),width=rng.randrange(1,4))
    return im
def rect(d,xy,c,**kw): d.rectangle(xy,fill=rgb(c),**kw)
def ln(d,pts,c,w=1): d.line(pts,fill=rgb(c) if isinstance(c,str) else c,width=w,joint='curve')
def poly(d,pts,c): d.polygon(pts,fill=rgb(c) if isinstance(c,str) else c)
def star(d,x,y,r,c):
    pts=[(x+math.cos(i*math.pi/4)*r*(.33 if i%2 else 1),y+math.sin(i*math.pi/4)*r*(.33 if i%2 else 1)) for i in range(8)]
    poly(d,pts,c)
def brick():
    im=paint('968b73');d=ImageDraw.Draw(im); pal=['b8b69a','c4bea2','b8b7a0','c9c4a7','c2b99a','b4b39d','c4c1a6']
    # Thin dry-brushed mortar; stagger lines without regular checkerboard gaps.
    for row in range(14):
        y=row*19-5
        x=-22 if row%2 else -3
        while x<N:
            w=rng.randint(32,46); k=rng.choice(pal); co=rgb(k)
            pts=[(x+1,y+2),(x+w-3,y+1+rng.randint(0,1)),(x+w-1,y+12),(x+w-2,y+17),(x+2,y+17+rng.randrange(2)),(x+1,y+10)]
            poly(d,pts,k);ln(d,[(x+3,y+3),(x+w-5,y+3)],tone(co,11));ln(d,[(x+4,y+16),(x+w-4,y+16)],tone(co,-13))
            for _ in range(7):
                xx=x+rng.randint(3,max(4,w-13)); yy=y+rng.randint(5,14)
                ln(d,[(xx,yy),(min(x+w-3,xx+rng.randint(3,12)),yy-1)],tone(co,rng.choice([-5,-3,4,6])),1)
            x+=w
    return im
def roof():
    im=paint('702f38'); d=ImageDraw.Draw(im)
    for j in range(8):
        y=-2+j*34;x=-22 if j%2 else -4
        while x<N:
            w=rng.randint(39,51);o=rng.randrange(2);c=rgb(rng.choice(['b4494a','ad4346','b75250','b4484b','ab4147','ba5252']))
            poly(d,[(x,y),(x+w-1,y+1),(x+w-1,y+27),(x+w-5,y+30+o),(x+3,y+31+o),(x,y+27)],c)
            ln(d,[(x+3,y+28),(x+9,y+30),(x+w-6,y+29)],tone(c,14),2)
            ln(d,[(x+4,y+4),(x+w-4,y+3)],tone(c,-8),2)
            for i in range(5):
                xx=x+rng.randint(4,max(5,w-11)); yy=y+rng.randint(6,22)
                ln(d,[(xx,yy),(xx-2,yy+5),(xx-3,yy+7)],tone(c,rng.choice([-6,5])))
            x+=w
    return im
def timber(col='865937'):
    im=paint(col,5);d=ImageDraw.Draw(im);co=rgb(col)
    for i in range(38):
        y=rng.uniform(-3,N); p=rng.uniform(0,6);x0=rng.randint(-30,68);x1=rng.randint(110,N+20)
        pts=[(x,y+1.6*math.sin(x/42+p)+.8*math.sin(x/14+p)) for x in range(x0,x1,5)]
        ln(d,pts,tone(co,rng.uniform(-12,12)),rng.choice([1,1,2]))
    return im
def door():
    im=timber('79513e').rotate(90);d=ImageDraw.Draw(im)
    for x in (49,99,149,199):
        ln(d,[(x+1,-1),(x-1,70),(x,164),(x+1,250)],'493b32',3);ln(d,[(x+3,0),(x+2,110),(x+4,240)],'946c4b')
    for x in (87,123,159): # three little dark leaded lights, not a face
        d.rounded_rectangle((x-8,43,x+8,86),radius=7,fill=rgb('4e3e37'));d.rounded_rectangle((x-5,47,x+5,83),radius=5,fill=rgb('635c53'))
        ln(d,[(x-2,52),(x-2,67)],'857c67')
    return im
def paper():
    im=paint('eedbc4',3);d=ImageDraw.Draw(im)
    for row in range(7):
        for col in range(11):
            x=(col*25+row%2*12)-3;y=row*38+12; star(d,x,y,3,'ddbb9c');ln(d,[(x-2,y+6),(x,y+7),(x+2,y+6)],'e3c9ae')
    return im
def floor():
    im=base('8a6046');d=ImageDraw.Draw(im)
    for j in range(11):
        y=j*24;x=-(j*34%68+19)
        while x<N:
            w=rng.randint(66,110); c=rgb(rng.choice(['ae8463','a77e60','b58b67','b18b6a','a88165']))
            d.rectangle((x+1,y+1,x+w-1,y+22),fill=c)
            ln(d,[(x+3,y+2),(x+w-5,y+2)],tone(c,9));ln(d,[(x+2,y+21),(x+w-3,y+21)],tone(c,-8))
            for _ in range(6):
                xx=x+rng.randrange(4,25);yy=y+rng.randint(4,19)
                ln(d,[(xx,yy),(xx+w//3,yy-1),(min(x+w-6,xx+w//2),yy)],tone(c,rng.randrange(-10,10)))
            x+=w
    return im
def window():
    im=base('d6a466');d=ImageDraw.Draw(im)
    for y in range(N):
        t=y/N
        c=tuple(int(a*(1-t)+b*t) for a,b in zip((218,159,91),(245,206,137)))
        d.line((0,y,N,y),fill=c)
    for flip in (False,True):
        def fp(p):return [(N-x if flip else x,y) for x,y in p]
        poly(d,fp([(0,0),(90,0),(77,42),(53,93),(32,142),(52,248),(0,248)]),'b77a70')
        for k in range(3):
            ln(d,fp([(18+k*21,0),(16+k*13,55),(15+k*6,122),(12+k*3,143),(19+k*9,245)]),'d39786',4)
        ln(d,fp([(2,139),(17,144),(32,143)]),'dac6a0',7)
    return im
def rug():
    im=paint('ac6d69');d=ImageDraw.Draw(im)
    for j,c,w in [(5,'cf9f82',3),(13,'dabb97',7),(22,'7a6762',3),(28,'dbab89',2)]:
        d.rounded_rectangle((j,j,N-j,N-j),radius=4,outline=rgb(c),width=w)
    for x in (40,82,124,166,208):
        for y in (44,99,154,209):
            poly(d,[(x,y-8),(x+8,y),(x,y+8),(x-8,y)],'bc8575')
    star(d,124,123,30,'dec096');star(d,124,123,15,'99806c');return im
def cabinet():
    im=timber('71918b').rotate(90);d=ImageDraw.Draw(im)
    for x0,x1 in ((7,120),(128,241)):
        for y0,y1 in ((8,130),(141,239)):
            d.rectangle((x0,y0,x1,y1),outline=rgb('536e67'),width=3)
            ln(d,[(x0+4,y1-3),(x1-3,y1-3),(x1-3,y0+3)],'91a799',3)
    ln(d,[(124,0),(123,110),(124,248)],'465952',2)
    for x in (108,140):d.ellipse((x-4,122,x+4,130),fill=rgb('d8b778'))
    return im
def crayon(which):
    im=paint('f0dfbd',4);d=ImageDraw.Draw(im)
    if which==0:
        star(d,180,60,20,'dba948');star(d,57,62,7,'c18762')
        ln(d,[(15,202),(60,186),(98,188),(145,183),(233,201)],'88a277',4)
        # A paper donkey drawn in thick wax crayon
        poly(d,[(57,105),(143,116),(157,83),(174,73),(187,91),(192,106),(180,118),(171,116),(158,148),(148,165),(149,186),(137,190),(133,161),(107,155),(80,159),(69,180),(58,182),(61,154),(48,138)],'bd7277')
        for k,c in enumerate(['d69b5f','d2b66a','82a188','759aaa']):
            ln(d,[(60,124+k*6),(83,128+k*6),(108,128+k*6),(138,135+k*6),(151,130+k*6)],c,4)
        ln(d,[(176,86),(165,65),(166,81)],'926878',4);ln(d,[(57,114),(43,102),(40,117)],'b77b63',4)
        d.ellipse((179,93,184,99),fill=rgb('5e5145'))
    else:
        d.ellipse((146,43,193,90),fill=rgb('dfa85e'));ln(d,[(14,192),(55,171),(89,179),(141,161),(227,186)],'879d81',5)
        poly(d,[(59,110),(100,80),(145,112),(143,168),(64,167)],'d2ad80')
        ln(d,[(52,114),(98,72),(151,113)],'b86f66',7);rect(d,(93,128,111,168),'9f7567');rect(d,(70,120,82,135),'809a9d')
        for k in range(6):ln(d,[(163+k*8,118+k%3),(167+k*8,112+k%3),(174+k*8,115)],'9aaea5',2)
    return im
colors=['433e3c','e8d5a8','d8aa62','77928b','a05b57','c78572','92728d','ab875f','f4c775','a5b7a4','c1a587','695146','b07a51','e3bb95','8696a9','db9879']
def solids():
    im=base('dddddd');d=ImageDraw.Draw(im)
    for i,c in enumerate(colors):
        x=(i%4)*62;y=(i//4)*62;rect(d,(x,y,x+61,y+61),c)
    return im
def make(path):
    arts=[brick(),roof(),timber(),door(),paper(),floor(),window(),rug(),timber('4c443c'),timber('bba584'),timber('b47570'),cabinet(),crayon(0),crayon(1),timber('738b80'),solids()]
    atlas=Image.new('RGB',(1024,1024))
    for n,a in enumerate(arts):
        # Extrude the tile border into four pixels of seam padding.
        b=np.pad(np.asarray(a),((4,4),(4,4),(0,0)),mode='edge')
        atlas.paste(Image.fromarray(b),(n%4*256,n//4*256))
    atlas.save(path,optimize=True)
    glow=Image.new('RGB',(1024,1024))
    for tile in (6,15):
        x=tile%4*256;y=tile//4*256
        if tile==6:glow.paste(atlas.crop((x,y,x+256,y+256)),(x,y))
        else:
            # Lantern gold, not the brass hardware or warm walls.
            z=(x+4,y+128,x+66,y+190);glow.paste(atlas.crop(z),z[:2])
    glow.save(Path(path).with_name('PaintedCottageGlow.png'),optimize=True)
if __name__=='__main__':
    make(Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).resolve().parents[2]/'Assets/_Game/Art/Textures/PaintedCottage.png')

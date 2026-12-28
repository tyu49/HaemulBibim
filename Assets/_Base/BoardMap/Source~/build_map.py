import bpy,bmesh,math,random,sys
from mathutils import Vector
ROOT=sys.argv[sys.argv.index('--')+1]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
random.seed(7)
BI=ROOT+'/Assets/_Member/Latte_Lover/BoardIsland/'
def mat(n,p):
    m=bpy.data.materials.new(n); m.use_nodes=True
    b=next(x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value=.87
    t=m.node_tree.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(p); m.node_tree.links.new(t.outputs[0],b.inputs['Base Color']); return m
TOWN=mat('BoardTown_Palette',BI+'BoardTownKit/BoardTown_Palette.png'); ISL=mat('BoardIsland_Palette',BI+'BoardIsland_Palette.png')
def T(c,r): return (0,((c+.5)/8,(r+.5)/8))
def I(c,r): return (1,((c+.5)/4,(r+.5)/4))
CREAM=T(1,0);STONE=T(6,0);WALK=T(4,0);KERB=T(5,0);ASPH=T(7,0);DARK=T(2,1);WHITE=T(2,7);WOOD=T(5,4);TEAL=T(5,2);CORAL=T(3,6);GOLD=T(4,6);WATER=T(4,1);WATER2=T(6,1);LEAF=T(5,6);LEAF2=T(3,5);GREY=T(6,6);TAN=T(2,0)
GR=[I(0,0),I(1,0)];GEDGE=I(3,0);ROCKS=[I(0,2),I(1,2),I(2,2),I(3,2),I(0,3),I(3,3)]
class M:
    def __init__(s,n): s.n=n;s.v=[];s.f=[]
    def face(s,pts,c):
        b=len(s.v); s.v+=pts; s.f.append((list(range(b,b+len(pts))),c))
    def solid(s,vs,fs):
        b=len(s.v); s.v+=vs
        for idx,c in fs: s.f.append(([b+i for i in idx],c))
    def box(s,cx,cy,cz,sx,sy,sz,c,top=None,taper=0):
        x,y,z=sx/2,sy/2,sz/2; t=1-taper
        vs=[(cx+a*x*(t if b>0 else 1),cy+b*y,cz+d*z*(t if b>0 else 1)) for b in(-1,1) for a,d in((-1,-1),(1,-1),(1,1),(-1,1))]
        s.solid(vs,[((0,1,2,3),c),((4,5,6,7),top or c)]+[((i,(i+1)%4,4+(i+1)%4,4+i),c) for i in range(4)])
    def cyl(s,cx,y0,y1,cz,r0,r1,n,c,top=None):
        vs=[(cx+r*math.cos(2*math.pi*(i+.5)/n),y,cz+r*math.sin(2*math.pi*(i+.5)/n)) for r,y in((r0,y0),(r1,y1)) for i in range(n)]
        s.solid(vs,[(tuple(range(n)),c),(tuple(range(n,2*n)),top or c)]+[((i,(i+1)%n,n+(i+1)%n,n+i),c) for i in range(n)])
    def prism(s,prof,x0,x1,c,topc=None,topi=()):   # prof: (z,y) polygon, extruded along x
        n=len(prof); vs=[(x,y,z) for x in(x0,x1) for z,y in prof]
        s.solid(vs,[(tuple(range(n)),c),(tuple(range(n,2*n)),c)]+[((i,(i+1)%n,n+(i+1)%n,n+i),topc if i in topi else c) for i in range(n)])
    def flat(s,poly,y0,y1,c,top=None):  # poly: (x,z), extruded along y
        n=len(poly); vs=[(x,y,z) for y in(y0,y1) for x,z in poly]
        s.solid(vs,[(tuple(range(n)),c),(tuple(range(n,2*n)),top or c)]+[((i,(i+1)%n,n+(i+1)%n,n+i),c) for i in range(n)])
    def ico(s,cx,cy,cz,rx,ry,rz,c,j=0,sub=1):
        bm=bmesh.new(); bmesh.ops.create_icosphere(bm,subdivisions=sub,radius=1); bm.verts.ensure_lookup_table()
        vs=[]
        for v in bm.verts:
            k=1+random.uniform(-j,j); vs.append((cx+v.co.x*rx*k,cy+v.co.z*ry*k,cz+v.co.y*rz*k))
        s.solid(vs,[(tuple(v.index for v in f.verts),c if not isinstance(c,list) else random.choice(c)) for f in bm.faces]); bm.free()
    def make(s):
        me=bpy.data.meshes.new(s.n); me.from_pydata([(-x,-z,y) for x,y,z in s.v],[],[f for f,_ in s.f]); me.materials.append(TOWN); 
        used=any(c[0]==1 for _,c in s.f)
        if used: me.materials.append(ISL)
        uv=me.uv_layers.new(name='UVMap')
        for p,(_,c) in zip(me.polygons,s.f):
            p.material_index=c[0]; p.use_smooth=False
            for l in p.loop_indices: uv.data[l].uv=c[1]
        bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4]); bm.to_mesh(me); bm.free()
        o=bpy.data.objects.new(s.n,me); sc.collection.objects.link(o); return o
# ===== 맵 생성기: 경로 → 지형 → 길 → 건물 → layout.tsv =====
import numpy as np, os
OUT=ROOT+'/Assets/_Base/BoardMap/Models/V2/'; 
G=2.6; WY=1.85; GLASS=[T(4,1),T(5,1),T(6,1),T(7,1)]; SNOW=T(2,7); MINT=T(6,5)
random.seed(21); rows=[]; objs=[]
# 건물 간판은 글자 대신 그림으로 표시한다. (x,y) 다각형을 앞(front=1) 또는 뒤(-1)로 돌출
def plate(m,poly,x,y,z,c,front=1,k=1,ext=.07):
    n=len(poly); vs=[(x+front*a*k,y+b*k,z+front*d) for d in(-.02,ext) for a,b in poly]
    m.solid(vs,[(tuple(range(n)),c),(tuple(range(n,2*n)),c)]+[((i,(i+1)%n,n+(i+1)%n,n+i),c) for i in range(n)])
def disc(r,n=14,cx=0,cy=0): return [(cx+r*math.cos(2*math.pi*i/n),cy+r*math.sin(2*math.pi*i/n)) for i in range(n)]
def rect(cx,cy,w,h): return [(cx-w/2,cy-h/2),(cx+w/2,cy-h/2),(cx+w/2,cy+h/2),(cx-w/2,cy+h/2)]
def arc(m,r0,r1,a0,a1,n,cx,cy,*a,**k):
    for i in range(n):
        p,q=[math.radians(a0+(a1-a0)*(i+e)/n) for e in(0,1)]
        plate(m,[(cx+r*math.cos(t),cy+r*math.sin(t)) for r,t in((r0,p),(r1,p),(r1,q),(r0,q))],*a,**k)
def icon(m,kind,x,y,z,front=1,k=1):
    P=lambda poly,c,ext=.07: plate(m,poly,x,y,z,c,front,k,ext)
    if kind=='Bank': P(disc(.37),GOLD); P(disc(.28),CREAM,.09); P(rect(0,0,.13,.34),GOLD,.13)
    elif kind=='Court':
        P(rect(0,-.02,.08,.66),CREAM); P(rect(0,-.34,.44,.09),CREAM); P(rect(0,.24,.84,.08),CREAM)
        for a in(-1,1): P([(a*.36-.21,-.1),(a*.36+.21,-.1),(a*.36,.2)],GOLD)
    elif kind=='School':
        for a in(-1,1): P([(a*.02,-.28),(a*.5,-.18),(a*.5,.3),(a*.02,.2)][::a],CREAM); [P([(a*.09,q),(a*.42,q+.07),(a*.42,q+.12),(a*.09,q+.05)][::a],TEAL,.1) for q in(-.1,.04)]
    elif kind=='Subway':
        P([(-.32,-.26),(.32,-.26),(.36,.16),(.24,.34),(-.24,.34),(-.36,.16)],CREAM); P(rect(0,.1,.5,.2),DARK,.1); P([(-.3,-.36),(.3,-.36),(.24,-.27),(-.24,-.27)],GOLD)
        for a in(-1,1): P(disc(.06,8,a*.2,-.13),GOLD,.12)
    elif kind=='Race': arc(m,.2,.36,-60,240,12,0,.02,x,y,z,GOLD,front,k); [P(rect(a*.2,-.3,.2,.1),GOLD) for a in(-1,1)]
    elif kind=='Bag': P([(-.36,-.4),(.36,-.4),(.29,.16),(-.29,.16)],CREAM); arc(m,.13,.19,0,180,7,0,.16,x,y,z,CREAM,front,k)
    elif kind=='Lock': P(rect(0,-.14,.56,.42),GOLD); arc(m,.15,.24,0,180,7,0,.07,x,y,z,GOLD,front,k); P(rect(0,-.14,.09,.18),DARK,.1)
def ell(x,z): return math.sqrt((x/78)**2+(z/48)**2)
def sm(a,b,v):
    t=max(0,min(1,(v-a)/(b-a))); return t*t*(3-2*t)
# ---------- 경로 ----------
S0=(0,-28.8); C1=(16,-28.8); C2=(24,-35); N1=(53,8); N2=(34,25); M1=(20,21); N3=(-25,14)
TX=lambda c:-3.2*c; TZ=lambda c:3.2*c
nodes=[]; edges=[]; key={}
def node(x,y,z,reg,k=None):
    if k is not None and k in key: return key[k]
    nodes.append(dict(x=x,y=y,z=z,reg=reg)); 
    if k is not None: key[k]=len(nodes)-1
    return len(nodes)-1
samples=[]   # (route, x,y,z, dx,dz, style, s)
def spline(ctrl):
    P=[np.array(p,float) for p in ctrl]; P=[2*P[0]-P[1]]+P+[2*P[-1]-P[-2]]; out=[]
    for i in range(1,len(P)-2):
        a,b,c,d=P[i-1:i+3]; t0=0; t1=t0+np.linalg.norm(b-a)**.5; t2=t1+np.linalg.norm(c-b)**.5; t3=t2+np.linalg.norm(d-c)**.5
        n=max(2,int(np.linalg.norm(c-b)/.2))
        for k in range(n):
            t=t1+(t2-t1)*k/n; A1=(t1-t)/(t1-t0)*a+(t-t0)/(t1-t0)*b; A2=(t2-t)/(t2-t1)*b+(t-t1)/(t2-t1)*c; A3=(t3-t)/(t3-t2)*c+(t-t2)/(t3-t2)*d
            B1=(t2-t)/(t2-t0)*A1+(t-t0)/(t2-t0)*A2; B2=(t3-t)/(t3-t1)*A2+(t-t1)/(t3-t1)*A3; out.append((i-1,(t2-t)/(t2-t1)*B1+(t-t1)/(t2-t1)*B2))
    out.append((len(P)-4,P[-2])); return out
routes={}
def route(name,a,b,ctrl,style,reg,spans={},space=3.5):
    pts=spline([(x,z,(c[0] if c else 0)) for x,z,*c in ctrl]); L=[0]
    for i in range(1,len(pts)): L.append(L[-1]+np.linalg.norm(pts[i][1][:2]-pts[i-1][1][:2]))
    N=max(1,round(L[-1]/space)); seg=L[-1]/N; L=np.array(L); arr=np.array([p[1] for p in pts]); idx=np.array([p[0] for p in pts])
    at=lambda s:np.array([np.interp(s,L,arr[:,k]) for k in range(3)])
    ty=[at(k*seg)[2] for k in range(N+1)]
    def prof(s):
        k=min(N-1,int(s/seg)); f=s/seg-k; return ty[k]+(ty[k+1]-ty[k])*sm(.3,.7,f)
    prev=node(ctrl[0][0],G+ty[0],ctrl[0][1],reg,a)
    for k in range(1,N+1):
        p=at(k*seg); st=spans.get(int(np.interp(k*seg,L,idx)),style); n=node(p[0],G+ty[k],p[1],reg,b if k==N else None); edges.append((prev,n,name,(k-.5)*seg)); prev=n
    n=max(2,int(L[-1]/.4)); R=[]
    for i in range(n+1):
        s=L[-1]*i/n; p=at(s); d=at(min(L[-1],s+.1))-at(max(0,s-.1)); d=d[:2]/np.linalg.norm(d[:2])
        R.append((p[0],G+prof(s),p[1],d[0],d[1],spans.get(int(np.interp(s,L,idx)),style),s))
    routes[name]=R
town=[]; tcell={}
def troute(cells):
    c=list(cells[0]); 
    def nd(c):
        c=tuple(c); 
        if c not in tcell: tcell[c]=node(TX(c[0]),G+.09,TZ(c[1]),'town',('t',)+c)
        return tcell[c]
    prev=nd(c)
    for to in cells[1:]:
        while tuple(c)!=to:
            c[0]+=(to[0]>c[0])-(to[0]<c[0]); c[1]+=(to[1]>c[1])-(to[1]<c[1]); n=nd(c)
            if not any(e[0]==prev and e[1]==n for e in edges): edges.append((prev,n,'town',0))
            prev=n
node(S0[0],G+.2,S0[1],'start','S')
route('R1','S','C1',[S0+(.2,),(8,-28.8,.35),(12,-28.8,.35),C1+(0,)],'bridge','city')
route('R2','C1','C2',[C1,(19,-32.5),C2],'asphalt','city')
route('R3','C2','N1',[C2,(34,-36),(46,-30),(55,-21),(59,-10),(57.5,0),N1],'asphalt','city')
route('R5','C2','M1',[C2,(31,-30.5,1.8),(38,-25,3.6),(45.5,-21.5,4.8),(48.5,-14,5.8),(45.4,-6.6,6.9),(38,-3,7.8),(30,0,8.6),(25,7,9),(23,14,9),M1+(9,)],'sky','sky')
route('R8','C1',('t',3,-1),[C1,(13,-20),(11,-12),(8.5,-5),(4.5,-2,.35),(-4.5,-2,.35),(-9.6,-3.2,.09)],'asphalt','city',{3:'bridge',4:'bridge',5:'bridge'})
route('R4','N1','N2',[N1,(58,14),(57,22),(52,28),(42,29),N2],'dirt','nature')
route('R4b','N1','N2',[N1,(46,10.5),(38,13),(34.5,18),N2],'dirt','nature')
route('R6','M1','N3',[M1+(9,),(12,22.5,9.6),(5,21.5,9.8),(-4,22.5,9.6),(-12,26,8),(-20,28,6),(-27,27,4.4),(-32,22,2.6),(-29.5,17,1),N3],'dirt','nature',{2:'rope'})
route('R7','N2','N3',[N2,(28,19),(20,13.5),(12,11.5,-.25),(0,10.5,-.25),(-11,11.5,-.25),(-18,12.5),N3],'dirt','nature',{3:'stones',4:'stones'})
route('R9',"N3",('t',8,1),[N3,(-25.8,8),(-25.6,3.2,.09)],'dirt','nature')
route('R10','N3',('t',17,1),[N3,(-31,11.5),(-38,14),(-44,20),(-50,22.5),(-56,17),(-57,9),(-54.4,3.2,.09)],'dirt','nature')
key[('t',5,-9)]=None; del key[('t',5,-9)]
troute([(17,1),(17,-4),(13,-4),(13,-9),(5,-9)]); troute([(17,-4),(17,-7),(13,-7)]); troute([(8,1),(8,-9)]); troute([(8,-5),(10,-5),(10,-9)]); troute([(3,-1),(5,-1),(5,-5),(8,-5)])
route('R11',('t',5,-9),'S',[(-16,-28.8,.09),(-12,-28.8,.35),(-8,-28.8,.35),S0+(.2,)],'bridge','town',space=3.2)
# 순환 방향 때문에 tcell 과 key 는 같은 노드를 가리킨다
allS=[(n,)+s for n,R in routes.items() for s in R]
ground=np.array([(s[1],s[3],s[2]) for s in allS if s[6] in('asphalt','dirt')]); gst=[s[6] for s in allS if s[6] in('asphalt','dirt')]
anyp=np.array([(s[1],s[3]) for s in allS]+[(TX(a)+dx,TZ(b)+dz) for a,b in tcell for dx in(-1,0,1) for dz in(-1,0,1)])
def pdist(x,z): return float(np.min(np.hypot(anyp[:,0]-x,anyp[:,1]-z)))
# ---------- 지형 ----------
LK=lambda x,z:math.hypot(x/14,(z-8)/7.5)
def nz(x,z): return math.sin(x*.31+1.3)*math.cos(z*.27-.4)+.5*math.sin(x*.73-z*.61)+.3*math.sin(z*1.3+x*.9)
PK=[(8,36,18,12),(-9,37,13,11),(23,36,12,10),(-22,38,9,11),(-34,33,6,7),(17,6.5,3.6,4.5),(23,8.5,2.2,3.5),(-15,6,2.4,4),(40,37,5,8)]
def water(x,z):
    d=99
    if z<3: d=min(d,abs(x)-4)
    r=math.hypot(x,z+28.8); d=min(d,max(r-14,8.4-r)) if r>=8.4 else 8.4-r
    return min(d,(LK(x,z)-1)*8)
def H(x,z,paths=True):
    h=G
    if z>4 or x<-8 and z>5: h+=.35*max(0,nz(x,z))*sm(5,12,z)
    mesa=8.6*sm(16.2,18.6,z)*sm(-17,-9,x)*(1-sm(23,29,x)); h=max(h,G+mesa+(.5*nz(x*1.7,z*1.7) if mesa>8 else 0))
    for px,pz,ph,r in PK:
        d=math.hypot(x-px,z-pz)/r
        if d<1: h=max(h,G+(ph*(1-d)**1.05*(1+.12*nz(x*2,z*2))+(mesa if ph>8 and mesa>2 else 0)*(1-ph/40)))
    if abs(x-1)<2.4 and 15<z<27: h=min(h,G+mesa-1.3)
    e=1-ell(x,z); h=.4+(h-.4)*sm(0,.075,e)
    w=water(x,z)
    if w<1.2: h=min(h,.5+max(0,h-.5)*sm(-.2,1.2,w))
    if paths:
        d=np.hypot(ground[:,0]-x,ground[:,1]-z); i=int(np.argmin(d)); q=d[i]
        if q<6: h=(ground[i,2]-.14)+(h-(ground[i,2]-.14))*sm(2.7,6 if abs(h-ground[i,2])>1.5 else 4.2,q)
        if x<-9 and z<4 and tcell:
            a=min(max(abs(TX(c[0])-x),abs(TZ(c[1])-z)) for c in tcell); 
            if a<2.6: h=G-.03
    return h
st=1.55; NX,NZ=int(80/st),int(50/st); vid={}; m=M('Terrain_Board'); V=[]
for i in range(-NX,NX+1):
    for j in range(-NZ,NZ+1):
        x,z=i*st,j*st; jx,jz=random.uniform(-.38,.38)*st,random.uniform(-.38,.38)*st; x+=jx; z+=jz; e=ell(x,z)
        if e>1.03: continue
        if e>.985: x*=1/e; z*=1/e
        vid[i,j]=len(V); V.append((x,H(x,z),z))
F=[]
for i,j in list(vid):
    q=[vid.get(k) for k in((i,j),(i+1,j),(i+1,j+1),(i,j+1))]
    if None in q:
        r=[k for k in q if k is not None]; tr=[r] if len(r)==3 else []
    else: tr=[(q[0],q[1],q[2]),(q[0],q[2],q[3])] if (i+j)%2 else [(q[0],q[1],q[3]),(q[1],q[2],q[3])]
    F+=tr
def tcol(f):
    p=[Vector(V[k]) for k in f]; c=(p[0]+p[1]+p[2])/3; n=(p[1]-p[0]).cross(p[2]-p[0]).normalized(); up=abs(n.y); x,y,z=c
    if y<WY-.05 and (water(x,z)<1.4): return T(4,0) if y<1.2 else TAN
    if water(x,z)<1.3 and up<.85: return STONE if z<0 else random.choice(ROCKS[:3])
    if ell(x,z)>.9: return GR[0] if random.random()<.7 else GR[1]
    if y>G+14.5+random.uniform(-.8,.8): return SNOW
    if up<.72: return random.choice(ROCKS if y<G+9 else ROCKS[2:]+[T(6,0),GREY])
    if y>G+13+random.uniform(-1,1): return SNOW
    if y>G+10.4 : return random.choice([GREY,T(5,7),T(6,0)])
    if x>8 and z<9.5-abs(x-30)*.03 and ell(x,z)<.93: return random.choice([KERB,WALK,KERB,T(0,0)])
    if x<-8 and z<5: return random.choice([I(1,0),I(2,0)])
    return random.choice([I(0,0),I(3,0),I(1,1),T(3,5)]) if z>5 else GR[0]
m.f=[(list(f),tcol(f)) for f in F]; tm,tV,tF=m,V,F   # 색은 누르기 전 모양으로 정한다. 높이는 길을 정리한 뒤 넣는다
def finish_open(m):   # 열린 지형 메시: 법선을 위로 통일
    o=m.make(); me=o.data; bm=bmesh.new(); bm.from_mesh(me)
    for f in bm.faces:
        if f.normal.z<0: f.normal_flip()
    bm.to_mesh(me); bm.free(); return o
# ---------- 길 메시 ----------
def strip(m,R,o0,o1,y0,y1,c,top=None):
    vs=[]; fs=[]
    for x,y,z,dx,dz,*_ in R:
        px,pz=dz,-dx
        for o,h in((o0,y0),(o1,y0),(o1,y1),(o0,y1)): vs.append((x+px*o,y+h,z+pz*o))
    n=len(R)
    for i in range(n-1):
        for k in range(4): fs.append(((4*i+k,4*i+(k+1)%4,4*i+4+(k+1)%4,4*i+4+k),(top or c) if k==2 else c))
    fs+=[((0,1,2,3),c),((4*n-4,4*n-3,4*n-2,4*n-1),c)]; m.solid(vs,fs)
def obox(m,x,y,z,dx,dz,w,h,l,c):
    vs=[]
    for b in(-1,1):
        for a,d in((-1,-1),(1,-1),(1,1),(-1,1)): vs.append((x+dz*a*w/2+dx*d*l/2,y+b*h/2,z-dx*a*w/2+dz*d*l/2))
    m.solid(vs,[((0,1,2,3),c),((4,5,6,7),c)]+[((i,(i+1)%4,4+(i+1)%4,4+i),c) for i in range(4)])
ROAD_STYLE={'asphalt':(3,1.3,.3,.09,ASPH,CREAM),'bridge':(2,1.4,.3,.35,KERB,CREAM),'dirt':(1,1.3,0,0,T(2,0),None),'stones':(1,1.3,0,0,T(2,0),None),'rope':(1,1.3,0,0,WOOD,None),'sky':(0,1.4,.25,.14,T(6,1),TEAL)}
exec(open(ROOT+'/Assets/_Base/BoardMap/Source~/road_lib.py',encoding='utf-8').read())
PLAZA=(S0[0],S0[1],8.2); SINK=lambda n,x,z:n in('R9','R10') and z<4.72; road_setup(); tm.v=press(tV,tF); objs.append(finish_open(tm))
pm={k:M('Path_'+k) for k in('City','Sky','Nature','Bridge')}
def every(R,d):
    last=-1e9; 
    for r in R:
        if r[6]-last>=d: last=r[6]; yield r
for n in routes:
    R=drawing(n); i=0
    while i<len(R)-1:
        j=i
        while j<len(R)-1 and R[j+1][5]==R[i][5]: j+=1
        seg=R[max(0,i-1):j+1]; s=R[i][5]; i=j+1
        if len(seg)<2: continue
        if s=='asphalt':
            m=pm['City']; strip(m,seg,-1.3,1.3,-.25,0,ASPH)
            for a in(-1,1): strip(m,seg,*sorted((a*1.3,a*1.6)),-.25,.09,CREAM)
        elif s=='dirt':
            m=pm['Nature']; strip(m,seg,-1.3,1.3,-.25,0,T(1,5),T(2,0))
            for r in every(seg,1.3): a=random.choice((-1,1)); m.ico(r[0]+r[4]*a*1.4,r[1],r[2]-r[3]*a*1.4,.24,.17,.24,random.choice([GREY,T(6,0),T(5,7)]),.1,0 or 1)
        elif s=='sky':
            m=pm['Sky']; strip(m,seg,-1.4,1.4,-.4,0,T(2,7),T(6,1)); 
            for a in(-1,1):
                strip(m,seg,*sorted((a*1.4,a*1.65)),-.5,.14,TEAL); strip(m,seg,*sorted((a*1.48,a*1.58)),.62,.72,CREAM)
                for r in every(seg,1.6): m.box(r[0]+r[4]*a*1.53,r[1]+.38,r[2]-r[3]*a*1.53,.1,.6,.1,CREAM)
            for r in every(seg,7):
                g=H(r[0],r[2])
                if r[1]-g>1.6 and min(np.hypot(ground[:,0]-r[0],ground[:,1]-r[2]))>1.9:
                    m.cyl(r[0],g-.3,r[1]-1.2,r[2],.42,.34,8,CREAM); m.cyl(r[0],r[1]-1.3,r[1]-.75,r[2],.4,1.1,8,TEAL)
        elif s=='rope':
            m=pm['Bridge']
            for r in every(seg,.42): obox(m,r[0],r[1]-.07,r[2],r[3],r[4],2.6,.14,.34,random.choice([WOOD,T(6,4)]))
            for a in(-1,1):
                strip(m,seg,*sorted((a*1.25,a*1.33)),.75,.83,T(7,4))
                for r in every(seg,1.7): m.box(r[0]+r[4]*a*1.29,r[1]+.4,r[2]-r[3]*a*1.29,.13,1.0,.13,T(7,4))
        elif s=='bridge':
            m=pm['Bridge']; strip(m,seg,-1.4,1.4,-.4,0,STONE,KERB)
            for a in(-1,1): strip(m,seg,*sorted((a*1.4,a*1.7)),-.55,.35,STONE,CREAM)
            for r in every(seg,4.5):
                if water(r[0],r[2])<-.8: m.cyl(r[0],.3,r[1]-.35,r[2],.8,.8,8,STONE)
CUR=None; hubs(lambda s:pm[{'asphalt':'City','bridge':'Bridge','rope':'Bridge','sky':'Sky'}.get(s,'Nature')],[S0])
for n in nodes:
    if n['reg']=='nature' and water(n['x'],n['z'])<.4: pm['Nature'].cyl(n['x'],.2,n['y'],n['z'],1.75,1.35,9,random.choice([GREY,T(5,7)]),T(6,0))
objs+=[p.make() for p in pm.values()]
# ---------- 물 ----------
def quadgrid(name,rects,y):
    m=M(name)
    for x0,x1,z0,z1 in rects:
        nx,nz_=max(1,int((x1-x0)/2)),max(1,int((z1-z0)/2))
        for a in range(nx):
            for b in range(nz_):
                X=[x0+(x1-x0)*(a+k)/nx for k in(0,1)]; Z=[z0+(z1-z0)*(b+k)/nz_ for k in(0,1)]; m.face([(X[0],y,Z[0]),(X[1],y,Z[0]),(X[1],y,Z[1]),(X[0],y,Z[1])],WATER)
    return finish_open(m)
objs.append(quadgrid('Water_Lake',[(-14.6,14.6,-43.4,-14.2),(-4.6,4.6,-14.2,.4),(-14.8,14.8,.4,16.4),(-3.6,3.6,-60.6,-43.4)],WY))
objs.append(quadgrid('Water_Stream',[(-1.3,3.3,17.4,27)],G+7.75))
def fall(m,x0,x1,prof,c):   # UV: u=가로, v=길이(위 1 → 아래 0)
    L=[0]; 
    for a,b in zip(prof,prof[1:]): L.append(L[-1]+math.dist(a,b))
    return [(x0,x1,prof,L)]
def fallobj(name,x0,x1,prof):
    me=bpy.data.meshes.new(name); L=[0]
    for a,b in zip(prof,prof[1:]): L.append(L[-1]+math.dist(a,b))
    n=5; vs=[(-(x0+(x1-x0)*i/n),-(z-(.18 if i%2 else 0)),y) for z,y in prof for i in range(n+1)]; fs=[(k*(n+1)+i,k*(n+1)+i+1,(k+1)*(n+1)+i+1,(k+1)*(n+1)+i) for k in range(len(prof)-1) for i in range(n)]
    me.from_pydata(vs,[],fs); me.materials.append(TOWN); uv=me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        for l in p.loop_indices: v=me.loops[l].vertex_index; uv.data[l].uv=((x1-x0)*(v%(n+1))/n,L[-1]-L[v//(n+1)])
    o=bpy.data.objects.new(name,me); sc.collection.objects.link(o); objs.append(o)
fallobj('Water_Fall_Mountain',-1.3,3.3,[(18,G+7.75),(16.6,G+7.6),(16.0,G+6.6),(15.6,G+3),(15.3,WY-.1)])
fallobj('Water_Fall_Sea',-3.6,3.6,[(-60.2,WY),(-61.0,WY-.25),(-61.8,WY-1.4),(-62.4,-5),(-62.8,-14.2)])
m=M('Canal_Channel')
for a in(-1,1): m.box(a*4.0,1.25,-52,.8,2.1,17.6,STONE,CREAM); m.box(a*4.0,2.5,-60.2,1.1,.6,1.1,CREAM,GOLD)
m.box(0,.55,-52,8,.4,17.4,TAN)
for k in range(9): a=k*math.pi*2/9; m.ico(3.6*math.cos(a)*1.3,-14.3,-63.5+1.8*math.sin(a),.9,.8,.8,[GREY,T(5,7)],.12)
objs.append(m.make())
m=M('Plaza_Start'); m.cyl(0,G-.6,G+.06,S0[1],8.3,8.3,28,STONE,CREAM); m.cyl(0,G,G+.12,S0[1],7.6,7.6,28,WALK); m.cyl(0,G,G+.16,S0[1],4.6,4.6,28,CORAL); m.cyl(0,G,G+.2,S0[1],4.1,4.1,28,CREAM); objs.append(m.make())
# ---------- 신규 건물 (정면 +z) ----------
def tower(m,x,z,w,d,y0,y1,fl,glass,frame,rot=0,taper=0):
    n=max(1,round((y1-y0)/fl)); f=(y1-y0)/n
    for i in range(n):
        a=rot*i; k=1-taper*i/n; dx,dz=math.sin(a),math.cos(a); y=y0+i*f
        obox(m,x,y+f*.42,z,dx,dz,w*k,f*.84,d*k,glass if i%4 else GLASS[(GLASS.index(glass)+1)%4]); obox(m,x,y+f*.9,z,dx,dz,w*k+.22,f*.2,d*k+.22,frame)
def fins(m,x,z,w,d,y0,y1,c,n=3):
    for i in range(n+1):
        o=-w/2+w*i/n
        for s in(-1,1): m.box(x+o,(y0+y1)/2,z+s*d/2,.13,y1-y0,.16,c)
def lobby(m,w,d,c): m.box(0,.12,0,w+1,.24,d+1,STONE,KERB); m.box(0,.7,0,w,.95,d,DARK); m.box(0,1.2,.2,w+.5,.16,d+.5,c); m.box(0,.65,d/2+.05,.9,.85,.12,GLASS[2])
m=M('Sky_Stepped'); lobby(m,3.6,3.6,CREAM); tower(m,0,0,3.4,3.4,1.3,6,.95,GLASS[1],CREAM); fins(m,0,0,3.4,3.4,1.3,6,CREAM); tower(m,0,-.2,2.5,2.5,6,9.8,.95,GLASS[0],CREAM); fins(m,0,-.2,2.5,2.5,6,9.8,CREAM,2); m.box(0,10.3,-.2,1.4,1,1.4,TEAL); m.cyl(0,10.8,13,-.2,.09,.03,6,CORAL); objs.append(m.make())
m=M('Sky_Twist'); lobby(m,3.6,3.6,CORAL); tower(m,0,0,3.1,3.1,1.3,17,.9,GLASS[0],SNOW,.09,.25); m.cyl(0,17,17.5,0,1,.7,8,CORAL); objs.append(m.make())
m=M('Sky_Round'); lobby(m,3.4,3.4,GOLD)
for i in range(14): m.cyl(0,1.3+i*.9,2.08+i*.9,0,1.75,1.75,14,GLASS[i%2+1]); m.cyl(0,2.08+i*.9,2.2+i*.9,0,1.9,1.9,14,CREAM)
m.cyl(0,13.9,14.5,0,2.3,2.3,14,CORAL,CREAM); m.box(0,14.56,0,.25,.06,1.2,CORAL); m.box(-.4,14.56,0,.25,.06,1.2,CORAL); objs.append(m.make())
m=M('Sky_Twin'); lobby(m,4.4,2.6,TEAL)
for a,h in((-1,14),(1,16)): tower(m,a*1.35,0,1.7,2.2,1.3,h,.9,GLASS[2],T(7,3)); m.box(a*1.35,h+.4,0,1,.8,1.3,CREAM); m.cyl(a*1.35,h+.8,h+2,0,.06,.03,5,CORAL)
m.box(0,9.4,0,1.4,.9,1.2,GOLD); objs.append(m.make())
m=M('Sky_Spire'); lobby(m,4,4,CREAM); tower(m,0,0,3.7,3.7,1.3,9,1,GLASS[3],SNOW); tower(m,0,0,2.9,2.9,9,15,1,GLASS[1],SNOW); tower(m,0,0,2,2,15,19,1,GLASS[0],SNOW); fins(m,0,0,3.7,3.7,1.3,9,CREAM); fins(m,0,0,2.9,2.9,9,15,CREAM,2); m.cyl(0,19,20.5,0,1.2,.5,8,GOLD); m.cyl(0,20.5,25,0,.3,.03,8,GOLD); objs.append(m.make())
m=M('Sky_Green'); lobby(m,4.2,3.6,T(1,2))
for i in range(5):
    w=4-i*.45; y=1.3+i*1.7; m.box(i*.12,y+.7,0,w,1.4,3.2-i*.25,GLASS[i%3]); m.box(i*.12,y+1.55,0,w+.6,.3,3.8-i*.25,CREAM); 
    for a in(-1,1): m.ico(i*.12+a*(w/2),y+1.95,1.4-i*.12,.42,.36,.42,random.choice([LEAF,LEAF2]),.08)
m.ico(.6,10.3,0,.9,.7,.8,LEAF,.08); objs.append(m.make())
for nm,h,w,g,fr,ac in(('Sky_Office',8,3.4,T(4,1),T(3,4),GOLD),('Sky_OfficeTeal',9.6,2.9,GLASS[0],SNOW,TEAL),('Sky_OfficeCoral',7,3.7,GLASS[2],T(5,3),CORAL)):
    m=M(nm); lobby(m,w+.2,3,ac); tower(m,0,0,w,2.8,1.3,h,1.1,g,fr); fins(m,0,0,w,2.8,1.3,h,fr if nm!='Sky_OfficeTeal' else CREAM,4)
    if nm=='Sky_OfficeTeal': m.cyl(0,h,h+.35,0,1.25,1.25,12,TEAL,CREAM); m.box(0,h+.37,0,.2,.05,.9,CORAL)
    elif nm=='Sky_OfficeCoral': m.box(0,h+.1,0,w+.3,.3,3.1,CORAL); m.ico(-.8,h+.6,0,.6,.5,.6,LEAF,.08); m.ico(.7,h+.5,.3,.45,.4,.45,LEAF2,.08)
    else: m.box(.6,h+.5,0,1.2,.8,1.1,STONE)
    objs.append(m.make())
def make_store():
    m=M('Landmark_DepartmentStore'); m.box(0,.12,0,6,.24,5.2,KERB); m.box(0,1.1,0,5.4,1.8,4.6,GLASS[2]); m.box(0,2.15,0,5.8,.3,5,CORAL); m.box(0,3.4,0,5.2,2.3,4.4,CREAM); m.box(0,4.7,0,5.6,.3,4.8,CORAL)
    for i in range(-2,3): m.box(i*1.05,3.4,2.24,.62,1.5,.12,GLASS[i%2]); m.box(i*1.05,1.75,2.7,.95,.14,.9,CORAL if i%2 else SNOW)
    m.box(0,1,2.36,1.3,1.5,.1,DARK); m.box(0,5.7,1.6,4.2,1.5,.4,TEAL); icon(m,'Bag',0,5.72,1.8,1,1.45); m.ico(-2,5.6,-1,.7,.8,.7,GOLD,0); m.ico(2,5.6,-1,.7,.8,.7,CORAL,0); return m.make()
objs.append(make_store())
m=M('Landmark_Hospital'); m.box(0,.12,0,6,.24,5,KERB); m.box(0,1.9,-.4,5,3.4,3.6,SNOW); m.box(0,3.7,-.4,5.3,.25,3.9,TEAL); m.box(0,1,1.7,2.4,1.7,1.2,CREAM); m.box(0,1.95,1.8,2.8,.2,1.6,CORAL); m.box(0,.85,2.33,1.1,1.3,.08,GLASS[1])
for i in(-1.9,-.95,0,.95,1.9): m.box(i,2.8,1.42,.6,.7,.08,GLASS[0]); 
for i in(-1.95,1.95): m.box(i,1.3,1.42,.7,.8,.08,GLASS[0])
m.box(0,4.9,.9,2.8,2,.35,SNOW); m.box(0,5.45,1.12,.24,.72,.1,CORAL); m.box(0,5.45,1.12,.72,.24,.1,CORAL); objs.append(m.make())
m=M('Landmark_Prison'); m.box(0,.1,0,8.2,.2,8.2,STONE)
for a in(-1,1): m.box(a*3.8,1.2,0,.4,2.2,7.6,GREY,DARK); m.box(a*2.4,1.2,3.8,2.8,2.2,.4,GREY,DARK)
m.box(0,1.2,-3.8,7.6,2.2,.4,GREY,DARK); m.box(0,2.6,3.8,2.6,1.3,.6,DARK); icon(m,'Lock',0,2.66,4.1,1,1.35)
for i in range(6): m.box(-.75+i*.3,1.05,3.8,.09,1.9,.09,DARK)
for a in(-1,1):
    for b in(-1,1): m.cyl(a*3.8,0,3.4,b*3.8,.75,.65,8,STONE); m.cyl(a*3.8,3.4,4.3,b*3.8,.9,.9,8,GLASS[3]); m.cyl(a*3.8,4.3,5,b*3.8,1.15,.1,8,CORAL)
m.box(0,2.1,-1.2,5,4,3,T(6,0)); m.box(0,4.25,-1.2,5.4,.3,3.4,DARK)
for y in(1.3,2.9):
    for i in range(5):
        m.box(-1.8+i*.9,y,.32,.5,.7,.06,DARK)
        for k in(-1,1): m.box(-1.8+i*.9+k*.12,y,.36,.05,.7,.05,CREAM)
objs.append(m.make())
m=M('Landmark_SkyTower'); m.cyl(0,0,.4,0,3.6,3.4,16,STONE,KERB); m.cyl(0,.4,1.6,0,2.4,2.4,12,GLASS[1]); m.cyl(0,1.6,1.8,0,2.7,2.7,12,CREAM); m.cyl(0,1.8,17,0,1.15,.7,10,SNOW)
for i in range(3): a=i*2*math.pi/3+.5; [obox(m,2.3*(1-k/12)*math.cos(a),1.8+k*1.05+.5,2.3*(1-k/12)*math.sin(a),0,1,.3,1.15,.3,CORAL) for k in range(10)]
m.cyl(0,5.3,5.8,0,1.6,2.3,14,TEAL,CREAM); m.box(0,5.62,5.2,1.8,.3,6.6,SNOW,T(6,1))
for a in(-1,1): m.box(a*.85,6.2,5.2,.08,.08,6.6,CREAM); [m.box(a*.85,6,2.2+k*1.5,.08,.5,.08,CREAM) for k in range(5)]
m.cyl(0,16.4,17.2,0,1.0,3.0,16,SNOW); m.cyl(0,17.2,18.4,0,3.1,3.1,16,GLASS[0]); m.cyl(0,18.4,18.7,0,3.4,3.4,16,CORAL); m.cyl(0,18.7,19.8,0,2.4,1.0,16,SNOW); m.cyl(0,19.8,26,0,.32,.05,8,CORAL)
objs.append(m.make())
for s in('은행','법원','학교','지하철','경마장'):
    m=M('Sign_'+{'은행':'Bank','법원':'Court','학교':'School','지하철':'Subway','경마장':'Race'}[s]); w=1.9
    for a in(-1,1): m.box(a*w*.36,.7,0,.12,1.4,.12,DARK)
    m.box(0,1.75,0,w,.95,.18,TEAL if s!='지하철' else CORAL); m.box(0,2.28,0,w+.14,.12,.28,CREAM); m.box(0,1.22,0,w+.14,.12,.28,CREAM); icon(m,m.n[5:],0,1.75,.09); icon(m,m.n[5:],0,1.75,-.09,-1); objs.append(m.make())
for n,c in(('Car_Coral',CORAL),('Car_Gold',GOLD)):
    m=M(n); m.box(0,.38,0,.85,.36,1.8,c); m.box(0,.72,-.1,.74,.36,.95,GLASS[2],c,.15); [m.cyl(a*.4,.0+.05,.3,b*.55,.18,.18,8,DARK) for a in(-1,1) for b in(-1,1)]; objs.append(m.make())
m=M('Boat_Sail'); m.flat([(-.5,-1.1),(.5,-1.1),(.6,.3),(0,1.4),(-.6,.3)],-.15,.35,CORAL,CREAM); m.cyl(0,.35,2.8,.1,.06,.04,6,WOOD); m.solid([(-.03,.6,0),(.03,.6,0),(.03,2.7,.02),(-.03,2.7,.02),(-.03,.6,-1.05),(.03,.6,-1.05)],[((0,1,2,3),SNOW),((0,3,4),SNOW),((1,2,5),SNOW),((0,1,5,4),SNOW),((2,3,4,5),SNOW)]); objs.append(m.make())
# ---------- 배치 ----------
avoid=[]   # x,z,r
def put(g,k,x,z,yaw=0,s=1,y=None,name='',pitch=0): rows.append(('P',g,k,name or k,x,H(x,z)-.03 if y is None else y,z,pitch,yaw,s))
def near(x,z,reg=None): return min((i for i in range(len(nodes)) if i!=key['S']),key=lambda i:math.hypot(nodes[i]['x']-x,nodes[i]['z']-z)+(0 if reg is None or nodes[i]['reg']==reg else 99))
land={}
def lm(k,label,x,z,s,r,tx,tz,yaw=None,sign=None,reg=None,y=None):
    i=near(tx,tz,reg); assert i not in land,label; n=nodes[i]; a=math.degrees(math.atan2(n['x']-x,n['z']-z)) if yaw is None else yaw
    put('Landmarks',k,x,z,a,s,y,'Landmark_'+label); land[i]='Landmark_'+label; avoid.append((x,z,r))
    if sign:
        q=math.radians(a); f=(math.sin(q),math.cos(q)); d=r+.15; px,pz=x+f[0]*d+f[1]*(r*.72),z+f[1]*d-f[0]*(r*.72); put('Landmarks',sign,px,pz,a if abs(a)>90 else a,1); avoid.append((px,pz,.8))
    gap=pdist(x,z)-1.6
    print('LM',label,'tile',i,'dist',round(math.hypot(n['x']-x,n['z']-z),1),'gap',round(gap-r,2))
B2=lambda c0,c1,r0,r1:((TX(c0)+TX(c1))/2,(TZ(r0)+TZ(r1))/2)
used=set()
def tl(k,label,c,r,s,tile,sign): 
    x,z=B2(c,c+1,r,r+1); [used.add((c+i,r+j)) for i in(0,1) for j in(0,1)]; lm(k,label,x,z,s,2.7,TX(tile[0]),TZ(tile[1]),180,sign)
tl('Landmark_School','학교',11,-8,2.6,(11,-9),'Sign_School'); tl('Landmark_Courthouse','법원',6,-8,2.6,(7,-9),'Sign_Court'); tl('Landmark_Hospital','병원',14,-3,.95,(15,-4),None); tl('Landmark_SubwayEntrance','지하철_마을역',6,-4,2.5,(6,-5),'Sign_Subway')
lm('Landmark_Bank','은행',21.8,-28.3,2.5,2.4,19.5,-33,180,'Sign_Bank'); lm('Landmark_DepartmentStore','백화점',17.6,-14,1,3,11.5,-14,-90); lm('Landmark_SubwayEntrance','지하철_도시역',63.8,-11,2.4,2.2,59,-11,-90,'Sign_Subway'); lm('Landmark_SkyTower','전망대',38,-14,1,3.6,48.5,-14,90,reg='sky')
lm('Landmark_Racecourse','경마장',47,19.8,3.4,6.4,57.5,19.5,180,'Sign_Race'); lm('Landmark_Prison','감옥',-44.5,28.6,1,4.2,-46,22,180); lm('Landmark_SubwayEntrance','지하철_자연역',-20.8,7.6,2.4,2.2,-25.7,8.5,-90,'Sign_Subway')
# 마을 도로와 건물
D=[(0,1),(1,0),(0,-1),(-1,0)]; KD={'Road_Straight':5,'Road_TJunction':13,'Road_DeadEnd':4,'Road_Corner':12,'Road_Crossroads':15}
ext={(17,1):0,(8,1):0,(3,-1):1,(5,-9):1}
for (a,b) in tcell:
    mk=0
    for d,(dx,dz) in enumerate(D):
        c=(a-dx,b+dz)
        if c in tcell and any((e[0],e[1]) in((tcell[a,b],tcell[c]),(tcell[c],tcell[a,b])) for e in edges): mk|=1<<d
    if (a,b) in ext: mk|=1<<ext[a,b]
    for k,v in KD.items():
        q=next((q for q in range(4) if ((v<<q)|(v>>(4-q)))&15==mk),None)
        if q is not None: put('Roads',k,TX(a),TZ(b),q*90,1.6,G); break
    else: raise Exception(('mask',mk,a,b))
low=['House_MintBungalow','Building_CornerCafe','House_CoralCottage']; mid=low+['House_BlueDuplex','House_SaffronTownhouse','Building_HarborHall']; prevk=''; nb=0
def free(x,z,r): return pdist(x,z)>r+1.45 and all(math.hypot(x-a,z-b)>r+c for a,b,c in avoid) and water(x,z)>r*.7 and ell(x,z)<.93
for b in range(2,-13,-1):
    for a in range(3,21):
        if (a,b) in tcell or (a,b) in used: continue
        x,z=TX(a),TZ(b)
        if ell(x,z)>.9 or water(x,z)<2 or any(math.hypot(x-p,z-q)<r+1.2 for p,q,r in avoid): continue
        if min(np.hypot(anyp[:len(allS),0]-x,anyp[:len(allS),1]-z))<3: continue
        f=next((d for d in(2,1,3,0) if (a-D[d][0],b+D[d][1]) in tcell),None)
        if f is None or random.random()<.1:
            for _ in range(2): put('Props',random.choice(['Tree_HoneyLocust','Tree_Windswept','Tree_HoneyLocust']),x+random.uniform(-1,1),z+random.uniform(-1,1),random.uniform(0,360),random.uniform(1.2,1.6),G-.05)
        else:
            k=random.choice([q for q in(low if (a,b+1) in tcell else mid) if q!=prevk]); prevk=k; put('Buildings',k,x,z,f*90,1.6,G-.02); nb+=1
        avoid.append((x,z,1.7))
# 도시 고층 빌딩: 타일을 덜 가리는 높이로 자동 배치
SK=[('Sky_Spire',2.6,25,1),('Sky_Twist',2.3,17.5,1),('Sky_Twin',2.7,17,1),('Sky_Round',2.2,14.5,1),('Sky_Stepped',2.4,12,1),('Sky_Green',2.6,10.5,1),('Sky_OfficeTeal',2.2,10,1),('Sky_Office',2.3,9,1),('Sky_OfficeCoral',2.4,8,1),('Building_MarketTower',1.7,4.6,1.8),('Building_TerraceOffices',1.8,4.3,1.8)]
def hidden(x,z,r,h):
    c=0
    for n in nodes:
        dz=n['z']-z
        if dz>0 and abs(n['x']-x)<r+.6 and dz-r<(h-(n["y"]-G))*.6: c+=1
    return c
cnt={}; cand=[(x+random.uniform(-.5,.5),z+random.uniform(-.5,.5)) for x in np.arange(12,74,1.5) for z in np.arange(-44,11,1.5)]; cand.sort(key=lambda p:-(p[0]*.5+p[1]*.6+random.uniform(0,9)))
for x,z in cand:
    for k,r,h,s in sorted(SK,key=lambda q:(cnt.get(q[0],0)*6-q[2]+(q[0]=='Sky_Spire' and cnt.get(q[0],0)>1)*99)):
        if k.startswith("Building") and cnt.get(k,0)>=9: continue
        if not free(x,z,r+(.9 if h>9 else .35)) or hidden(x,z,r,h)>0: continue
        a,zz=(180,0) if random.random()<.75 else (90 if x<35 else -90,0); put('Buildings',k,x,z,a,s); avoid.append((x,z,r)); cnt[k]=cnt.get(k,0)+1; nb+=1; break
print('CITY',cnt)
# 자연 소품
nt=0
for _ in range(9000):
    x,z=random.uniform(-74,74),random.uniform(-46,46); 
    nat=z>5 or (x<-8 and random.random()<.25) or random.random()<.3
    if not nat or nt>290 or math.hypot(x,z+28.8)<9: continue
    big=z>5; r=1.0 if big else 1.2
    if not free(x,z,r) or any(0<n["z"]-z<5 and abs(n["x"]-x)<2 and n['y']<H(x,z)+1.5 for n in nodes): continue
    y=H(x,z); sl=max(abs(H(x+.8,z)-y),abs(H(x,z+.8)-y))
    if sl>1.1 or y>G+12.5: 
        continue
    if random.random()<.13: put('Props','Rock_Cluster',x,z,random.uniform(0,360),random.uniform(.5,1.1),y-.1)
    else: put('Props','Tree_CoastalPine' if (y>G+3 or random.random()<.45) else random.choice(['Tree_HoneyLocust','Tree_Windswept']),x,z,random.uniform(0,360),random.uniform(1.4,2.2) if big else 1.4,y-.12)
    avoid.append((x,z,.75)); nt+=1
sx,sz=S0
put('Props','Start_Gate',sx,sz+5.2,0,.62,G+.1); put('Props','Fountain',sx,sz-5.4,0,.5,G+.1)
for a in(-1,1): put('Props','Hedge',a*4.2,sz-4.6,a*40,.7,G+.1); put('Props','Bench',a*5.6,sz+3.3,a*-60+180,.75,G+.1); put('Props','Lamp',a*6.3,sz-3,0,.75,G+.1); put('Props','Lamp',a*4.8,sz+5.2,0,.75,G+.1)
put('Props','Boat_Sail',10.5,-36.5,50,1,WY+.05); put('Props','Boat_Sail',-10,-20.5,-60,1,WY+.05); put('Props','Boat_Sail',7.5,5.2,110,.9,WY+.05)
for r in every(routes['R3'],12): 
    if r[6]>8: put('Props','Lamp',r[0]+r[4]*2,r[2]-r[3]*2,0,.8)
for R,k,s0,a in(('R3','Car_Coral',29.7,1),('R3','Car_Gold',57,1)):
    r=min(routes[R],key=lambda q:abs(q[6]-s0)); x,z=r[0]+r[4]*2.35,r[2]-r[3]*2.35; put('Props',k,x,z,math.degrees(math.atan2(r[3],r[4])),.9)
for k in('Terrain_Board','Path_City','Path_Sky','Path_Nature','Path_Bridge','Canal_Channel','Plaza_Start'): put('Terrain',k,0,0,0,1,0)
for k in('Water_Lake','Water_Stream','Water_Fall_Mountain','Water_Fall_Sea'): put('Water',k,0,0,0,1,0)
# 칸, 화살표
nxt={i:[] for i in range(len(nodes))}
for a,b,*_ in edges:
    if b not in nxt[a]: nxt[a].append(b)
S=key['S']; order=[S]; q=[S]
while q:
    c=q.pop(0)
    for n in nxt[c]:
        if n not in order: order.append(n); q.append(n)
assert len(order)==len(nodes),(len(order),len(nodes))
c4=0; names={}
sp=set(land); ev=set()
def dist(a): return min([math.hypot(nodes[a]['x']-nodes[b]['x'],nodes[a]['z']-nodes[b]['z']) for b in ev] or [99])
for i in order[2:]:
    if i not in sp and dist(i)>9.5 : ev.add(i)
for k,i in enumerate(order): names[i]=f'Tile_{k:03d}'+('_Start' if i==S else '_Special_'+land[i][9:] if i in sp else '_Event' if i in ev else '')
for i in order:
    n=nodes[i]; rows.append(('N',names[i],'Start' if i==S else 'Special' if i in sp else 'Event' if i in ev else 'Basic',n['reg'],n['x'],n['y'],n['z'],','.join(names[j] for j in nxt[i]),land.get(i,'')))
k3=0
for a,b,rn,s in edges:
    A,B=nodes[a],nodes[b]; br=len(nxt[a])>1; k3+=1
    if rn=='town': x,y,z=(A['x']+B['x'])/2,A['y'],(A['z']+B['z'])/2; dx,dz=B['x']-A['x'],B['z']-A['z']; stl='t'
    else: r=min(routes[rn],key=lambda r:abs(r[6]-s)); x,y,z,dx,dz,stl=r[0],r[1],r[2],r[3],r[4],r[5]
    if stl=='stones' or not(br or k3%3==0): continue
    slope=math.degrees(math.atan2((B['y']-A['y'])*2.4,math.hypot(B['x']-A['x'],B['z']-A['z'])))
    rows.append(('P','PathArrows','Arrow_Branch' if br else 'Arrow_Path','Arrow',x,y+.05,z,-slope,math.degrees(math.atan2(dx,dz)),.62))
md=min((math.hypot(nodes[a]['x']-nodes[b]['x'],nodes[a]['z']-nodes[b]['z']),a,b) for a in range(len(nodes)) for b in range(a) if abs(nodes[a]['y']-nodes[b]['y'])<1.5)
import functools; sys.setrecursionlimit(5000)
@functools.lru_cache(None)
def lon(i): return max(1+(0 if j==S else lon(j)) for j in nxt[i])
@functools.lru_cache(None)
def sho(i): return min(1+(0 if j==S else sho(j)) for j in nxt[i])
print('TILES',len(nodes),'event',len(ev),'special',len(sp),'branch',sum(len(v)>1 for v in nxt.values()),'short',sho(S),'long',lon(S),'mindist',md[0],nodes[md[1]],nodes[md[2]],'bld',nb,'nature',nt,'faces',len(F))
with open(ROOT+'/Assets/_Base/BoardMap/Source~/layout.tsv','w',encoding='utf-8') as f:
    for r in rows: f.write('\t'.join(f'{v:.3f}' if isinstance(v,(float,np.floating)) else str(v) for v in r)+'\n')
for o in objs:
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
    bpy.ops.export_scene.fbx(filepath=OUT+o.name+'.fbx',use_selection=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',object_types={'MESH'},bake_anim=False,mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=ROOT+'/Assets/_Base/BoardMap/Source~/BoardMapV2.blend'); print('DONE',len(objs))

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
R=.165; H=3.0
objs=[]
# ---------- terraces ----------
def terrace(name,poly):
    m=M(name); ring=[]; n=len(poly)
    zf=min(p[1] for p in poly)
    for i in range(n):
        a,b=Vector(poly[i]),Vector(poly[(i+1)%n]); L=(b-a).length; front=abs(a.y-zf)<.01 and abs(b.y-zf)<.01
        k=1 if front else max(1,round(L/4.5))
        for j in range(k): ring.append([a.lerp(b,j/k),front])
    N=len(ring); nor=[]
    for i in range(N):
        d=(ring[(i+1)%N][0]-ring[i-1][0]).normalized(); q=Vector((d.y,-d.x)); 
        if ring[i][1] or ring[i-1][1]: q=Vector((1 if ring[i][0].x>0 else -1,0))
        nor.append(q)
    cen=(0,sum(p[0].y for p in ring)/N)
    offs=[(0,lambda e:0),(-.5,lambda e:.05 if e else random.uniform(.0,.2)),(-1.7,lambda e:.1 if e else random.uniform(.35,.8)),(-H-.5,lambda e:.2 if e else random.uniform(.9,1.7))]
    vs=[]
    for y,fn in offs:
        for i in range(N):
            e=ring[i][1] or ring[i-1][1]; w=fn(e); p=ring[i][0]+nor[i]*w; vs.append((p.x,y+(0 if y in(0,-H-.5) or e else random.uniform(-.2,.2)),p.y))
    fs=[(tuple(range(N)),GR[0]),(tuple(range(3*N,4*N)),ROCKS[0])]
    for k in range(3):
        for i in range(N):
            j=(i+1)%N; c=(STONE if ring[i][1] else (GEDGE if k==0 else random.choice(ROCKS)))
            fs.append(((k*N+i,k*N+j,(k+1)*N+j,(k+1)*N+i),c))
    m.solid(vs,fs)
    xs=[p[0] for p in poly if abs(p[1]-zf)<.01]; x0,x1=min(xs),max(xs)
    m.box((x0+x1)/2,-.02,zf-.02,x1-x0+.3,.34,.5,CREAM)          # coping
    m.box((x0+x1)/2,-H+.25,zf-.1,x1-x0+.2,.5,.3,TAN)            # plinth
    x=x0+3
    while x<x1-1:                                                # pilasters
        m.box(x,-H/2-.1,zf-.1,.7,H-.2,.3,KERB); x+=6
    objs.append(m.make())
terrace('Terrain_Terrace1',[(-61,-3),(61,-3),(65,3),(65,18),(61,27),(52,36),(38,42),(15,45),(-15,45),(-38,42),(-52,36),(-61,27),(-65,18),(-65,3)])
terrace('Terrain_Terrace2',[(-42,9),(42,9),(45,13),(45,24),(40,32),(28,38),(-28,38),(-40,32),(-45,24),(-45,13)])
terrace('Terrain_Terrace3',[(-24,21),(24,21),(27,25),(26,33),(18,37),(-18,37),(-26,33),(-27,25)])
# ---------- stairs / ramp ----------
m=M('Stairs_Terrace')
for i in range(12):
    y=R+(i+1)*.25; z=-3+i*.5
    m.box(0,y/2,z+.25,4.8,y,.5,WALK,CREAM if i%2 else WALK)
    m.box(0,y+.015,z+.25,1.5,.03,.5,CORAL)
for sx in(-1,1):
    x0,x1=sorted((sx*2.4,sx*3)); m.prism([(-3,0),(3,0),(3,3.75),(-3,.75)],x0,x1,STONE,CREAM,(2,))
    m.box(sx*2.7,.6,-2.8,.8,1.2,.7,KERB,CREAM); m.ico(sx*2.7,1.5,-2.8,.42,.42,.42,LEAF,.06)
    m.box(sx*2.7,3.9,2.8,.8,.9,.7,KERB,CREAM); m.ico(sx*2.7,4.6,2.8,.42,.42,.42,LEAF,.06)
objs.append(m.make())
m=M('Ramp_Road')
def slab(x0,x1,h,c,top): m.prism([(-3,0),(3,0),(3,H+R+h),(-3,R+h)],x0,x1,c,top,(2,))
slab(-1.9,1.9,0,ASPH,ASPH)
for s in(-1,1):
    a,b=sorted((s*1.9,s*2.5)); slab(a,b,.06,WALK,WALK); a,b=sorted((s*2.5,s*3)); slab(a,b,.6,STONE,CREAM)
for z in(-2,0,2):
    f=lambda q:R+(q+3)/6*H
    m.prism([(z-.5,f(z-.5)-.05),(z+.5,f(z+.5)-.05),(z+.5,f(z+.5)+.02),(z-.5,f(z-.5)+.02)],-.1,.1,GOLD)
objs.append(m.make())
# ---------- plaza ----------
m=M('Plaza_Tile'); m.box(0,.07,0,6,.14,6,KERB)
for i in range(3):
    for j in range(3): m.box((i-1)*2,.15,(j-1)*2,1.88,.03,1.88,WALK if (i+j)%2 else CREAM)
objs.append(m.make())
m=M('Railing')
for x in(-3,-1.5,0,1.5): m.box(x+.0,.6,0,.18,1.2,.18,CREAM)
m.box(0,1.15,0,6,.14,.2,CREAM); m.box(0,.7,0,6,.08,.08,TEAL); m.box(0,.4,0,6,.08,.08,TEAL); objs.append(m.make())
m=M('Lamp'); m.cyl(0,0,.3,0,.28,.2,8,DARK); m.cyl(0,.3,3.6,0,.08,.06,6,DARK); m.cyl(0,3.6,3.7,0,.3,.3,6,DARK); m.cyl(0,3.7,4.2,0,.22,.32,6,GOLD); m.cyl(0,4.2,4.5,0,.42,.05,6,DARK); objs.append(m.make())
m=M('Bench')
for i in range(3): m.box(0,.5,-.2+i*.2,2,.08,.17,WOOD)
for i in range(2): m.box(0,.75+i*.22,.3,2,.17,.07,WOOD)
for s in(-1,1): m.box(s*.8,.25,0,.12,.5,.55,DARK); m.box(s*.8,.75,.36,.1,.6,.07,DARK)
objs.append(m.make())
def chev(n,c):
    m=M(n); m.flat([(-.85,-.55),(0,.15),(.85,-.55),(.85,-.05),(0,.65),(-.85,-.05)],0,.05,c); objs.append(m.make())
chev('Arrow_Path',WHITE); chev('Arrow_Branch',CORAL)
m=M('Hedge'); m.box(0,.12,0,3,.24,.9,KERB); m.box(0,.55,0,2.8,.75,.7,LEAF2,LEAF,.12)
for i in range(4): m.ico(-1.05+i*.7,.98,random.uniform(-.15,.15),.14,.14,.14,CORAL if i%2 else GOLD)
objs.append(m.make())
m=M('Rock_Cluster'); m.ico(0,.5,0,1.2,.9,1,[GREY,T(5,7),T(3,7)],.12); m.ico(1.2,.3,.4,.7,.5,.6,[GREY,T(5,7)],.12); m.ico(-.9,.2,.8,.5,.4,.5,[GREY,T(3,7)],.12); objs.append(m.make())
m=M('Fountain'); m.cyl(0,0,.25,0,2.7,2.7,12,KERB,WALK); m.cyl(0,.25,.85,0,2.3,2.3,12,STONE,CREAM); m.cyl(0,.8,.9,0,2.0,2.0,12,WATER)
m.cyl(0,.9,1.8,0,.4,.3,8,CREAM); m.cyl(0,1.8,2.1,0,.5,1.15,10,STONE,CREAM); m.cyl(0,2.08,2.16,0,1.0,1.0,10,WATER2); m.cyl(0,2.1,3.0,0,.2,.12,8,CREAM); m.ico(0,3.2,0,.32,.32,.32,GOLD,0,1)
for i in range(6):
    a=math.pi*i/3; m.box(1.3*math.cos(a),1.45,1.3*math.sin(a),.12,1.3,.12,WATER2)
objs.append(m.make())
# ---------- start gate ----------
m=M('Start_Gate')
for s in(-1,1):
    m.box(s*3.1,.35,0,1.3,.7,1.3,STONE,CREAM); m.box(s*3.1,2.75,0,.8,4.1,.8,CREAM)
    for k in range(4): m.box(s*3.1,1.2+k*.95,0,.86,.42,.86,CORAL)
    m.cyl(s*3.1,4.8,5.0,0,.65,.65,8,KERB); m.ico(s*3.1,5.4,0,.45,.45,.45,GOLD)
m.box(0,5.6,0,6.4,1.7,.5,TEAL); m.box(0,6.5,0,6.8,.2,.7,CREAM); m.box(0,4.7,0,6.8,.2,.7,CREAM)
for i in range(16):
    for j in range(2): m.box(-3+.4*i,4.4-.2*j,0,.4,.2,.2,WHITE if (i+j)%2 else DARK)
for cx,r in((-1.55,.45),(0,.62),(1.55,.45)):   # 글자 대신 별 3개
    p=[(cx+(r if i%2==0 else r*.45)*math.sin(i*math.pi/5),5.6+(r if i%2==0 else r*.45)*math.cos(i*math.pi/5)) for i in range(10)]
    m.solid([(x,y,z) for z in(-.24,-.4) for x,y in p],[(tuple(range(10)),GOLD),(tuple(range(10,20)),GOLD)]+[((i,(i+1)%10,10+(i+1)%10,10+i),GOLD) for i in range(10)])
objs.append(m.make())
# ---------- export ----------
for o in objs:
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
    bpy.ops.export_scene.fbx(filepath=f'{ROOT}/Assets/_Base/BoardMap/Models/{o.name}.fbx',use_selection=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',object_types={'MESH'},bake_anim=False,mesh_smooth_type='FACE')
    print('OK',o.name,len(o.data.polygons),[round(x,2) for x in o.dimensions])
x=0
for o in objs[3:]: o.location=(x,60,0); x+=9
bpy.ops.wm.save_as_mainfile(filepath=ROOT+'/Assets/_Base/BoardMap/Source~/BoardMapKit.blend')

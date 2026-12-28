# 이벤트/보라색 칸, 주사위, 주사위 판, 갈림길 화살표, 효과음을 만든다.
# 실행: blender -b --factory-startup -P build_turn_kit.py -- <프로젝트 루트>
import bpy,bmesh,math,sys,os,wave
import numpy as np
from mathutils import Matrix,Vector
ROOT=sys.argv[sys.argv.index('--')+1]
OUT=ROOT+'/Assets/_Base/BoardMap/Models/Turn/'; SND=ROOT+'/Assets/_Base/BoardMap/Audio/'
os.makedirs(OUT,exist_ok=True); os.makedirs(SND,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; objs=[]
FONT=bpy.data.fonts.load(ROOT+'/Assets/_Base/Font/CookieRun Black.otf')
def mat(n,c):
    m=bpy.data.materials.get(n) or bpy.data.materials.new(n); m.diffuse_color=(*c,1); return m
def mesh(name,vs,fs,mats,idx):
    me=bpy.data.meshes.new(name); me.from_pydata(vs,[],fs); [me.materials.append(x) for x in mats]
    for p,i in zip(me.polygons,idx): p.material_index=i
    bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(me); bm.free()
    o=bpy.data.objects.new(name,me); sc.collection.objects.link(o); return o
def lathe(name,prof,n,mats):   # prof: (r,z,윗구간 재질)
    vs=[(r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n),z) for r,z,_ in prof for i in range(n)]; fs=[tuple(range(n))]; idx=[prof[0][2]]
    for k in range(len(prof)-1):
        for i in range(n): fs.append((k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i)); idx.append(prof[k][2])
    fs.append(tuple(range((len(prof)-1)*n,len(prof)*n))); idx.append(prof[-1][2]); return mesh(name,vs,fs,mats,idx)
def prism(name,poly,z0,z1,m):
    n=len(poly); return mesh(name,[(x,y,z) for z in(z0,z1) for x,y in poly],[tuple(range(n)),tuple(range(n,2*n))]+[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)],[m],[0]*(n+2))
def cut(o,c):
    # 커터의 재질이 파인 면에 남는다
    m=o.modifiers.new('b','BOOLEAN'); m.object=c; m.operation='DIFFERENCE'; m.solver='EXACT'; m.material_mode='TRANSFER'
    bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier='b'); bpy.data.objects.remove(c)
def turn(o,a): o.data.transform(Matrix.Rotation(a,4,'Z'))
def glyph(s,h,z0,z1,m):
    cu=bpy.data.curves.new('g','FONT'); cu.body=s; cu.font=FONT; cu.size=1; cu.extrude=.5; cu.resolution_u=4
    t=bpy.data.objects.new('g',cu); sc.collection.objects.link(t); bpy.context.view_layer.update()
    me=bpy.data.meshes.new_from_object(t.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(t)
    bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-4); bm.to_mesh(me); bm.free()
    v=np.array([p.co for p in me.vertices]); lo,hi=v.min(0),v.max(0); k=h/(hi[1]-lo[1])
    for p in me.vertices: p.co=((p.co.x-(lo[0]+hi[0])/2)*k,(p.co.y-(lo[1]+hi[1])/2)*k,z0+(p.co.z-lo[2])/(hi[2]-lo[2])*(z1-z0))
    me.materials.clear(); me.materials.append(m); [setattr(p,'material_index',0) for p in me.polygons]
    o=bpy.data.objects.new('g',me); sc.collection.objects.link(o); return o
TRIM=mat('Space_Trim',(.94,.89,.8)); COL=mat('Space_Color',(1,.8,.2)); ENG=mat('Space_Engrave',(.5,.3,.05))
def space(name):   # 기존 BoardSpace_Round와 같은 크기(반지름 .85, 높이 .18)
    return lathe(name,[(.80,0,0),(.85,.04,0),(.85,.135,0),(.81,.18,0),(.735,.18,1),(.715,.165,1)],32,[TRIM,COL,ENG])
# 이벤트 칸: 가운데에 파인 ? (Unity에서 북쪽이 위)
o=space('BoardSpace_Event'); g=glyph('?',1.02,.085,.4,ENG); cut(o,g); turn(o,math.pi); objs.append(o)
# 보라색 칸: 파인 별과 톱니 테두리
o=space('BoardSpace_Roulette'); st=[(r*math.sin(i*math.pi/5),r*math.cos(i*math.pi/5)) for i in range(10) for r in[(.56 if i%2==0 else .27)]]
cut(o,prism('s',st,.085,.4,ENG)); turn(o,math.pi)
bm=bmesh.new(); bm.from_mesh(o.data)
for i in range(8):   # 테두리 위의 금색 구슬
    a=(i+.5)*math.pi/4; r=bmesh.ops.create_icosphere(bm,subdivisions=1,radius=.062,matrix=Matrix.Translation((.775*math.cos(a),.775*math.sin(a),.19)))
    for f in {f for v in r['verts'] for f in v.link_faces}: f.material_index=3
bm.to_mesh(o.data); bm.free(); o.data.materials.append(mat('Space_Gold',(1,.75,.2))); objs.append(o)
# 주사위: 모서리를 깎은 정육면체에 파인 눈
def dice():
    me=bpy.data.meshes.new('Dice'); bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); bmesh.ops.bevel(bm,geom=bm.edges[:]+bm.verts[:],offset=.13,segments=3,profile=.6,affect='EDGES'); bm.to_mesh(me); bm.free()
    B,P,R=mat('Dice_Body',(1,.97,.9)),mat('Dice_Pip',(.12,.15,.28)),mat('Dice_One',(.93,.22,.2)); [me.materials.append(x) for x in(B,P,R)]
    d=bpy.data.objects.new('Dice',me); sc.collection.objects.link(d)
    # Unity 축 (x,y,z) -> 블렌더 (-x,-z,y)
    U=lambda v:Vector((-v[0],-v[2],v[1])); face={1:(0,1,0),2:(0,0,1),3:(1,0,0),4:(-1,0,0),5:(0,0,-1),6:(0,-1,0)}; q=.235
    pips={1:[(0,0)],2:[(-q,-q),(q,q)],3:[(-q,-q),(0,0),(q,q)],4:[(-q,-q),(q,q),(-q,q),(q,-q)],5:[(-q,-q),(q,q),(-q,q),(q,-q),(0,0)],6:[(-q,-q),(-q,0),(-q,q),(q,-q),(q,0),(q,q)]}
    for n,u in face.items():
        N=U(u); A=Vector((N.y,N.z,N.x)); C=N.cross(A)
        for a,b in pips[n]:
            rad=.175 if n==1 else .1; bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=rad,location=N*(.5+rad*.35)+A*a+C*b); s=bpy.context.object; s.data.materials.append(R if n==1 else P); cut(d,s)
    return d
objs.append(dice())
# 주사위 판
objs.append(lathe('Dice_Tray',[(3.1,-.45,0),(3.45,-.2,0),(3.45,.42,2),(3.3,.55,2),(3.05,.55,2),(2.95,.42,0),(2.92,0,1)],24,[mat('Tray_Wood',(.55,.33,.2)),mat('Tray_Felt',(.12,.45,.46)),mat('Tray_Rim',(1,.75,.25))]))
# 갈림길 화살표(+z를 가리킴): 굵은 몸통과 밑판
def arrow(g): return [(-.3-g,-.75-g),(.3+g,-.75-g),(.3+g,.0-g*.4),(.78+g*1.9,.0-g*.4),(0,.92+g*1.6),(-.78-g*1.9,.0-g*.4),(-.3-g,.0-g*.4)]
a=prism('Branch_Arrow',arrow(.13),-.12,.06,mat('Arrow_Outline',(1,1,1))); b=prism('b',arrow(0),.06,.24,mat('Arrow_Body',(1,.6,.1)))
bm=bmesh.new(); bm.from_mesh(b.data); bmesh.ops.bevel(bm,geom=[e for e in bm.edges if all(v.co.z>.2 for v in e.verts)],offset=.07,segments=2,affect='EDGES'); bm.to_mesh(b.data); bm.free()
bpy.ops.object.select_all(action='DESELECT'); a.select_set(True); b.select_set(True); bpy.context.view_layer.objects.active=a; bpy.ops.object.join(); turn(a,math.pi); objs.append(a)
# 도착 예정 칸 표시
ring=[(1.22,0,0),(1.22,.1,0),(1.02,.1,0),(1.02,0,0)]; n=28
vs=[(r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n),z) for r,z,_ in ring for i in range(n)]
objs.append(mesh('Landing_Ring',vs,[(k*n+i,k*n+(i+1)%n,((k+1)%4)*n+(i+1)%n,((k+1)%4)*n+i) for k in range(4) for i in range(n)],[mat('Arrow_Body',(1,.6,.1))],[0]*4*n))
for o in objs:
    bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5); bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4]); bm.to_mesh(o.data); bm.free()
    for p in o.data.polygons: p.use_smooth=False
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
    bpy.ops.export_scene.fbx(filepath=OUT+o.name+'.fbx',use_selection=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,axis_forward='-Z',axis_up='Y',object_types={'MESH'},bake_anim=False,mesh_smooth_type='FACE')
    print('OBJ',o.name,len(o.data.polygons),[m.name for m in o.data.materials],{i:sum(p.material_index==i for p in o.data.polygons) for i in range(len(o.data.materials))})
bpy.ops.wm.save_as_mainfile(filepath=ROOT+'/Assets/_Base/BoardMap/Source~/BoardTurnKit.blend')
# ---------- 효과음 ----------
SR=44100; rng=np.random.default_rng(3)
def T(d): return np.arange(int(SR*d))/SR
def tone(f,d,dec,h=(1,.35,.12)): t=T(d); return sum(a*np.sin(2*np.pi*f*(k+1)*t) for k,a in enumerate(h))*np.exp(-t*dec)*np.minimum(1,t*400)
def mix(*p):   # (시작 초, 신호)
    n=max(int(s*SR)+len(x) for s,x in p); o=np.zeros(n)
    for s,x in p: i=int(s*SR); o[i:i+len(x)]+=x
    return o
def save(n,x,v=.8):
    x=x/np.abs(x).max()*v; x[-300:]*=np.linspace(1,0,300)
    with wave.open(SND+n+'.wav','wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype('<i2').tobytes())
def sweep(a,b,d,dec): t=T(d); f=a+(b-a)*t/d; return np.sin(2*np.pi*np.cumsum(f)/SR)*np.exp(-t*dec)*np.minimum(1,t*300)
save('Hop',mix((0,sweep(330,560,.13,16)),(0,.25*rng.normal(size=int(SR*.03))*np.exp(-T(.03)*160))),.6)
save('DiceHit',mix((0,tone(1150,.09,75,(1,.6,.5))),(0,.8*rng.normal(size=int(SR*.04))*np.exp(-T(.04)*140)),(0,tone(240,.09,50))),.8)
save('DiceSum',mix((0,tone(523,.5,7)),(.07,tone(659,.5,7)),(.14,tone(1047,.7,5))),.7)
save('TurnStart',mix((0,tone(392,.35,9)),(.1,tone(587,.5,6))),.55)
save('ArrowShow',mix((0,sweep(500,980,.14,10)),(.1,sweep(620,1180,.16,10))),.5)
save('Choose',mix((0,tone(784,.2,14)),(.06,tone(1175,.4,9))),.6)
save('Arrive',mix((0,sweep(170,70,.3,11)),(.02,tone(523,.5,6)),(.02,tone(784,.5,6)),(.12,tone(1047,.6,5))),.75)
print('DONE')

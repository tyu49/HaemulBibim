"""팔씨름 링의 모델을 만들어 FBX와 색표로 내보낸다. 배치는 ArmWrestleBuilder가 한다.
실행: blender -b --factory-startup --python 이_파일
카메라가 +Y다. Unity에서는 (x, y, z) -> (-x, z, -y)라 카메라가 -Z에 온다.
이름이 *로 시작하는 색은 스스로 빛나는 재질(Ring_Glow)을 쓴다.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Models'); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
COL = dict(canvas='F3E9D2', canvas2='E3D3B2', red='E8453C', red2='B62F2C', blue='2F7DE1', blue2='1F5AAE', white='FBF7F0', dark='1D1A33', dark2='2E2950',
           gold='FFC23D', gold2='D9921C', steel='B4BACD', wood='B9713D', wood2='8F5229', black='100E1C', pink='FF2E9A', cyan='1CC4FF', bulb='FFCB66')
KEYS = list(COL); im = bpy.data.images.new('Ring_Palette', 128, 128); px = [1.0] * (128 * 128 * 4)
for y in range(128):
    for x in range(128):
        h = COL[KEYS[min(y // 16 * 8 + x // 16, len(KEYS) - 1)]]
        for k in range(3): px[(y * 128 + x) * 4 + k] = int(h[k * 2:k * 2 + 2], 16) / 255
im.pixels = px; im.filepath_raw = os.path.join(OUT, 'Ring_Palette.png'); im.file_format = 'PNG'; im.save()
MATS = [bpy.data.materials.new('Ring_Palette'), bpy.data.materials.new('Ring_Glow')]
cell = lambda c: ((KEYS.index(c) % 8 + .5) / 8, (KEYS.index(c) // 8 + .5) / 8)


class Kit:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap')

    def put(s, b, col, m, bevel=0.0):
        if bevel: bmesh.ops.bevel(b, geom=[e for e in b.edges if e.calc_face_angle(0) > .6], offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
        bmesh.ops.recalc_face_normals(b, faces=b.faces); mp = {v: s.bm.verts.new(m @ v.co) for v in b.verts}
        for f in b.faces:
            n = s.bm.faces.new([mp[v] for v in f.verts]); n.smooth = True; n.material_index = int(col[0] == '*')
            for l in n.loops: l[s.uv].uv = cell(col.lstrip('*'))
        b.free()

    def box(s, c, d, col, bevel=.02):
        b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
        for v in b.verts: v.co = Vector((v.co.x * d[0], v.co.y * d[1], v.co.z * d[2]))
        s.put(b, col, Matrix.Translation(c), min(bevel, min(d) * .35))

    def cyl(s, c, r, h, col, r2=None, n=24, axis='Z', bevel=.01):
        b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h)
        s.put(b, col, Matrix.Translation(c) @ {'Z': Matrix(), 'Y': Matrix.Rotation(math.radians(-90), 4, 'X'), 'X': Matrix.Rotation(math.radians(90), 4, 'Y')}[axis], bevel)

    def ball(s, c, r, col):
        b = bmesh.new(); bmesh.ops.create_icosphere(b, subdivisions=2, radius=r); s.put(b, col, Matrix.Translation(c))

    def ring(s, c, r, t, col, n=48, k=8, flat=1.0):
        b = bmesh.new(); vs = [[b.verts.new(((r + t * math.cos(q * math.tau / k)) * math.cos(a * math.tau / n), (r + t * math.cos(q * math.tau / k)) * math.sin(a * math.tau / n), t * flat * math.sin(q * math.tau / k))) for q in range(k)] for a in range(n)]
        for a in range(n):
            for q in range(k): b.faces.new((vs[a][q], vs[(a + 1) % n][q], vs[(a + 1) % n][(q + 1) % k], vs[a][(q + 1) % k]))
        s.put(b, col, Matrix.Translation(c))

    def make(s, name):
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); [me.materials.append(m) for m in MATS]; me.set_sharp_from_angle(angle=math.radians(35))
        o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); print(name, sum(len(f.vertices) - 2 for f in me.polygons))


# ---------- 링. 윗면이 z=0이고 앞(카메라 쪽) 줄은 화면을 가려서 뺐다 ----------
W, D = 2.9, 2.6; k = Kit()
k.box((0, 0, -.40), (W * 2, D * 2, .74), 'dark', .04); k.box((0, 0, -.03), (W * 2 + .12, D * 2 + .12, .06), 'red', .02); k.box((0, 0, -.004), (W * 2 - .2, D * 2 - .2, .012), 'canvas', 0)
k.cyl((0, 0, .003), 1.45, .008, 'red', n=64, bevel=0); k.cyl((0, 0, .006), 1.33, .008, 'canvas2', n=64, bevel=0)
for i in range(16):      # 옆면의 전구
    for y in (-D - .01, D + .01): k.ball((-W + .2 + i * (W * 2 - .4) / 15, y, -.42), .055, '*bulb')
for s in (-1, 1): k.box((0, s * (D + .01), -.70), (W * 2, .05, .05), '*pink', .01); k.box((s * (W + .01), 0, -.70), (.05, D * 2, .05), '*pink', .01)
P = [(W - .2, D - .2, 'red'), (-W + .2, D - .2, 'blue'), (W - .2, -D + .2, 'red'), (-W + .2, -D + .2, 'blue')]
for x, y, c in P:
    k.cyl((x, y, .60), .055, 1.2, 'steel'); k.ball((x, y, 1.24), .09, 'gold'); k.box((x - math.copysign(.10, x), y - math.copysign(.10, y), .62), (.17, .17, .92), c, .05)
for z, c in ((.34, 'blue'), (.62, 'white'), (.90, 'red')):
    k.cyl((0, -D + .2, z), .026, W * 2 - .4, c, n=10, axis='X', bevel=0)
    for s in (-1, 1): k.cyl((s * (W - .2), 0, z), .026, D * 2 - .4, c, n=10, axis='Y', bevel=0)
k.make('Ring')

# ---------- 팔씨름 탁자. 윗면이 z=.50. +X가 왼쪽 선수(빨강), -X가 오른쪽 선수(파랑) ----------
k = Kit(); k.cyl((0, 0, .03), .25, .06, 'dark2', .21); k.cyl((0, 0, .24), .07, .42, 'steel'); k.box((0, 0, .465), (.44, .74, .07), 'wood', .02); k.box((0, 0, .447), (.47, .77, .035), 'gold2', .012)
for s, c in ((1, 'red'), (-1, 'blue')):
    k.box((s * .115, 0, .502), (.15, .20, .024), c, .01)                                  # 팔꿈치 받침
    k.box((0, s * .255, .508), (.20, .15, .036), 'gold', .014)       # 손등이 닿는 곳
    k.cyl((s * .13, s * -.315, .56), .018, .13, 'steel', n=12); k.ball((s * .13, s * -.315, .63), .028, c)      # 반대 손으로 잡는 봉
k.make('Table')

# ---------- 구경하는 자리. 윗면이 z=0 ----------
k = Kit(); k.box((0, 0, -.55), (3.6, 1.0, 1.1), 'dark2', .04); k.box((0, 0, -.02), (3.7, 1.1, .05), 'gold', .015); k.box((0, .54, -.30), (3.6, .04, .06), '*cyan', .01); k.make('Stand')

# ---------- 왕관 ----------
k = Kit(); n = 40; b = bmesh.new(); rows = []
for i in range(n):
    a = i * math.tau / n; h = .10 + .10 * abs(math.cos(a * 2.5)) ** 1.6; rows.append([b.verts.new((r * math.cos(a), r * math.sin(a), z)) for r, z in ((.145, 0), (.165, h), (.150, h), (.130, 0))])
for i in range(n):
    for q in range(4): b.faces.new((rows[i][q], rows[(i + 1) % n][q], rows[(i + 1) % n][(q + 1) % 4], rows[i][(q + 1) % 4]))
k.put(b, 'gold', Matrix()); k.ring((0, 0, .018), .143, .018, 'gold2', 40, 8)
for i in range(5): a = i * math.tau / 5; k.ball((.165 * math.cos(a), .165 * math.sin(a), .215), .024, ('red', 'cyan', 'white', 'pink', 'blue')[i]); k.ball((.152 * math.cos(a + .628), .152 * math.sin(a + .628), .05), .018, 'red')
k.make('Crown')

for o in list(sc.objects):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, o.name + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False)

"""법정, 소품, 영역전개의 모델을 만들어 FBX와 색표로 내보낸다. 배치는 CourtBuilder가 한다.
실행: blender -b --factory-startup --python 이_파일
카메라가 +Y다. Unity에서는 (x, y, z) -> (-x, z, -y)라 카메라가 -Z에 온다.
이름이 *로 시작하는 색은 스스로 빛나는 재질(Court_Glow)을 쓴다.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Models'); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
COL = dict(wood='A5622F', wood2='7C4423', wood3='54301D', wood4='C98544', cream='F2E3C4', cream2='D9C39A', red='B3262E', red2='7F1822', gold='FFC23D', gold2='C98A1E',
           marble='E9E4DA', marble2='C9C1B4', dark='1B1826', dark2='2C2840', steel='C7CDDC', steel2='7F879C', white='FFFFFF', hair='F4F1EA', hair2='CFC9BD',
           tie_b='2F6FDE', tie_r='D8343A', tie_g='FFC23D', sky='FFE9B0', blood='FF1E2D', void='08060E', bulb='FFD98A', case='6B3D22', cyan='38C8FF')
KEYS = list(COL); im = bpy.data.images.new('Court_Palette', 128, 128); px = [1.0] * (128 * 128 * 4)
for y in range(128):
    for x in range(128):
        h = COL[KEYS[min(y // 16 * 8 + x // 16, len(KEYS) - 1)]]
        for k in range(3): px[(y * 128 + x) * 4 + k] = int(h[k * 2:k * 2 + 2], 16) / 255
im.pixels = px; im.filepath_raw = os.path.join(OUT, 'Court_Palette.png'); im.file_format = 'PNG'; im.save()
MATS = [bpy.data.materials.new('Court_Palette'), bpy.data.materials.new('Court_Glow')]
cell = lambda c: ((KEYS.index(c) % 8 + .5) / 8, (KEYS.index(c) // 8 + .5) / 8)
R = lambda a, ax: Matrix.Rotation(math.radians(a), 4, ax)


class Kit:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap')

    def put(s, b, col, m, bevel=0.0, smooth=True):
        if bevel: bmesh.ops.bevel(b, geom=[e for e in b.edges if e.calc_face_angle(0) > .6], offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
        bmesh.ops.recalc_face_normals(b, faces=b.faces); mp = {v: s.bm.verts.new(m @ v.co) for v in b.verts}
        for f in b.faces:
            n = s.bm.faces.new([mp[v] for v in f.verts]); n.smooth = smooth; n.material_index = int(col[0] == '*')
            for l in n.loops: l[s.uv].uv = cell(col.lstrip('*'))
        b.free()

    def box(s, c, d, col, bevel=.02, rot=None):
        b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
        for v in b.verts: v.co = Vector((v.co.x * d[0], v.co.y * d[1], v.co.z * d[2]))
        s.put(b, col, Matrix.Translation(c) @ (rot or Matrix()), min(bevel, min(d) * .35))

    def cyl(s, c, r, h, col, r2=None, n=20, axis='Z', bevel=.01, rot=None):
        b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h)
        s.put(b, col, Matrix.Translation(c) @ (rot or {'Z': Matrix(), 'Y': R(-90, 'X'), 'X': R(90, 'Y')}[axis]), bevel)

    def ball(s, c, r, col, scale=(1, 1, 1), sub=2, rot=None):
        b = bmesh.new(); bmesh.ops.create_icosphere(b, subdivisions=sub, radius=r); s.put(b, col, Matrix.Translation(c) @ (rot or Matrix()) @ Matrix.Diagonal((*scale, 1)))

    def prism(s, pts, y, t, col, bevel=0.0, m=None):
        """xz 평면의 다각형을 y 방향으로 두께 t만큼 세운다."""
        b = bmesh.new(); a = [b.verts.new((x, y - t / 2, z)) for x, z in pts]; c = [b.verts.new((x, y + t / 2, z)) for x, z in pts]; n = len(pts)
        b.faces.new(a); b.faces.new(c[::-1])
        for i in range(n): b.faces.new((a[i], c[i], c[(i + 1) % n], a[(i + 1) % n]))
        s.put(b, col, m or Matrix(), bevel)

    def make(s, name):
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); [me.materials.append(m) for m in MATS]; me.set_sharp_from_angle(angle=math.radians(35))
        o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); print(name, sum(len(f.vertices) - 2 for f in me.polygons))


# ---------- 방. 바닥 윗면이 z=0, 뒷벽이 y=-4.6 ----------
W, B, H = 5.2, -4.6, 5.0; k = Kit()
k.box((0, 1.4, -.1), (W * 2 + 3, 13, .2), 'wood2', 0)
for i in range(14):
    x = -W + .4 + i * (W * 2 - .8) / 13
    k.box((x, 1.4, .002), (.012, 12, .008), 'wood3', 0)
k.box((0, 1.6, .008), (2.5, 9, .016), 'gold2', 0); k.box((0, 1.6, .012), (2.3, 9, .02), 'red', 0)
k.box((0, B - .15, H / 2), (W * 2 + .6, .3, H), 'cream', 0); k.box((0, B + .03, .75), (W * 2, .1, 1.5), 'wood', .02); k.box((0, B + .08, 1.53), (W * 2, .2, .09), 'wood3', .02); k.box((0, B + .08, .09), (W * 2, .18, .18), 'wood3', .02)
for i in range(9): k.box((-W + .62 + i * (W * 2 - 1.24) / 8, B + .09, .80), (.86, .04, 1.06), 'wood2', .015)
for s in (-1, 1):
    k.box((s * (W + .15), 0.5, H / 2), (.3, 10.6, H), 'cream2', 0); k.box((s * (W - .03), .5, .75), (.1, 10.4, 1.5), 'wood', .02); k.box((s * (W - .08), .5, 1.53), (.2, 10.4, .09), 'wood3', .02)
    for j in range(3):          # 옆 창문
        y = -2.9 + j * 2.5; k.box((s * (W - .02), y, 3.05), (.10, 1.3, 2.3), 'wood3', .03); k.box((s * (W - .06), y, 3.05), (.08, 1.08, 2.08), '*sky', 0); k.box((s * (W - .11), y, 3.05), (.05, .07, 2.1), 'wood3', 0); k.box((s * (W - .11), y, 3.3), (.05, 1.1, .07), 'wood3', 0)
for x in (-3.5, -1.95, 1.95, 3.5):   # 기둥
    k.cyl((x, B + .30, 2.5), .20, 4.3, 'marble', .17, bevel=0)
    for a in range(10): t = a * math.tau / 10; k.cyl((x + .185 * math.cos(t), B + .30 + .185 * math.sin(t), 2.5), .022, 4.2, 'marble2', n=6, bevel=0)
    for z, w in ((.20, .56), (.36, .46), (4.62, .46), (4.78, .58)): k.box((x, B + .30, z), (w, w, .16), 'marble', .02)
k.box((0, B + .28, 4.93), (W * 2, .62, .22), 'marble', .03); k.box((0, B + .28, 5.08), (W * 2 + .1, .74, .12), 'gold2', .02)
for s in (-1, 1):                  # 붉은 휘장
    for q in range(5): k.cyl((s * (1.62 - q * .13), B + .17, 3.1), .085, 3.1, 'red' if q % 2 else 'red2', n=10, bevel=0)
k.box((0, B + .2, 4.66), (3.6, .2, .3), 'red', .04); k.box((0, B + .31, 4.52), (3.6, .03, .05), 'gold', .01)
k.cyl((0, B + .12, 3.25), .92, .10, 'gold2', n=48, axis='Y', bevel=.02); k.cyl((0, B + .17, 3.25), .82, .08, 'wood3', n=48, axis='Y', bevel=0)
# 저울 문장
Y = B + .25; k.cyl((0, Y, 3.22), .035, 1.05, 'gold', n=10); k.ball((0, Y, 3.80), .07, 'gold'); k.box((0, Y, 3.62), (1.0, .05, .05), 'gold', .012); k.box((0, Y, 2.70), (.42, .08, .07), 'gold', .02)
for s in (-1, 1):
    for d in (-1, 1): k.cyl((s * .46 + d * .085, Y, 3.41), .009, .42, 'gold', n=6, bevel=0, rot=R(d * 23, 'Y') if d > 0 else R(-23, 'Y'))
    k.prism([(s * .46 + .21 * math.cos(a), 3.22 + .15 * math.sin(a)) for a in [math.pi + i * math.pi / 10 for i in range(11)]], Y, .08, 'gold')
k.make('Room')

# ---------- 판사석. 판사가 서는 윗면은 z=.78(뒤쪽) ----------
k = Kit(); k.box((0, -.55, .39), (2.7, 1.1, .78), 'wood3', .03); k.box((0, .10, .62), (3.0, .34, 1.24), 'wood', .03); k.box((0, .10, 1.27), (3.2, .52, .09), 'wood4', .025); k.box((0, .13, .10), (3.1, .40, .20), 'wood3', .02)
for s in (-1, 1):
    k.box((s * 1.36, -.42, .55), (.28, .8, 1.1), 'wood', .03); k.box((s * 1.36, -.42, 1.13), (.38, .9, .08), 'wood4', .02)
    k.box((s * .96, .285, .72), (.72, .04, .78), 'wood2', .02); k.box((s * .96, .30, .72), (.56, .04, .62), 'wood4', .015)
    k.cyl((s * 1.36, -.1, 1.36), .035, .40, 'gold2', n=10); k.ball((s * 1.36, -.1, 1.62), .12, '*bulb')
k.box((0, .285, .72), (.96, .05, .84), 'gold2', .02); k.box((0, .30, .72), (.88, .05, .76), 'wood3', .015)
k.cyl((0, .335, .72), .02, .5, 'gold', n=8); k.box((0, .335, .92), (.5, .03, .03), 'gold', .008); k.box((0, .335, .48), (.24, .04, .04), 'gold', .01)
for s in (-1, 1): k.prism([(s * .23 + .11 * math.cos(a), .74 + .08 * math.sin(a)) for a in [math.pi + i * math.pi / 8 for i in range(9)]], .335, .04, 'gold'); k.cyl((s * .23, .335, .83), .006, .18, 'gold', n=6, bevel=0)
k.make('Bench')

# ---------- 의자: 판사 뒤의 높은 등받이 ----------
k = Kit(); k.box((0, 0, .75), (.86, .12, 1.5), 'wood3', .05); k.box((0, .055, .78), (.68, .06, 1.24), 'red', .03); k.ball((0, 0, 1.56), .09, 'gold')
for s in (-1, 1): k.ball((s * .40, 0, 1.52), .06, 'gold')
k.make('Chair')

# ---------- 양측의 연단. 윗면이 z=.50 ----------
k = Kit(); k.box((0, 0, .24), (.92, .40, .48), 'wood', .025); k.box((0, 0, .50), (1.04, .52, .06), 'wood4', .02); k.box((0, 0, .04), (1.0, .48, .08), 'wood3', .015); k.box((0, .205, .26), (.68, .03, .30), 'wood2', .012); k.make('Podium')
# ---------- 방청석 ----------
k = Kit(); k.box((0, 0, .10), (1.9, 1.0, .20), 'wood3', .02); k.box((0, .46, .42), (1.9, .10, .50), 'wood', .02); k.box((0, .46, .70), (2.0, .18, .07), 'wood4', .02)
for s in (-1, 1): k.box((s * .92, 0, .42), (.08, 1.0, .50), 'wood', .02); k.box((s * .92, 0, .70), (.16, 1.06, .07), 'wood4', .02)
for i in range(5): k.box((-.68 + i * .34, .515, .42), (.22, .02, .34), 'wood2', .008)
k.make('JuryBox')

# ---------- 법봉. 원점이 손잡이 끝이고 자루가 -Y(Unity +Z), 머리는 위아래(Z)로 친다 ----------
k = Kit(); k.cyl((0, -.17, 0), .017, .36, 'wood4', .022, n=12, axis='Y'); k.ball((0, .0, 0), .028, 'gold')
k.cyl((0, -.37, 0), .072, .20, 'wood2', n=20); [k.cyl((0, -.37, z), .082, .035, 'gold', n=20) for z in (-.06, .06)]; [k.cyl((0, -.37, z), .078, .03, 'wood', n=20) for z in (-.105, .105)]; k.make('Gavel')
k = Kit(); k.cyl((0, 0, .02), .14, .04, 'wood3', n=28); k.cyl((0, 0, .05), .11, .03, 'wood4', n=28); k.make('Block')

# ---------- 판사 수염과 눈썹. 머리는 중심 (0, -.0126, .91), 반지름 (.2205, .192, .216), 얼굴이 -Y를 본다. 원점은 Head 뼈 ----------
Z0 = .728
def on(a, z, out=0.0):       # 머리 표면의 점. a는 정면에서 옆으로 도는 각(도)
    q = (z - .91) / .216; r = math.sqrt(max(0, 1 - q * q)); a = math.radians(a)
    return Vector(((.2205 * r + out) * math.sin(a), -.0126 - (.192 * r + out) * math.cos(a), z - Z0))
k = Kit()
for row, (z, r, col) in enumerate(((.815, .040, 'hair'), (.780, .046, 'hair2'), (.742, .048, 'hair'), (.700, .046, 'hair'), (.655, .038, 'hair2'), (.615, .028, 'hair'))):
    spread = (74, 64, 50, 34, 20, 0)[row]; n = (9, 8, 6, 5, 3, 1)[row]
    for i in range(n):
        a = 0 if n == 1 else -spread + 2 * spread * i / (n - 1)
        p = on(a, max(z, .755), .012 + row * .004); p.z = z - Z0; k.ball(p, r, col, (1, .8, 1.25))
for s in (-1, 1):       # 팔자수염
    for i, (a, z, r) in enumerate(((6, .853, .028), (14, .850, .027), (22, .851, .022), (29, .858, .016), (34, .868, .010))): k.ball(on(s * a, z, .014), r, 'hair', (1.1, .8, .8))
k.make('Beard')

# ---------- 변호사 소품. 넥타이는 가슴 앞, 서류가방은 손 아래 ----------
for name, c in (('Tie_Blue', 'tie_b'), ('Tie_Red', 'tie_r'), ('Tie_Gold', 'tie_g')):
    k = Kit(); k.prism([(-.030, 0), (.030, 0), (.020, -.045), (-.020, -.045)], 0, .03, c, .005); k.prism([(-.018, -.045), (.018, -.045), (.042, -.20), (0, -.245), (-.042, -.20)], 0, .024, c, .005); k.make(name)
for name, c, t in (('Case_Brown', 'case', 'gold2'), ('Case_Gold', 'gold', 'white')):
    k = Kit(); k.box((0, 0, -.14), (.09, .30, .21), c, .02); k.box((0, 0, -.09), (.098, .305, .02), t, .004); [k.box((0, y, -.09), (.108, .03, .05), t, .006) for y in (-.08, .08)]
    [k.box((0, y, -.015), (.02, .02, .05), 'dark', .004) for y in (-.05, .05)]; k.box((0, 0, .008), (.024, .13, .02), 'dark', .006); k.make(name)
# 돈다발
k = Kit()
for i in range(3): k.box((.006 * (i - 1), .004 * i, .022 + i * .042), (.24, .12, .04), 'cream' if i % 2 else 'cream2', .006); k.box((.006 * (i - 1), .004 * i, .022 + i * .042), (.05, .124, .043), 'gold', .003)
k.make('Cash')

# ---------- 영역전개. 단두대: 날(Blade)은 따로 떨어진다. 높이 4.2 ----------
k = Kit(); k.box((0, 0, .10), (1.5, 1.0, .20), 'dark', .03)
for s in (-1, 1): k.box((s * .56, 0, 2.15), (.16, .20, 4.1), 'dark2', .025); k.box((s * .47, 0, 2.15), (.02, .06, 4.0), '*blood', 0); k.box((s * .56, .32, .55), (.12, .10, 1.0), 'dark2', .02, R(-28, 'X'))
k.box((0, 0, 4.22), (1.44, .28, .22), 'dark2', .03); k.box((0, 0, 4.36), (1.0, .2, .08), '*blood', .01)
k.box((0, 0, .62), (.98, .16, .30), 'dark2', .02); k.box((0, 0, .98), (.98, .16, .16), 'dark2', .02); k.cyl((0, .0, .82), .15, .18, 'void', axis='Y', bevel=0); k.make('Guillotine')
k = Kit(); k.prism([(-.45, 0), (.45, .34), (.45, .72), (-.45, .72)], 0, .05, 'steel', .008); k.prism([(-.45, -.012), (.45, .328), (.45, .40), (-.45, .06)], 0, .056, '*white', 0); k.box((0, 0, .80), (.92, .16, .20), 'steel2', .02); k.make('Blade')
# 영역 바닥: 검은 원판에 붉은 고리와 갈라진 빛
k = Kit(); k.cyl((0, 0, -.02), 14, .04, 'void', n=64, bevel=0)
def loop(r, t, col, z=.006, n=96):
    b = bmesh.new(); a = [[b.verts.new((q * math.cos(i * math.tau / n), q * math.sin(i * math.tau / n), z)) for i in range(n)] for q in (r, r + t)]
    for i in range(n): b.faces.new((a[0][i], a[1][i], a[1][(i + 1) % n], a[0][(i + 1) % n]))
    s = k; bmesh.ops.recalc_face_normals(b, faces=b.faces)
    if b.faces[:][0].normal.z < 0: bmesh.ops.reverse_faces(b, faces=b.faces)
    mp = {v: s.bm.verts.new(v.co) for v in b.verts}
    for f in b.faces:
        g = s.bm.faces.new([mp[v] for v in f.verts]); g.material_index = 1
        for l in g.loops: l[s.uv].uv = cell(col)
    b.free()
for r, t in ((1.9, .03), (2.0, .08), (4.6, .05), (7.2, .10), (10, .06)): loop(r, t, 'blood')
for i in range(24): a = i * 15; k.box((2.45 * math.cos(math.radians(a)), 2.45 * math.sin(math.radians(a)), .004), (.62 if i % 2 else .3, .03, .01), '*blood', 0, R(a, 'Z'))
k.make('DomainFloor')

for o in list(sc.objects):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, o.name + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False)

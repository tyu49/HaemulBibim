"""단소살인마의 차림, 무기, 무너진 지하철 승강장을 만들어 FBX와 색표로 내보낸다.
실행: blender -b --factory-startup --python 이_파일   (BOSS_PREVIEW에 폴더를 주면 미리보기를 찍는다)
앞이 -Y다. Unity에서는 (x, y, z) -> (-x, z, -y)라 +Z가 된다.
Wear_로 시작하는 것은 BoardPlayer와 같은 자리에 만들어서, Unity에서 기본자세일 때 뼈에 붙이면 맞는다.
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(os.path.dirname(HERE), 'Props'); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; random.seed(11)
COL = dict(black='17151F', ink='24202E', ink2='322C3F', cloth='E9E3D3', cloth2='CFC6B2', cloth3='A79C8A', red='D9362F', red2='9B1F27', mask='E8C79A', mask2='C99A66', mask3='FFF0D2', lip='B3241F',
           bamboo='D9A54A', bamboo2='B37D2E', bamboo3='F0C978', hole='2A1A10', gold='FFC93C', steel='AEB9C6', steel2='7C8896', steel3='DCE5EC', dark='3A4250', dark2='2A303C', concrete='6F7480',
           concrete2='5C616E', concrete3='848995', concrete4='4A4F5B', tile='B9C4C6', tile2='9FADB1', tile3='D3DCDC', tile4='7E8D93', yellow='F2B92E', yellow2='C9921C', train='DDE4E8', train2='B8C3CB', stripe='2FA58E',
           stripe2='1F7D6C', glass='26384A', glass2='3D5A70', seat='3E7FC1', rust='7A4A34', rust2='5A3528', wood='6E4B34', wood2='573A29', gravel='4B4A50', gravel2='3B3A42', lamp='FFF6DC', white='FFFFFF', navy='22335C', ember='FF7A2B', green='3FBF7F', blue='2F8FDB', blue2='1F6CB0', blue3='174F86', vest='30333F', vest2='4C5164', sleeve='1D1F29', pants='343B4F')
KEYS = list(COL); im = bpy.data.images.new('Boss_Palette', 128, 128); px = [1.0] * (128 * 128 * 4)
for y in range(128):
    for x in range(128):
        h = COL[KEYS[min(y // 16 * 8 + x // 16, len(KEYS) - 1)]]
        for k in range(3): px[(y * 128 + x) * 4 + k] = int(h[k * 2:k * 2 + 2], 16) / 255
im.pixels = px; im.filepath_raw = os.path.join(OUT, 'Boss_Palette.png'); im.file_format = 'PNG'; im.save()
open(os.path.join(HERE, 'palette.txt'), 'w').write('\n'.join(KEYS))
MAT = bpy.data.materials.new('Boss_Palette')
cell = lambda c: ((KEYS.index(c) % 8 + .5) / 8, (KEYS.index(c) // 8 + .5) / 8)
R = lambda a, ax: Matrix.Rotation(math.radians(a), 4, ax)


class Kit:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap'); s.x = Matrix()

    def put(s, b, col, m=None, bevel=0.0, pick=None):
        if bevel: bmesh.ops.bevel(b, geom=[e for e in b.edges if e.calc_face_angle(0) > .6], offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
        bmesh.ops.recalc_face_normals(b, faces=b.faces); m = s.x @ (m or Matrix()); mp = {v: s.bm.verts.new(m @ v.co) for v in b.verts}
        for f in b.faces:
            c = pick(f) if pick else col
            n = s.bm.faces.new([mp[v] for v in f.verts]); n.smooth = True
            for l in n.loops: l[s.uv].uv = cell(c)
        b.free()

    def box(s, c, d, col, bevel=.015, rot=None):
        b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
        for v in b.verts: v.co = Vector((v.co.x * d[0], v.co.y * d[1], v.co.z * d[2]))
        m = Matrix.Translation(c)
        if rot: m = m @ R(rot[1], rot[0])
        s.put(b, col, m, min(bevel, min(d) * .35))

    def cyl(s, c, r, h, col, r2=None, n=10, axis='Z', bevel=.008, rot=None):
        b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h)
        m = Matrix.Translation(c)
        if rot: m = m @ R(rot[1], rot[0])
        s.put(b, col, m @ {'Z': Matrix(), 'Y': R(90, 'X'), 'X': R(90, 'Y')}[axis], bevel)

    def ball(s, c, r, col, sub=2, jag=0.0, rot=None, pick=None):
        b = bmesh.new(); bmesh.ops.create_icosphere(b, subdivisions=sub, radius=1); r = r if isinstance(r, tuple) else (r, r, r)
        for v in b.verts: k = 1 + random.uniform(-jag, jag); v.co = Vector((v.co.x * r[0] * k, v.co.y * r[1] * k, v.co.z * r[2] * k))
        m = Matrix.Translation(c)
        if rot: m = m @ R(rot[1], rot[0])
        s.put(b, col, m, pick=pick)

    def rod(s, a, b_, r, col, r2=None, n=6):
        a, b_ = Vector(a), Vector(b_); d = b_ - a; b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=d.length)
        s.put(b, col, Matrix.Translation((a + b_) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4())

    def loft(s, rings, col, n=10, pick=None):
        """(중심, 가로 반지름, 세로 반지름, 기울기)인 단면을 이어 몸통을 만든다. 단면은 Y축을 바라본다"""
        b = bmesh.new(); rows = []
        for c, rx, rz, tilt in rings:
            t = R(tilt, 'X'); rows.append([b.verts.new(Vector(c) + t @ Vector((math.cos(i * math.tau / n + math.pi / n) * rx, 0, math.sin(i * math.tau / n + math.pi / n) * rz))) for i in range(n)])
        for p, q in zip(rows, rows[1:]): [b.faces.new((p[i], q[i], q[(i + 1) % n], p[(i + 1) % n])) for i in range(n)]
        b.faces.new(rows[0]); b.faces.new(rows[-1][::-1]); s.put(b, col, pick=pick)

    def prism(s, pts, x, th, col):
        """YZ 평면의 도형을 좌우로 두껍게"""
        b = bmesh.new(); a = [b.verts.new((x - th / 2, y, z)) for y, z in pts]; c = [b.verts.new((x + th / 2, y, z)) for y, z in pts]; n = len(pts)
        b.faces.new(a); b.faces.new(c[::-1]); [b.faces.new((a[i], c[i], c[(i + 1) % n], a[(i + 1) % n])) for i in range(n)]; bmesh.ops.triangulate(b, faces=[f for f in b.faces if len(f.verts) > 4]); s.put(b, col)

    def make(s, name, sharp=22):
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); me.materials.append(MAT); me.set_sharp_from_angle(angle=math.radians(sharp))
        o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); print(name, sum(len(f.vertices) - 2 for f in me.polygons)); return o

R3 = random.uniform; V = Vector
def shell(k, rings, col, n=16, a0=0.0, a1=math.tau, thick=.012, pick=None):
    """(높이, 가로 반지름, 앞뒤 반지름, 앞뒤 치우침)을 이은 얇은 천. a0~a1만 두르며 각도 0이 앞(-Y)이다"""
    full = a1 - a0 > 6.28; m = n if full else n + 1; b = bmesh.new(); sides = []
    for d in (0, thick): sides.append([[b.verts.new((math.sin(a0 + (a1 - a0) * i / n) * (rx - d), cy - math.cos(a0 + (a1 - a0) * i / n) * (ry - d), z)) for i in range(m)] for z, rx, ry, cy in rings])
    for g, flip in zip(sides, (0, 1)):
        for p, q in zip(g, g[1:]):
            for i in range(m if full else m - 1): f = [p[i], p[(i + 1) % m], q[(i + 1) % m], q[i]]; b.faces.new(f[::-1] if flip else f)
    for r in (0, -1):
        for i in range(m if full else m - 1): f = [sides[0][r][i], sides[1][r][i], sides[1][r][(i + 1) % m], sides[0][r][(i + 1) % m]]; b.faces.new(f if r == 0 else f[::-1])
    if not full:
        for i in (0, -1):
            for j in range(len(rings) - 1): f = [sides[0][j][i], sides[0][j + 1][i], sides[1][j + 1][i], sides[1][j][i]]; b.faces.new(f if i == 0 else f[::-1])
    k.put(b, col, pick=pick)


# ---------- 단소살인마의 차림 (BoardPlayer 크기) ----------
# 파란 모자, 선글라스, 검은 조끼와 긴팔. 살이 보이는 곳은 게임 캐릭터의 몸 그대로 둔다.
def wrap(k, col, a0, a1, top, low, rx, ry, thick=.012, n=20, cy=-.012):
    """머리를 감싸는 띠. 각도마다 위와 아래 높이가 다르다. 각도 0이 앞(-Y)이다"""
    b = bmesh.new(); rows = []
    for i in range(n + 1):
        a = a0 + (a1 - a0) * i / n; p = lambda r, z: b.verts.new((math.sin(a) * (rx + r), cy - math.cos(a) * (ry + r), z)); rows.append((p(0, low(a)), p(thick, low(a)), p(thick, top(a)), p(0, top(a))))
    for p, q in zip(rows, rows[1:]): [b.faces.new((p[i], q[i], q[(i + 1) % 4], p[(i + 1) % 4])) for i in range(4)]
    b.faces.new(rows[0]); b.faces.new(rows[-1][::-1]); k.put(b, col)

k = Kit(); k.x = Matrix.Translation((0, 0, .016))      # 모자: 여섯 조각을 이은 둥근 머리와 앞으로 길게 휜 챙. 눌러썼다
dome = [(.968, .233, .214, -.012), (1.02, .229, .209, -.012), (1.07, .207, .189, -.011), (1.112, .166, .152, -.010), (1.143, .104, .096, -.010), (1.156, .034, .032, -.010)]
shell(k, dome, 'blue', 24, thick=.014); k.ball((0, -.010, 1.158), (.024, .024, .013), 'blue2', 2)
for i in range(6):
    a = math.pi / 6 + i * math.pi / 3; p = [V((math.sin(a) * (rx + .001), cy - math.cos(a) * (ry + .001), z)) for z, rx, ry, cy in dome]; [k.rod(u, v, .0045, 'blue2', n=4) for u, v in zip(p, p[1:])]
wrap(k, 'blue2', -math.pi, math.pi, lambda a: .990, lambda a: .962, .231, .212, .006, 28)
b = bmesh.new(); up, dn = [], []; nu, nv = 14, 5
for j in range(nv + 1):
    v = j / nv; ru, rd = [], []
    for i in range(nu + 1):
        u = i / nu * 2 - 1; a = u * 1.12; x = math.sin(a) * (.228 + .006 * v); y = -.012 - math.cos(a) * .210 - .185 * v * (1 - abs(u) ** 2.6) ; z = .990 - .012 * v - .045 * u * u * (.3 + .7 * v)
        ru.append(b.verts.new((x, y, z))); rd.append(b.verts.new((x, y, z - .014)))
    up.append(ru); dn.append(rd)
for j in range(nv):
    for i in range(nu): b.faces.new((up[j][i], up[j][i + 1], up[j + 1][i + 1], up[j + 1][i])); b.faces.new((dn[j][i], dn[j + 1][i], dn[j + 1][i + 1], dn[j][i + 1]))
for i in range(nu): b.faces.new((up[nv][i], up[nv][i + 1], dn[nv][i + 1], dn[nv][i])); b.faces.new((up[0][i], dn[0][i], dn[0][i + 1], up[0][i + 1]))
for i in (0, nu): [b.faces.new((up[j][i], up[j + 1][i], dn[j + 1][i], dn[j][i])) for j in range(nv)]
k.put(b, 'blue', pick=lambda f: 'blue3' if f.normal.z < -.5 else 'blue'); k.make('Wear_Cap', 40)

top = lambda a: .952 - .012 * min(1, abs(a) / 1.3) - (.020 * max(0, abs(a) - 1.2)); low = lambda a: (.846 + .042 * math.exp(-(a / .13) ** 2) + .030 * max(0, abs(a) - .75) ** 1.5) if abs(a) < 1.28 else .911
k = Kit()      # 옆까지 감싸는 선글라스
wrap(k, 'black', -1.28, 1.28, top, low, .219, .204, .016, 32)
for s in (-1, 1): wrap(k, 'black', s * 1.24, s * 2.0, lambda a: .938, lambda a: .911, .222, .200, .010, 8)
for s in (-1, 1):      # 렌즈에 비친 빛
    for a, w in ((.30, .030), (.375, .012)): p = [V((math.sin(s * .5 + q) * .2445, -.012 - math.cos(s * .5 + q) * .2295, z)) for q, z in ((a - .30 - w, .876), (a - .30 + w, .876), (a - .22 + w, .930), (a - .22 - w, .930))]; b = bmesh.new(); b.faces.new([b.verts.new(v) for v in p]); k.put(b, 'steel'); b = bmesh.new(); b.faces.new([b.verts.new(v) for v in p[::-1]]); k.put(b, 'steel')
k.make('Wear_Shades', 40)
k = Kit()      # 렌즈: 화나면 붉게 달아오른다
for s in (-1, 1): wrap(k, 'black', s * .10, s * 1.14, lambda a: top(a) - .011, lambda a: low(a) + .010, .2345, .2195, .006, 14)
k.make('Glow_Eyes', 40)

k = Kit()      # 조끼: 세운 깃, 지퍼, 주머니
body = [(.368, .194, .172, 0), (.40, .200, .180, 0), (.47, .198, .180, 0), (.56, .190, .162, 0), (.63, .176, .136, 0), (.685, .132, .108, 0), (.712, .100, .092, 0)]
shell(k, body, 'vest', 24, thick=.02); shell(k, [(.360, .199, .177, 0), (.388, .203, .182, 0)], 'vest2', 24, thick=.02)
shell(k, [(.685, .118, .104, 0), (.712, .150, .146, 0), (.738, .184, .178, 0)], 'vest', 18, .32, math.tau - .32, .016, lambda f: 'vest2' if f.calc_center_median().z > .728 else 'vest')
front = [V((0, -ry - .003, z)) for z, rx, ry, cy in body]; [k.rod(p, q, .0085, 'steel2', n=6) for p, q in zip(front, front[1:])]; k.box((0, -.140, .655), (.016, .012, .034), 'steel3', .003)
for s in (-1, 1):
    at = lambda a, z, r=.003: V((math.sin(a) * (.199 + r), -math.cos(a) * (.180 + r), z)); [k.rod(p, q, .0055, 'vest2', n=4) for p, q in ((at(s * .62, .505), at(s * .78, .415)), (at(s * .655, .507), at(s * .815, .417)))]
    seam = [V((s * .072, -.107, .69)), V((s * .092, -.128, .63)), V((s * .098, -.148, .56))]; [k.rod(p, q, .0045, 'vest2', n=4) for p, q in zip(seam, seam[1:])]
k.make('Wear_Vest', 40)

k = Kit(); shell(k, [(.405, .186, .160, 0), (.33, .186, .158, 0), (.265, .170, .128, 0), (.225, .120, .088, 0)], 'pants', 20, thick=.02); k.make('Wear_Hips', 40)
for s, t in ((1, 'L'), (-1, 'R')):      # 긴팔, 바지, 운동화. 기본자세에 맞춘다
    k = Kit(); k.cyl((s * .14, 0, .545), .066, .19, 'sleeve', .078, 14, bevel=0); k.ball((s * .14, 0, .632), (.080, .078, .060), 'sleeve', 2); k.make('Wear_Arm' + t, 40)
    k = Kit(); k.cyl((s * .14, 0, .395), .067, .16, 'sleeve', .066, 14, bevel=0); k.ball((s * .14, 0, .470), (.067, .067, .05), 'sleeve', 2); k.cyl((s * .14, 0, .318), .071, .026, 'vest2', n=14, bevel=.004); k.make('Wear_Sleeve' + t, 40)
    k = Kit(); k.cyl((s * .08, 0, .275), .078, .17, 'pants', .084, 14, bevel=0); k.ball((s * .08, 0, .345), (.086, .092, .06), 'pants', 2); k.make('Wear_Thigh' + t, 40)
    k = Kit(); k.cyl((s * .08, 0, .135), .083, .15, 'pants', .077, 14, bevel=0); k.ball((s * .08, 0, .208), (.078, .078, .05), 'pants', 2); k.cyl((s * .08, 0, .068), .086, .022, 'vest2', n=14, bevel=.004); k.make('Wear_Shin' + t, 40)
    k = Kit(); k.ball((s * .08, -.034, .050), (.090, .122, .056), 'vest', 3); k.ball((s * .08, -.034, .018), (.095, .128, .020), 'steel3', 3); [k.rod((s * .08 - .036, y, z), (s * .08 + .036, y, z), .007, 'steel3', n=5) for y, z in ((-.082, .100), (-.108, .088))]; k.make('Wear_Shoe' + t, 40)

# ---------- 무기. 원점이 손이고 +Z로 뻗는다 ----------
k = Kit(); k.rod((0, 0, -.13), (0, 0, .47), .026, 'bamboo', .024, 10)
for z in (-.13, -.02, .10, .235, .37, .47): k.cyl((0, 0, z), .031, .016, 'bamboo2', n=10, bevel=0)
for z in (.055, .15, .20, .29, .335): k.cyl((0, -.0225, z), .0095, .012, 'hole', n=8, axis='Y', bevel=0)
k.cyl((0, 0, -.142), .021, .01, 'hole', n=10, bevel=0); k.make('Danso')
k = Kit(); q = [V((math.cos(a) * .055, math.sin(a) * .105, 0)) for a in (i * math.tau / 10 for i in range(10))]; [k.rod(q[i], q[(i + 1) % 10], .024, 'steel', n=6) for i in range(10)]; k.make('ChainLink', 40)      # 쌍절곤을 잇는 사슬 고리
k = Kit(); k.rod((0, 0, -.15), (0, 0, .46), .017, 'steel', n=8); k.cyl((0, 0, .47), .030, .05, 'steel2', n=8); k.cyl((0, 0, -.155), .024, .03, 'steel2', n=8); k.cyl((0, 0, 0), .021, .13, 'red', n=8, bevel=0)      # 전철 손잡이 봉과 매달린 손잡이
k.box((0, 0, .36), (.045, .045, .05), 'yellow', .006); k.rod((0, .02, .36), (0, .055, .345), .009, 'dark', n=5); p = [V((0, .105 + math.cos(a) * .05, .335 + math.sin(a) * .05)) for a in (i * math.tau / 10 for i in range(10))]; [k.rod(p[i], p[(i + 1) % 10], .011, 'white', n=5) for i in range(10)]; k.make('Pole')
k = Kit(); k.cyl((0, 0, .045), .034, .09, 'green', .030, 8, bevel=.006); k.cyl((0, 0, .10), .014, .03, 'white', n=8); k.box((0, -.032, .045), (.036, .008, .012), 'white', 0); k.box((0, -.032, .045), (.012, .008, .036), 'white', 0); k.make('Flask')

# ---------- 공격 ----------
k = Kit()      # 날아가는 음표
k.ball((-.11, 0, -.14), (.13, .085, .10), 'red', 2, rot=('Y', -20)); k.ball((.21, 0, -.08), (.13, .085, .10), 'red', 2, rot=('Y', -20)); k.rod((0, 0, -.12), (0, 0, .30), .027, 'red', n=6); k.rod((.32, 0, -.06), (.32, 0, .36), .027, 'red', n=6); k.box((.16, 0, .33), (.36, .06, .10), 'red', .01, ('Y', -10)); k.make('Glow_Note')

# ---------- 승강장 ----------
k = Kit(); S = 1.5      # 바닥: 깨지고 뒤틀린 판. 싸우는 원 안은 평평하게 둔다
for i in range(-13, 14):
    for j in range(-13, 14):
        x, y = i * S, j * S; r = math.hypot(x, y)
        if r > 19 or abs(x) < 1.6 and True: continue
        flat = r < 12.6; h = 0 if flat else R3(-.10, .14) * min(1, (r - 12.6) / 2); edge = abs(abs(x) - 3) < .1
        c = 'yellow' if edge and random.random() < .86 else random.choice(('concrete', 'concrete', 'concrete2', 'concrete3', 'concrete'))
        k.box((x, y, h - .15 - R3(0, .012)), (S - .035, S - .035, .30), c, .02, None if flat else ('X', R3(-5, 5)))
        if edge and c == 'yellow': [k.cyl((x + a, y + b_, h + .004), .10, .022, 'yellow2', n=6, bevel=0) for a in (-.45, 0, .45) for b_ in (-.45, 0, .45)]
        elif r < 15 and random.random() < .22: p = V((x + R3(-.6, .6), y + R3(-.6, .6), h + .002)); d = V((R3(-1, 1), R3(-1, 1), 0)).normalized(); [k.rod(p + d * t * .35, p + d * (t + 1) * .35 + V((R3(-.12, .12), R3(-.12, .12), 0)), .012, 'concrete4', n=3) for t in range(3)]
for i in range(-26, 27):      # 가운데를 지나는 선로. 걸려 넘어질 것처럼 보이지 않게 낮게 묻는다
    y = i * .75
    if abs(y) > 18.5: continue
    k.box((0, y, -.10), (4.6, .74, .16), random.choice(('gravel', 'gravel2')), .01); k.box((0, y, -.03), (2.4, .26, .09), random.choice(('wood', 'wood2')), .012, ('Z', R3(-2, 2)))
for x in (-.78, .78): k.box((x, 0, .03), (.09, 37, .08), 'steel2', .01); k.box((x, 0, .072), (.055, 37, .012), 'steel3', 0)
k.make('Arena_Floor')
k = Kit(); n = 24      # 벽: 타일을 두른 원형 승강장. 무너진 자리에는 전동차가 박힌다
for i in range(n):
    a = (i + .5) * math.tau / n; m = Matrix.Rotation(a, 4, 'Z') @ Matrix.Translation((0, 17.2, 0)); w = 2 * 17.2 * math.tan(math.pi / n) + .05; k.x = m
    if i in (0, 23, 11, 12): continue
    k.box((0, .25, 1.2), (w, .5, 2.6), 'tile4', .02); k.box((0, -.02, 2.58), (w, .16, .16), 'stripe', .01); k.box((0, .2, 6.3), (w, .5, 7.4), 'dark', .02)
    for u in range(6):
        for v in range(3):
            if random.random() < .90: k.box((-w / 2 + (u + .5) * w / 6, -.03, 2.98 + v * .74), (w / 6 - .035, .10, .70), random.choice(('tile', 'tile', 'tile2', 'tile3')), .012)
    if i % 2 == 0:
        k.box((-w / 2, -.35, 4.6), (.75, .9, 9.6), 'dark2', .05); k.box((-w / 2, -.84, 1.3), (.80, .10, 2.4), 'yellow', .01); [k.box((-w / 2, -.90, .4 + q * .55), (.80, .03, .22), 'black', 0, ('Y', 0)) for q in range(4)]
    if i in (4, 8, 16, 20): k.box((0, -.10, 5.95), (3.2, .12, 1.0), 'navy', .03); k.box((0, -.17, 5.62), (3.0, .04, .14), 'stripe', 0); [k.cyl((x, -.18, 5.62), .13, .05, 'white', n=12, axis='Y', bevel=0) for x in (-1.1, 0, 1.1)]; k.cyl((-1.05, -.18, 6.10), .20, .05, 'red', n=14, axis='Y', bevel=0)
k.x = Matrix(); k.make('Arena_Wall')
k = Kit()      # 천장: 갈비뼈처럼 남은 보와 달빛이 드는 구멍
for i in range(12):
    a = i * math.tau / 12; k.x = Matrix.Rotation(a, 4, 'Z'); broken = i in (1, 2, 5, 9); p = [V((0, -17.0 * math.cos(t), 9.2 + 5.6 * math.sin(t))) for t in (j / 8 * math.pi / 2 * (.55 if broken else .84) for j in range(9))]; [k.rod(p[j], p[j + 1], .30, 'dark2', n=4) for j in range(8)]
for t, r in ((.18, .26), (.50, .22), (.86, .20)):
    ring = [V((math.sin(i * math.tau / 24) * 17 * math.cos(t), -math.cos(i * math.tau / 24) * 17 * math.cos(t), 9.2 + 5.6 * math.sin(t))) for i in range(24)]; k.x = Matrix(); [k.rod(ring[i], ring[(i + 1) % 24], r * .7, 'dark2', n=4) for i in range(24) if not (t > .4 and i in (2, 3, 4, 10, 17, 18))]
b = bmesh.new(); rows = [[b.verts.new((math.sin(i * math.tau / 24) * 17.4 * math.cos(t), -math.cos(i * math.tau / 24) * 17.4 * math.cos(t), 9.4 + 6 * math.sin(t))) for i in range(24)] for t in (0, .3, .6, .9, 1.12)]
for j in range(4):
    for i in range(24):
        if j >= 2 and random.random() < (.30 if j == 2 else .55): continue
        b.faces.new((rows[j][i], rows[j + 1][i], rows[j + 1][(i + 1) % 24], rows[j][(i + 1) % 24]))
k.put(b, 'dark2', pick=lambda f: random.choice(('dark2', 'concrete4', 'dark2'))); k.make('Arena_Dome')

def car(k, torn):
    """길이 13, 너비 3, 높이 3.3인 전동차. 앞(-Y)이 뜯겨 속이 보인다"""
    L = 13.0; k.box((0, 0, .55), (2.9, L, .22), 'dark', .03); k.box((0, 0, 3.55), (2.7, L, .16), 'train2', .05)
    for s in (-1, 1):
        k.box((s * 1.45, 0, 1.12), (.12, L, 1.0), 'train', .02); k.box((s * 1.45, 0, 3.12), (.12, L, .74), 'train', .02); k.box((s * 1.52, 0, 1.30), (.03, L, .30), 'stripe', 0); k.box((s * 1.52, 0, 1.06), (.03, L, .08), 'yellow', 0); k.box((s * 1.28, 0, 3.52), (.36, L, .14), 'train2', .04)
        for i in range(9):
            y = -L / 2 + (i + .5) * L / 9; door = i % 3 == 1
            if door: k.box((s * 1.50, y, 1.72), (.08, 1.30, 2.3), 'steel', .02); [k.box((s * 1.545, y + q * .32, 2.05), (.02, .42, .95), 'glass2', .01) for q in (-1, 1)]; k.box((s * 1.555, y, 1.72), (.02, .03, 2.3), 'dark', 0)
            else: k.box((s * 1.44, y - .70, 2.18), (.12, .10, 1.2), 'train', .01); k.box((s * 1.44, y + .70, 2.18), (.12, .10, 1.2), 'train', .01); random.random() < .55 and k.box((s * 1.45, y, 2.18), (.03, 1.32, 1.16), 'glass', 0); k.box((s * 1.10, y, 1.0), (.50, 1.36, .12), 'seat', .03); k.box((s * 1.33, y, 1.36), (.10, 1.36, .62), 'seat', .03)
        for i in range(12): y = -L / 2 + (i + .6) * L / 12; k.rod((s * .75, y, 3.45), (s * .75 + R3(-.12, .12), y + R3(-.1, .1), 3.02), .018, 'yellow', n=4); k.cyl((s * .75, y, 2.94), .09, .03, 'white', n=8, axis='Y', bevel=0)
        k.rod((s * .75, -L / 2, 3.45), (s * .75, L / 2, 3.45), .03, 'steel3', n=6)
    k.box((0, L / 2, 2.05), (2.9, .14, 3.1), 'train', .05); k.box((0, L / 2 + .08, 2.55), (2.3, .04, 1.1), 'glass', .02); k.box((0, L / 2 + .08, 1.35), (2.9, .04, .34), 'stripe', 0); [k.cyl((s * .95, L / 2 + .10, .95), .17, .06, 'lamp', n=10, axis='Y', bevel=0) for s in (-1, 1)]
    for i in range(18):      # 뜯긴 끝
        a = i / 18 * math.tau; p = V((math.cos(a) * 1.45, -L / 2, 2.05 + math.sin(a) * 1.5)); p.x = max(-1.45, min(1.45, p.x * 1.25)); p.z = max(.6, min(3.5, 2.05 + (p.z - 2.05) * 1.25)); q = p + V((math.cos(a) * R3(.1, .6), -R3(.3, 1.1), math.sin(a) * R3(.1, .6))); k.prism([(0, -.18), (0, .18), (-1, 0)], 0, .03, 'steel2') if False else k.rod(p, q, .16, random.choice(('train2', 'steel2', 'rust')), .01, 4)
    for s in (-1, 1):
        for y in (-3.9, 3.9): k.box((0, y, .28), (2.0, 2.1, .36), 'dark2', .04); [k.cyl((s * .85, y + q, .30), .38, .14, 'steel2', n=14, axis='X') for q in (-.7, .7)]


k = Kit(); car(k, 1); k.make('Train')
def rubble(k, n, w, h):
    for i in range(n): r = R3(.2, .75) * (1 - i / n * .4); p = (R3(-w, w), R3(-w * .7, w * .7), R3(0, h) * (1 - i / n)); k.ball(p, (r, r * R3(.6, 1), r * R3(.5, .9)), random.choice(('concrete', 'concrete2', 'concrete4', 'tile2')), 1, .22)
    for i in range(n // 3): p = V((R3(-w, w), R3(-w * .6, w * .6), .1)); k.rod(p, p + V((R3(-.8, .8), R3(-.8, .8), R3(.7, 1.7))), .035, 'rust', n=5)
    for i in range(n // 3): k.box((R3(-w, w), R3(-w * .7, w * .7), R3(.1, h)), (R3(.5, 1.2), R3(.4, .8), .12), random.choice(('tile', 'concrete3', 'train2')), .02, (random.choice('XY'), R3(-50, 50)))


k = Kit(); rubble(k, 16, 1.7, 1.1); k.make('Rubble_A', 14)
k = Kit(); rubble(k, 10, 1.0, .6); k.make('Rubble_B', 14)
k = Kit(); k.box((0, 0, .46), (2.1, .55, .08), 'seat', .03); [k.box((x, 0, .22), (.10, .45, .44), 'steel2', .02) for x in (-.8, .8)]; k.box((0, .27, .78), (2.1, .07, .42), 'seat', .03); k.make('Bench')
k = Kit(); k.box((0, 0, 1.0), (1.1, .75, 2.0), 'red', .05); k.box((0, -.39, 1.25), (.85, .04, 1.1), 'glass', .02); [k.cyl((-.3 + x * .2, -.41, .92 + y * .36), .065, .22, c, n=8, bevel=0) for y in range(3) for x, c in enumerate(('green', 'yellow', 'white', 'seat'))]; k.box((.1, -.39, .38), (.6, .04, .22), 'black', .01); k.make('Vending')
k = Kit(); k.box((0, 0, 0), (2.4, .22, .12), 'dark2', .02); k.rod((-1.0, 0, 0), (-1.0, 0, 2.2), .012, 'black', n=3); k.make('LampCase')
k = Kit(); k.rod((-1.1, 0, -.09), (1.1, 0, -.09), .05, 'lamp', n=8); k.make('Glow_Tube')

names = [o.name for o in sc.objects]
for o in list(sc.objects):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, o.name + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False)

prev = os.environ.get('BOSS_PREVIEW')
if prev:
    MAT.use_nodes = True; tx = MAT.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = im; tx.interpolation = 'Closest'; MAT.node_tree.links.new(tx.outputs[0], next(n for n in MAT.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'])
    with bpy.data.libraries.load(os.path.join(HERE, '../../BoardPlayer/Source~/BoardPlayer.blend')) as (src, dst): dst.objects = ['Player']
    pl = dst.objects[0]; sc.collection.objects.link(pl); pl.modifiers.clear(); pl.parent = None
    where = {'Danso': (.9, 0, .3), 'Pole': (1.25, 0, .3), 'Flask': (1.5, 0, .3), 'Glow_Note': (1.9, 0, .5), 'Rubble_A': (60, 0, 0), 'Rubble_B': (64, 0, 0), 'Bench': (67, 0, 0), 'Vending': (69.5, 0, 0), 'LampCase': (72, 0, 1), 'Glow_Tube': (72, 0, 1), 'Train': (50, 0, 0)}
    for o in sc.objects:
        if o.name in where: o.location = where[o.name]
        elif o.name.startswith('Arena'): o.location = (200, 0, 0)
    for rot, p in (((50, 0, -30), 3.2), ((60, 0, 150), 1.0)): l = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); l.data.energy = p; l.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(l)
    sc.world = bpy.data.worlds.new('World'); sc.world.use_nodes = True; bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.45, .5, .6, 1)
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_end = 500; sc.view_settings.view_transform = 'Standard'
    for e in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try: sc.render.engine = e; break
        except TypeError: pass
    for n, loc, tgt, lens in (('boss_f', (-.7, -2.3, .75), (0, 0, .62), 50), ('boss_b', (.9, 2.3, 1.2), (0, 0, .6), 50), ('items', (1.35, -2.2, .7), (1.35, 0, .45), 50), ('props', (59, -14, 6), (63, 0, 1), 32), ('train', (44, -14, 5), (50, -2, 1.8), 32), ('arena', (200, -9, 3.2), (200, 6, 3.2), 20)):
        cam.location = loc; cam.rotation_euler = (V(tgt) - V(loc)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; sc.render.resolution_x, sc.render.resolution_y = 800, 560; sc.render.filepath = os.path.join(prev, n + '.png'); bpy.ops.render.render(write_still=True)
print('PROPS OK', names)

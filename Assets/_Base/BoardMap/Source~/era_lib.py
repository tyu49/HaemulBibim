# 시대별 맵 공용 생성기. build_steam.py / build_modern.py 가 exec 로 불러 쓴다.
# 실행: blender -b --factory-startup -P build_steam.py -- <프로젝트 루트>
# 좌표: x 오른쪽, y 위, z 북쪽(화면 안쪽). 건물 정면은 +z 이고 yaw 180 이면 카메라를 본다.
import bpy, bmesh, math, random, sys, os
import numpy as np
from mathutils import Vector

ROOT = sys.argv[sys.argv.index('--') + 1]
KIT = ROOT + '/Assets/_Member/Latte_Lover/BoardIsland/'
BASE = ROOT + '/Assets/_Base/BoardMap/'
OUT = BASE + 'Models/' + ERA + '/'
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene

# ---------- 팔레트: 원본 색표에서 칸별로 색만 바꾼 텍스처 ----------
def palette(src, dst, cells, n, glow=()):   # glow: 스스로 빛나는 칸. 나머지가 검은 _Glow 텍스처를 따로 저장한다
    im = bpy.data.images.load(src); w, h = im.size; px = np.array(im.pixels[:]).reshape(h, w, 4)
    for (c, r), hexv in cells.items():
        rgb = [int(hexv[i:i + 2], 16) / 255 for i in (0, 2, 4)]
        px[int(r * h / n):int((r + 1) * h / n), int(c * w / n):int((c + 1) * w / n), :3] = rgb
    o = bpy.data.images.new(os.path.basename(dst), w, h); o.pixels = px.ravel().tolist(); o.filepath_raw = dst; o.file_format = 'PNG'; o.save()
    if glow:
        gx = np.zeros_like(px); gx[:, :, 3] = 1
        for c, r in glow: a = (slice(int(r * h / n), int((r + 1) * h / n)), slice(int(c * w / n), int((c + 1) * w / n)), slice(0, 3)); gx[a] = px[a]
        o = bpy.data.images.new('Glow', w, h); o.pixels = gx.ravel().tolist(); o.filepath_raw = dst[:-4] + '_Glow.png'; o.file_format = 'PNG'; o.save()
    return dst

def rows_to_cells(text): return {(c, r): v for r, line in enumerate(text.strip().split('\n')) for c, v in enumerate(line.split())}

def mat(n, p):
    m = bpy.data.materials.new(n); m.use_nodes = True
    b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED')
    t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(p); m.node_tree.links.new(t.outputs[0], b.inputs['Base Color']); return m

TOWN = mat('BoardTown_Palette', palette(KIT + 'BoardTownKit/BoardTown_Palette.png', OUT + ERA + '_Town.png', rows_to_cells(TOWN_CELLS), 8, globals().get('TOWN_GLOW', ())))
ISL = mat('BoardIsland_Palette', palette(KIT + 'BoardIsland_Palette.png', OUT + ERA + '_Island.png', rows_to_cells(ISLAND_CELLS), 4, globals().get('ISLAND_GLOW', ())))
HOLO = bpy.data.materials.new('BoardHolo')   # 반투명 홀로그램. Unity에서 맵 전용 재질로 바꿔 끼운다
T = lambda c, r: (0, ((c + .5) / 8, (r + .5) / 8))
I = lambda c, r: (1, ((c + .5) / 4, (r + .5) / 4))
X = lambda c, r: (2, ((c + .5) / 8, (r + .5) / 8))   # 색은 T와 같고 재질만 홀로그램
CREAM = T(1, 0); STONE = T(6, 0); WALK = T(4, 0); KERB = T(5, 0); ASPH = T(7, 0); TAN = T(2, 0); TAN2 = T(3, 0); DARK = T(2, 1); DARK2 = T(3, 1); WHITE = T(2, 7)
WOOD = T(5, 4); WOOD2 = T(6, 4); WOOD3 = T(7, 4); TEAL = T(5, 2); TEAL2 = T(4, 2); TEAL3 = T(6, 2); CORAL = T(3, 6); GOLD = T(4, 6); GREY = T(6, 6)
RED1 = T(2, 3); RED2 = T(3, 3); RED3 = T(4, 3); RED4 = T(6, 3); YEL = T(4, 4); YEL2 = T(2, 4); LEAF = T(5, 6); LEAF2 = T(3, 5); LEAF3 = T(5, 5); STEEL = T(1, 7); STEEL2 = T(4, 7)
GLASS = [T(4, 1), T(5, 1), T(6, 1), T(7, 1)]; ROCKS = [I(0, 2), I(1, 2), I(2, 2), I(3, 2), I(0, 3), I(3, 3)]
rnd = random.random; pick = random.choice; uni = random.uniform

class M:
    def __init__(s, n): s.n = n; s.v = []; s.f = []
    def face(s, pts, c): b = len(s.v); s.v += pts; s.f.append((list(range(b, b + len(pts))), c))
    def solid(s, vs, fs):
        b = len(s.v); s.v += vs
        for idx, c in fs: s.f.append(([b + i for i in idx], c))
    def box(s, cx, cy, cz, sx, sy, sz, c, top=None, taper=0):
        x, y, z = sx / 2, sy / 2, sz / 2; t = 1 - taper
        vs = [(cx + a * x * (t if b > 0 else 1), cy + b * y, cz + d * z * (t if b > 0 else 1)) for b in (-1, 1) for a, d in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        s.solid(vs, [((0, 1, 2, 3), c), ((4, 5, 6, 7), top or c)] + [((i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i), c) for i in range(4)])
    def cyl(s, cx, y0, y1, cz, r0, r1, n, c, top=None):
        vs = [(cx + r * math.cos(2 * math.pi * (i + .5) / n), y, cz + r * math.sin(2 * math.pi * (i + .5) / n)) for r, y in ((r0, y0), (r1, y1)) for i in range(n)]
        s.solid(vs, [(tuple(range(n)), c), (tuple(range(n, 2 * n)), top or c)] + [((i, (i + 1) % n, n + (i + 1) % n, n + i), c) for i in range(n)])
    def rod(s, a, b, r, n, c, r2=None):   # 두 점을 잇는 원기둥
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = d.orthogonal().normalized(); w = d.cross(u); r2 = r if r2 is None else r2
        vs = [tuple(p + (u * math.cos(2 * math.pi * i / n) + w * math.sin(2 * math.pi * i / n)) * q) for p, q in ((a, r), (b, r2)) for i in range(n)]
        s.solid(vs, [(tuple(range(n)), c), (tuple(range(n, 2 * n)), c)] + [((i, (i + 1) % n, n + (i + 1) % n, n + i), c) for i in range(n)])
    def prism(s, prof, x0, x1, c, topc=None, topi=()):   # prof: (z,y), x 방향으로 민다
        n = len(prof); vs = [(x, y, z) for x in (x0, x1) for z, y in prof]
        s.solid(vs, [(tuple(range(n)), c), (tuple(range(n, 2 * n)), c)] + [((i, (i + 1) % n, n + (i + 1) % n, n + i), topc if i in topi else c) for i in range(n)])
    def slab(s, prof, z0, z1, c, side=None):   # prof: (x,y), z 방향으로 민다
        n = len(prof); vs = [(x, y, z) for z in (z0, z1) for x, y in prof]
        s.solid(vs, [(tuple(range(n)), c), (tuple(range(n, 2 * n)), c)] + [((i, (i + 1) % n, n + (i + 1) % n, n + i), side or c) for i in range(n)])
    def ico(s, cx, cy, cz, rx, ry, rz, c, j=0, sub=1):
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1); bm.verts.ensure_lookup_table(); vs = []
        for v in bm.verts: k = 1 + uni(-j, j); vs.append((cx + v.co.x * rx * k, cy + v.co.z * ry * k, cz + v.co.y * rz * k))
        s.solid(vs, [(tuple(v.index for v in f.verts), c if not isinstance(c, list) else pick(c)) for f in bm.faces]); bm.free()
    def gable(s, cx, y, cz, w, h, d, c, wall=None, over=.25):   # 박공지붕, 용마루는 x 방향
        s.prism([(cz - d / 2 - over, y), (cz + d / 2 + over, y), (cz, y + h)], cx - w / 2 - over, cx + w / 2 + over, c)
        s.prism([(cz - d / 2, y - .01), (cz + d / 2, y - .01), (cz, y + h - .16)], cx - w / 2 - over - .02, cx + w / 2 + over + .02, wall or c)
    def gable_z(s, cx, y, cz, w, h, d, c, wall=None, over=.25):   # 박공지붕, 용마루는 z 방향(정면이 삼각형)
        s.slab([(cx - w / 2 - over, y), (cx + w / 2 + over, y), (cx, y + h)], cz - d / 2 - over, cz + d / 2 + over, c)
        s.slab([(cx - w / 2, y - .01), (cx + w / 2, y - .01), (cx, y + h - .16)], cz - d / 2 - over - .02, cz + d / 2 + over + .02, wall or c)
    def windows(s, cx, z, y0, cols, rows, dx, dy, w, h, c, frame=None, z2=None):
        for i in range(cols):
            for j in range(rows):
                x = cx + (i - (cols - 1) / 2) * dx; y = y0 + j * dy
                for zz, f in ((z, 1),) + (((z2, -1),) if z2 is not None else ()):
                    if frame: s.box(x, y, zz, w + .14, h + .14, .06, frame)
                    s.box(x, y, zz + .03 * f, w, h, .06, c if not isinstance(c, list) else c[(i * 2 + j) % len(c)])
    def make(s, open_up=False):
        me = bpy.data.meshes.new(s.n); me.from_pydata([(-x, -z, y) for x, y, z in s.v], [], [f for f, _ in s.f]); used = [0] + [k for k in (1, 2) if any(c[0] == k for _, c in s.f)]; [me.materials.append((TOWN, ISL, HOLO)[k]) for k in used]
        uv = me.uv_layers.new(name='UVMap')
        for p, (_, c) in zip(me.polygons, s.f):
            p.material_index = used.index(c[0]); p.use_smooth = False
            for l in p.loop_indices: uv.data[l].uv = c[1]
        bm = bmesh.new(); bm.from_mesh(me)
        if open_up:
            for f in bm.faces:
                if f.normal.z < 0: f.normal_flip()
        else: bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4]); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new(s.n, me); sc.collection.objects.link(o); objs.append(o); return o

objs = []; rows = []

# ---------- 그림 간판 ----------
def plate(m, poly, x, y, z, c, front=1, k=1, ext=.07):
    n = len(poly); vs = [(x + front * a * k, y + b * k, z + front * d) for d in (-.02, ext) for a, b in poly]
    m.solid(vs, [(tuple(range(n)), c), (tuple(range(n, 2 * n)), c)] + [((i, (i + 1) % n, n + (i + 1) % n, n + i), c) for i in range(n)])
def disc(r, n=14, cx=0, cy=0): return [(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
def rect(cx, cy, w, h): return [(cx - w / 2, cy - h / 2), (cx + w / 2, cy - h / 2), (cx + w / 2, cy + h / 2), (cx - w / 2, cy + h / 2)]
def star(r, r2=None, n=5): r2 = r2 or r * .42; return [((r if i % 2 == 0 else r2) * math.sin(math.pi * i / n), (r if i % 2 == 0 else r2) * math.cos(math.pi * i / n)) for i in range(2 * n)]
def arc(m, r0, r1, a0, a1, n, cx, cy, *a, **k):
    for i in range(n):
        p, q = [math.radians(a0 + (a1 - a0) * (i + e) / n) for e in (0, 1)]
        plate(m, [(cx + r * math.cos(t), cy + r * math.sin(t)) for r, t in ((r0, p), (r1, p), (r1, q), (r0, q))], *a, **k)
def gear(m, x, y, z, r, c, teeth=8, front=1, hub=None, ext=.12):
    for i in range(teeth):
        a = 2 * math.pi * i / teeth; u = (math.cos(a), math.sin(a)); w = (-u[1], u[0]); h = r * .17
        plate(m, [(u[0] * q + w[0] * e, u[1] * q + w[1] * e) for q, e in ((r * .8, -h * 1.3), (r * 1.18, -h), (r * 1.18, h), (r * .8, h * 1.3))], x, y, z, c, front, 1, ext)
    plate(m, disc(r, 16), x, y, z, c, front, 1, ext); plate(m, disc(r * .62, 14), x, y, z, hub or DARK, front, 1, ext + .02); plate(m, disc(r * .28, 10), x, y, z, c, front, 1, ext + .05)
def icon(m, kind, x, y, z, front=1, k=1):
    P = lambda poly, c, ext=.07: plate(m, poly, x, y, z, c, front, k, ext)
    if kind == 'Bank': P(disc(.37), GOLD); P(disc(.28), CREAM, .09); P(rect(0, 0, .13, .34), GOLD, .13)
    elif kind == 'Court':
        P(rect(0, -.02, .08, .66), CREAM); P(rect(0, -.34, .44, .09), CREAM); P(rect(0, .24, .84, .08), CREAM)
        for a in (-1, 1): P([(a * .36 - .21, -.1), (a * .36 + .21, -.1), (a * .36, .2)], GOLD)
    elif kind == 'School':
        for a in (-1, 1): P([(a * .02, -.28), (a * .5, -.18), (a * .5, .3), (a * .02, .2)][::a], CREAM)
    elif kind == 'Subway':
        P([(-.32, -.26), (.32, -.26), (.36, .16), (.24, .34), (-.24, .34), (-.36, .16)], CREAM); P(rect(0, .1, .5, .2), DARK, .1); P([(-.3, -.36), (.3, -.36), (.24, -.27), (-.24, -.27)], GOLD)
    elif kind == 'Loco': P(rect(.08, -.02, .62, .3), CREAM); P(rect(-.24, .14, .26, .42), CREAM); P(rect(.28, .24, .12, .26), GOLD); [P(disc(.11, 9, q, -.24), GOLD, .1) for q in (-.26, .02, .3)]
    elif kind == 'Race': arc(m, .2, .36, -60, 240, 12, 0, .02, x, y, z, GOLD, front, k); [P(rect(a * .2, -.3, .2, .1), GOLD) for a in (-1, 1)]
    elif kind == 'Bag': P([(-.36, -.4), (.36, -.4), (.29, .16), (-.29, .16)], CREAM); arc(m, .13, .19, 0, 180, 7, 0, .16, x, y, z, CREAM, front, k)
    elif kind == 'Lock': P(rect(0, -.14, .56, .42), GOLD); arc(m, .15, .24, 0, 180, 7, 0, .07, x, y, z, GOLD, front, k); P(rect(0, -.14, .09, .18), DARK, .1)
    elif kind == 'Star': P(star(.42), GOLD); P(disc(.13), CREAM, .1)
    elif kind == 'Cross': P(rect(0, 0, .24, .74), CORAL); P(rect(0, 0, .74, .24), CORAL, .072)
    elif kind == 'Dice':
        P(rect(0, 0, .72, .72), WHITE)
        for a, b in ((-.2, -.2), (.2, .2), (0, 0), (.2, -.2), (-.2, .2)): P(disc(.085, 8, a, b), CORAL, .1)
    elif kind == 'Mug': P(rect(-.06, -.04, .44, .56), GOLD); P(rect(-.06, .28, .5, .16), WHITE, .1); arc(m, .1, .17, -90, 90, 6, .16, -.04, x, y, z, GOLD, front, k)
    elif kind == 'Cup': P([(-.2, -.36), (.2, -.36), (.27, .2), (-.27, .2)], WHITE); P(rect(0, .24, .62, .1), CORAL); P(rect(0, -.08, .46, .2), CORAL, .1)
    elif kind == 'Play': P(disc(.4), CORAL); P([(-.13, -.2), (.22, 0), (-.13, .2)], WHITE, .11)
    elif kind == 'Heart': P([(0, -.36), (.38, .04), (.36, .24), (.2, .33), (0, .2), (-.2, .33), (-.36, .24), (-.38, .04)], CORAL)
    elif kind == 'Note': P(disc(.13, 9, -.16, -.22), GOLD); P(rect(-.05, .05, .07, .56), GOLD); P([(-.08, .33), (.26, .22), (.26, .06), (-.08, .17)], GOLD)
def sign(name, kind, board, w=1.9):
    m = M(name)
    for a in (-1, 1): m.box(a * w * .36, .7, 0, .12, 1.4, .12, DARK)
    m.box(0, 1.75, 0, w, .95, .18, board); m.box(0, 2.28, 0, w + .14, .12, .28, CREAM); m.box(0, 1.22, 0, w + .14, .12, .28, CREAM); icon(m, kind, 0, 1.75, .09); icon(m, kind, 0, 1.75, -.09, -1); m.make()

# ---------- 수학 ----------
G = 2.6; WY = 1.85
def ell(x, z): return math.sqrt((x / 78) ** 2 + (z / 48) ** 2)
def sm(a, b, v): t = max(0, min(1, (v - a) / (b - a))); return t * t * (3 - 2 * t)
def nz(x, z): return math.sin(x * .31 + 1.3) * math.cos(z * .27 - .4) + .5 * math.sin(x * .73 - z * .61) + .3 * math.sin(z * 1.3 + x * .9)
def obox(m, x, y, z, dx, dz, w, h, l, c, top=None):   # 진행 방향 (dx,dz)에 맞춘 상자. w=가로, l=길이
    vs = [(x + dz * a * w / 2 + dx * d * l / 2, y + b * h / 2, z - dx * a * w / 2 + dz * d * l / 2) for b in (-1, 1) for a, d in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    m.solid(vs, [((0, 1, 2, 3), c), ((4, 5, 6, 7), top or c)] + [((i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i), c) for i in range(4)])

# ---------- 경로 ----------
nodes = []; edges = []; key = {}; routes = {}
def node(x, y, z, reg, k=None):
    if k is not None and k in key: return key[k]
    nodes.append(dict(x=x, y=y, z=z, reg=reg))
    if k is not None: key[k] = len(nodes) - 1
    return len(nodes) - 1
def spline(ctrl, closed=False):
    P = [np.array(p, float) for p in ctrl]; P = [P[-1]] + P + [P[0], P[1]] if closed else [2 * P[0] - P[1]] + P + [2 * P[-1] - P[-2]]; out = []
    for i in range(1, len(P) - 2):
        a, b, c, d = P[i - 1:i + 3]; t0 = 0; t1 = t0 + np.linalg.norm(b - a) ** .5; t2 = t1 + np.linalg.norm(c - b) ** .5; t3 = t2 + np.linalg.norm(d - c) ** .5
        n = max(2, int(np.linalg.norm(c - b) / .2))
        for k in range(n):
            t = t1 + (t2 - t1) * k / n; A1 = (t1 - t) / (t1 - t0) * a + (t - t0) / (t1 - t0) * b; A2 = (t2 - t) / (t2 - t1) * b + (t - t1) / (t2 - t1) * c; A3 = (t3 - t) / (t3 - t2) * c + (t - t2) / (t3 - t2) * d
            B1 = (t2 - t) / (t2 - t0) * A1 + (t - t0) / (t2 - t0) * A2; B2 = (t3 - t) / (t3 - t1) * A2 + (t - t1) / (t3 - t1) * A3; out.append((i - 1, (t2 - t) / (t2 - t1) * B1 + (t - t1) / (t2 - t1) * B2))
    out.append((len(P) - 4, P[-2])); return out
def route(name, a, b, ctrl, style, reg, spans={}, space=3.5):   # spans: {구간 번호: 길 종류}
    pts = spline([(x, z, (c[0] if c else 0)) for x, z, *c in ctrl]); L = [0]
    for i in range(1, len(pts)): L.append(L[-1] + np.linalg.norm(pts[i][1][:2] - pts[i - 1][1][:2]))
    N = max(1, round(L[-1] / space)); seg = L[-1] / N; L = np.array(L); arr = np.array([p[1] for p in pts]); idx = np.array([p[0] for p in pts])
    at = lambda s: np.array([np.interp(s, L, arr[:, k]) for k in range(3)])
    ty = [at(k * seg)[2] for k in range(N + 1)]
    def prof(s): k = min(N - 1, int(s / seg)); f = s / seg - k; return ty[k] + (ty[k + 1] - ty[k]) * sm(.3, .7, f)
    prev = node(ctrl[0][0], G + ty[0], ctrl[0][1], reg, a)
    for k in range(1, N + 1):
        p = at(k * seg); n = node(p[0], G + ty[k], p[1], reg, b if k == N else None); edges.append((prev, n, name, (k - .5) * seg)); prev = n
    n = max(2, int(L[-1] / .4)); R = []
    for i in range(n + 1):
        s = L[-1] * i / n; p = at(s); d = at(min(L[-1], s + .1)) - at(max(0, s - .1)); d = d[:2] / np.linalg.norm(d[:2])
        R.append((p[0], G + prof(s), p[1], d[0], d[1], spans.get(int(np.interp(s, L, idx)), style), s))
    routes[name] = R
FLOATING = ('trestle', 'sky', 'bridge', 'arch', 'stones', 'rope')
rail = []
def rail_loop(k=.925, y=0):   # 섬 가장자리를 도는 철길. 기차가 이 점들을 따라 달린다.
    n = 260
    for i in range(n):
        a = 2 * math.pi * i / n; rail.append((78 * k * math.cos(a), G + y, 48 * k * math.sin(a)))
def freeze():   # 경로가 다 정해진 뒤 한 번 부른다
    global ground, anyp, allS
    allS = [(n,) + s for n, R in routes.items() for s in R]
    g = [(s[1], s[3], s[2]) for s in allS if s[6] not in FLOATING]
    ground = np.array(g + [(x, z, G) for x, y, z in rail]); anyp = np.array([(s[1], s[3]) for s in allS])
def pdist(x, z): return float(np.min(np.hypot(anyp[:, 0] - x, anyp[:, 1] - z)))
def rdist(x, z): return min(math.hypot(x - a, z - c) for a, _, c in rail) if rail else 99
def every(R, d):
    last = -1e9
    for r in R:
        if r[6] - last >= d: last = r[6]; yield r

# ---------- 지형 ---------- (시대 스크립트가 water(x,z), raw(x,z), ground_color(...) 를 정의)
def H(x, z, paths=True):
    h = raw(x, z); e = 1 - ell(x, z); h = .4 + (h - .4) * sm(0, .06, e); w = water(x, z)
    if w < 1.2: h = min(h, .5 + max(0, h - .5) * sm(-.2, 1.2, w))
    if paths:
        d = np.hypot(ground[:, 0] - x, ground[:, 1] - z); i = int(np.argmin(d)); q = d[i]
        if q < 6: h = (ground[i, 2] - .14) + (h - (ground[i, 2] - .14)) * sm(2.7, 6 if abs(h - ground[i, 2]) > 1.5 else 4.2, q)
    return h
def terrain(st=1.55):
    road_setup()
    NX, NZ = int(80 / st), int(50 / st); vid = {}; m = M('Terrain_Board'); V = []; F = []
    for i in range(-NX, NX + 1):
        for j in range(-NZ, NZ + 1):
            x = i * st + uni(-.38, .38) * st; z = j * st + uni(-.38, .38) * st; e = ell(x, z)
            if e > 1.03: continue
            if e > .985: x /= e; z /= e
            vid[i, j] = len(V); V.append((x, H(x, z), z))
    for i, j in list(vid):
        q = [vid.get(k) for k in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]
        if None in q: r = [k for k in q if k is not None]; F += [r] if len(r) == 3 else []
        else: F += [(q[0], q[1], q[2]), (q[0], q[2], q[3])] if (i + j) % 2 else [(q[0], q[1], q[3]), (q[1], q[2], q[3])]
    def col(f):
        p = [Vector(V[k]) for k in f]; c = (p[0] + p[1] + p[2]) / 3; n = (p[1] - p[0]).cross(p[2] - p[0]).normalized(); return ground_color(c[0], c[1], c[2], abs(n.y))
    m.f = [(list(f), col(f)) for f in F]; m.v = press(V, F); m.make(True)   # 색은 누르기 전 모양으로 정한다

# ---------- 길 ----------
def strip(m, R, o0, o1, y0, y1, c, top=None):
    vs = []; fs = []
    for x, y, z, dx, dz, *_ in R:
        px, pz = dz, -dx
        for o, h in ((o0, y0), (o1, y0), (o1, y1), (o0, y1)): vs.append((x + px * o, y + h, z + pz * o))
    n = len(R)
    for i in range(n - 1):
        for k in range(4): fs.append(((4 * i + k, 4 * i + (k + 1) % 4, 4 * i + 4 + (k + 1) % 4, 4 * i + 4 + k), (top or c) if k == 2 else c))
    fs += [((0, 1, 2, 3), c), ((4 * n - 4, 4 * n - 3, 4 * n - 2, 4 * n - 1), c)]; m.solid(vs, fs)
def runs(R):   # 길 종류가 같은 구간끼리 묶는다
    i = 0
    while i < len(R) - 1:
        j = i
        while j < len(R) - 1 and R[j + 1][5] == R[i][5]: j += 1
        seg = R[max(0, i - 1):j + 1]; s = R[i][5]; i = j + 1
        if len(seg) > 1: yield s, seg
def build_paths(styles):   # styles: {길 종류: (묶을 메시 이름, 그리는 함수)}
    global CUR
    pm = {}
    for n in routes:
        for s, seg in runs(drawing(n)):
            name, fn = styles[s]; fn(pm.setdefault(name, M('Path_' + name)), seg)
    CUR = None; hubs(lambda s: pm.setdefault(styles[s][0], M('Path_' + styles[s][0])), [(nodes[key['S']]['x'], nodes[key['S']]['z'])])
    for m in pm.values(): m.make()
def rails(m, bed, tie, steel, gauge=.62):
    R = []; n = len(rail)
    for i in range(n + 1):
        a, b, c = rail[(i - 1) % n], rail[i % n], rail[(i + 1) % n]; d = np.array([c[0] - a[0], c[2] - a[2]]); d /= np.linalg.norm(d); R.append((b[0], b[1], b[2], d[0], d[1], 'rail', i * 1.5))
    if bed: strip(m, R, -1.15, 1.15, -.3, .04, bed)
    for r in R[::1]: obox(m, r[0], r[1] + .07, r[2], r[3], r[4], 1.9, .1, .34, tie)
    for a in (-1, 1): strip(m, R, *sorted((a * gauge - .06, a * gauge + .06)), .1, .24, steel)
    return R

exec(open(BASE + 'Source~/road_lib.py', encoding='utf-8').read())
# ---------- 물 ----------
def quadgrid(name, rects, y):
    m = M(name)
    for x0, x1, z0, z1 in rects:
        nx, n2 = max(1, int((x1 - x0) / 2)), max(1, int((z1 - z0) / 2))
        for a in range(nx):
            for b in range(n2):
                X = [x0 + (x1 - x0) * (a + k) / nx for k in (0, 1)]; Z = [z0 + (z1 - z0) * (b + k) / n2 for k in (0, 1)]; m.face([(X[0], y, Z[0]), (X[1], y, Z[0]), (X[1], y, Z[1]), (X[0], y, Z[1])], GLASS[0])
    m.make(True)
def fallobj(name, x0, x1, prof):
    me = bpy.data.meshes.new(name); L = [0]
    for a, b in zip(prof, prof[1:]): L.append(L[-1] + math.dist(a, b))
    n = 5; vs = [(-(x0 + (x1 - x0) * i / n), -(z - (.18 if i % 2 else 0)), y) for z, y in prof for i in range(n + 1)]; fs = [(k * (n + 1) + i, k * (n + 1) + i + 1, (k + 1) * (n + 1) + i + 1, (k + 1) * (n + 1) + i) for k in range(len(prof) - 1) for i in range(n)]
    me.from_pydata(vs, [], fs); me.materials.append(TOWN); uv = me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        for l in p.loop_indices: v = me.loops[l].vertex_index; uv.data[l].uv = ((x1 - x0) * (v % (n + 1)) / n, L[-1] - L[v // (n + 1)])
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); objs.append(o)

# ---------- 배치 ----------
avoid = []; land = {}; count = {}
def put(g, k, x, z, yaw=0, s=1, y=None, name='', pitch=0): rows.append(('P', g, k, name or k, x, H(x, z) - .03 if y is None else y, z, pitch, yaw, s)); count[k] = count.get(k, 0) + 1
def near(x, z): return min((i for i in range(len(nodes)) if i != key['S'] and i not in land), key=lambda i: math.hypot(nodes[i]['x'] - x, nodes[i]['z'] - z))
def lm(k, label, x, z, r, yaw=180, sign=None, s=1, y=None, tile=None):   # 특수 건물 하나와 가장 가까운 칸을 잇는다
    i = near(*(tile or (x, z))); n = nodes[i]
    put('Landmarks', k, x, z, yaw, s, y, 'Landmark_' + label); land[i] = 'Landmark_' + label; avoid.append((x, z, r))
    if sign:
        q = math.radians(yaw); f = (math.sin(q), math.cos(q))
        for side in (1, -1):
            px, pz = x + f[0] * (r + .2) + side * f[1] * r * .72, z + f[1] * (r + .2) - side * f[0] * r * .72
            if pdist(px, pz) > 2.3 or side < 0: put('Landmarks', sign, px, pz, yaw); avoid.append((px, pz, .8)); break
    print('LM', label, 'tile dist', round(math.hypot(n['x'] - x, n['z'] - z), 1), 'gap', round(pdist(x, z) - 1.6 - r, 2), 'water', round(water(x, z), 1), 'rail', round(rdist(x, z) - r - 1.2, 1), 'ell', round(ell(x, z), 2))
def free(x, z, r, edge=.93): return pdist(x, z) > r + 1.45 and all(math.hypot(x - a, z - b) > r + c for a, b, c in avoid) and water(x, z) > r * .7 and ell(x, z) < edge and rdist(x, z) > r + 1.4
def hidden(x, z, r, h):   # 이 건물이 가리는 칸 수
    b = H(x, z); c = 0
    for n in nodes:
        dz = n['z'] - z
        if dz > 0 and abs(n['x'] - x) < r + .6 and dz - r < (h - (n['y'] - b)) * .6: c += 1
    return c
def face_path(x, z):
    d = np.hypot(anyp[:, 0] - x, anyp[:, 1] - z); i = int(np.argmin(d)); a = math.degrees(math.atan2(anyp[i, 0] - x, anyp[i, 1] - z))
    return a if abs(a) > 60 else 180   # 길이 뒤(북쪽)에 있으면 카메라를 본다
def fill(kinds, area, step=1.5, maxhide=0, yaw=face_path, edge=.9, near_path=99, chance=1):   # kinds: (모델, 반지름, 높이, 최대 개수)
    cand = [(x + uni(-.5, .5), z + uni(-.5, .5)) for x in np.arange(area[0], area[1], step) for z in np.arange(area[2], area[3], step)]; cand.sort(key=lambda p: pdist(*p) + uni(0, 5)); n = 0
    for x, z in cand:
        if pdist(x, z) > near_path or rnd() > chance: continue
        for k, r, h, mx in sorted(kinds, key=lambda q: count.get(q[0], 0) / q[3] + uni(0, .25)):
            if count.get(k, 0) >= mx or not free(x, z, r, edge) or hidden(x, z, r, h) > maxhide: continue
            if max(abs(H(x + a, z + b) - H(x, z)) for a, b in ((r, 0), (-r, 0), (0, r), (0, -r))) > .7: continue
            put('Buildings', k, x, z, yaw(x, z) if callable(yaw) else yaw); avoid.append((x, z, r)); n += 1; break
    return n
def scatter(kinds, tries, limit, ok, r=1.0, slope=1.1):   # kinds: (모델, 최소 크기, 최대 크기)
    n = 0
    for _ in range(tries):
        x, z = uni(-74, 74), uni(-46, 46)
        if n >= limit or not ok(x, z) or not free(x, z, r) or hidden(x, z, .3, 2.2) > 0: continue
        y = H(x, z)
        if max(abs(H(x + .8, z) - y), abs(H(x, z + .8) - y)) > slope: continue
        k, a, b = pick(kinds); put('Props', k, x, z, uni(0, 360), uni(a, b), y - .1); avoid.append((x, z, .75)); n += 1
    return n
def along(name, d, off, kind, s=1, start=6, yaw=None):   # 길가에 일정 간격으로 소품
    for r in every(routes[name], d):
        if r[6] < start or r[5] in FLOATING: continue
        x, z = r[0] + r[4] * off, r[2] - r[3] * off
        if pdist(x, z) > 1.75 and all(math.hypot(x - a, z - b) > c + .3 for a, b, c in avoid) and water(x, z) > .5: put('Props', kind, x, z, math.degrees(math.atan2(r[3], r[4])) if yaw is None else yaw, s); avoid.append((x, z, .4))

# ---------- 칸, 화살표, 저장 ----------
PLAZA_TOP = .36   # 시작 광장 가운데는 지나가는 길을 덮고, 그 위의 칸과 화살표도 같은 높이로 올린다
def on_plaza(x, y, z): return max(y, G + PLAZA_TOP - .02) if math.hypot(x - S0[0], z - S0[1]) < 5.2 else y
def finish(roulette):   # roulette: 보라색 칸을 놓을 두 지점
    nxt = {i: [] for i in range(len(nodes))}
    for a, b, *_ in edges:
        if b not in nxt[a]: nxt[a].append(b)
    S = key['S']; order = [S]; q = [S]
    while q:
        for n in nxt[q.pop(0)]:
            if n not in order: order.append(n); q.append(n)
    assert len(order) == len(nodes), (len(order), len(nodes)); assert all(nxt.values())
    ro = set(min((i for i in order[1:] if i not in land and len(nxt[i]) == 1), key=lambda i: math.hypot(nodes[i]['x'] - x, nodes[i]['z'] - z)) for x, z in roulette); assert len(ro) == 2
    ev = set(); dist = lambda a: min([math.hypot(nodes[a]['x'] - nodes[b]['x'], nodes[a]['z'] - nodes[b]['z']) for b in ev] or [99])
    for i in order[2:]:
        if i not in land and i not in ro and dist(i) > 9.5: ev.add(i)
    kind = lambda i: 'Start' if i == S else 'Special' if i in land else 'Roulette' if i in ro else 'Event' if i in ev else 'Basic'
    names = {i: f'Tile_{k:03d}' + ('' if kind(i) == 'Basic' else '_' + kind(i) + ('_' + land[i][9:] if i in land else '')) for k, i in enumerate(order)}
    for i in order: n = nodes[i]; rows.append(('N', names[i], kind(i), n['reg'], n['x'], on_plaza(n['x'], n['y'], n['z']), n['z'], ','.join(names[j] for j in nxt[i]), land.get(i, '')))
    for k, (a, b, rn, s) in enumerate(edges):
        A, B = nodes[a], nodes[b]; br = len(nxt[a]) > 1; r = min(routes[rn], key=lambda r: abs(r[6] - s))
        if r[5] == 'stones' or not (br or k % 3 == 0): continue
        slope = math.degrees(math.atan2((B['y'] - A['y']) * 2.4, math.hypot(B['x'] - A['x'], B['z'] - A['z'])))
        rows.append(('P', 'PathArrows', 'Arrow_Branch' if br else 'Arrow_Path', 'Arrow', r[0], on_plaza(r[0], r[1], r[2]) + .05, r[2], -slope, math.degrees(math.atan2(r[3], r[4])), .62))
    if rail: rows.append(('R', ';'.join('%.2f,%.2f,%.2f' % p for p in rail)))
    # 겹치는 칸 검사와 한 바퀴 길이
    md = min((math.hypot(nodes[a]['x'] - nodes[b]['x'], nodes[a]['z'] - nodes[b]['z']), a, b) for a in range(len(nodes)) for b in range(a) if abs(nodes[a]['y'] - nodes[b]['y']) < 1.5)
    import functools; sys.setrecursionlimit(5000)
    lon = functools.lru_cache(None)(lambda i: max(1 + (0 if j == S else lon(j)) for j in nxt[i])); sho = functools.lru_cache(None)(lambda i: min(1 + (0 if j == S else sho(j)) for j in nxt[i]))
    print('TILES', len(nodes), 'event', len(ev), 'special', len(land), 'branch', sum(len(v) > 1 for v in nxt.values()), 'short', sho(S), 'long', lon(S), 'mindist', round(md[0], 2), nodes[md[1]], nodes[md[2]])
    print('PROPS', sum(r[0] == 'P' for r in rows), dict(sorted(count.items())))
    with open(BASE + f'Source~/layout_{ERA.lower()}.tsv', 'w', encoding='utf-8') as f:
        for r in rows: f.write('\t'.join(f'{v:.3f}' if isinstance(v, (float, np.floating)) else str(v) for v in r) + '\n')
    for o in objs:
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.export_scene.fbx(filepath=OUT + o.name + '.fbx', use_selection=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, axis_forward='-Z', axis_up='Y', object_types={'MESH'}, bake_anim=False, mesh_smooth_type='FACE')
    bpy.ops.wm.save_as_mainfile(filepath=BASE + f'Source~/BoardMap_{ERA}.blend'); print('DONE', len(objs), 'faces', sum(len(o.data.polygons) for o in objs))

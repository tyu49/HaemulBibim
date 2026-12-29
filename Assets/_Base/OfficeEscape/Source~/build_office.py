"""칼퇴근 대작전의 직사각형 사무실 미로의 부품을 만들어 FBX, 색표, 배치표로 내보낸다.

실행: blender -b --factory-startup --python 이_파일
Blender 좌표: 앞(카메라 쪽)은 -Y. Unity에서는 (x, y, z) -> (-x, z, -y), 회전은 yaw = -각도.
OFFICE_OUT으로 내보낼 폴더를 바꿀 수 있다. OFFICE_OUT에 상사까지 내보낸 뒤 OFFICE_PREVIEW를 주면 BoardPlayer.blend(OFFICE_PLAYER)와 함께 미리보기를 찍는다.
"""
import bpy, bmesh, math, os, json, random
import numpy as np
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.environ.get('OFFICE_OUT') or os.path.join(os.path.dirname(HERE), 'Office')
DATA = OUT if os.environ.get('OFFICE_OUT') else HERE      # 배치표는 Unity가 임포트하지 않는 Source~에 둔다
os.makedirs(os.path.join(OUT, 'Models'), exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; random.seed(18)

# ---------- 색표와 노을 창밖 그림 ----------
COL = dict(floorA='B9B2A4', floorB='AEA698', carpet='4E6E7E', carpet2='456371', wall='EFE6D3', wall2='8FA9A6', trim='F8F3E6', base='5F5148',
           wood='9A6238', wood2='7C4B2A', wood3='C58B55', top='E9DFCC', steel='A9B1B8', steel2='7D868E', dark='34383F', black='1F2126',
           white='F6F4EE', paper='FFFDF4', paper2='E2DCCB', red='E23B34', red2='A92822', gold='E5AE3D', green='4E9A54', green2='357A45',
           leaf='6FB65A', pot='C9694A', blue='3F7FC0', navy='2B3D63', teal='3FA39A', orange='EE8A3A', yellow='F6CF57', pink='E98C9C',
           leather='5A2F25', leather2='43221B', cork='CDA06B', water='8CCBE8', soil='4B3528', screen='BFE6F2', lampg='FFE2A0', exitg='1FB866',
           exitw='F2FFF6', scrbg='2E4A6B', bar1='58C08A', bar2='F2B84A', bar3='EA6A5E')
KEYS = list(COL)


def save(name, arr):
    h, w = arr.shape[:2]; im = bpy.data.images.new(name, w, h); a = np.ones((h, w, 4)); a[..., :3] = arr
    im.pixels = a.ravel().tolist(); im.filepath_raw = os.path.join(OUT, name + '.png'); im.file_format = 'PNG'; im.save(); return im


rgb = lambda h: np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])
pal = np.ones((128, 128, 3))
for i, k in enumerate(KEYS): pal[i // 8 * 16:i // 8 * 16 + 16, i % 8 * 16:i % 8 * 16 + 16] = rgb(COL[k])
PAL = save('Office_Palette', pal)
W, H = 1024, 512; y = np.linspace(0, 1, H)[:, None, None]
stops = [(0, 'FFD27A'), (.28, 'FFB062'), (.55, 'F2786B'), (.8, '9A5C93'), (1, '4C4A86')]; sky = np.zeros((H, W, 3))
for (a, c), (b, d) in zip(stops, stops[1:]):
    t = np.clip((y - a) / (b - a), 0, 1); m = (y >= a) & (y <= b); sky = np.where(m, rgb(c) * (1 - t) + rgb(d) * t, sky)
yy, xx = np.mgrid[0:H, 0:W]; r = np.hypot(xx - 690, yy - 175); sky = np.where((r < 52)[..., None], rgb('FFF3C4'), sky + 0.22 * np.exp(-(r / 130) ** 2)[..., None])
for cx, cy, w in ((180, 390, 90), (260, 402, 70), (820, 350, 80), (900, 362, 60), (520, 440, 70)):
    sky = np.where((((xx - cx) / w) ** 2 + ((yy - cy) / 9) ** 2 < 1)[..., None], sky * .6 + rgb('FFD9B8') * .4, sky)
for layer, (col, lo, hi, lit) in enumerate((('B4637A', 120, 250, 0), ('6E4672', 70, 200, .18), ('3A2F57', 30, 130, .32))):
    x = -10
    while x < W:
        w = random.randint(38, 92); h = random.randint(lo, hi); sky[:h, max(0, x):x + w] = rgb(col)
        if random.random() < .3: sky[h:h + 26, max(0, x + w // 2 - 2):x + w // 2 + 2] = rgb(col)
        for wx in range(x + 7, x + w - 9, 13):
            for wy in range(10, h - 12, 17):
                if wx > 0 and random.random() < lit: sky[wy:wy + 8, wx:wx + 6] = rgb('FFD98A')
        x += w + random.randint(-4, 12)
SKY = save('Office_Sunset', np.clip(sky, 0, 1))


def material(name, image, glow=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = image; b.inputs['Roughness'].default_value = .8
    if glow: nt.links.new(t.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = glow; b.inputs['Base Color'].default_value = (0, 0, 0, 1)
    else: nt.links.new(t.outputs[0], b.inputs['Base Color'])
    return m


MATS = [material('Office_Palette', PAL), material('Office_Glow', PAL, 1.0), material('Office_Sunset', SKY, 1.0)]
cell = lambda c: ((KEYS.index(c) % 8 + .5) / 8, (KEYS.index(c) // 8 + .5) / 8)


class Kit:
    """부품마다 색 하나. 모서리를 살짝 깎아 가까이서도 뭉툭한 장난감처럼 보이게 한다."""
    def __init__(s, name): s.name, s.bm = name, bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap'); s.x = Matrix()

    def put(s, b, col, mat=0, bevel=0.0, m=None):
        if bevel: bmesh.ops.bevel(b, geom=[e for e in b.edges if e.calc_face_angle(0) > .6], offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
        bmesh.ops.recalc_face_normals(b, faces=b.faces); m = s.x @ (m or Matrix()); mp = {v: s.bm.verts.new(m @ v.co) for v in b.verts}
        for f in b.faces:
            n = s.bm.faces.new([mp[v] for v in f.verts]); n.material_index = mat; n.smooth = True
            for l in n.loops: l[s.uv].uv = cell(col)
        b.free()

    def box(s, c, d, col, bevel=.012, rot=None, mat=0, taper=1.0):
        b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
        for v in b.verts: k = taper if v.co.z > 0 else 1; v.co = Vector((v.co.x * d[0] * k, v.co.y * d[1] * k, v.co.z * d[2]))
        m = Matrix.Translation(c)
        if rot: m = m @ Matrix.Rotation(math.radians(rot[1]), 4, rot[0])
        s.put(b, col, mat, min(bevel, min(d) * .35), m)

    def cyl(s, c, r, h, col, r2=None, n=20, axis='Z', bevel=.008, mat=0):
        """c는 바닥 중심"""
        b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h); bmesh.ops.translate(b, verts=b.verts, vec=(0, 0, h / 2))
        m = Matrix.Translation(c) @ {'Z': Matrix(), 'Y': Matrix.Rotation(math.pi / 2, 4, 'X'), 'X': Matrix.Rotation(math.pi / 2, 4, 'Y')}[axis]
        s.put(b, col, mat, bevel, m)

    def rod(s, a, b_, r, col, n=10):
        a, b_ = Vector(a), Vector(b_); b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r, depth=(b_ - a).length)
        s.put(b, col, 0, 0, Matrix.Translation((a + b_) / 2) @ (b_ - a).to_track_quat('Z', 'Y').to_matrix().to_4x4())

    def ball(s, c, r, col, sub=2, jit=0.0):
        b = bmesh.new(); bmesh.ops.create_icosphere(b, subdivisions=sub, radius=1)
        for v in b.verts: v.co = Vector((v.co.x * r[0], v.co.y * r[1], v.co.z * r[2])) * (1 + random.uniform(-jit, jit))
        s.put(b, col, 0, 0, Matrix.Translation(c))

    def plate(s, pts, y, col, depth=.012, mat=0):
        """XZ 평면 도형을 앞(-Y)으로 도드라지게"""
        b = bmesh.new(); f = b.faces.new([b.verts.new((x, y, z)) for x, z in pts])
        e = bmesh.ops.extrude_face_region(b, geom=[f]); bmesh.ops.translate(b, verts=[v for v in e['geom'] if isinstance(v, bmesh.types.BMVert)], vec=(0, -depth, 0)); s.put(b, col, mat)

    def make(s):
        me = bpy.data.meshes.new(s.name); used = sorted({f.material_index for f in s.bm.faces})
        for f in s.bm.faces: f.material_index = used.index(f.material_index)
        s.bm.to_mesh(me); s.bm.free(); [me.materials.append(MATS[i]) for i in used]; me.set_sharp_from_angle(angle=math.radians(38)); KITS[s.name] = me


KITS, LAYOUT = {}, []
disc = lambda r, cx=0, cz=0, n=20: [(cx + r * math.cos(i * math.tau / n), cz + r * math.sin(i * math.tau / n)) for i in range(n)]
RX, RY, WH, T = 9.0, 5.25, 2.5, .16      # 방 안쪽 반폭, 반깊이, 벽 높이, 벽 두께
WINX, WIN = (-4.9, 0, 4.9), (-1.7, 1.7, .82, 1.94); DOOR = (7.72, 8.78, 1.86)

# ---------- 미로: 왼쪽 절반을 만들고 오른쪽에 거울처럼 뒤집어 네 사람에게 공평하게 한다 ----------
import itertools
CS, NC, NR = 1.5, 12, 7                   # 칸 크기, 가로 칸, 세로 칸
cx = lambda c: (c - (NC - 1) / 2) * CS
cy = lambda r: (r - (NR - 1) / 2) * CS
HM, BR = NC // 2 - 1, NR - 2             # 가운데 왼쪽 열, 부장님 자리 앞줄
BOSS = {(HM, BR), (HM, BR + 1)}                   # 부장님 자리(거울까지 2x2)
N4 = lambda c, r: [(c + 1, r), (c - 1, r), (c, r + 1), (c, r - 1)]
half = {(c, r) for c in range(HM + 1) for r in range(NR)} - BOSS
E_ = lambda a, b: frozenset((a, b)); mir = lambda c: (NC - 1 - c[0], c[1])
CELLS = {(c, r) for c in range(NC) for r in range(NR)}; WALK = CELLS - {(HM, NR - 1), (HM + 1, NR - 1)}
SIDE = {'N': (0, 1, 0), 'W': (-1, 0, 90), 'E': (1, 0, -90)}
# 버튼 자리 후보: 바깥벽에 붙지 않아 책상 말고 세 방향이 모두 트인다
SPOTS = [(c, s) for c in sorted(half) if 1 <= c[0] <= HM - 1 and 1 <= c[1] <= NR - 2 for s in 'NNWE' if (c[0] + SIDE[s][0], c[1]) in half]
# 도망칠 수 있는지 잴 때 쓰는 값. BossPatrol과 OfficePlayer의 기본값과 같다
ALERT, CHARGE, RUNS, STUCK = .6, 10, 3.2, .2


def carve(seed):
    rg = random.Random(seed); op, st, seen = set(), [(0, 0)], {(0, 0)}
    while True:
        trio = [rg.choice(SPOTS) for _ in range(3)]
        if all(math.dist(a[0], b[0]) >= 2.2 for a, b in itertools.combinations(trio, 2)): break
    desk = {E_(c, (c[0] + SIDE[s][0], c[1] + SIDE[s][1])) for c, s in trio}
    while st:
        nx = [n for n in N4(*st[-1]) if n in half and n not in seen and E_(st[-1], n) not in desk]
        if nx: n = rg.choice(nx); op.add(E_(st[-1], n)); seen.add(n); st.append(n)
        else: st.pop()
    if len(seen) < len(half): return None
    cross = {(HM, 0), (HM, 2), (HM, 4)}              # 가운데를 건너는 길
    doors = {(HM, BR - 1): (HM, BR), (HM - 1, BR): (HM, BR)}  # 부장님 자리로 드나드는 문
    deg = lambda c: sum(E_(c, n) in op for n in N4(*c)) + (c in cross) + (c in doors)
    for c, _ in trio: op |= {E_(c, n) for n in N4(*c) if n in half} - desk      # 버튼 앞은 세 갈래로 튼다
    for c in sorted(half, key=lambda _: rg.random()):   # 막다른 길을 없앤다
        while deg(c) < 2:
            nx = [n for n in N4(*c) if n in half and E_(c, n) not in op and E_(c, n) not in desk]; nx.sort(key=lambda n: (deg(n), rg.random()))
            if not nx: return None
            op.add(E_(c, nx[0]))
    run = 0                               # 가장 긴 일직선이 짧을수록 미로답다
    for r in range(NR):
        k = 0
        for c in range(HM): k = k + 1 if E_((c, r), (c + 1, r)) in op else 0; run = max(run, k)
    for c in range(HM + 1):
        k = 0
        for r in range(NR - 1): k = k + 1 if E_((c, r), (c, r + 1)) in op else 0; run = max(run, k)
    inner = len(op)
    op |= {E_((HM, BR - 1), (HM, BR)), E_((HM - 1, BR), (HM, BR)), E_((HM, BR), (HM, BR + 1))}
    op |= {frozenset(mir(c) for c in e) for e in op}; op |= {E_((HM, r), (HM + 1, r)) for r in (0, 2, 4, BR, BR + 1)}
    return op, run, trio, {c: [n for n in N4(*c) if n in WALK and E_(c, n) in op] for c in WALK}, inner


def seen_from(op, a):
    """a 칸에서 벽에 가리지 않고 보이는 칸"""
    out = {a}
    for b in WALK - {a}:
        n = 60; prev_, ok_ = a, True
        for k in range(1, n + 1):
            p = (round(a[0] + (b[0] - a[0]) * k / n + 1e-6), round(a[1] + (b[1] - a[1]) * k / n + 1e-6))
            if p != prev_:
                if p[0] != prev_[0] and p[1] != prev_[1]:   # 모서리를 지나는 대각선은 어느 한쪽으로 트여 있으면 보인다
                    if not any(E_(prev_, m) in op and E_(m, p) in op for m in ((p[0], prev_[1]), (prev_[0], p[1]))): ok_ = False; break
                elif E_(prev_, p) not in op: ok_ = False; break
                prev_ = p
        if ok_: out.add(b)
    return out


def escape(op, nbr, a, need=3):
    """부장님이 need칸 넘게 떨어진 모든 자리에서 달려올 때, a의 버튼을 누른 사람이 안 보이는 칸으로 피할 수 있는 비율과 피할 수 있는 첫 갈래 수의 평균"""
    view = seen_from(op, a); back = {a: None}; q = [a]
    for c in q:
        for n in nbr[c]:
            if n not in back: back[n] = c; q.append(n)
    good = tot = ways = 0
    for b in WALK:
        way, c = [], b
        while c != a: way.append(c); c = back[c]
        if len(way) < need: continue
        steps = int((ALERT + len(way) * CS / CHARGE - STUCK) * RUNS / CS); block = set(way); firsts = 0; tot += 1
        for f in nbr[a]:
            if f in block: continue
            room, rq = {a, f}, [f]              # 부장님이 오는 길을 빼고도 넓은 곳으로 이어져야 한다. 구석방에 갇히면 도망친 것이 아니다
            for c in rq:
                for n in nbr[c]:
                    if n not in room and n not in block: room.add(n); rq.append(n)
            if len(room) < 24: continue
            d, qq = {a: 0, f: 1}, [f]
            for c in qq:
                if c not in view: firsts += 1; break
                if d[c] < steps:
                    for n in nbr[c]:
                        if n not in d and n not in block: d[n] = d[c] + 1; qq.append(n)
        good += firsts > 0; ways += firsts
    return good / tot, ways / tot


def rooms(op):
    """벽 없이 뻥 뚫린 2x2칸의 수. 많으면 미로 같지 않다"""
    return sum(all(E_(*e) in op for e in (((c, r), (c + 1, r)), ((c, r + 1), (c + 1, r + 1)), ((c, r), (c, r + 1)), ((c + 1, r), (c + 1, r + 1)))) for c in range(HM + 1) for r in range(NR - 1))


def grade(seed):
    m = carve(seed)
    if not m: return 9999, seed
    op, run, trio, nbr, inner = m; esc = [escape(op, nbr, c) for c, _ in trio]; spots = [c for c, _ in trio] + [mir(c) for c, _ in trio]
    near_ = min(math.dist(a, b) for a, b in itertools.combinations(spots, 2))
    return 300 * (1 - min(e for e, _ in esc)) + 40 * (2 - min(w for _, w in esc)) + 1.5 * inner + 3 * run + 5 * rooms(op) + 30 * (near_ < 2.2), seed


# OFFICE_SEARCH에 개수를 주면 그만큼 뒤져 가장 도망치기 좋은 번호를 다시 찾는다
best = 9731 if not os.environ.get('OFFICE_SEARCH') else min(map(grade, range(int(os.environ['OFFICE_SEARCH']))))[1]
OPEN, RUN, TRIO, NBR, INNER = carve(best)


def path(a, b):
    prev_, q = {a: None}, [a]
    for c in q:
        for n in NBR[c]:
            if n not in prev_: prev_[n] = c; q.append(n)
    out = [b]
    while prev_[out[-1]] is not None: out.append(prev_[out[-1]])
    return out[::-1]


assert all(len(path((HM, BR), c)) for c in WALK) and all(len(NBR[c]) >= 2 for c in WALK)
dist = {(a, b): len(path(a, b)) - 1 for a in WALK for b in WALK}
STATIONS = TRIO + [(mir(c), {'N': 'N', 'W': 'E', 'E': 'W'}[s]) for c, s in TRIO]
print('MAZE seed', best, '가장 긴 직선', RUN + 1, '칸 / 버튼 자리', [c for c, _ in STATIONS], '/ 튼 곳', INNER, '/ 뻥 뚫린 곳', rooms(OPEN))
for c, _ in TRIO: print('MAZE 버튼', c, '도망칠 수 있는 비율 %.2f, 갈래 %.2f' % escape(OPEN, NBR, c))
for r in range(NR)[::-1]:
    print('MAZE ' + ''.join('+' + ('  ' if E_((c, r), (c, r + 1)) in OPEN else '--') for c in range(NC)) + '+')
    print('MAZE ' + ''.join((' ' if E_((c - 1, r), (c, r)) in OPEN else '|') + ('BB' if (c, r) not in WALK else 'o ' if (c, r) in [s[0] for s in STATIONS] else '  ') for c in range(NC)) + '|')
print('MAZE ' + '+--' * NC + '+')

# ---------- 방: 가로로 긴 직사각형 ----------
k = Kit('Room')
k.box((0, 0, -.10), (RX * 2 + T * 2, RY * 2 + T * 2, .16), 'base', .02)
for i in range(NC * 2):
    for j in range(NR * 2): k.box((-RX + .375 + i * .75, -RY + .375 + j * .75, -.01), (.738, .738, .02), 'floorA' if (i + j) % 2 else 'floorB', 0)


def wall(x0, x1, z0, z1): k.box(((x0 + x1) / 2, RY + T / 2, (z0 + z1) / 2), (x1 - x0, T, z1 - z0), 'wall', 0)


edge = -RX - T
for x in WINX: wall(edge, x + WIN[0], 0, WH); wall(x + WIN[0], x + WIN[1], 0, WIN[2]); wall(x + WIN[0], x + WIN[1], WIN[3], WH); edge = x + WIN[1]
wall(edge, DOOR[0], 0, WH); wall(DOOR[0], DOOR[1], DOOR[2], WH); wall(DOOR[1], RX + T, 0, WH)
for s in (-1, 1): k.box((s * (RX + T / 2), 0, WH / 2), (T, RY * 2 + .001, WH), 'wall', 0)
for a, b in ((-RX, DOOR[0] - .08), (DOOR[1] + .08, RX)):
    k.box(((a + b) / 2, RY - .012, .36), (b - a, .024, .72), 'wall2', 0); k.box(((a + b) / 2, RY - .03, .73), (b - a, .06, .05), 'trim'); k.box(((a + b) / 2, RY - .025, .06), (b - a, .05, .12), 'base')
for s in (-1, 1):
    k.box((s * (RX - .012), 0, .36), (.024, RY * 2, .72), 'wall2', 0); k.box((s * (RX - .03), 0, .73), (.06, RY * 2, .05), 'trim'); k.box((s * (RX - .025), 0, .06), (.05, RY * 2, .12), 'base')
    k.box((s * (RX + T / 2), 0, WH + .03), (T + .06, RY * 2 + .06, .07), 'trim'); k.box((s * (RX + T / 2), -RY, WH / 2), (T + .05, .10, WH), 'trim')
k.box((0, RY + T / 2, WH + .03), (RX * 2 + T * 2 + .06, T + .06, .07), 'trim')
k.make()

k = Kit('Wall_Front'); k.box((0, 0, WH / 2), (RX * 2 + T * 2, T, WH), 'wall', 0); k.box((0, T / 2 + .012, .36), (RX * 2, .024, .72), 'wall2', 0); k.box((0, T / 2 + .03, .73), (RX * 2, .06, .05), 'trim'); k.box((0, 0, WH + .03), (RX * 2 + T * 2 + .06, T + .06, .07), 'trim'); k.make()

k = Kit('Window'); w, h = WIN[1] - WIN[0], WIN[3] - WIN[2]
k.box((0, T / 2, h / 2), (.01, .01, .01), 'trim', 0)
q = k.bm.faces.new([k.bm.verts.new(p) for p in ((-w / 2, T, 0), (w / 2, T, 0), (w / 2, T, h), (-w / 2, T, h))]); q.material_index = 2
for l, uv in zip(q.loops, ((0, .06), (1, .06), (1, .62), (0, .62))): l[k.uv].uv = uv
for x in (-w / 2, w / 2): k.box((x, .04, h / 2), (.09, .20, h + .09), 'trim')
for z in (0, h): k.box((0, .02 if z else -.03, z), (w + .16, .22 if z else .30, .08), 'trim')
for x in (-w / 6, w / 6): k.box((x, .09, h / 2), (.05, .05, h), 'trim')
k.box((0, .09, h * .66), (w, .04, .04), 'trim')
for i in range(5): k.box((0, .03, h - .07 - i * .055), (w - .1, .07, .012), 'top', .003, ('X', 24))     # 반쯤 걷은 블라인드
for x in (-w * .38, w * .38): k.rod((x, .0, h - .04), (x, .0, h - .62), .006, 'white', 6)
k.make()

k = Kit('ExitDoor'); w, h = DOOR[1] - DOOR[0], DOOR[2]
k.box((0, .10, h / 2), (w, .06, h), 'wood3'); k.box((0, .062, h * .70), (w * .52, .03, h * .34), 'lampg', .004, mat=1); k.box((0, .06, h * .27), (w * .66, .03, h * .30), 'wood', .01)
for z in (h * .53, h * .87): k.box((0, .055, z), (w * .58, .04, .035), 'wood2')
for x in (-1, 1): k.box((x * w * .275, .055, h * .70), (.035, .04, h * .36), 'wood2'); k.box((x * (w / 2 + .04), .0, h / 2), (.10, .20, h + .08), 'trim')
k.box((0, 0, h + .05), (w + .18, .20, .10), 'trim'); k.cyl((-w * .39, .06, h * .47), .018, .06, 'gold', axis='Y'); k.box((-w * .39, -.005, h * .47), (.13, .025, .03), 'gold')
k.box((0, -.55, .012), (w * .92, .62, .024), 'green2', .008)
k.make()
k = Kit('ExitSign'); k.box((0, -.05, 0), (.82, .09, .36), 'white', .015); k.plate([(-.38, -.15), (.38, -.15), (.38, .15), (-.38, .15)], -.093, 'exitg', .006, 1)
E = lambda p: k.plate(p, -.098, 'exitw', .008, 1)
limb = lambda a, b, r: E([(a[0] + (b[1] - a[1]) / math.dist(a, b) * r, a[1] - (b[0] - a[0]) / math.dist(a, b) * r), (b[0] + (b[1] - a[1]) / math.dist(a, b) * r, b[1] - (b[0] - a[0]) / math.dist(a, b) * r),
                          (b[0] - (b[1] - a[1]) / math.dist(a, b) * r, b[1] + (b[0] - a[0]) / math.dist(a, b) * r), (a[0] - (b[1] - a[1]) / math.dist(a, b) * r, a[1] + (b[0] - a[0]) / math.dist(a, b) * r)])
E(disc(.030, .005, .102, 14))
for a, b, r in (((-.012, .064), (-.045, -.022), .021), ((-.01, .055), (.05, .022), .011), ((.05, .022), (.085, .045), .010), ((-.02, .055), (-.078, .040), .011), ((-.078, .040), (-.098, -.002), .010),
                ((-.040, -.020), (.022, -.050), .014), ((.022, -.050), (.012, -.112), .012), ((-.048, -.018), (-.072, -.075), .014), ((-.072, -.075), (-.128, -.088), .012)): limb(a, b, r)
E([(.16, -.12), (.31, -.12), (.31, .12), (.16, .12), (.16, .10), (.29, .10), (.29, -.10), (.16, -.10)][:0] or [(.17, -.12), (.30, -.12), (.30, .12), (.17, .12)])
E([(-.34, 0), (-.25, .07), (-.25, .025), (-.17, .025), (-.17, -.025), (-.25, -.025), (-.25, -.07)][::-1]); k.make()

# ---------- 가구 ----------
DH = .56
PH = .86                                  # 칸막이 높이. 캐릭터 머리는 보이고 버튼은 가려진다
SL = CS - .10


def partition(name, fabric, glass=False, wood=False):
    global k
    k = Kit(name); fr = 'wood2' if wood else 'white'; k.box((0, 0, .06), (SL, .07, .08), fr, .008); k.box((0, 0, PH - .02), (SL, .085, .05), fr, .010)
    h1 = .52 if glass else PH - .03; k.box((0, 0, (.10 + h1) / 2), (SL, .05, h1 - .10), fabric, .006)
    if glass: k.box((0, 0, .53), (SL, .07, .03), fr, .006); [k.box((x, 0, .69), (.035, .06, .30), fr, .005) for x in (-SL / 2 + .02, 0, SL / 2 - .02)]; k.box((0, 0, .575), (SL, .02, .06), 'water', .003)
    for x in (-SL / 4, SL / 4):
        for s in (-1, 1): k.box((x, s * .028, .32 if glass else .46), (SL / 2 - .10, .008, .32 if glass else .60), 'wood' if wood else 'wall2', .003)
    if name == 'Partition':                 # 붙여 둔 메모
        for i, c in enumerate(('yellow', 'pink', 'paper')): [k.box((-.42 + i * .16, s * .036, .60 - i % 2 * .05), (.11, .006, .11), c, .001, ('Y', i * 7 - 6)) for s in (-1, 1)]
    k.make()


partition('Partition', 'teal'); partition('Partition_Glass', 'navy', glass=True); partition('Partition_Boss', 'wood3', wood=True)
for n, c in (('Post', 'white'), ('Post_Boss', 'wood2')): k = Kit(n); k.box((0, 0, PH / 2 + .02), (.11, .11, PH + .04), c, .014); k.box((0, 0, PH + .05), (.13, .13, .03), 'steel' if n == 'Post' else 'gold', .008); k.make()
k = Kit('Shelf_Low'); k.box((0, 0, .45), (SL, .03, .86), 'wood2', .005); [k.box((0, 0, z), (SL, .34, .04), 'wood', .008) for z in (.04, .43, .84)]; [k.box((x, 0, .44), (.04, .34, .80), 'wood', .008) for x in (-SL / 2 + .02, 0, SL / 2 - .02)]
for s in (-1, 1):
    for z in (.06, .45):
        for h_ in (-1, 1):
            x = h_ * SL / 4 - .32
            while x < h_ * SL / 4 + .24: w = random.uniform(.05, .09); h = random.uniform(.22, .33); k.box((x + w / 2, s * .085, z + h / 2), (w, .13, h), random.choice(['red2', 'navy', 'green2', 'gold', 'teal', 'orange', 'paper2', 'blue']), .005); x += w + .004
k.make()
k = Kit('Planter'); k.box((0, 0, .19), (SL, .30, .38), 'white', .02); k.box((0, 0, .385), (SL - .06, .24, .02), 'soil', 0); k.box((0, 0, .05), (SL + .01, .31, .06), 'wood2', .008)
for i in range(11): x = (i - 5) * .132; k.ball((x, random.uniform(-.03, .03), .58 + random.uniform(-.03, .05)), (.13, .14, .22), ('green', 'leaf', 'green2')[i % 3], 2, .10)
k.make()
k = Kit('Cabinet_Row')
for i in (-1, 0, 1):
    k.box((i * .50, 0, .42), (.49, .34, .84), 'steel', .012)
    for s in (-1, 1): [(k.box((i * .50, s * .172, z), (.43, .018, .36), 'steel2', .006), k.box((i * .50, s * .185, z + .05), (.14, .018, .025), 'white', .004)) for z in (.22, .62)]
for x, c in ((-.5, 'cork'), (.42, 'blue')): k.box((x, 0, .90), (.30, .24, .12), c, .01, ('Z', 8))
k.make()
k = Kit('Desk_Station'); k.box((0, 0, DH - .025), (1.16, .50, .05), 'top', .015); k.box((0, .20, .28), (1.06, .03, .50), 'orange', .01); [k.box((s * .54, 0, .265), (.05, .44, .53), 'white', .01) for s in (-1, 1)]; k.box((0, -.235, DH - .025), (1.10, .035, .03), 'yellow', .006); k.make()
k = Kit('Mat_Station'); k.box((0, 0, .006), (1.10, .86, .012), 'yellow', .004); k.box((0, 0, .012), (.96, .72, .012), 'carpet', .004); k.make()
k = Kit('Rug_Boss'); k.box((0, 0, .006), (2.9, 1.36, .012), 'gold', .004); k.box((0, 0, .012), (2.74, 1.20, .012), 'red2', .004); k.make()
k = Kit('Desk_Boss'); k.box((0, 0, .60), (1.9, .80, .07), 'wood2', .02); k.box((0, 0, .642), (1.72, .64, .014), 'wood', .005); k.box((0, -.31, .30), (1.68, .06, .54), 'wood', .012)
for x in (-.55, 0, .55): k.box((x, -.346, .31), (.46, .018, .38), 'wood2', .006); k.box((x, -.358, .31), (.36, .014, .27), 'wood3', .006)
for s in (-1, 1): k.box((s * .70, .02, .29), (.38, .68, .56), 'wood', .015); k.box((s * .70, 0, .03), (.42, .74, .06), 'wood2', .012)
for s in (-1, 1):
    for z in (.18, .40): k.box((s * .70, .365, z), (.34, .02, .17), 'wood3', .006); k.cyl((s * .70, .395, z), .018, .03, 'gold', axis='Y')
k.make()


def swivel(k, z, r, c):
    for i in range(5): a = i * math.tau / 5 + .3; p = (math.cos(a) * r, math.sin(a) * r, .045); k.rod((0, 0, .075), p, .018, c, 8); k.ball((p[0], p[1], .026), (.026,) * 3, 'black', 1)
    k.cyl((0, 0, .06), .026, z - .06, 'steel2', n=12)


k = Kit('Chair_Boss'); swivel(k, .30, .27, 'gold'); k.box((0, 0, .35), (.62, .56, .13), 'leather', .04); k.box((0, .28, .80), (.62, .13, .84), 'leather', .045, ('X', -6)); k.box((0, .225, 1.12), (.40, .09, .17), 'leather2', .03, ('X', -6))
for z in (.58, .78, .97):
    for x in (-.15, 0, .15): k.ball((x, .205 + (z - .8) * .10, z), (.016, .012, .016), 'gold', 1)
for s in (-1, 1): k.box((s * .33, .0, .56), (.09, .42, .07), 'leather2', .025); k.box((s * .33, -.10, .46), (.04, .05, .18), 'gold', .01)
k.make()

# ---------- 책상 위 ----------
k = Kit('ExitButton_Base'); k.cyl((0, 0, 0), .155, .035, 'black', .145, 28); k.cyl((0, 0, .03), .135, .035, 'yellow', .125, 28); k.cyl((0, 0, .06), .108, .016, 'steel', .104, 28); k.make()
k = Kit('ExitButton_Cap'); k.cyl((0, 0, 0), .094, .045, 'red', .092, 28, bevel=0); k.cyl((0, 0, .045), .092, .022, 'red', .072, 28, bevel=0); k.cyl((0, 0, .067), .072, .010, 'red', .038, 28, bevel=0); k.make()
k = Kit('Laptop'); k.box((0, 0, .012), (.40, .28, .022), 'steel', .006); k.box((0, .02, .024), (.34, .15, .006), 'dark', .002); k.x = Matrix.Translation((0, -.14, .02)) @ Matrix.Rotation(math.radians(14), 4, 'X')
k.box((0, 0, .135), (.40, .018, .27), 'steel', .007); k.box((0, .011, .138), (.36, .004, .23), 'scrbg', 0, mat=1); k.plate(disc(.028, 0, .14, 14), -.009, 'white', .003)
for i, (hh, c) in enumerate(((.05, 'bar3'), (.09, 'bar2'), (.13, 'bar1'))): k.box((-.08 + i * .08, .014, .06 + hh / 2), (.045, .004, hh), c, 0, mat=1)
k.make()
k = Kit('Papers')
for i in range(7): k.box((random.uniform(-.012, .012), random.uniform(-.012, .012), .012 + i * .021), (.24, .32, .019), 'paper' if i % 2 else 'paper2', .002, ('Z', random.uniform(-7, 7)))
k.box((0, 0, .165), (.25, .33, .016), 'blue', .004, ('Z', 9)); k.make()
k = Kit('Mug'); k.cyl((0, 0, 0), .048, .10, 'white', .052, 18); k.cyl((0, 0, .098), .042, .004, 'soil', n=18, bevel=0); k.box((0, 0, .05), (.106, .106, .026), 'orange', .01) if False else None
for i in range(8): a, b = [math.pi * (i + e) / 8 - math.pi / 2 for e in (0, 1)]; k.rod((.048 + .032 * math.cos(a), 0, .052 + .032 * math.sin(a)), (.048 + .032 * math.cos(b), 0, .052 + .032 * math.sin(b)), .009, 'white', 8)
k.make()
k = Kit('Nameplate'); k.box((0, 0, .025), (.52, .13, .05), 'wood2', .01); k.box((0, -.005, .10), (.48, .035, .13), 'black', .008, ('X', -12)); k.x = Matrix.Translation((0, -.005, .10)) @ Matrix.Rotation(math.radians(-12), 4, 'X')
star = lambda r, cx=0, cz=0: [(cx + (r if i % 2 == 0 else r * .45) * math.sin(i * math.pi / 5), cz + (r if i % 2 == 0 else r * .45) * math.cos(i * math.pi / 5)) for i in range(10)][::-1]
k.plate(star(.045), -.017, 'gold', .008)
for s in (-1, 1): k.plate([(s * .145 - .07, -.012), (s * .145 + .07, -.012), (s * .145 + .07, .012), (s * .145 - .07, .012)], -.017, 'gold', .008)
k.make()
k = Kit('Monitor'); k.box((0, .02, .01), (.26, .20, .02), 'dark', .006); k.box((0, .0, .11), (.05, .04, .20), 'dark', .006); k.box((0, -.01, .33), (.64, .04, .38), 'dark', .012); k.box((0, .012, .335), (.59, .006, .33), 'screen', 0, mat=1); k.make()
k = Kit('DeskLamp'); k.cyl((0, 0, 0), .085, .025, 'green2', n=20); k.rod((0, 0, .02), (0, 0, .30), .012, 'gold'); k.box((0, 0, .33), (.34, .13, .09), 'green2', .03, taper=.8); k.box((0, 0, .283), (.28, .08, .012), 'lampg', 0, mat=1); k.make()
k = Kit('Phone'); k.box((0, 0, .025), (.20, .22, .05), 'red2', .012); k.box((-.055, 0, .068), (.055, .22, .04), 'red', .014)
for i in range(9): k.box((.015 + i % 3 * .032, -.05 + i // 3 * .036, .053), (.022, .024, .010), 'white', .002)
k.make()

# ---------- 벽과 구석 ----------
k = Kit('Bookshelf'); k.box((0, .15, .95), (1.5, .04, 1.9), 'wood2', .006)
for x in (-.73, 0, .73): k.box((x, 0, .95), (.05, .34, 1.9), 'wood', .01)
for z in (.04, .46, .90, 1.34, 1.86): k.box((0, 0, z), (1.5, .34, .05), 'wood', .01)
for z in (.485, .925, 1.365):
    for s in (-1, 1):
        x = s * .365 - .32
        while x < s * .365 + .26:
            w = random.uniform(.045, .075); h = random.uniform(.24, .34); k.box((x + w / 2, -.02, z + h / 2), (w, .22, h), random.choice(['red2', 'navy', 'green2', 'gold', 'teal', 'orange', 'paper2', 'blue']), .006); x += w + .004
            if random.random() < .12: x += .10
for s in (-1, 1): k.box((s * .365, -.165, .25), (.66, .02, .36), 'wood3', .008); k.cyl((s * .09, -.18, .25), .018, .03, 'gold', axis='Y')
k.cyl((-.4, 0, 1.885), .07, .03, 'wood2'); k.cyl((-.4, 0, 1.91), .02, .08, 'gold'); k.cyl((-.4, 0, 1.98), .04, .11, 'gold', .085)
for i in range(3): k.box((.35, 0, 1.92 + i * .07), (.36 - i * .04, .25, .065), ('navy', 'red2', 'teal')[i], .008, ('Z', i * 9 - 6))
k.make()
k = Kit('Cabinet'); k.box((0, 0, .62), (.56, .56, 1.24), 'steel', .015)
for i in range(4): z = .17 + i * .30; k.box((0, -.285, z), (.49, .025, .27), 'steel2', .008); k.box((0, -.305, z + .02), (.17, .025, .03), 'white', .006); k.box((0, -.30, z + .08), (.12, .008, .05), 'paper', .002)
k.make()
k = Kit('Copier'); k.box((0, 0, .36), (.80, .64, .72), 'white', .025); k.box((0, 0, .80), (.84, .66, .14), 'steel', .02); k.box((-.05, .03, .90), (.66, .52, .06), 'dark', .02); k.box((.33, -.24, .90), (.16, .16, .03), 'scrbg', .003, ('X', 18), mat=1)
for z in (.16, .34): k.box((0, -.325, z), (.68, .02, .15), 'steel', .006); k.box((0, -.34, z + .04), (.22, .02, .025), 'dark', .005)
k.box((-.50, 0, .60), (.26, .40, .03), 'dark', .008); k.box((-.50, 0, .625), (.21, .30, .025), 'paper', .002); k.box((0, -.325, .56), (.5, .02, .08), 'dark', .005); k.make()
k = Kit('WaterCooler'); k.box((0, 0, .42), (.36, .36, .84), 'white', .025); k.box((0, -.185, .60), (.26, .02, .22), 'steel2', .008); k.box((0, -.21, .47), (.24, .09, .02), 'dark', .005)
for s, c in ((-1, 'red'), (1, 'blue')): k.box((s * .06, -.205, .63), (.04, .05, .05), c, .008)
k.cyl((0, 0, .84), .08, .06, 'water', .15); k.cyl((0, 0, .90), .15, .30, 'water', n=20, bevel=.02); k.cyl((0, 0, .98), .155, .02, 'white', n=20); k.cyl((0, 0, 1.09), .155, .02, 'white', n=20); k.make()
k = Kit('Plant'); k.cyl((0, 0, 0), .15, .30, 'pot', .20, 18); k.cyl((0, 0, .28), .215, .05, 'pot', n=18); k.cyl((0, 0, .325), .18, .012, 'soil', n=18, bevel=0)
for i in range(13):
    a = i * 2.4; ln = .34 + .30 * (i / 12); el = math.radians(28 + 56 * i / 12); d = Vector((math.cos(a) * math.cos(el), math.sin(a) * math.cos(el), math.sin(el))); u = Vector((-math.sin(a), math.cos(a), 0)); b = bmesh.new(); L, R_ = [], []
    for j in range(6): t = j / 5; p = Vector((0, 0, .32)) + d * ln * 1.35 * t - Vector((0, 0, .26 * t * t)) + Vector((0, 0, .12 * t)); wd = .085 * math.sin(math.pi * min(1, .12 + t * .88)) + .004; L.append(p + u * wd); R_.append(p - u * wd)
    nv = d.cross(u) * .010; ring = [b.verts.new(p) for p in L + R_[::-1]]; mid = [b.verts.new((p + q) / 2 + nv * 2.5) for p, q in zip(L, R_)]; low = [b.verts.new((p + q) / 2 - nv) for p, q in zip(L, R_)]
    for m_ in (mid, low):
        for j in range(5): b.faces.new((ring[j], ring[j + 1], m_[j + 1], m_[j])); b.faces.new((m_[j], m_[j + 1], ring[10 - j], ring[11 - j]))
        b.faces.new((ring[5], ring[6], m_[5])); b.faces.new((ring[11], ring[0], m_[0]))
    k.put(b, ('green', 'leaf', 'green2')[i % 3])
k.make()
k = Kit('Whiteboard'); k.box((0, -.02, .5), (2.1, .04, 1.06), 'steel2', .012); k.box((0, -.043, .5), (1.98, .012, .94), 'white', .003); k.box((0, -.08, -.01), (1.7, .10, .03), 'steel', .008)
for i, c in enumerate(('blue', 'red', 'green')): k.box((-.5 + i * .14, -.085, .015), (.11, .022, .022), c, .005)
for i, (hh, c) in enumerate(((.16, 'bar3'), (.28, 'bar2'), (.24, 'blue'), (.46, 'bar1'))): k.box((-.68 + i * .19, -.052, .16 + hh / 2), (.12, .008, hh), c, .002)
k.box((-.40, -.052, .15), (.86, .008, .014), 'dark', 0); k.box((-.82, -.052, .42), (.014, .008, .56), 'dark', 0)
pts = [(.12, .22), (.32, .42), (.48, .34), (.72, .66)]
for a, b in zip(pts, pts[1:]): k.rod((a[0], -.054, a[1]), (b[0], -.054, b[1]), .010, 'red', 6)
k.plate([(.66, .70), (.80, .60), (.80, .76)][::-1], -.049, 'red', .010)
for i, c in enumerate(('yellow', 'pink', 'water')): k.box((.42 + i * .18, -.052, .84 - i % 2 * .03), (.12, .008, .12), c, .002, ('Y', i * 6 - 5))
k.make()
k = Kit('Clock'); k.cyl((0, 0, 0), .25, .05, 'red2', n=32, axis='Y'); k.cyl((0, -.045, 0), .215, .012, 'white', n=32, axis='Y', bevel=.002)
for i in range(12): a = i * math.tau / 12; k.box((.180 * math.sin(a), -.060, .180 * math.cos(a)), (.016 if i % 3 else .024, .008, .032 if i % 3 else .048), 'dark', 0, ('Y', math.degrees(a)))
k.make()
for n, ln, wd in (('Clock_Hour', .105, .026), ('Clock_Minute', .160, .018)): k = Kit(n); k.box((0, 0, ln / 2 - .015), (wd, .010, ln + .03), 'dark', .003); k.cyl((0, .004, 0), .02, .012, 'red', n=12, axis='Y'); k.make()
k = Kit('TrashBin'); k.cyl((0, 0, 0), .12, .30, 'steel2', .155, 18); k.cyl((0, 0, .29), .165, .025, 'dark', n=18)
for i in range(5): k.ball((random.uniform(-.07, .07), random.uniform(-.07, .07), .32 + random.uniform(0, .04)), (.05, .05, .045), 'paper', 1, .16)
k.make()
k = Kit('CoatStand'); k.cyl((0, 0, 0), .20, .04, 'wood2'); k.cyl((0, 0, .03), .025, 1.55, 'wood'); k.ball((0, 0, 1.60), (.045,) * 3, 'gold', 2)
for i in range(4): a = i * math.tau / 4 + .4; k.rod((0, 0, 1.42), (math.cos(a) * .19, math.sin(a) * .19, 1.53), .016, 'wood')
k.box((.10, -.06, 1.10), (.36, .17, .62), 'cork', .06, taper=.62); k.box((.10, -.15, 1.08), (.02, .012, .50), 'wood2', .004); k.make()
k = Kit('Boxes'); k.box((0, 0, .20), (.56, .46, .40), 'cork', .012); k.box((0, 0, .402), (.10, .465, .008), 'paper2', 0); k.box((.05, .02, .56), (.42, .36, .30), 'wood3', .012, ('Z', 14)); k.box((.05, .02, .712), (.43, .07, .008), 'paper2', 0, ('Z', 14)); k.make()

# ---------- 배치 ----------
put = lambda n, x, y_, z=0.0, r=0.0: LAYOUT.append((n, x, y_, z, r))


def group(x, y_, r, items):
    """(이름, x, y, z, 각도) 묶음을 통째로 돌려 놓는다"""
    a = math.radians(r); [put(n, x + px * math.cos(a) - py * math.sin(a), y_ + px * math.sin(a) + py * math.cos(a), pz, r + pr) for n, px, py, pz, pr in items]


put('Room', 0, 0); put('Wall_Front', 0, -RY - T / 2)
for x in WINX: put('Window', x, RY, WIN[2])
DX = (DOOR[0] + DOOR[1]) / 2; put('ExitDoor', DX, RY); put('ExitSign', DX, RY, 2.20)
put('Clock', 0, RY, 2.25); put('Clock_Hour', 0, RY - .066, 2.25); put('Clock_Minute', 0, RY - .074, 2.25)

used = {frozenset((c, (c[0] + SIDE[s][0], c[1] + SIDE[s][1]))) for c, s in STATIONS}; posts = {}; seg = []
for c, r in sorted(CELLS):
    for n in ((c + 1, r), (c, r + 1)):
        if n in CELLS and E_((c, r), n) not in OPEN: seg.append(((c, r), n))
kinds = {}
for a, b in seg:
    m = min(((a, b), tuple(sorted((mir(a), mir(b)))))); key_ = E_(*m)
    if key_ not in kinds: kinds[key_] = random.choices(['Partition', 'Partition_Glass', 'Shelf_Low', 'Planter', 'Cabinet_Row'], (5, 2, 2, 1.6, 1.4))[0]
    k_ = kinds[key_]; near = {a, b} & (BOSS | {mir(c) for c in BOSS})
    if E_(a, b) in used or E_(*map(mir, (a, b))) in used: k_ = 'Partition'
    if near: k_ = 'Partition_Boss'
    v = a[0] != b[0]; x, y_ = (cx(a[0]) + cx(b[0])) / 2, (cy(a[1]) + cy(b[1])) / 2; put(k_, x, y_, 0, 90 if v else 0)
    for s in (-1, 1): p = (round(x + (0 if v else s * CS / 2), 3), round(y_ + (s * CS / 2 if v else 0), 3)); posts[p] = posts.get(p, False) or bool(near)
for (x, y_), b in sorted(posts.items()): put('Post_Boss' if b else 'Post', x, y_)

SPOT = []                                  # 버튼을 누를 때 서는 자리
for i, (c, s) in enumerate(STATIONS):
    dx, dy, r = SIDE[s]; x, y_ = cx(c[0]) + dx * .46, cy(c[1]) + dy * .46; a = math.radians(r)
    group(x, y_, r, [('Desk_Station', 0, 0, 0, 0), ('ExitButton_Base', .02, -.07, DH, 0), ('ExitButton_Cap', .02, -.07, DH + .055, 0), ('Laptop', -.34, .05, DH, 190), ('Papers' if i % 2 else 'Mug', .36, .04, DH, 25)])
    put('Mat_Station', cx(c[0]) - dx * .12, cy(c[1]) - dy * .12, 0, r); SPOT.append((cx(c[0]) - dx * .16, cy(c[1]) - dy * .16, r))
D = .645; BY = cy(NR - 1) - .22
group(0, BY, 0, [('Desk_Boss', 0, 0, 0, 0), ('Chair_Boss', 0, .80, 0, 12), ('Nameplate', -.32, -.32, D, 0), ('Monitor', .60, .10, D, -14), ('DeskLamp', -.72, -.02, D, 10), ('Phone', -.36, .12, D, 0), ('Papers', .22, -.12, D, 12)])
put('Rug_Boss', 0, cy(BR) + .02)
# 벽에 붙는 소품. 지나갈 폭이 남는지 아래에서 검사한다
put('Whiteboard', -RX, cy(3), 1.05, 90)
OUTER = {(0, 6): ('Bookshelf', 'N'), (11, 2): ('Copier', 'E'), (0, 1): ('Cabinet', 'W'), (11, 4): ('WaterCooler', 'E'), (0, 5): ('Boxes', 'W'), (9, 6): ('Plant', 'N'), (2, 6): ('Plant', 'N'), (11, 5): ('CoatStand', 'E'), (4, 0): ('TrashBin', 'S'), (7, 0): ('Plant', 'S'), (0, 0): ('Plant', 'W'), (11, 0): ('TrashBin', 'E')}
back = {'Bookshelf': .19, 'Copier': .35, 'Cabinet': .30, 'WaterCooler': .22, 'Boxes': .28, 'Plant': .24, 'CoatStand': .24, 'TrashBin': .20}
for c, (n, s) in OUTER.items():
    if c in [q[0] for q in STATIONS]: continue
    if n == 'Bookshelf': put(n, -RX + .78, RY - back[n])
    elif s == 'N': put(n, cx(c[0]) + .42, RY - back[n], 0, 40)
    elif s == 'S': put(n, cx(c[0]) + .42, -RY + back[n], 0, 70)
    else: k_ = 1 if s == 'E' else -1; put(n, k_ * (RX - back[n] - .03), cy(c[1]) + (.35 if n in ('Plant', 'TrashBin', 'CoatStand') else 0), 0, -90 * k_)

# ---------- 순찰: 버튼 자리를 모두 지나 제자리로 돌아온다 ----------
sts = [c for c, _ in STATIONS]; order = min(itertools.permutations(sts), key=lambda o: sum(dist[a, b] for a, b in zip(((HM, BR),) + o, o + ((HM, BR),))))
ROUTE = [(HM, BR)]
for t in order + ((HM, BR),): ROUTE += path(ROUTE[-1], t)[1:]
print('PATROL', len(ROUTE), '칸, 두 번 이상 지나는 칸', len(ROUTE) - 1 - len(set(ROUTE)), '/ 안 지나는 칸', len(WALK - set(ROUTE)))

# 지나갈 수 있는지 실제 모델 크기로 검사한다
FLAT = {'Room', 'Rug_Boss', 'Mat_Station', 'Wall_Front', 'Window', 'ExitDoor', 'ExitSign', 'Clock', 'Clock_Hour', 'Clock_Minute', 'Whiteboard'}; boxes = []
for n, x, y_, z, r in LAYOUT:
    if n in FLAT or z > .1: continue
    vs = [Matrix.Rotation(math.radians(r), 3, 'Z') @ v.co for v in KITS[n].vertices]; boxes.append((n, min(v.x for v in vs) + x, max(v.x for v in vs) + x, min(v.y for v in vs) + y_, max(v.y for v in vs) + y_))
BODY, tight, stuck = .30, 9, []            # 상사(크기 1.2)의 몸통 반지름
G = .05; NI, NJ = int(RX / G), int(RY / G); gx, gy = np.meshgrid(np.arange(-NI, NI + 1) * G, np.arange(-NJ, NJ + 1) * G, indexing='ij'); FREE = (abs(gx) < RX - BODY) & (abs(gy) < RY - BODY)
for _, a, b, c, d in boxes: FREE &= np.hypot(np.maximum(np.maximum(a - gx, 0), gx - b), np.maximum(np.maximum(c - gy, 0), gy - d)) > BODY
ok = lambda i, j: abs(i) <= NI and abs(j) <= NJ and bool(FREE[i + NI, j + NJ]); free = lambda x, y_: ok(round(x / G), round(y_ / G)); start = (0, round((cy(BR) - .3) / G)); q = [start]; seen = {start}
assert ok(*start)
for i, j in q:
    for n in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
        if n not in seen and ok(*n): seen.add(n); q.append(n)
reach = lambda x, y_, R_: any((i, j) in seen for i in range(round((x - R_) / G), round((x + R_) / G) + 1) for j in range(round((y_ - R_) / G), round((y_ + R_) / G) + 1))
print('CHECK 상사가 못 가는 칸', [c for c in WALK if not reach(cx(c[0]), cy(c[1]), .30)], '/ 상사가 못 가는 버튼 앞', [i for i, (x, y_, _) in enumerate(SPOT) if not reach(x, y_, .1)])
# 칸 -> 통로 -> 칸으로 곧게 걸을 수 있도록 통로와 칸 안의 지점을 정한다
def clear(a, b): return all(free(a[0] + (b[0] - a[0]) * k / 24, a[1] + (b[1] - a[1]) * k / 24) for k in range(25))
near = lambda x, y_, rx, ry: sorted(((i * G, j * G) for i in range(math.ceil((x - rx) / G), int((x + rx) // G) + 1) for j in range(math.ceil((y_ - ry) / G), int((y_ + ry) // G) + 1) if (i, j) in seen), key=lambda p: math.dist(p, (x, y_)))
GATE, NODE, lost = {}, {}, []
for e in {E_(a, b) for a in WALK for b in NBR[a]}:
    a, b = sorted(e); v = a[0] != b[0]; GATE[e] = near((cx(a[0]) + cx(b[0])) / 2, (cy(a[1]) + cy(b[1])) / 2, .02 if v else .3, .3 if v else .02)[0]
for c in WALK:
    good = [p for p in near(cx(c[0]), cy(c[1]), .5, .5) if all(clear(p, GATE[E_(c, n)]) for n in NBR[c])]
    if good: NODE[c] = good[0]
    else: lost.append(c); NODE[c] = near(cx(c[0]), cy(c[1]), .5, .5)[0]
for c in list(lost):                      # 책상 때문에 비스듬해지는 칸은 칸 안의 지점에 맞춰 통로 쪽을 옮긴다
    for p in near(cx(c[0]), cy(c[1]), .5, .5)[::3]:
        new = {}
        for n in NBR[c]:
            v = c[0] != n[0]; opt = [g for g in near((cx(c[0]) + cx(n[0])) / 2, (cy(c[1]) + cy(n[1])) / 2, .02 if v else .42, .42 if v else .02) if clear(p, g) and clear(NODE[n], g)]
            if not opt: break
            new[E_(c, n)] = min(opt, key=lambda g: math.dist(g, p))
        else: NODE[c] = p; GATE.update(new); lost.remove(c); break
lost += [e for e in GATE if not all(clear(NODE[c], GATE[e]) for c in e)]
print('CHECK 상사가 곧게 못 지나는 칸', lost)

for n, me in KITS.items():
    o = bpy.data.objects.new(n, me); sc.collection.objects.link(o); bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Models', n + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='FACE', bake_anim=False)
    bpy.data.objects.remove(o)
with open(os.path.join(DATA, 'layout.tsv'), 'w', encoding='utf-8', newline='\n') as f:
    for n, x, y_, z, r in LAYOUT: f.write('\t'.join([n] + ['%.4f' % v for v in (-x, z, -y_, -r)]) + '\n')
with open(os.path.join(DATA, 'patrol.tsv'), 'w', encoding='utf-8', newline='\n') as f:   # 길 그래프: 번호, 위치, 이웃 번호들 / 두 칸 사이 통로의 위치 / 기본 순찰 순서 / 버튼 앞에 서는 자리
    ids = {c: i for i, c in enumerate(sorted(WALK))}
    for c, i in ids.items(): f.write('node\t%d\t%.3f\t0\t%.3f\t%s\n' % (i, -NODE[c][0], -NODE[c][1], ','.join(str(ids[n]) for n in NBR[c])))
    for e, p in sorted(GATE.items(), key=lambda q: sorted(q[0])): a, b = sorted(e); f.write('gate\t%d\t%d\t%.3f\t0\t%.3f\n' % (ids[a], ids[b], -p[0], -p[1]))
    f.write('route\t' + ','.join(str(ids[c]) for c in ROUTE) + '\n')
    for x, y_, r in SPOT: f.write('station\t%.3f\t0\t%.3f\t%.1f\n' % (-x, -y_, (180 - r) % 360))
tri = {n: sum(len(p.vertices) - 2 for p in m.polygons) for n, m in KITS.items()}
print('TRIS', tri); print('TOTAL', sum(tri[l[0]] for l in LAYOUT), 'OBJECTS', len(LAYOUT))

prev = os.environ.get('OFFICE_PREVIEW')
if prev:
    for n, x, y_, z, r in LAYOUT:
        o = bpy.data.objects.new(n, KITS[n]); o.location = (x, y_, z); o.rotation_euler = (0, 0, math.radians(r)); sc.collection.objects.link(o)
        if n == 'Wall_Front': o.hide_render = True
        if n == 'Clock_Hour': o.rotation_euler = (0, math.radians(179.5), 0)
        if n == 'Clock_Minute': o.rotation_euler = (0, math.radians(-6), 0)
    with bpy.data.libraries.load(os.environ['OFFICE_PLAYER']) as (a, b): b.objects = ['Player', 'Rig']; b.actions = ['Idle']
    pl, rg = b.objects; idle = b.actions[0]

    def act(r, a): r.animation_data_create(); r.animation_data.action = a; r.animation_data.action_slot = a.slots[0]
    for i, c in zip((0, 1, 3, 5), ((.85, .16, .14), (.12, .38, .85), (.95, .68, .10), (.20, .62, .28))):
        x, y_, yaw = SPOT[i]; r = rg.copy(); r.data = rg.data.copy(); r.data.pose_position = 'POSE'; m = pl.copy(); m.data = pl.data.copy(); m.parent = r
        for md in m.modifiers: md.object = r
        mt = m.data.materials[0].copy(); m.data.materials[0] = mt; next(n for n in mt.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (*c, 1)
        r.location = (x, y_, .01); r.rotation_euler = (0, 0, math.radians(yaw + 180)); sc.collection.objects.link(r); sc.collection.objects.link(m); act(r, idle)
    with bpy.data.libraries.load(os.path.join(OUT, '..', 'Boss', 'Boss.blend')) as (a, b): b.objects = ['Boss', 'Rig']; b.actions = ['BossWalk', 'BossWalkLook', 'BossLookAround', 'BossSpot']
    bs_, br = b.objects; CL = {a.name: a for a in b.actions}; sc.collection.objects.link(br); sc.collection.objects.link(bs_); br.data.pose_position = 'POSE'
    root = bpy.data.objects.new('BossRoot', None); sc.collection.objects.link(root); br.parent = root; br.animation_data_clear(); br.animation_data_create(); BSC = 1.2
    root.scale = (BSC,) * 3; sc.render.fps = 30
    # 순찰 경로를 둥근 모퉁이로 잇고, 걸음 속도에 맞춰 옮긴다
    P = [Vector(NODE[ROUTE[0]])]; line = []
    for a, b in zip(ROUTE, ROUTE[1:]): P += [Vector(GATE[E_(a, b)]), Vector(NODE[b])]
    for i, p in enumerate(P):
        if 0 < i < len(P) - 1 and (P[i - 1] - P[i + 1]).length > .01:
            a, b = p + (P[i - 1] - p).normalized() * min(.32, (P[i - 1] - p).length * .48), p + (P[i + 1] - p).normalized() * min(.32, (P[i + 1] - p).length * .48); line += [a.lerp(p, t).lerp(p.lerp(b, t), t) for t in (k / 8 for k in range(9))]
        else: line.append(p)
    cum = [0]; [cum.append(cum[-1] + (b - a).length) for a, b in zip(line, line[1:])]

    def at(s):
        i = max(0, min(len(line) - 2, next((k for k, c in enumerate(cum) if c > s), len(cum)) - 1)); d = cum[i + 1] - cum[i]; return line[i].lerp(line[i + 1], (s - cum[i]) / d if d else 0)
    RATE = 1.5; SPEED = .431 * BSC / 34 * RATE                 # 한 프레임에 가는 거리
    tr = br.animation_data.nla_tracks.new(); f, s, plan = 1, 0.0, [('BossWalkLook', 5.6), ('BossLookAround', 0), ('BossWalk', 5.2), ('BossSpot', 0)]
    yaw0 = None; f0 = int(os.environ.get('OFFICE_FROM', '0'))
    for name, dist_ in plan:
        cl = CL[name]; ln = cl.frame_range[1] - 1; st = tr.strips.new(name, f, cl); st.action_slot = cl.slots[0]
        n = round(dist_ / SPEED) if dist_ else int(ln / (1.0 if name == 'BossSpot' else 1.25)); st.scale = 1 / RATE if dist_ else n / ln; st.repeat = n / (ln * st.scale) if dist_ else 1; st.extrapolation = 'NOTHING' if name != 'BossSpot' else 'HOLD_FORWARD'
        for g in range(n + 1):
            q_ = s + dist_ * g / n; p = at(q_); d = at(q_ + .12) - at(max(0, q_ - .12)); y_ = math.atan2(d.x, -d.y)
            if yaw0 is not None: y_ = yaw0 + (y_ - yaw0 + math.pi) % math.tau - math.pi
            if name == 'BossSpot': y0_ = y_ if g == 0 else y0_; k_ = min(1, g / 10); y_ = y0_ + ((.25 - y0_ + math.pi) % math.tau - math.pi) * k_ * k_ * (3 - 2 * k_)   # 카메라 쪽으로 홱 돌아선다
            yaw0 = y_; root.location = (p.x, p.y, .014); root.rotation_euler = (0, 0, y_); root.keyframe_insert('location', frame=f + g); root.keyframe_insert('rotation_euler', frame=f + g)
        s += dist_; f += n
    LAST = f + 25
    for rot, p, c in (((38, 0, -28), 2.6, (1, .93, .82)), ((55, 0, 60), .7, (.8, .88, 1))):
        l = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); l.data.energy = p; l.data.color = c; l.data.angle = .1; l.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(l)
    w = sc.world = bpy.data.worlds.new('World'); w.use_nodes = True; bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.75, .78, .95, 1); bg.inputs[1].default_value = .55
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
    sc.view_settings.view_transform = 'Standard'; sc.render.resolution_x, sc.render.resolution_y = 1280, 720

    def view(pos, look, lens=35): cam.location = pos; cam.rotation_euler = (Vector(look) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens
    def shoot(n, *a): view(*a); sc.render.filepath = os.path.join(prev, n + '.png'); bpy.ops.render.render(write_still=True)
    print('FRAMES', LAST)
    if os.environ.get('OFFICE_VIDEO') is None:
        sc.frame_set(60); b = root.matrix_world.translation
        shoot('office_1', (0, -14.9, 14.3), (0, -.25, 0), 36); shoot('office_2', (-11.5, -12.4, 9.6), (-.6, -.3, 0), 36); shoot('office_3', (b.x + .3, b.y - 3.6, 3.0), (b.x, b.y, .7), 30); shoot('office_4', (0, -.01, 24), (0, 0, 0), 42)
    else:
        # 앞부분은 전체 화면, 뒤는 상사를 따라가는 화면. 여러 개로 나눠 동시에 찍는다
        lo, hi = map(int, os.environ['OFFICE_VIDEO'].split('-')); sc.render.resolution_x, sc.render.resolution_y = 960, 540; os.makedirs(os.path.join(prev, 'v'), exist_ok=True); cut = 150
        for f in range(max(1, lo), min(LAST, hi) + 1, 2):
            sc.frame_set(f); b = root.matrix_world.translation
            if f <= cut: view((0, -14.9, 14.3), (0, -.25, 0), 36)
            else: view((b.x * .9 + .2, b.y - 3.9, 3.5), (b.x, b.y, .65), 32)
            sc.render.filepath = os.path.join(prev, 'v', '%04d.png' % ((f + 1) // 2)); bpy.ops.render.render(write_still=True)

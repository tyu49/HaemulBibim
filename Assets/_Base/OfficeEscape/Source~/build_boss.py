"""칼퇴근 대작전의 상사(부장님)를 만들어 FBX와 색표 텍스처로 내보낸다.
플레이어 기본 캐릭터의 몸을 그대로 쓰고 원형탈모 머리, 안경, 넥타이만 더한다.

실행: blender -b Assets/_Base/BoardPlayer/Source~/BoardPlayer.blend --python 이_파일
플레이어와 같은 Rig에 스키닝해서 BoardPlayer의 애니메이션을 그대로 쓴다. 앞은 -Y다.
전용 동작 5개(BossCrawl, BossCrawlLook, BossCrawlAlert, BossPounce, BossSpot)와 잡힌 플레이어가 쓰러지는 동작 PlayerDown도 함께 넣는다. OFFICE_OUT으로 내보낼 폴더를, OFFICE_PREVIEW로 미리보기 폴더를 바꿀 수 있다.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.environ.get('OFFICE_OUT') or os.path.join(os.path.dirname(HERE), 'Boss')
os.makedirs(OUT, exist_ok=True)
sc = bpy.context.scene
player, rig = bpy.data.objects['Player'], bpy.data.objects['Rig']
rig.data.pose_position = 'REST'

# ---------- 색표: 재질 하나로 끝낸다 ----------
# 몸은 플레이어 기본 색과 같은 흰색이다
COL = dict(skin='F4F1EA', eye='292B3D', shine='FFFFFF', hair='2B2624', frame='4A2A18', gold='E2A93B', tie='9C2333', stripe='E0B04A')
KEYS = list(COL)
im = bpy.data.images.new('Boss_Palette', 64, 64); px = [1.0] * (64 * 64 * 4)
for y in range(64):
    for x in range(64):
        h = COL[KEYS[min(y // 16 * 4 + x // 16, len(KEYS) - 1)]]
        for k in range(3): px[(y * 64 + x) * 4 + k] = int(h[k * 2:k * 2 + 2], 16) / 255
im.pixels = px; im.filepath_raw = os.path.join(OUT, 'Boss_Palette.png'); im.file_format = 'PNG'; im.save()
mat = bpy.data.materials.new('Boss_Palette'); mat.use_nodes = True
bs = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); bs.inputs['Roughness'].default_value = 0.75
tx = mat.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = im; mat.node_tree.links.new(tx.outputs[0], bs.inputs['Base Color'])
cell = lambda c: ((KEYS.index(c) % 4 + .5) / 4, (KEYS.index(c) // 4 + .5) / 4)

# ---------- 도구 ----------
BONES = [g.name for g in player.vertex_groups]; B = {n: i for i, n in enumerate(BONES)}
bm = bmesh.new(); dl = bm.verts.layers.deform.new(); uvl = bm.loops.layers.uv.new('UVMap')
step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(min(1, max(0, (x - a) / (b - a))))
only = lambda name: (lambda p: {B[name]: 1.0})
HEAD = only('Head')


def torso_w(p):
    c = step(0.365, 0.445, p.z); return {B['Chest']: c, B['Hips']: 1 - c}


def paint(f, c, smooth=True):
    f.smooth = smooth
    for l in f.loops: l[uvl].uv = cell(c)


def vert(p, w):
    v = bm.verts.new(p)
    for g, x in w(Vector(p)).items():
        if x > 0.001: v[dl][g] = x
    return v


def grid(rows, col, w, closed=True, cap0=False, cap1=False):
    pick = col if callable(col) else (lambda r, i: col)
    vs = [[vert(p, w) for p in r] for r in rows]; n = len(rows[0]); fs = []
    for r in range(len(rows) - 1):
        for i in range(n if closed else n - 1):
            j = (i + 1) % n; f = bm.faces.new((vs[r][i], vs[r][j], vs[r + 1][j], vs[r + 1][i])); paint(f, pick(r, i)); fs.append(f)
    if cap0: f = bm.faces.new(vs[0][::-1]); paint(f, pick(0, 0)); fs.append(f)
    if cap1: f = bm.faces.new(vs[-1]); paint(f, pick(len(rows) - 2, 0)); fs.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=fs)


def tube(pts, rad, col, w, seg=8, flat=1.0, up=None, closed=False):
    pts = [Vector(p) for p in pts]; n = len(pts); rows = []
    for i, p in enumerate(pts):
        a, b = (pts[i - 1], pts[(i + 1) % n]) if closed else (pts[max(i - 1, 0)], pts[min(i + 1, n - 1)])
        t = (b - a).normalized(); u = up(p) if up else (Vector((0, 0, 1)) if abs(t.z) < .9 else Vector((0, -1, 0)))
        x = t.cross(u).normalized(); y = x.cross(t).normalized(); r = rad[i] if isinstance(rad, list) else rad
        rows.append([p + (x * math.cos(k) + y * math.sin(k) * flat) * r for k in (j * math.tau / seg for j in range(seg))])
    if closed: rows.append(rows[0])
    grid(rows, col, w, cap0=not closed, cap1=not closed)


def ball(c, r, col, w, n=12):
    c = Vector(c); r = Vector(r) if not isinstance(r, float) else Vector((r, r, r))
    grid([[c + Vector((r.x * math.sin(t) * math.sin(a), -r.y * math.sin(t) * math.cos(a), r.z * math.cos(t))) for a in (i * math.tau / n for i in range(n))]
          for t in (math.pi * k / 8 for k in range(1, 8))], col, w, cap0=True, cap1=True)


# ---------- 원래 몸을 덩어리별로 나눠 필요한 것만 가져온다 ----------
src = bmesh.new(); src.from_mesh(player.data); sd = src.verts.layers.deform.verify(); seen, isl = set(), []
for v in src.verts:
    if v in seen: continue
    grp, st = {v}, [v]
    while st:
        for e in st.pop().link_edges:
            for q in e.verts:
                if q not in grp: grp.add(q); st.append(q)
    seen |= grp; tot = {}
    for q in grp:
        for g, x in q[sd].items(): tot[g] = tot.get(g, 0) + x
    eye = any(f.material_index == 1 for q in grp for f in q.link_faces)
    isl.append(('Eye' if eye else BONES[max(tot, key=tot.get)], grp, sum((q.co for q in grp), Vector()) / len(grp)))


def take(name, col, off=0.0, cond=None, xf=None):
    for tag, grp, mid in isl:
        if tag.split('.')[0] != name: continue
        faces = {f for v in grp for f in v.link_faces if cond is None or cond(f, mid)}; mp = {}
        for f in faces:
            for v in f.verts:
                if v not in mp:
                    p = v.co + v.normal * off; n = bm.verts.new(xf(p, mid) if xf else p); mp[v] = n
                    for g, x in v[sd].items(): n[dl][g] = x
        for f in faces: paint(bm.faces.new([mp[v] for v in f.verts]), col, f.smooth)


for part in ('Head', 'Chest', 'Hips', 'Arm', 'Forearm', 'Hand', 'Thigh', 'Shin', 'Foot'): take(part, 'skin')
take('Eye', 'eye')

# ---------- 머리 ----------
HC, HR = Vector((0, -0.0126, 0.91)), Vector((0.2205, 0.192, 0.216))
hb = bmesh.new(); hb.from_mesh(player.data); hb.verts.ensure_lookup_table()
keep = {v.index for t, g, _ in isl if t == 'Head' for v in g}
bmesh.ops.delete(hb, geom=[v for v in hb.verts if v.index not in keep], context='VERTS'); HBV = BVHTree.FromBMesh(hb)


def head(d, off=0.0):
    d = Vector(d).normalized(); h = HBV.ray_cast(HC + d * 0.6, -d, 0.6)
    return h[0] + d * off


def face(x, z, off=0.0):
    """얼굴 정면 위의 점"""
    h = HBV.ray_cast(Vector((x, -0.6, z)), Vector((0, 1, 0)), 1.0); return h[0] + Vector((0, -off, 0))


# 정수리에서 앞으로 기운 축을 중심으로 동그랗게 비운다
TILT = math.radians(16); AXIS = Vector((0, -math.sin(TILT), math.cos(TILT))); FWD = Vector((0, -math.cos(TILT), -math.sin(TILT)))
BALD = 41


def polar(phi, rho):
    return AXIS * math.cos(rho) + (FWD * math.cos(phi) + Vector((1, 0, 0)) * math.sin(phi)) * math.sin(rho)


def hairline(phi):
    a = abs((math.degrees(phi) + 180) % 360 - 180)      # 0 앞, 180 뒤
    pts = [(0, 47.5), (18, 47), (34, 45.5), (50, 58), (66, 84), (80, 103), (92, 104), (108, 96), (128, 112), (180, 132)]
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        if a <= x1: return math.radians(y0 + (y1 - y0) * step(x0, x1, a))


N, M = 96, 14; rows = []
for k in range(M + 1):
    t = k / M; row = []
    for i in range(N):
        phi = i * math.tau / N; r0 = math.radians(BALD); r1 = hairline(phi); wid = min(1, (r1 - r0) / 0.55)
        puff = math.sin(math.pi * min(1, max(0, t))) ** 0.5 * (0.012 + 0.024 * wid) + 0.0045 * math.sin(phi * 15 + t * 2.2) * wid * math.sin(math.pi * t) - 0.004
        row.append(head(polar(phi, r0 + (r1 - r0) * t), puff))
    rows.append(row)
grid(rows, 'hair', HEAD)
# 옆머리를 길러 넘긴 몇 가닥
for y, lift, wd in ((-0.42, 0.010, 0.0085), (-0.14, 0.013, 0.0100), (0.12, 0.012, 0.0085)):
    pts, rad = [], []
    for k in range(19):
        t = k / 18; x = -0.86 + 1.52 * t
        d = AXIS * math.sqrt(max(0.05, 1 - x * x)) + Vector((1, 0, 0)) * x - FWD * (y + 0.10 * math.sin(t * math.pi) * (1 if y > 0 else 0.6))
        pts.append(head(d, 0.002 + lift * math.sin(math.pi * min(1, t * 1.05)))); rad.append(wd * (1 - 0.75 * t ** 3) * min(1, 0.5 + t * 4))
    tube(pts, rad, 'hair', HEAD, flat=0.55, up=lambda p: (p - HC).normalized())
# 번들거리는 정수리
ctr = (AXIS + FWD * 0.36 + Vector((-0.24, 0, 0))).normalized(); u = ctr.orthogonal().normalized(); v2 = ctr.cross(u)
u = (Vector((1, 0, 0)) - ctr * ctr.x).normalized(); v2 = ctr.cross(u)
grid([[head(ctr + (u * math.cos(a) * 0.150 + v2 * math.sin(a) * 0.060) * r, 0.0022) for a in (i * math.tau / 24 for i in range(24))] for r in (0.05, 0.5, 1.0)], 'shine', HEAD, cap0=True)

fup = lambda p: Vector((0, -1, 0))
# 하금테 안경: 위는 두꺼운 뿔테, 아래는 금테
GZ = 0.899
for s in (1, -1):
    def rim(a):
        c, q = math.cos(a), math.sin(a); e = 0.62
        x = (0.086 + 0.073 * math.copysign(abs(c) ** e, c)); z = GZ + (0.080 if q > 0 else 0.084) * math.copysign(abs(q) ** e, q)
        return Vector((x * s, -0.218 + 0.95 * x * x, z))
    tube([rim(i * math.tau / 48) for i in range(48)], 0.0062, 'gold', HEAD, closed=True, up=fup)
    top = [rim(math.radians(-4 + 188 * i / 24)) for i in range(25)]
    tube([p + Vector((0, -0.001, 0.002)) for p in top], [0.0085] + [0.0140] * 23 + [0.0085], 'frame', HEAD, flat=0.8, up=fup)
    tube([(0.150 * s, -0.198, GZ + 0.036), (0.190 * s, -0.160, GZ + 0.038), (0.225 * s, -0.07, GZ + 0.036), (0.228 * s, -0.015, GZ + 0.036)], 0.0095, 'frame', HEAD)
for z in (0.004, 0.030): tube([(0.014 * k / 2, -0.224 - 0.002 * (1 - k * k / 4), GZ + z + 0.003 * (1 - k * k / 4)) for k in range(-2, 3)], 0.0052, 'gold', HEAD)

# ---------- 넥타이가 얹힐 몸통 표면 ----------
tb = bmesh.new(); tb.from_mesh(player.data); tb.verts.ensure_lookup_table()
seed = max((g for t, g, _ in isl if t in ('Chest', 'Hips')), key=len); keep = {v.index for v in seed}
bmesh.ops.delete(tb, geom=[v for v in tb.verts if v.index not in keep], context='VERTS'); TBV = BVHTree.FromBMesh(tb); AX = -0.008


def torso_r(a, z):
    d = Vector((math.sin(a), -math.cos(a), 0)); h = TBV.ray_cast(Vector((0, AX, z)) + d * .6, -d, .6); r = 0.6 - h[3] if h[0] else 0.05
    return r


def surf(a, z, off=0.0):
    r = torso_r(a, z) + off; return Vector((r * math.sin(a), AX - r * math.cos(a), z))


def surf_x(x, z, off=0.0):
    a = 0.0
    for _ in range(14): a = math.asin(max(-.98, min(.98, x / (torso_r(a, z) + off))))
    return surf(a, z, off)


# ---------- 넥타이 ----------
tube([surf(i * math.tau / 40, 0.680, -0.001) for i in range(40)], 0.012, 'tie', only('Chest'), closed=True, flat=0.6)
zs = [0.655, 0.640, 0.62, 0.60, 0.58, 0.56, 0.54, 0.52, 0.50, 0.48, 0.455, 0.430, 0.395]
wd = [0.015, 0.018, 0.023, 0.027, 0.031, 0.035, 0.039, 0.042, 0.045, 0.047, 0.049, 0.046, 0.002]
rows = []
for z, h in zip(zs, wd):
    f = [surf_x(h * t, z + (0.010 * t if z < 0.65 else 0), 0.012 - 0.003 * t * t) for t in (-1, -.5, 0, .5, 1)]
    rows.append(f + [p + Vector((0, 0.008, 0)) for p in f[::-1]])
grid(rows, lambda r, i: 'stripe' if r % 3 == 2 else 'tie', torso_w, cap0=True, cap1=True)
kn = surf_x(0, 0.670, 0.016)
grid([[kn + Vector((x * k, y, z)) for x, y in ((-1, .010), (-.7, -.012), (.7, -.012), (1, .010))] for k, z in ((0.017, -0.022), (0.031, 0.018), (0.026, 0.027))], 'tie', only('Chest'), cap0=True, cap1=True)
# ---------- 마무리와 내보내기 ----------
me = bpy.data.meshes.new('Boss'); bm.to_mesh(me); bm.free(); me.materials.append(mat); me.set_sharp_from_angle(angle=math.radians(48))
boss = bpy.data.objects.new('Boss', me); sc.collection.objects.link(boss)
for b in BONES: boss.vertex_groups.new(name=b)
boss.parent = rig; boss.modifiers.new('Rig', 'ARMATURE').object = rig
bad = sum(1 for v in me.vertices if sum(g.weight for g in v.groups) < 0.5)
print('TRIS', sum(len(f.vertices) - 2 for f in me.polygons), 'UNWEIGHTED', bad)
# ---------- 상사 전용 동작 (30fps, 제자리) ----------
rig.data.pose_position = 'POSE'; sc.render.fps = 30
for a in list(bpy.data.actions):
    if not False: bpy.data.actions.remove(a)
from mathutils import Quaternion
PB = rig.pose.bones; REST = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}; DOWN = Vector((0, 0, -1))
E3 = lambda x=0, y=0, z=0: (Matrix.Rotation(math.radians(z), 3, 'Z') @ Matrix.Rotation(math.radians(y), 3, 'Y') @ Matrix.Rotation(math.radians(x), 3, 'X')).to_quaternion()
aim = lambda d: DOWN.rotation_difference(Vector(d).normalized())
L1, L2 = 0.151, 0.151


def leg(hip, ankle, inv):
    """발목 목표로 허벅지와 정강이 각도를 구한다. 무릎은 앞(-Y)으로 굽는다."""
    d = inv @ (ankle - hip); r = min(d.length, L1 + L2 - 1e-4); d.normalize(); k = math.acos(max(-1, min(1, (L1 * L1 + r * r - L2 * L2) / (2 * L1 * r))))
    ax = Vector((1, 0, 0)); side = (Quaternion(ax, -k) @ d); knee = side * L1
    q1 = aim(side); q2 = q1.inverted() @ aim(d * r - knee); return q1, q2


def key(f, q, hips, neck=(0, 0, 0)):
    """q: 뼈 이름 -> 부모 기준 회전(몸 좌표축). hips: 골반 위치 변화, neck: 머리 위치 변화"""
    for n in BONES:
        Q = q.get(n, Quaternion()); r = REST[n]; PB[n].rotation_quaternion = r.inverted() @ Q @ r; PB[n].keyframe_insert('rotation_quaternion', frame=f)
    PB['Hips'].location = REST['Hips'].inverted() @ Vector(hips); PB['Hips'].keyframe_insert('location', frame=f)
    PB['Head'].location = REST['Head'].inverted() @ Vector(neck); PB['Head'].keyframe_insert('location', frame=f)


def pose(f, hips=(0, 0, 0), hipr=(0, 0, 0), chest=(0, 0, 0), head=(0, 0, 0), feet=None, arms=None):
    feet = feet or {}; arms = arms or {}; HQ = E3(*hipr); q = {'Hips': HQ, 'Chest': E3(*chest), 'Head': E3(*head)}; hp = Vector((0, 0, .357)) + Vector(hips)
    for s, t in ((1, 'L'), (-1, 'R')):
        pos, pitch = feet.get(t, ((0.092 * s, 0, .055), 0)); q1, q2 = leg(hp + HQ @ Vector((.08 * s, 0, 0)), Vector(pos), HQ.inverted())
        q['Thigh.' + t], q['Shin.' + t] = q1, q2; q['Foot.' + t] = (HQ @ q1 @ q2).inverted() @ E3(pitch, 0, 0)
        up, fo = arms.get(t, BACK[t]); a = aim(up); q['Arm.' + t] = a; q['Forearm.' + t] = a.inverted() @ aim(fo)
    key(f, q, hips)


# 뒷짐: 왼손이 오른손 위로 겹친다
BACK = {'L': ((.075, .105, -.115), (-.165, .090, -.050)), 'R': ((-.075, .105, -.125), (.160, .085, -.075))}


def action(name, n, fn):
    a = bpy.data.actions.new(name); a.use_fake_user = True; rig.animation_data_create(); rig.animation_data.action = a
    for i in range(n + 1): fn(i + 1, i / n)
    for b in PB: b.rotation_mode = 'QUATERNION'
    return a


def track(keys):
    """(시간, 값) 사이를 부드럽게 잇는다"""
    def f(t):
        for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
            if t <= t1: k = step(t0, t1, t); return v0 + (v1 - v0) * k
        return keys[-1][1]
    return f


def spot(f, t):
    s = t * 45 / 30        # 초
    jump = track(((0, 0), (.10, -.045), (.20, .085), (.32, 0), (.40, -.030), (.52, -.008), (9, -.008)))(s); up = track(((0, 0), (.12, 0), (.30, 1), (9, 1)))(s)
    lean = track(((0, 0), (.10, 9), (.22, -13), (.42, 13), (.56, 10), (9, 10)))(s); shake = math.sin((s - .55) * math.tau * 4) * (1 if .55 < s < 1.3 else 0)
    mix = lambda a, b, k: tuple(Vector(a).lerp(Vector(b), k)); wind = track(((0, 0), (.12, 0), (.24, 1), (.36, 0), (9, 0)))(s)
    ru, rf = mix(BACK['R'][0], (-.05, -.16, -.015), up), mix(BACK['R'][1], (.03, -.2, .012 + .028 * shake), up)
    ru, rf = mix(ru, (-.13, -.02, .10), wind), mix(rf, (-.02, -.10, .17), wind)
    lu, lf = mix(BACK['L'][0], (.14, .05, -.10), up), mix(BACK['L'][1], (-.10, -.08, -.10), up)
    air = max(0, jump); feet = {T_: ((( .092 + .030 * up) * k, 0, .055 + air), 12 * air / .085) for k, T_ in ((1, 'L'), (-1, 'R'))}
    pose(f, (0, -.010 * up, jump - .012), (0, 0, 0), (lean, 0, 10 * up), (-lean * .75 + 2 * shake, 0, -10 * up), feet, {'R': (ru, rf), 'L': (lu, lf)})


# ---------- 거미처럼 기기 ----------
def limb(root, tip, pole, l1, l2):
    """root에서 tip까지 두 마디로 닿는 방향 둘을 구한다. 가운데 마디는 pole 쪽으로 꺾인다."""
    d = tip - root; r = max(.04, min(d.length, l1 + l2 - 1e-4)); d.normalize(); pole = Vector(pole); side = (pole - d * pole.dot(d)).normalized()
    c = (l1 * l1 + r * r - l2 * l2) / (2 * l1 * r); c = max(-1, min(1, c)); mid = (d * c + side * math.sqrt(1 - c * c)) * l1
    return mid.normalized(), (d * r - mid).normalized()


HAND0, FOOT0 = Vector((.285, -.235, .108)), Vector((.265, .235, .055))      # 왼쪽 손목과 발목이 땅에 닿는 자리


def crawl(f, y=.19, z=.175, x=0, pitch=74, yaw=0, roll=0, bend=0, face=(0, 0, 0), hands=None, feet=None):
    """배를 깔고 네발로 선 자세. face는 고개의 방향(앞뒤, 갸웃, 좌우)이고 몸과 상관없이 정해진다."""
    hands, feet = hands or {}, feet or {}; HQ = E3(pitch, roll, yaw); CQ = E3(0, bend, 0); W = HQ @ CQ; hp = Vector((x, y, z)); FQ = E3(*face)
    q = {'Hips': HQ, 'Chest': CQ, 'Head': W.inverted() @ FQ}
    for s, t in ((1, 'L'), (-1, 'R')):
        for up, lo, end, base, own, l1, l2, tgt, pole, flat in (
                ('Arm.', 'Forearm.', 'Hand.', W, Vector((.14 * s, 0, .266)), .165, .165, hands.get(t, HAND0 * 1), (.9 * s, .35, 1.0), E3(0, 0, 20 * s)),
                ('Thigh.', 'Shin.', 'Foot.', HQ, Vector((.08 * s, 0, 0)), .151, .151, feet.get(t, FOOT0 * 1), (.9 * s, -.35, 1.1), E3(0, 0, 38 * s))):
            p = Vector(tgt); p = Vector((p.x * s, p.y, p.z)); d1, d2 = limb(hp + base @ own, p, pole, l1, l2)
            w1 = (base @ DOWN).rotation_difference(d1) @ base; w2 = (w1 @ DOWN).rotation_difference(d2) @ w1
            q[up + t], q[lo + t], q[end + t] = base.inverted() @ w1, w1.inverted() @ w2, w2.inverted() @ flat
    key(f, q, hp - Vector((0, 0, .357)), W.inverted() @ Vector((0, -.085, .035)))


CSW, CDUTY = 0.125, 0.45


def scuttle(f, t):
    hands, feet = {}, {}
    for s, T_, ho, fo in ((1, 'L', 0, .5), (-1, 'R', .5, 0)):
        for out, base, off, lift in ((hands, HAND0, ho, .085), (feet, FOOT0, fo, .070)):
            u = (t + off + .06) % 1
            if u < CDUTY: dy, up = -CSW + 2 * CSW * u / CDUTY, 0
            else: k = (u - CDUTY) / (1 - CDUTY); dy, up = CSW - 2 * CSW * step(0, 1, k), lift * math.sin(math.pi * k)
            out[T_] = base + Vector((.03 * up / lift, dy, up))
    w = math.tau * t
    crawl(f, x=.014 * math.sin(w), z=.172 + .012 * math.cos(2 * w), yaw=13 * math.cos(w), roll=5 * math.sin(w), bend=-22 * math.cos(w), face=(-6 + 3 * math.cos(2 * w), 7 * math.sin(w), 4 * math.cos(w)), hands=hands, feet=feet)


def crawl_look(f, t):
    """미끄러지듯 멈춘 뒤 고개만 휙휙 꺾는다"""
    s = t * 48 / 30
    yaw = track(((0, 0), (.10, 0), (.17, 84), (.46, 88), (.54, -84), (.88, -88), (.96, 0), (1.42, 0), (9, 0)))(s)
    tilt = track(((0, 0), (.98, 0), (1.06, 48), (1.38, 52), (1.50, 0), (9, 0)))(s); low = track(((0, 0), (.06, 1), (.20, .25), (.98, .25), (1.06, 1), (1.40, 1), (1.55, 0), (9, 0)))(s)
    shiver = math.sin(s * math.tau * 9) * (1 if 1.08 < s < 1.38 else 0); lift = track(((0, 0), (.50, 0), (.60, 1), (.82, 1), (.90, 0), (9, 0)))(s)
    crawl(f, z=.172 - .030 * low, yaw=yaw * .10, bend=-yaw * .12, face=(-6 - 6 * (tilt > 1), tilt + 2 * shiver, yaw),
          hands={'L': HAND0 + Vector((.02, -.02, .10)) * lift})


def crawl_alert(f, t):
    """버튼 소리를 듣고 앞몸을 벌떡 세웠다가 바닥을 내리친다"""
    up = track(((0, 0), (.30, 1), (.62, 1), (.86, 0), (1, 0)))(t); hit = track(((0, 0), (.70, 0), (.88, 1), (1, .3)))(t); wave = math.sin(t * math.tau * 3) * up
    hands = {T_: HAND0.lerp(Vector((.33, -.20, .56 + .05 * k * wave)), up) for T_, k in (('L', 1), ('R', -1))}
    crawl(f, y=.19 - .10 * up, z=.172 + .055 * up - .030 * hit, pitch=74 - 56 * up, face=(-4 - 8 * up, 10 * wave, 0), hands=hands)


def pounce(f, t):
    """웅크렸다가 몸을 활짝 펴고 날아 덮친 뒤, 깔고 앉아 두 손으로 번갈아 내리친다. 앞으로 나아가는 거리는 BossPatrol이 정한다."""
    s = t * 42 / 30
    crouch = track(((0, 0), (.07, 1), (.14, 0), (9, 0)))(s); air = track(((0, 0), (.07, 0), (.20, 1), (.33, 0), (9, 0)))(s); on = track(((0, 0), (.24, 0), (.33, 1), (1.18, 1), (1.36, 0), (9, 0)))(s)
    hit = track(((0, 0), (.30, 0), (.35, 1), (.46, 0), (9, 0)))(s); beat = max(0, min(1, (s - .43) / .60)) * 3      # 0.2초마다 한 번씩 세 번
    spread = max(air, 0); up = .40 * air + .15 * on - .05 * crouch - .035 * hit; hands, feet = {}, {}
    for i, (k, T_) in enumerate(((1, 'L'), (-1, 'R'))):
        swing = math.sin(math.pi * (beat % 1)) if 0 < beat < 3 and int(beat) % 2 == i else 0
        h = HAND0 + Vector((.10 * spread, -.10 * spread, .34 * spread + up * (1 if air > .02 else 0)))
        hands[T_] = h.lerp(Vector((.20, -.20, .17 + .42 * swing)), on); feet[T_] = FOOT0 + Vector((.06 * spread + .04 * on, .16 * spread, .30 * spread))
    bob = abs(math.sin(math.pi * beat)) * .035 * on
    crawl(f, z=.172 + up + bob, pitch=74 - 26 * air + 6 * hit, bend=10 * math.sin(math.pi * beat) * on, face=(-8 + 16 * on, 14 * math.sin(math.tau * beat) * on, 0), hands=hands, feet=feet)


def down(f, t):
    """뒤로 벌러덩 넘어가 한 번 튀고 대자로 뻗는다. 원점이 누운 몸의 가운데다."""
    s = t * 24 / 30; k = track(((0, 0), (.26, 1), (9, 1)))(s); hop = track(((0, 0), (.26, 0), (.36, 1), (.48, 0), (.55, .25), (.63, 0), (9, 0)))(s)
    HQ = E3(-90 * k + 10 * hop); q = {'Hips': HQ, 'Chest': E3(-7 * hop), 'Head': E3(8 * (1 - k) + 10 * hop, 0, 24 * step(.45, .8, s))}
    for sd_, T_ in ((1, 'L'), (-1, 'R')):
        a = aim(Vector((.9 * sd_, .05, -.3)).lerp(Vector((1.0 * sd_, .06, .42 if sd_ > 0 else -.12)), k)); q['Arm.' + T_] = a
        q['Forearm.' + T_] = a.inverted() @ aim(Vector((.8 * sd_, -.05, .4 * (1 - k))).lerp(Vector((.8 * sd_, .08, .75 if sd_ > 0 else -.6)), k))
        g = aim(Vector((.15 * sd_, 0, -1)).lerp(Vector((.42 * sd_, -.05 - .5 * hop, -1)), k)); q['Thigh.' + T_] = g; q['Shin.' + T_] = g.inverted() @ aim(Vector((.12 * sd_, .1, -1)).lerp(Vector(((.30 if sd_ > 0 else .75) * sd_, .02, -1)), k))
    key(f, q, (0, -.20 * k, (.190 + .09 * hop) * k + .357 * (1 - k) - .357))


CLIPS = [action('BossCrawl', 14, scuttle), action('BossCrawlLook', 48, crawl_look), action('BossCrawlAlert', 13, crawl_alert), action('BossPounce', 42, pounce), action('BossSpot', 45, spot), action('PlayerDown', 24, down)]
print('보폭: 한 바퀴에 %.4f (크기 1 기준)' % (2 * CSW / CDUTY))
# 발이 땅을 뚫거나 뜨지 않는지 본다
for a in CLIPS:
    rig.animation_data.action = a; lo = []
    for f in range(1, int(a.frame_range[1]) + 1, 2):
        sc.frame_set(f); dg = bpy.context.evaluated_depsgraph_get(); e = boss.evaluated_get(dg); lo.append(min(v.co.z for v in e.data.vertices))
    print('CLIP', a.name, tuple(a.frame_range), '가장 낮은 점 %.3f ~ %.3f' % (min(lo), max(lo)))

bpy.ops.object.select_all(action='DESELECT'); boss.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Boss.fbx'), use_selection=True, object_types={'MESH', 'ARMATURE'}, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, mesh_smooth_type='FACE',
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0)
player.use_fake_user = True; im.pack(); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT if os.environ.get('OFFICE_OUT') else HERE, 'Boss.blend'), copy=True)

prev = os.environ.get('OFFICE_PREVIEW')
if prev:
    player.hide_render = True
    for l in [o for o in bpy.data.objects if o.type in ('LIGHT', 'CAMERA')]: bpy.data.objects.remove(l)
    for rot, p in (((50, 0, -30), 3.0), ((60, 0, 70), 1.0)):
        l = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); l.data.energy = p; l.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(l)
    sc.world = sc.world or bpy.data.worlds.new('World'); sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.8, .85, 1, 1); bg.inputs[1].default_value = .5
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
    sc.view_settings.view_transform = 'Standard'; sc.render.resolution_x = sc.render.resolution_y = 640

    def shoot(n, yaw, pitch, scale=1.25, c=(0, 0, .56)):
        Q = Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(90 - pitch), 4, 'X')
        cam.data.ortho_scale = scale; cam.matrix_world = Matrix.Translation(Vector(c) + Q.to_3x3() @ Vector((0, 0, 3))) @ Q
        sc.render.filepath = os.path.join(prev, n + '.png'); bpy.ops.render.render(write_still=True)
    for n, act, fr, yaw, pit in (('a1', 'BossCrawl', 1, 90, 8), ('a2', 'BossCrawl', 4, 90, 8), ('a3', 'BossCrawl', 8, 90, 8), ('a4', 'BossCrawl', 11, 90, 8), ('b1', 'BossCrawl', 3, 25, 30), ('b2', 'BossCrawl', 9, 0, 10), ('b3', 'BossCrawl', 5, 150, 40), ('b4', 'BossCrawlLook', 12, 25, 25),
                                 ('c1', 'BossCrawlLook', 23, 25, 25), ('c2', 'BossCrawlLook', 38, 15, 15), ('c3', 'BossCrawlAlert', 7, 30, 15), ('c4', 'BossCrawlAlert', 12, 30, 15), ('d1', 'BossPounce', 4, 60, 15), ('d2', 'BossPounce', 7, 60, 15), ('d3', 'BossPounce', 11, 60, 15), ('d4', 'BossPounce', 17, 40, 20), ('e1', 'PlayerDown', 5, 60, 20), ('e2', 'PlayerDown', 9, 60, 20), ('e3', 'PlayerDown', 12, 60, 20), ('e4', 'PlayerDown', 25, 30, 50)):
        rig.animation_data.action = bpy.data.actions[act]; sc.frame_set(fr); shoot(n, yaw, pit, 1.25, (0, 0, .36))

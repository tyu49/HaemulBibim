"""학교 미니게임의 선생님을 만들어 FBX와 색표로 내보낸다.
플레이어 기본 캐릭터의 몸에 머리카락, 선글라스, 파란 목도리만 더한다. 리볼버와 분필은 오른손에 붙은 별도 메시다.

실행: blender -b Assets/_Base/BoardPlayer/Source~/BoardPlayer.blend --python 이_파일
뼈대는 플레이어와 같다. 앞은 -Y, 캐릭터의 왼쪽은 +X다. SCHOOL_PREVIEW에 폴더를 주면 미리보기를 찍는다.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix, Quaternion
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(os.path.dirname(HERE), 'Teacher')
sc = bpy.context.scene
player, rig = bpy.data.objects['Player'], bpy.data.objects['Rig']
rig.data.pose_position = 'REST'

COL = dict(skin='F4F1EA', eye='292B3D', hair='2A2422', hair2='3D3430', scarf='2F58B0', scarf2='24478F', lens='15161B', frame='0C0C10',
           glint='6E7C96', temple='E9E6DF', steel='8C95A3', steel2='5A626F', grip='7A4526', chalk='FFFFFF', hole='1A1A1E')
KEYS = list(COL)
im = bpy.data.images.new('Teacher_Palette', 64, 64); px = [1.0] * (64 * 64 * 4)
for y in range(64):
    for x in range(64):
        h = COL[KEYS[min(y // 16 * 4 + x // 16, len(KEYS) - 1)]]
        for k in range(3): px[(y * 64 + x) * 4 + k] = int(h[k * 2:k * 2 + 2], 16) / 255
im.pixels = px; im.filepath_raw = os.path.join(OUT, 'Teacher_Palette.png'); im.file_format = 'PNG'; im.save()
mat = bpy.data.materials.new('Teacher_Palette'); mat.use_nodes = True
bs = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); bs.inputs['Roughness'].default_value = .75
tx = mat.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = im; mat.node_tree.links.new(tx.outputs[0], bs.inputs['Base Color'])
cell = lambda c: ((KEYS.index(c) % 4 + .5) / 4, (KEYS.index(c) // 4 + .5) / 4)

BONES = [g.name for g in player.vertex_groups]; B = {n: i for i, n in enumerate(BONES)}
step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(min(1, max(0, (x - a) / (b - a))))
only = lambda name: (lambda p: {B[name]: 1.0})
HEAD, CHEST, HAND = only('Head'), only('Chest'), only('Hand.R')


def start():
    global bm, dl, uvl
    bm = bmesh.new(); dl = bm.verts.layers.deform.new(); uvl = bm.loops.layers.uv.new('UVMap')


start()


def paint(f, c, smooth=True):
    f.smooth = smooth
    for l in f.loops: l[uvl].uv = cell(c)


def vert(p, w):
    v = bm.verts.new(p)
    for g, x in w(Vector(p)).items():
        if x > .001: v[dl][g] = x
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


# ---------- 원래 몸 ----------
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
    isl.append(('Eye' if eye else BONES[max(tot, key=tot.get)], grp)); mp = {}
    if eye: continue      # 선글라스에 가려 보이지 않는다
    for q in grp:
        n = bm.verts.new(q.co); mp[q] = n
        for g, x in q[sd].items(): n[dl][g] = x
    for f in {f for q in grp for f in q.link_faces}: paint(bm.faces.new([mp[q] for q in f.verts]), 'eye' if eye else 'skin', f.smooth)


def surface(tags):
    b = bmesh.new(); b.from_mesh(player.data); b.verts.ensure_lookup_table()
    grp = max((g for t, g in isl if t in tags), key=len); keep = {v.index for v in grp}
    bmesh.ops.delete(b, geom=[v for v in b.verts if v.index not in keep], context='VERTS'); return BVHTree.FromBMesh(b)


HC = Vector((0, -.0126, .91)); HBV, TBV, AX = surface(('Head',)), surface(('Chest', 'Hips')), -.008


def head(d, off=0.0):
    d = Vector(d).normalized(); h = HBV.ray_cast(HC + d * .6, -d, .6); return h[0] + d * off


def torso(a, z, off=0.0):
    d = Vector((math.sin(a), -math.cos(a), 0)); h = TBV.ray_cast(Vector((0, AX, z)) + d * .6, -d, .6); r = (.6 - h[3] if h[0] else .05) + off
    return Vector((r * math.sin(a), AX - r * math.cos(a), z))


# ---------- 머리카락: 가르마를 타서 오른쪽으로 크게 넘긴 머리 ----------
def hairline(phi):
    a = abs((math.degrees(phi) + 180) % 360 - 180)      # 0 앞, 180 뒤
    pts = [(0, 50), (30, 50), (52, 62), (68, 92), (82, 106), (94, 104), (108, 98), (128, 114), (180, 128)]
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        if a <= x1: return math.radians(y0 + (y1 - y0) * step(x0, x1, a))


polar = lambda phi, rho: Vector((math.sin(phi) * math.sin(rho), -math.cos(phi) * math.sin(rho), math.cos(rho)))
N, M = 72, 14; rows = []
for k in range(1, M + 1):
    t = k / M; row = []
    for i in range(N):
        phi = i * math.tau / N; rho = hairline(phi) * t; d = polar(phi, rho)
        puff = .046 * (1 - t ** 5) ** .5 * (.62 + .38 * max(0, d.z)) + .005 * math.sin(phi * 13 + t * 2) * math.sin(math.pi * t) - .003
        row.append(head(d, puff))
    rows.append(row)
grid(rows, 'hair', HEAD, cap0=True)
# 앞머리 가닥. PART에서 시작해 오른쪽 이마를 덮고 끝이 살짝 뜬다
PART = Vector((.42, -.42, .80))
LOCKS = [((-.02, -.86, .50), .040, .012), ((-.26, -.80, .50), .044, .016), ((-.50, -.70, .46), .046, .022), ((-.72, -.56, .38), .046, .032), ((-.90, -.34, .28), .044, .042),
         ((-.98, -.10, .24), .042, .040), ((.66, -.64, .42), .034, .010), ((.86, -.38, .30), .036, .014), ((-.60, .10, .90), .050, .016), ((-.30, .55, .85), .050, .014), ((.35, .5, .85), .046, .012)]
for li, (end, r, fly) in enumerate(LOCKS):
    end = Vector(end); pts, rad = [], []
    for k in range(11):
        t = k / 10; d = PART.normalized().lerp(end.normalized(), t); arch = math.sin(math.pi * min(1, t * .9 + .1))
        pts.append(head(d, .020 + .030 * arch + fly * t ** 3)); rad.append(r * (.45 + .75 * math.sin(math.pi * min(1, .15 + t * .72))) * (1 - .72 * t ** 4))
    tube(pts, rad, 'hair2' if li % 3 == 1 else 'hair', HEAD, flat=.55, up=lambda p: (p - HC).normalized())

# ---------- 선글라스 ----------
GZ = .898
front = lambda x: -.224 + .95 * x * x
fup = lambda p: Vector((0, -1, 0))
for s in (1, -1):
    def rim(a, k=1.0, out=0.0):
        c, q = math.cos(a), math.sin(a); e = .60
        x = .088 + .074 * k * math.copysign(abs(c) ** e, c) * (1.0 if q > 0 else .93); z = GZ + (.056 if q > 0 else .066) * k * math.copysign(abs(q) ** e, q)
        return Vector((x * s, front(x) - out, z))
    ring = [i * math.tau / 32 for i in range(32)]
    grid([[rim(a, k, .006 * (1 - k * k)) for a in ring] for k in (.05, .5, .97)], 'lens', HEAD, cap0=True)
    tube([rim(a, 1.0, .002) for a in ring], .0105, 'frame', HEAD, closed=True, up=fup, seg=6)
    for x0, wd in ((.060, .020), (.092, .008)):       # 렌즈에 비친 빛
        q = [(x0, .034), (x0 + wd, .034), (x0 + wd - .034, -.030), (x0 - .034, -.030)]
        grid([[Vector((x, front(x if s > 0 else -x) - .0105, GZ + z)) for x, z in ((q[0][0] + (.088 - .072) + .0, q[0][1]), (q[1][0] + .016, q[1][1]))],
              [Vector((x, front(x) - .0105, GZ + z)) for x, z in ((q[3][0] + .016, q[3][1]), (q[2][0] + .016, q[2][1]))]] if s > 0 else
             [[Vector((-.176 + x, front(-.176 + x) - .0105, GZ + z)) for x, z in ((q[0][0] + .016, q[0][1]), (q[1][0] + .016, q[1][1]))],
              [Vector((-.176 + x, front(-.176 + x) - .0105, GZ + z)) for x, z in ((q[3][0] + .016, q[3][1]), (q[2][0] + .016, q[2][1]))]], 'glint', HEAD, closed=False)
    tube([(.158 * s, front(.158) - .002, GZ + .034), (.196 * s, -.160, GZ + .036), (.229 * s, -.07, GZ + .034), (.232 * s, .0, GZ + .030)], .0120, 'temple', HEAD, flat=.7)
tube([(.016 * k / 2, -.229, GZ + .024 + .003 * (1 - k * k / 4)) for k in range(-2, 3)], .0095, 'frame', HEAD)

# ---------- 파란 목도리: 두 겹으로 두르고 한쪽 끝을 앞으로 늘어뜨린다 ----------
for z, off, r, col, tilt, ph in ((.640, .030, .046, 'scarf2', .010, 0), (.690, .052, .046, 'scarf', .020, .7)):
    n = 40; pts = [torso(a, min(z, .672), off + .006 * math.sin(3 * a + ph)) + Vector((0, 0, z - min(z, .672) + tilt * math.cos(a + ph) * -1)) for a in (i * math.tau / n for i in range(n))]
    tube(pts, [r * (1 + .10 * math.sin(5 * i * math.tau / n + ph)) for i in range(n)], col, CHEST, closed=True, flat=.78, seg=10)
rows = []
for k in range(9):
    t = k / 8; z = .665 - .235 * t; a0 = .42 + .05 * t; hw = .048 + .016 * t
    f = [torso(a0 + u * hw / .16, z, .040 - .012 * t - .006 * u * u) for u in (-1, -.5, 0, .5, 1)]
    rows.append(f + [p + Vector((-.010, .020, 0)) for p in f[::-1]])
grid(rows, lambda r, i: 'scarf2' if r == 6 else 'scarf', lambda p: {B['Chest']: step(.365, .445, p.z), B['Hips']: 1 - step(.365, .445, p.z)}, cap0=True, cap1=True)
kn = torso(.36, .668, .080); grid([[kn + Vector((x * k, y * k, z)) for x, y in ((math.cos(i * math.tau / 10) * .046, math.sin(i * math.tau / 10) * .036) for i in range(10))] for k, z in ((.4, -.045), (.95, -.026), (1.08, 0), (.95, .026), (.4, .045))], 'scarf', CHEST, cap0=True, cap1=True)


def finish(name):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(mat); me.set_sharp_from_angle(angle=math.radians(48))
    ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob)
    for b in BONES: ob.vertex_groups.new(name=b)
    ob.parent = rig; ob.modifiers.new('Rig', 'ARMATURE').object = rig; print('TRIS', name, sum(len(f.vertices) - 2 for f in me.polygons)); return ob


teacher = finish('Teacher')

# ---------- 손에 드는 것: 팔을 앞으로 뻗은 자세(앞 -Y, 위 +Z)로 만들어 쉬는 자세로 되돌린다 ----------
DOWN = Vector((0, 0, -1)); hb = rig.data.bones['Hand.R']; GRIP = hb.head_local.lerp(hb.tail_local, .55)
AIMQ = DOWN.rotation_difference(Vector((0, -1, 0))).inverted().to_matrix()
held = lambda p: GRIP + AIMQ @ Vector(p)


def rod(a, b, r, col, seg=14, r2=None):
    a, b = Vector(a), Vector(b); t = (b - a).normalized(); x = t.orthogonal().normalized(); y = t.cross(x)
    grid([[held(p + (x * math.cos(k) + y * math.sin(k)) * q) for k in (j * math.tau / seg for j in range(seg))] for p, q in ((a, r), (b, r2 or r))], col, HAND, cap0=True, cap1=True)


def slab(pts, w, col):
    """YZ 옆모습을 좌우로 두껍게"""
    grid([[held((x, y, z)) for y, z in pts] for x in (-w, w)], col, HAND, cap0=True, cap1=True)


start()
G = 1.25
sg = lambda pts: [(y * G, z * G) for y, z in pts]
rod((0, -.075 * G, .075 * G), (0, -.30 * G, .075 * G), .0165 * G, 'steel'); rod((0, -.30 * G, .075 * G), (0, -.304 * G, .075 * G), .010 * G, 'hole')
rod((0, -.08 * G, .046 * G), (0, -.24 * G, .046 * G), .0085 * G, 'steel2')
rod((0, .005 * G, .062 * G), (0, -.085 * G, .062 * G), .034 * G, 'steel2', 6); rod((0, -.004 * G, .062 * G), (0, -.076 * G, .062 * G), .037 * G, 'steel', 12)
slab(sg([(.035, .105), (-.10, .103), (-.10, .092), (.035, .090)]), .012 * G, 'steel'); slab(sg([(.035, .100), (.045, .030), (.010, .020), (-.095, .022), (-.095, .034), (.004, .036), (.008, .100)]), .014 * G, 'steel')
slab(sg([(.045, .060), (.030, -.010), (.050, -.085), (.092, -.075), (.075, -.005), (.072, .050)]), .018 * G, 'grip')
slab(sg([(.040, .100), (.075, .125), (.080, .112), (.052, .080)]), .007 * G, 'steel2'); slab(sg([(-.292, .090), (-.292, .108), (-.270, .090)]), .004 * G, 'steel2')
tube([held((0, y * G, z * G)) for y, z in ((.012, .022), (.008, -.012), (-.022, -.020), (-.046, -.006), (-.046, .024))], .0055 * G, 'steel2', HAND, seg=6)
gun = finish('Revolver')
start(); rod((0, -.02, .03), (0, -.105, .055), .0115, 'chalk', 8); chalk = finish('Chalk')

# ---------- 동작 (30fps, 제자리) ----------
rig.data.pose_position = 'POSE'; sc.render.fps = 30
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
PB = rig.pose.bones; REST = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}
E3 = lambda x=0, y=0, z=0: (Matrix.Rotation(math.radians(z), 3, 'Z') @ Matrix.Rotation(math.radians(y), 3, 'Y') @ Matrix.Rotation(math.radians(x), 3, 'X')).to_quaternion()
aim = lambda d: DOWN.rotation_difference(Vector(d).normalized())
L1 = L2 = .151
mix = lambda a, b, k: tuple(Vector(a).lerp(Vector(b), k))


def leg(hip, ankle, inv):
    d = inv @ (ankle - hip); r = min(d.length, L1 + L2 - 1e-4); d.normalize(); k = math.acos(max(-1, min(1, (L1 * L1 + r * r - L2 * L2) / (2 * L1 * r))))
    side = Quaternion((1, 0, 0), -k) @ d; q1 = aim(side); return q1, q1.inverted() @ aim(d * r - side * L1)


def key(f, q, hips):
    for n in BONES:
        r = REST[n]; PB[n].rotation_quaternion = r.inverted() @ q.get(n, Quaternion()) @ r; PB[n].keyframe_insert('rotation_quaternion', frame=f)
    PB['Hips'].location = REST['Hips'].inverted() @ Vector(hips); PB['Hips'].keyframe_insert('location', frame=f)


BACK = ((.075, .105, -.115), (-.165, .090, -.050)); HIPS = ((.20, .06, -.10), (-.10, -.10, -.10))
flip = lambda arm: tuple((-x, y, z) for x, y, z in arm)


def pose(f, hips=(0, 0, 0), chest=(0, 0, 0), look=(0, 0, 0), right=None, left=BACK, wide=0, hipr=(0, 0, 0)):
    HQ = E3(*hipr); q = {'Hips': HQ, 'Chest': E3(*chest), 'Head': E3(*look)}; hp = Vector((0, 0, .357)) + Vector(hips)
    for s, t, arm in ((1, 'L', left), (-1, 'R', right or flip(BACK))):
        q1, q2 = leg(hp + HQ @ Vector((.08 * s, 0, 0)), Vector(((.092 + wide) * s, 0, .055)), HQ.inverted())
        q['Thigh.' + t], q['Shin.' + t], q['Foot.' + t] = q1, q2, (HQ @ q1 @ q2).inverted()
        a = aim(arm[0]); q['Arm.' + t] = a; q['Forearm.' + t] = a.inverted() @ aim(arm[1])
    key(f, q, hips)


def track(*keys):
    def f(t):
        for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
            if t <= t1: return v0 + (v1 - v0) * step(t0, t1, t)
        return keys[-1][1]
    return f


def action(name, n, fn):
    a = bpy.data.actions.new(name); a.use_fake_user = True; rig.animation_data_create(); rig.animation_data.action = a
    for b in PB: b.rotation_mode = 'QUATERNION'
    for i in range(n + 1): fn(i + 1, i / n, i / 30)
    return a


WARM = ((-.62, -.62, .42), (-.10, -.42, .95))            # 칠판에 닿은 오른팔. 뒤에서도 머리에 가리지 않게 벌린다
AIMARM = ((.06, -1, .10), (.10, -1, .06))


def write(f, t, s):
    w = math.tau * t; j = math.sin(w * 8); k = math.sin(w * 6 + .5)
    arm = ((WARM[0][0] + .10 * math.sin(w * 2), WARM[0][1], WARM[0][2] + .07 * k), (WARM[1][0] + .16 * j, WARM[1][1], WARM[1][2] + .10 * k))
    pose(f, (.010 * math.sin(w * 2), 0, -.006 + .006 * math.cos(w * 4)), (3, 0, 5 * math.sin(w * 2)), (-7 + 2 * math.sin(w * 4), 4 * math.sin(w * 2), -5 * math.sin(w * 2)), arm)


def halt(f, t, s):
    """분필이 뚝 멈추고 어깨가 솟은 뒤 고개가 천천히 옆으로 돈다"""
    jolt = track((0, 0), (.08, 1), (.22, .35), (9, .35))(s); turn = track((0, 0), (.16, 0), (.50, 1), (9, 1))(s)
    pose(f, (0, 0, .020 * jolt), (-6 * jolt, 0, -8 * turn), (-9 * jolt, 9 * turn, -62 * turn), (mix(WARM[0], (-.35, -.62, .40), turn), mix(WARM[1], (-.15, -.40, .95), turn)))


def watch(f, t, s):
    """허리에 손을 얹고 몸을 숙인 채 훑어본다. 처음 자세는 정면이다"""
    w = math.tau * t; yaw = 34 * math.sin(w) + 5 * math.sin(w * 3)
    pose(f, (0, -.012, -.022), (13 + 2 * math.sin(w * 2), 0, yaw * .25), (-9, 7 * math.sin(w), yaw * .75), flip(HIPS), HIPS, .035)


def draw(f, t, s):
    dip = track((0, 0), (.13, 1), (.20, 1), (.36, 0), (9, 0))(s); up = track((0, 0), (.18, 0), (.33, 1), (9, 1))(s); over = track((0, 0), (.33, 0), (.38, 1), (.47, 0), (9, 0))(s)
    hip = ((-.22, .16, -.16), (-.05, -.06, -.20)); a, b = mix(flip(HIPS)[0], hip[0], dip), mix(flip(HIPS)[1], hip[1], dip); a, b = mix(a, AIMARM[0], up), mix(b, AIMARM[1], up)
    pose(f, (0, -.012, -.022 - .012 * dip), (13 - 13 * up, 0, 6 * dip + 14 * up), (-9 + 9 * up, 6 * up, -14 * up), (a, (b[0], b[1], b[2] + .25 * over)), HIPS, .035)


def fire(f, t, s):
    k = track((0, 0), (.04, 1), (.12, .85), (.42, 0), (9, 0))(s)
    pose(f, (0, -.012 + .035 * k, -.022), (-15 * k, 0, 14 + 7 * k), (-7 * k, 6, -14 - 4 * k), (mix(AIMARM[0], (.02, -.65, .75), k), mix(AIMARM[1], (.05, -.25, 1), k)), HIPS, .035)


def blow(f, t, s):
    """총구의 연기를 후 불고 허리로 내린다"""
    up = track((0, 0), (.26, 1), (.86, 1), (1.12, 0), (9, 0))(s); end = track((0, 0), (.86, 0), (1.12, 1), (9, 1))(s); puff = track((0, 0), (.34, 0), (.48, 1), (.76, 1), (.88, 0), (9, 0))(s)
    a, b = mix(AIMARM[0], (-.55, -.62, -.15), up), mix(AIMARM[1], (.42, -.42, .85), up); a, b = mix(a, flip(HIPS)[0], end), mix(b, flip(HIPS)[1], end)
    pose(f, (0, -.012, -.022), (-4 * up + 6 * puff + 13 * end, 0, 14 * (1 - end)), (5 * puff - 9 * end, 6 * (1 - end), (-14 - 8 * up) * (1 - end)), (a, b), HIPS, .035)


def shot(f, t, s):
    """총에 맞은 플레이어. 뒤로 넘어가 한 번 튀고 대자로 뻗는다. 날아가는 거리는 SchoolDanceSeat가 정한다"""
    k = track((0, 0), (.30, 1), (9, 1))(s); hop = track((0, 0), (.42, 0), (.54, 1), (.68, 0), (9, 0))(s); HQ = E3(-90 * k + 14 * hop); fly = track((0, 0), (.08, 1), (.40, .6), (.60, 0), (9, 0))(s)
    q = {'Hips': HQ, 'Chest': E3(16 * fly - 7 * hop), 'Head': E3(26 * fly + 10 * hop, 0, 24 * step(.55, .9, s))}
    for sd_, T_ in ((1, 'L'), (-1, 'R')):
        a = aim(mix((.5 * sd_, -1, .5), (1.0 * sd_, .06, .42 if sd_ > 0 else -.12), 1 - fly)); q['Arm.' + T_] = a; q['Forearm.' + T_] = a.inverted() @ aim(mix((.3 * sd_, -1, .5), (.8 * sd_, .08, .75 if sd_ > 0 else -.6), 1 - fly))
        g = aim(mix((.42 * sd_, -.05 - .5 * hop, -1), (.25 * sd_, -1, -.6), fly)); q['Thigh.' + T_] = g; q['Shin.' + T_] = g.inverted() @ aim(mix((.30 * sd_, .02, -1), (.2 * sd_, -1, -.8), fly))
    key(f, q, (0, -.20 * k, (.190 + .06 * hop) * k + .357 * (1 - k) - .357))


CLIPS = [action('TeacherWrite', 60, write), action('TeacherHalt', 18, halt), action('TeacherWatch', 90, watch), action('TeacherDraw', 16, draw), action('TeacherFire', 15, fire), action('TeacherBlow', 36, blow), action('PlayerShot', 32, shot)]
bpy.ops.object.select_all(action='DESELECT')
for o in (teacher, gun, chalk, rig): o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Teacher.fbx'), use_selection=True, object_types={'MESH', 'ARMATURE'}, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, mesh_smooth_type='FACE',
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0)

prev = os.environ.get('SCHOOL_PREVIEW')
if prev:
    player.hide_render = True
    for l in [o for o in bpy.data.objects if o.type in ('LIGHT', 'CAMERA')]: bpy.data.objects.remove(l)
    for rot, p in (((50, 0, -30), 3.0), ((60, 0, 70), 1.0)):
        l = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); l.data.energy = p; l.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(l)
    sc.world = sc.world or bpy.data.worlds.new('World'); sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.8, .85, 1, 1); bg.inputs[1].default_value = .5
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
    sc.view_settings.view_transform = 'Standard'; sc.render.resolution_x = sc.render.resolution_y = 420
    tiles = []
    for n, (act, fr, yaw, pit, scl, z, hold) in enumerate((('TeacherWatch', 1, 0, 5, .62, .88, 0), ('TeacherWatch', 1, 40, 12, .62, .88, 0), ('TeacherWatch', 1, -50, 12, .62, .88, 0), ('TeacherWrite', 9, 180, 15, 1.4, .6, 1), ('TeacherWrite', 20, 100, 10, 1.4, .6, 1), ('TeacherHalt', 18, 180, 10, 1.4, .6, 1),
                                                          ('TeacherWatch', 20, 0, 8, 1.4, .6, 0), ('TeacherDraw', 6, 30, 8, 1.4, .6, 2), ('TeacherDraw', 17, 40, 8, 1.4, .6, 2), ('TeacherFire', 3, 70, 8, 1.4, .6, 2), ('TeacherBlow', 16, 25, 8, 1.4, .6, 2), ('PlayerShot', 9, 70, 10, 1.4, .5, 0))):
        rig.animation_data.action = bpy.data.actions[act]; sc.frame_set(fr); chalk.hide_render = hold != 1; gun.hide_render = hold != 2
        Q = Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(90 - pit), 4, 'X'); cam.data.ortho_scale = scl; cam.matrix_world = Matrix.Translation(Vector((0, 0, z)) + Q.to_3x3() @ Vector((0, 0, 3))) @ Q
        sc.render.filepath = os.path.join(prev, 't%02d.png' % n); bpy.ops.render.render(write_still=True); tiles.append(sc.render.filepath)
    import numpy as np
    A = [np.array(bpy.data.images.load(p).pixels[:]).reshape(420, 420, 4) for p in tiles]
    sheet = np.concatenate([np.concatenate(A[r * 4:r * 4 + 4], 1) for r in (2, 1, 0)], 0); o = bpy.data.images.new('sheet', 1680, 1260); o.pixels = sheet.ravel().tolist(); o.filepath_raw = os.path.join(prev, 'teacher.png'); o.file_format = 'PNG'; o.save()

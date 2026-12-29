"""색깔 맞추기 무대의 모델을 만들어 FBX와 색표로 내보낸다. 배치는 ColorMemoryBuilder가 한다.
실행: blender -b --factory-startup --python 이_파일
관객석(카메라)이 +Y다. Unity에서는 (x, y, z) -> (-x, z, -y)라 카메라가 -Z에 온다.
이름이 *로 시작하는 색은 스스로 빛나는 재질(Stage_Glow)을 쓴다.
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(os.path.dirname(HERE), 'Models'); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; random.seed(7)
COL = dict(floor='2A2358', floor2='3A2F75', floor3='1D1842', curtain='4B2A7E', curtain2='3A2068', curtain3='5D3796', white='F6F1FF', cream='FFE9C4',
           gold='FFC23D', gold2='E09A20', teal='23B5B0', teal2='17857F', plum='6B3FB0', plum2='50308A', dark='17142B', dark2='262142',
           steel='AEB4CC', steel2='6E7494', black='0E0C18', eye='FFFFFF', red='F0483E',
           crowd1='6E63B5', crowd2='4F6FC0', crowd3='9A5AA8', crowd4='4A9AA8', bulb='FFCB66', cyan='1CC4FF', pink='FF2E9A', violet='7A3CFF')
KEYS = list(COL); im = bpy.data.images.new('Stage_Palette', 128, 128); px = [1.0] * (128 * 128 * 4)
for y in range(128):
    for x in range(128):
        h = COL[KEYS[min(y // 16 * 8 + x // 16, len(KEYS) - 1)]]
        for k in range(3): px[(y * 128 + x) * 4 + k] = int(h[k * 2:k * 2 + 2], 16) / 255
im.pixels = px; im.filepath_raw = os.path.join(OUT, 'Stage_Palette.png'); im.file_format = 'PNG'; im.save()
MATS = [bpy.data.materials.new('Stage_Palette'), bpy.data.materials.new('Stage_Glow')]
cell = lambda c: ((KEYS.index(c) % 8 + .5) / 8, (KEYS.index(c) // 8 + .5) / 8)
R = lambda a, ax: Matrix.Rotation(math.radians(a), 4, ax)
T = Matrix.Translation


class Kit:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap'); s.x = Matrix()

    def put(s, b, col, m=None, bevel=0.0, normals=True):
        if bevel: bmesh.ops.bevel(b, geom=[e for e in b.edges if e.calc_face_angle(0) > .6], offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
        if normals: bmesh.ops.recalc_face_normals(b, faces=b.faces)
        m = s.x @ (m or Matrix()); mp = {v: s.bm.verts.new(m @ v.co) for v in b.verts}
        for f in b.faces:
            c = col(f) if callable(col) else col; n = s.bm.faces.new([mp[v] for v in f.verts]); n.smooth = True; n.material_index = int(c[0] == '*')
            for l in n.loops: l[s.uv].uv = cell(c.lstrip('*'))
        b.free()

    def box(s, c, d, col, bevel=.03, rot=None):
        b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
        for v in b.verts: v.co = Vector((v.co.x * d[0], v.co.y * d[1], v.co.z * d[2]))
        s.put(b, col, T(c) @ (R(rot[1], rot[0]) if rot else Matrix()), min(bevel, min(d) * .35))

    def cyl(s, c, r, h, col, r2=None, n=32, axis='Z', bevel=.02):
        b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h)
        s.put(b, col, T(c) @ {'Z': Matrix(), 'Y': R(-90, 'X'), 'X': R(90, 'Y')}[axis], bevel)

    def ball(s, c, r, col, sub=3):
        b = bmesh.new(); bmesh.ops.create_icosphere(b, subdivisions=sub, radius=1); r = r if isinstance(r, tuple) else (r, r, r)
        for v in b.verts: v.co = Vector((v.co.x * r[0], v.co.y * r[1], v.co.z * r[2]))
        s.put(b, col, T(c))

    def ring(s, c, r, t, col, n=32, k=8, axis='Z', flat=1.0):
        """도넛"""
        b = bmesh.new(); vs = [[b.verts.new(((r + t * math.cos(q * math.tau / k)) * math.cos(a * math.tau / n), (r + t * math.cos(q * math.tau / k)) * math.sin(a * math.tau / n), t * flat * math.sin(q * math.tau / k))) for q in range(k)] for a in range(n)]
        for a in range(n):
            for q in range(k): b.faces.new((vs[a][q], vs[(a + 1) % n][q], vs[(a + 1) % n][(q + 1) % k], vs[a][(q + 1) % k]))
        s.put(b, col, T(c) @ {'Z': Matrix(), 'Y': R(-90, 'X')}[axis])

    def tube(s, pts, r, col, k=8, flat=1.0):
        """꺾이는 점을 부드럽게 이은 관"""
        P = [Vector(p) for p in pts]; P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]; C = []
        for i in range(1, len(P) - 2):
            for j in range(8):
                t = j / 8; a, b_, c, d = P[i - 1:i + 3]; C.append(.5 * (2 * b_ + (c - a) * t + (2 * a - 5 * b_ + 4 * c - d) * t * t + (3 * b_ - a - 3 * c + d) * t ** 3))
        C.append(P[-2]); b = bmesh.new(); rows = []
        for i, p in enumerate(C):
            d = (C[min(i + 1, len(C) - 1)] - C[max(i - 1, 0)]).normalized(); u = d.cross(Vector((0, 0, 1)) if abs(d.z) < .95 else Vector((0, 1, 0))).normalized(); w = u.cross(d)
            rows.append([b.verts.new(p + u * r * math.cos(q * math.tau / k) + w * r * flat * math.sin(q * math.tau / k)) for q in range(k)])
        for i in range(len(rows) - 1):
            for q in range(k): b.faces.new((rows[i][q], rows[i + 1][q], rows[i + 1][(q + 1) % k], rows[i][(q + 1) % k]))
        b.faces.new(rows[0]); b.faces.new(rows[-1]); s.put(b, col)

    def slab(s, pts, y, th, col, bevel=.05):
        """XZ 평면의 도형을 앞뒤로 두껍게"""
        b = bmesh.new(); a = [b.verts.new((x, y - th / 2, z)) for x, z in pts]; c = [b.verts.new((x, y + th / 2, z)) for x, z in pts]; n = len(pts)
        b.faces.new(a); b.faces.new(c[::-1]); [b.faces.new((a[i], c[i], c[(i + 1) % n], a[(i + 1) % n])) for i in range(n)]; s.put(b, col, None, bevel)

    def make(s, name, sharp=35):
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); [me.materials.append(m) for m in MATS]; me.set_sharp_from_angle(angle=math.radians(sharp))
        o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); print(name, sum(len(f.vertices) - 2 for f in me.polygons)); return o


def rr(w, h, r, cx=0, cz=0, n=8):
    return [(cx + sx * (w / 2 - r) + r * math.cos(a0 + i * math.pi / 2 / n), cz + sz * (h / 2 - r) + r * math.sin(a0 + i * math.pi / 2 / n))
            for sx, sz, a0 in ((1, 1, 0), (-1, 1, math.pi / 2), (-1, -1, math.pi), (1, -1, math.pi * 1.5)) for i in range(n + 1)]


# ---------- 바닥: 방사형 줄무늬 원판. 반사가 다른 재질이라 따로 둔다 ----------
def disc(k, r0, r1, z, col, n=72):
    b = bmesh.new(); a = [[b.verts.new((r * math.cos((i - 1.5) * math.tau / n), r * math.sin((i - 1.5) * math.tau / n), z)) for r in (r0, r1)] for i in range(n)]
    for i in range(n): b.faces.new((a[i][0], a[i][1], a[(i + 1) % n][1], a[(i + 1) % n][0])).index = i
    b.faces.index_update(); b.faces.ensure_lookup_table(); k.put(b, (lambda f: col[f.index // 3 % len(col)]), None, 0)
k = Kit(); disc(k, .02, 12.6, 0, ('floor', 'floor2')); disc(k, 12.6, 13.0, 0, ('gold',)); disc(k, 13.0, 34, 0, ('floor3',)); k.make('Floor')
k = Kit(); k.ring((0, 0, .02), 12.8, .10, '*pink', 96, 6, flat=.6)
k.make('Floor_Lines')

# ---------- 한 사람 자리: 발판 여섯 개의 소켓과 입력 표시판 ----------
k = Kit(); k.cyl((0, 0, .06), 2.47, .12, 'dark2', n=48, bevel=.03); k.cyl((0, 0, .17), 2.35, .24, 'white', n=48, bevel=.05); k.ring((0, 0, .13), 2.42, .055, '*cyan', 64, 6)
k.cyl((0, 0, .30), 2.17, .04, 'plum', n=48, bevel=.01); k.cyl((0, 0, .33), .52, .05, 'cream', n=32); k.ring((0, 0, .345), .44, .03, 'gold', 32, 6)
for i in range(6):
    a = math.radians(30 + i * 60); c = (1.5 * math.cos(a), 1.5 * math.sin(a)); k.cyl((*c, .345), .63, .07, 'white', n=32, bevel=.025); k.cyl((*c, .375), .54, .03, 'dark', n=32, bevel=0)
for s in (-1, 1): k.box((s * 1.25, 2.46, .22), (.22, .30, .44), 'gold', .05)
k.x = T((0, 2.62, .42)) @ R(45, 'X'); k.box((0, 0, 0), (3.30, .16, .56), 'white', .07); k.box((0, .055, 0), (3.10, .10, .38), 'dark', .04)
for i in range(8): k.cyl((-1.33 + i * .38, .105, 0), .165, .03, 'steel2', n=20, axis='Y', bevel=0)
k.make('Station')
k = Kit(); b = bmesh.new(); prof = [(0, .17), (.20, .165), (.36, .14), (.46, .09), (.50, .02), (.50, -.05)]; n = 32      # 발판 단추
rows = [[b.verts.new((r * math.cos(i * math.tau / n), r * math.sin(i * math.tau / n), z)) for i in range(n)] for r, z in prof[1:]]; top = b.verts.new((0, 0, prof[0][1]))
for i in range(n):
    j = (i + 1) % n; b.faces.new((top, rows[0][i], rows[0][j])); [b.faces.new((rows[q][i], rows[q + 1][i], rows[q + 1][j], rows[q][j])) for q in range(len(rows) - 1)]
k.put(b, 'white'); k.make('Pad', 60)
k = Kit(); b = bmesh.new(); bmesh.ops.create_uvsphere(b, u_segments=28, v_segments=14, radius=1); bmesh.ops.delete(b, geom=[v for v in b.verts if v.co.z < -.01], context='VERTS')      # 전구. 반지름 1
for v in b.verts: v.co.z *= .62
k.put(b, 'white', None, 0, False); k.make('Bulb', 80)

# ---------- 전광판: 화면은 색을 바꾸도록 따로 둔다 ----------
W, H, Z = 14.0, 6.0, 5.0; k = Kit()
for s in (-1, 1): k.box((s * 4.6, -.3, 1.2), (.8, .8, 2.4), 'dark2', .08); k.box((s * 4.6, -.1, .14), (2.0, 2.2, .28), 'dark2', .08)
k.slab(rr(W, H, .35, 0, Z), 0, 1.0, 'dark2', .12); k.slab(rr(W - .3, H - .3, .25, 0, Z), .50, .10, 'dark', .03); k.make('Scoreboard')
k = Kit(); k.slab(rr(W - .8, H - .8, .12, 0, Z), .55, .06, 'black', .01); k.make('Screen')

# ---------- 배경 ----------
for i, (r, c) in enumerate(((10.2, '*pink'), (13.0, '*violet'), (15.8, '*cyan'))):
    k = Kit(); arc = [(r * math.cos(math.pi * t / 48), r * math.sin(math.pi * t / 48)) for t in range(49)]
    def band(r0, r1, y0, y1, col):
        b = bmesh.new(); rows = [[b.verts.new((q * x / r, y, q * z / r)) for q, y in ((r0, y0), (r1, y0), (r1, y1), (r0, y1))] for x, z in arc]
        for a in range(48):
            for q in range(4): b.faces.new((rows[a][q], rows[a + 1][q], rows[a + 1][(q + 1) % 4], rows[a][(q + 1) % 4]))
        b.faces.new(rows[0]); b.faces.new(rows[-1]); k.put(b, col)
    band(r - .55, r + .55, -.5, .4, 'plum2' if i % 2 else 'plum'); band(r - .16, r + .16, .38, .52, c)
    for t in range(1, 32): a = math.pi * t / 32; [k.ball((q * math.cos(a), .44, q * math.sin(a)), .10, '*bulb', 1) for q in (r - .37, r + .37)]
    k.make(f'Arch_{i + 1}')
k = Kit(); b = bmesh.new(); n = 180; rows = []      # 주름진 커튼
for i in range(n + 1):
    a = math.radians(-8 + 196 * i / n); q = 27 + (.55 if i % 2 else 0); rows.append([b.verts.new((q * math.cos(a), -q * math.sin(a) + 4, z)) for z in (0, 22)])
for i in range(n): b.faces.new((rows[i][0], rows[i + 1][0], rows[i + 1][1], rows[i][1]))
b.faces.index_update(); k.put(b, lambda f: ('curtain', 'curtain2', 'curtain3', 'curtain2')[f.index % 4], None, 0, False); k.make('Curtain')
for side, name in ((-1, 'Crowd_L'), (1, 'Crowd_R')):      # 관객석
    k = Kit(); GLOW = ('*pink', '*cyan', '*bulb', '*violet')
    for row in range(4):
        r0 = 15.6 + row * 1.5; h = .7 + row * .85; b = bmesh.new(); seg = 14; A = [math.radians(-6 + 62 * i / seg) for i in range(seg + 1)]
        vs = [[b.verts.new((side * r * math.cos(a), -r * math.sin(a), z)) for r, z in ((r0, 0), (r0, h), (r0 + 1.5, h), (r0 + 1.5, 0))] for a in A]
        for i in range(seg): [b.faces.new((vs[i][q], vs[i + 1][q], vs[i + 1][(q + 1) % 4], vs[i][(q + 1) % 4])) for q in range(4)]
        b.faces.new(vs[0]); b.faces.new(vs[-1]); k.put(b, 'plum2' if row % 2 else 'curtain2'); k.tube([(side * (r0 - .02) * math.cos(a), -(r0 - .02) * math.sin(a), h - .06) for a in A[::2]], .05, '*violet', 6)
        m = 9 + row
        for i in range(m):
            a = math.radians(-3 + 56 * (i + .5 * (row % 2)) / m); r = r0 + .75; p = Vector((side * r * math.cos(a), -r * math.sin(a), h))
            face = math.degrees(math.atan2(-p.y, -p.x)) - 90; k.x = T(p) @ R(face + random.uniform(-9, 9), 'Z') @ Matrix.Scale(random.uniform(.92, 1.1), 4); c = f'crowd{random.randint(1, 4)}'
            k.cyl((0, 0, .38), .34, .76, c, .24, 10, bevel=0); k.ball((0, 0, 1.02), .42, c, 2); [k.ball((s * .15, .37, 1.06), (.05, .04, .085), 'white', 1) for s in (-1, 1)]
            up = random.random() < .55
            for s in (-1, 1): k.tube([(s * .24, 0, .62), (s * .48, .08, .9 if up else .5), (s * .52, .16, 1.4 if up else .3)], .085, c, 6)
            if up: g = random.choice(GLOW); k.cyl((.52, .18, 1.72), .05, .6, g, n=8, bevel=0)
            k.x = Matrix()
    k.make(name)
k = Kit(); k.cyl((0, 0, .35), .34, .7, 'dark2', .26, 20); k.cyl((0, 0, -.02), .29, .06, '*eye', n=20, bevel=0); k.box((0, 0, .95), (.12, .12, .6), 'steel2', 0); k.make('Spotlight')
k = Kit()      # 조명이 매달린 트러스
for z in (0, .5):
    for y in (-.25, .25): k.tube([(-14, y, z), (0, y, z), (14, y, z)], .06, 'steel2', 8)
for i in range(28): x = -14 + i; [k.tube([(x, y, 0 if i % 2 else .5), (x + 1, y, .5 if i % 2 else 0)], .035, 'steel', 6) for y in (-.25, .25)]
k.make('Truss')

for o in list(sc.objects):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, o.name + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False)

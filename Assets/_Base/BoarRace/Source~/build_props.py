"""멧돼지, 사막의 장애물과 풍경을 만들어 FBX와 색표로 내보낸다. 땅과 길은 BoarRaceBuilder가 코스 데이터로 만든다.
실행: blender -b --factory-startup --python 이_파일   (BOAR_PREVIEW에 폴더를 주면 미리보기를 찍는다)
달려가는 방향이 -Y다. Unity에서는 (x, y, z) -> (-x, z, -y)라 +Z가 된다.
멧돼지는 관절마다 파일이 나뉘고 원점이 관절이다. 관절의 자리는 boar.txt에 적는다.
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(os.path.dirname(HERE), 'Props'); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; random.seed(5)
COL = dict(sand='EFC596', sand2='E6B582', sand3='F5D2A8', sand4='D59C6C', path='BF8259', path2='AE7049', path3='CB9067', rut='BF7F42',
           rock='C9683C', rock2='B4552F', rock3='DB8049', rock4='E79C62', rock5='993F28', rock6='F0B884', stone='A98A70', stone2='8F7259',
           cactus='4F9A4B', cactus2='3D8241', cactus3='6DB457', bloom='FF6B8E', bone='FBF1DA', bone2='E3D3B2', wood='A86F41', wood2='865230',
           wood3='C48B56', canvas='FFF3DA', canvas2='E9D6B0', iron='4A4B57', weed='B98A4B', weed2='96692F', scrub='A9A84F', scrub2='8B8B3E',
           hide='7A4A34', hide2='633A2A', hide3='92603F', mane='38231F', snout='D98E7C', tusk='FFF6DC', eye='FFFFFF', black='1B1620',
           saddle='8C4A2B', saddle2='6B3520', gold='FFC93C', red='EB4A3C', orange='FF9440', teal='2FB3A6', white='FBF8F0', fruit='F03E5F',
           leaf='66B84C', navy='2D3E66', cream='FFF1D2', cloud='FFE9D2')
KEYS = list(COL); im = bpy.data.images.new('Boar_Palette', 128, 128); px = [1.0] * (128 * 128 * 4)
for y in range(128):
    for x in range(128):
        h = COL[KEYS[min(y // 16 * 8 + x // 16, len(KEYS) - 1)]]
        for k in range(3): px[(y * 128 + x) * 4 + k] = int(h[k * 2:k * 2 + 2], 16) / 255
im.pixels = px; im.filepath_raw = os.path.join(OUT, 'Boar_Palette.png'); im.file_format = 'PNG'; im.save()
open(os.path.join(HERE, 'palette.txt'), 'w').write('\n'.join(KEYS))
MAT = bpy.data.materials.new('Boar_Palette')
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


# ---------- 멧돼지 ----------
JOINT = {}


def part(name, at): k = Kit(); k.x = Matrix.Translation(-Vector(at)); JOINT[name] = at; return k


# 몸통: 어깨가 솟고 엉덩이로 갈수록 낮아진다. 배는 밝고 등은 어둡다
def hide(f):
    c = f.calc_center_median(); return 'hide3' if c.z < .52 else 'hide2' if c.z > .98 else 'hide'


k = part('Boar_Body', (0, 0, 0))
k.loft([((0, -.74, .78), .22, .26, 0), ((0, -.56, .78), .36, .40, 0), ((0, -.28, .76), .42, .43, 0), ((0, .10, .70), .41, .37, 0), ((0, .46, .69), .38, .34, 0), ((0, .72, .70), .28, .26, 0), ((0, .84, .71), .13, .14, 0)], 'hide', 10, hide)
for i, (y, z, h) in enumerate(((-.70, 1.02, .20), (-.56, 1.14, .24), (-.42, 1.17, .22), (-.29, 1.17, .16))):      # 갈기
    k.prism([(y - .10, z - .10), (y + .11, z - .10), (y + .17, z + h)], 0, .13, 'mane'); [k.prism([(y - .07, z - .12), (y + .08, z - .12), (y + .16, z + h * .62)], s * .085, .09, 'mane') for s in (-1, 1)]
k.make('Boar_Body')
k = part('Boar_Blanket', (0, 0, 0))      # 몸 색으로 물들일 담요. 재질을 따로 쓴다
k.loft([((0, -.12, .74), .455, .445, 0), ((0, -.10, .74), .47, .46, 0), ((0, .42, .70), .435, .40, 0), ((0, .44, .70), .42, .38, 0)], 'white', 10); k.make('Boar_Blanket')
k = part('Boar_Saddle', (0, 0, 0))
k.loft([((0, -.10, 1.10), .20, .13, 0), ((0, .02, 1.12), .25, .09, 0), ((0, .22, 1.10), .25, .09, 0), ((0, .34, 1.14), .22, .14, 0)], 'saddle', 8); k.box((0, .35, 1.24), (.36, .07, .14), 'saddle2', .03); k.cyl((0, -.13, 1.23), .045, .16, 'saddle2', .06, 8); k.ball((0, -.13, 1.33), .065, 'gold', 1)
for y in (-.02, .30): k.loft([((0, y - .035, .72), .475, .465, 0), ((0, y + .035, .72), .475, .465, 0)], 'saddle2', 10)
for s in (-1, 1): k.rod((s * .45, .12, .95), (s * .50, .10, .66), .025, 'saddle2'); k.box((s * .51, .09, .63), (.09, .16, .045), 'iron', .01)
k.make('Boar_Saddle')

k = part('Boar_Head', (0, -.66, .80))
k.loft([((0, -.62, .80), .25, .28, 0), ((0, -.82, .80), .30, .30, 8), ((0, -1.02, .75), .24, .24, 14), ((0, -1.22, .67), .155, .16, 14), ((0, -1.36, .63), .135, .14, 8)], 'hide', 10, lambda f: 'hide3' if f.calc_center_median().z < .62 else 'hide')
k.cyl((0, -1.39, .63), .155, .07, 'snout', .145, 10, 'Y', .015); [k.cyl((s * .055, -1.435, .635), .034, .02, 'black', n=8, axis='Y', bevel=0) for s in (-1, 1)]
k.loft([((0, -.98, .55), .13, .06, 0), ((0, -1.28, .50), .10, .05, 0)], 'hide2', 8)      # 아래턱
for s in (-1, 1):
    k.rod((s * .12, -1.24, .55), (s * .24, -1.34, .62), .050, 'tusk', .042); k.rod((s * .24, -1.34, .62), (s * .27, -1.40, .80), .042, 'tusk', .008)      # 엄니
    k.ball((s * .20, -.985, .90), (.068, .05, .068), 'eye', 1); k.ball((s * .205, -1.030, .895), (.034, .022, .036), 'black', 1)
    k.box((s * .185, -1.01, .985), (.19, .07, .055), 'mane', .01, ('Y', s * 24))      # 화난 눈썹
    k.prism([(-.80, 1.00), (-.66, 1.00), (-.62, 1.26)], s * .20, .11, 'hide2'); k.prism([(-.805, 1.02), (-.70, 1.02), (-.65, 1.18)], s * .215, .09, 'snout')      # 귀
    k.rod((s * .19, -1.18, .69), (s * .30, -.72, .92), .018, 'saddle2')      # 고삐
for y, z, h in ((-.86, 1.04, .13), (-.74, 1.06, .17)): k.prism([(y - .08, z - .06), (y + .09, z - .06), (y + .14, z + h)], 0, .11, 'mane')
k.make('Boar_Head')
for name, x, y, front in (('Boar_Leg_FL', .24, -.48, 1), ('Boar_Leg_FR', -.24, -.48, 1), ('Boar_Leg_BL', .23, .52, 0), ('Boar_Leg_BR', -.23, .52, 0)):
    k = part(name, (x, y, .56)); k.rod((x, y, .62), (x, y + (.02 if front else .05), .30), .135, 'hide2', .085, 7); k.rod((x, y + (.02 if front else .05), .32), (x, y, .09), .082, 'hide2', .068, 7)
    k.cyl((x, y - .015, .05), .088, .10, 'black', .070, 7, bevel=0); k.make(name)
k = part('Boar_Tail', (0, .82, .80)); k.rod((0, .82, .80), (0, .98, .86), .028, 'hide2'); k.rod((0, .98, .86), (0, 1.06, .76), .024, 'hide2', .018); k.ball((0, 1.08, .71), (.045, .045, .075), 'mane', 1); k.make('Boar_Tail')
JOINT['Seat'] = (0, .12, 1.18)
open(os.path.join(HERE, 'boar.txt'), 'w').write('\n'.join('%s %.4f %.4f %.4f' % (n, -p[0], p[2], -p[1]) for n, p in JOINT.items()))      # Unity 좌표
k = Kit(); k.rod((0, 0, 0), (0, 0, .30), .030, 'saddle2', .024, 8); k.ball((0, 0, -.01), .038, 'gold', 1); k.cyl((0, 0, .29), .034, .04, 'gold', n=8); k.make('Whip')

# ---------- 장애물 ----------
def cactus(k, x, y, h, r, arms):
    def column(a, b, r):
        k.rod(a, b, r, 'cactus', r * .92, 8); k.ball(b, r * .93, 'cactus3', 1)
        d = Vector(b) - Vector(a)
        for i in range(4): q = Matrix.Rotation(i * math.tau / 4 + .39, 3, 'Z') @ Vector((r * .97, 0, 0)); k.rod(Vector(a) + q, Vector(b) + q * .95, r * .14, 'cactus2', n=4)
    column((x, y, 0), (x, y, h), r)
    for s, z, out, up in arms:
        k.rod((x, y, z), (x + s * out, y, z + .06), r * .66, 'cactus', n=8); k.ball((x + s * out, y, z + .06), r * .68, 'cactus', 1); column((x + s * out, y, z + .04), (x + s * out, y, z + up), r * .66)


k = Kit(); cactus(k, 0, 0, 1.75, .25, ((1, .62, .50, .62), (-1, .88, .46, .50))); k.ball((0, 0, 2.02), (.11, .11, .08), 'bloom', 1); k.ball((.50, 0, 1.40), (.08, .08, .06), 'bloom', 1); [k.ball((math.cos(a) * .36, math.sin(a) * .36, .04), (.12, .12, .08), 'stone', 1, .2) for a in (0.4, 2.3, 4.2)]; k.make('Cactus_A')
k = Kit(); cactus(k, -.16, 0, 1.15, .24, ((-1, .42, .40, .42),)); cactus(k, .26, .1, .78, .21, ()); k.ball((-.16, 0, 1.41), (.11, .11, .08), 'bloom', 1); k.ball((.26, .1, 1.0), (.09, .09, .07), 'bloom', 1); k.make('Cactus_B')
strata = lambda f: ('rock5', 'rock', 'rock3', 'rock2', 'rock4', 'rock')[int((f.calc_center_median().z + 40) * 3.1) % 6]
k = Kit(); k.ball((0, 0, .42), (.80, .62, .66), 'rock', 2, .13, pick=strata); k.ball((.52, -.34, .18), (.34, .30, .26), 'rock3', 1, .15); k.ball((-.56, .26, .16), (.30, .30, .24), 'rock2', 1, .15); k.make('Rock_A')
k = Kit(); k.ball((-.12, 0, .56), (.55, .50, .84), 'rock', 2, .13, pick=strata); k.ball((.44, .1, .30), (.42, .42, .44), 'rock2', 1, .16); k.make('Rock_B')
k = Kit()      # 소의 머리뼈와 갈비뼈
k.loft([((0, .34, .40), .20, .16, 0), ((0, .10, .42), .36, .27, 0), ((0, -.16, .34), .27, .22, 0), ((0, -.52, .20), .15, .13, 0), ((0, -.66, .18), .17, .11, 0)], 'bone', 8)
for s in (-1, 1): k.ball((s * .20, -.13, .46), (.10, .09, .10), 'black', 1); k.rod((s * .28, .10, .56), (s * .66, .08, .62), .095, 'bone2', .075, 7); k.rod((s * .66, .08, .62), (s * .86, 0, .98), .075, 'bone2', .012, 7); k.ball((s * .06, -.64, .25), (.03, .05, .03), 'black', 1)
k.make('Skull')
k = Kit()      # 부서진 마차. 두 자리를 막는다
k.box((0, 0, .62), (2.7, 1.05, .10), 'wood', .02, ('Y', 7)); [k.box((0, y, .82), (2.7, .07, .34), c, .02, ('Y', 7)) for y, c in ((-.5, 'wood3'), (.5, 'wood2'))]
for x in (-.9, 0, .9):
    p = [Vector((x, math.cos(a) * .54, .92 - x * .12 + math.sin(a) * .78)) for a in (i * math.pi / 6 for i in range(7))]; [k.rod(a, b, .035, 'wood2') for a, b in zip(p, p[1:])]
b = bmesh.new(); rows = [[b.verts.new((x, math.cos(a) * .58, .94 - x * .12 + math.sin(a) * .83 + random.uniform(-.03, .03))) for a in (i * math.pi / 6 for i in range(7))] for x in (-1.0, -.45, .1, .5)]
[b.faces.new((p[i], q[i], q[i + 1], p[i + 1])) for p, q in zip(rows, rows[1:]) for i in range(6)]; k.put(b, 'canvas', pick=lambda f: random.choice(('canvas', 'canvas', 'canvas2')))
b = bmesh.new(); rows = [[b.verts.new((x, math.cos(a) * .55, .93 - x * .12 + math.sin(a) * .80)) for a in (i * math.pi / 6 for i in range(6, -1, -1))] for x in (-1.0, -.45, .1, .5)]
[b.faces.new((p[i], q[i], q[i + 1], p[i + 1])) for p, q in zip(rows, rows[1:]) for i in range(6)]; bm_keep = b
k.put(bm_keep, 'canvas2')
def wheel(k, c, r, tilt):
    c = Vector(c); m = R(tilt, 'X'); ring = [c + m @ Vector((math.cos(a) * r, 0, math.sin(a) * r)) for a in (i * math.tau / 12 for i in range(12))]; [k.rod(ring[i], ring[(i + 1) % 12], .055, 'wood2') for i in range(12)]; [k.rod(c, ring[i], .028, 'wood3') for i in range(0, 12, 2)]; k.ball(c, .10, 'iron', 1)
wheel(k, (-.95, -.66, .50), .50, 0); wheel(k, (-.95, .66, .50), .50, 0); wheel(k, (.95, -.72, .40), .44, -18); wheel(k, (1.35, -.35, .08), .46, 84); k.make('Wagon')
k = Kit()      # 구르는 덤불. 원점이 가운데다
for i in range(34):
    ax = Vector((random.gauss(0, 1), random.gauss(0, 1), random.gauss(0, 1))).normalized(); u = ax.orthogonal().normalized(); v = ax.cross(u); r = random.uniform(.40, .60); s0 = random.uniform(0, 6.28); off = ax * random.uniform(-.22, .22)
    p = [off + (u * math.cos(s0 + j * .52) + v * math.sin(s0 + j * .52)) * r for j in range(8)]; [k.rod(a, b, .022, ('weed', 'weed2')[i % 2], n=3) for a, b in zip(p, p[1:])]
k.make('Weed')
k = Kit(); k.ball((0, 0, .34), (.25, .25, .34), 'fruit', 2); [k.ball((math.cos(a) * .235 * math.sin(p), math.sin(a) * .235 * math.sin(p), .34 + math.cos(p) * .33), .028, 'gold', 1) for a, p in ((i * 2.4, .5 + i * .17) for i in range(13))]; [k.prism([(-.06, .66), (.06, .66), (.02 * i, .86)], (i - 1) * .06, .05, 'leaf') for i in range(3)]; k.make('Fruit')

# ---------- 풍경 ----------
def mesa(k, r, h, seed, squash=1.0):
    rnd = random.Random(seed); n = 11; rows = []; b = bmesh.new(); lay = ((0, 1.35), (.12, 1.18), (.30, 1.06), (.34, .98), (.58, .93), (.62, .86), (.90, .82), (.96, .88), (1.0, .84)); wob = [1 + rnd.uniform(-.16, .16) for _ in range(n)]
    for t, w in lay: rows.append([b.verts.new((math.cos(i * math.tau / n) * r * w * wob[i], math.sin(i * math.tau / n) * r * w * wob[i] * squash, h * t + rnd.uniform(-.012, .012) * h)) for i in range(n)])
    [b.faces.new((p[i], q[i], q[(i + 1) % n], p[(i + 1) % n])) for p, q in zip(rows, rows[1:]) for i in range(n)]; b.faces.new(rows[-1][::-1])
    bands = ('sand4', 'rock2', 'rock5', 'rock', 'rock3', 'rock2', 'rock', 'rock4', 'rock6')
    def tone(f):
        z = f.calc_center_median().z / h
        return next((c for (t0, _), (t1, _), c in zip(lay, lay[1:], bands) if z < t1 - 1e-3), 'rock6')
    k.put(b, 'rock', pick=tone)


for i, (r, h, q) in enumerate(((9, 13, .8), (6, 19, 1), (14, 10, .6))): k = Kit(); mesa(k, r, h, i + 3, q); k.make('Mesa_' + 'ABC'[i], 14)
k = Kit(); mesa(k, 2.6, 13, 21); k.x = Matrix.Translation((0, 0, 12.2)); mesa(k, 3.6, 3.2, 22); k.make('Spire', 14)
k = Kit()      # 경주로를 가로지르는 바위 아치. 안쪽 너비 17m
b = bmesh.new(); rows = []
for i in range(13):
    a = math.pi * i / 12; c = Vector((math.cos(a) * 11.5, 0, math.sin(a) * 9.5)); r = 2.3 + .9 * abs(math.cos(a)) + random.uniform(-.25, .25); d = Vector((math.cos(a), 0, math.sin(a)))
    rows.append([b.verts.new(c + d * math.cos(j * math.tau / 8 + .4) * r + Vector((0, math.sin(j * math.tau / 8 + .4) * r * .95 + random.uniform(-.2, .2), 0))) for j in range(8)])
[b.faces.new((p[j], q[j], q[(j + 1) % 8], p[(j + 1) % 8])) for p, q in zip(rows, rows[1:]) for j in range(8)]; b.faces.new(rows[0]); b.faces.new(rows[-1][::-1]); k.put(b, 'rock', pick=lambda f: ('rock5', 'rock2', 'rock', 'rock3', 'rock', 'rock2', 'rock4', 'rock3', 'rock6')[min(8, max(0, int(f.calc_center_median().z / 1.45)))]); k.make('Arch', 14)
k = Kit()      # 마른 풀
for i in range(9): a = i * 2.4; l = random.uniform(.25, .5); k.rod((math.cos(a) * .05, math.sin(a) * .05, 0), (math.cos(a) * l * .7, math.sin(a) * l * .7, l), .035, ('scrub', 'scrub2')[i % 2], .004, 4)
k.make('Scrub')
k = Kit(); k.cyl((0, 0, .42), .07, .95, 'wood2', .06, 6); k.make('Post')

# ---------- 출발선과 결승선 ----------
def flags(k, a, b, cols, drop=.5):
    a, b = Vector(a), Vector(b); n = 14
    p = [a.lerp(b, i / n) - Vector((0, 0, math.sin(math.pi * i / n) * drop)) for i in range(n + 1)]
    for i in range(n): k.rod(p[i], p[i + 1], .02, 'canvas2', n=4); q = bmesh.new(); m = (p[i] + p[i + 1]) / 2; vs = [q.verts.new(v) for v in (p[i].lerp(m, .2), p[i + 1].lerp(m, .2), m - Vector((0, 0, .62)))]; ws = [q.verts.new(v.co + Vector((0, .03, 0))) for v in vs]; q.faces.new(vs); q.faces.new(ws[::-1]); [q.faces.new((vs[j], ws[j], ws[(j + 1) % 3], vs[(j + 1) % 3])) for j in range(3)]; k.put(q, cols[i % len(cols)])


for name, board in (('Gate_Start', 'red'), ('Gate_Finish', 'gold')):
    k = Kit()
    for s in (-1, 1):
        k.cyl((s * 7.9, 0, 2.7), .24, 5.4, 'wood', .19, 8, bevel=0); k.rod((s * 7.9, 0, 1.2), (s * 9.0, .3, 0), .12, 'wood2'); [k.cyl((s * 7.9, 0, z), .27, .16, 'canvas2', n=8, bevel=0) for z in (1.5, 3.9)]
        k.ball((s * 7.9, -.1, 5.75), (.30, .30, .30), 'bone', 1); k.rod((s * 8.0, -.05, 5.85), (s * 8.75, -.05, 6.35), .09, 'bone2', .015); k.rod((s * 7.8, -.05, 5.85), (s * 7.05, -.05, 6.35), .09, 'bone2', .015)
        k.ball((s * 9.0, -.9, .45), (.62, .5, .5), 'rock', 2, .14)
    k.box((0, 0, 4.85), (15.8, .26, .30), 'wood2', .03); k.box((0, -.04, 5.35), (8.2, .22, 1.25), 'wood3', .05); k.box((0, -.16, 5.35), (7.7, .08, .95), board, .03)
    if name == 'Gate_Start': [k.prism([(-.26, 5.15), (-.18, 5.15), (-.18, 5.55), (-.26, 5.55)], x, .9, 'white') for x in (-2.4, 0, 2.4)]
    else:
        for i in range(24):
            for j in range(3): k.box((-3.68 + i * .32, -.21, 5.03 + j * .32), (.32, .04, .32), 'black' if (i + j) % 2 else 'white', 0)
    flags(k, (-7.9, -.1, 4.7), (7.9, -.1, 4.7), ('red', 'gold', 'teal', 'white', 'orange')); k.make(name)
k = Kit()      # 관중석 대신 응원하는 말뚝 깃발
k.cyl((0, 0, 1.6), .06, 3.2, 'wood2', .045, 6); q = bmesh.new(); k.prism([(0, 3.15), (0, 2.35), (.95, 2.75)], 0, .05, 'red'); q.free(); k.make('Flag')
k = Kit(); k.cyl((0, 0, .45), 1.55, .9, 'rock2', 1.35, 9, bevel=.06); k.cyl((0, 0, .93), 1.30, .10, 'rock4', 1.25, 9, bevel=0); k.make('Pedestal', 14)
k = Kit(); [k.ball((x, y, z), r, 'cloud', 1, .05) for x, y, z, r in ((0, 0, 0, (3.4, 1.6, .9)), (2.6, .3, -.1, (2.2, 1.3, .6)), (-2.7, .2, -.1, (2.4, 1.3, .65)), (.6, 0, .55, (1.8, 1.2, .7)))]; k.make('Cloud', 60)
k = Kit(); k.rod((0, 0, 0), (0, 0, 2.6), .20, 'wood2', .13, 6); [k.rod((0, 0, z), (x, y, z2), .09, 'wood2', .02, 5) for z, x, y, z2 in ((1.4, 1.1, .3, 2.3), (1.9, -.9, -.2, 2.9), (2.5, .4, -.3, 3.6), (2.5, -.3, .3, 3.3))]; k.make('DeadTree')

for o in list(sc.objects):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, o.name + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False)

prev = os.environ.get('BOAR_PREVIEW')
if prev:
    MAT.use_nodes = True; tx = MAT.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = im; tx.interpolation = 'Closest'; MAT.node_tree.links.new(tx.outputs[0], next(n for n in MAT.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'])
    small = [n for n in ('Cactus_A', 'Cactus_B', 'Rock_A', 'Rock_B', 'Skull', 'Wagon', 'Weed', 'Fruit', 'Scrub', 'Whip', 'DeadTree', 'Pedestal')]
    for o in sc.objects:
        if o.name.startswith('Boar_'): o.location = JOINT[o.name]
        elif o.name in small: i = small.index(o.name); o.location = (-7.5 + (i % 6) * 3, 200 + (i // 6) * 3.2, .5 if o.name == 'Weed' else 0)
        else: i = ['Mesa_A', 'Mesa_B', 'Mesa_C', 'Spire', 'Arch', 'Gate_Start', 'Gate_Finish', 'Flag', 'Cloud', 'Post'].index(o.name); o.location = (-62 + i * 21, 500 + (0 if i < 5 else -14), 0 if o.name != 'Cloud' else 14)
    for rot, p in (((50, 0, -30), 3.2), ((60, 0, 150), .8)):
        l = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); l.data.energy = p; l.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(l)
    sc.world = bpy.data.worlds.new('World'); sc.world.use_nodes = True; bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.7, .62, .5, 1)
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_end = 2000; sc.view_settings.view_transform = 'Standard'
    for n, loc, tgt, lens in (('boar1', (2.6, -3.0, 1.7), (0, -.2, .75), 42), ('boar2', (-2.4, 3.0, 2.2), (0, 0, .75), 42), ('small', (0, 189, 6.5), (0, 201.4, .6), 38), ('big', (0, 400, 26), (0, 500, 5), 26)):
        cam.location = loc; cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; sc.render.resolution_x, sc.render.resolution_y = 900, 560; sc.render.filepath = os.path.join(prev, n + '.png'); bpy.ops.render.render(write_still=True)
print('PROPS OK')

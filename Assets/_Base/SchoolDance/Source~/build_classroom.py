"""학교 미니게임의 교실과 책상을 만들어 FBX와 색표로 내보낸다.
실행: blender -b --factory-startup --python 이_파일
칠판 쪽이 -Y다. Unity에서는 (x, y, z) -> (-x, z, -y)라 칠판이 +Z로 간다.
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(os.path.dirname(HERE), 'Classroom')
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; random.seed(4)
COL = dict(floorA='C98F56', floorB='BD8049', floorC='D39C64', wall='F3E9D2', wall2='7FB5A2', trim='FFF9EA', base='8A5A3A', board='2C6650', boardrim='A8703F', tray='8B5A32', wood='D9A566', wood2='B97F45',
           steel='7C8794', steel2='59636F', dark='30343C', white='F8F6EF', red='E0483E', blue='3F78C9', yellow='F4C34B', green='5BA860', leaf='6DBB62', pot='C96A49', cork='D2A46C', paper='FFFDF2',
           lockA='86B8D6', lockB='6FA5C6', ceil='EFEDE6', lamp='FFFBEA', sky='A9DDF5', cloud='F6FCFF', hill='7CC47F', orange='F08B45', pink='F0A0B0', curtain='F7D98B', navy='33456B', grey='B9BDC2')
KEYS = list(COL); im = bpy.data.images.new('Classroom_Palette', 128, 128); px = [1.0] * (128 * 128 * 4)
for y in range(128):
    for x in range(128):
        i = y // 16 * 8 + x // 16; h = COL[KEYS[min(i, len(KEYS) - 1)]]
        for k in range(3): px[(y * 128 + x) * 4 + k] = int(h[k * 2:k * 2 + 2], 16) / 255
im.pixels = px; im.filepath_raw = os.path.join(OUT, 'Classroom_Palette.png'); im.file_format = 'PNG'; im.save()
MATS = [bpy.data.materials.new('Classroom_Palette'), bpy.data.materials.new('Classroom_Glow')]
cell = lambda c: ((KEYS.index(c) % 8 + .5) / 8, (KEYS.index(c) // 8 + .5) / 8)


class Kit:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap'); s.x = Matrix()

    def put(s, b, col, m=None, bevel=0.0, glow=0):
        if bevel: bmesh.ops.bevel(b, geom=[e for e in b.edges if e.calc_face_angle(0) > .6], offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
        bmesh.ops.recalc_face_normals(b, faces=b.faces); m = s.x @ (m or Matrix()); mp = {v: s.bm.verts.new(m @ v.co) for v in b.verts}
        for f in b.faces:
            n = s.bm.faces.new([mp[v] for v in f.verts]); n.material_index = glow; n.smooth = True
            for l in n.loops: l[s.uv].uv = cell(col)
        b.free()

    def box(s, c, d, col, bevel=.012, rot=None, glow=0):
        b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
        for v in b.verts: v.co = Vector((v.co.x * d[0], v.co.y * d[1], v.co.z * d[2]))
        m = Matrix.Translation(c)
        if rot: m = m @ Matrix.Rotation(math.radians(rot[1]), 4, rot[0])
        s.put(b, col, m, min(bevel, min(d) * .35), glow)

    def cyl(s, c, r, h, col, r2=None, n=20, axis='Z', bevel=.006, glow=0):
        b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h)
        s.put(b, col, Matrix.Translation(c) @ {'Z': Matrix(), 'Y': Matrix.Rotation(math.pi / 2, 4, 'X'), 'X': Matrix.Rotation(math.pi / 2, 4, 'Y')}[axis], bevel, glow)

    def ball(s, c, r, col, glow=0):
        b = bmesh.new(); bmesh.ops.create_icosphere(b, subdivisions=2, radius=1)
        for v in b.verts: v.co = Vector((v.co.x * r[0], v.co.y * r[1], v.co.z * r[2]))
        s.put(b, col, Matrix.Translation(c), 0, glow)

    def make(s, name, one=False):
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); [me.materials.append(m) for m in (MATS[:1] if one else MATS)]; me.set_sharp_from_angle(angle=math.radians(38))
        o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); print(name, sum(len(f.vertices) - 2 for f in me.polygons)); return o


FY, BY, RX, H = -4.2, 6.6, 5.0, 3.1        # 칠판 벽, 뒷벽, 옆벽, 천장
# ---------- 방 ----------
k = Kit(); w = .5; n = int(RX * 2 / w)
for i in range(n):
    x = -RX + w * (i + .5); y = FY - random.random() * 1.6
    while y < BY:
        L = random.uniform(1.6, 2.6); a, b = max(y, FY), min(y + L, BY)
        if b - a > .05: k.box((x, (a + b) / 2, -.05), (w - .008, b - a - .008, .1), random.choice(('floorA', 'floorA', 'floorB', 'floorC')), .004)
        y += L
k.box((0, 1.2, -.12), (10.2, 11, .08), 'base', 0)


def wall(c, d, along, lower=True):
    """아래는 민트색 징두리, 위는 크림색"""
    if lower:
        k.box((c[0], c[1], .45), (d[0], d[1], .9), 'wall2', 0); k.box((c[0], c[1], .92), (d[0] + (.05 if along == 'y' else 0), d[1] + (.05 if along == 'x' else 0), .06), 'trim', .008)
        k.box((c[0], c[1], .06), (d[0] + (.06 if along == 'y' else 0), d[1] + (.06 if along == 'x' else 0), .12), 'base', .008); k.box((c[0], c[1], (H + .95) / 2), (d[0], d[1], H - .95), 'wall', 0)
    else: k.box(c, d, 'wall', 0)


wall((0, FY - .1), (RX * 2 + .4, .2), 'x'); wall((0, BY + .1), (RX * 2 + .4, .2), 'x'); wall((-RX - .1, 1.2), (.2, BY - FY), 'y')      # Unity에서는 문 쪽이 +X
# 창 쪽 벽: 창 세 개
WX = RX + .1; WINS = (-2.2, 1.0, 4.2); WW, W0, W1 = 2.3, 1.0, 2.65
k.box((WX, 1.2, .5), (.2, BY - FY, 1.0), 'wall2', 0); k.box((WX, 1.2, (H + W1) / 2), (.2, BY - FY, H - W1), 'wall', 0); edges = [FY] + [e for c in WINS for e in (c - WW / 2, c + WW / 2)] + [BY]
for a, b in zip(edges[::2], edges[1::2]): k.box((WX, (a + b) / 2, (W0 + W1) / 2), (.2, b - a, W1 - W0), 'wall', 0)
for c in WINS:
    for z in (W0, W1): k.box((WX - .04, c, z), (.24, WW + .1, .07), 'trim', .008)
    for y in (c - WW / 2, c, c + WW / 2): k.box((WX, y, (W0 + W1) / 2), (.1, .06, W1 - W0), 'trim', .008)
    k.box((WX, c, 2.1), (.08, WW, .04), 'trim', .006)
    for side in (-1, 1):
        for j in range(4): k.cyl((WX - .2, c + side * (WW / 2 + .02 - j * .085), 1.82), .055, 1.75, 'curtain', n=10)
    k.cyl((WX - .2, c, 2.72), .02, WW + .4, 'steel', axis='Y', n=8)
room, k = k, Kit()      # 바깥 풍경은 햇빛을 막지 않게 따로 둔다
k.box((RX + 4, 1.2, 2), (.05, 30, 12), 'sky', 0, glow=1)
for y, z, r in ((-5, 3.6, 1.0), (-1, 4.2, 1.3), (3.6, 3.5, .9), (7, 4.4, 1.2)): k.ball((RX + 3.8, y, z), (.1, r, r * .32), 'cloud', 1); k.ball((RX + 3.8, y + r * .3, z + .2), (.1, r * .5, r * .35), 'cloud', 1)
for y, r in ((-6, 3), (-1, 3.6), (4.5, 3.2), (9, 3)): k.ball((RX + 3.7, y, -1.4), (.1, r, 2.2), 'hill', 1)
k.make('Outside'); k = room
# 문
k.box((-RX + .02, -2.6, 1.1), (.08, 1.15, 2.2), 'trim', .01); k.box((-RX + .06, -2.6, 1.08), (.06, .98, 2.08), 'wood2', .01); k.box((-RX + .10, -2.6, 1.62), (.03, .62, .62), 'sky', .008); k.cyl((-RX + .13, -2.22, 1.0), .035, .10, 'steel', axis='X', n=12)
# 칠판과 교단
k.box((0, FY + .03, 1.55), (5.0, .08, 1.50), 'boardrim', .015); k.box((0, FY + .065, 1.55), (4.80, .05, 1.30), 'board', .004); k.box((0, FY + .14, .80), (4.9, .16, .05), 'tray', .01)
for x, c in ((-1.9, 'white'), (-1.75, 'yellow'), (-1.62, 'pink'), (1.5, 'white')): k.cyl((x, FY + .14, .84), .013, .1, c, axis='X', n=8)
for x in (1.85, -.9): k.box((x, FY + .14, .855), (.2, .09, .05), 'navy', .01); k.box((x, FY + .14, .89), (.2, .09, .03), 'wood', .008)
k.box((0, FY + .72, .08), (5.6, 1.4, .16), 'wood2', .02); k.box((0, FY + .72, .165), (5.5, 1.3, .02), 'wood', .006)
# 급훈 액자, 스피커, 시계
k.box((0, FY + .03, 2.66), (1.7, .06, .52), 'wood2', .015); k.box((0, FY + .055, 2.66), (1.56, .04, .40), 'paper', .004)
k.box((-2.1, FY + .1, 2.72), (.44, .2, .34), 'dark', .02); k.cyl((-2.1, FY + .21, 2.72), .11, .03, 'steel2', axis='Y')
k.cyl((2.1, FY + .04, 2.70), .24, .08, 'red', axis='Y', n=28); k.cyl((2.1, FY + .07, 2.70), .20, .06, 'paper', axis='Y', n=28); k.box((2.1, FY + .11, 2.76), (.022, .01, .13), 'dark', 0); k.box((2.14, FY + .11, 2.68), (.12, .01, .022), 'dark', 0, ('Y', 24))
# 앞벽 양쪽 게시판
for s, cols in ((-1, ('yellow', 'pink', 'blue', 'green')), (1, ('red', 'orange', 'paper', 'blue'))):
    k.box((s * 3.75, FY + .03, 1.62), (1.7, .06, 1.15), 'wood', .012); k.box((s * 3.75, FY + .05, 1.62), (1.58, .05, 1.03), 'cork', .004)
    for j, c in enumerate(cols): k.box((s * 3.75 + (-.36 if j % 2 else .36), FY + .085, 1.86 - (j // 2) * .48), (.46, .012, .36), c, .002, ('Y', random.uniform(-6, 6)))
# 교탁
k.box((-2.1, FY + 1.05, .68), (.9, .5, 1.04), 'wood', .02); k.box((-2.1, FY + 1.05, 1.22), (1.04, .62, .06), 'wood2', .012); k.box((-2.25, FY + 1.05, 1.275), (.26, .34, .05), 'blue', .008); k.box((-2.24, FY + 1.05, 1.32), (.24, .32, .04), 'red', .008, ('Z', 12))
# 뒤쪽 사물함과 게시판
for i in range(12):
    for j in range(2): x = -4.4 + i * .8; k.box((x, BY - .25, .36 + j * .62), (.78, .5, .6), 'lockA' if (i + j) % 2 else 'lockB', .012); k.box((x + .26, BY - .515, .36 + j * .62), (.05, .03, .12), 'steel2', .006)
k.box((0, BY - .02, 2.15), (6.2, .06, 1.1), 'wood', .012); k.box((0, BY - .05, 2.15), (6.05, .05, .96), 'cork', .004)
for i in range(9): k.box((-2.6 + i * .65, BY - .085, 2.15 + (.12 if i % 2 else -.1)), (.44, .012, .56), ('paper', 'yellow', 'blue', 'pink', 'green', 'orange')[i % 6], .002, ('Y', random.uniform(-7, 7)))
for x, y in ((4.5, -3.6), (-4.5, 5.6)):
    k.cyl((x, y, .22), .17, .44, 'pot', .23)
    for j in range(7): a = j * 2.4; k.ball((x + .17 * math.cos(a), y + .17 * math.sin(a), .72 + .09 * j), (.18, .18, .14), 'leaf' if j % 2 else 'green')
room = k.make('Room')
# 천장은 그림자를 만들지 않게 따로 둔다
k = Kit(); k.box((0, 1.2, H + .04), (RX * 2 + .4, BY - FY + .4, .08), 'ceil', 0)
for x in (-2.5, 2.5):
    for y in (-2.2, 1.2, 4.6): k.box((x, y, H - .04), (.34, 1.7, .08), 'white', .01); k.box((x, y, H - .09), (.24, 1.6, .04), 'lamp', .006, glow=1)
k.make('Ceiling')


def desk(k):
    k.box((0, 0, .56), (.86, .50, .045), 'wood', .014); k.box((0, .02, .47), (.74, .40, .10), 'steel', .01)
    for sx in (-1, 1):
        for sy in (-1, 1): k.cyl((sx * .37, sy * .19, .27), .020, .54, 'steel2', n=10); k.ball((sx * .37, sy * .19, .02), (.032, .032, .022), 'dark')
        k.box((sx * .37, 0, .13), (.026, .36, .026), 'steel2', .004)


def chair(k):
    k.box((0, 0, .34), (.42, .40, .035), 'wood', .012); k.box((0, .20, .62), (.42, .030, .20), 'wood', .012)
    for sx in (-1, 1): k.cyl((sx * .18, -.16, .17), .016, .34, 'steel2', n=8); k.cyl((sx * .18, .19, .36), .016, .72, 'steel2', n=8)


k = Kit(); desk(k); k.make('Desk', True)      # 위에서 춤추므로 비워 둔다
k = Kit(); chair(k); k.make('Chair', True)
k = Kit(); desk(k); k.x = Matrix.Translation((0, .42, 0)); chair(k); k.make('Desk_Empty', True)

bpy.ops.object.select_all(action='SELECT')
for o in list(sc.objects):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, o.name + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False)

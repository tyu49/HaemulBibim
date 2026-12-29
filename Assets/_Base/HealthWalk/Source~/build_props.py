"""건강걷기 코스의 장애물, 건물, 나무를 만들어 FBX와 색표로 내보낸다. 길과 땅은 HealthWalkBuilder가 코스 데이터로 만든다.
실행: blender -b --factory-startup --python 이_파일
달려가는 방향이 -Y다. Unity에서는 (x, y, z) -> (-x, z, -y)라 +Z가 된다. 한 줄의 폭은 1.5m, 길 폭은 5m.
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(os.path.dirname(HERE), 'Props'); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; random.seed(11)
COL = dict(sand='F6DFA4', sand2='EBCB86', sand3='D9B36C', plank='D9A56B', plank2='C98F56', plank3='E6B87F', post='8E5F3C', rope='F4E7C8',
           stone='D8D3C6', stone2='C5BEAE', stone3='E6E2D6', dirt='C99A66', dirt2='B98755', grass='8CCB5E', grass2='74B84F', grass3='A6D86E',
           rock='9A9CA6', rock2='7F828E', rock3='B6B8C0', trunk='9B6B43', trunk2='7C5233', leaf='4FA85A', leaf2='3E9150', leaf3='6CC066', palm='5DBB5B',
           palm2='46A24E', white='FBF8F0', cream='FFF1D2', red='EF4D43', orange='FF9440', yellow='FFCB3D', blue='3F8FE0', sky='8ED4F2',
           navy='2D3E66', teal='2FB3A6', pink='FF8FA8', dark='2B2D38', steel='A9B2BF', steel2='6E7886', glass='A8E3F7', glass2='6FBFE3',
           wood='B97F45', roof='E8604C', roof2='CC4A3B', water='5FD0F0', cap='2F7DE0', black='15161D')
KEYS = list(COL); im = bpy.data.images.new('Walk_Palette', 128, 128); px = [1.0] * (128 * 128 * 4)
for y in range(128):
    for x in range(128):
        h = COL[KEYS[min(y // 16 * 8 + x // 16, len(KEYS) - 1)]]
        for k in range(3): px[(y * 128 + x) * 4 + k] = int(h[k * 2:k * 2 + 2], 16) / 255
im.pixels = px; im.filepath_raw = os.path.join(OUT, 'Walk_Palette.png'); im.file_format = 'PNG'; im.save()
open(os.path.join(HERE, 'palette.txt'), 'w').write('\n'.join(KEYS))
MAT = bpy.data.materials.new('Walk_Palette')
cell = lambda c: ((KEYS.index(c) % 8 + .5) / 8, (KEYS.index(c) // 8 + .5) / 8)
R = lambda a, ax: Matrix.Rotation(math.radians(a), 4, ax)


class Kit:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap'); s.x = Matrix()

    def put(s, b, col, m=None, bevel=0.0):
        if bevel: bmesh.ops.bevel(b, geom=[e for e in b.edges if e.calc_face_angle(0) > .6], offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
        bmesh.ops.recalc_face_normals(b, faces=b.faces); m = s.x @ (m or Matrix()); mp = {v: s.bm.verts.new(m @ v.co) for v in b.verts}
        for f in b.faces:
            n = s.bm.faces.new([mp[v] for v in f.verts]); n.smooth = True
            for l in n.loops: l[s.uv].uv = cell(col)
        b.free()

    def box(s, c, d, col, bevel=.015, rot=None):
        b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
        for v in b.verts: v.co = Vector((v.co.x * d[0], v.co.y * d[1], v.co.z * d[2]))
        m = Matrix.Translation(c)
        if rot: m = m @ R(rot[1], rot[0])
        s.put(b, col, m, min(bevel, min(d) * .35))

    def cyl(s, c, r, h, col, r2=None, n=14, axis='Z', bevel=.008, rot=None):
        b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h)
        m = Matrix.Translation(c)
        if rot: m = m @ R(rot[1], rot[0])
        s.put(b, col, m @ {'Z': Matrix(), 'Y': R(90, 'X'), 'X': R(90, 'Y')}[axis], bevel)

    def ball(s, c, r, col, sub=2, jag=0.0, rot=None):
        b = bmesh.new(); bmesh.ops.create_icosphere(b, subdivisions=sub, radius=1); r = r if isinstance(r, tuple) else (r, r, r)
        for v in b.verts: k = 1 + random.uniform(-jag, jag); v.co = Vector((v.co.x * r[0] * k, v.co.y * r[1] * k, v.co.z * r[2] * k))
        m = Matrix.Translation(c)
        if rot: m = m @ R(rot[1], rot[0])
        s.put(b, col, m)

    def rod(s, a, b_, r, col, r2=None, n=8):
        a, b_ = Vector(a), Vector(b_); d = b_ - a; b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=d.length)
        s.put(b, col, Matrix.Translation((a + b_) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4())

    def poly(s, pts, y, th, col):
        """XZ 평면의 도형을 앞뒤로 두껍게"""
        b = bmesh.new(); a = [b.verts.new((x, y - th / 2, z)) for x, z in pts]; c = [b.verts.new((x, y + th / 2, z)) for x, z in pts]; n = len(pts)
        b.faces.new(a); b.faces.new(c[::-1]); [b.faces.new((a[i], c[i], c[(i + 1) % n], a[(i + 1) % n])) for i in range(n)]; bmesh.ops.triangulate(b, faces=[f for f in b.faces if len(f.verts) > 4]); s.put(b, col)

    def make(s, name, sharp=35):
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); me.materials.append(MAT); me.set_sharp_from_angle(angle=math.radians(sharp))
        o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); print(name, sum(len(f.vertices) - 2 for f in me.polygons))


# ---------- 뛰어넘기: 한 줄 ----------
k = Kit(); k.cyl((0, 0, .07), .62, .14, 'sand2', .56, 18, bevel=.02)      # 모래성
for x, y, h, r in ((0, 0, .46, .19), (-.34, .10, .33, .13), (.34, .08, .33, .13), (.05, -.32, .26, .12)):
    k.cyl((x, y, .10 + h / 2), r, h, 'sand', r * .86, 12, bevel=.01); [k.box((x + math.cos(a) * r * .72, y + math.sin(a) * r * .72, .13 + h), (.055, .055, .07), 'sand2', .006, ('Z', math.degrees(a))) for a in (i * math.tau / 6 for i in range(6))]
k.rod((0, 0, .5), (0, 0, .84), .012, 'wood'); k.poly([(0, .84), (.20, .77), (0, .70)], 0, .012, 'red'); k.ball((-.42, -.30, .13), (.10, .10, .05), 'pink', 1); k.make('Beach_Low')
k = Kit()
for x in (-.34, .34):      # 삼각콘과 막대
    k.box((x, 0, .025), (.38, .38, .05), 'orange'); k.cyl((x, 0, .29), .14, .48, 'orange', .035, 14); k.cyl((x, 0, .30), .118, .12, 'white', .094, 14, bevel=0)
k.box((0, 0, .46), (1.12, .05, .09), 'yellow', .012); [k.box((x, 0, .46), (.12, .056, .092), 'dark', .004) for x in (-.36, -.12, .12, .36)]; k.make('Town_Low')
k = Kit(); k.cyl((0, 0, .23), .23, 1.36, 'trunk', .21, 12, 'X', .02)
for s in (-1, 1): k.cyl((s * .685, 0, .23), .185, .02, 'plank3', n=12, axis='X', bevel=0); k.cyl((s * .695, 0, .23), .10, .02, 'plank2', n=12, axis='X', bevel=0)
k.rod((.2, 0, .38), (.32, -.12, .62), .055, 'trunk2', .035); k.ball((-.28, -.05, .45), (.20, .15, .06), 'grass2', 1); k.cyl((-.05, -.2, .33), .025, .1, 'cream'); k.ball((-.05, -.2, .39), (.075, .075, .05), 'red', 1); k.make('Hill_Low')
# ---------- 뛰어넘기: 길 전체 ----------
k = Kit()      # 옆으로 눕힌 서핑보드 줄
for i, c in enumerate(('teal', 'pink', 'yellow')):
    x = (i - 1) * 1.55; k.ball((x, 0, .26), (.84, .055, .25), c, 3); k.ball((x, -.006, .26), (.70, .058, .09), 'white', 3); k.box((x - .42, .10, .10), (.10, .26, .20), 'post'); k.box((x + .42, .10, .10), (.10, .26, .20), 'post')
k.make('Beach_Wide')
k = Kit()      # 공사장 울타리
for x in (-1.55, 0, 1.55):
    k.box((x, 0, .40), (1.46, .07, .20), 'white', .015); [k.box((x + o, -.002, .40), (.17, .076, .202), 'red', .003) for o in (-.56, -.19, .19, .56)]
    for s in (-.58, .58): k.box((x + s, 0, .17), (.07, .07, .34), 'steel2'); k.box((x + s, 0, .03), (.12, .46, .06), 'steel2')
    k.cyl((x, 0, .555), .075, .10, 'yellow', .05, 10)
k.make('Town_Wide')
k = Kit(); k.cyl((0, 0, .24), .25, 4.7, 'trunk', .20, 12, 'X', .02); k.cyl((-2.36, 0, .24), .20, .03, 'plank3', n=12, axis='X', bevel=0); k.cyl((2.36, 0, .24), .16, .03, 'plank3', n=12, axis='X', bevel=0)
for x, d in ((-1.3, -.1), (.2, .1), (1.5, -.08)): k.ball((x, d, .43), (.34, .18, .08), 'grass2', 1)
k.rod((1.9, 0, .4), (2.2, .1, .8), .05, 'trunk2', .03); k.ball((2.2, .1, .85), (.2, .2, .14), 'leaf3', 1); k.make('Hill_Wide')
# ---------- 미끄러져 지나가기: 아래 0.7m가 비어 있다 ----------
k = Kit()      # 비치발리볼 네트
for s in (-1, 1): k.cyl((s * 2.45, 0, .95), .07, 1.9, 'yellow', n=12); k.ball((s * 2.45, 0, 1.92), .10, 'red', 2); k.cyl((s * 2.45, 0, .12), .15, .24, 'red', .11, 12)
for z, h in ((1.72, .10), (.80, .08)): k.box((0, 0, z), (4.85, .05, h), 'white', .008)
for i in range(25): k.box((-2.34 + i * .195, 0, 1.26), (.024, .024, .86), 'navy', 0)
for i in range(4): k.box((0, 0, .96 + i * .19), (4.8, .024, .024), 'navy', 0)
k.ball((.9, -.12, 1.25), .20, 'white', 2); k.ball((.9, -.15, 1.25), (.205, .175, .07), 'blue', 2); k.make('Beach_High')
k = Kit()      # 만국기 문
for s in (-1, 1): k.cyl((s * 2.45, 0, 1.05), .08, 2.1, 'blue', n=12); k.ball((s * 2.45, 0, 2.14), .13, 'yellow', 2); k.cyl((s * 2.45, 0, .08), .24, .16, 'stone2', n=12)
k.box((0, 0, 1.80), (4.8, .07, .30), 'red', .02); [k.box((-2.1 + i * .6, -.003, 1.80), (.26, .076, .16), 'white', .006) for i in range(8)]
k.rod((-2.45, 0, 1.52), (2.45, 0, 1.52), .015, 'rope')
for i in range(12): x = -2.17 + i * .395; k.poly([(x - .18, 1.52), (x + .18, 1.52), (x, .82)], 0, .03, ('yellow', 'teal', 'white', 'orange', 'pink')[i % 5])
k.make('Town_High')
k = Kit()      # 쓰러져 걸린 나무
for s in (-1, 1): k.ball((s * 2.6, 0, .42), (.42, .5, .55), 'rock', 1, .1); k.ball((s * 2.62, .1, .80), (.30, .36, .32), 'rock3', 1, .1)
k.cyl((0, 0, 1.05), .20, 5.3, 'trunk', .15, 10, 'X', .02)
for x, y, r in ((-1.5, .0, .36), (-.8, .06, .30), (-.1, -.05, .34), (.7, .05, .31), (1.5, 0, .37)): k.ball((x, y, 1.36), (r * 1.25, r, r * .85), random.choice(('leaf', 'leaf2', 'leaf3')), 1, .08)
for x in (-1.15, -.45, .3, 1.1): k.rod((x, 0, .95), (x + .06, 0, .74), .022, 'leaf2', .008)
k.make('Hill_High')
# ---------- 비켜 가기 ----------
k = Kit(); k.cyl((0, .1, .92), .035, 1.84, 'white', n=10)      # 파라솔과 아이스박스
b = 12
for i in range(b):
    a0, a1 = i * math.tau / b, (i + 1) * math.tau / b; q = bmesh.new(); rows = [(0, 1.98), (.40, 1.88), (.74, 1.62)]; vs = [[q.verts.new((r * math.cos(a), .1 + r * math.sin(a), z)) for a in (a0, a1)] for r, z in rows[1:]]; top = q.verts.new((0, .1, rows[0][1]))
    q.faces.new((top, vs[0][0], vs[0][1])); q.faces.new((vs[0][0], vs[1][0], vs[1][1], vs[0][1])); u = bmesh.ops.duplicate(q, geom=q.faces[:])['geom']; bmesh.ops.reverse_faces(q, faces=[f for f in u if isinstance(f, bmesh.types.BMFace)])
    m = {v: k.bm.verts.new(v.co) for v in q.verts}
    for f in q.faces:
        n = k.bm.faces.new([m[v] for v in f.verts]); n.smooth = False
        for l in n.loops: l[k.uv].uv = cell('red' if i % 2 else 'white')
    q.free()
k.ball((0, .1, 2.0), .05, 'yellow', 1); k.box((0, -.25, .24), (.80, .50, .48), 'blue', .04); k.box((0, -.25, .52), (.84, .54, .10), 'white', .03); k.rod((-.3, -.25, .62), (.3, -.25, .62), .025, 'steel'); k.box((.28, .34, .16), (.36, .30, .32), 'orange', .03); k.make('Beach_Block')
k = Kit(); k.box((0, 0, .86), (1.06, .70, 1.72), 'red', .05); k.box((-.10, .345, 1.08), (.70, .06, 1.00), 'glass', .02)      # 자판기. 앞면이 달려오는 쪽(+Y)
for r in range(3):
    for c in range(4): k.cyl((-.355 + c * .17, .385, .80 + r * .30), .052, .17, ('orange', 'teal', 'yellow', 'pink', 'blue')[(r * 2 + c) % 5], n=10); k.box((-.355 + c * .17, .385, .695 + r * .30), (.15, .05, .02), 'white', 0)
k.box((.40, .35, 1.12), (.16, .05, .62), 'dark', .01); [k.box((.40, .375, 1.30 - i * .12), (.09, .02, .05), 'yellow', 0) for i in range(3)]; k.box((0, .35, .32), (.80, .05, .24), 'dark', .02); k.box((0, .02, 1.74), (1.0, .62, .06), 'white', .02); k.make('Town_Block')
k = Kit(); k.ball((0, 0, .62), (.66, .55, .80), 'rock', 2, .07); k.ball((.34, .22, .28), (.38, .34, .36), 'rock2', 1, .08); k.ball((-.40, .20, .22), (.30, .30, .28), 'rock3', 1, .08); k.ball((-.05, .0, 1.33), (.42, .36, .14), 'grass2', 1, .05); k.make('Hill_Block', 20)
# ---------- 물병 ----------
k = Kit(); k.cyl((0, 0, .20), .115, .36, 'water', n=14, bevel=.03); k.cyl((0, 0, .20), .120, .13, 'white', n=14, bevel=0); k.box((0, .118, .20), (.09, .012, .035), 'red', 0); k.box((0, .118, .20), (.035, .012, .09), 'red', 0); k.cyl((0, 0, .42), .115, .10, 'water', .05, 14, bevel=0); k.cyl((0, 0, .505), .055, .08, 'cap', n=12); k.make('Bottle')
# ---------- 갈림길 안내판: 화살표가 +X(Unity에서는 왼쪽)를 가리킨다 ----------
k = Kit()
for x in (-1.9, 1.9): k.box((x, 0, .75), (.16, .16, 1.5), 'post', .02)
k.box((0, 0, 1.12), (4.6, .12, 1.0), 'yellow', .04)
for i in range(4): x = -1.65 + i * 1.02; k.poly([(x, .76), (x + .30, .76), (x + .72, 1.12), (x + .30, 1.48), (x, 1.48), (x + .42, 1.12)], .07, .04, 'dark')
k.box((0, 0, .34), (4.6, .10, .22), 'red', .02); [k.box((-1.95 + i * .78, .004, .34), (.36, .108, .222), 'white', 0) for i in range(6)]; k.make('Turn_Sign')
# ---------- 전망대 입구 건물: 문은 따로 ----------
W, H = 9.0, 4.6; k = Kit(); D = 5.0; dw, dh = 3.6, 2.9      # 문 구멍. 건물 앞면은 y=0, 안쪽은 +Y
k.box((-(W + dw) / 4, D / 2, H / 2), ((W - dw) / 2, D, H), 'cream', .05); k.box(((W + dw) / 4, D / 2, H / 2), ((W - dw) / 2, D, H), 'cream', .05); k.box((0, D / 2, (H + dh) / 2), (dw, D, H - dh), 'cream', .02); k.box((0, D - .1, dh / 2), (dw, .2, dh), 'black', 0); k.box((0, D / 2, .01), (dw, D, .04), 'black', 0)
for s in (-1, 1): k.box((s * dw / 2, D / 2, dh / 2), (.04, D, dh), 'black', 0)
k.box((0, D / 2, dh - .02), (dw, D, .04), 'black', 0)
k.box((0, D / 2, H + .12), (W + .5, D + .5, .26), 'roof', .05); k.box((0, D / 2, H + .36), (W - .2, D - .2, .26), 'roof2', .05)
for s in (-1, 1): k.box((s * (W + dw) / 4, D / 2, .22), ((W - dw) / 2 + .1, D + .1, .44), 'teal', .02)
for s in (-1, 1): k.box((s * (dw / 2 + .12), -.08, dh / 2), (.24, .24, dh), 'white', .03)
k.box((0, -.08, dh + .14), (dw + .5, .26, .28), 'white', .03)
for i in range(9): k.box((-W / 2 + .5 + i * 1.0, -.55, 3.30), (1.0, 1.15, .10), 'red' if i % 2 else 'white', .02, ('X', 20))
for s in (-1, 1): k.box((s * 3.25, -.03, 1.75), (1.5, .10, 1.5), 'white', .03); k.box((s * 3.25, -.06, 1.75), (1.28, .10, 1.28), 'glass2', .01); k.box((s * 3.25, -.09, 1.75), (.07, .10, 1.3), 'white', 0); k.box((s * 3.25, -.09, 1.75), (1.3, .10, .07), 'white', 0)
k.box((0, .1, H + 1.35), (4.6, .22, 1.9), 'white', .06); k.box((0, .0, H + 1.35), (4.25, .10, 1.55), 'sky', .03)      # 간판: 전망대와 화살표 그림
k.poly([(-.95 - .11, H + .72), (-.95 + .11, H + .72), (-.95 + .06, H + 1.55), (-.95 - .06, H + 1.55)], -.07, .06, 'white'); k.box((-.95, -.07, H + 1.62), (.78, .07, .16), 'red', .02); k.box((-.95, -.07, H + 1.78), (.56, .07, .16), 'white', .02); k.box((-.95, -.07, H + 2.0), (.05, .06, .26), 'red', 0)
k.poly([(.2, H + 1.20), (1.0, H + 1.20), (1.0, H + .92), (1.6, H + 1.35), (1.0, H + 1.78), (1.0, H + 1.50), (.2, H + 1.50)], -.07, .06, 'red')
for s in (-1, 1): k.box((s * 1.7, .1, H + .35), (.16, .16, .3), 'steel2', 0)
k.make('Entrance')
k = Kit(); k.box((-.9, 0, 1.44), (1.78, .12, 2.86), 'wood', .02)      # 문 한 짝. 경첩이 원점이고 -X로 뻗는다
for z in (.75, 2.0): k.box((-.9, -.05, z), (1.36, .08, .95), 'plank3', .02)
k.cyl((-1.62, -.14, 1.35), .035, .5, 'yellow', n=10); [k.box((-1.62, -.09, z), (.05, .1, .05), 'yellow', 0) for z in (1.15, 1.55)]; k.make('Door')
# ---------- 전망대 ----------
k = Kit(); k.cyl((0, 0, .5), 7.2, 1.0, 'stone', 6.8, 24, bevel=.08); k.cyl((0, 0, 1.15), 5.0, .3, 'stone3', n=24, bevel=.05); k.cyl((0, 0, 2.6), 3.0, 3.0, 'white', 2.5, 20, bevel=.05); k.cyl((0, 0, 4.2), 3.4, .35, 'teal', n=20, bevel=.06)
k.cyl((0, 0, 17), 1.6, 26, 'white', 1.05, 16, bevel=0)
for i in range(6): k.cyl((0, 0, 7 + i * 4), 1.62 - i * .085, .9, 'red', 1.60 - i * .085, 16, bevel=0)
k.cyl((0, 0, 29.6), 1.2, 1.6, 'white', 4.2, 24, bevel=0); k.cyl((0, 0, 30.7), 4.7, .6, 'red', n=24, bevel=.08); k.cyl((0, 0, 32.1), 4.2, 2.2, 'glass2', 4.5, 24, bevel=0)
for i in range(12): a = i * math.tau / 12; k.rod((4.24 * math.cos(a), 4.24 * math.sin(a), 31), (4.54 * math.cos(a), 4.54 * math.sin(a), 33.2), .09, 'white', n=6)
k.cyl((0, 0, 33.5), 5.0, .5, 'white', n=24, bevel=.08); k.cyl((0, 0, 34.5), 4.4, 1.6, 'red', 1.0, 24, bevel=0); k.cyl((0, 0, 37.5), .20, 5, 'white', .06, 8); k.ball((0, 0, 40.1), .35, 'red', 2)
k.box((0, 2.75, 2.2), (1.9, .5, 2.2), 'navy', .04); k.box((0, 2.98, 2.1), (1.5, .12, 1.9), 'glass', .02); k.box((0, 3.05, 2.1), (.06, .06, 1.9), 'white', 0); k.make('Tower')
k = Kit()      # 시상대 (1등 가운데)
for x, h, c in ((0, .95, 'yellow'), (1.45, .62, 'steel'), (-1.45, .40, 'orange'), (2.9, .20, 'stone2')): k.box((x, 0, h / 2), (1.40, 1.3, h), 'white', .04); k.box((x, .02, h - .05), (1.44, 1.34, .12), c, .03)
k.make('Podium')
k = Kit()      # 결승 아치. 바깥은 x=±2.9
for s in (-1, 1): k.cyl((s * 2.9, 0, 1.7), .22, 3.4, 'white', n=14); [k.cyl((s * 2.9, 0, .4 + i * .9), .226, .36, 'red', n=14, bevel=0) for i in range(4)]
k.box((0, 0, 3.6), (6.6, .34, .9), 'red', .06)
for i in range(16):
    for j in range(2): k.box((-2.85 + i * .38, 0, 3.41 + j * .38), (.38, .36, .38), 'white' if (i + j) % 2 else 'dark', 0)
k.make('Goal')
# ---------- 풍경 ----------
k = Kit(); pts = [Vector((.55 * t * t, 0, 4.2 * t)) for t in (0, .2, .4, .6, .8, 1)]
for i, (a, b_) in enumerate(zip(pts, pts[1:])): k.rod(a, b_ + (b_ - a) * .08, .19 - i * .018, 'trunk' if i % 2 else 'plank2', .155 - i * .016, 9)
for i in range(8):
    a = i * math.tau / 8 + .2; d = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-d.y, d.x, 0)); c = pts[-1]; q = bmesh.new(); prof = [(0, .10, .10), (.6, .30, .34), (1.25, .30, .22), (1.8, .19, -.25), (2.15, .03, -.75)]; rows = []
    for r, w, z in prof: rows.append([q.verts.new(c + d * r + side * w * e + Vector((0, 0, z - .13 * abs(e)))) for e in (-1, 0, 1)])
    for r0, r1 in zip(rows, rows[1:]): [q.faces.new((r0[j], r0[j + 1], r1[j + 1], r1[j])) for j in range(2)]
    bmesh.ops.solidify(q, geom=q.faces[:], thickness=.05); k.put(q, 'palm' if i % 2 else 'palm2')
for a in (0, 2.1, 4.2): k.ball(pts[-1] + Vector((.18 * math.cos(a), .18 * math.sin(a), -.12)), .13, 'trunk2', 1)
k.make('Palm', 25)
k = Kit(); k.cyl((0, 0, .5), .17, 1.0, 'trunk2', .13, 8); [k.cyl((0, 0, z), r, h, c, .05 if i == 2 else r * .45, 9, bevel=0) for i, (z, r, h, c) in enumerate(((1.35, 1.15, 1.3, 'leaf2'), (2.15, .92, 1.2, 'leaf'), (2.95, .66, 1.2, 'leaf3')))]; k.make('Pine', 20)
k = Kit(); k.cyl((0, 0, .7), .16, 1.4, 'trunk', .12, 8); k.ball((0, 0, 2.0), (1.05, 1.0, .95), 'leaf', 2, .05); k.ball((.55, .2, 1.65), (.6, .6, .5), 'leaf3', 1, .06); k.ball((-.5, -.3, 1.75), (.65, .6, .55), 'leaf2', 1, .06); k.make('Tree', 20)
k = Kit(); k.ball((0, 0, .28), (.55, .5, .40), 'leaf3', 1, .07); k.ball((.42, .1, .20), (.36, .34, .28), 'leaf', 1, .07); [k.ball((random.uniform(-.4, .4), random.uniform(-.4, -.2), random.uniform(.35, .55)), .055, c, 1) for c in ('pink', 'white', 'pink', 'yellow')]; k.make('Bush', 20)
k = Kit(); k.ball((0, 0, .3), (.8, .62, .55), 'rock', 1, .1); k.ball((.6, .2, .15), (.42, .4, .32), 'rock3', 1, .1); k.make('Rock', 15)
k = Kit(); k.box((0, .1, .30), (.62, 1.1, .07), 'white', .02); k.box((0, .82, .56), (.62, .07, .72), 'white', .02, ('X', -38)); [k.box((sx * .26, y, .14), (.05, .05, .28), 'steel', 0) for sx in (-1, 1) for y in (-.35, .5)]; k.box((0, .05, .345), (.46, 1.0, .03), 'teal', .01); k.make('Sunbed')
for name, wall, roof, w in (('House_A', 'white', 'roof', 4.2), ('House_B', 'sky', 'orange', 3.6), ('House_C', 'cream', 'blue', 5.0)):
    k = Kit(); d, h = 3.6, 3.0; k.box((0, 0, h / 2), (w, d, h), wall, .05); k.box((0, 0, .15), (w + .1, d + .1, .3), 'stone2', .03)
    q = bmesh.new(); v = [q.verts.new(p) for p in ((-w / 2 - .3, -d / 2 - .35, h), (w / 2 + .3, -d / 2 - .35, h), (w / 2 + .3, d / 2 + .35, h), (-w / 2 - .3, d / 2 + .35, h), (-w / 2 - .3, 0, h + 1.5), (w / 2 + .3, 0, h + 1.5))]
    [q.faces.new([v[i] for i in f]) for f in ((0, 1, 5, 4), (2, 3, 4, 5), (0, 4, 3), (1, 2, 5), (3, 2, 1, 0))]; k.put(q, roof)
    for yy in (-1, 1):
        k.box((-w * .24, yy * d / 2, 1.0), (.85, .12, 1.8), 'wood', .02); k.box((w * .20, yy * d / 2, 1.65), (1.2, .10, 1.0), 'white', .02); k.box((w * .20, yy * (d / 2 + .02), 1.65), (1.02, .10, .82), 'glass2', 0); k.box((w * .20, yy * (d / 2 + .18), 1.06), (1.2, .28, .20), 'post', .02); [k.ball((w * .20 + o, yy * (d / 2 + .18), 1.24), .14, c, 1) for o, c in ((-.4, 'pink'), (0, 'leaf3'), (.4, 'yellow'))]
    k.make(name)
k = Kit(); k.cyl((0, 0, 1.5), .06, 3.0, 'navy', .045, 10); k.cyl((0, 0, .12), .16, .24, 'navy', .10, 10); k.ball((0, 0, 3.12), .23, 'yellow', 2); k.cyl((0, 0, 3.36), .26, .10, 'navy', .06, 10); k.make('Lamp')
k = Kit(); q = bmesh.new(); prof = [(-2.6, .10, .9), (-1.6, .75, .55), (0, .95, .5), (1.6, .85, .5), (2.4, .70, .55)]; rows = [[q.verts.new(p) for p in ((-w, y, .95 + z * .2), (-w * .6, y, 0), (w * .6, y, 0), (w, y, .95 + z * .2))] for y, w, z in prof]
for a, b_ in zip(rows, rows[1:]): [q.faces.new((a[j], a[j + 1], b_[j + 1], b_[j])) for j in range(3)]
q.faces.new(rows[0]); q.faces.new(rows[-1][::-1]); [q.faces.new((a[0], b_[0], b_[3], a[3])) for a, b_ in zip(rows, rows[1:])]; k.put(q, 'white'); k.box((0, .5, 1.5), (1.0, 1.3, .9), 'blue', .05); k.box((0, .5, 2.0), (1.2, 1.5, .12), 'white', .03); k.cyl((0, .9, 2.9), .05, 1.8, 'post'); k.poly([(0, 3.7), (.8, 3.45), (0, 3.2)], .9, .03, 'red'); k.make('Boat')
k = Kit(); [k.ball((x, y, z), r, 'white', 2) for x, y, z, r in ((0, 0, 0, (3.2, 1.6, 1.3)), (2.5, .3, -.2, (2.0, 1.3, .9)), (-2.6, .2, -.25, (2.2, 1.3, .95)), (.8, 0, .9, (1.8, 1.2, 1.1)))]; k.make('Cloud', 60)
k = Kit(); k.cyl((0, 0, .42), .065, .84, 'post', .055, 8); k.ball((0, 0, .86), (.085, .085, .06), 'rope', 1); k.make('Post')

for o in list(sc.objects):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, o.name + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False)

prev = os.environ.get('WALK_PREVIEW')
if prev:
    MAT.use_nodes = True; tx = MAT.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = im; tx.interpolation = 'Closest'; MAT.node_tree.links.new(tx.outputs[0], next(n for n in MAT.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'])
    x = y = 0
    big = {'Tower': (0, -34), 'Cloud': (-26, -18), 'Entrance': (-18, -14), 'Boat': (22, -14), 'Goal': (12, -13), 'House_A': (-8, -14), 'House_B': (0, -14), 'House_C': (6, -14)}
    for o in sc.objects:
        if o.name in big: o.location = (*big[o.name], 0); o.rotation_euler.z = math.pi; continue
        o.location = (-15 + x * 5.8, 2 + y * 4.2, 0); x += 1; o.rotation_euler.z = math.pi
        if x == 6: x = 0; y += 1
    for rot, p in (((50, 0, -30), 3.0), ((60, 0, 150), .8)):
        l = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); l.data.energy = p; l.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(l)
    sc.world = bpy.data.worlds.new('World'); sc.world.use_nodes = True; bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.5, .65, .8, 1)
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.location = (0, -38, 26)
    for n, loc, tgt, lens in (('props1', (0, 40, 24), (0, 6, 0), 40), ('props2', (0, 30, 16), (0, -20, 9), 30)):
        cam.location = loc; cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; sc.view_settings.view_transform = 'Standard'; sc.render.resolution_x, sc.render.resolution_y = 1500, 900; sc.render.filepath = os.path.join(prev, n + '.png'); bpy.ops.render.render(write_still=True)

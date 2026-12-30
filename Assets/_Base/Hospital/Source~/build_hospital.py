"""폐병원의 병동, 가구, 괴물, 바깥 모습을 만들어 FBX와 텍스처로 내보낸다. 배치는 HospitalBuilder가 한다.
실행: blender -b --factory-startup --python 이_파일
좌표는 모두 Unity 기준(Y가 위, 앞이 +Z, 단위 m)으로 적고 put에서 Blender 좌표로 바꾼다.
색 이름이 *로 시작하면 스스로 빛나고, @로 시작하면 벽·바닥·천장의 이어지는 텍스처를 쓴다.
"""
import bpy, bmesh, math, os, numpy as np
from mathutils import Vector, Matrix
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = os.path.join(ROOT, 'Models'); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; rg = np.random.default_rng(31)
CELL, WALL, DOOR, DOORH, H = 2.4, .16, 1.2, 2.2, 3.0
COL = dict(white='B9BDB4', cloth='8F9A92', cloth2='6F7B74', steel='8A929A', steel2='5A626B', dark='23262B', dark2='34383E', green='4E6B5E', green2='34493F', wood='5B4433',
           rust='6E4630', coat='A9AB9F', coat2='83867B', skin='58645A', skin2='3E4841', mask='7FA394', tooth='D8D2B4', chalk='D5D8D0', paper='C9C3AE', black='08090B',
           brick='4A3F3E', brick2='383032', stone='6A6C70', stone2='4C4F55', earth='1E2320', bark='1B1719', amber='FFB347', bulb='F4FFE9', red='FF3024', lime='4DFF9A',
           moon='DCE6FF', rubber='17181B', cream='9A9682', mint='6F8F80')
KEYS = list(COL)


def image(name, rgb, alpha=None):
    h, w = rgb.shape[:2]; px = np.ones((h, w, 4), np.float32); px[..., :3] = np.clip(rgb, 0, 1)
    if alpha is not None: px[..., 3] = np.clip(alpha, 0, 1)
    im = bpy.data.images.new(name, w, h, alpha=alpha is not None); im.pixels = px.ravel(); im.filepath_raw = os.path.join(OUT, name + '.png'); im.file_format = 'PNG'; im.save()


hexc = lambda h: np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])
pal = np.ones((128, 128, 3))
for y in range(128):
    for x in range(128): pal[y, x] = hexc(COL[KEYS[min(y // 16 * 8 + x // 16, len(KEYS) - 1)]])
image('Hospital_Palette', pal)
cell = lambda c: ((KEYS.index(c) % 8 + .5) / 8, (KEYS.index(c) // 8 + .5) / 8)

# ---------- 텍스처. 아래쪽이 v=0이고 사방으로 이어진다 ----------
Q = 1024; vv, uu = np.mgrid[0:Q, 0:Q] / Q


def fbm(beta, lo=1, seed=0, sx=1, sy=1):
    r = np.random.default_rng(seed); F = np.fft.fft2(r.standard_normal((Q, Q))); fy = np.fft.fftfreq(Q) * Q / sy; fx = np.fft.fftfreq(Q) * Q / sx; k = np.hypot(*np.meshgrid(fx, fy)); F *= np.where(k < lo, 0, 1 / np.maximum(k, 1e-6) ** beta)
    x = np.fft.ifft2(F).real; return x / x.std()


sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
mix = lambda a, b, t: a * (1 - t[..., None]) + b * t[..., None]


def normal(name, h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength; n = np.dstack((-dx, -dy, np.ones_like(h))); n /= np.linalg.norm(n, axis=2, keepdims=True); image(name, n * .5 + .5)


def grid(nu, nv, gap):      # 타일 줄눈: 1이 타일, 0이 틈
    a = np.abs((uu * nu) % 1 - .5) * 2; b = np.abs((vv * nv) % 1 - .5) * 2; return (1 - sm(1 - gap * nu, 1 - gap * nu * .4, a)) * (1 - sm(1 - gap * nv, 1 - gap * nv * .4, b))


def cracks(seed, width): return 1 - sm(0, width, np.abs(fbm(1.7, 2, seed)))


big, mid, fine = fbm(1.7, 1, 1), fbm(1.3, 3, 2), fbm(.6, 20, 3)
# 벽(3m x 3m): 아래 1.35m는 금 간 타일, 위는 벗겨진 칠
tile = grid(20, 20, .0032); ids = (np.floor(uu * 20) * 7.13 + np.floor(vv * 20) * 3.71); tone = np.sin(ids * 91.7) * .5; gone = (np.sin(ids * 47.3) > .955) & (vv < .45)
low = mix(np.ones((Q, Q, 3)) * hexc('77907F'), np.ones((Q, Q, 3)) * hexc('5E7768'), sm(-1, 1, tone * 2 + mid * .5)); low = mix(np.ones((Q, Q, 3)) * hexc('2B2F2A'), low, tile); low[gone] = hexc('4A4740') * (1 + .12 * fine[gone][:, None])
peel = sm(.75, .85, big + .35 * mid + .9 * sm(.8, 1, vv)); edge = sm(.60, .75, big + .35 * mid + .9 * sm(.8, 1, vv)) - peel
paint = mix(np.ones((Q, Q, 3)) * hexc('A6A48C'), np.ones((Q, Q, 3)) * hexc('85866F'), sm(-1.5, 2, mid)); bare = np.ones((Q, Q, 3)) * hexc('57534B') * (1 + .10 * fine[..., None]); up = mix(paint, bare, peel) * (1 + .22 * edge[..., None])
isl = vv < .45; wall = np.where(isl[..., None], low, up); band_ = (np.abs(vv - .455) < .012); wall[band_] = hexc('39493F')
streak = sm(.5, 2.2, fbm(1.0, 2, 5, 1, 14) + .5 * mid) * sm(.1, .9, vv); mold = sm(.3, 1.7, big * .6 + mid * .7 + 1.5 * (1 - sm(0, .16, vv)) + 1.0 * sm(.86, 1, vv))
wall = wall * (1 - .55 * streak[..., None]) ; wall = mix(wall, np.ones((Q, Q, 3)) * hexc('23261F'), mold * .78); crk = cracks(8, .012); wall *= (1 - .6 * crk * (big < .4))[..., None]; wall *= (1 + .05 * fine)[..., None]
hw = np.where(isl, tile * .5 - gone * .5, .5 + (1 - peel) * .4 + edge * .3) - crk * .3 + fine * .012; hw[band_] = .9
image('Ward_Wall', wall, np.where(isl & ~gone, .62 * tile, .12) * (1 - mold * .6)); normal('Ward_Wall_N', hw, 2.2)
# 바닥(2.4m): 바둑판 타일과 젖은 자국
t4 = grid(4, 4, .004); chk = (np.floor(uu * 4) + np.floor(vv * 4)) % 2; fl = np.where(chk[..., None] > .5, hexc('6E7468'), hexc('3C4A46')) * (1 + .10 * mid[..., None]); fl = fl * (.35 + .65 * t4[..., None]); dirt = sm(-.2, 1.8, fbm(1.5, 1, 11) + .4 * fine); fl = mix(fl, np.ones((Q, Q, 3)) * hexc('2A2620'), dirt * .7)
crk = cracks(12, .010); fl *= (1 - .65 * crk)[..., None]; wet = sm(.7, 1.1, fbm(1.9, 1, 14)); fl *= (1 - .45 * wet)[..., None]
image('Ward_Floor', fl, np.clip(.38 * t4 * (1 - dirt) + .92 * wet, 0, .95)); normal('Ward_Floor_N', (t4 * .5 - crk * .35 + fine * .03) * (1 - wet) + wet * .45, 2.0)
# 천장(2.4m): 누렇게 번진 판과 빠진 판
t4 = grid(4, 4, .006); holes = np.zeros((Q, Q), bool); holes[Q // 4:Q // 2, Q // 2:3 * Q // 4] = True; stain = fbm(1.9, 1, 21); ce = np.ones((Q, Q, 3)) * hexc('8C8A7C') * (1 + .05 * fine[..., None]); ring = np.exp(-((stain - .8) / .12) ** 2); ce = mix(ce, np.ones((Q, Q, 3)) * hexc('4E3D26'), np.clip(sm(.75, 1.4, stain) * .5 + ring * .7, 0, 1)); ce *= (.3 + .7 * t4)[..., None]; ce[holes] = hexc('0B0C0D')
image('Ward_Ceil', ce, np.ones((Q, Q)) * .08); normal('Ward_Ceil_N', t4 * .5 - holes * .8 + fine * .05, 1.6)

MATS = [bpy.data.materials.new(n) for n in ('Hospital_Palette', 'Hospital_Glow', 'Ward_Wall', 'Ward_Floor', 'Ward_Ceil', 'Monster_Bulb')]
SPECIAL = {'@wall': (2, 3.0), '@floor': (3, 2.4), '@ceil': (4, 2.4)}
FLIP = Matrix(((-1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
R = lambda a, ax: Matrix.Rotation(math.radians(a), 4, ax)
UP = R(-90, 'X')      # 원기둥의 축(Z)을 Y로 세운다
T = lambda *p: Matrix.Translation(Vector(p))


class Kit:
    def __init__(s, base=None): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap'); s.base = base or Matrix()

    def put(s, b, col, m, bevel=0.0, smooth=True):
        if bevel: bmesh.ops.bevel(b, geom=[e for e in b.edges if e.calc_face_angle(0) > .6], offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
        m = s.base @ m
        for v in b.verts: v.co = m @ v.co
        where = {v: v.co.copy() for v in b.verts}
        for v in b.verts: v.co = FLIP @ v.co
        bmesh.ops.recalc_face_normals(b, faces=b.faces)
        if b.calc_volume(signed=True) < 0: bmesh.ops.reverse_faces(b, faces=b.faces)      # 가끔 안팎이 뒤집힌다
        mp = {v: s.bm.verts.new(v.co) for v in b.verts}; special = SPECIAL.get(col)
        for f in b.faces:
            n = s.bm.faces.new([mp[v] for v in f.verts]); n.smooth = smooth; n.material_index = special[0] if special else 5 if col == '*eye' else int(col[0] == '*')
            f.normal_update(); nx, ny, nz = abs(f.normal.x), abs(f.normal.y), abs(f.normal.z)
            for l, v in zip(n.loops, f.verts):
                p = where[v]
                if special: q = special[1]; l[s.uv].uv = (p.x / q, p.z / q) if nz > max(nx, ny) else ((p.x if ny > nx else p.z) / q, p.y / q)
                else: l[s.uv].uv = cell('bulb' if col == '*eye' else col.lstrip('*'))
        b.free()

    def box(s, c, d, col, bevel=.01, rot=None):
        b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
        for v in b.verts: v.co = Vector((v.co.x * d[0], v.co.y * d[1], v.co.z * d[2]))
        s.put(b, col, T(*c) @ (rot or Matrix()), min(bevel, min(d) * .35), smooth=False)

    def cyl(s, c, r, h, col, r2=None, n=12, axis='Y', rot=None):
        b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h)
        s.put(b, col, T(*c) @ (rot or {'Y': UP, 'Z': Matrix(), 'X': R(90, 'Y')}[axis]))

    def rod(s, a, b_, r, col, r2=None, n=8):
        a, b_ = Vector(a), Vector(b_); d = b_ - a; s.cyl((a + b_) / 2, r, d.length, col, r2, n, rot=d.to_track_quat('Z', 'Y').to_matrix().to_4x4())

    def path(s, pts, r, col, n=6): [s.rod(p, q, r, col, n=n) for p, q in zip(pts, pts[1:])]

    def ball(s, c, r, col, scale=(1, 1, 1), sub=2, rot=None):
        b = bmesh.new(); bmesh.ops.create_icosphere(b, subdivisions=sub, radius=r); s.put(b, col, T(*c) @ (rot or Matrix()) @ Matrix.Diagonal((*scale, 1)))

    def prism(s, pts, z, t, col, m=None):       # xy 평면의 다각형을 z 방향으로 두껍게
        b = bmesh.new(); a = [b.verts.new((x, y, z - t / 2)) for x, y in pts]; c = [b.verts.new((x, y, z + t / 2)) for x, y in pts]; n = len(pts); b.faces.new(a); b.faces.new(c[::-1])
        for i in range(n): b.faces.new((a[i], c[i], c[(i + 1) % n], a[(i + 1) % n]))
        s.put(b, col, m or Matrix(), smooth=False)

    def make(s, name):
        me = bpy.data.meshes.new(name); s.bm.to_mesh(me); s.bm.free(); used = sorted({f.material_index for f in me.polygons}); idx = {u: i for i, u in enumerate(used)}; new = [idx[f.material_index] for f in me.polygons]
        for u in used: me.materials.append(MATS[u])
        me.polygons.foreach_set('material_index', new); me.set_sharp_from_angle(angle=math.radians(40)); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); print(name, sum(len(f.vertices) - 2 for f in me.polygons))


# ---------- 병동 ----------
lines = open(os.path.join(ROOT, 'HospitalPlan.txt'), encoding='utf-8').read().split('map\n')[1].split('\nend')[0].split('\n'); rows, cols = len(lines) // 2, len(lines[0]) // 3
W, D = cols * CELL, rows * CELL; Z = lambda row: (rows - row) * CELL
k = Kit(); k.box((W / 2, -.05, D / 2), (W + .3, .1, D + .3), '@floor', 0); k.box((W / 2, H + .05, D / 2), (W + .3, .1, D + .3), '@ceil', 0)
doors = []


def wall(cx, cz, along):       # along: 'x' 또는 'z'. 모서리가 비지 않게 두께만큼 길게
    d = (CELL + WALL, H, WALL) if along == 'x' else (WALL, H, CELL + WALL); k.box((cx, H / 2, cz), d, '@wall', 0)
    for s in (-1, 1): q = s * (WALL / 2 + .012); k.box((cx + (q if along == 'z' else 0), .06, cz + (q if along == 'x' else 0)), (CELL - WALL, .12, .025) if along == 'x' else (.025, .12, CELL - WALL), 'green2', 0)


def door(cx, cz, along):
    side = (CELL + WALL - DOOR) / 2
    for s in (-1, 1): o = s * (DOOR + side) / 2; k.box((cx + (o if along == 'x' else 0), H / 2, cz + (o if along == 'z' else 0)), (side, H, WALL) if along == 'x' else (WALL, H, side), '@wall', 0)
    k.box((cx, (H + DOORH) / 2, cz), (DOOR, H - DOORH, WALL) if along == 'x' else (WALL, H - DOORH, DOOR), '@wall', 0); m = T(cx, 0, cz) @ (Matrix() if along == 'x' else R(90, 'Y')); base, k.base = k.base, m
    for s in (-1, 1): k.box((s * (DOOR / 2 - .03), DOORH / 2, 0), (.07, DOORH, WALL + .07), 'green2', .01)
    k.box((0, DOORH - .03, 0), (DOOR, .07, WALL + .07), 'green2', .01); k.box((0, .008, 0), (DOOR, .016, WALL + .05), 'steel2', 0)
    if rg.random() < .7:        # 벽에 붙도록 활짝 열린 문짝. 경첩 하나가 빠져 조금 기울었다
        s = rg.choice((-1, 1)); f = rg.choice((-1, 1)); k.base = m @ T(s * DOOR / 2, 0, f * (WALL / 2 + .05)) @ R(-s * f * 5, 'Y') @ R(s * rg.uniform(-1.4, 1.4), 'Z')
        k.box((s * .27, 1.08, 0), (.54, 2.1, .045), 'mint', .008); k.box((s * .27, 1.55, 0), (.26, .5, .05), 'dark', .005); k.box((s * .27, .3, 0), (.5, .3, .05), 'steel2', .005)
    k.base = base


for r in range(rows + 1):
    for c in range(cols):
        e = lines[r * 2][c * 3 + 1:c * 3 + 3]
        if '-' in e: wall((c + .5) * CELL, Z(r), 'x')
        elif 'd' in e: door((c + .5) * CELL, Z(r), 'x')
for r in range(rows):
    for c in range(cols + 1):
        e = lines[r * 2 + 1][c * 3]
        if e == '|': wall(c * CELL, Z(r + .5), 'z')
        elif e == 'd': door(c * CELL, Z(r + .5), 'z')
# 천장 배관과 전선
for row in (2, 5):
    z = Z(row + .5) + .85; k.cyl((W / 2, 2.78, z), .07, W, 'rust', n=10, axis='X'); k.cyl((W / 2, 2.86, z - .19), .035, W, 'steel2', n=8, axis='X')
    for i in range(cols * 2): k.box((i * 1.2 + .3, 2.89, z - .06), (.05, .22, .34), 'dark2', 0)
    for i in range(cols): k.cyl((i * 2.4 + 1.5, 2.78, z), .095, .10, 'dark2', n=10, axis='X')
    x = 1.0
    while x < W - 3: w = rg.uniform(1.4, 3); y = rg.uniform(.25, .7); k.path([(x + w * i / 7, 2.97 - y * 4 * (i / 7) * (1 - i / 7), z - 1.0 + .2 * math.sin(i)) for i in range(8)], .012, 'black', 5); x += w + rg.uniform(3, 7)
for _ in range(210):            # 종이, 깨진 타일
    x, z = rg.uniform(.3, W - .3), rg.uniform(.3, D - .3); y = rg.uniform(0, 360)
    if rg.random() < .45: k.box((x, .006, z), (.21, .003, .30), 'paper', 0, R(y, 'Y') @ R(rg.uniform(-2, 2), 'X'))
    else: q = rg.uniform(.03, .10); k.prism([(q * math.cos(a) * rg.uniform(.6, 1), q * math.sin(a) * rg.uniform(.6, 1)) for a in (0, 1.4, 2.7, 4.2)], 0, .012, rg.choice(['cloth2', 'cream', 'green2']), T(x, .008, z) @ R(y, 'Y') @ R(90, 'X'))


def scribble(x, y, z, yaw, s, smile=True):      # 분필 낙서: 머리가 전등인 사람. 앞(+Z)이 벽 바깥
    base, k.base = k.base, T(x, y, z) @ R(yaw, 'Y') @ Matrix.Scale(s, 4); j = lambda a: a + rg.uniform(-.012, .012); st = lambda pts: k.path([(j(p[0]), j(p[1]), 0) for p in pts], .011, 'chalk', 4)
    ring = lambda cx, cy, r, n=14: st([(cx + r * math.cos(i * math.tau / n), cy + r * math.sin(i * math.tau / n)) for i in range(n + 1)])
    ring(0, 1.0, .20); [ring(.10 * math.cos(a), 1.0 + .10 * math.sin(a), .03, 6) for a in (0, 1.05, 2.1, 3.14, 4.2, 5.25)]
    for i in range(9): a = i * math.tau / 9; st([(.27 * math.cos(a), 1 + .27 * math.sin(a)), (.38 * math.cos(a), 1 + .38 * math.sin(a))])
    st([(0, .80), (0, .30)]); st([(0, .66), (-.30, .36), (-.34, -.10)]); st([(0, .66), (.30, .36), (.36, -.10)]); st([(0, .30), (-.12, -.2)]); st([(0, .30), (.13, -.2)])
    for s_ in (-1, 1): [st([(s_ * .35, -.10), (s_ * .35 + d, -.26)]) for d in (-.07, 0, .07)]
    st([(.62, .02), (.62, -.10)]); ring(.62, .08, .06, 8); st([(.62, -.10), (.57, -.2)]); st([(.62, -.10), (.67, -.2)]); st([(.54, -.02), (.70, -.02)]); k.base = base


scribble(1.1 * CELL, .95, Z(5) - WALL / 2 - .006, 180, .8); scribble(5.2 * CELL, 1.0, Z(3) + WALL / 2 + .006, 0, .9); scribble(9 * CELL + WALL / 2 + .006, .9, Z(6.9), 90, .75); scribble(9.4 * CELL, .95, Z(2) - WALL / 2 - .006, 180, .8)
k.make('Ward')

# ---------- 가구 ----------
def wheels(k, xs, zs, r=.06): [(k.cyl((x, r, z), r, .03, 'rubber', n=10, axis='X'), k.rod((x, r, z), (x, r + .12, z), .012, 'steel2')) for x in xs for z in zs]


k = Kit(); wheels(k, (-.38, .38), (-.88, .88))
for x in (-.42, .42): k.path([(x, .18, -.95), (x, .42, -.95), (x, .42, .95), (x, .18, .95)], .022, 'steel')
for z, h in ((-.97, 1.05), (.97, .82)): k.path([(-.42, .2, z), (-.42, h, z), (.42, h, z), (.42, .2, z)], .022, 'steel'); [k.rod((x, .45, z), (x, h, z), .010, 'steel2') for x in (-.21, 0, .21)]
k.box((0, .50, 0), (.82, .13, 1.86), 'cloth', .04); k.box((0, .60, -.68), (.56, .11, .34), 'white', .04, R(6, 'Y')); k.box((.03, .575, .28), (.86, .05, 1.1), 'cloth2', .02, R(3, 'Y')); k.box((.40, .40, .35), (.03, .36, .8), 'cloth2', .01, R(8, 'Z')); [k.box((s * .425, .60, -.05), (.012, .03, .22), 'wood', 0) for s in (-1, 1)]; k.make('Bed')
k = Kit(); wheels(k, (-.24, .24), (-.8, .8), .075)
for x in (-.28, .28): k.path([(x, .2, -.85), (x, .72, -.75), (x, .72, .75), (x, .2, .85)], .018, 'steel')
k.box((0, .78, 0), (.62, .09, 1.85), 'green', .03); k.box((0, .85, -.68), (.42, .09, .3), 'white', .03); k.ball((0, .86, .12), .5, 'white', (.42, .24, 1.25), 2); k.box((0, .82, .12), (.66, .03, 1.2), 'white', .01); [k.box((0, .885 - abs(z) * .05, z), (.46, .10, .07), 'wood', .02) for z in (-.22, .42)]; k.make('Gurney')
k = Kit()
for x in (-.75, -.25, .25, .75): z = .06 if x in (-.75, .25) else -.06; k.rod((x, 0, z), (x, 1.8, z), .016, 'steel')
for i, x in enumerate((-.5, 0, .5)): k.box((x, 1.02, 0), (.52, 1.42, .015), 'cloth' if i != 1 else 'mint', 0, R(-13 if i % 2 == 0 else 13, 'Y'))
k.prism([(.28, .31), (.52, .31), (.44, .9), (.34, .7)], -.02, .03, 'black', R(0, 'Y')); k.make('Screen')
k = Kit()
for s in (-1, 1):
    b = [(s * .30, .30 + .29 * math.sin(a * math.tau / 18), .02 + .29 * math.cos(a * math.tau / 18)) for a in range(19)]; k.path(b, .016, 'rubber'); [k.rod((s * .30, .30, .02), b[i], .005, 'steel') for i in range(0, 18, 3)]
    k.cyl((s * .22, .08, .38), .08, .03, 'rubber', n=10, axis='X'); k.path([(s * .25, .95, -.33), (s * .25, .88, -.20), (s * .25, .48, -.16), (s * .25, .48, .26), (s * .23, .14, .40)], .014, 'steel'); k.box((s * .25, .70, .04), (.05, .03, .36), 'dark', .01); k.box((s * .13, .13, .50), (.15, .02, .20), 'steel2', .005)
k.box((0, .48, .05), (.48, .04, .42), 'dark2', .015); k.box((0, .70, -.18), (.48, .42, .03), 'dark2', .01, R(-6, 'X')); k.make('Wheelchair')
k = Kit(); wheels(k, (-.25, .25), (-.18, .18), .05)
for x in (-.27, .27):
    for z in (-.2, .2): k.rod((x, .1, z), (x, .88, z), .013, 'steel')
for y in (.25, .84): k.box((0, y, 0), (.58, .025, .44), 'steel', .005)
k.cyl((-.14, .90, .05), .045, .11, 'mint', n=10); k.cyl((-.02, .885, .10), .03, .08, 'amber', n=8); k.box((.13, .865, 0), (.2, .02, .28), 'steel2', .004); [k.rod((.07 + i * .035, .882, -.1), (.08 + i * .035, .882, .1), .005, 'white') for i in range(4)]; k.box((-.05, .30, 0), (.3, .08, .25), 'cloth', .02); k.make('Trolley')
k = Kit(); k.box((0, .95, 0), (1.16, 1.9, .42), 'mint', .015)
for x in (-.28, .28): k.box((x, 1.36, .215), (.50, .92, .03), 'green2', .01); k.box((x, 1.36, .225), (.40, .82, .03), 'dark', .005); k.box((x, .47, .215), (.50, .72, .03), 'green', .01); k.box((x * .2, .5, .24), (.02, .12, .02), 'steel', .004)
for i in range(7): k.cyl((-.45 + i * .15, 1.95 + .03 * (i % 2), .02), .04, .12, ['wood', 'cream', 'mint'][i % 3], n=8)
k.make('Cabinet')
k = Kit(); k.box((0, .74, 0), (1.5, .05, .72), 'wood', .01); [k.box((s * .52, .36, 0), (.40, .72, .66), 'dark2', .01) for s in (-1, 1)]; [k.box((s * .52, .6 - i * .22, .335), (.34, .18, .02), 'steel2', .005) for s in (-1, 1) for i in range(3)]
k.box((.42, .95, -.1), (.42, .34, .36), 'cream', .02); k.box((.42, .96, .085), (.32, .24, .01), 'black', 0); k.box((-.3, .775, .05), (.3, .02, .22), 'paper', 0, R(12, 'Y')); k.cyl((-.55, .82, -.15), .04, .10, 'mint', n=10); k.make('Desk')
k = Kit(); k.cyl((0, .06, 0), .36, .12, 'dark2', n=20); k.cyl((0, .42, 0), .11, .7, 'steel', n=12); k.box((0, .82, 0), (.62, .08, 1.95), 'steel2', .02); [k.box((0, .89, z), (.56, .07, d), 'dark', .025) for z, d in ((-.72, .42), (-.06, .84), (.68, .56))]
[k.box((s * .52, .86, -.25), (.42, .04, .12), 'dark', .015, R(s * -12, 'Y')) for s in (-1, 1)]; [k.box((s * .58, .885, -.25), (.05, .03, .16), 'wood', .004) for s in (-1, 1)]; [k.box((0, .915, z), (.62, .025, .07), 'wood', .004) for z in (-.1, .5)]; k.make('Optable')
k = Kit()
for x in (-.55, 0, .55): k.box((x, .43, .02), (.48, .05, .44), 'mint', .02); k.box((x, .70, -.20), (.48, .42, .04), 'mint', .02, R(-10, 'X'))
k.rod((-.8, .38, 0), (.8, .38, 0), .02, 'steel2'); [k.path([(x, 0, .18), (x, .38, 0), (x, 0, -.2)], .017, 'steel2') for x in (-.62, .62)]; k.make('Bench')
k = Kit(); [k.rod((0, .10, 0), (.24 * math.cos(a), .04, .24 * math.sin(a)), .013, 'steel') for a in (0, 1.257, 2.513, 3.77, 5.027)]; k.rod((0, .08, 0), (0, 1.85, 0), .013, 'steel'); k.rod((-.13, 1.85, 0), (.13, 1.85, 0), .009, 'steel'); k.box((.12, 1.68, 0), (.11, .22, .035), 'cream', .015); k.path([(.12, 1.57, 0), (.10, 1.3, .03), (.16, 1.0, .06), (.08, .72, .10), (.14, .55, .12)], .005, 'cloth'); k.make('Ivstand')
# 사물함: 앞(+Z)의 문은 왼쪽 경첩을 축으로 열린다
k = Kit()
for c, d in (((0, .96, -.27), (.74, 1.92, .03)), ((-.36, .96, 0), (.03, 1.92, .56)), ((.36, .96, 0), (.03, 1.92, .56)), ((0, 1.91, 0), (.74, .03, .56)), ((0, .04, 0), (.74, .08, .56))): k.box(c, d, 'green2', .006)
k.rod((-.34, 1.68, -.05), (.34, 1.68, -.05), .012, 'steel'); k.make('Locker')
k = Kit(); k.box((.345, .66, 0), (.68, 1.14, .025), 'green', .006); k.box((.345, 1.83, 0), (.68, .10, .025), 'green', .006); [k.box((x, 1.505, 0), (.10, .56, .025), 'green', .004) for x in (.055, .635)]; [k.box((.345, 1.27 + i * .072, 0), (.5, .042, .02), 'green2', 0, R(28, 'X')) for i in range(8)]; k.box((.60, .98, .025), (.035, .16, .03), 'steel', .006); k.make('LockerDoor')

# ---------- 등과 퓨즈, 출구 ----------
k = Kit(); k.box((0, -.03, 0), (1.25, .06, .22), 'steel2', .01); [k.cyl((0, -.08, z), .018, 1.15, '*bulb', n=8, axis='X') for z in (-.05, .05)]; [k.box((s * .59, -.07, 0), (.05, .05, .16), 'steel', .005) for s in (-1, 1)]; k.make('Tube')
k = Kit(); k.box((0, -.04, 0), (.9, .08, .14), 'dark', .01); k.box((0, -.085, 0), (.8, .02, .09), '*lime', 0); k.make('Guide')
k = Kit(); k.cyl((0, -.05, 0), .12, .1, 'steel2', n=14); k.path([(0, -.1, 0), (0, -.3, 0), (.35, -.42, 0), (.1, -.78, 0)], .025, 'steel'); k.cyl((0, -.88, 0), .38, .14, 'steel', .16, n=24, rot=R(90, 'X')); k.cyl((0, -.945, 0), .36, .02, 'dark2', n=24); [k.cyl((.2 * math.cos(a), -.958, .2 * math.sin(a)), .06, .02, 'cream', n=12) for a in np.arange(6) * math.tau / 6]; k.cyl((0, -.958, 0), .09, .02, 'cream', n=14); k.make('Oplamp')
k = Kit(); k.cyl((0, 0, 0), .055, .20, '*amber', n=12); [k.cyl((0, s * .12, 0), .065, .05, 'steel', n=12) for s in (-1, 1)]; [k.rod((.062 * math.cos(a), -.1, .062 * math.sin(a)), (.062 * math.cos(a), .1, .062 * math.sin(a)), .006, 'dark', n=5) for a in np.arange(4) * math.tau / 4]; k.make('FusePickup')
# 출구: 앞이 +Z, 벽(z=0)에 붙는다. 문짝 둘은 따로, 소켓은 퓨즈 수만큼 문 위에 놓는다
k = Kit(); [k.box((s * .92, 1.2, .06), (.16, 2.4, .2), 'dark2', .015) for s in (-1, 1)]; k.box((0, 2.42, .06), (2.0, .16, .2), 'dark2', .015); k.box((0, 1.15, -.02), (1.7, 2.3, .02), 'black', 0); k.box((0, 2.70, .07), (1.36, .32, .14), 'steel2', .02); k.make('ExitFrame')
k = Kit(); k.box((.42, 1.15, 0), (.84, 2.28, .07), 'steel2', .015); k.box((.42, 1.55, .0), (.46, .62, .08), 'dark', .01); k.box((.42, .35, 0), (.74, .4, .085), 'steel', .01); k.box((.62, 1.0, .06), (.30, .05, .05), 'steel', .01); [k.box((.42, y, .0), (.80, .05, .09), 'dark2', .005) for y in (.75, 2.0)]; k.make('ExitLeaf')
k = Kit(); k.cyl((0, 0, 0), .10, .02, 'black', n=16, axis='Z'); k.make('SocketHole')
k = Kit(); k.cyl((0, 0, .01), .085, .04, '*lime', n=16, axis='Z'); k.make('Socket')

# ---------- 괴물: 머리가 수술등인 의사. 부품의 원점은 관절이고 아래로 뻗는다 ----------
k = Kit(); k.cyl((0, .02, 0), .19, .34, 'coat2', .16, n=12)
for i in range(13): a = i * math.tau / 13; q = rg.uniform(.42, .72); m = R(math.degrees(a), 'Y') @ T(0, 0, .175) @ R(-9, 'X'); k.prism([(-.055, -.05), (.055, -.05), (.066, -q * .7), (.02, -q), (-.03, -q * .86), (-.066, -q * .72)], 0, .014, 'coat' if i % 3 else 'coat2', m)
k.make('M_Hips')
k = Kit(); k.cyl((0, .20, 0), .16, .42, 'coat', .23, n=12); k.ball((0, .46, -.05), .27, 'coat', (1.08, .72, .78), 2); k.ball((0, .60, -.09), .16, 'coat2', (1.2, .7, .9), 2); [k.box((s * .055, .34, .205), (.10, .44, .02), 'coat2', .004, R(s * 9, 'Z') @ R(8, 'X')) for s in (-1, 1)]; k.box((-.13, .30, .205), (.10, .13, .02), 'coat2', .004); [k.rod((-.15 + .03 * i, .33, .22), (-.15 + .03 * i, .42, .222), .006, 'steel') for i in range(3)]
for i in range(6): k.box((0, .06 + .055 * i, .19 + .004 * i), (.03, .012, .02), 'dark', 0)
k.make('M_Chest')
k = Kit(); k.path([(0, 0, 0), (0, .10, .06), (0, .16, .16), (0, .20, .26)], .042, 'skin', 8); [k.cyl((0, .02 + .045 * i, .03 + .055 * i), .054, .02, 'steel2', n=10, rot=UP @ R(-38, 'X')) for i in range(5)]; k.make('M_Neck')
# 머리: 원점은 목 끝, 등의 얼굴이 +Z
k = Kit(); k.cyl((0, .10, .02), .30, .10, 'steel', .335, n=28, axis='Z'); k.ball((0, .10, -.02), .30, 'steel2', (1, 1, .42), 3); k.cyl((0, .10, .075), .31, .02, 'dark', n=28, axis='Z')
b = [(.337 * math.cos(a * math.tau / 28), .10 + .337 * math.sin(a * math.tau / 28), .07) for a in range(29)]; k.path(b, .016, 'steel'); [k.path([(s * .33, .12, 0), (s * .42, .0, -.04), (s * .30, -.2, -.1), (s * .1, -.2, -.12)], .014, 'steel2') for s in (-1, 1)]
k.ball((0, -.22, .02), .165, 'skin', (.86, 1.18, .9), 2); k.ball((0, -.30, .075), .150, 'mask', (.95, .86, .72), 2); [k.path([(s * .13, -.30 + d, .09), (s * .20, -.16 + d * .4, -.06)], .006, 'cloth', 4) for s in (-1, 1) for d in (-.05, .05)]
arc = [(.125 * math.sin(a), -.325 + .075 * (1 - math.cos(a)) * 1.6, .182 - .085 * abs(math.sin(a)) ** 1.8) for a in np.linspace(-1.15, 1.15, 13)]; k.path(arc, .012, 'black', 5)
for i, p in enumerate(arc[1:-1]): k.box((p[0], p[1], p[2] + .008), (.014, .05, .010), 'tooth', 0, R(rg.uniform(-14, 14), 'Z'))
k.make('M_Head')
k = Kit(); k.ball((0, .10, .085), .092, '*eye', (1, 1, .35), 2); [k.ball((.195 * math.cos(a), .10 + .195 * math.sin(a), .085), .058, '*eye', (1, 1, .4), 2) for a in np.arange(6) * math.tau / 6 + .52]; k.make('M_Bulbs')
k = Kit(); k.rod((0, .02, 0), (0, -.54, 0), .072, 'coat', .062, 10); k.ball((0, 0, 0), .088, 'coat', sub=1); k.make('M_UpperArm')
k = Kit(); k.ball((0, 0, 0), .064, 'coat', sub=1); k.rod((0, 0, 0), (0, -.34, 0), .062, 'coat', .080, 10); k.rod((0, -.30, 0), (0, -.60, 0), .032, 'skin', .026, 8); k.make('M_Forearm')
k = Kit(); k.ball((0, -.05, 0), .058, 'skin', (.62, 1.1, 1), 1)
for i, z in enumerate((-.045, -.015, .015, .045)): l = (.30, .36, .37, .31)[i]; k.path([(0, -.08, z), (.012, -.08 - l * .45, z * 1.5 + .015), (-.03, -.08 - l, z * 1.7 + .02)], .010, 'skin', 5); k.rod((-.03, -.08 - l, z * 1.7 + .02), (-.055, -.17 - l, z * 1.8 + .03), .010, 'steel', .001, 5)
k.path([(0, -.03, .05), (.01, -.14, .10), (-.01, -.23, .11)], .010, 'skin', 5); k.make('M_Hand')
k = Kit(); k.rod((0, .02, 0), (0, -.55, 0), .080, 'dark2', .060, 10); k.make('M_Thigh')
k = Kit(); k.ball((0, 0, 0), .062, 'dark2', sub=1); k.rod((0, 0, 0), (0, -.50, 0), .058, 'dark2', .044, 10); k.box((0, -.53, .07), (.11, .08, .30), 'black', .025); k.make('M_Shin')

# ---------- 바깥: 병원 정면. 문은 z=0, 카메라는 +Z 쪽 ----------
k = Kit(); k.box((0, 3.3, -.3), (15, 6.6, .4), 'brick', 0); rgb = np.random.default_rng(5)
for i in range(150): k.box((rgb.uniform(-7.3, 7.3), rgb.integers(3, 62) * .105, -.095), (.26, .09, .03), rgb.choice(['brick2', 'stone2', 'brick2']), 0)
k.box((0, 6.65, -.2), (15.4, .3, .8), 'stone2', .03); k.box((0, 3.45, -.12), (15.2, .22, .3), 'stone2', .02); k.box((0, .25, -.12), (15.1, .5, .28), 'stone2', .02); k.box((0, 1.25, -.09), (2.0, 2.5, .03), 'black', 0)
for s in (-1, 1): k.box((s * 1.12, 1.35, .05), (.30, 2.7, .5), 'stone', .03); k.cyl((s * 1.65, 1.6, 1.0), .15, 3.2, 'stone', .13, n=14); k.box((s * 1.65, .12, 1.0), (.46, .24, .46), 'stone2', .02)
k.box((0, 3.3, .55), (4.2, .26, 1.5), 'stone2', .03); k.box((0, 2.62, .05), (2.55, .22, .5), 'stone', .03)
for i in range(3): k.box((0, .06 - i * .0, 1.15 + i * .3), (4.0 + i * .3, .12 * (3 - i) / 1.5, .32), 'stone', .015)
k.box((0, .10, .55), (4.0, .26, 1.0), 'stone', .015)
for x in (-6, -4, 4, 6, -5, -2.5, 0, 2.5, 5):
    y = 1.75 if abs(x) in (6, 4) else 4.95; k.box((x, y, -.08), (1.15, 1.6, .08), 'stone2', .02); k.box((x, y, -.05), (.95, 1.4, .06), 'black', 0)
    if x == 2.5: continue
    k.box((x, y, -.03), (.05, 1.4, .06), 'dark2', 0); k.box((x, y + .15, -.03), (.95, .05, .06), 'dark2', 0)
    if rgb.random() < .75: [k.box((x, y + rgb.uniform(-.5, .5), .02), (1.3, .17, .04), 'wood', .005, R(rgb.uniform(-16, 16), 'Z')) for _ in range(3)]
k.box((0, -.05, 7), (60, .1, 24), 'earth', 0); [k.box((rgb.uniform(-.9, .9), .012, 2.4 + i * .55), (rgb.uniform(.8, 1.3), .05, .45), 'stone2', .015, R(rgb.uniform(-9, 9), 'Y')) for i in range(14)]
def tree(x, z, h):
    def grow(p, d, l, r, n):
        q = p + d * l; k.rod(p, q, r, 'bark', r * .7, 6)
        if n: [grow(q, (d + Vector((rgb.uniform(-.8, .8), rgb.uniform(-.1, .45), rgb.uniform(-.8, .8)))).normalized(), l * .72, r * .62, n - 1) for _ in range(3)]
    grow(Vector((x, 0, z)), Vector((rgb.uniform(-.1, .1), 1, 0)).normalized(), h, .16, 3)
tree(-4.3, 3.2, 1.7); tree(5.2, 2.6, 1.9); tree(-7.4, 5.4, 2.1)
for s in (-1, 1): [(k.rod((s * (1.9 + i * .28), 0, 7.2), (s * (1.9 + i * .28), 1.5 + .1 * math.sin(i), 7.2), .018, 'dark', n=5)) for i in range(20)]; k.rod((s * 1.9, 1.25, 7.2), (s * 7.4, 1.25, 7.2), .02, 'dark'); k.box((s * 1.75, .9, 7.2), (.36, 1.8, .36), 'stone2', .03); k.ball((s * 1.75, 1.93, 7.2), .17, 'stone2')
k.make('Facade')
k = Kit(); k.box((0, 4.15, .24), (.30, .95, .08), '*lime', .01); k.box((0, 4.15, .24), (.95, .30, .082), '*lime', .01); k.make('FacadeSign')
k = Kit(); k.box((.48, 1.2, 0), (.95, 2.4, .08), 'green2', .015); [k.box((.48, y, .045), (.7, .8, .02), 'green', .01) for y in (.62, 1.72)]; k.box((.82, 1.15, .07), (.05, .3, .05), 'steel', .01); k.make('FacadeLeaf')
k = Kit(); k.ball((0, 0, 0), 2.2, '*moon', sub=3); k.make('Moon')

for o in list(sc.objects):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, o.name + '.fbx'), use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False)
print('MODELS OK')

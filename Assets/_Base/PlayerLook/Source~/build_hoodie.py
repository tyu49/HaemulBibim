"""후드집업을 만들어 FBX, 가슴 로고 텍스처, 버튼 아이콘으로 내보낸다.

실행: blender -b Assets/_Base/BoardPlayer/Source~/BoardPlayer.blend --python 이_파일
캐릭터와 같은 Rig에 스키닝해서 춤을 따라 움직인다. 앞은 -Y, 보는 사람 기준 오른쪽은 +X다.
LOOK_OUT 환경 변수로 내보낼 폴더를, LOOK_PREVIEW로 미리보기 폴더를 바꿀 수 있다.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.environ.get('LOOK_OUT') or os.path.dirname(HERE)
FONT = os.path.join(HERE, '..', '..', 'Font', 'CookieRun Black.otf')
os.makedirs(os.path.join(OUT, 'Icons'), exist_ok=True)
sc = bpy.context.scene
player, rig = bpy.data.objects['Player'], bpy.data.objects['Rig']
rig.data.pose_position = 'REST'


def material(name, rgb, rough=0.85, emit=False):
    m = bpy.data.materials.new(name); m.use_nodes = True
    if emit:
        t = m.node_tree; t.nodes.clear()
        e = t.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (*rgb, 1)
        o = t.nodes.new('ShaderNodeOutputMaterial'); t.links.new(e.outputs[0], o.inputs[0])
    else:
        b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough
    return m


# ---------- 로고: 사진의 엠블럼을 정면으로 다시 그린다 ----------
def flat(name, outline, z, mat, hole=None):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    a = [bm.verts.new((x, y, z)) for x, y in outline]
    if hole:
        b = [bm.verts.new((x, y, z)) for x, y in hole]
        for i in range(len(a)): bm.faces.new((a[i], a[(i + 1) % len(a)], b[(i + 1) % len(a)], b[i]))
    else:
        c = bm.verts.new((sum(p[0] for p in outline) / len(a), sum(p[1] for p in outline) / len(a), z))
        for i in range(len(a)): bm.faces.new((a[i], a[(i + 1) % len(a)], c))
    bm.to_mesh(me); bm.free(); me.materials.append(mat)
    o = bpy.data.objects.new(name, me); LOGO.objects.link(o); return o


def letter(ch, x, y, size, z, mat, grow=0.0):
    cu = bpy.data.curves.new('L' + ch, 'FONT'); cu.font = bpy.data.fonts.load(FONT, check_existing=True)
    cu.body = ch; cu.size = size; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.offset = grow
    cu.materials.append(mat); o = bpy.data.objects.new('L' + ch, cu); o.location = (x, y, z); LOGO.objects.link(o)


LOGO = bpy.data.collections.new('Logo'); sc.collection.children.link(LOGO)
gold, goldhi = material('L_gold', (0.50, 0.31, 0.03), emit=True), material('L_goldhi', (0.84, 0.58, 0.10), emit=True)
dark, white = material('L_dark', (0.012, 0.012, 0.018), emit=True), material('L_white', (0.93, 0.94, 0.93), emit=True)
silver, silver2 = material('L_silver', (0.62, 0.62, 0.64), emit=True), material('L_silver2', (0.27, 0.27, 0.30), emit=True)


def cog(r_out, r_in, n=8):
    """모서리마다 뾰족한 팔각 테두리"""
    pts = []
    for i in range(n):
        a = math.pi / 2 + i * math.tau / n
        for da, r in ((-0.13, r_in), (0, r_out), (0.13, r_in)): pts.append((r * math.cos(a + da), r * math.sin(a + da) + 0.08))
    return pts


flat('edge', cog(1.00, 0.90), 0.00, dark)
flat('gold', cog(0.96, 0.86), 0.01, gold)
flat('goldhi', cog(0.88, 0.80), 0.02, goldhi)
flat('inner', cog(0.74, 0.70), 0.03, dark)
for ch, x, y, s in (('G', -0.47, 0.12, 0.92), ('M', 0.48, 0.12, 0.78), ('G', -0.02, 0.14, 1.40)):
    letter(ch, x, y, s, 0.05 if s < 1.2 else 0.07, dark, 0.035)
    letter(ch, x, y, s, 0.06 if s < 1.2 else 0.08, white)
arc = lambda x: -0.66 - 0.16 * (1 - (x / 0.86) ** 2) + 0.10
flat('tip', [(-0.12, -0.74), (0.12, -0.74), (0, -1.0)], 0.085, goldhi)
for s in (-1, 1):
    flat('tail', [(0.66 * s, -0.42), (0.98 * s, -0.40), (0.90 * s, -0.55), (0.98 * s, -0.70), (0.66 * s, -0.70)], 0.09, silver2)
xs = [-0.80 + 1.6 * i / 24 for i in range(25)]
top, bot = [(x, arc(x) + 0.13) for x in xs], [(x, arc(x) - 0.13) for x in xs]


def strip(name, up, lo, z, mat):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    a, b = [bm.verts.new((*p, z)) for p in up], [bm.verts.new((*p, z)) for p in lo]
    for i in range(len(a) - 1): bm.faces.new((a[i], b[i], b[i + 1], a[i + 1]))
    bm.to_mesh(me); bm.free(); me.materials.append(mat); LOGO.objects.link(bpy.data.objects.new(name, me))


strip('ribbonE', [(x * 1.03, y + 0.03) for x, y in top], [(x * 1.03, y - 0.03) for x, y in bot], 0.10, dark)
strip('ribbon', top, bot, 0.11, silver)

cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'
for l in [o for o in bpy.data.objects if o.type == 'LIGHT']: bpy.data.objects.remove(l)
sc.render.film_transparent = True; sc.view_settings.view_transform = 'Standard'
sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'


def render(path, size):
    sc.render.resolution_x = sc.render.resolution_y = size; sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


player.hide_render = True
cam.location = (0, 0.04, 3); cam.data.ortho_scale = 2.12
LOGO_PNG = os.path.join(OUT, 'Hoodie_Logo.png')
render(LOGO_PNG, 512)
for o in list(LOGO.objects): bpy.data.objects.remove(o)

# ---------- 옷 ----------
gray, rib = material('Hood_Gray', (0.47, 0.46, 0.48)), material('Hood_Rib', (0.33, 0.33, 0.355))
navy, metal = material('Hood_Navy', (0.012, 0.018, 0.055)), material('Hood_Metal', (0.72, 0.73, 0.76), 0.35)
logo = material('Hood_Logo', (1, 1, 1)); nt = logo.node_tree
tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = bpy.data.images.load(LOGO_PNG)
bs = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
nt.links.new(tex.outputs[0], bs.inputs['Base Color']); nt.links.new(tex.outputs[1], bs.inputs['Alpha'])
MATS = [gray, rib, navy, metal, logo]
GRAY, RIB, NAVY, METAL, LOGOM = range(5)

bm = bmesh.new(); dl = bm.verts.layers.deform.new(); uvl = bm.loops.layers.uv.new('UV')
BONES = ['Hips', 'Chest', 'Arm.L', 'Forearm.L', 'Arm.R', 'Forearm.R']
step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(min(1, max(0, (x - a) / (b - a))))


def torso_w(p):
    c = step(0.365, 0.445, p.z); return {1: c, 0: 1 - c}


def arm_w(side):
    a, f = (2, 3) if side > 0 else (4, 5)
    return lambda p: (lambda k: {a: k, f: 1 - k})(step(0.428, 0.488, p.z))


def vert(p, w):
    v = bm.verts.new(p)
    for g, x in w(Vector(p)).items():
        if x > 0.001: v[dl][g] = x
    return v


def grid(rows, mat, w, closed=True, cap0=False, cap1=False, uv=None):
    vs = [[vert(p, w) for p in r] for r in rows]; n = len(rows[0])
    for r in range(len(rows) - 1):
        for i in range(n if closed else n - 1):
            j = (i + 1) % n; q = (vs[r][i], vs[r][j], vs[r + 1][j], vs[r + 1][i])
            f = bm.faces.new(q); f.material_index = mat; f.smooth = True
            if uv:
                for lp, (a, b) in zip(f.loops, ((r, i), (r, j), (r + 1, j), (r + 1, i))):
                    lp[uvl].uv = (b / (n - 1), a / (len(rows) - 1))
    if cap0: f = bm.faces.new(vs[0][::-1]); f.material_index = mat
    if cap1: f = bm.faces.new(vs[-1]); f.material_index = mat


def tube(pts, rad, mat, w, seg=8, flat_=1.0):
    pts = [Vector(p) for p in pts]; rows = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        u = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((0, -1, 0))
        x = t.cross(u).normalized(); y = x.cross(t).normalized(); r = rad[i] if isinstance(rad, list) else rad
        rows.append([p + (x * math.cos(k) + y * math.sin(k) * flat_) * r for k in (j * math.tau / seg for j in range(seg))])
    grid(rows, mat, w, cap0=True, cap1=True)


# 몸통 섬만 골라 바깥 반지름을 잰다
src = bmesh.new(); src.from_mesh(player.data); src.verts.ensure_lookup_table()
seed = max(src.verts, key=lambda v: -abs(v.co.z - 0.55) - (abs(v.co.y + 0.14)) * 3)
keep, st = {seed}, [seed]
while st:
    for e in st.pop().link_edges:
        for v in e.verts:
            if v not in keep: keep.add(v); st.append(v)
bmesh.ops.delete(src, geom=[v for v in src.verts if v not in keep], context='VERTS')
bvh = BVHTree.FromBMesh(src)
AX = -0.008


def body_r(a, z):
    d = Vector((math.sin(a), -math.cos(a), 0)); hit = bvh.ray_cast(Vector((0, AX, z)) + d * 0.6, -d, 0.6)
    return 0.6 - hit[3] if hit[0] else 0.0


def shell_r(a, z):
    """몸보다 조금 크고, 아래는 허벅지를 덮을 만큼 넉넉하게"""
    r = max(body_r(a, zz) for zz in (z - 0.012, z, z + 0.012)) + 0.021
    low = 1 - step(0.40, 0.52, z)
    rx, ry = 0.150 + 0.026 * low, 0.128 + 0.026 * low
    ell = 1 / math.hypot(math.sin(a) / rx, math.cos(a) / ry)
    return max(r, ell if z < 0.56 else 0)


def surf(a, z, off=0.0):
    r = shell_r(a, z) + off; return Vector((r * math.sin(a), AX - r * math.cos(a), z))


def surf_x(x, z, off=0.0):
    """앞면에서 가로 위치가 x인 점"""
    a = 0.0
    for _ in range(12): a = math.asin(max(-0.98, min(0.98, x / (shell_r(a, z) + off))))
    return surf(a, z, off)


N = 48
ang = [i * math.tau / N for i in range(N)]
zs = [0.372 + (0.700 - 0.372) * i / 17 for i in range(18)]
rows = []
for z in zs:
    blouse = 0.012 * math.exp(-((z - 0.395) / 0.022) ** 2)  # 밑단 위로 살짝 부푼 천
    rows.append([surf(a, z, blouse + 0.0025 * math.sin(a * 5 + z * 60) * (1 - step(0.45, 0.6, z))) for a in ang])
inner = [Vector((p.x * 0.90, AX + (p.y - AX) * 0.90, p.z - 0.012)) for p in rows[-1]]
grid(rows + [inner], GRAY, torso_w)
# 골지 밑단
RN = 112
hem = []
for z, o in ((0.330, -0.006), (0.334, 0.0), (0.352, 0.002), (0.370, 0.0), (0.376, -0.008)):
    hem.append([surf(a, 0.372, o - 0.004 + (0.0022 if i % 2 else -0.0010)) + Vector((0, 0, z - 0.372)) for i, a in enumerate(j * math.tau / RN for j in range(RN))])
hem.insert(0, [Vector((p.x * 0.93, AX + (p.y - AX) * 0.93, 0.340)) for p in hem[0]])
grid(hem, RIB, torso_w)

for s in (1, -1):
    w, cx, rows = arm_w(s), 0.141 * s, []
    for k in range(1, 6):  # 둥근 어깨
        t = k / 6 * math.pi / 2; rows.append((0.080 * math.sin(t), 0.609 + 0.080 * math.cos(t)))
    for k in range(16):
        z = 0.609 - (0.609 - 0.336) * k / 15
        rows.append((0.080 - 0.006 * (0.609 - z) / 0.27 + 0.0035 * math.sin((z - 0.336) * 95) * step(0.62, 0.40, z)
                     + 0.004 * math.exp(-((z - 0.352) / 0.014) ** 2), z))
    grid([[Vector((cx + r * math.sin(a), -r * 0.98 * math.cos(a), z)) for a in (i * math.tau / 28 for i in range(28))] for r, z in rows],
         GRAY, w, cap0=True)
    cuff = []
    for z, r in ((0.340, 0.066), (0.337, 0.0725), (0.322, 0.0735), (0.304, 0.0725), (0.301, 0.066), (0.312, 0.062)):
        cuff.append([Vector((cx + (r + (0.0015 if i % 2 else -0.001)) * math.sin(a), -(r + (0.0015 if i % 2 else -0.001)) * math.cos(a), z))
                     for i, a in enumerate(j * math.tau / 56 for j in range(56))])
    grid(cuff, RIB, w)

# 뒤로 내린 모자: 목을 감싸다 뒤에서 두꺼워진다
M = 40; rows, lining = [], []
for i in range(M + 1):
    th = math.radians(-168 + 336 * i / M); b = 0.5 + 0.5 * math.cos(th); e = step(0, 0.16, min(i, M - i) / M)
    c = Vector(((0.136 - 0.018 * b) * math.sin(th), AX + (0.127 + 0.045 * b) * math.cos(th), 0.652 + 0.046 * step(0.02, 0.55, b) - 0.026 * step(0.6, 1, b)))
    out = Vector((math.sin(th), math.cos(th), 0)); ra, rb = 0.016 + 0.040 * b * e, 0.017 + 0.036 * b * e
    rows.append([c + out * ra * math.cos(k) + Vector((0, 0, 1)) * rb * math.sin(k) for k in (j * math.tau / 14 for j in range(14))])
    lining.append(c - out * ra * 0.50 + Vector((0, 0, rb * 0.80)))
grid(rows, GRAY, lambda p: {1: 1.0}, cap0=True, cap1=True)
tube(lining, 0.0085, NAVY, lambda p: {1: 1.0})
bag = []
for r in range(1, 12):
    t = math.pi * r / 12; row = []
    for k in range(24):
        a = k * math.tau / 24; z = math.cos(t)
        wide = 0.112 * (1 - 0.40 * step(0.1, -1.0, z))  # 아래로 갈수록 좁아지는 고깔
        row.append(Vector((wide * math.sin(t) * math.sin(a), 0.150 + 0.046 * math.sin(t) * math.cos(a) + 0.010 * z, 0.606 + 0.086 * z)))
    bag.append(row)
grid(bag, GRAY, lambda p: {1: 1.0}, cap0=True, cap1=True)

# 지퍼, 끈, 주머니
zz = [0.336 + (0.652 - 0.336) * i / 22 for i in range(23)]
front = lambda z: surf(0, max(z, 0.374), 0.0022 + (0.012 * math.exp(-((max(z, 0.374) - 0.395) / 0.022) ** 2))) * 1 + Vector((0, 0, min(0, z - 0.374)))
for wd, off, mt in ((0.0125, 0.0, RIB), (0.0048, 0.0028, METAL)):
    grid([[front(z) + Vector((x, y - off, 0)) for x, y in ((-wd, 0.004), (-wd * 0.8, -0.0015), (wd * 0.8, -0.0015), (wd, 0.004))] for z in zz], mt, torso_w, closed=False)
pull = front(0.640)
tube([pull + Vector((0, -0.006, 0.006)), pull + Vector((0, -0.008, -0.006)), pull + Vector((0, -0.007, -0.030))], [0.0075, 0.0065, 0.0055], METAL, torso_w, flat_=0.6)
for s in (1, -1):
    ln = 0.150 if s > 0 else 0.135
    pts = [Vector((0.040 * s, surf_x(0.040 * s, 0.655).y - 0.010, 0.664))]
    pts += [surf_x((0.041 + 0.004 * math.sin(k * 0.9)) * s, 0.648 - ln * k / 8, 0.006) for k in range(9)]
    tube(pts, 0.0062, NAVY, torso_w)
    tube([pts[-1] + Vector((0, 0, 0.004)), pts[-1] + Vector((0, 0, -0.018))], 0.0080, NAVY, torso_w)
    pk = [surf_x((0.078 + 0.050 * t) * s, 0.480 - 0.080 * t, 0.0035) for t in (i / 8 for i in range(9))]
    tube(pk, 0.0048, RIB, torso_w, seg=6)

# 가슴 로고: 옷 곡면 위에 얹는다
LX, LZ, LS = 0.092, 0.583, 0.042
G = 8
grid([[surf_x(LX - LS + 2 * LS * i / G, LZ - LS + 2 * LS * r / G, 0.0045) for i in range(G + 1)] for r in range(G + 1)], LOGOM, torso_w, closed=False, uv=True)

bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if f.material_index != LOGOM])
for f in bm.faces:
    f.normal_update()
    if f.material_index == LOGOM and f.normal.y > 0: f.normal_flip()
me = bpy.data.meshes.new('Hoodie'); bm.to_mesh(me); bm.free()
for m in MATS: me.materials.append(m)
me.set_sharp_from_angle(angle=math.radians(50))
hoodie = bpy.data.objects.new('Hoodie', me); sc.collection.objects.link(hoodie)
for b in BONES: hoodie.vertex_groups.new(name=b)
# 입는 순간 부풀었다가 몸에 붙는 연출용. 몸통과 소매가 각자의 축에서 바깥으로 벌어진다.
hoodie.shape_key_add(name='Basis'); puff = hoodie.shape_key_add(name='Puff', from_mix=False)
for v in me.vertices:
    arm = sum(g.weight for g in v.groups if g.group >= 2)
    d = Vector((v.co.x - (math.copysign(0.141, v.co.x) if arm > 0.5 else 0), v.co.y - (0 if arm > 0.5 else AX), 0))
    puff.data[v.index].co = v.co + (d.normalized() * 0.05 if d.length > 1e-5 else d) + Vector((0, 0, 0.012))
hoodie.parent = rig; mod = hoodie.modifiers.new('Rig', 'ARMATURE'); mod.object = rig
print('TRIS', sum(len(f.vertices) - 2 for f in me.polygons), 'bounds', [tuple(round(v, 3) for v in c) for c in (hoodie.bound_box[0], hoodie.bound_box[6])])

bpy.ops.object.select_all(action='DESELECT'); hoodie.select_set(True); rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'PlayerHoodie.fbx'), use_selection=True, object_types={'MESH', 'ARMATURE'},
                         apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, mesh_smooth_type='FACE', bake_anim=False)

# ---------- 아이콘과 미리보기 ----------
for rot, power in (((50, 0, -30), 3.0), ((60, 0, 70), 1.0)):
    l = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); l.data.energy = power
    l.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(l)
sc.world = sc.world or bpy.data.worlds.new('World'); sc.world.use_nodes = True
bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs[0].default_value = (0.8, 0.85, 1, 1); bg.inputs[1].default_value = 0.5


def shoot(path, center, yaw, pitch, scale, size):
    R = Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(90 - pitch), 4, 'X')
    cam.data.ortho_scale = scale; cam.matrix_world = Matrix.Translation(Vector(center) + R.to_3x3() @ Vector((0, 0, 3))) @ R
    render(path, size)


shoot(os.path.join(OUT, 'Icons', 'Icon_Hoodie.png'), (0, 0, 0.515), 14, 8, 0.50, 256)
prev = os.environ.get('LOOK_PREVIEW')
if prev:
    player.hide_render = False
    pb = material('PB', (0.9, 0.3, 0.25)); player.data.materials[0] = pb
    back = bpy.data.objects.new('BackSun', bpy.data.lights.new('BackSun', 'SUN')); back.data.energy = 2.5
    back.rotation_euler = (math.radians(-55), 0, math.radians(20)); sc.collection.objects.link(back)
    shoot(os.path.join(prev, 'hd_bb.png'), (0, 0, 0.58), 160, 20, 0.8, 640); back.hide_render = True
    for tag, y, p in (('f', 0, 5), ('q', 35, 10), ('b', -28, 15), ('s', 90, 5)): shoot(os.path.join(prev, 'hd_%s.png' % tag), (0, 0, 0.58), y, p, 1.2, 640)
    shoot(os.path.join(prev, 'hd_c.png'), (0.03, 0, 0.57), 8, 5, 0.32, 640)
    puff.value = 1; shoot(os.path.join(prev, 'hd_puff.png'), (0, 0, 0.58), 20, 8, 1.2, 640); puff.value = 0
    rig.data.pose_position = 'POSE'
    for n, r in (('Arm.L', (0, 0, -100)), ('Arm.R', (70, 0, 20)), ('Forearm.R', (60, 0, 0)), ('Forearm.L', (0, 0, -40)), ('Chest', (18, 12, 0)), ('Thigh.L', (45, 0, 0))):
        pbn = rig.pose.bones[n]; pbn.rotation_mode = 'XYZ'; pbn.rotation_euler = [math.radians(v) for v in r]
    bpy.context.view_layer.update()
    shoot(os.path.join(prev, 'hd_p.png'), (0, 0, 0.58), 20, 8, 1.3, 640)

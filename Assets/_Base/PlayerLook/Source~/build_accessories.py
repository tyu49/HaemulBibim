"""머리 악세서리를 만들어 FBX와 버튼 아이콘으로 내보낸다.

실행: blender -b Assets/_Base/BoardPlayer/Source~/BoardPlayer.blend --python 이_파일
머리는 중심 (0, -0.0126, 0.91), 반지름 (0.2205, 0.192, 0.216)인 타원체다.
각 악세서리의 원점은 Head 뼈의 시작점(0, 0, 0.728)이라 뼈 아래에 그대로 붙이면 맞는다.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.dirname(HERE)
PIVOT = Vector((0, 0, 0.728))
CY = -0.0126
SY = 0.192 / 0.2205

COLORS = {
    'Navy': (0.045, 0.085, 0.24), 'Black': (0.02, 0.02, 0.028), 'Gold': (1.0, 0.62, 0.08),
    'Red': (0.85, 0.06, 0.07), 'White': (0.95, 0.93, 0.88), 'Pink': (1.0, 0.33, 0.52),
    'Green': (0.16, 0.55, 0.16), 'Blue': (0.05, 0.38, 0.9),
}
mats = {}
for name, c in COLORS.items():
    m = bpy.data.materials.new('Acc_' + name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*c, 1)
    b.inputs['Roughness'].default_value = 0.35 if name in ('Black', 'Gold') else 0.6
    b.inputs['Metallic'].default_value = 0.0
    mats[name] = m


class Part:
    """한 악세서리. 재질별 면을 한 메시에 모은다."""
    def __init__(self, name):
        self.name, self.bm, self.used = name, bmesh.new(), []

    def slot(self, mat):
        if mat not in self.used: self.used.append(mat)
        return self.used.index(mat)

    def grid(self, rows, mat, closed=True, cap_start=False, cap_end=False, matrix=None, pick=None):
        bm = self.bm
        vs = [[bm.verts.new(matrix @ Vector(p) if matrix else Vector(p)) for p in row] for row in rows]
        n = len(vs[0]); faces = []
        for r in range(len(vs) - 1):
            for i in range(n if closed else n - 1):
                j = (i + 1) % n
                f = bm.faces.new((vs[r][i], vs[r][j], vs[r + 1][j], vs[r + 1][i]))
                f.material_index = self.slot(pick(r, i) if pick else mat); faces.append(f)
        if cap_start: f = bm.faces.new(vs[0][::-1]); f.material_index = self.slot(mat); faces.append(f)
        if cap_end: f = bm.faces.new(vs[-1]); f.material_index = self.slot(mat); faces.append(f)
        for f in faces: f.smooth = True

    def lathe(self, profile, mat, seg=40, sy=SY, cy=CY, shear=0.0, matrix=None, pick=None, twist=0.0):
        rows = []
        for k, (r, z) in enumerate(profile):
            r = max(r, 0.0005)
            rows.append([(r * math.sin(a), cy + r * sy * -math.cos(a), z + shear * r * math.cos(a))
                         for a in (i * math.tau / seg + k * twist for i in range(seg))])
        self.grid(rows, mat, cap_start=True, cap_end=True, matrix=matrix, pick=pick)

    def tube(self, points, radius, mat, closed=False, seg=10, up=Vector((0, 0, 1))):
        rows, n = [], len(points)
        pts = [Vector(p) for p in points]
        for i, p in enumerate(pts):
            a = pts[(i - 1) % n] if closed or i > 0 else p
            b = pts[(i + 1) % n] if closed or i < n - 1 else p
            t = (b - a).normalized()
            u = up if abs(t.dot(up)) < 0.95 else Vector((1, 0, 0))
            x = t.cross(u).normalized(); y = x.cross(t)
            rows.append([p + (x * math.cos(k) + y * math.sin(k)) * radius
                         for k in (j * math.tau / seg for j in range(seg))])
        if closed: rows.append(rows[0])
        self.grid(rows, mat, cap_start=not closed, cap_end=not closed)

    def ball(self, center, radius, mat, scale=(1, 1, 1), matrix=None):
        rows = []
        for r in range(1, 10):
            t = math.pi * r / 10
            rows.append([(math.sin(t) * math.cos(a) * radius * scale[0], math.sin(t) * math.sin(a) * radius * scale[1],
                          -math.cos(t) * radius * scale[2]) for a in (i * math.tau / 16 for i in range(16))])
        m = Matrix.Translation(Vector(center)) @ (matrix or Matrix())
        self.grid(rows, mat, cap_start=True, cap_end=True, matrix=m)

    def prism(self, outline, depth, mat, matrix, bulge=0.0):
        """outline은 XZ 평면, 앞은 -Y."""
        c = Vector((sum(p[0] for p in outline) / len(outline), 0, sum(p[1] for p in outline) / len(outline)))
        front = [self.bm.verts.new(matrix @ Vector((x, -depth, z))) for x, z in outline]
        back = [self.bm.verts.new(matrix @ Vector((x, 0, z))) for x, z in outline]
        mid = self.bm.verts.new(matrix @ (c + Vector((0, -depth - bulge, 0))))
        n = len(outline)
        for i in range(n):
            j = (i + 1) % n
            for f in (self.bm.faces.new((front[i], front[j], back[j], back[i])), self.bm.faces.new((mid, front[j], front[i]))):
                f.material_index = self.slot(mat)

    def finish(self):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        bmesh.ops.translate(self.bm, verts=self.bm.verts, vec=-PIVOT)
        me = bpy.data.meshes.new(self.name); self.bm.to_mesh(me); self.bm.free()
        for m in self.used: me.materials.append(mats[m])
        me.set_sharp_from_angle(angle=math.radians(42))
        ob = bpy.data.objects.new(self.name, me); ob.location = PIVOT
        bpy.context.scene.collection.objects.link(ob)
        return ob


def ring(rx, ry, z, cy=CY, n=48):
    return [(rx * math.sin(a), cy - ry * math.cos(a), z) for a in (i * math.tau / n for i in range(n))]


def star(r, k=0.45, n=5):
    return [((r if i % 2 == 0 else r * k) * math.sin(i * math.pi / n), (r if i % 2 == 0 else r * k) * math.cos(i * math.pi / n))
            for i in range(n * 2)]


def police():
    p = Part('PoliceHat')
    p.lathe([(0.203, 0.985), (0.212, 0.99), (0.212, 1.05), (0.205, 1.055)], 'Black')
    # 앞이 높이 솟은 모자 윗부분
    p.lathe([(0.200, 1.045), (0.236, 1.085), (0.272, 1.125), (0.279, 1.145), (0.268, 1.163), (0.225, 1.176), (0.10, 1.184), (0, 1.185)],
            'Navy', shear=0.16)
    # 챙
    top, bottom, n = [], [], 28
    for i in range(n + 1):
        a = math.radians(-74 + 148 * i / n); w = math.cos(a / math.radians(74) * math.pi / 2) ** 0.55
        for rows, dz in ((top, 0.0), (bottom, -0.014)):
            row = []
            for k in range(5):
                q = k / 4; r = 0.205 + 0.115 * w * q
                row.append((r * math.sin(a), CY - r * SY * math.cos(a), 1.004 + dz - 0.05 * w * q * q))
            rows.append(row)
    p.grid([t + b[::-1] for t, b in zip(top, bottom)], 'Black', cap_start=True, cap_end=True)
    p.tube([(0.217 * math.sin(a), CY - 0.217 * SY * math.cos(a), 1.022) for a in (math.radians(-80 + 160 * i / 24) for i in range(25))], 0.0085, 'Gold')
    m = Matrix.Translation((0, CY - 0.232 * SY, 1.108)) @ Matrix.Rotation(math.radians(24), 4, 'X')
    p.prism([(0, .062), (.026, .048), (.052, .05), (.05, .0), (.03, -.04), (0, -.06), (-.03, -.04), (-.05, .0), (-.052, .05), (-.026, .048)],
            0.022, 'Gold', m, 0.006)
    p.prism(star(0.028), 0.014, 'White', m @ Matrix.Translation((0, -0.022, 0.002)), 0.004)
    return p.finish()


def glasses():
    p = Part('Glasses')
    for s in (-1, 1):
        c = Vector((0.088 * s, 0, 0.902)); pts = []
        for i in range(40):
            a = i * math.tau / 40
            x = c.x + 0.077 * math.cos(a)
            # 얼굴 곡면을 따라 뒤로 휜다
            pts.append((x, -0.222 + 0.9 * x * x, c.z + 0.077 * math.sin(a)))
        p.tube(pts, 0.0125, 'Black', closed=True, up=Vector((0, 1, 0)))
        x0 = 0.165 * s
        p.tube([(x0, -0.198, 0.912), (0.200 * s, -0.150, 0.915), (0.226 * s, -0.06, 0.915), (0.230 * s, 0.02, 0.912), (0.222 * s, 0.065, 0.89)],
               0.0105, 'Black')
    p.tube([(0.016 * k / 3, -0.226 + 0.0006 * k * k, 0.915 + 0.010 * (1 - (k / 3) ** 2)) for k in range(-3, 4)], 0.0105, 'Black')
    return p.finish()


def flower():
    p = Part('Flower')
    base = Vector((0.135, -0.118, 1.062))
    normal = Vector((0.62, -0.55, 0.62)).normalized()
    m = Matrix.Translation(base) @ normal.to_track_quat('Z', 'Y').to_matrix().to_4x4() @ Matrix.Scale(1.18, 4)
    for i in range(6):
        r = m @ Matrix.Rotation(i * math.tau / 6, 4, 'Z') @ Matrix.Translation((0.066, 0, 0.018)) @ Matrix.Rotation(math.radians(-16), 4, 'Y')
        p.ball((0, 0, 0), 0.05, 'Pink', (1.08, 0.78, 0.30), r)
    p.ball((0, 0, 0), 0.036, 'Gold', (1, 1, 0.75), m @ Matrix.Translation((0, 0, 0.034)))
    for a in (200, 262):
        r = m @ Matrix.Rotation(math.radians(a), 4, 'Z') @ Matrix.Translation((0.105, 0, -0.004)) @ Matrix.Rotation(math.radians(14), 4, 'Y')
        p.ball((0, 0, 0), 0.056, 'Green', (1.15, 0.5, 0.18), r)
    return p.finish()


def crown():
    p = Part('Crown')
    n, points = 60, 6
    def shell(r0, r1, inset):
        low, high = [], []
        for i in range(n):
            a = i * math.tau / n; t = (i * points / n) % 1.0
            peak = abs(1 - 2 * t)  # 0번 각도(정면)가 꼭대기
            z = 1.085 + 0.105 * peak ** 1.15
            for row, r, zz in ((low, r0 - inset, 1.015), (high, r1 + (z - 1.085) * 0.25 - inset, z)):
                row.append((r * math.sin(a), CY - r * SY * math.cos(a), zz))
        return low, high
    lo, ho = shell(0.208, 0.211, 0); li, hi = shell(0.208, 0.211, 0.016)
    p.grid([li, lo, ho, hi, li], 'Gold')
    p.tube(ring(0.211, 0.211 * SY, 1.024), 0.014, 'Gold', closed=True)
    for i in range(points):
        a = i * math.tau / points
        d = Vector((math.sin(a), -SY * math.cos(a), 0))
        p.ball(Vector((0, CY, 1.196)) + d * 0.230, 0.0185, 'White')
        p.ball(Vector((0, CY, 1.068)) + d * 0.213, 0.021, 'Red' if i % 2 == 0 else 'Blue', (1, 1, 1.15))
    return p.finish()


def party():
    p = Part('PartyHat')
    tilt = Matrix.Translation((0, 0, 1.03)) @ Matrix.Rotation(math.radians(-9), 4, 'Y') @ Matrix.Translation((0, 0, -1.03))
    rows = 18
    prof = [(0.150 * (1 - k / rows) + 0.004, 1.055 + 0.31 * k / rows) for k in range(rows + 1)]
    p.lathe(prof, 'Blue', seg=36, sy=1, matrix=tilt, twist=math.radians(9), pick=lambda r, i: 'White' if (i // 6) % 2 else 'Red')
    p.tube([tilt @ Vector(v) for v in ring(0.152, 0.152, 1.058)], 0.016, 'Gold', closed=True)
    for d in [Vector((math.cos(a) * math.cos(b), math.sin(a) * math.cos(b), math.sin(b))) for a, b in
              [(i * math.tau / 6, 0.1) for i in range(6)] + [(i * math.tau / 5 + 0.4, 0.9) for i in range(5)] + [(0, -0.9), (2.1, -0.9), (4.2, -0.9)]]:
        p.ball(tilt @ Vector((0, CY, 1.375)) + d * 0.024, 0.026, 'Gold')
    return p.finish()


items = [police(), glasses(), flower(), crown(), party()]

bpy.ops.object.select_all(action='DESELECT')
for o in items: o.select_set(True)
bpy.context.view_layer.objects.active = items[0]
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'PlayerAccessories.fbx'), use_selection=True, object_types={'MESH'},
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, mesh_smooth_type='FACE', bake_anim=False)
for o in items: print('TRIS', o.name, sum(len(f.vertices) - 2 for f in o.data.polygons), [m.name for m in o.data.materials])

# ---------- 아이콘: 머리에 쓴 모습 대신 물건만 크게 ----------
sc = bpy.context.scene
for l in [o for o in bpy.data.objects if o.type in ('LIGHT', 'CAMERA')]: bpy.data.objects.remove(l)
cam = bpy.data.objects.new('IconCam', bpy.data.cameras.new('IconCam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'
for rot, power in (((50, 0, -35), 3.4), ((60, 0, 70), 1.2)):
    l = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); l.data.energy = power
    l.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(l)
sc.world = sc.world or bpy.data.worlds.new('World'); sc.world.use_nodes = True
bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs[0].default_value = (0.8, 0.85, 1, 1); bg.inputs[1].default_value = 0.55
sc.render.film_transparent = True; sc.view_settings.view_transform = 'Standard'
sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
sc.render.resolution_x = sc.render.resolution_y = 256
player = [o for o in bpy.data.objects if o.name in ('Player', 'Rig')]


def shoot(path, targets, yaw, pitch, margin):
    R = Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(90 - pitch), 4, 'X')
    ps = [R.inverted() @ (o.matrix_world @ Vector(c)) for o in targets for c in o.bound_box]
    lo = Vector([min(p[i] for p in ps) for i in range(3)]); hi = Vector([max(p[i] for p in ps) for i in range(3)])
    c = (lo + hi) / 2; cam.data.ortho_scale = max(hi.x - lo.x, hi.y - lo.y) * margin
    cam.matrix_world = Matrix.Translation(R @ Vector((c.x, c.y, hi.z + 2))) @ R
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)


for o in player: o.hide_render = True
for o in items:
    for q in items: q.hide_render = q is not o
    shoot(os.path.join(OUT, 'Icons', 'Icon_%s.png' % o.name), [o], 40 if o.name == 'Flower' else 22, 14, 1.04 if o.name != 'Glasses' else 1.1)
preview = os.environ.get('LOOK_PREVIEW')
if preview:
    for o in player: o.hide_render = False
    for o in items:
        for q in items: q.hide_render = q is not o
        for tag, yaw in (('f', 20), ('b', 150)):
            shoot(os.path.join(preview, 'pv_%s_%s.png' % (o.name, tag)), [player[0] if player[0].type == 'MESH' else player[1], o], yaw, 8, 1.05)

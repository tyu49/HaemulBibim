"""괴물의 몸(MonsterBody.fbx)을 곧게 세우고 뼈대를 넣어 Models/Monster.fbx로 내보낸다. 머리는 게임에서 플레이어의 것을 붙인다.
실행: blender -b --factory-startup --python 이_파일
"""
import bmesh
import bpy, os, math, numpy as np
from mathutils import Matrix, Vector
HERE = os.path.dirname(os.path.abspath(__file__)); MODELS = os.path.join(os.path.dirname(HERE), 'Models'); HEIGHT = 1.92
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(HERE, 'MonsterBody.fbx'))
body = next(o for o in bpy.data.objects if o.type == 'MESH'); body.name = 'Body'
for image, name in (('base_color', 'Monster_Skin'), ('normal', 'Monster_Skin_N')):
    i = bpy.data.images[image]; i.filepath_raw = os.path.join(MODELS, name + '.png'); i.file_format = 'PNG'
    if name.endswith('_N'): i.scale(1024, 1024)
    i.save()
# 원본은 뒤로 20도쯤 누워 있다.
body.data.transform(body.matrix_world); body.matrix_world = Matrix(); body.data.transform(Matrix.Rotation(math.radians(19), 4, 'X'))
v = np.array([x.co for x in body.data.vertices]); lo, hi = v[:, 2].min(), v[:, 2].max(); k = HEIGHT / (hi - lo)
hip = v[np.abs(v[:, 2] - (lo + (hi - lo) * .55)) < .05]; body.data.transform(Matrix.Scale(k, 4) @ Matrix.Translation((0, -hip[:, 1].mean(), -lo)))
v = np.array([x.co for x in body.data.vertices])


def joint(x, h, r=.09):      # 정면에서 본 자리(키를 1로)의 살 한가운데
    x *= HEIGHT; z = h * HEIGHT; near = v[(np.abs(v[:, 0] - x) < r) & (np.abs(v[:, 2] - z) < .06)]; return Vector((x, (near[:, 1].min() + near[:, 1].max()) / 2, z))


rig = bpy.data.objects.new('Rig', bpy.data.armatures.new('Rig')); bpy.context.collection.objects.link(rig); bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode='EDIT'); bones = rig.data.edit_bones
def bone(name, a, b, parent=None):
    e = bones.new(name); e.head, e.tail = a, b; e.parent = bones[parent] if parent else None
bone('Hips', joint(0, .56), joint(0, .68)); bone('Chest', joint(0, .68), joint(0, .90), 'Hips'); bone('Neck', joint(0, .90), joint(0, .985), 'Chest')
for s, x in (('L', 1), ('R', -1)):
    sh, el, wr, ha = joint(.195 * x, .845), joint(.222 * x, .70), joint(.272 * x, .565), joint(.275 * x, .47)
    bone('Arm.' + s, sh, el, 'Chest'); bone('Forearm.' + s, el, wr, 'Arm.' + s); bone('Hand.' + s, wr, ha, 'Forearm.' + s)
    th, kn, an = joint(.082 * x, .56), joint(.108 * x, .31), joint(.135 * x, .07, .06); toe = Vector((an.x, v[(v[:, 2] < .1) & (v[:, 0] * x > 0)][:, 1].min(), .03))
    bone('Thigh.' + s, th, kn, 'Hips'); bone('Shin.' + s, kn, an, 'Thigh.' + s); bone('Foot.' + s, an, toe, 'Shin.' + s)
seg = {b.name: (np.array(b.head), np.array(b.tail)) for b in bones}; bpy.ops.object.mode_set(mode='OBJECT')
for n, (a, b) in seg.items(): print('J', n, a.round(2), b.round(2))
body.select_set(True); rig.select_set(True); bpy.ops.object.parent_set(type='ARMATURE_AUTO')
names = [g.name for g in body.vertex_groups]; W = np.zeros((len(v), len(names)))
for i, x in enumerate(body.data.vertices):
    for g in x.groups: W[i, g.group] = g.weight
print('무게 없는 점', int((W.sum(1) < .01).sum()), '/', len(v))
# 팔과 몸통, 두 다리는 서로 당기지 않게 한다.
for j, n in enumerate(names):
    side = n[-2:] if n[-2] == '.' else ''
    if side: W[v[:, 0] * (1 if side == '.L' else -1) < -.02, j] = 0
    if n.startswith(('Thigh', 'Shin', 'Foot')): W[v[:, 2] > HEIGHT * .66, j] = 0
bad = np.where(W.sum(1) < .01)[0]
for i in bad:
    d = [np.linalg.norm(v[i] - (a + np.clip((v[i] - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1) * (b - a))) for a, b in (seg[n] for n in names)]; W[i, int(np.argmin(d))] = 1
W /= W.sum(1, keepdims=True)
for j, g in enumerate(body.vertex_groups):
    g.remove(range(len(v)))
    for i in np.where(W[:, j] > .01)[0]: g.add([int(i)], float(W[i, j]), 'REPLACE')
# 괴물이 된 사람에게는 두 팔만 보이도록 나눈다.
arm = W[:, [j for j, n in enumerate(names) if n.startswith(('Arm', 'Forearm', 'Hand'))]].sum(1)
bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); bpy.context.view_layer.objects.active = body
for f in body.data.polygons: f.use_smooth = True; f.select = bool(np.mean([arm[i] for i in f.vertices]) > .5)
nm = body.data.materials[0]; nm.name = 'Monster_Skin'
arms = body.copy(); arms.data = body.data.copy(); bpy.context.collection.objects.link(arms); arms.name = arms.data.name = 'Arms'; body.name = body.data.name = 'Body'
isArm = [f.select for f in body.data.polygons]
for o, keep in ((body, False), (arms, True)):
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[k] for k, a in enumerate(isArm) if a != keep], context='FACES'); bm.to_mesh(o.data); bm.free()
bpy.ops.export_scene.fbx(filepath=os.path.join(MODELS, 'Monster.fbx'), object_types={'ARMATURE', 'MESH'}, use_armature_deform_only=True, add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', path_mode='STRIP')
if 'PREVIEW' in os.environ:
    P = rig.pose.bones
    for n, e in (('Arm.L', (80, 0, 0)), ('Forearm.L', (50, 0, 0)), ('Thigh.R', (-60, 0, 0)), ('Shin.R', (70, 0, 0)), ('Chest', (20, 0, 0)), ('Arm.R', (0, 0, 60))): P[n].rotation_mode = 'XYZ'; P[n].rotation_euler = [math.radians(q) for q in e]
    S = bpy.context.scene; S.render.engine = 'BLENDER_WORKBENCH'; S.display.shading.show_cavity = True; S.render.resolution_x = 700; S.render.resolution_y = 800; c = bpy.data.objects.new('c', bpy.data.cameras.new('c')); S.collection.objects.link(c); S.camera = c; c.data.type = 'ORTHO'; c.data.ortho_scale = 2.6
    for n, d in (('f', (0, -1, 0)), ('s', (1, -.2, 0)), ('b', (.5, 1, 0))):
        d = Vector(d).normalized(); c.location = Vector((0, 0, 1)) + d * 5; c.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); S.render.filepath = os.environ['PREVIEW'] + n + '.png'; bpy.ops.render.render(write_still=True)
print('MONSTER OK')

"""멧돼지를 탄 플레이어의 동작을 만들어 BoarRace_Moves.fbx로 내보낸다. 뼈대만 들어 있다.
실행: blender -b Assets/_Base/BoardPlayer/Source~/BoardPlayer.blend --python 이_파일
앞은 -Y, 캐릭터의 왼쪽은 +X, 30fps. 원점이 안장이고 오른손에 채찍, 왼손에 고삐를 쥔다.
BOAR_PREVIEW에 폴더를 주면 미리보기를 찍는다.
"""
import bpy, math, os
from mathutils import Vector, Matrix, Quaternion

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(os.path.dirname(HERE), 'Moves')
os.makedirs(OUT, exist_ok=True)
sc = bpy.context.scene; sc.render.fps = 30
player, rig = bpy.data.objects['Player'], bpy.data.objects['Rig']
rig.data.pose_position = 'POSE'
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
PB = rig.pose.bones; REST = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}
BONES = [g.name for g in player.vertex_groups]
DOWN = Vector((0, 0, -1)); TAU = math.tau
step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(min(1, max(0, (x - a) / (b - a))))
E3 = lambda x=0, y=0, z=0: (Matrix.Rotation(math.radians(z), 3, 'Z') @ Matrix.Rotation(math.radians(y), 3, 'Y') @ Matrix.Rotation(math.radians(x), 3, 'X')).to_quaternion()
aim = lambda d: DOWN.rotation_difference(Vector(d).normalized())
mix = lambda a, b, k: tuple(Vector(a).lerp(Vector(b), k))
SIDES = ((1, 'L'), (-1, 'R'))
HIP = Vector((0, 0, .357)); LEG = .151


def track(*keys):
    def f(t):
        for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
            if t <= t1: return v0 + (v1 - v0) * step(t0, t1, t)
        return keys[-1][1]
    return f


def key(f, q, hips, neck=(0, 0, 0)):
    for n in BONES:
        r = REST[n]; PB[n].rotation_quaternion = r.inverted() @ q.get(n, Quaternion()) @ r; PB[n].keyframe_insert('rotation_quaternion', frame=f)
    PB['Hips'].location = REST['Hips'].inverted() @ Vector(hips); PB['Hips'].keyframe_insert('location', frame=f)
    PB['Head'].location = REST['Head'].inverted() @ Vector(neck); PB['Head'].keyframe_insert('location', frame=f)


def leg(hip, ankle, inv):
    """발목 목표로 허벅지와 정강이를 구한다. 무릎은 앞으로 굽는다."""
    d = inv @ (ankle - hip); r = max(.05, min(d.length, 2 * LEG - 1e-4)); d.normalize(); k = math.acos(max(-1, min(1, r / (2 * LEG))))
    side = Quaternion((1, 0, 0), -k) @ d; q1 = aim(side); return q1, q1.inverted() @ aim(d * r - side * LEG)


def body(f, hips=(0, 0, 0), hipr=(0, 0, 0), chest=(0, 0, 0), head=(0, 0, 0), feet=None, arms=None, neck=(0, 0, 0)):
    """head는 몸이 아무리 숙여도 정해진 방향을 본다. feet는 (발목 위치, 발 각도), arms는 (위팔 방향, 아래팔 방향)을 가슴 기준으로 준다."""
    HQ, CQ = E3(*hipr), E3(*chest); W = HQ @ CQ; q = {'Hips': HQ, 'Chest': CQ, 'Head': W.inverted() @ E3(*head)}; hp = HIP + Vector(hips)
    for s, t in SIDES:
        pos, pitch = feet[t]; q1, q2 = leg(hp + HQ @ Vector((.08 * s, 0, 0)), Vector(pos), HQ.inverted())
        q['Thigh.' + t], q['Shin.' + t], q['Foot.' + t] = q1, q2, (HQ @ q1 @ q2).inverted() @ E3(pitch)
        up, fo = arms[t]; a = aim(up); q['Arm.' + t] = a; q['Forearm.' + t] = a.inverted() @ aim(fo)
    key(f, q, hips, neck)


SEAT = -.255      # 엉덩이를 안장 높이로 내린다
FEET = {T: ((.335 * s, -.07, -.045), 8) for s, T in SIDES}
REIN = ((.22, -.62, -.62), (-.42, -1, .02))


def ride(f, up=0, lean=0, yaw=0, chest=(0, 0, 0), head=(0, 0, 0), right=((-.6, .15, -.6), (-.35, -.5, .8)), left=REIN, feet=None, side=0):
    body(f, (side, .02, SEAT + up), (lean, 0, yaw), chest, head, feet or FEET, {'L': left, 'R': right})


def ride_idle(f, t):
    """출발을 기다리며 채찍을 까딱거린다"""
    w = TAU * t; ride(f, .006 * math.sin(w), 4, 0, (4, 0, 3 * math.sin(w)), (-2, 0, 10 * math.sin(w)), ((-.75, -.1, -.5 + .05 * math.sin(w)), (-.45, -.5, .9 + .1 * math.sin(2 * w))))


def ride_run(f, t):
    """앞으로 바짝 숙이고 엉덩이를 들썩이며 채찍 든 팔을 머리 위에서 돌린다"""
    w = TAU * t; b = abs(math.sin(w)); a = w
    ride(f, .015 + .065 * b, 24 + 5 * math.sin(2 * w), 0, (8 - 7 * b, 0, 5 * math.sin(w)), (2 + 6 * b, 0, 0), ((-.75, .1 + .15 * math.sin(a), .35 + .15 * b), (-.25 + .45 * math.cos(a), .45 * math.sin(a), 1)))


def ride_whip(f, t):
    """뒤로 크게 젖혔다가 온몸으로 내리친다"""
    back = track((0, 0), (.10, 1), (.30, 0), (9, 0))(t); hit = track((0, 0), (.12, 0), (.34, 1), (.62, 1), (1, 0))(t)
    up = mix((-.75, .1, .45), (-.35, .75, 1), back); up = mix(up, (-.18, -1, .05), hit); fo = mix((-.1, .2, 1), (-.1, 1, .5), back); fo = mix(fo, (.05, -1, -.25), hit)
    ride(f, .09 * back + .03 * hit, 10 - 22 * back + 24 * hit, 0, (6 - 14 * back + 14 * hit, 0, -24 * back + 26 * hit), (-4, 0, 6 * back), (up, fo))


def ride_hit(f, t):
    """맞아서 몸이 뒤로 꺾이고 두 팔을 허우적거리며 매달린다"""
    k = track((0, 0), (.08, 1), (.70, .8), (1, 0))(t); w = TAU * t * 3
    arms = {T: (mix(REIN[0], (.95 * s, .3 * math.sin(w + s), .75 + .4 * math.cos(w)), k), mix(REIN[1], (.4 * s, .5 * math.cos(w + s), 1), k)) for s, T in SIDES}
    feet = {T: ((.335 * s, -.07 - .10 * k, -.045 + .13 * k), 8 - 30 * k) for s, T in SIDES}
    ride(f, .10 * k, 6 - 34 * k, 14 * math.sin(w) * k, (-10 * k, 14 * math.sin(w) * k, 0), (12 * k, 18 * math.sin(w - .6) * k, 0), arms['R'], arms['L'], feet)


def ride_air(f, t):
    """골짜기 위: 안장에서 붕 떠서 채찍을 치켜들고 환호한다"""
    w = TAU * t; b = math.sin(w)
    feet = {T: ((.34 * s, .02 + .02 * b, .05), 30) for s, T in SIDES}
    ride(f, .17 + .012 * b, 6, 0, (-10, 0, 0), (-14, 0, 6 * b), ((-.45, -.1, 1), (-.1 + .4 * b, -.1 + .3 * math.cos(w), 1)), ((.75, -.15, .85), (.2, -.2, 1)), feet)


def action(name, n, fn):
    a = bpy.data.actions.new(name); a.use_fake_user = True; rig.animation_data_create(); rig.animation_data.action = a
    for b in PB: b.rotation_mode = 'QUATERNION'
    for i in range(n + 1): fn(i + 1, i / n)
    return a


CLIPS = [action(*c) for c in (('RideIdle', 40, ride_idle), ('RideRun', 14, ride_run), ('RideWhip', 13, ride_whip), ('RideHit', 25, ride_hit), ('RideAir', 18, ride_air))]
bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'BoarRace_Moves.fbx'), use_selection=True, object_types={'ARMATURE'}, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False,
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0)

prev = os.environ.get('BOAR_PREVIEW')
if prev:
    import numpy as np
    for l in [o for o in bpy.data.objects if o.type in ('LIGHT', 'CAMERA')]: bpy.data.objects.remove(l)
    for rot, p in (((50, 0, -30), 3.0), ((60, 0, 70), 1.0)):
        l = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); l.data.energy = p; l.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(l)
    sc.world = sc.world or bpy.data.worlds.new('World'); sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.35, .5, .7, 1); bg.inputs[1].default_value = .7
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.55
    sc.view_settings.view_transform = 'Standard'; R = 230; sc.render.resolution_x = sc.render.resolution_y = R
    for part, clips in (('a', CLIPS),):
        rows = []
        for a in clips:
            row = []; n = int(a.frame_range[1]) - 1
            for i in range(6):
                rig.animation_data.action = a; sc.frame_set(1 + round(n * i / (6 if a.name in ('RideIdle', 'RideRun', 'RideAir') else 5))); yaw = 118 if i < 5 else 200
                Q = Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(80), 4, 'X'); cam.matrix_world = Matrix.Translation(Vector((0, 0, .35)) + Q.to_3x3() @ Vector((0, 0, 3))) @ Q
                p = os.path.join(prev, 'tmp.png'); sc.render.filepath = p; bpy.ops.render.render(write_still=True); im = bpy.data.images.load(p, check_existing=False); row.append(np.array(im.pixels[:]).reshape(R, R, 4)); bpy.data.images.remove(im)
            rows.append(np.concatenate(row, 1))
        A = np.concatenate(rows[::-1], 0); o = bpy.data.images.new('sheet', A.shape[1], A.shape[0]); o.pixels = A.ravel().tolist(); o.filepath_raw = os.path.join(prev, 'moves_%s.png' % part); o.file_format = 'PNG'; o.save()

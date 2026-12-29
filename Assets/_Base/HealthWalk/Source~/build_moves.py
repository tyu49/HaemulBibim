"""건강걷기의 동작을 만들어 HealthWalk_Moves.fbx로 내보낸다. 뼈대만 들어 있고 선생님과 플레이어가 함께 쓴다.

실행: blender -b Assets/_Base/BoardPlayer/Source~/BoardPlayer.blend --python 이_파일
앞은 -Y, 캐릭터의 왼쪽은 +X, 30fps, 제자리 동작이다. 앞으로 가는 거리와 점프 높이는 코드가 정한다.
WALK_PREVIEW에 폴더를 주면 미리보기를 찍는다.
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


def stride(u, s, front, back, lift, wide=.075, kick=.0, duty=.36):
    """한 발의 궤적. u=0에 앞에서 딛고 duty까지 뒤로 민 다음, 뒤로 차올렸다가 무릎을 들어 앞으로 가져온다."""
    u %= 1
    if u < duty: k = u / duty; return (wide * s, -front + (front + back) * k, .055 + .03 * step(.7, 1, k)), 35 * step(.55, 1, k)
    k = (u - duty) / (1 - duty); y = back - (front + back) * step(.12, .95, k) + kick * math.sin(math.pi * min(1, k * 2.2)) * (1 if k < .4545 else 0)
    return (wide * s, y, .055 + .03 * (1 - k) + lift * math.sin(math.pi * k) ** .8), 35 + 45 * math.sin(math.pi * min(1, k * 1.6)) * (1 if k < .625 else 0) - 60 * step(.45, 1, k) + 25 * step(.9, 1, k)


def pump(s, t, swing, elbow_up, fore, out=.28):
    """팔꿈치를 굽혀 흔드는 팔. 반대쪽 다리와 함께 나간다."""
    k = math.sin(TAU * (t + (.25 if s > 0 else .75))) * -1
    return ((out * s, -swing * k + .12, -1 + elbow_up * abs(k)), (-.25 * s * max(0, k) + .05 * s, -1, fore + .55 * k))


def run_health(f, t):
    """건강을 챙기는 조깅: 가슴을 활짝 펴고 무릎을 배꼽까지, 팔은 90도로 크게. 고개를 끄덕이며 뿌듯해한다"""
    w = TAU * t; feet = {T: stride(t + (0 if s > 0 else .5), s, .13, .10, .17, .085, duty=.44) for s, T in SIDES}
    body(f, (.022 * math.sin(w), .02, .022 * math.sin(2 * w + .6) + .004), (-7, 7 * math.sin(w), 10 * math.cos(w)), (-9, -8 * math.sin(w), -20 * math.cos(w)), (-9 + 6 * math.sin(2 * w), 7 * math.sin(w), 0), feet,
         {T: pump(s, t, 1.25, .55, .75, .42) for s, T in SIDES})


def run_marathon(f, t):
    """마라톤: 몸을 살짝 기울이고 보폭을 길게, 뒤꿈치가 엉덩이에 닿게 찬다. 팔은 옆구리에 붙이고 턱은 살짝 든다"""
    w = TAU * t; feet = {T: stride(t + (0 if s > 0 else .5), s, .205, .19, .115, .055, .06, .30) for s, T in SIDES}
    body(f, (0, -.01, .030 * math.sin(2 * w + .9)), (13, 2 * math.sin(w), 9 * math.cos(w)), (0, 0, -17 * math.cos(w)), (-5 + 2 * math.sin(2 * w), 4, 0), feet,
         {T: pump(s, t, .72, .15, .35, .16) for s, T in SIDES})


def run_naruto(f, t):
    """나루토: 상체를 확 숙이고 두 팔을 뒤로 쭉 뻗은 채 다리만 잔상처럼 돈다"""
    w = TAU * t; feet = {T: stride(t + (0 if s > 0 else .5), s, .19, .17, .085, .055, duty=.34) for s, T in SIDES}
    arms = {T: ((.36 * s, .72, -.70 + .06 * math.sin(2 * w + s)), (.10 * s, .76, -.64 + .09 * math.sin(2 * w + s))) for s, T in SIDES}
    body(f, (0, .055, -.030 + .010 * math.sin(2 * w)), (36, 0, 4 * math.cos(w)), (20, 0, -4 * math.cos(w)), (6, 2 * math.sin(w), 0), feet, arms, (0, -.03, .02))


def run_titan(f, t):
    """기행종: 고개는 꺾여 덜렁거리고 몸통은 좌우로 크게 흔들린다. 두 팔이 힘없이 제멋대로 휘날리고 다리는 바깥으로 벌어진다"""
    w = TAU * t
    feet = {'L': stride(t, 1, .20, .15, .20, .12, .04, .36), 'R': stride(t + .54, -1, .15, .20, .13, .155, .02, .40)}
    arms = {'L': ((.95, -.35 + .75 * math.sin(w + .5), .55 + .55 * math.cos(w)), (.35 + .3 * math.sin(w), -.25 + .8 * math.sin(w - .7), 1.0 * math.cos(w - .8) + .15)),
            'R': ((-.95, .15 + .8 * math.sin(w + 2.6), -.05 + .7 * math.sin(w * 2 + .8)), (-.55, -.45 + .7 * math.cos(w + 1.2), .3 + .9 * math.sin(2 * w - .4)))}
    body(f, (.055 * math.sin(w), .0, .040 * math.sin(2 * w + .8)), (11, 15 * math.sin(w), 16 * math.cos(w)), (9 + 5 * math.sin(2 * w), 13 * math.sin(w - .6), -30 * math.cos(w - .3)),
         (-12 + 11 * math.sin(2 * w - .9), 27 + 17 * math.sin(w - 1.1), 16 * math.sin(w + .8)), feet, arms)


# ---------- 네발 기기: 칼퇴근 대작전 부장님의 동작(build_boss.py)을 더 빠르고 넓게 뛰도록 고쳤다 ----------
def limb(root, tip, pole, l):
    d = tip - root; r = max(.04, min(d.length, 2 * l - 1e-4)); d.normalize(); pole = Vector(pole); side = (pole - d * pole.dot(d)).normalized()
    c = r / (2 * l); m = (d * c + side * math.sqrt(1 - c * c)) * l; return m.normalized(), (d * r - m).normalized()


HAND0, FOOT0 = Vector((.285, -.235, .108)), Vector((.265, .235, .055))


def crawl(f, y=.19, z=.175, x=0, pitch=74, yaw=0, roll=0, bend=0, face=(0, 0, 0), hands=None, feet=None):
    hands, feet = hands or {}, feet or {}; HQ = E3(pitch, roll, yaw); CQ = E3(0, bend, 0); W = HQ @ CQ; hp = Vector((x, y, z)); q = {'Hips': HQ, 'Chest': CQ, 'Head': W.inverted() @ E3(*face)}
    for s, t in SIDES:
        for up, lo, end, base, own, l, tgt, pole, flat in (
                ('Arm.', 'Forearm.', 'Hand.', W, Vector((.14 * s, 0, .266)), .165, hands.get(t, HAND0), (.9 * s, .35, 1.0), E3(0, 0, 20 * s)),
                ('Thigh.', 'Shin.', 'Foot.', HQ, Vector((.08 * s, 0, 0)), .151, feet.get(t, FOOT0), (.9 * s, -.35, 1.1), E3(0, 0, 38 * s))):
            p = Vector((tgt[0] * s, tgt[1], tgt[2])); d1, d2 = limb(hp + base @ own, p, pole, l)
            w1 = (base @ DOWN).rotation_difference(d1) @ base; w2 = (w1 @ DOWN).rotation_difference(d2) @ w1
            q[up + t], q[lo + t], q[end + t] = base.inverted() @ w1, w1.inverted() @ w2, w2.inverted() @ flat
    key(f, q, hp - HIP, W.inverted() @ Vector((0, -.085, .035)))


def scuttle(f, t):
    hands, feet = {}, {}
    for s, T_, ho, fo in ((1, 'L', 0, .5), (-1, 'R', .5, 0)):
        for out, base, off, lift in ((hands, HAND0, ho, .12), (feet, FOOT0, fo, .09)):
            u = (t + off + .06) % 1; sw, duty = .150, .40
            if u < duty: dy, up = -sw + 2 * sw * u / duty, 0
            else: k = (u - duty) / (1 - duty); dy, up = sw - 2 * sw * step(0, 1, k), lift * math.sin(math.pi * k)
            out[T_] = base + Vector((.05 * up / lift, dy, up))
    w = TAU * t
    crawl(f, x=.02 * math.sin(w), z=.185 + .026 * math.cos(2 * w), yaw=16 * math.cos(w), roll=8 * math.sin(w), bend=-25 * math.cos(w), face=(-8 + 5 * math.cos(2 * w), 12 * math.sin(w), 6 * math.cos(w)), hands=hands, feet=feet)


def pounce(f, t):
    """몸을 활짝 펴고 날아 덮친 뒤 깔고 앉아 두 손으로 번갈아 토닥인다"""
    s = t * 42 / 30; air = track((0, 0), (.02, 0), (.13, 1), (.28, 0), (9, 0))(s); on = track((0, 0), (.18, 0), (.28, 1), (9, 1))(s); beat = max(0, (s - .4) / .2)
    hands, feet = {}, {}
    for i, (k, T_) in enumerate(SIDES):
        swing = math.sin(math.pi * (beat % 1)) if beat > 0 and int(beat) % 2 == i else 0
        hands[T_] = (HAND0 + Vector((.10, -.10, .74)) * air).lerp(Vector((.20, -.20, .17 + .42 * swing)), on); feet[T_] = FOOT0 + Vector((.06 * air + .04 * on, .16 * air, .5 * air))
    crawl(f, z=.172 + .40 * air + .15 * on + abs(math.sin(math.pi * beat)) * .035 * on, pitch=74 - 26 * air, bend=10 * math.sin(math.pi * beat) * on, face=(-8 + 16 * on, 14 * math.sin(math.pi * beat) * on, 0), hands=hands, feet=feet)


def tired(f, t):
    """무릎을 짚고 헉헉댄다"""
    w = TAU * t; b = math.sin(w * 2)
    arms = {T: ((.45 * s, -.78 - .03 * b, -.62), (-.30 * s, .10, -1)) for s, T in SIDES}
    body(f, (0, .05, -.055 + .010 * b), (30 + 4 * b, 0, 0), (22 + 5 * b, 0, 0), (34 - 12 * b, 5 * math.sin(w), 0), {T: ((.12 * s, 0, .055), 0) for s, T in SIDES}, arms, (0, -.03, 0))


# ---------- 플레이어 ----------
def player_run(f, t):
    """전력 질주"""
    w = TAU * t; feet = {T: stride(t + (0 if s > 0 else .5), s, .18, .17, .15, .06, .04, .32) for s, T in SIDES}
    body(f, (0, 0, .028 * math.sin(2 * w + .9)), (17, 3 * math.sin(w), 9 * math.cos(w)), (3, 0, -20 * math.cos(w)), (3 + 3 * math.sin(2 * w), 3 * math.sin(w), 0), feet, {T: pump(s, t, 1.15, .40, .55, .22) for s, T in SIDES})


def player_panic(f, t):
    """바로 뒤까지 왔을 때: 두 팔을 번쩍 들고 휘저으며 도망간다"""
    w = TAU * t; feet = {T: stride(t + (0 if s > 0 else .5), s, .19, .17, .17, .07, .05, .32) for s, T in SIDES}
    arms = {T: ((.50 * s + .30 * math.sin(2 * w + s), -.15 + .3 * math.sin(2 * w + 1.5 * s), 1), (.15 * s + .55 * math.sin(2 * w + s - .6), -.1 + .4 * math.cos(2 * w + s), 1)) for s, T in SIDES}
    body(f, (0, 0, .034 * math.sin(2 * w + .9)), (-4, 4 * math.sin(w), 9 * math.cos(w)), (-6, 0, -12 * math.cos(w)), (-10, 8 * math.sin(w), 12 * math.sin(w)), feet, arms)


def player_jump(f, t):
    """허들을 넘듯 한 다리는 앞으로, 한 다리는 뒤로 접는다"""
    k = track((0, 0), (.22, 1), (.72, 1), (1, 0))(t); land = track((0, 0), (.8, 0), (1, 1))(t)
    feet = {'L': (mix((.07, -.13, .06), (.07, -.27, .30), k), -25 * k), 'R': (mix((-.07, .13, .08), (-.10, .20, .27), k), 60 * k)}
    arms = {'L': (mix((.3, .5, -.8), (.95, .25, .45), k), mix((.1, -1, .4), (.7, -.2, .8), k)), 'R': (mix((-.3, -.5, -.8), (-.6, -.8, .45), k), mix((-.1, -1, .4), (-.2, -.8, .7), k))}
    body(f, (0, 0, .02 * k - .03 * land), (15 + 9 * k, 0, 0), (6 * k, 0, 8 * k), (-2, 0, 0), feet, arms)


def player_slide(f, t):
    """다리를 앞으로 던지고 뒤로 누워 미끄러진다"""
    k = track((0, 0), (.16, 1), (.80, 1), (1, 0))(t); j = math.sin(t * TAU * 5) * k
    feet = {'L': (mix((.07, -.10, .06), (.085, -.30, .075), k), -35 * k), 'R': (mix((-.07, .10, .06), (-.09, -.20, .13), k), -20 * k)}
    arms = {'L': (mix((.3, .5, -.8), (.85, .55, .15 + .1 * j), k), mix((.1, -1, .4), (.5, .5, .6), k)), 'R': (mix((-.3, -.5, -.8), (-.75, -.4, .65 + .1 * j), k), mix((-.1, -1, .4), (-.4, -.5, .8), k))}
    body(f, (0, .06 * k, -.235 * k), (15 - 66 * k, 0, 6 * k), (10 * k, 0, 0), (-4 - 8 * k, 4 * j, 0), feet, arms)


def player_stumble(f, t):
    """발이 걸려 앞으로 고꾸라질 듯 두 팔을 돌리며 버틴다"""
    k = track((0, 0), (.14, 1), (.55, .8), (1, 0))(t); w = TAU * t * 3
    feet = {T: stride(t * 2 + (.1 if s > 0 else .6), s, .20, .13, .10, .09, duty=.42) for s, T in SIDES}
    arms = {T: (mix((.3 * s, 0, -1), (.75 * s, math.cos(w + s), math.sin(w + s)), k), mix((.1 * s, -1, .4), (.55 * s, math.cos(w + s - .5), math.sin(w + s - .5)), k)) for s, T in SIDES}
    body(f, (.03 * math.sin(w) * k, -.05 * k, -.045 * k), (17 + 26 * k, 9 * math.sin(w) * k, 0), (14 * k, 0, 14 * math.sin(w) * k), (22 * k, 14 * math.sin(w) * k, 0), feet, arms)


def player_down(f, t):
    """덮쳐져 대자로 뻗는다. 원점이 누운 몸의 가운데다"""
    s = t * 24 / 30; k = track((0, 0), (.26, 1), (9, 1))(s); hop = track((0, 0), (.26, 0), (.36, 1), (.48, 0), (.55, .25), (.63, 0), (9, 0))(s)
    q = {'Hips': E3(-90 * k + 10 * hop), 'Chest': E3(-7 * hop), 'Head': E3(8 * (1 - k) + 10 * hop, 0, 24 * step(.45, .8, s))}
    for d, T_ in SIDES:
        a = aim(mix((.9 * d, .05, -.3), (1.0 * d, .06, .42 if d > 0 else -.12), k)); q['Arm.' + T_] = a; q['Forearm.' + T_] = a.inverted() @ aim(mix((.8 * d, -.05, .4), (.8 * d, .08, .75 if d > 0 else -.6), k))
        g = aim(mix((.15 * d, 0, -1), (.42 * d, -.05 - .5 * hop, -1), k)); q['Thigh.' + T_] = g; q['Shin.' + T_] = g.inverted() @ aim(mix((.12 * d, .1, -1), ((.30 if d > 0 else .75) * d, .02, -1), k))
    key(f, q, (0, -.20 * k, (.190 + .09 * hop) * k + .357 * (1 - k) - .357))


def player_warm(f, t):
    """출발선의 준비운동: 옆구리 늘이기"""
    w = TAU * t; b = math.sin(w); k = abs(b)
    arms = {'L': (mix((.75, 0, -.8), (.35, -.05, 1), max(0, -b)), mix((-.8, -.1, -.3), (-.55, -.05, 1), max(0, -b))), 'R': (mix((-.75, 0, -.8), (-.35, -.05, 1), max(0, b)), mix((.8, -.1, -.3), (.55, -.05, 1), max(0, b)))}
    body(f, (-.03 * b, 0, -.012 * k), (0, 6 * b, 0), (0, 22 * b, 0), (0, 20 * b, 0), {T: ((.13 * s, 0, .055), 0) for s, T in SIDES}, arms)


def player_shock(f, t):
    """뒤를 보고 펄쩍 뛴다"""
    s = t * 24 / 30; up = track((0, 0), (.06, -.4), (.20, 1), (.34, 0), (9, 0))(s); on = track((0, 0), (.08, 0), (.18, 1), (9, 1))(s); j = math.sin(s * TAU * 9) * on
    arms = {T: (mix((.3 * d, .05, -1), (.95 * d, -.1, .55 + .06 * j), on), mix((.1 * d, -.2, -1), (.35 * d, -.1, 1), on)) for d, T in SIDES}
    body(f, (.006 * j, .02 * on, .13 * max(0, up) - .03 * max(0, -up) * 2), (-10 * on, 0, 0), (-9 * on, 0, 0), (-8 * on, 3 * j, 0), {T: (((.10 + .05 * on) * d, 0, .055 + .15 * max(0, up)), 20 * max(0, up)) for d, T in SIDES}, arms)


def action(name, n, fn):
    a = bpy.data.actions.new(name); a.use_fake_user = True; rig.animation_data_create(); rig.animation_data.action = a
    for b in PB: b.rotation_mode = 'QUATERNION'
    for i in range(n + 1): fn(i + 1, i / n)
    return a


CLIPS = [action(*c) for c in (('RunHealth', 20, run_health), ('RunMarathon', 20, run_marathon), ('RunNaruto', 14, run_naruto), ('RunTitan', 26, run_titan), ('CrawlFast', 12, scuttle), ('Tackle', 42, pounce), ('Tired', 60, tired),
                              ('PlayerRun', 16, player_run), ('PlayerPanic', 16, player_panic), ('PlayerJump', 20, player_jump), ('PlayerSlide', 20, player_slide), ('PlayerStumble', 21, player_stumble), ('PlayerDown', 24, player_down),
                              ('PlayerWarm', 60, player_warm), ('PlayerShock', 24, player_shock))]
for a in CLIPS:
    rig.animation_data.action = a; lo = []
    for f in range(1, int(a.frame_range[1]) + 1, 2):
        sc.frame_set(f); e = player.evaluated_get(bpy.context.evaluated_depsgraph_get()); lo.append(min(v.co.z for v in e.data.vertices))
    print('CLIP', a.name, '가장 낮은 점 %.3f ~ %.3f' % (min(lo), max(lo)))

bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'HealthWalk_Moves.fbx'), use_selection=True, object_types={'ARMATURE'}, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False,
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0)

prev = os.environ.get('WALK_PREVIEW')
if prev:
    import numpy as np
    for l in [o for o in bpy.data.objects if o.type in ('LIGHT', 'CAMERA')]: bpy.data.objects.remove(l)
    for rot, p in (((50, 0, -30), 3.0), ((60, 0, 70), 1.0)):
        l = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); l.data.energy = p; l.rotation_euler = [math.radians(v) for v in rot]; sc.collection.objects.link(l)
    sc.world = sc.world or bpy.data.worlds.new('World'); sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.35, .5, .7, 1); bg.inputs[1].default_value = .7
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.55
    sc.view_settings.view_transform = 'Standard'; R = 230; sc.render.resolution_x = sc.render.resolution_y = R
    for part, clips in (('a', CLIPS[:7]), ('b', CLIPS[7:])):
        rows = []
        for a in clips:
            row = []; n = int(a.frame_range[1]) - 1
            for i in range(6):
                rig.animation_data.action = a; sc.frame_set(1 + round(n * i / (6 if a.name.startswith(('Run', 'Crawl', 'PlayerRun', 'PlayerP', 'PlayerW', 'Tired')) else 5))); yaw = 62 if i < 5 else 10
                Q = Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(80), 4, 'X'); cam.matrix_world = Matrix.Translation(Vector((0, 0, .55)) + Q.to_3x3() @ Vector((0, 0, 3))) @ Q
                p = os.path.join(prev, 'tmp.png'); sc.render.filepath = p; bpy.ops.render.render(write_still=True); im = bpy.data.images.load(p, check_existing=False); row.append(np.array(im.pixels[:]).reshape(R, R, 4)); bpy.data.images.remove(im)
            rows.append(np.concatenate(row, 1))
        A = np.concatenate(rows[::-1], 0); o = bpy.data.images.new('sheet', A.shape[1], A.shape[0]); o.pixels = A.ravel().tolist(); o.filepath_raw = os.path.join(prev, 'moves_%s.png' % part); o.file_format = 'PNG'; o.save()

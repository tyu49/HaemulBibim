"""영웅과 단소살인마의 동작을 만들어 Boss_Moves.fbx로 내보낸다. 뼈대만 들어 있고, 두 쪽 모두 BoardPlayer의 뼈대를 쓴다.
실행: blender -b Assets/_Base/BoardPlayer/Source~/BoardPlayer.blend --python 이_파일
앞은 -Y, 캐릭터의 왼쪽은 +X. 1프레임이 규칙의 1틱(1/50초)이라 길이와 때리는 순간은 BossMoves.cs, HeroRules.cs와 맞춘다.
BOSS_PREVIEW에 폴더를 주면 미리보기를 찍는다. BOSS_ONLY로 볼 동작만 고를 수 있다.
"""
import bpy, math, os
from mathutils import Vector, Matrix, Quaternion

HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(os.path.dirname(HERE), 'Moves'); os.makedirs(OUT, exist_ok=True)
sc = bpy.context.scene; sc.render.fps = 50
player, rig = bpy.data.objects['Player'], bpy.data.objects['Rig']; rig.data.pose_position = 'POSE'
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
PB = rig.pose.bones; REST = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}; BONES = [g.name for g in player.vertex_groups]
DOWN, AHEAD, TAU = Vector((0, 0, -1)), Vector((0, -1, 0)), math.tau
E3 = lambda x=0, y=0, z=0: (Matrix.Rotation(math.radians(z), 3, 'Z') @ Matrix.Rotation(math.radians(y), 3, 'Y') @ Matrix.Rotation(math.radians(x), 3, 'X')).to_quaternion()
aim = lambda d, a=DOWN: a.rotation_difference(Vector(d).normalized())
HIP, LEG = Vector((0, 0, .357)), .151


def leg(hip, ankle, inv):
    d = inv @ (ankle - hip); r = max(.05, min(d.length, 2 * LEG - 1e-4)); d.normalize(); k = math.acos(max(-1, min(1, r / (2 * LEG))))
    side = Quaternion((1, 0, 0), -k) @ d; q1 = aim(side); return q1, q1.inverted() @ aim(d * r - side * LEG)


# 한 자세의 값. hip 위치, hr 골반 회전, ch 가슴 회전, hd 머리가 보는 방향(몸과 무관), fl fr 발목, pl pr 발 각도,
# ru rf lu lf 오른쪽과 왼쪽의 위팔 아래팔 방향(가슴 기준), w 무기 방향(가슴 기준), tuck 1이면 발목을 골반 기준으로, lv 1이면 팔과 무기를 몸이 숙인 것과 무관하게 둔다
HERO = dict(hip=(0, 0, -.035), hr=(4, 0, 14), ch=(4, 0, 4), hd=(0, 0, 0), fl=(.11, -.10, .055), fr=(-.12, .11, .055), pl=0, pr=0, ru=(-.55, .05, -.8), rf=(-.15, -.9, -.25), lu=(.6, -.1, -.8), lf=(-.1, -.95, .1), w=(.25, -.7, .75), tuck=0, lv=0)
BOSS = dict(hip=(0, 0, -.03), hr=(6, 0, 18), ch=(6, 0, 2), hd=(4, 0, 0), fl=(.13, -.13, .055), fr=(-.14, .13, .055), pl=0, pr=0, ru=(-.75, .25, -.5), rf=(-.45, -.55, -.35), lu=(.75, .1, -.6), lf=(.1, -.8, .3), w=(-.35, -.6, -.6), tuck=0, lv=0)


def lerp(a, b, k): return tuple(x + (y - x) * k for x, y in zip(a, b)) if isinstance(a, tuple) else a + (b - a) * k


EASE = {'s': lambda t: t * t * (3 - 2 * t), 'i': lambda t: t ** 2.4, 'o': lambda t: 1 - (1 - t) ** 3, 'l': lambda t: t}


def apply(f, p):
    HQ, CQ = E3(*p['hr']), E3(*p['ch']); W = HQ @ CQ; hp = HIP + Vector(p['hip'])
    q = {'Hips': HQ, 'Chest': CQ, 'Head': W.inverted() @ (W.slerp(E3(*p['hd']), 1 - p['tuck'] * .9))}
    for s, t, foot, pitch in ((1, 'L', p['fl'], p['pl']), (-1, 'R', p['fr'], p['pr'])):
        k = p['tuck']; ankle = Vector(foot).lerp(hp + HQ @ (Vector(foot) - HIP), k); q1, q2 = leg(hp + HQ @ Vector((.08 * s, 0, 0)), ankle, HQ.inverted())
        q['Thigh.' + t], q['Shin.' + t], q['Foot.' + t] = q1, q2, (HQ @ q1 @ q2).inverted() @ (E3(pitch).slerp(HQ @ E3(pitch), k))
    V = Quaternion().slerp(W.inverted(), p['lv'])
    for t, up, fo in (('L', V @ Vector(p['lu']), V @ Vector(p['lf'])), ('R', V @ Vector(p['ru']), V @ Vector(p['rf']))): a = aim(up); q['Arm.' + t] = a; q['Forearm.' + t] = a.inverted() @ aim(fo)
    q['Hand.R'] = aim(V @ Vector(p['rf'])).inverted() @ aim(V @ Vector(p['w']), AHEAD)
    for n in BONES:
        r = REST[n]; PB[n].rotation_quaternion = r.inverted() @ q.get(n, Quaternion()) @ r; PB[n].keyframe_insert('rotation_quaternion', frame=f)
    PB['Hips'].location = REST['Hips'].inverted() @ Vector(p['hip']); PB['Hips'].keyframe_insert('location', frame=f)


CLIPS, ONLY = [], os.environ.get('BOSS_ONLY', '').split(',') if os.environ.get('BOSS_ONLY') else None


def clip(name, n, fn):
    if ONLY and name not in ONLY: return
    a = bpy.data.actions.new(name); a.use_fake_user = True; rig.animation_data_create(); rig.animation_data.action = a
    for b in PB: b.rotation_mode = 'QUATERNION'
    for i in range(n + 1): apply(i, fn(i))
    CLIPS.append(a)


def keys(name, base, *rows, shake=None):
    """rows: (틱, 달라지는 값, 이전 자세에서 오는 빠르기). 빠진 값은 바로 앞 자세를 이어받고 '='이면 기본자세로 돌아간다"""
    poses = [(0, dict(base), 's')]
    for t, change, ease in rows: poses.append((t, dict(base) if change == '=' else {**poses[-1][1], **change}, ease)) if t else poses.__setitem__(0, (0, {**base, **change}, 's'))

    def at(i):
        for (t0, a, _), (t1, b, e) in zip(poses, poses[1:]):
            if i <= t1:
                k = EASE[e]((i - t0) / (t1 - t0)); p = {n: lerp(a[n], b[n], k) for n in a}; break
        else: p = dict(poses[-1][1])
        if shake and shake[0] <= i <= shake[1]: x, y, z = p['hip']; p['hip'] = (x + math.sin(i * 2.6) * shake[2], y, z); c = p['ch']; p['ch'] = (c[0], c[1] + math.sin(i * 2.3) * shake[2] * 220, c[2])
        return p
    clip(name, poses[-1][0], at)


def breathe(name, base, n, amp):
    def f(i):
        w = TAU * i / n; p = dict(base); x, y, z = p['hip']; p['hip'] = (x, y, z + amp * math.sin(w)); c = p['ch']; p['ch'] = (c[0] + 160 * amp * math.sin(w - .8), c[1], c[2]); u = p['w']; p['w'] = (u[0], u[1], u[2] + 6 * amp * math.sin(w - 1.2)); return p
    clip(name, n, f)


def stride(name, base, n, dx, dy, reach, lift, lean, bob, swing=0.0):
    """dx dy로 나아가는 걸음. 땅에 닿은 발은 반대로 밀린다"""
    def f(i):
        p = dict(base); w = i / n; feet = []
        for s, ph in ((1, 0), (-1, .5)):
            u = (w + ph) % 1
            if u < .5: k = 1 - 4 * u; h = 0
            else: v = (u - .5) * 2; k = -1 + 2 * (v * v * (3 - 2 * v)); h = math.sin(math.pi * v)
            feet.append(((.09 * s + dx * k * reach, dy * k * reach + (.02 if s < 0 else -.02), .055 + h * lift), -26 * h * (1 if dy < 0 else -.6) if dy else 0))
        (p['fl'], p['pl']), (p['fr'], p['pr']) = feet; a = math.sin(TAU * w); b = abs(math.sin(TAU * w + .5))
        x, y, z = p['hip']; p['hip'] = (x, y, z + bob * b); p['hr'] = (p['hr'][0] + lean * -dy, -lean * .7 * dx, p['hr'][2] * .4 + 7 * a); p['ch'] = (p['ch'][0], 0, p['ch'][2] - 12 * a)
        if swing: p['ru'] = (-.5, .75 * a * swing, -.75); p['rf'] = (-.1, -.6 + .5 * a * swing, -.45); p['lu'] = (.45, -.75 * a * swing, -.75); p['lf'] = (-.1, -.75 - .5 * a * swing, .15); p['w'] = (-.1, .55, .55)
        return p
    clip(name, n, f)


# ---------- 영웅 ----------
breathe('HeroIdle', HERO, 70, .010)
for n, x, y in (('F', 0, -1), ('B', 0, 1), ('L', 1, 0), ('R', -1, 0)): stride('HeroMove' + n, HERO, 30, x, y, .13 if y else .10, .075, 9, .035)
stride('HeroRun', HERO, 24, 0, -1, .19, .13, 20, .055, 1.0)


def roll(i):
    """앞으로 던지듯 몸을 말아 한 바퀴 구르고 바로 선다"""
    t = i / 32; k = EASE['s'](min(1, t / .80)); ball = math.sin(math.pi * min(1, t / .88)) ** .55; p = dict(HERO)
    p['hr'] = (4 + 360 * k, 0, 14 * (1 - ball)); p['ch'] = (4 + 48 * ball, 0, 4); p['hip'] = (0, 0, -.035 - .15 * ball + .06 * math.sin(math.pi * min(1, t / .25)) * (t < .25)); p['tuck'] = min(1, ball * 1.5)
    p['fl'] = lerp(HERO['fl'], (.08, -.16, .235), ball); p['fr'] = lerp(HERO['fr'], (-.08, -.13, .225), ball); p['lu'] = lerp(HERO['lu'], (.35, -.9, -.4), ball); p['lf'] = lerp(HERO['lf'], (-.5, -.7, -.5), ball); p['ru'] = lerp(HERO['ru'], (-.4, -.8, -.5), ball); p['rf'] = lerp(HERO['rf'], (.3, -.8, -.4), ball)
    return p


clip('HeroRoll', 32, roll)
# 오른쪽에서 왼쪽으로, 되돌려 치기, 두 손 내려치기
R_WIND = dict(hr=(4, 0, -34), ch=(0, 0, -34), hip=(-.02, .03, -.05), ru=(-.9, .55, .1), rf=(-.5, .75, .35), w=(-.35, .85, .45), lu=(.5, -.7, -.3), lf=(.1, -.9, .2))
R_HIT = dict(hr=(14, 0, 34), ch=(12, 0, 34), hip=(.02, -.10, -.07), ru=(-.05, -1, -.15), rf=(.55, -.85, -.1), w=(.9, -.55, -.05), lu=(.85, .35, -.4), lf=(.5, .4, -.6), fl=(.10, -.23, .055), fr=(-.12, .16, .075), pr=-22)
keys('HeroLight1', HERO, (8, R_WIND, 'o'), (13, R_HIT, 'i'), (18, dict(ru=(.35, -.9, -.2), rf=(.95, -.25, -.1), w=(.8, .5, .1), ch=(12, 0, 44)), 'o'), (34, '=', 's'))
keys('HeroLight2', {**HERO, **R_HIT, 'ru': (.35, -.9, -.2), 'rf': (.95, -.25, -.1), 'w': (.8, .5, .1)}, (7, dict(hr=(6, 0, 44), ch=(4, 0, 46), hip=(0, -.05, -.06), rf=(.95, .15, .1), w=(.5, .85, .25)), 'o'),
     (12, dict(hr=(12, 0, -26), ch=(10, 0, -36), hip=(-.02, -.12, -.07), ru=(-.75, -.75, -.05), rf=(-.85, -.5, 0), w=(-.95, -.35, .05), lu=(.7, .5, -.4), lf=(.6, .2, -.6), fr=(-.12, -.20, .055), fl=(.12, .13, .075), pl=-22, pr=0), 'i'), (18, dict(rf=(-.95, .2, 0), w=(-.6, .8, .1), ch=(10, 0, -46)), 'o'), (34, HERO, 's'))
UP2 = dict(hr=(-10, 0, 0), ch=(-16, 0, 0), hip=(0, .04, .02), ru=(-.35, -.15, 1), rf=(.25, .45, .85), w=(.05, .95, -.1), lu=(.35, -.15, 1), lf=(-.25, .45, .85), fl=(.09, -.08, .055), fr=(-.11, .12, .07), pr=-15, pl=0)
DOWN2 = dict(hr=(26, 0, 0), ch=(30, 0, 0), hip=(0, -.14, -.13), lv=1, ru=(-.2, -.85, -.45), rf=(.15, -.9, -.3), w=(0, -.97, -.2), lu=(.2, -.85, -.45), lf=(-.15, -.9, -.3), fl=(.10, -.26, .055), fr=(-.12, .14, .08), pr=-30, hd=(12, 0, 0))
keys('HeroLight3', HERO, (11, UP2, 'o'), (17, DOWN2, 'i'), (25, dict(hip=(0, -.13, -.15), ch=(34, 0, 0)), 'o'), (44, '=', 's'))
CH = dict(hr=(2, 0, -44), ch=(-4, 0, -40), hip=(-.03, .06, -.10), ru=(-.75, .75, .25), rf=(.1, .9, .5), w=(.35, .85, .35), lu=(-.1, .25, -.9), lf=(-.75, .75, .35), fl=(.13, -.17, .055), fr=(-.13, .15, .055), hd=(-2, 0, 0))
keys('HeroCharge', HERO, (12, CH, 'o'), (78, dict(hip=(-.03, .08, -.12), ch=(-6, 0, -48)), 's'), shake=(14, 78, .0045))
keys('HeroHeavy', {**HERO, **CH}, (8, {**R_HIT, 'hr': (18, 0, 40), 'ch': (18, 0, 46), 'hip': (.02, -.17, -.11), 'fl': (.11, -.30, .055), 'lu': (.1, -.9, -.4), 'lf': (.6, -.7, -.3)}, 'i'), (15, dict(ch=(16, 0, 62), rf=(.95, .1, .05), w=(.35, .95, .3)), 'o'), (38, HERO, 's'))
keys('HeroDrink', HERO, (14, dict(lu=(.35, -.75, -.1), lf=(-.45, -.35, .85), hr=(2, 0, 0), ch=(0, 0, -6)), 's'), (26, dict(ch=(-12, 0, -8), hd=(-24, 0, 0), lu=(.25, -.85, .25), lf=(-.5, -.1, .9)), 's'), (44, dict(ch=(-14, 0, -8)), 'l'), (62, '=', 's'))


def revive(i):
    w = TAU * i / 40; p = dict(HERO); b = max(0, math.sin(w)); p.update(hip=(0, 0, -.175 - .02 * b), hr=(24, 0, 0), ch=(24 + 9 * b, 0, 0), hd=(26, 0, 0), fl=(.13, -.15, .055), fr=(-.10, .17, .06), pr=-60, ru=(-.25, -.75, -.6 - .1 * b), rf=(.2, -.45, -.9), lu=(.25, -.75, -.6 - .1 * b), lf=(-.2, -.45, -.9), w=(-.9, .2, -.1)); return p


clip('HeroRevive', 40, revive)
keys('HeroStagger', HERO, (4, dict(hr=(-18, 6, -6), ch=(-22, 8, -10), hd=(-26, 0, 10), hip=(0, .06, -.05), ru=(-.9, -.1, .2), rf=(-.5, -.5, .6), lu=(.9, -.1, .3), lf=(.5, -.5, .7), fr=(-.12, .17, .055)), 'o'), (13, dict(hr=(12, -4, 0), ch=(14, 0, 0), hd=(14, 0, 0)), 's'), (26, '=', 's'))
LIE = dict(hip=(0, .12, -.265), hr=(-88, 0, 0), ch=(-4, 0, 0), hd=(-80, 0, 0), fl=(.13, -.17, .12), fr=(-.12, -.20, .10), pl=-70, pr=-70, ru=(-.95, .1, -.1), rf=(-.8, .3, .4), lu=(.95, .1, -.1), lf=(.8, .3, .4), w=(-.6, -.2, .5))
FLY = dict(hip=(0, .10, .16), hr=(-52, 0, 0), ch=(24, 0, 0), hd=(-30, 0, 0), fl=(.12, -.27, .36), fr=(-.11, -.24, .30), pl=-40, pr=-40, ru=(-.6, -.8, .3), rf=(-.3, -.8, .6), lu=(.6, -.8, .3), lf=(.3, -.8, .6))
keys('HeroKnocked', HERO, (7, FLY, 'o'), (17, LIE, 'i'), (21, dict(hip=(0, .12, -.23)), 'o'), (25, dict(hip=(0, .12, -.265)), 'i'), (36, dict(), 'l'), (50, dict(hip=(0, .02, -.18), hr=(30, 0, 10), ch=(28, 0, 0), hd=(6, 0, 0), fl=(.13, -.14, .055), fr=(-.12, .12, .06), pl=0, pr=-45, ru=(-.4, -.5, -.8), rf=(-.1, -.4, -.9), lu=(.5, -.4, -.7), lf=(.1, -.7, -.5)), 's'), (62, '=', 's'))
keys('HeroDowned', HERO, (12, dict(hr=(16, 0, 0), ch=(24, 0, 6), hd=(34, 0, 0), hip=(0, 0, -.20), fl=(.12, .02, .055), fr=(-.12, .10, .055), pl=-40, pr=-50, ru=(-.4, -.2, -.9), rf=(-.1, -.4, -.9), lu=(.4, -.2, -.9), lf=(.1, -.4, -.9)), 's'),
     (30, dict(hip=(0, -.10, -.275), hr=(86, 0, 0), ch=(4, 0, 8), hd=(80, 0, 40), fl=(.12, .20, .06), fr=(-.12, .17, .06), pl=-80, pr=-80, ru=(-.6, -.2, .8), rf=(-.3, -.3, .9), lu=(.8, -.2, .5), lf=(.4, -.3, .9), w=(-.2, -.3, .9)), 'i'), (34, dict(hip=(0, -.10, -.255)), 'o'), (40, dict(hip=(0, -.10, -.275)), 's'))


def held(i):
    w = TAU * i / 26; a = math.sin(w); p = dict(HERO); p.update(hip=(0, 0, .05), hr=(-8, 5 * a, 0), ch=(-10, 0, 8 * a), hd=(-22, 0, 14 * a), fl=(.11, -.09 - .10 * a, .19 + .04 * a), fr=(-.11, -.09 + .10 * a, .19 - .04 * a), pl=-35, pr=-35, ru=(-.35, -.5, .85), rf=(.45, -.4, .8), lu=(.35, -.5, .85), lf=(-.45, -.4, .8), w=(-.4, -.4, .8)); return p


clip('HeroHeld', 26, held)

# ---------- 단소살인마 ----------
# 동작마다 몸 전체를 크게 쓴다. 감을 때는 등이 보일 만큼 틀고, 칠 때는 발을 크게 내디디며 끝까지 돌아간다.
def mirror(p):
    """좌우를 뒤집은 자세. 무기는 오른손에 그대로 있다"""
    m = lambda v: (-v[0], v[1], v[2]); r = lambda v: (v[0], -v[1], -v[2]); return {**p, 'hr': r(p['hr']), 'ch': r(p['ch']), 'hip': m(p['hip']), 'fl': m(p['fr']), 'fr': m(p['fl']), 'pl': p['pr'], 'pr': p['pl']}


breathe('BossRest', BOSS, 90, .016)
for n, x, y in (('F', 0, -1), ('L', 1, 0), ('R', -1, 0)): stride('BossMove' + n, BOSS, 40, x, y, .17 if y else .12, .09, 13, .04)
A = {**BOSS, **dict(hr=(-4, 0, -64), ch=(-14, 0, -58), hip=(-.05, .11, -.11), ru=(-.95, .5, .6), rf=(-.35, .6, .95), w=(-.1, .8, .8), lu=(.25, -1, .05), lf=(-.1, -.9, .45), hd=(2, 0, 0), fl=(.15, -.20, .055), fr=(-.16, .24, .055))}
A2 = {**BOSS, **dict(hr=(26, 0, 56), ch=(22, 0, 60), hip=(.05, -.24, -.16), ru=(.1, -1, -.2), rf=(.6, -.85, -.2), w=(.9, -.55, -.15), lu=(.95, .5, -.1), lf=(.7, .7, 0), fl=(.13, -.42, .055), fr=(-.14, .24, .10), pr=-40)}
A3 = {**A2, **dict(ch=(18, 0, 84), rf=(.95, -.05, .05), w=(.7, .75, .2), hip=(.05, -.25, -.18))}
BW = {**A3, **dict(hr=(4, 0, 66), ch=(0, 0, 70), hip=(.04, -.10, -.08), rf=(.95, .3, .3), w=(.45, .9, .4), fl=(.13, -.22, .055), pr=-20)}
B2 = {**BOSS, **dict(hr=(22, 0, -50), ch=(18, 0, -62), hip=(-.05, -.27, -.15), ru=(-.8, -.7, .05), rf=(-.9, -.45, .1), w=(-.95, -.35, .15), lu=(.75, .6, -.2), lf=(.8, .5, 0), fr=(-.14, -.40, .055), fl=(.14, .22, .10), pl=-38, pr=0)}
B3 = {**B2, **dict(ch=(14, 0, -86), rf=(-.95, .2, .1), w=(-.6, .8, .3))}
HIGH = {**BOSS, **dict(hr=(-22, 0, -8), ch=(-30, 0, -4), hip=(0, .10, .05), ru=(-.4, 0, 1), rf=(.1, .6, .8), w=(.1, 1, .05), lu=(.4, -.1, 1), lf=(-.25, .5, .8), fl=(.13, -.16, .055), fr=(-.14, .18, .08), pr=-22, hd=(8, 0, 0))}
LOW = {**BOSS, **dict(hr=(30, 0, 0), ch=(30, 0, 0), hip=(0, -.20, -.19), lv=1, ru=(-.2, -.9, -.35), rf=(.15, -.92, -.25), w=(0, -.98, -.14), lu=(.25, -.9, -.35), lf=(-.15, -.92, -.25), fl=(.15, -.40, .055), fr=(-.15, .17, .10), pr=-42, hd=(18, 0, 0))}
keys('BossCombo', BOSS, (27, A, 'o'), (32, dict(hip=(-.05, .13, -.13)), 'l'), (38, A2, 'i'), (45, A3, 'o'), (58, BW, 's'), (67, B2, 'i'), (74, B3, 'o'), (94, HIGH, 's'), (110, dict(hr=(-28, 0, -8), ch=(-36, 0, -4), hip=(0, .13, .08)), 's'), (119, LOW, 'i'), (140, dict(hip=(0, -.22, -.23)), 'l'), (165, BOSS, 's'), shake=(94, 110, .005))
# 웅크려 기를 모으고, 무릎을 말아 높이 뛰어올라, 온몸으로 내려찍는다
CROUCH = {**BOSS, **dict(hr=(30, 0, -34), ch=(26, 0, -34), hip=(0, .05, -.215), ru=(-.9, .7, .1), rf=(-.4, .9, .2), w=(-.2, .95, .1), lu=(.3, -.9, -.6), lf=(-.2, -.7, -.8), fl=(.15, -.20, .055), fr=(-.15, .18, .06), pr=-30, hd=(-4, 0, 0))}
TAKE = {**HIGH, **dict(hip=(0, 0, .22), hr=(-6, 0, 0), ch=(-10, 0, 0), fl=(.09, -.02, .16), fr=(-.09, .05, .12), pl=-50, pr=-60)}
APEX = {**HIGH, **dict(hip=(0, 0, 1.0), hr=(-30, 0, 0), ch=(-34, 0, 0), tuck=1, fl=(.13, -.17, .20), fr=(-.13, -.02, .16), pl=-20, pr=-50, hd=(22, 0, 0))}
FALL = {**LOW, **dict(hip=(0, -.06, .55), hr=(20, 0, 0), ch=(10, 0, 0), tuck=.6, fl=(.13, -.20, .12), fr=(-.13, .12, .14), ru=(-.3, -.6, .8), rf=(.15, -.5, .8), w=(0, -.3, 1), lu=(.3, -.6, .8), lf=(-.15, -.5, .8))}
keys('BossSlam', BOSS, (22, CROUCH, 'o'), (54, dict(hip=(0, .07, -.24), ch=(34, 0, -44)), 's'), (61, TAKE, 'i'), (74, APEX, 'o'), (79, dict(hip=(0, 0, 1.02)), 'l'), (83, FALL, 'l'), (87, LOW, 'l'), (92, dict(hip=(0, -.21, -.215), ch=(36, 0, 0)), 'o'), (118, dict(), 'l'), (150, BOSS, 's'), shake=(18, 54, .008))
keys('BossLeap', LOW, (13, CROUCH, 's'), (19, TAKE, 'i'), (31, APEX, 'o'), (37, dict(hip=(0, 0, 1.0)), 'l'), (42, FALL, 'l'), (46, LOW, 'l'), (51, dict(hip=(0, -.21, -.215), ch=(36, 0, 0)), 'o'), (72, dict(), 'l'), (95, BOSS, 's'))
BACK = {**BOSS, **dict(hr=(6, 0, -82), ch=(2, 0, -30), hip=(-.03, .21, -.15), ru=(-.45, .95, -.05), rf=(-.2, .2, .35), w=(.35, -.9, .02), lu=(-.25, -.95, .15), lf=(-.5, -.85, .15), fl=(.13, -.26, .055), fr=(-.15, .30, .055), hd=(0, 0, 0))}
STAB = {**BOSS, **dict(hr=(36, 0, 44), ch=(20, 0, 36), hip=(.03, -.28, -.18), lv=1, ru=(.1, -1, .08), rf=(.05, -1, .1), w=(0, -1, .03), lu=(.8, .8, .3), lf=(.6, .9, .5), fl=(.13, -.48, .055), fr=(-.14, .34, .12), pr=-55)}
keys('BossThrust', BOSS, (18, BACK, 'o'), (38, dict(hip=(-.03, .25, -.17)), 's'), (42, STAB, 'i'), (62, dict(hip=(.03, -.30, -.19)), 'l'), (80, dict(), 'l'), (110, BOSS, 's'), shake=(20, 38, .006))
FL = dict(hr=(2, 0, 0), ch=(4, 0, -4), hd=(8, 0, 0), ru=(-.1, -.95, -.05), rf=(.45, -.6, .6), lu=(.35, -.9, -.2), lf=(-.5, -.8, .1), w=(.2, -.9, -.45))      # 단소를 입에 문 자세
keys('BossNotes', BOSS, (9, dict(hip=(0, .08, .20), hr=(-18, 0, 0), ch=(-8, 0, 0), fl=(.13, -.22, .28), fr=(-.13, .02, .22), pl=-30, pr=-40), 'o'), (22, {**BOSS, **FL, 'hip': (0, .04, -.15), 'fl': (.15, -.19, .055), 'fr': (-.15, .18, .055)}, 'i'), (36, dict(ch=(-26, 0, -4), hd=(-14, 0, 0), hip=(0, .06, -.04)), 's'), (42, dict(ch=(26, 0, -4), hd=(18, 0, 0), hip=(0, -.04, -.14)), 'i'), (53, dict(ch=(-22, 0, -4), hd=(-10, 0, 0), hip=(0, .05, -.04)), 's'), (59, dict(ch=(26, 0, -4), hd=(18, 0, 0), hip=(0, -.04, -.14)), 'i'),
     (70, dict(ch=(-26, 0, -4), hd=(-14, 0, 0), hip=(0, .06, -.02)), 's'), (76, dict(ch=(32, 0, -4), hd=(22, 0, 0), hip=(0, -.07, -.17)), 'i'), (90, dict(), 'l'), (115, BOSS, 's'))


def spin(i, wind=25, turns=(.5, 1.2, 720), end=118, hop=.05):
    """몸을 크게 감았다가 팔을 뻗고 돈다. turns: 시작, 걸리는 초, 도는 각도"""
    t = i / 50; w0 = wind / 50; s0, length, angle = turns; p = dict(BOSS); go = max(0, min(1, (t - s0) / length)); out = max(0, min(1, (t - s0 - length + .08) / (end / 50 - s0 - length))); k = 0 if t < s0 else 1 - EASE['s'](out); wd = EASE['s'](min(1, t / w0)) if t < s0 else 0
    un = 1 - EASE['s'](min(1, (t - s0) / .3)) if t >= s0 else 0; m = max(k, wd); turn = angle * (EASE['s'](go) if angle < 900 else go)
    p['hr'] = (6 + 8 * wd, 0, 18 * (1 - go) - 98 * max(wd, un) + turn); p['ch'] = (6 + 16 * m, 0, 2 - 46 * max(wd, un)); p['ru'] = lerp(BOSS['ru'], (-1, .25 * wd - .15 * k, .1), m); p['rf'] = lerp(BOSS['rf'], (-1, .4 * wd - .1 * k, .05), m); p['w'] = lerp(BOSS['w'], (-1, .4 * wd - .05 * k, .02), m); p['lu'] = lerp(BOSS['lu'], (1, 0, .3), k); p['lf'] = lerp(BOSS['lf'], (1, .1, .3), k)
    p['tuck'] = k * .999; p['fl'] = lerp(BOSS['fl'], (.16, -.08, .11), k); p['fr'] = lerp(BOSS['fr'], (-.16, .08, .11), k); p['hip'] = (0, 0, -.03 - .13 * wd - .05 * k + hop * k * abs(math.sin(t * 9))); a = p['hr'][2] - 18; p['hd'] = (4, 0, a if p['tuck'] > .05 else 0); return p


clip('BossSpin', 118, spin)


def cyclone(i):
    """머리 위에서 쌍절곤을 돌리다가 온몸으로 네 바퀴 돌며 다가온다"""
    t = i / 50
    if t >= .92: return spin(i, 46, (.92, 1.62, 1440), 185, .10)
    k = EASE['s'](min(1, t / .28)); a = -TAU * 2.6 * t; p = dict(BOSS); q = spin(45, 46, (.92, 1.62, 1440), 185); hi = {**BOSS, **dict(hr=(-6, 0, -20), ch=(-12, 0, -10), hip=(0, .03, -.09), ru=(-.35, 0, 1), rf=(.15 * math.cos(a), .15 * math.sin(a), 1), w=(math.cos(a), math.sin(a), .12), lu=(.95, -.2, .2), lf=(.6, -.6, .5), fl=(.16, -.20, .055), fr=(-.16, .20, .055))}
    p = {n: lerp(p[n], hi[n], k) for n in p}; z = EASE['s'](max(0, (t - .68) / .24)); return {n: lerp(p[n], q[n], z) for n in p}


clip('BossCyclone', 185, cyclone)
RING = {**BOSS, **dict(hip=(0, 0, -.06), hr=(4, 0, 0), ch=(6, 0, -4), hd=(10, 0, 0), ru=(-.1, -.95, -.05), rf=(.45, -.6, .6), lu=(.35, -.9, -.2), lf=(-.5, -.8, .1), w=(.2, -.9, -.45), fl=(.17, -.13, .055), fr=(-.17, .13, .055))}
INH, EXH = dict(ch=(-32, 0, -4), hd=(-34, 0, 0), hip=(0, .06, .02)), dict(ch=(36, 0, -4), hd=(28, 0, 0), hip=(0, -.07, -.18))
keys('BossRings', BOSS, (22, RING, 's'), (48, INH, 's'), (55, EXH, 'i'), (66, dict(), 'l'), (86, INH, 's'), (93, EXH, 'i'), (104, dict(), 'l'), (134, {**INH, 'ch': (-40, 0, -4), 'hd': (-40, 0, 0)}, 's'), (145, {**EXH, 'ch': (44, 0, -4), 'hip': (0, -.09, -.21)}, 'i'), (172, dict(), 'l'), (205, BOSS, 's'), shake=(120, 134, .007))
# 기 모으기: 무기를 하늘로 치켜들고 몸을 점점 웅크리며 떤다
G1 = {**BOSS, **dict(hr=(-6, 0, 8), ch=(-14, 0, 0), hip=(0, .04, -.07), ru=(-.35, -.1, 1), rf=(.12, -.1, 1), w=(0, .05, 1), lu=(1, -.1, .1), lf=(.7, -.5, .8), fl=(.18, -.17, .055), fr=(-.18, .17, .055), hd=(-22, 0, 0))}
keys('BossGather', BOSS, (22, G1, 'o'), (90, dict(hip=(0, .06, -.14), ch=(-22, 0, 0)), 's'), (160, dict(hip=(0, .08, -.20), ch=(-28, 0, 0)), 's'), shake=(16, 160, .008))
keys('BossFan', {**G1, 'hip': (0, .06, -.14)}, (4, A, 'l'), (9, A2, 'i'), (16, A3, 'o'), (28, BW, 's'), (36, B2, 'i'), (43, B3, 'o'), (55, A, 's'), (63, A2, 'i'), (70, A3, 'o'), (82, {**BW, 'hip': (.04, 0, .02)}, 's'), (90, {**B2, 'hip': (-.06, -.32, -.19)}, 'i'), (98, B3, 'o'), (126, dict(), 'l'), (160, BOSS, 's'))
PLANT = {**BOSS, **dict(hr=(24, 0, 0), ch=(26, 0, 0), hip=(0, -.05, -.215), lv=1, ru=(-.25, -.85, -.1), rf=(.25, -.85, -.35), w=(0, -.12, -1), lu=(.25, -.85, -.1), lf=(-.25, -.85, -.35), fl=(.19, -.17, .055), fr=(-.19, .15, .055), hd=(12, 0, 0))}
RISE = {**BOSS, **dict(hr=(-12, 0, 0), ch=(-20, 0, 0), hip=(0, .02, .20), lv=1, ru=(-.35, -.5, .9), rf=(.25, -.4, .9), w=(0, -.15, -1), lu=(.35, -.5, .9), lf=(-.25, -.4, .9), fl=(.17, -.14, .24), fr=(-.17, .08, .22), pl=-35, pr=-40, hd=(-8, 0, 0))}
keys('BossBurst', G1, (6, RISE, 'o'), (10, PLANT, 'i'), (18, dict(hip=(0, -.05, -.23)), 'o'), (32, RISE, 'o'), (40, PLANT, 'i'), (48, dict(hip=(0, -.05, -.23)), 'o'), (62, RISE, 'o'), (70, PLANT, 'i'), (78, dict(hip=(0, -.05, -.23)), 'o'), (91, {**RISE, 'hip': (0, .02, .42), 'tuck': .5}, 'o'), (100, PLANT, 'i'), (130, dict(hip=(0, -.05, -.235)), 'l'), (165, BOSS, 's'))
# 쌍절곤 난무: 좌우로 네 번, 마지막은 뛰어 찍기
keys('BossFlurry', BOSS, (22, {**A, 'hip': (-.05, .13, -.16)}, 'o'), (33, dict(), 'l'), (41, A2, 'i'), (47, A3, 'o'), (56, B2, 'i'), (62, B3, 'o'), (71, A2, 'i'), (77, A3, 'o'), (86, B2, 'i'), (93, B3, 'o'), (110, CROUCH, 's'), (117, TAKE, 'i'), (125, {**APEX, 'hip': (0, 0, .70)}, 'o'), (131, {**FALL, 'hip': (0, -.06, .42)}, 'l'), (136, LOW, 'l'), (141, dict(hip=(0, -.21, -.215), ch=(36, 0, 0)), 'o'), (168, dict(), 'l'), (200, BOSS, 's'))
OPEN = {**BOSS, **dict(hr=(-6, 0, -34), ch=(-14, 0, -28), hip=(0, .16, -.09), ru=(-.7, .7, -.2), rf=(-.3, .7, -.4), w=(-.2, .6, -.7), lu=(1, .4, .6), lf=(.75, -.25, .95), fl=(.13, -.22, .055), fr=(-.14, .24, .055), hd=(4, 0, 0))}
GRAB = {**BOSS, **dict(hr=(28, 0, -20), ch=(18, 0, -34), hip=(0, -.26, -.15), lv=1, lu=(-.05, -1, .05), lf=(-.1, -1, .15), ru=(-.8, .6, .2), rf=(-.5, .6, .6), w=(-.4, .7, .6), fl=(.13, -.44, .055), fr=(-.14, .30, .11), pr=-50)}
keys('BossGrab', BOSS, (24, OPEN, 'o'), (50, dict(hip=(0, .20, -.13), ch=(-20, 0, -38)), 's'), (55, GRAB, 'i'), (66, dict(lf=(-.5, -.85, .1)), 'o'), (90, dict(), 'l'), (125, BOSS, 's'), shake=(26, 50, .008))
LIFT = dict(lv=0, hr=(-8, 0, -18), ch=(-12, 0, -24), hip=(0, .03, 0), lu=(.05, -.95, .45), lf=(-.1, -.9, .5), ru=(-.85, .5, .5), rf=(-.5, .3, .95), w=(-.3, .7, .7), fl=(.15, -.15, .055), fr=(-.15, .15, .055), pr=0, hd=(-6, 0, 0)); WHACK = dict(ru=(-.35, -.95, .15), rf=(.3, -.95, .2), w=(.85, -.5, .1), ch=(8, 0, 34), hr=(10, 0, 12), hip=(0, -.05, -.04))
UPB = {k: LIFT[k] for k in ('ru', 'rf', 'w', 'ch', 'hr', 'hip')}
keys('BossBeat', GRAB, (18, LIFT, 's'), (24, WHACK, 'i'), (34, UPB, 's'), (40, WHACK, 'i'), (50, UPB, 's'), (56, WHACK, 'i'), (84, dict(hr=(-22, 0, -52), ch=(-26, 0, -46), lu=(.8, .3, .8), lf=(.6, .5, .9), ru=(-.8, .2, -.3), rf=(-.4, -.4, -.4), w=(-.35, -.6, -.6), hip=(0, .12, -.05)), 's'), (100, dict(lv=1, hr=(38, 0, 40), ch=(32, 0, 40), lu=(.1, -.9, -.4), lf=(-.1, -.9, -.4), hip=(0, -.23, -.17), fl=(.13, -.40, .055)), 'i'), (120, BOSS, 's'))
KNEEL = {**BOSS, **dict(hip=(0, .02, -.20), hr=(16, 0, 0), ch=(28, 0, 6), hd=(38, 0, 0), fl=(.14, -.16, .055), fr=(-.12, .19, .06), pr=-70, ru=(-.35, -.65, -.8), rf=(0, -.45, -.9), w=(0, -.1, -1), lu=(.45, -.4, -.8), lf=(-.2, -.7, -.6))}
# 2페이즈 컷신(6.9초): 무릎을 꿇었다가 일어나 무기를 치켜들고, 이어진 쌍절곤을 앞과 머리 위에서 돌린 뒤 버티고 선다
RAISE = {**BOSS, **dict(hr=(-10, 0, 0), ch=(-20, 0, 0), hip=(0, .03, -.02), ru=(-.75, -.25, .8), rf=(-.15, -.2, 1), w=(-.06, -.05, 1), lu=(.5, -.15, .9), lf=(-.1, -.3, 1), fl=(.17, -.13, .055), fr=(-.17, .13, .055), hd=(-24, 0, 8))}
SHOW = {**BOSS, **dict(hr=(8, 0, -10), ch=(4, 0, -8), hip=(0, 0, -.10), ru=(-.55, -.75, .15), rf=(-.2, -.95, .3), w=(1, 0, 0), lu=(.8, .3, -.4), lf=(.5, -.4, .7), fl=(.19, -.19, .055), fr=(-.19, .17, .055), hd=(4, 0, 0))}
ROAR = {**BOSS, **dict(hip=(0, -.03, -.13), hr=(8, 0, 0), ch=(-26, 0, 0), hd=(-20, 0, 0), ru=(-1, .2, .3), rf=(-.9, .1, .6), lu=(1, .1, .4), lf=(.7, 0, .9), w=(-.9, .3, .3), fl=(.21, -.18, .055), fr=(-.21, .16, .055))}


def evolve():
    rows = [(0, BOSS), (30, KNEEL), (70, {**KNEEL, 'ch': (36, 0, 6)}), (105, {**SHOW, 'w': (.9, -.2, .1), 'hd': (20, 0, 0)}), (126, RAISE), (200, {**RAISE, 'hip': (0, .04, -.09), 'ch': (-26, 0, 0)}), (214, SHOW), (252, SHOW), (262, {**G1, 'hd': (0, 0, 0)}), (290, {**G1, 'hd': (0, 0, 0)}), (299, LOW), (306, {**LOW, 'hip': (0, -.22, -.24)}), (314, ROAR), (345, {**ROAR, 'hip': (0, -.03, -.15)})]

    def f(i):
        for (t0, a), (t1, b) in zip(rows, rows[1:]):
            if i <= t1: k = EASE['i' if t1 in (299, 314) else 's']((i - t0) / (t1 - t0)); p = {n: lerp(a[n], b[n], k) for n in a}; break
        if 208 <= i <= 254: a = TAU * 2.4 * (i - 208) / 50; p['w'] = (math.cos(a), -.15, math.sin(a)); p['rf'] = (-.2 + .2 * math.cos(a), -.95, .3 + .2 * math.sin(a))      # 앞에서 세로로
        if 254 < i <= 291: a = TAU * 2.4 * 46 / 50 + TAU * 2.6 * (i - 254) / 50; p['w'] = (math.cos(a), math.sin(a), .12)      # 머리 위에서 가로로
        if 130 < i < 200 or i > 316: x, y, z = p['hip']; p['hip'] = (x + math.sin(i * 2.6) * .007, y, z)
        return p
    clip('BossRage', 345, f)


evolve()
keys('BossBroken', BOSS, (8, dict(hr=(-22, 0, 10), ch=(-26, 0, 10), hd=(-30, 0, 0), hip=(0, .10, -.02), ru=(-.95, .1, .3), rf=(-.8, 0, .6), lu=(.95, .1, .4), lf=(.7, 0, .8)), 'o'), (28, KNEEL, 'i'), (60, dict(ch=(34, 0, 6)), 's'), (100, dict(ch=(28, 0, 6)), 's'), (140, dict(ch=(34, 0, 6)), 's'), (190, dict(ch=(26, 0, 6)), 's'), (230, '=', 's'))
keys('BossDead', BOSS, (10, dict(hr=(-24, 0, 0), ch=(-28, 0, 0), hd=(-34, 0, 0), hip=(0, .10, .02), ru=(-.95, .1, .5), rf=(-.6, 0, .9), lu=(.95, .1, .5), lf=(.6, 0, .9)), 'o'), (44, KNEEL, 's'), (82, dict(ch=(38, 0, 6), hd=(50, 0, 0)), 's'), (104, dict(hip=(0, -.12, -.27), hr=(84, 0, 0), ch=(6, 0, 0), hd=(84, 0, 30), fl=(.12, .20, .06), fr=(-.12, .18, .06), pl=-80, pr=-80, ru=(-.7, -.3, .7), rf=(-.4, -.4, .8), lu=(.7, -.3, .7), lf=(.4, -.4, .8), w=(-.5, -.6, .4)), 'i'), (109, dict(hip=(0, -.12, -.245)), 'o'), (118, dict(hip=(0, -.12, -.27)), 's'))


def sit(i):
    w = TAU * i / 120; p = dict(BOSS); p.update(FL); p.update(hip=(0, .05, -.10 + .004 * math.sin(2 * w)), hr=(6, 0, 0), ch=(12 + 4 * math.sin(w), 5 * math.sin(w), -4), hd=(20 + 5 * math.sin(w), 6 * math.sin(w), 0), fl=(.13, -.20, .055), fr=(-.13, -.17, .055)); return p


SIT = sit(0)
clip('BossSit', 120, sit)
keys('BossStand', SIT, (26, dict(hd=(4, 0, 0), ch=(6, 0, 0)), 's'), (62, dict(hip=(0, 0, -.02), hr=(4, 0, 0), ru=(-.5, -.3, -.8), rf=(-.2, -.7, -.5), w=(-.2, -.8, -.3), lu=(.5, 0, -.8), lf=(.2, -.5, -.8), fl=(.12, -.05, .055), fr=(-.12, .05, .055)), 's'), (72, dict(ru=(-.85, .1, .5), rf=(-.3, .2, 1), w=(-.2, .5, .9)), 's'), (80, dict(ru=(-.75, -.4, -.4), rf=(-.7, -.7, -.3), w=(-.6, -.7, -.4), ch=(10, 0, 14)), 'i'), (110, BOSS, 's'))

if not ONLY:
    bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active = rig; sc.frame_start = 0
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Boss_Moves.fbx'), use_selection=True, object_types={'ARMATURE'}, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0)
print('CLIPS', [(a.name, int(a.frame_range[1])) for a in CLIPS])

prev = os.environ.get('BOSS_PREVIEW')
if prev:
    import numpy as np
    for l in [o for o in bpy.data.objects if o.type in ('LIGHT', 'CAMERA')]: bpy.data.objects.remove(l)
    # 무기 대신 막대를 손에 쥐여 방향을 본다
    bpy.ops.mesh.primitive_cylinder_add(radius=.018, depth=.5); stick = bpy.context.object; stick.parent = rig; stick.parent_type = 'BONE'; stick.parent_bone = 'Hand.R'
    rig.animation_data.action = None
    for b in PB: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
    bpy.context.view_layer.update(); stick.matrix_world = Matrix.Translation((-.14, -.20, .26)) @ Matrix.Rotation(math.radians(90), 4, 'X')
    bpy.ops.mesh.primitive_plane_add(size=6)
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.show_shadows = True; sc.display.shading.color_type = 'OBJECT'; stick.color = (1, .2, .1, 1); player.color = (.7, .8, 1, 1)
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.9; R = 170; sc.render.resolution_x = sc.render.resolution_y = R; COLS = 10
    Q = Matrix.Rotation(math.radians(38), 4, 'Z') @ Matrix.Rotation(math.radians(76), 4, 'X'); cam.matrix_world = Matrix.Translation(Vector((0, -.05, .5)) + Q.to_3x3() @ Vector((0, 0, 4))) @ Q
    for page in range(0, len(CLIPS), 7):
        rows = []
        for a in CLIPS[page:page + 7]:
            row = []; n = int(a.frame_range[1]); rig.animation_data.action = a
            for i in range(COLS): sc.frame_set(round(n * i / (COLS - 1))); p = os.path.join(prev, 'tmp.png'); sc.render.filepath = p; bpy.ops.render.render(write_still=True); im = bpy.data.images.load(p, check_existing=False); row.append(np.array(im.pixels[:]).reshape(R, R, 4)); bpy.data.images.remove(im)
            rows.append(np.concatenate(row, 1))
        A_ = np.concatenate(rows[::-1], 0); o = bpy.data.images.new('sheet', A_.shape[1], A_.shape[0]); o.pixels = A_.ravel().tolist(); o.filepath_raw = os.path.join(prev, 'moves_%d.png' % (page // 7)); o.file_format = 'PNG'; o.save()
        print('PAGE', page // 7, [a.name for a in CLIPS[page:page + 7]])

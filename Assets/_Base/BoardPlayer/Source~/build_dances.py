"""BoardPlayer 춤 9종과 Sigma Face 이모트를 만들어 BoardPlayer_Dances.fbx로 내보낸다.

실행 (이 폴더에서):
  blender -b BoardPlayer.blend --python build_dances.py -- [출력.fbx] [출력.blend]

원본 BoardPlayer.blend와 BoardPlayer.fbx는 읽기만 한다. 리그 이름과 계층이 같아서
BoardPlayer 프리팹의 Animator에서 그대로 재생된다. 30fps, 첫 프레임과 끝 프레임이 같다.
SigmaFace는 반복하지 않는다. 얼굴과 손가락은 Unity의 SigmaFaceSwap이 붙이고, 여기서는 몸동작만 만든다.

포즈 값 (m, 도). 캐릭터 기준으로 앞 +, 위 +, 바깥쪽 +
  h=(왼쪽,앞,위) 골반 위치   hr / cr / nr=(숙임, 왼쪽 회전, 왼쪽 기울임) 골반 / 가슴 / 머리
  al, ar=(바깥,앞,위) 어깨에서 손목까지   el, er 팔꿈치 방향   gl, gr 바닥에 짚는 손(월드) 과 비중 wg
  sl, sr=(바깥,앞,위) 어깨를 살짝 빼는 양 (팔이 짧아서 이마에 닿게 할 때)
  jr=(바깥,앞,위) 오른손 검지 끝이 닿을 곳(머리 뼈 기준), pr 검지가 가리키는 방향, wjr 비중
  fl, fr=(바깥,앞,높이) 발목 월드 위치    tl, tr=(숙임,바깥 회전,기울임) 발 회전
  ul, ur=(바깥,앞,위) 골반에서 발목까지, wu=1이면 이 값을 쓴다 (공중, 물구나무용)
"""
import bpy, math, sys
import numpy as np
from mathutils import Matrix, Vector, Quaternion

D = dict(h=(0, 0, -.02), hr=(0, 0, 0), cr=(0, 0, 0), nr=(0, 0, 0), lock=(0,), heading=(0,),
         al=(.09, .03, -.28), ar=(.09, .03, -.28), el=(.6, -.6, -.4), er=(.6, -.6, -.4),
         gl=(.2, .2, .105), gr=(.2, .2, .105), wgl=(0,), wgr=(0,),
         fl=(.1, 0, .055), fr=(.1, 0, .055), tl=(0, 12, 0), tr=(0, 12, 0), sl=(0, 0, 0), sr=(0, 0, 0),
         ul=(.03, .02, -.28), ur=(.03, .02, -.28), wu=(0,), jr=(.2, 0, .1), pr=(0, -.5, .85), wjr=(0,), kl=(.25, 1, 0), kr=(.25, 1, 0))
PAIR = [('al', 'ar'), ('el', 'er'), ('gl', 'gr'), ('wgl', 'wgr'), ('fl', 'fr'), ('tl', 'tr'), ('ul', 'ur'), ('kl', 'kr'), ('sl', 'sr')]
LAG = dict(nr=1.2, al=.8, ar=.8)
FINGER = .235   # 손목에서 검지 끝까지. SigmaFaceSwap의 손가락 길이와 같아야 한다.


def P(**k):
    return {a: (v if isinstance(v, tuple) else (v,)) for a, v in k.items()}


def mir(p):
    """좌우 반전"""
    q = dict(p)
    for a, b in PAIR:
        q.pop(a, None); q.pop(b, None)
        if b in p: q[a] = p[b]
        if a in p: q[b] = p[a]
    if 'h' in p: q['h'] = (-p['h'][0], p['h'][1], p['h'][2])
    for r in ('hr', 'cr', 'nr'):
        if r in p: q[r] = (p[r][0], -p[r][1], -p[r][2])
    return q


def curve(keys, N, ch):
    """순환 PCHIP: 키 사이에서 튀지 않고, 같은 값의 키 두 개는 완전히 멈춘다."""
    cur = np.array(D[ch], float)
    for _, p in keys:
        if ch in p: cur = np.array(p[ch], float)
    T, V = [], []
    for f, p in keys:
        if ch in p:
            cur = np.array(p[ch], float); T.append(f); V.append(cur)
    if not T: return lambda t: cur
    if len(T) == 1: return lambda t: V[0]
    T3 = np.concatenate([np.array(T) - N, T, np.array(T) + N]).astype(float)
    V3 = np.concatenate([V, V, V])
    hh = np.diff(T3)[:, None]; d = np.diff(V3, axis=0) / hh
    m = np.zeros_like(V3)
    a, b = d[:-1], d[1:]; w1 = 2 * hh[1:] + hh[:-1]; w2 = hh[1:] + 2 * hh[:-1]
    ok = a * b > 0
    with np.errstate(all='ignore'):
        m[1:-1] = np.where(ok, (w1 + w2) / (w1 / np.where(ok, a, 1) + w2 / np.where(ok, b, 1)), 0)

    def f(t):
        t = t % N; i = min(max(np.searchsorted(T3, t, 'right') - 1, 0), len(hh) - 1)
        h_ = hh[i, 0]; s = (t - T3[i]) / h_
        return ((1 + 2 * s) * (1 - s) ** 2 * V3[i] + s * (1 - s) ** 2 * h_ * m[i]
                + s * s * (3 - 2 * s) * V3[i + 1] + s * s * (s - 1) * h_ * m[i + 1])
    return f


def rot(r):
    p, y, l = (math.radians(x) for x in r)
    return Matrix.Rotation(y, 3, 'Z') @ Matrix.Rotation(p, 3, 'X') @ Matrix.Rotation(l, 3, 'Y')


def swing(a, b):
    return a.normalized().rotation_difference(b.normalized()).to_matrix()


def limb(a, target, l1, l2, pole):
    v = target - a; L = max(min(v.length, (l1 + l2) * .995), abs(l1 - l2) + .06)
    d = v.normalized() if v.length > 1e-6 else Vector((0, 0, -1))
    p = pole - d * pole.dot(d)
    p = p.normalized() if p.length > 1e-4 else d.orthogonal().normalized()
    c = (l1 * l1 + L * L - l2 * l2) / (2 * l1 * L); s = math.sqrt(max(0, 1 - c * c))
    e = a + d * (l1 * c) + p * (l1 * s)
    return e, a + d * L


def solve(rig, q, ground_raise=0):
    B = rig.data.bones; H = {b.name: b.head_local.copy() for b in B}
    R = {'Root': Matrix.Identity(3)}; Pn = {'Root': Vector()}
    fwd = lambda s, v: Vector((s * v[0], -v[1], v[2]))
    Rh = rot(q['hr']); hp = H['Hips'] + fwd(1, q['h']); R['Hips'] = Rh; Pn['Hips'] = hp
    Rc = Rh @ rot(q['cr']); R['Chest'] = Rc; Pn['Chest'] = hp
    Rn = Rc @ rot(q['nr'])
    if q['lock'][0] > 0: Rn = Rn.to_quaternion().slerp(rot(q['nr']).to_quaternion(), q['lock'][0]).to_matrix()
    R['Head'] = Rn; Pn['Head'] = hp + Rc @ (H['Head'] - H['Chest'])
    for S, s in (('L', 1), ('R', -1)):
        k = S.lower()
        A, F, W = 'Arm.' + S, 'Forearm.' + S, 'Hand.' + S
        a = hp + Rc @ (H[A] - H['Chest'] + fwd(s, q['s' + k]))
        g = q['wg' + k][0]
        tgt = (a + Rc @ fwd(s, q['a' + k])).lerp(fwd(s, q['g' + k]), g)
        j = q['wjr'][0] if S == 'R' else 0
        if j > 0:
            point = (Rn @ fwd(s, q['pr'])).normalized()
            tgt = tgt.lerp(Pn['Head'] + Rn @ fwd(s, q['jr']) - point * FINGER, j)
        e, w = limb(a, tgt, .165, .165, Rc @ fwd(s, q['e' + k]))
        down = Vector((0, 0, -1)); ref = Vector((s * .75, -.55, -.1)).normalized()
        d1 = Rc.transposed() @ (e - a); Ra = Rc @ swing(ref, d1) @ swing(down, ref)
        Rf = swing(e - a, w - e) @ Ra
        Rp = Rf
        if j > 0: Rp = Rf.to_quaternion().slerp((swing(Rf @ down, point) @ Rf).to_quaternion(), j).to_matrix()
        R[A], R[F], R[W] = Ra, Rf, Rp; Pn[A], Pn[F], Pn[W] = a, e, w
        T, C, O = 'Thigh.' + S, 'Shin.' + S, 'Foot.' + S
        a = hp + Rh @ (H[T] - H['Hips']); u = min(max(q['wu'][0], 0), 1)
        yaw = Matrix.Rotation(math.radians(q['hr'][1]), 3, 'Z')
        wt = fwd(s, q['f' + k])
        tgt = wt.lerp(a + Rh @ fwd(s, q['u' + k]), u)
        pole = Rh @ fwd(s, q['k' + k])
        e, w = limb(a, tgt, .1512, .1512, pole)
        ref = Vector((s * .15, -.6, -.75)).normalized()
        d1 = Rh.transposed() @ (e - a); Rt = Rh @ swing(ref, d1) @ swing(down, ref)
        Rs = swing(e - a, w - e) @ Rt
        fp, fy, fl = q['t' + k]
        Rw = rot((fp, s * fy, s * fl)); Ro = Rw.to_quaternion().slerp((Rs @ rot((fp * u, 0, 0))).to_quaternion(), u).to_matrix()
        R[T], R[C], R[O] = Rt, Rs, Ro; Pn[T], Pn[C], Pn[O] = a, e, w
    M = {}
    heading = Matrix.Rotation(math.radians(q['heading'][0]), 4, 'Z')
    for b in B:
        rest = b.matrix_local.to_3x3(); M[b.name] = Matrix.Translation(Pn[b.name]) @ (R[b.name] @ rest).to_4x4()
        if b.name != 'Root' and q['heading'][0]:
            M[b.name] = heading @ M[b.name]
        if b.name != 'Root' and ground_raise:
            M[b.name].translation += Vector((0, 0, ground_raise))
    out = {}
    for b in B:
        if b.name == 'Root': continue
        pr = b.parent.matrix_local; out[b.name] = (pr.inverted() @ b.matrix_local).inverted() @ (M[b.parent.name].inverted() @ M[b.name])
    return out


def bake(rig, name, N, keys, mod=None, lift=None):
    keys = sorted(keys, key=lambda k: k[0]); C = {c: curve(keys, N, c) for c in D}
    act = bpy.data.actions.new(name); act.use_fake_user = True
    rig.animation_data_create(); rig.animation_data.action = act
    prev = {}; used = {c for _, p in keys for c in p}
    for f in range(N + 1):
        t = f % N
        q = {c: tuple(C[c](t - LAG.get(c, 0))) for c in D}
        if mod: q = mod(q, t)
        raise_all = lift is not None and name == 'PlankGroove'
        if lift is not None and not raise_all: add(q, 'h', (0, 0, lift[t]))
        for bn, m in solve(rig, q, lift[t] if raise_all else 0).items():
            pb = rig.pose.bones[bn]; r = m.to_quaternion()
            if bn in prev and prev[bn].dot(r) < 0: r.negate()
            prev[bn] = r; pb.rotation_quaternion = r
            pb.keyframe_insert('rotation_quaternion', frame=f + 1, group=bn)
            if bn == 'Hips' or (bn[:4] == 'Arm.' and 's' + bn[-1].lower() in used):
                pb.location = m.translation; pb.keyframe_insert('location', frame=f + 1, group=bn)
    return act


# ─────────────────────────────── 춤 ───────────────────────────────
def add(q, ch, v):
    q[ch] = tuple(a + b for a, b in zip(q[ch], v))


def take_the_l():
    """오른손을 이마에 붙이고 양옆으로 번갈아 발차기, 이어서 앞차기."""
    L_ARM = dict(ar=(-.1, .185, .255), er=(1, .15, -.1), sr=(-.02, .04, .085))
    k, B = [], 10
    for i in range(8):
        f = i * B; side = i < 4 or False
        left = i % 2 == 0
        if side:  # 옆차기: 몸은 반대로 기운다
            kick = P(h=(-.07, 0, .035), hr=(0, 0, -13), cr=(4, 0, 3), nr=(12, 0, 14),
                     fl=(.31, .02, .19), tl=(-10, 20, -25), fr=(.05, 0, .055), tr=(0, 10, 0))
        else:     # 앞차기: 더 높고 뒤로 젖힌다
            kick = P(h=(-.03, -.05, .04), hr=(-12, -14, -4), cr=(2, -8, 0), nr=(16, 10, 8),
                     fl=(.11, .27, .24), tl=(-45, 8, 0), fr=(.06, -.02, .055), tr=(0, 10, 0))
        dip = P(h=(0, 0, -.055), hr=(6, 0, 0), cr=(5, 0, 0), nr=(12, 0, 0),
                fl=(.09, .0, .08), fr=(.08, 0, .055), tl=(10, 10, 0), tr=(0, 10, 0))
        if not left: kick, dip = mir(kick), mir(dip)
        # 왼팔은 골반 옆에서 신나게 흔든다. 오른손은 이마 고정
        kick.update(P(al=(.2, .1, -.02) if left else (.1, -.16, -.16), **L_ARM)); dip.update(P(al=(.15, 0, -.18), **L_ARM))
        k += [(f, dip), (f + 5, kick)]
    return 80, k


def six_seven():
    """머리와 몸은 정면 고정, 양손만 저울질하듯 초고속 교차."""
    k = [(0, P(h=(0, 0, -.015), nr=(0, 0, 0), lock=1, fl=(.11, 0, .055), fr=(.11, 0, .055)))]

    def mod(q, t):
        s = math.sin(2 * math.pi * t / 6 + .5)
        q['al'] = (.12, .2, -.02 + .19 * s); q['ar'] = (.12, .2, -.02 - .19 * s)
        q['el'] = q['er'] = (.5, -.5, -.7); q['cr'] = (0, 0, -2.5 * s)
        return q
    return 60, k, mod


def breakdance():
    """탑락 두 번, 바닥으로 떨어져 다리 휘돌리기 두 바퀴, 베이비 프리즈, 튀어 오르기."""
    cross = P(h=(.05, .02, 0), hr=(4, 24, 5), cr=(4, 18, 0), nr=(0, -30, 0),
              fr=(-.12, .17, .06), tr=(-8, 0, 0), fl=(.13, -.06, .055), al=(.26, .1, .1), ar=(-.03, .22, .02))
    openp = P(h=(0, 0, -.05), hr=(6, 0, 0), cr=(4, 0, 0), nr=(-4, 0, 0), fl=(.16, 0, .055), fr=(.16, 0, .055),
              tl=(0, 25, 0), tr=(0, 25, 0), al=(.27, .08, .06), ar=(.27, .08, .06))
    k = [(0, openp), (8, cross), (16, openp), (24, mir(cross)), (32, openp)]
    k += [(39, P(h=(0, 0, .06), hr=(4, 0, 0), cr=(-6, 0, 0), nr=(-8, 0, 0), al=(.2, .05, .22), ar=(.2, .05, .22),
                 fl=(.1, 0, .13), fr=(.1, 0, .13), wu=0, wgl=0, wgr=0))]
    G = dict(gl=(.22, .18, .105), gr=(.22, .18, .105))
    k += [(46, P(h=(0, -.06, -.2), hr=(48, 0, 0), cr=(20, 0, 0), nr=(-45, 0, 0), fl=(.14, -.04, .055), fr=(.14, -.04, .055),
                 wu=0, wgl=1, wgr=1, **G))]
    ground = P(h=(0, -.05, -.13), hr=(70, 0, 0), cr=(8, 0, 0), nr=(-48, 0, 0), wu=1, wgl=1, wgr=1,
               ul=(.12, .0, -.26), ur=(.12, .0, -.26), **G)
    k += [(52, ground), (96, ground)]
    fz = P(h=(.04, -.02, .27), hr=(158, 0, 16), cr=(6, 0, 0), nr=(-12, 0, 0), wu=1, wgl=1, wgr=1,
           gl=(.17, .16, .105), gr=(.17, .16, .105), ul=(.12, .16, -.1), ur=(.2, -.1, -.18))
    k += [(107, fz), (126, fz)]
    k += [(135, P(h=(0, -.03, -.17), hr=(42, 0, 0), cr=(14, 0, 0), nr=(-34, 0, 0), wu=0, wgl=1, wgr=1, al=(.2, .15, .12), ar=(.2, .15, .12), **G,
                  fl=(.13, 0, .055), fr=(.13, 0, .055), tl=(0, 20, 0), tr=(0, 20, 0))),
          (143, P(h=(0, 0, .13), hr=(-6, 0, 0), cr=(-10, 0, 0), nr=(-6, 0, 0), al=(.2, .06, .25), ar=(.2, .06, .25),
                  wgl=0, wgr=0, fl=(.17, -.02, .2), fr=(.17, -.02, .2), tl=(35, 20, 0), tr=(35, 20, 0)))]

    def mod(q, t):
        # 바닥 구간: 골반이 원을 그리고 두 다리가 크게 휘돈다 (토머스 느낌)
        if 48 < t < 104:
            a = np.interp(t, [48, 96, 104], [0, 720, 720]); w = min(1, (t - 48) / 7, (104 - t) / 8); r = math.radians(a)
            c, s = math.cos(r), math.sin(r)
            add(q, 'h', (.06 * s * w, .03 * c * w, .03 * w * c)); add(q, 'hr', (-16 * w * c, 26 * s * w, 26 * s * w))
            # 골반 기준: 바깥/앞 평면으로 다리가 돈다. 양다리는 벌린 V자
            for leg, sd, ph in (('ul', 1, .55), ('ur', -1, -.55)):
                x = .24 * math.sin(r + ph); y = .17 * math.cos(r + ph)
                q[leg] = tuple(np.array(q[leg]) * (1 - w) + np.array((sd * x, y - .02, -.19)) * w)
            lift = .5 + .5 * math.sin(r)          # 다리가 지나가는 쪽 손을 뗀다
            q['gl'] = (q['gl'][0], q['gl'][1], .105 + .1 * w * max(0, math.sin(r)) ** 2)
            q['gr'] = (q['gr'][0], q['gr'][1], .105 + .1 * w * max(0, -math.sin(r)) ** 2)
        if 107 <= t <= 126:                       # 프리즈: 버티는 떨림
            add(q, 'ul', (0, .008 * math.sin(t * 2.3), .006 * math.sin(t * 1.7)))
        return q
    return 150, k, mod


def twerk():
    """옆으로 돌아 무릎 짚고 엉덩이 털기. 뒤를 힐끗 보고, 후반에 두 배속."""
    base = P(h=(0, 0, -.115), hr=(42, -68, 0), cr=(6, 0, 0), nr=(-34, 6, 0),
             fl=(.17, -.03, .055), fr=(.17, .03, .055), tl=(0, -48, 0), tr=(0, 80, 0),
             al=(.03, .15, -.2), ar=(.03, .15, -.2), kl=(.55, 1, 0), kr=(.55, 1, 0))
    look = dict(base); look.update(P(nr=(-22, 62, 6)))
    up = dict(base); up.update(P(al=(.2, .1, .22), ar=(.2, .1, .22), nr=(-40, 30, 0), cr=(-2, 0, 0)))
    k = [(0, base), (24, base), (32, look), (52, look), (60, up), (88, up)]

    def mod(q, t):
        fast = 52 <= t < 92
        per = 4 if fast else 8
        ph = 2 * math.pi * t / per; s = math.sin(ph) if not fast else (1 if t % 4 < 2 else -1) * .8
        amp = 1 if not fast else .75
        add(q, 'hr', (32 * s * amp, 0, 0)); add(q, 'cr', (-30 * s * amp, 0, 0)); add(q, 'h', (.055 * s * amp, 0, .06 * s * amp))
        return q
    return 96, k, mod


def bad_challenge():
    """ATEEZ Bad 챌린지: 날개처럼 늘어뜨린 팔 → 가슴 앞 크로스 → 돌아서 배에 손, 몸 웨이브 → 런지."""
    W = dict(fl=(.2, 0, .055), fr=(.2, 0, .055), tl=(0, 28, 0), tr=(0, 28, 0))
    k = [(0, P(h=(0, 0, -.075), hr=(4, 0, 0), cr=(10, 0, 0), nr=(18, 0, 0), al=(.24, .04, -.2), ar=(.24, .04, -.2),
               el=(.5, -.2, 1), er=(.5, -.2, 1), **W)),
         (8, P(h=(0, 0, -.05), cr=(5, 0, 0), nr=(14, 0, -5), al=(.2, .02, -.24), ar=(.2, .02, -.24))),
         # 천천히 날개를 펼친다
         (40, P(h=(.0, 0, -.03), hr=(-3, 0, 0), cr=(-6, 0, 0), nr=(6, 0, 6), al=(.31, .03, .02), ar=(.31, .03, .02))),
         (50, P(h=(0, 0, -.045), cr=(0, 0, 0), nr=(12, 0, 0), al=(.14, .0, -.28), ar=(.14, .0, -.28), el=(.8, -.6, 0), er=(.8, -.6, 0))),
         # 탁! 크로스
         (54, P(h=(0, .02, -.085), hr=(6, 0, 0), cr=(8, 0, 0), nr=(14, 0, 0), al=(-.15, .2, .07), ar=(-.15, .245, .0),
                el=(1, .1, -.2), er=(1, .1, -.2))),
         (66, P(h=(0, .02, -.08), hr=(6, 0, 0), cr=(8, 0, 0), nr=(12, 0, 0), al=(-.15, .2, .07), ar=(-.15, .245, .0))),
         # 팔을 크게 휘두르며 무릎 들고 회전
         (74, P(h=(0, 0, .03), hr=(-4, -30, 0), cr=(-4, -14, 0), nr=(-8, 10, 0), al=(.22, .05, .22), ar=(.24, .02, -.14),
                fl=(.09, .16, .2), fr=(.07, 0, .055), tl=(25, 0, 0), tr=(0, 40, 0), el=(.6, -.6, -.4), er=(.6, -.6, -.4))),
         (84, P(h=(0, 0, -.03), hr=(0, -78, 0), cr=(0, 0, 0), nr=(-14, 8, 0), al=(-.02, .16, -.13), ar=(.08, -.14, -.22),
                fl=(.04, .04, .055), fr=(.07, -.04, .055), tl=(0, -72, 0), tr=(0, 76, 0), el=(1, .1, -.1), er=(.5, -1, 0))),
         (138, P(h=(0, 0, -.03), hr=(0, -78, 0), cr=(0, 0, 0), nr=(-14, 8, 0), al=(-.02, .16, -.13), ar=(.08, -.14, -.22),
                 fl=(.04, .04, .055), fr=(.07, -.04, .055))),
         # 런지 펀치
         (146, P(h=(-.06, 0, -.13), hr=(6, -82, 0), cr=(4, 12, 0), nr=(-8, 20, 0), al=(.0, .3, .05), ar=(.08, -.12, -.1),
                 fl=(-.24, .02, .055), fr=(.3, -.02, .055), tl=(0, -78, 0), tr=(0, 50, 0))),
         (156, P(h=(-.06, 0, -.125), hr=(6, -82, 0), cr=(4, 12, 0), nr=(-10, 22, 0), al=(.0, .3, .05), ar=(.08, -.12, -.1),
                 fl=(-.24, .02, .055), fr=(.3, -.02, .055), tl=(0, -78, 0), tr=(0, 50, 0))),
         (165, P(h=(0, 0, .03), hr=(0, -30, 0), cr=(-6, 0, 0), nr=(-4, 0, 0), al=(.26, .04, .14), ar=(.26, .04, .14),
                 fl=(.08, .03, .12), fr=(.16, 0, .055), tl=(10, 0, 0), tr=(0, 30, 0)))]

    def mod(q, t):
        if 0 <= t < 50 or t >= 172:               # 박자 타는 어깨 바운스
            add(q, 'h', (0, 0, -.012 * (1 - math.cos(2 * math.pi * t / 10))))
        if 84 <= t <= 140:                        # 배에 손 대고 옆모습 웨이브 (골반 → 가슴 → 머리)
            w = min(1, (t - 84) / 6, (140 - t) / 6); a = 2 * math.pi * (t - 84) / 18
            add(q, 'h', (.055 * w * math.sin(a) * -1, 0, -.015 * w * (1 - math.cos(a))))
            add(q, 'hr', (-15 * w * math.sin(a), 0, 0)); add(q, 'cr', (24 * w * math.sin(a - .9), 0, 0))
            add(q, 'nr', (-12 * w + 20 * w * math.sin(a - 1.9), 0, 0))
        return q
    return 180, k, mod


def hip_thrust():
    """허리가 뒤면 양팔 쭉, 허리가 앞이면 양팔을 접어 뒤로. 네 번마다 방향 전환."""
    k = []
    for i in range(8):
        f = i * 10; y = 48 if i < 4 else -48
        turn = 1.0
        F = dict(fl=(.15, .04 if y < 0 else -.04, .055), fr=(.15, -.04 if y < 0 else .04, .055),
                 tl=(0, 48 if y > 0 else -30, 0), tr=(0, 48 if y < 0 else -30, 0))
        s, c = math.sin(math.radians(y)), math.cos(math.radians(y))
        back = P(h=(-.1 * s, -.1 * c, -.075), hr=(46, y, 0), cr=(-4, 0, 0), nr=(-36, 0, 0),
                 al=(.03, .24, .22), ar=(.03, .24, .22), el=(.6, -.2, -.7), er=(.6, -.2, -.7), **F)
        fwd = P(h=(.115 * s, .115 * c, -.05), hr=(-34, y, 0), cr=(14, 0, 0), nr=(8, 0, 0),
                al=(.07, -.12, -.1), ar=(.07, -.12, -.1), el=(.25, -1, .15), er=(.25, -1, .15), **F)
        k += [(f, back), (f + 2, back), (f + 5, fwd), (f + 7, fwd)]
    return 80, k


def headspin():
    """손 짚고 물구나무 → 머리로 서서 점점 빨라지는 회전 → 다리 모아 최고속 → 착지."""
    G = dict(gl=(.2, .17, .105), gr=(.2, .17, .105))
    inv = .408
    k = [(0, P(h=(0, 0, -.04), hr=(0, 0, 0), nr=(0, 0, 0), wu=0, wgl=0, wgr=0, al=(.2, .1, .2), ar=(.2, .1, .2))),
         (9, P(h=(0, -.03, -.19), hr=(55, 0, 0), cr=(18, 0, 0), nr=(-10, 0, 0), wgl=1, wgr=1, wu=0,
               fl=(.1, -.03, .055), fr=(.1, -.03, .055), **G)),
         (15, P(h=(0, 0, .13), hr=(125, 0, 0), cr=(12, 0, 0), nr=(18, 0, 0), wgl=1, wgr=1, wu=1,
                ul=(.05, .16, -.12), ur=(.05, .02, -.28), **G)),
         (24, P(h=(0, 0, inv), hr=(180, 0, 0), cr=(0, 0, 0), nr=(0, 0, 0), wgl=1, wgr=1, wu=1,
                ul=(.2, 0, -.19), ur=(.2, 0, -.19), **G)),
         (32, P(wgl=0, wgr=0, al=(.3, .02, .06), ar=(.3, .02, .06), ul=(.27, 0, -.08), ur=(.27, 0, -.08))),
         (70, P(ul=(.27, 0, -.08), ur=(.27, 0, -.08), al=(.3, .02, .06), ar=(.3, .02, .06))),
         (80, P(ul=(-.05, .03, -.28), ur=(-.05, .03, -.28), al=(-.06, .16, -.08), ar=(-.06, .19, -.12))),   # 모으면 가속
         (106, P(ul=(-.05, .03, -.28), ur=(-.05, .03, -.28), al=(-.06, .16, -.08), ar=(-.06, .19, -.12), wgl=0, wgr=0)),
         (116, P(ul=(.27, 0, -.08), ur=(.27, 0, -.08), al=(.3, .02, .06), ar=(.3, .02, .06), wgl=0, wgr=0)),
         (123, P(h=(0, 0, inv), hr=(180, 0, 0), cr=(0, 0, 0), nr=(0, 0, 0), wgl=1, wgr=1, wu=1, ul=(.1, .1, -.2), ur=(.1, .1, -.2), **G)),
         (131, P(h=(0, 0, .12), hr=(110, 0, 0), cr=(12, 0, 0), nr=(14, 0, 0), wgl=1, wgr=1, wu=1, ul=(.06, .16, -.16), ur=(.06, .16, -.16), **G)),
         (138, P(h=(0, -.03, -.18), hr=(35, 0, 0), cr=(8, 0, 0), nr=(-20, 0, 0), wgl=.3, wgr=.3, wu=0, fl=(.12, 0, .055), fr=(.12, 0, .055), **G)),
         (145, P(h=(0, 0, .02), hr=(-8, 0, 0), cr=(-8, 0, 0), nr=(-8, 0, 0), wgl=0, wgr=0, wu=0, al=(.22, .04, .24), ar=(.22, .04, .24),
                 fl=(.12, 0, .055), fr=(.12, 0, .055)))]
    T = np.arange(0, 151); v = np.interp(T, [24, 34, 70, 80, 106, 122], [0, 13, 15, 30, 30, 0]); A = np.concatenate([[0], np.cumsum((v[1:] + v[:-1]) / 2)])
    A *= 360 * round(A[-1] / 360) / A[-1]

    def mod(q, t):
        a = np.interp(t, T, A)
        if 24 <= t <= 123:
            w = min(1, (t - 24) / 8, (123 - t) / 8)
            q['hr'] = (q['hr'][0] + 4 * w * math.sin(t * .37), a, 4 * w * math.cos(t * .37))   # 팽이처럼 살짝 흔들
        return q
    return 150, k, mod


def dolphin():
    """배 깔고 꼬리(두 다리)와 지느러미(두 팔) 파닥파닥, 마지막에 튀어 올라 첨벙.
    꼬리가 보이도록 비스듬히 엎드린다."""
    base = P(h=(0, 0, -.225), hr=(84, -62, 0), cr=(-14, 0, 0), nr=(-52, 0, 0), wu=1, ul=(-.045, -.02, -.285), ur=(-.045, -.02, -.285),
             kl=(0, 1, 0), kr=(0, 1, 0), al=(.27, .02, -.06), ar=(.27, .02, -.06), el=(.2, -1, 0), er=(.2, -1, 0), tl=(50, 0, 0), tr=(50, 0, 0))
    k = [(0, base), (56, base),
         (62, P(h=(0, -.03, -.235), hr=(80, -62, 0), cr=(8, 0, 0), nr=(-30, 0, 0), ul=(-.045, .1, -.24), ur=(-.045, .1, -.24), al=(.2, .1, .1), ar=(.2, .1, .1))),
         (70, P(h=(0, 0, .28), hr=(48, -62, 0), cr=(-24, 0, 0), nr=(-30, 0, 0), ul=(-.045, -.13, -.24), ur=(-.045, -.13, -.24), al=(.18, -.12, -.2), ar=(.18, -.12, -.2))),
         (76, P(h=(0, 0, .27), hr=(100, -62, 0), cr=(10, 0, 0), nr=(-34, 0, 0), ul=(-.045, -.04, -.28), ur=(-.045, -.04, -.28), al=(.27, -.04, -.08), ar=(.27, -.04, -.08))),
         (83, P(h=(0, 0, -.225), hr=(88, -62, 0), cr=(-8, 0, 0), nr=(-46, 0, 0), ul=(-.045, -.15, -.22), ur=(-.045, -.15, -.22), al=(.28, .06, .0), ar=(.28, .06, .0)))]

    def mod(q, t):
        if t < 58:
            w = min(1, t / 4, (58 - t) / 5); a = 2 * math.pi * t / 8
            s = math.sin(a)
            add(q, 'ul', (0, w * (-.075 - .085 * s), .02 * w)); add(q, 'ur', (0, w * (-.075 - .085 * s), .02 * w))   # 꼬리
            add(q, 'cr', (-13 * w * math.sin(a - 2.4), 0, 0)); add(q, 'nr', (8 * w * math.sin(a - 2.4), 0, 0))         # 몸통 웨이브
            add(q, 'al', (-.02 * w, .11 * w * math.sin(a + 1), 0)); add(q, 'ar', (-.02 * w, .11 * w * math.sin(a + 1), 0))  # 지느러미
            add(q, 'h', (0, 0, .018 * w * (1 + math.sin(a + .6))))
        return q
    return 90, k, mod


def kungfu_cat():
    """고양이 쿵푸 밈: 앞발로 크게 원을 그리다 한 발을 들고 뜸... 번개 내려치기. 좌우 한 번씩."""
    S = dict(fl=(.19, 0, .055), fr=(.19, 0, .055), tl=(0, 30, 0), tr=(0, 30, 0), kl=(.7, 1, 0), kr=(.7, 1, 0))

    def half(o, m):
        g = (lambda p: mir(p)) if m else (lambda p: p)
        hold = P(h=(-.04, -.03, -.1), hr=(-4, -10, -3), cr=(-4, -16, -4), nr=(4, 18, 9), al=(.02, .22, -.06), ar=(.13, .02, .27), er=(1, -.3, -.2))
        chop = P(h=(.03, .06, -.145), hr=(16, 14, 0), cr=(14, 22, 4), nr=(-16, -26, -4), al=(.1, -.1, -.14), ar=(-.05, .3, -.08), er=(.7, 0, -.6))
        rec = P(h=(.03, .05, -.13), hr=(13, 12, 0), cr=(11, 18, 3), nr=(-12, -22, -4), al=(.1, -.1, -.14), ar=(-.05, .29, -.05))
        return [(o + 40, g(hold)), (o + 56, g(hold)), (o + 59, g(chop)), (o + 62, g(rec)), (o + 70, g(rec))]
    ready = P(h=(0, 0, -.085), hr=(4, 0, 0), cr=(2, 0, 0), nr=(0, 0, 0), al=(-.02, .2, .0), ar=(-.02, .2, .0), el=(.8, -.2, -.6), er=(.8, -.2, -.6), **S)
    k = [(0, ready), (33, ready)] + half(0, False) + [(78, ready), (108, ready)] + half(75, True)

    def mod(q, t):
        for o, d in ((0, 1), (75, -1)):
            u = t - o
            if 0 <= u <= 42:                      # 태극 원 두 바퀴 (엇갈린 큰 원, 몸도 따라 흐른다)
                w = min(1, u / 6, (42 - u) / 9); a = d * 2 * math.pi * u / 20
                add(q, 'al', (.1 * w * math.cos(a), .02 * w, .15 * w * math.sin(a)))
                add(q, 'ar', (.1 * w * math.cos(a + 2.4), .02 * w, .15 * w * math.sin(a + 2.4)))
                add(q, 'h', (.045 * w * math.sin(a), 0, -.012 * w * math.cos(2 * a)))
                add(q, 'cr', (0, 12 * w * math.sin(a), 0)); add(q, 'nr', (0, -9 * w * math.sin(a), 7 * w * math.sin(a)))
            if 44 <= u <= 56:                     # 뜸 들이는 떨림
                add(q, 'ar', (0, 0, .006 * math.sin(u * 2.6)))
        return q
    return 150, k, mod


def sigma_face():
    """Sigma Face: 얼굴이 바뀌고 → 검지로 뺨에서 턱 끝까지 훑고 → 쉿. 반복하지 않는다."""
    J = P(h=(0, -.01, -.03), hr=(-4, 34, 0), cr=(-5, 8, 0), nr=(-9, 6, -4), al=(-.1, .13, -.17), el=(.9, -.3, -.4), er=(.9, -.2, -.6),
          sr=(-.03, .06, .01), wjr=1, fl=(.13, -.03, .055), fr=(.13, .05, .055), tl=(0, 34, 0), tr=(0, 0, 0))
    S = P(h=(0, .035, -.045), hr=(5, 14, 0), cr=(6, 18, 0), nr=(4, -28, 8), al=(-.08, .12, -.19), el=(.9, -.3, -.4), er=(.9, -.1, -.5),
          sr=(-.04, .075, .03), wjr=1, jr=(.012, .352, .095), pr=(-.3, -.06, .95), fl=(.13, 0, .055), fr=(.13, 0, .055), tl=(0, 16, 0), tr=(0, 16, 0))
    k = [(0, P(h=(0, 0, -.02), wjr=0, jr=(.235, .0, .115), pr=(-.15, -.45, .88), sr=(0, 0, 0))),
         (7, P(h=(0, -.01, -.085), hr=(12, 0, 0), cr=(14, 0, 0), nr=(22, 0, 0), al=(.13, -.07, -.27), ar=(.13, -.07, -.27))),
         (14, P(h=(0, .01, .0), hr=(-6, 0, 0), cr=(-10, 0, 0), nr=(-14, 0, 0), al=(.16, -.03, -.25), ar=(.16, -.03, -.25), wjr=0)),
         (24, P(h=(0, 0, -.015), hr=(-4, 0, 0), cr=(-6, 0, 0), nr=(-10, 0, 0), al=(.14, 0, -.26), ar=(.14, 0, -.26), wjr=0, sr=(0, 0, 0))),
         (36, J), (42, P(jr=(.235, .0, .115), pr=(-.15, -.45, .88))),
         (54, P(jr=(.212, .045, .01), pr=(-.2, -.4, .88))),
         (66, P(jr=(.172, .12, -.035), pr=(-.3, -.25, .9), nr=(-12, 8, -6))),
         (78, P(jr=(.112, .205, -.078), pr=(-.4, -.05, .9))),
         (88, P(jr=(.012, .355, -.09), pr=(-.55, .1, .82), **{c: J[c] for c in ('h', 'hr', 'cr', 'sr', 'wjr', 'fl', 'fr', 'tl', 'tr')}, nr=(-17, 8, -7))),
         (95, P(jr=(.012, .355, -.09), pr=(-.55, .1, .82), nr=(-17, 8, -7))),
         # 턱 끝에서 손가락을 튕겨 떼고 정면으로
         (100, P(h=(0, .01, .0), hr=(-2, 24, 0), cr=(-4, 6, 0), nr=(-18, 4, -4), jr=(.03, .43, -.05), pr=(-.5, .35, .8))),
         (108, S), (114, P(h=(0, .025, -.035), nr=(1, -28, 6))),
         (138, P(h=(0, .045, -.05), hr=(7, 14, 0), cr=(8, 18, 0), nr=(8, -30, 10), al=(-.08, .12, -.19), wjr=1, sr=(-.04, .075, .03),
                 jr=(.012, .352, .095), pr=(-.3, -.06, .95), **{c: S[c] for c in ('fl', 'fr', 'tl', 'tr')})),
         # 얼굴이 줄어드는 동안 움츠렸다가 원래 얼굴이 튀어나오며 선다
         (147, P(h=(0, 0, -.075), hr=(9, 0, 0), cr=(10, 0, 0), nr=(16, 0, 0), al=(.12, .0, -.27), ar=(.12, .0, -.27), wjr=0, sr=(0, 0, 0))),
         (154, P(h=(0, 0, .0), hr=(-4, 0, 0), cr=(-5, 0, 0), nr=(-8, 0, 0), al=(.15, 0, -.25), ar=(.15, 0, -.25)))]
    return 162, k


def plank_groove():
    """Drop onto the forearms, rock and tuck alternate legs, then hit two kneeling rebounds."""
    stand = P(h=(0, 0, -.02), hr=(0, 0, 0), cr=(0, 0, 0), nr=(0, 0, 0), heading=0,
              al=(.13, .025, -.25), ar=(.13, .025, -.25), wgl=0, wgr=0,
              fl=(.115, .04, .055), fr=(.115, .01, .055), tl=(0, 12, 0), tr=(0, 12, 0),
              kl=(.25, 1, 0), kr=(.25, 1, 0))
    brace = P(h=(0, -.095, -.222), hr=(74, 0, 0), cr=(3, 0, 0), nr=(-52, -8, 0), heading=-58,
              gl=(.112, .337, .067), gr=(.112, .337, .067), wgl=1, wgr=1,
              el=(.18, 1, -.08), er=(.18, 1, -.08),
              fl=(.126, -.355, .073), fr=(.126, -.355, .073), tl=(56, 9, 0), tr=(56, 9, 0),
              kl=(.22, 1, -.5), kr=(.22, 1, -.5))
    # Six pike beats. Keep the shoulder over the elbow by solving the torso angle
    # from the hip height, then tuck the knee on alternating accents.
    def plank_pose(height, side):
        shoulder_height = .237
        pitch = math.degrees(math.acos((shoulder_height - height) / .266))
        forward = .152 - .266 * math.sin(math.radians(pitch))
        pose = dict(brace, **P(h=(0, forward, height - .357), hr=(pitch, 0, 0), cr=(0, 0, 0),
                               nr=(-pitch + 9, 10, 0), gl=(.112, .31, .077), gr=(.112, .31, .077),
                               fl=(.126, -.303, .137), fr=(.126, -.303, .137),
                               kl=(.9, .22, -.3), kr=(.9, .22, -.3)))
        if side:
            pose.update(P(fl=(.18, -.254, .175), tl=(64, 20, -8), kl=(1, .32, -.4)))
            if side < 0:
                pose = mir(pose)
                pose['nr'] = (-pitch + 9, 10, 0)
        return pose

    low = plank_pose(.148, 0)
    pulses = [(20, low)]
    for i, height in enumerate((.337, .352, .322, .353, .345, .367)):
        beat = 20 + 9 * i
        peak = plank_pose(height, 1 if i % 2 == 0 else -1)
        pulses.extend([(beat + 5, peak), (beat + 9, low)])
    kneel = P(h=(0, -.148, -.205), hr=(18, 0, 0), cr=(8, 0, 0), nr=(-15, 4, 0), heading=-32, wgl=0, wgr=0,
              al=(.025, .10, -.16), ar=(.025, .10, -.16), el=(.85, -.25, -.46), er=(.85, -.25, -.46),
              fl=(.125, -.172, .073), fr=(.125, -.172, .073), tl=(170, 0, 0), tr=(170, 0, 0),
              kl=(.36, .87, -.76), kr=(.36, .87, -.76))
    rebound = dict(kneel, **P(h=(0, -.014, -.135), hr=(-10, 0, 0), cr=(-4, 5, 0), nr=(21, -5, 6),
                                al=(.058, .085, -.13), ar=(.058, .085, -.13)))
    return 132, [
        (0, stand), (5, dict(stand, **P(h=(0, -.045, -.086), hr=(16, 0, 0), cr=(13, 0, 0)))),
        (13, dict(brace, **P(h=(0, -.085, -.183), hr=(60, 0, 0), wgl=.75, wgr=.75))),
        *pulses,
        (81, dict(brace, **P(h=(0, -.07, -.243), hr=(50, 0, 0), cr=(17, 0, 0),
                             fl=(.16, -.23, .058), fr=(.16, -.23, .058)))),
        (88, kneel), (94, rebound), (99, kneel), (105, rebound), (110, kneel),
        (117, dict(stand, **P(h=(0, .035, -.143), hr=(22, 0, 0), cr=(-10, 0, 0), heading=-14,
                             fl=(.14, .075, .055), fr=(.13, -.06, .065)))),
        (126, stand)
    ]


DANCES = dict(TakeTheL=take_the_l, SixSeven=six_seven, Breakdance=breakdance, Twerk=twerk, BadChallenge=bad_challenge,
              HipThrust=hip_thrust, Headspin=headspin, Dolphin=dolphin, KungFuCat=kungfu_cat,
              SigmaFace=sigma_face, PlankGroove=plank_groove)


# 바닥에 붙어 있어야 하는 구간 (True면 최저점을 정확히 바닥에 맞춘다)
FLOOR = dict(Breakdance=lambda t: 100 < t < 132, Headspin=lambda t: 26 < t < 122, Dolphin=lambda t: t < 59 or t > 84,
             PlankGroove=lambda t: 17 <= t <= 111)


def build(names=None):
    rig = bpy.data.objects['Rig']; bpy.context.scene.render.fps = 30; acts = []
    for n, f in DANCES.items():
        if names and n not in names: continue
        r = f(); args = (r[0], r[1], r[2] if len(r) > 2 else None); lift = None
        for _ in range(3 if n in FLOOR else 0):   # 바닥 동작: 메시 최저점을 재서 뚫린 만큼 골반을 올린다
            tmp = bake(rig, n, *args, lift); z = np.array(ground_report([tmp])[n][:-1]); bpy.data.actions.remove(tmp)
            snap = np.array([FLOOR[n](t) for t in range(r[0])])
            need = np.where(snap, -z, np.maximum(0, -z)); lift = need if lift is None else lift + need
        if lift is not None:
            pad = np.maximum.reduce([np.roll(lift, i) for i in (-1, 0, 1)]) if n != 'Dolphin' else lift
            lift = (np.roll(pad, 1) + 2 * pad + np.roll(pad, -1)) / 4
        acts.append(bake(rig, n, *args, lift))
    return acts


def ground_report(acts):
    """프레임별 메시 최저점. 바닥을 뚫거나 뜬 프레임을 찾는다."""
    sc = bpy.context.scene; rig = bpy.data.objects['Rig']; ob = bpy.data.objects['Player']; out = {}
    for a in acts:
        rig.animation_data.action = a; rig.animation_data.action_slot = a.slots[0]; z = []
        for f in range(1, int(a.frame_range[1]) + 1):
            sc.frame_set(f); ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.data
            co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co); z.append(float(co.reshape(-1, 3)[:, 2].min()))
        out[a.name] = z
    return out


def export(path, acts):
    rig = bpy.data.objects['Rig']
    for a in list(bpy.data.actions):
        if a not in acts: bpy.data.actions.remove(a)
    bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE'}, apply_scale_options='FBX_SCALE_ALL',
                             add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0)


if __name__ == '__main__':
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    if argv[:1] == ['--clip']:
        name, output = argv[1:]
        export(output, build({name}))
        sys.exit(0)
    acts = build(set(DANCES) - {'PlankGroove'})
    export(argv[0] if argv else '//../BoardPlayer_Dances.fbx', acts)
    if len(argv) > 1: bpy.ops.wm.save_as_mainfile(filepath=argv[1])

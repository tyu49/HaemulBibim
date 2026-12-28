# 갈림길 정리: 길이 만나는 곳에서 연석, 난간, 차선, 돌이 상대 길을 가로지르지 않게 자르고 지형이 길 위로 솟지 않게 누른다.
# era_lib.py 와 build_map.py 가 exec 로 불러 쓴다. 난수는 쓰지 않아서 건물 배치가 바뀌지 않는다.
# ROAD_STYLE = {길 종류: (우선순위, 바닥 반폭, 연석 폭, 연석 높이, 바닥색, 연석색)}. 우선순위가 높은 길이 위로 지나간다.
from mathutils.bvhtree import BVHTree
CUR = None      # 지금 그리는 길: (이름, 낮춘 샘플 배열)
RD = None
def road_setup():
    global RD, RN
    RD = np.array([(r[0], r[1], r[2], r[3], r[4], ROAD_STYLE[r[5]][1], ROAD_STYLE[r[5]][2]) for R in routes.values() for r in R]); RN = np.array([n for n, R in routes.items() for _ in R])
SINK = None      # (이름, x, z) → 다른 도로 모델 밑으로 숨길 구간인가
PLAZA = None     # (x, z, 반지름). 광장 안에서는 난간과 연석을 그리지 않는다
def covered(x, z, y, skip=None, extra=0.):   # 다른 길의 바닥 위인가
    if PLAZA and math.hypot(x - PLAZA[0], z - PLAZA[1]) < PLAZA[2]: return True
    ox, oz = x - RD[:, 0], z - RD[:, 2]; al = np.abs(ox * RD[:, 3] + oz * RD[:, 4]); la = np.abs(ox * RD[:, 4] - oz * RD[:, 3])
    return bool(np.any((al < .24) & (la < RD[:, 5] + RD[:, 6] / 2 + extra) & (np.abs(RD[:, 1] - y) < .9) & (RN != skip)))
def lowered(name, R):   # 우선순위가 낮은 길은 만나는 쪽 끝을 조금 낮춰 같은 높이에서 겹치지 않게 한다
    L = R[-1][6]; out = []
    def rank(end):
        x, z = R[end][0], R[end][2]; mine = ROAD_STYLE[R[end][5]][0]
        near = {ROAD_STYLE[q[e][5]][0] for n, q in routes.items() for e in (0, -1) if math.hypot(q[e][0] - x, q[e][2] - z) < .3}
        return len([p for p in near if p > mine])
    a, b = rank(0), rank(-1)
    for r in R: out.append([r[0], r[1] - .05 * (a * (1 - sm(5, 9, r[6])) + b * (1 - sm(5, 9, L - r[6])))] + list(r[2:]))
    for k, seq in ((a, out), (b, out[::-1])):   # 큰길 위에 있는 동안은 올라가지 않고, 벗어난 뒤부터 경사가 시작된다
        if not k: continue
        base = seq[0][1]; last = 0
        for r in seq:
            if abs(r[6] - seq[0][6]) > 6: break
            if covered(r[0], r[2], base, name, -.1): last = abs(r[6] - seq[0][6])
        for r in seq: r[1] = min(r[1], base + .75 * max(0, abs(r[6] - seq[0][6]) - last)) if abs(r[6] - seq[0][6]) < last + 3 else r[1]
    if SINK: out = [r[:1] + [r[1] - .4 * (1 if SINK(name, r[0], r[2]) else 0)] + r[2:] for r in out]
    return [tuple(r) for r in out]
_strip = strip
def strip(m, R, o0, o1, y0, y1, c, top=None):
    if CUR is None or o0 < 0 < o1: return raw_strip(m, R, o0, o1, y0, y1, c, top)
    o = (o0 + o1) / 2; hid = lambda r: covered(r[0] + r[4] * o, r[2] - r[3] * o, r[1], CUR[0])
    def cut(a, b):   # a 는 보이고 b 는 가려진다. 경계를 찾는다
        for _ in range(7):
            k = tuple((p + q) / 2 if not isinstance(p, str) else p for p, q in zip(a, b)); a, b = (a, k) if hid(k) else (k, b)
        return a
    run = []; H_ = [hid(r) for r in R]
    for i, r in enumerate(R):
        if not H_[i]:
            if not run and i and H_[i - 1]: run.append(cut(r, R[i - 1]))
            run.append(r)
        if run and (H_[i] or i == len(R) - 1):
            if H_[i]: run.append(cut(R[i - 1], r))
            if len(run) > 1 and run[-1][6] - run[0][6] > .25: raw_strip(m, run, o0, o1, y0, y1, c, top)
            run = []
def raw_strip(*a):
    global CUR
    keep, CUR = CUR, None; _strip(*a); CUR = keep
_solid = M.solid
def solid(s, vs, fs):
    if CUR is not None:
        a = np.array(vs); c = a.mean(0); S = CUR[1]; i = int(np.argmin(np.hypot(S[:, 0] - c[0], S[:, 2] - c[2]))); y = S[i, 1]
        if a[:, 1].max() > y + .004 and covered(c[0], c[2], y, CUR[0]): return          # 바닥보다 튀어나온 장식
        if a[:, 1].min() < y - 1.2:                                                       # 아래 길을 막는 기둥
            b = a[a[:, 1] < a[:, 1].min() + .05].mean(0)
            q = np.hypot(RD[:, 0] - b[0], RD[:, 2] - b[2]) < RD[:, 5] + RD[:, 6] + .3
            if np.any(q & (RD[:, 1] < y - 1.2) & (RN != CUR[0])): return
    _solid(s, vs, fs)
M.solid = solid
def drawing(name):   # 이 길을 그리기 시작한다. 낮춘 샘플을 돌려준다
    global CUR
    R = lowered(name, routes[name]); CUR = (name, np.array([r[:3] for r in R])); return R
def hubs(mesh, skip=()):   # 길이 만나는 칸마다 둥근 바닥과, 길이 없는 쪽에만 연석을 두른다
    global CUR
    CUR = None; ends = {}
    for R in routes.values():
        for e in (0, -1): ends.setdefault((round(R[e][0], 1), round(R[e][2], 1)), []).append(R[e])
    for k, E in ends.items():
        if len(E) < 2 or any(math.hypot(k[0] - x, k[1] - z) < .5 for x, z in skip): continue
        r = max(E, key=lambda r: ROAD_STYLE[r[5]][0]); _, w, cw, ch, top, cc = ROAD_STYLE[r[5]]; x, y, z = r[:3]; m = mesh(r[5]); n = 48
        m.cyl(x, y - .25, y, z, w, w, 24, top)
        if not cw: continue
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; h = (a + b) / 2; q = w + cw / 2
            if covered(x + q * math.cos(h), z + q * math.sin(h), y, None, -.03): continue
            P = [(x + p * math.cos(t), z + p * math.sin(t)) for p, t in ((w, a), (w + cw, a), (w + cw, b), (w, b))]; _solid(m, [(px, h_, pz) for h_ in (y - .25, y + ch) for px, pz in P], [((0, 1, 2, 3), cc), ((4, 5, 6, 7), cc)] + [((j, (j + 1) % 4, 4 + (j + 1) % 4, 4 + j), cc) for j in range(4)])
def press(V, F, skip=('stones',)):   # 길 바닥보다 높은 지형 꼭짓점을 누른다
    pts = []
    for n, R in routes.items():
        for r in lowered(n, R):
            if r[5] in skip: continue
            w = ROAD_STYLE[r[5]][1] + ROAD_STYLE[r[5]][2]
            for o in np.linspace(-w, w, 9): pts.append((r[0] + r[4] * o, r[1] - .1, r[2] - r[3] * o))
    V = [list(v) for v in V]
    for it in range(12):
        t = BVHTree.FromPolygons([(x, z, y) for x, y, z in V], F); low = {}; bad = 0
        for x, y, z in pts:
            hit = t.ray_cast(Vector((x, z, 60)), Vector((0, 0, -1)))
            if hit[0] is None or hit[0].z <= y + .01: continue
            if hit[0].z - y > 5: continue   # 길이 땅속을 지나는 곳은 없지만 안전하게 남긴다
            bad += 1
            for i in F[hit[2]]: low[i] = max(low.get(i, 0), hit[0].z - y)
        print('PRESS', it, bad)
        if not bad: break
        for i, d in low.items(): V[i][1] -= d
    return [tuple(v) for v in V]

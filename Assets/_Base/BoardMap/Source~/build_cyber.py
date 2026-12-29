# 사이버시티 맵(마지막). 밤의 네온 도시. 가운데는 에너지 호수와 홀로그램 코어, 북쪽은 계단처럼 솟은 데이터 산.
import os, sys
ERA = 'Cyber'
TOWN_CELLS = '''
8a8fbe e9f4ff 5b5f96 474b80 5f65a0 767db8 454a7e 2a2d58
fff06a 34386e 171a3a 22264f 52f2ff 2f6fe0 b9f8ff 24479c
6b4fc0 8f6fe0 b39af5 d9ccff 7de8e0 2fc7d8 1e7fa8 14606e
ff4fd0 ff8ae6 a3458f d66bb8 ff9a3d f0b8e4 7a2f74 8cff6a
2ee6a8 a56bff ffd0f3 3d8bff fff6c0 4a3a7a 6a58a8 2c2557
20806f 2ba88a 48d6a6 35b89a 1f6f78 24907c 7fe0c0 185a62
c9cdf2 a4a9dc dfe2fb ff4f8b ffc93d 2cc08f 6a70a6 50559a
3e64c8 8e96cf dadffa 5f86e8 a9b0e6 3a2f78 5a45a8 1b1e44'''
ISLAND_CELLS = '''
3d437f 454b8a 363b74 4d5396
2e6f8a 3a86a0 2a5f7c 5a5fa8
6a52b8 7d62cc 5946a0 9378e0
c3b2ff 4a3a90 6fe9ff a56bff'''
TOWN_GLOW = [(1, 0), (0, 1), (4, 1), (6, 1), (0, 3), (1, 3), (4, 3), (7, 3), (0, 4), (1, 4), (3, 4), (4, 4), (3, 6), (4, 6)]
ISLAND_GLOW = [(2, 3), (3, 3)]
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'era_lib.py'), encoding='utf-8').read())
random.seed(2099)
CYAN = T(4, 1); ICE = T(6, 1); MAG = T(0, 3); PINK = T(1, 3); ORANGE = T(4, 3); LIME = T(7, 3); MINT = T(0, 4); PURP = T(1, 4); BLUE = T(3, 4); LEMON = T(0, 1); NEON = [CYAN, MAG, LIME, ORANGE, PURP]
NAVY = T(1, 1); PLUM = T(5, 7); VIO = T(0, 2); VIO2 = T(1, 2); LAV = T(2, 2); LAV2 = T(3, 2); WINE = T(2, 3); ROSE = T(3, 3); AZURE = T(0, 7); AZURE2 = T(3, 7); PALE = T(0, 6); PALE2 = T(1, 6); INK = T(7, 7)
XC, XM, XL, XP, XB, XW = X(4, 1), X(0, 3), X(7, 3), X(1, 4), X(3, 4), X(6, 1)

# ---------- 길 ----------
S0 = (0, -28.8); J1 = (18, -25); J2 = (57, 4); J3 = (16, 24); J4 = (-22, 22); J5 = (-56, 1); K = (-18, -17); J6 = (-13, -28.6); Q = (7.8, 4); CY = 1.2
route('A', 'S', 'J1', [S0 + (.2,), (8, -28.2, .1), (13, -26.6, 0), J1], 'road', 'city')
route('B1', 'J1', 'J2', [J1, (30, -33), (46, -30.5), (59, -20), (63, -7), J2], 'road', 'city')
route('B2', 'J1', 'J2', [J1, (22, -15, 3), (32, -9, 5.4), (44, -7.5, 5.4), (52, -2.5, 2.6), J2], 'sky', 'city')
route('C1', 'J2', 'J3', [J2, (63, 13), (55, 23), (44, 29.5), (31, 30), (21.5, 27), J3], 'road', 'east')
route('C2', 'J2', 'Q', [J2, (46, 6), (34, 5, .5), (26, 4, 1), (16, 4, CY), Q + (CY,)], 'plaza', 'core', {3: 'bridge', 4: 'bridge'})
route('Q1', 'Q', 'J5', [Q + (CY,), (5.5, 9.5, CY), (0, 11.8, CY), (-5.9, 9.3, CY), (-10.2, 4.8, CY), (-17, 3, CY), (-27, 4, .6), (-41, 4), (-50, 1.6), J5], 'plaza', 'core', {4: 'bridge', 5: 'bridge'})
route('Q2', 'Q', 'K', [Q + (CY,), (5.6, -1.4, CY), (1, -3.8, CY), (-5, -8, 1), (-10.5, -13, .4), K], 'plaza', 'core', {2: 'bridge', 3: 'bridge'})
route('D1', 'J3', 'J4', [J3, (15, 29, 2.6), (6, 31.5, 5.6), (-8, 31.5, 5.6), (-18, 29, 2.8), J4], 'data', 'hill')
route('D2', 'J3', 'J4', [J3, (6, 21.7), (-9, 21.7), J4], 'plaza', 'hill')
route('E1', 'J4', 'J5', [J4, (-32, 28), (-46, 27), (-57, 18), (-62, 9), J5], 'road', 'west')
route('E2', 'J4', 'J5', [J4, (-29.5, 15.5), (-39, 13.6), (-49, 11.4), (-54.3, 6.6), J5], 'plaza', 'west')
route('F1', 'J5', 'J6', [J5, (-64, -8), (-59, -20), (-45, -29.5), (-29, -32.6), J6], 'road', 'south')
route('F2', 'J5', 'K', [J5, (-47, -7), (-38, -13), (-28, -12.6), K], 'road', 'south')
route('G1', 'K', 'J6', [K, (-15.6, -23), J6], 'plaza', 'south')
route('G2', 'J6', 'S', [J6, (-7, -28.7, .1), S0 + (.2,)], 'road', 'city')
rail_loop(); freeze(); avoid += [(S0[0], S0[1], 7.4), (0, 4, 10.4)]

# ---------- 지형 ----------
def water(x, z): return max((math.hypot(x / 27, (z - 4) / 15) - 1) * 15, 10.2 - math.hypot(x, z - 4))
PEAKS = [(-2, 37, 25, 13, 8.4), (24, 38, 11, 6.5, 6.2), (-43, 34, 7, 5, 3.4), (66, 27, 6, 7, 5), (-68, 17, 5, 9, 4.4)]
def raw(x, z):
    if math.hypot(x, z - 4) < 11: return G + CY
    h = G
    for px, pz, rx, rz, ph in PEAKS:   # 층층이 깎인 데이터 산
        d = max(abs(x - px) / rx * .92, math.hypot((x - px) / rx, (z - pz) / rz)) * (1 + .06 * nz(x * 1.5, z * 1.5))
        if d < 1: h = max(h, G + 1.4 * math.floor(ph * (1 - d) ** .8 * 1.25 / 1.4))
    return h
def ground_color(x, y, z, up):
    if y < WY - .05 and water(x, z) < 1.4: return I(1, 1) if y < 1.2 else I(0, 1)
    if water(x, z) < 1.2 and up < .9: return pick([I(0, 1), I(2, 1)])
    if y > G + .7 and water(x, z) > 2: return pick([I(0, 2), I(2, 2), I(1, 2)]) if up < .8 else (pick([I(2, 3), I(3, 3)]) if rnd() < .035 else pick([I(3, 2), I(1, 2), I(0, 3)]))
    if ell(x, z) > .86: return pick([I(0, 1), I(2, 1), I(1, 1)])
    if water(x, z) < 3.2: return pick([I(3, 1), I(3, 0)])
    return pick([I(0, 0), I(1, 0), I(2, 0), I(1, 0), I(3, 0)])
ROAD_STYLE = {'road': (3, 1.5, .3, .13, ASPH, CYAN), 'plaza': (2, 1.42, .22, .12, T(4, 5), MAG), 'bridge': (2, 1.42, .22, .16, PLUM, CYAN), 'data': (1, 1.38, .2, .12, VIO, LIME), 'sky': (0, 1.4, .24, .14, T(6, 7), PURP)}
terrain()

def p_road(m, s):   # 네온 연석과 가운데 빛 점선
    strip(m, s, -1.5, 1.5, -.25, 0, ASPH)
    for a in (-1, 1): strip(m, s, *sorted((a * 1.5, a * 1.66)), -.25, .13, CYAN); strip(m, s, *sorted((a * 1.66, a * 1.92)), -.25, .08, KERB)
    for r in every(s, 1.75): obox(m, r[0], r[1] + .005, r[2], r[3], r[4], .12, .02, .7, LEMON)
def p_plaza(m, s):
    strip(m, s, -1.42, 1.42, -.25, 0, T(6, 2), T(4, 5))
    for a in (-1, 1): strip(m, s, *sorted((a * 1.42, a * 1.56)), -.25, .12, MAG); strip(m, s, *sorted((a * 1.56, a * 1.76)), -.25, .07, LAV)
    for r in every(s, 1.2): obox(m, r[0], r[1] + .005, r[2], r[3], r[4], 2.5, .02, .1, T(7, 5))
def p_bridge(m, s):   # 물 위에 뜬 빛의 다리
    strip(m, s, -1.42, 1.42, -.22, 0, PLUM)
    for a in (-1, 1): strip(m, s, *sorted((a * 1.42, a * 1.66)), -.3, .16, WHITE); strip(m, s, *sorted((a * 1.48, a * 1.6)), .16, .24, CYAN); strip(m, s, *sorted((a * 1.52, a * 1.56)), .24, .8, XC)
    for r in every(s, 1.4): obox(m, r[0], r[1] + .005, r[2], r[3], r[4], 2.3, .02, .16, PURP)
    for r in every(s, 4): m.cyl(r[0], r[1] - .95, r[1] - .22, r[2], .25, .9, 6, STEEL); m.cyl(r[0], r[1] - 1.05, r[1] - .95, r[2], .5, .5, 6, CYAN)
def p_data(m, s):
    strip(m, s, -1.38, 1.38, -.4, 0, PLUM, VIO)
    for a in (-1, 1): strip(m, s, *sorted((a * 1.38, a * 1.58)), -.4, .12, LIME)
    for r in every(s, .8): obox(m, r[0], r[1] + .005, r[2], r[3], r[4], 2.6, .02, .34, VIO2)
def p_sky(m, s):   # 유리관 공중 보행로. 위쪽은 열려 있어 말이 가려지지 않는다
    strip(m, s, -1.4, 1.4, -.35, 0, T(5, 7), T(6, 7))
    for a in (-1, 1): strip(m, s, *sorted((a * 1.4, a * 1.64)), -.45, .14, WHITE); strip(m, s, *sorted((a * 1.5, a * 1.55)), .14, .75, XP); strip(m, s, *sorted((a * 1.46, a * 1.6)), .75, .84, PURP); strip(m, s, *sorted((a * 1.0, a * 1.1)), .0, .02, PURP)
    for r in every(s, 6):
        g = H(r[0], r[2])
        if r[1] - g > 1.5: m.cyl(r[0], g - .3, r[1] - 1.1, r[2], .5, .22, 6, WHITE); m.cyl(r[0], r[1] - 1.1, r[1] - .4, r[2], .22, 1.2, 6, WHITE); m.cyl(r[0], g + .3, g + .5, r[2], .56, .56, 6, PURP)
build_paths({'road': ('Road', p_road), 'plaza': ('Neon', p_plaza), 'bridge': ('LightBridge', p_bridge), 'data': ('Data', p_data), 'sky': ('Skywalk', p_sky)})

def hring(m, x, y, z, r, t, h, n, c, a0=0, a1=360, side=None):   # 수평 고리
    for i in range(n):
        p, q = [math.radians(a0 + (a1 - a0) * (i + e) / n) for e in (0, 1)]
        P = [(x + k * math.cos(t_), z + k * math.sin(t_)) for k, t_ in ((r - t / 2, p), (r + t / 2, p), (r + t / 2, q), (r - t / 2, q))]
        m.solid([(a, y_, b) for y_ in (y, y + h) for a, b in P], [((0, 1, 2, 3), c), ((4, 5, 6, 7), c)] + [((j, (j + 1) % 4, 4 + (j + 1) % 4, 4 + j), side or c) for j in range(4)])
def vring(m, x, y, z, r, t, w, n, c, tilt=0):   # 정면(+z)을 보는 고리
    P = lambda k, a, d: (x + k * math.cos(a), y + k * math.sin(a) * math.cos(tilt) - d * math.sin(tilt), z + d * math.cos(tilt) + k * math.sin(a) * math.sin(tilt))
    for i in range(n):
        p, q = [2 * math.pi * (i + e) / n for e in (0, 1)]; vs = [P(k, a, d) for d in (-w / 2, w / 2) for k, a in ((r - t / 2, p), (r + t / 2, p), (r + t / 2, q), (r - t / 2, q))]
        m.solid(vs, [((0, 1, 2, 3), c), ((4, 5, 6, 7), c)] + [((j, (j + 1) % 4, 4 + (j + 1) % 4, 4 + j), c) for j in range(4)])
def gem(m, x, y, z, r, h, c, n=6, k=.35): m.cyl(x, y, y + h * k, z, .02, r, n, c); m.cyl(x, y + h * k, y + h, z, r, .02, n, c)

# 자기부상 선로: 한 줄기 레일과 일정 간격의 빛 고리
LIFT = 3.4; rail[:] = [(x, y + LIFT, z) for x, y, z in rail]
m = M('Path_Maglev'); n = len(rail); R = []
for i in range(n + 1): a, b, c = rail[(i - 1) % n], rail[i % n], rail[(i + 1) % n]; d = np.array([c[0] - a[0], c[2] - a[2]]); d /= np.linalg.norm(d); R.append((*b, d[0], d[1], 'rail', i * 1.5))
raw_strip(m, R, -.5, .5, -.45, 0, WHITE); [raw_strip(m, R, *sorted((a * .5, a * .6)), -.32, -.12, CYAN) for a in (-1, 1)]; raw_strip(m, R, -.1, .1, 0, .12, STEEL)
for i, r in enumerate(R[:-1:10]):
    g = H(r[0], r[2]); m.cyl(r[0], g - .4, r[1] - .4, r[2], .42, .2, 6, STONE); m.cyl(r[0], g + .5, g + .66, r[2], .46, .46, 6, NEON[i % 5])
    for k in range(10):   # 열차가 통과하는 고리
        p, q = [math.radians(-50 + 280 * (k + e) / 10) for e in (0, 1)]; A, B = [(r[0] + r[4] * 1.55 * math.cos(t), r[1] + 1.0 + 1.45 * math.sin(t), r[2] - r[3] * 1.55 * math.cos(t)) for t in (p, q)]; m.rod(A, B, .09, 5, CYAN if i % 2 else MAG)
m.make()

# 섬 전체를 회로 기판처럼 보이게 하는 빛줄기
m = M('Path_Circuit'); used = []; lines = 0
def flat(x, z): return raw(x, z) == G and water(x, z) > 2.2 and ell(x, z) < .87 and pdist(x, z) > 2.3 and math.hypot(x - S0[0], z - S0[1]) > 8.3
for _ in range(1400):
    if lines >= 95: break
    x, z = uni(-68, 68), uni(-42, 40); a = pick(range(8)); P = [(x, z)]; ok = flat(x, z)
    for _ in range(pick([2, 3, 4])):
        L = uni(1.6, 5); u, v = math.cos(a * math.pi / 4), math.sin(a * math.pi / 4)
        ok = ok and all(flat(x + u * L * k / 6, z + v * L * k / 6) and all(math.hypot(x + u * L * k / 6 - p, z + v * L * k / 6 - q) > 1.15 for p, q in used) for k in range(7))
        x += u * L; z += v * L; P.append((x, z)); a += pick([-1, 1])
    if not ok: continue
    lines += 1; c = pick([CYAN, CYAN, BLUE, PURP, MAG])
    for (a0, b0), (a1, b1) in zip(P, P[1:]): L = math.hypot(a1 - a0, b1 - b0); obox(m, (a0 + a1) / 2, G + .03, (b0 + b1) / 2, (a1 - a0) / L, (b1 - b0) / L, .13, .06, L + .1, c); used += [(a0 + (a1 - a0) * k / 5, b0 + (b1 - b0) * k / 5) for k in range(6)]
    for p, q in (P[0], P[-1]): m.cyl(p, G, G + .09, q, .34, .34, 8, c); m.cyl(p, G, G + .11, q, .17, .17, 8, INK)
m.make(); print('CIRCUIT', lines)
quadgrid('Water_Lake', [(x, x + 6, -13, 21) for x in range(-30, 30, 6)], WY)
PLAZA_TOP = .36; m = M('Plaza_Start'); m.cyl(0, G - .6, G + .06, S0[1], 7.6, 7.6, 6, STONE, KERB); hring(m, 0, G + .04, S0[1], 6.3, .22, .1, 6, CYAN, 30, 390); m.cyl(0, G, G + .3, S0[1], 5.3, 5.3, 32, MAG); m.cyl(0, G, G + .33, S0[1], 5.05, 5.05, 32, NAVY); m.cyl(0, G, G + PLAZA_TOP, S0[1], 4.6, 4.6, 32, PALE)
for i in (1, 2, 4, 5): a = i * math.pi / 3; m.cyl(6.75 * math.cos(a), G, G + .7, S0[1] + 6.75 * math.sin(a), .3, .22, 6, WHITE); gem(m, 6.75 * math.cos(a), G + .85, S0[1] + 6.75 * math.sin(a), .28, .8, NEON[i % 5])
m.make()

# ---------- 고층 건물 ----------
def base(m, w, d, c): m.box(0, .12, 0, w + .8, .24, d + .8, STONE, KERB); m.box(0, .3, 0, w + .5, .12, d + .5, c); m.box(0, .8, 0, w, .95, d, DARK2); m.box(0, .75, d / 2 + .03, .9, .9, .08, ICE)
def edges4(m, w, d, y0, y1, c, t=.12): [m.box(a * w / 2, (y0 + y1) / 2, b * d / 2, t, y1 - y0, t, c) for a in (-1, 1) for b in (-1, 1)]
def slits(m, w, d, y0, y1, c, step=.62, k=.78, seed=0):   # 불이 드문드문 켜진 창문 띠
    n = int((y1 - y0) / step)
    for i in range(n):
        y = y0 + (i + .5) * step; q = (i * 7 + seed) % 5; L = w * k * (1, .55, .8, .35, 1)[q]; o = (w * k - L) / 2 * (-1 if (i + seed) % 2 else 1)
        m.box(o, y, d / 2 + .02, L, .2, .06, c if q != 3 else GLASS[1]); m.box(-o, y, -d / 2 - .02, L, .2, .06, GLASS[1]); [m.box(a * (w / 2 + .02), y, o * .5, .06, .2, d * k * .6, c if q == 4 else GLASS[1]) for a in (-1, 1)]
def screen(m, x, y, z, w, h, kind, c): m.box(x, y, z, w + .2, h + .2, .16, DARK); m.box(x, y, z + .07, w, h, .08, c); icon(m, kind, x, y, z + .11, 1, min(w, h) * .95)
m = M('Cy_TowerHex'); m.cyl(0, 0, .24, 0, 2.3, 2.3, 6, STONE, KERB); m.cyl(0, .24, .38, 0, 2.05, 2.05, 6, CYAN)   # 육각 기둥이 어긋나게 쌓인 탑
for i, (r, y0, y1, c) in enumerate(((1.75, .38, 5, NAVY), (1.6, 5.3, 9.4, VIO), (1.35, 9.7, 13, NAVY))):
    m.cyl(0, y0, y1, 0, r, r, 6, c); m.cyl(0, y1, y1 + .3, 0, r + .14, r + .14, 6, (CYAN, PURP, CYAN)[i]); [m.cyl(0, y, y + .14, 0, r + .03, r + .03, 6, GLASS[1] if k % 3 else ICE) for k, y in enumerate(np.arange(y0 + .5, y1 - .2, .55))]
m.cyl(0, 13.3, 14.2, 0, .9, .3, 6, PALE); m.cyl(0, 14.2, 16.4, 0, .08, .03, 5, CYAN); m.make()
m = M('Cy_TowerTwist'); base(m, 3, 3, MAG)
for i in range(16): a = i * .1; k = 1 - .022 * i; y = 1.38 + i * .86; obox(m, 0, y + .32, 0, math.sin(a), math.cos(a), 2.7 * k, .64, 2.7 * k, PLUM if i % 2 else WINE); obox(m, 0, y + .75, 0, math.sin(a), math.cos(a), 2.86 * k, .2, 2.86 * k, MAG if i % 4 == 0 else ROSE)
gem(m, 0, 15.5, 0, .7, 2, MAG); m.make()
m = M('Cy_TowerSplit'); base(m, 4.2, 2.6, LIME)   # 갈라진 두 판 사이로 에너지가 흐른다
for a, h in ((-1, 14.4), (1, 11.6)):
    m.slab([(a * .35, 1.27), (a * 2.05, 1.27), (a * 2.05, h - 1.8), (a * .35, h)], -1.2, 1.2, T(6, 2), T(7, 2)); [m.box(a * 1.2, y, 1.23, 1.3 * (1 if k % 3 else .6), .18, .06, GLASS[2] if k % 4 == 0 else TEAL2) for k, y in enumerate(np.arange(1.9, h - 2, .6))]; m.box(a * .33, (h + 1.3) / 2, 0, .1, h - 1.6, 2.44, LIME)
[m.box(0, y, 0, .7, .3, 1.4, MINT) for y in (3.4, 6.2, 9)]; m.make()
m = M('Cy_TowerRing'); base(m, 2.8, 2.8, PURP); m.cyl(0, 1.27, 12.6, 0, 1.35, 1.0, 12, PALE)
for k, y in enumerate(np.arange(1.9, 12, .7)): r = 1.35 - .35 * (y - 1.27) / 11.3; m.cyl(0, y, y + .26, 0, r + .03, r + .02, 12, GLASS[0] if k % 4 == 1 else GLASS[3])
for y, r, c in ((5, 2.1, PURP), (8.4, 1.9, CYAN), (11.4, 1.7, MAG)): hring(m, 0, y, 0, r, .24, .2, 16, c); [m.box(q * r * .75, y + .1, 0, r * .5, .1, .14, STEEL2) for q in (-1, 1)]
m.cyl(0, 12.6, 13.4, 0, 1.2, .5, 12, VIO); m.cyl(0, 13.4, 15.6, 0, .1, .03, 5, MAG); m.make()
m = M('Cy_TowerMedia'); base(m, 3.4, 2.8, ORANGE); m.box(0, 5.7, 0, 3.2, 8.9, 2.6, AZURE); edges4(m, 3.2, 2.6, 1.3, 10.2, ORANGE); screen(m, 0, 7.5, 1.36, 2.5, 3.6, 'Play', PLUM); screen(m, -.6, 4.4, 1.36, 1.3, 1.6, 'Heart', NAVY); screen(m, .85, 4.4, 1.36, 1, 1.6, 'Note', WINE); slits(m, 3.2, 2.6, 1.5, 3.4, ICE); m.box(0, 10.3, 0, 3.5, .25, 2.9, WHITE); m.cyl(.7, 10.4, 11.4, -.3, .5, .5, 8, STEEL); m.rod((-.8, 10.4, 0), (-.8, 12.6, 0), .06, 5, ORANGE); m.make()
m = M('Cy_Ziggurat'); m.box(0, .12, 0, 5.4, .24, 4.6, STONE, KERB)
for i, (w, d, h) in enumerate(((4.8, 4, 2.4), (3.8, 3.2, 2.2), (2.8, 2.4, 2), (1.8, 1.6, 1.8))): y = .24 + (0, 2.4, 4.6, 6.6)[i]; m.box(0, y + h / 2, 0, w, h, d, (NAVY, VIO, NAVY, VIO)[i], KERB, .07); m.box(0, y + h - .06, 0, w * .95, .14, d * .95, (MINT, CYAN, MINT, CYAN)[i]); m.windows(0, d / 2 - .06, y + .8, 5 - i, 1, .8, 1, .42, .7, [ICE, GLASS[1], LEMON])
[m.ico(a * 2, 2.95, 1.75, .38, .3, .3, LEAF, .1) for a in (-1, 1)]; gem(m, 0, 8.7, 0, .5, 1.5, CYAN); m.make()
m = M('Cy_PodStack'); m.box(0, .12, 0, 4, .24, 3.2, STONE); m.box(0, 4.4, -.35, .9, 8.6, .9, STEEL)   # 캡슐 아파트
for i in range(5):
    for a in (-1, 1): y = 1.1 + i * 1.62 + (a > 0) * .5; c = pick([WHITE, ROSE, AZURE2, LAV]); m.box(a * .95, y, .1, 1.5, 1.2, 2.2, c, PALE, .06); m.rod((a * .95, y, 1.18), (a * .95, y, 1.27), .42, 12, (LEMON, CYAN, PINK)[(i + (a > 0)) % 3]); m.box(a * .95, y - .64, .1, 1.3, .1, 2, NEON[i])
m.box(0, 8.8, -.35, 1.3, .2, 1.3, WHITE); m.cyl(0, 8.9, 10, -.35, .05, .04, 5, MAG); m.make()
def shop(nm, w, h, wall, items, c):
    m = M(nm); m.box(0, .08, 0, w + .3, .16, 3.1, STONE); m.box(0, h / 2, 0, w, h, 2.7, wall); m.box(0, .8, 1.38, w - .4, 1.1, .08, ICE); m.box(0, .75, 1.43, .7, 1.1, .06, DARK); m.slab([(-w / 2 - .1, 1.42), (w / 2 + .1, 1.42), (w / 2 + .1, 1.6), (-w / 2 - .1, 1.6)], 1.3, 2.0, c)
    for i, (k, q) in enumerate(items): y = 2.1 + i * 1.15; m.box(0, y, 1.45, w - .3, .85, .2, q); icon(m, k, -w * .28 * (1 if i % 2 else -1), y, 1.56, 1, .82); [m.box(w * .14 * (1 if i % 2 else -1), y + .18 - j * .3, 1.57, w * (.38, .26)[j], .09, .04, NEON[(i + j) % 5]) for j in (0, 1)]
    edges4(m, w, 2.7, .2, h, c, .1); m.box(0, h + .08, 0, w + .2, .16, 2.9, KERB); m.box(-w * .2, h + .45, -.4, .9, .6, .9, STEEL); m.cyl(w * .25, h + .16, h + .75, -.3, .4, .4, 8, AZURE); hring(m, w * .25, h + .75, -.3, .38, .1, .08, 8, c); m.make()
shop('Cy_ShopA', 3, 4.6, WINE, [('Mug', NAVY), ('Note', PLUM)], MAG); shop('Cy_ShopB', 2.8, 5.8, AZURE, [('Cup', NAVY), ('Bag', PLUM), ('Star', NAVY)], CYAN); shop('Cy_ShopC', 3.2, 3.2, VIO, [('Heart', NAVY)], LIME)
m = M('Cy_BioDome'); m.cyl(0, 0, .4, 0, 2.3, 2.2, 12, WHITE, LEAF3); hring(m, 0, .4, 0, 2.15, .16, .14, 12, MINT)   # 유리 돔 정원
for x, z, r in ((0, -.2, .9), (.9, .5, .55), (-.9, .4, .6)): m.cyl(x, .4, .4 + r, z, .1, .08, 5, T(5, 4)); m.ico(x, .5 + r * 1.3, z, r, r * .9, r, [LEAF, T(2, 5), LEAF2], .1)
for i in range(4): a0, a1 = i * math.pi / 8, (i + 1) * math.pi / 8; m.cyl(0, .45 + 2.1 * math.sin(a0), .45 + 2.1 * math.sin(a1), 0, 2.1 * math.cos(a0) + .01, 2.1 * math.cos(a1) + .01, 12, X(0, 4))
m.make()
m = M('Cy_Factory'); m.box(0, .1, 0, 4, .2, 3.2, STONE); m.box(-.4, 1.2, 0, 2.8, 2.2, 2.6, NAVY); slits(m, 2.6, 2.6, .5, 2, ORANGE); m.box(-.4, 2.4, 0, 3, .2, 2.8, WHITE); [(m.cyl(x, .2, h, -.4, .5, .42, 8, STEEL), m.cyl(x, h, h + .16, -.4, .5, .5, 8, ORANGE), m.cyl(x, h * .5, h * .5 + .14, -.4, .52, .52, 8, CYAN)) for x, h in ((1.5, 3.8), (.5, 4.6))]; m.rod((1.5, 1, .1), (1.5, 1, 1.2), .3, 8, AZURE); m.make()

# ---------- 특수 건물 ----------
m = M('Core_Reactor')   # 호수 한가운데의 홀로그램 코어. 뒤쪽 칸이 보이도록 낮게 만든다
m.cyl(0, -.3, .3, 0, 3.6, 3.4, 6, WHITE, KERB); m.cyl(0, .3, .42, 0, 3, 3, 6, CYAN); m.cyl(0, .42, .8, 0, 2.7, 2.4, 6, NAVY, DARK); m.cyl(0, .8, .9, 0, 1.7, 1.7, 12, ICE)
for i in range(3): a = math.pi / 2 + i * 2 * math.pi / 3; u, v = math.cos(a), math.sin(a); m.rod((u * 2.6, .5, v * 2.6), (u * 2.2, 2.2, v * 2.2), .32, 6, WHITE, .2); m.rod((u * 2.2, 2.2, v * 2.2), (u * 1.5, 2.9, v * 1.5), .2, 6, WHITE, .08); m.ico(u * 1.5, 2.95, v * 1.5, .2, .2, .2, MAG)
m.cyl(0, .9, 3, 0, 1.4, .5, 12, XC); m.make()
m = M('Holo_Planet'); m.ico(0, 0, 0, 1.15, 1.15, 1.15, [BLUE, CYAN, CYAN, MINT], 0, 2); hring(m, 0, -.05, 0, 1.9, .28, .08, 24, XM); hring(m, 0, -.03, 0, 2.3, .1, .06, 24, MAG); m.make()
m = M('Landmark_Bank')   # 데이터 금고
m.box(0, .15, 0, 5, .3, 4.2, STONE, KERB); m.box(0, .4, 0, 4.6, .2, 3.8, GOLD); m.box(0, 2.6, 0, 4.2, 4.2, 3.4, NAVY, None, .05); edges4(m, 4.1, 3.3, .5, 4.7, GOLD, .22); m.box(0, 4.8, 0, 4.4, .3, 3.6, WHITE)
m.rod((0, 2.6, 1.6), (0, 2.6, 1.95), 1.55, 20, STEEL2); vring(m, 0, 2.6, 1.98, 1.35, .16, .1, 20, GOLD); m.rod((0, 2.6, 1.9), (0, 2.6, 2.1), 1.0, 16, WHITE); [m.rod((0, 2.6, 2.14), (.85 * math.cos(a), 2.6 + .85 * math.sin(a), 2.14), .09, 5, STEEL) for a in [i * math.pi / 3 + .3 for i in range(6)]]; m.rod((0, 2.6, 2.05), (0, 2.6, 2.3), .3, 10, GOLD)
m.cyl(0, 4.95, 5.3, 0, 1.3, 1, 6, STEEL, GOLD); m.cyl(0, 5.3, 6.6, 0, .9, 1.5, 12, X(4, 6)); m.make()
m = M('Holo_Coin'); m.rod((0, 0, -.16), (0, 0, .16), 1.3, 20, GOLD); [(plate(m, disc(1.02, 18), 0, 0, .17 * f, T(4, 4), f, 1, .04), plate(m, [(-.62, .55), (-.4, .55), (-.18, -.3), (0, .35), (.18, -.3), (.4, .55), (.62, .55), (.32, -.62), (.08, -.62), (0, -.28), (-.08, -.62), (-.32, -.62)], 0, 0, .2 * f, ORANGE, f, 1, .06), plate(m, rect(0, .08, 1.5, .13), 0, 0, .2 * f, ORANGE, f, 1, .07)) for f in (1, -1)]; m.make()
m = M('Landmark_Courthouse')   # 인공지능 법원
m.cyl(0, 0, .35, 0, 3.4, 3.3, 8, STONE, KERB); [m.box(0, .3 + i * .14, 2.6 - i * .26, 3, .16, .6, PALE) for i in range(3)]; m.box(0, .75, -.2, 5.2, .5, 3.6, WHITE); [(m.cyl(x, 1, 4.2, 1.2, .26, .22, 8, PALE), m.cyl(x, 1, 1.12, 1.2, .36, .36, 8, BLUE), m.cyl(x, 4.05, 4.2, 1.2, .34, .34, 8, BLUE)) for x in (-2.2, -1.1, 1.1, 2.2)]; m.box(0, 2.6, -.6, 4.6, 3.2, 2.4, AZURE); m.box(0, 1.9, .64, 1.3, 1.8, .1, ICE)
m.slab([(-2.9, 4.2), (2.9, 4.2), (2.9, 4.5), (0, 5.9), (-2.9, 4.5)], -1.7, 1.5, WHITE, PALE); m.slab([(-2.1, 4.52), (2.1, 4.52), (0, 5.55)], 1.5, 1.56, NAVY); vring(m, 0, 4.9, 1.6, .3, .1, .08, 12, CYAN); m.make()
m = M('Holo_Scale'); m.cyl(0, -.9, 1.1, 0, .09, .09, 6, CYAN); m.ico(0, 1.2, 0, .2, .2, .2, ICE); m.box(0, .85, 0, 3, .12, .14, CYAN); m.cyl(0, -1, -.85, 0, .5, .3, 8, CYAN); [(m.rod((a * 1.4, .8, 0), (a * 1.4 + q * .45, -.1, 0), .03, 4, ICE), m.cyl(a * 1.4, -.35, -.1, 0, .2, .6, 10, GOLD)) for a in (-1, 1) for q in (-1, 1)]; m.make()
m = M('Landmark_School')   # 하늘을 나는 책 모양 지붕의 홀로 아카데미
m.box(0, .1, 0, 7, .2, 6, T(4, 5)); m.cyl(0, .2, 1.9, -1, 2.6, 2.6, 16, WHITE); m.cyl(0, .75, 1.35, -1, 2.64, 2.64, 16, GLASS[0]); m.cyl(0, 1.9, 2.1, -1, 2.8, 2.8, 16, BLUE)
[(m.box(a * 2.6, 1.7, -1.2, 1.7, 3, 2.4, AZURE2), m.windows(a * 2.6, .02, 1, 2, 2, .75, 1.2, .5, .7, [ICE, LEMON], WHITE), m.box(a * 2.6, 3.25, -1.2, 1.9, .14, 2.6, WHITE)) for a in (-1, 1)]; m.cyl(0, 2.1, 3.2, -1, 1.8, 1.4, 12, PALE); m.cyl(0, 2.45, 2.75, -1, 1.76, 1.7, 12, GLASS[2])
for a in (-1, 1): m.slab([(0, 3.4), (a * .5, 3.75), (a * 1.6, 3.95), (a * 3.1, 3.6), (a * 3.1, 3.85), (a * 1.6, 4.25), (a * .5, 4.05), (0, 3.7)], -2.7, .8, WHITE, BLUE); [m.box(a * 1.75, 4.24, -2.1 + i * .75, 1.9, .05, .14, BLUE) for i in range(4)]
m.box(0, .85, 1.68, 1.2, 1.3, .1, DARK); hring(m, 0, .21, 1.9, .0 + 1.2, .12, .04, 16, MINT); [m.cyl(x, .2, .5, 2.2, .3, .3, 6, MINT) for x in (-2.6, 2.6)]; m.make()
m = M('Landmark_SubwayEntrance')   # 하이퍼루프 정거장
m.box(0, .1, 0, 3.8, .2, 4.8, STONE, KERB); m.rod((0, 1.45, -2.2), (0, 1.45, 1.4), 1.3, 14, XC); [vring(m, 0, 1.45, z, 1.36, .2, .22, 16, c) for z, c in ((-2.2, WHITE), (-1, CYAN), (.2, CYAN), (1.4, WHITE))]; m.rod((0, 1.2, -1.9), (0, 1.2, .5), .75, 12, WHITE); m.rod((0, 1.2, .5), (0, 1.2, 1.2), .75, 12, GLASS[2], .3); [m.box(a * .72, 1.3, -.8, .1, .3, 1.8, MAG) for a in (-1, 1)]; [m.box(0, .24 + .08 * i, 2.1 - i * .3, 1.7, .1, .34, PALE) for i in range(3)]
[m.cyl(a * 1.55, .2, 3.4, 1.9, .1, .1, 6, STEEL2) for a in (-1, 1)]; m.box(0, 3.55, 1.9, 3.5, .8, .24, NAVY); m.box(0, 3.1, 1.9, 3.5, .1, .28, MINT); m.box(0, 4.0, 1.9, 3.5, .1, .28, MINT); icon(m, 'Subway', 0, 3.55, 2.03, 1, .8); m.make()
m = M('Landmark_Hospital')   # 치료 캡슐이 붙은 병원
m.box(0, .12, 0, 7, .24, 5, KERB); m.cyl(-.6, .24, 7.6, -.4, 2, 1.8, 16, WHITE); [m.cyl(-.6, y, y + .34, -.4, 2.03, 2.0, 16, GLASS[0] if k % 2 else TEAL2) for k, y in enumerate((1.2, 2.2, 3.2, 4.2, 5.2, 6.2))]; hring(m, -.6, 7.6, -.4, 1.85, .3, .25, 16, CORAL); m.cyl(-.6, 7.6, 7.75, -.4, 1.7, 1.7, 16, PALE)
for x, z in ((2.3, .9), (2.3, -1.1)): m.rod((x - 1.1, 1.1, z), (x + .7, 1.1, z), .75, 12, WHITE); m.ico(x + .7, 1.1, z, .75, .75, .75, TEAL2); m.rod((x - .5, 1.1, z), (x - .3, 1.1, z), .79, 12, CORAL)
m.box(-.6, 1.0, 1.7, 1.6, 1.5, .3, ICE); m.box(-.6, 1.9, 2.0, 2.6, .16, 1.1, CORAL); m.box(2.3, 2.2, -.1, 1.7, .5, 3, PALE); m.box(-.6, 4.9, 1.62, 1.7, 1.7, .2, WHITE); icon(m, 'Cross', -.6, 4.9, 1.74, 1, 1.7); m.make()
m = M('Holo_Cross'); m.box(0, 0, 0, .5, 1.7, .4, CORAL); m.box(0, 0, 0, 1.7, .5, .39, CORAL); hring(m, 0, -1.2, 0, 1, .12, .06, 16, PINK); m.make()
m = M('Landmark_DepartmentStore')   # 떠 있는 고리로 된 메가몰
m.box(0, .12, 0, 8, .24, 5.8, KERB); m.cyl(0, .24, 1.9, 0, 3.2, 3.2, 20, NAVY); m.cyl(0, .6, 1.5, 0, 3.24, 3.24, 20, ICE); [m.box(3.25 * math.cos(a), 1.05, 3.25 * math.sin(a), .16, 1.5, .16, WHITE) for a in [i * math.pi / 5 for i in range(10)]]
for i, (r, y, c, q) in enumerate(((3.6, 1.9, WHITE, PINK), (3.2, 3.5, ROSE, CYAN), (2.7, 5.0, WHITE, PINK))): m.cyl(0, y, y + .95, 0, r, r, 20, c); m.cyl(0, y + .3, y + .65, 0, r + .03, r + .03, 20, GLASS[1]); m.cyl(0, y + .95, y + 1.1, 0, r + .12, r + .12, 20, q); m.cyl(0, y + 1.1, y + 1.65, 0, r * .7, r * .7, 16, GLASS[0] if i % 2 else VIO2)
m.cyl(0, 6.1, 6.3, 0, 1.9, 1.9, 16, PALE); [m.ico(1.35 * math.cos(a), 6.55, 1.35 * math.sin(a), .36, .36, .36, LEAF, .1) for a in (.3, 2, 3.6, 5.2)]; screen(m, 0, 3.1, 3.62, 2.4, 1.5, 'Heart', NAVY); m.box(0, .95, 3.2, 1.5, 1.3, .3, DARK); m.make()
m = M('Holo_Bag'); m.prism([(-.4, -.9), (.4, -.9), (.32, .6), (-.32, .6)], -.9, .9, PINK); [vring(m, 0, .6, z, .45, .12, .08, 14, ICE) for z in (-.2, .2)]; [plate(m, [(p * .9, q * .9 - .15) for p, q in [(0, -.36), (.38, .04), (.36, .24), (.2, .33), (0, .2), (-.2, .33), (-.36, .24), (-.38, .04)]], 0, 0, .38 * f, ICE, f, 1, .08) for f in (1, -1)]; m.make()
m = M('Landmark_Racecourse')   # 카지노가 룰렛 경기장으로 바뀌었다
m.cyl(0, 0, .3, 0, 5.3, 5.2, 24, STONE, KERB); hring(m, 0, .3, 0, 4.9, .2, .1, 24, GOLD); m.cyl(0, .3, 2.6, 0, 4.2, 4.5, 24, PLUM); [m.box(4.42 * math.cos(a), 1.5, 4.42 * math.sin(a), .3, 1.5, .3, GOLD if i % 2 else MAG) for i, a in enumerate([(i + .5) * math.pi / 9 for i in range(18)])]; m.cyl(0, 2.6, 2.9, 0, 4.9, 4.9, 24, GOLD)
for i in range(24): p, q = [2 * math.pi * (i + e) / 24 for e in (0, 1)]; vs = [(r * math.cos(t), y, r * math.sin(t)) for r, y, t in ((4.6, 2.9, p), (4.6, 2.9, q), (2.3, 2.9, q), (2.3, 2.9, p), (4.6, 3.75, p), (4.6, 3.75, q), (2.3, 3.1, q), (2.3, 3.1, p))]; m.solid(vs, [((0, 1, 2, 3), DARK), ((4, 5, 6, 7), (CORAL, INK)[i % 2] if i else MINT)] + [((j, (j + 1) % 4, 4 + (j + 1) % 4, 4 + j), WHITE) for j in range(4)])
hring(m, 0, 3.7, 0, 4.62, .22, .2, 24, WHITE); m.cyl(0, 2.9, 3.5, 0, 2.3, 1.6, 20, GOLD); m.cyl(0, 3.5, 4.4, 0, .5, .3, 8, WHITE); m.ico(3.4, 3.75, 1.2, .34, .34, .34, ICE); m.box(0, 1.3, 4.4, 2.6, 2.2, .8, NAVY); m.box(0, 1.1, 4.84, 1.5, 1.7, .08, ICE); m.box(0, 2.65, 4.75, 3.6, .9, .4, WINE); icon(m, 'Dice', 0, 2.65, 4.96, 1, .8); [icon(m, 'Star', a * 1.2, 2.65, 4.96, 1, .8) for a in (-1, 1)]; m.make()
m = M('Holo_Dice'); s = 1.7; m.box(0, 0, 0, s, s, s, MAG); [m.box(a * s / 2, b * s / 2, 0, .12, .12, s + .12, ICE) for a in (-1, 1) for b in (-1, 1)]; [m.box(0, a * s / 2, b * s / 2, s + .12, .12, .12, ICE) for a in (-1, 1) for b in (-1, 1)]; [m.box(a * s / 2, 0, b * s / 2, .12, s + .12, .12, ICE) for a in (-1, 1) for b in (-1, 1)]
[plate(m, disc(.16, 9, u, v), 0, 0, f * s / 2, ICE, f, 1, .05) for f, P in ((1, ((-.42, -.42), (.42, .42), (0, 0), (.42, -.42), (-.42, .42))), (-1, ((-.4, -.4), (.4, .4)))) for u, v in P]; [m.rod((f * s / 2, u, v), (f * (s / 2 + .05), u, v), .16, 9, ICE) for f, P in ((1, ((-.4, -.4), (0, 0), (.4, .4))), (-1, ((-.4, -.4), (.4, .4), (.4, -.4), (-.4, .4)))) for u, v in P]; m.make()
m = M('Landmark_Prison')   # 레이저 창살 감옥
m.cyl(0, 0, .3, 0, 4.1, 4, 8, STONE, KERB); m.cyl(0, .3, 1.1, 0, 3.6, 3.5, 8, DARK2); hring(m, 0, 1.1, 0, 3.35, .3, .14, 8, CORAL, 22.5, 382.5); m.cyl(0, 1.1, 5.4, 0, 1.5, 1.5, 8, NAVY); [m.cyl(0, y, y + .5, 0, 1.53, 1.53, 8, T(6, 3)) for y in (1.8, 2.9, 4)]; [m.box(1.45 * math.cos(a), y + .25, 1.45 * math.sin(a), .3, .28, .3, ORANGE) for y in (1.8, 2.9, 4) for a in (.4, 1.57, 2.74)]
for i in range(16): a = 2 * math.pi * (i + .5) / 16; (abs(a - math.pi / 2) > .3) and m.cyl(3.3 * math.cos(a), 1.2, 5.2, 3.3 * math.sin(a), .055, .055, 5, CORAL)
m.cyl(0, 5.2, 5.6, 0, 3.6, 3.6, 8, WHITE); hring(m, 0, 5.05, 0, 3.35, .3, .16, 8, CORAL, 22.5, 382.5); m.cyl(0, 5.6, 6.1, 0, 2, 1.4, 8, STEEL); m.cyl(0, 6.1, 6.7, 0, .7, .6, 8, CORAL); m.box(0, 1.5, 3.5, 2.2, 2.6, .8, NAVY); m.box(0, 1.1, 3.92, 1.2, 1.7, .08, STEEL2); [m.box(-.45 + i * .3, 1.1, 3.98, .06, 1.7, .05, CORAL) for i in range(4)]; icon(m, 'Lock', 0, 2.35, 3.92, 1, .8); m.make()
m = M('Landmark_SkyTower')   # 우주 엘리베이터
m.cyl(0, -1.5, .5, 0, 3.2, 3, 6, STONE, KERB); hring(m, 0, .5, 0, 2.7, .24, .12, 6, CYAN); [m.rod((2.5 * math.cos(a), .4, 2.5 * math.sin(a)), (.6 * math.cos(a), 6.5, .6 * math.sin(a)), .3, 6, WHITE, .16) for a in [math.pi / 2 + i * 2 * math.pi / 3 for i in range(3)]]; m.cyl(0, .5, 24, 0, .42, .3, 8, PALE); [m.box(a * .4, 12.5, .0, .1, 23, .16, CYAN) for a in (-1, 1)]
m.cyl(0, 6.4, 7, 0, .8, 2.3, 12, WHITE); m.cyl(0, 7, 7.9, 0, 2.35, 2.35, 12, GLASS[0]); m.cyl(0, 7.9, 8.2, 0, 2.5, 1.8, 12, WHITE); m.cyl(0, 11.4, 12.2, 0, .42, .85, 8, MAG); m.cyl(0, 12.2, 13, 0, .85, .42, 8, WHITE)
for y, r, c in ((10, 1.7, PURP), (15.5, 1.5, CYAN), (19, 1.25, MAG)): hring(m, 0, y, 0, r, .24, .2, 18, c); [m.rod((.3 * math.cos(a), y + .1, .3 * math.sin(a)), (r * math.cos(a), y + .1, r * math.sin(a)), .05, 4, WHITE) for a in (0, 2.1, 4.2)]
m.cyl(0, 23.4, 23.9, 0, .5, 1.7, 10, WHITE); m.cyl(0, 23.9, 24.4, 0, 1.75, 1.75, 10, CYAN); m.cyl(0, 24.4, 25, 0, 1.6, .4, 10, WHITE); m.cyl(0, 25, 27.5, 0, .1, .02, 5, MAG); m.make()
for nm, k, c in (('Sign_Bank', 'Bank', NAVY), ('Sign_Court', 'Court', AZURE), ('Sign_Casino', 'Dice', PLUM)): sign(nm, k, c)

# ---------- 소품과 탈것 ----------
m = M('Start_Gate')   # 공용 시작 문 대신 쓰는 네온 문
for a in (-1, 1): m.box(a * 3.1, .4, 0, 1.4, .8, 1.4, STONE, KERB); m.slab([(a * 2.7, .8), (a * 3.5, .8), (a * 3.3, 4.6), (a * 2.9, 4.6)], -.4, .4, WHITE); [m.box(a * 3.1, 1.4 + i * .8, .42, .5, .3, .08, (CYAN, MAG)[i % 2]) for i in range(4)]
m.slab([(-4.2, 4.6), (4.2, 4.6), (3.6, 6.2), (-3.6, 6.2)], -.35, .35, NAVY, PALE); m.box(0, 4.62, 0, 8.3, .16, .8, CYAN); m.box(0, 6.2, 0, 7.2, .16, .8, MAG); [plate(m, [(x - .55, -.35), (x - .1, -.35), (x + .35, 0), (x - .1, .35), (x - .55, .35), (x - .1, 0)], 0, 5.4, .36, c) for x, c in ((-2.2, CYAN), (-1.1, ICE), (1.3, ICE), (2.4, CYAN))]; plate(m, star(.62), 0, 5.4, .36, GOLD, 1, 1, .12); m.make()
m = M('Tree_Neon'); m.cyl(0, 0, .9, 0, .13, .09, 5, T(5, 4)); [m.cyl(0, y, y + h, 0, r, .04, 6, c) for y, h, r, c in ((.7, 1.1, .85, LEAF), (1.35, 1, .66, T(2, 5)), (1.95, .9, .45, MINT))]; m.make()
m = M('Tree_Pixel'); m.cyl(0, 0, .8, 0, .12, .1, 4, T(7, 4)); [m.box(x, y, z, s, s, s, c) for x, y, z, s, c in ((0, 1.35, 0, 1.0, ROSE), (.5, 1.2, .35, .5, PINK), (-.5, 1.6, .2, .5, T(5, 3)), (.1, 2.05, -.1, .6, T(5, 3)), (-.2, 1.1, .5, .35, PINK))]; m.make()
m = M('Tree_Palm'); m.rod((0, 0, 0), (.25, 2.1, 0), .13, 6, VIO2, .08); [m.rod((.25, 2.1, 0), (.25 + 1.0 * math.cos(a), 1.95, 1.0 * math.sin(a)), .16, 4, MINT if i % 2 else LEAF, .02) for i, a in enumerate([j * math.pi / 3.5 for j in range(7)])]; m.make()
m = M('Prop_Crystal'); [(m.rod((x, -.1, z), (x + dx, h, z + dz), r, 6, c, r * .75), m.rod((x + dx, h, z + dz), (x + dx * 1.3, h + r * 1.6, z + dz * 1.3), r * .75, 6, c, .01)) for x, z, dx, dz, h, r, c in ((0, 0, .1, 0, 1.6, .34, PURP), (.5, .2, .35, .1, .9, .24, CYAN), (-.45, .15, -.3, .15, 1.05, .26, VIO2))]; m.make()
m = M('Prop_Lamp'); m.cyl(0, 0, .2, 0, .2, .16, 6, STEEL); m.cyl(0, .2, 2.4, 0, .06, .05, 5, STEEL2); vring(m, 0, 2.7, 0, .32, .1, .12, 12, CYAN); m.make()
m = M('Prop_Vending'); [(m.box(x, .85, 0, .8, 1.6, .7, c), m.box(x - .08, 1.05, .36, .5, .9, .06, ICE), m.box(x, 1.7, 0, .84, .1, .74, q)) for x, c, q in ((-.45, WINE, PINK), (.45, AZURE, CYAN))]; m.make()
m = M('Prop_Holo'); m.cyl(0, 0, .35, 0, .5, .4, 6, STEEL); m.cyl(0, .35, .42, 0, .32, .32, 6, CYAN); m.cyl(0, .42, 1.3, 0, .25, .7, 8, XC); icon(m, 'Play', 0, 1.95, 0, 1, 1.4); icon(m, 'Play', 0, 1.95, 0, -1, 1.4); m.make()
m = M('Prop_Drone'); m.ico(0, 2.7, 0, .32, .2, .32, WHITE); m.ico(0, 2.66, .26, .1, .1, .1, CORAL); [(m.rod((0, 2.72, 0), (a * .55, 2.8, b * .55), .04, 4, STEEL), hring(m, a * .55, 2.8, b * .55, .24, .08, .06, 8, CYAN)) for a in (-1, 1) for b in (-1, 1)]; m.make()
for nm, c, q in (('Hover_Pink', ROSE, CYAN), ('Hover_White', WHITE, MAG), ('Hover_Blue', AZURE2, LEMON)):   # 앞이 +z
    m = M(nm); m.prism([(-1, .4), (1.05, .4), (1.15, .55), (.5, .78), (-1, .82)], -.45, .45, c); m.prism([(-.65, .8), (.45, .76), (.1, 1.12), (-.5, 1.12)], -.36, .36, GLASS[3]); m.box(0, .34, 0, .7, .1, 1.8, q); [m.box(a * .32, .6, 1.1, .2, .1, .1, ICE) for a in (-1, 1)]; m.box(0, .66, -1.02, .8, .1, .06, CORAL); [m.box(a * .52, .7, -.75, .1, .42, .5, c) for a in (-1, 1)]; m.make()
m = M('Boat_Holo'); m.prism([(-1.3, .1), (1.1, .1), (1.7, .5), (-1.3, .55)], -.55, .55, WHITE, PALE, (2,)); m.box(0, .12, 0, 1.2, .1, 2.4, CYAN); m.prism([(-.7, .52), (.6, .52), (.2, 1), (-.6, 1)], -.4, .4, GLASS[1]); m.make()
m = M('Maglev_Head'); m.prism([(-1.7, .15), (1.9, .15), (2.3, .5), (.9, 1.55), (-1.7, 1.6)], -.7, .7, WHITE); m.box(0, .45, 0, 1.46, .16, 3.4, MAG); m.prism([(2.1, .78), (1.0, 1.6), (1.02, 1.64), (2.16, .8)], -.5, .5, GLASS[3]); [m.box(a * .71, 1.12, -.5, .05, .34, 2, ICE) for a in (-1, 1)]; m.make()
m = M('Maglev_Car'); m.box(0, .88, 0, 1.4, 1.45, 3.4, WHITE, PALE, .04); m.box(0, .45, 0, 1.46, .16, 3.4, MAG); [m.box(a * .71, 1.12, 0, .05, .34, 2.9, ICE) for a in (-1, 1)]; m.make()
m = M('Maglev_Tail'); m.prism([(1.7, .15), (-1.9, .15), (-2.3, .5), (-.9, 1.55), (1.7, 1.6)], -.7, .7, WHITE); m.box(0, .45, 0, 1.46, .16, 3.4, MAG); [m.box(a * .71, 1.12, .5, .05, .34, 2, ICE) for a in (-1, 1)]; m.make()

# ---------- 특수 건물 배치 ----------
def holo(k, x, y, z, s=1): put('Landmarks', k, x, z, 180, s, y)
put('Landmarks', 'Core_Reactor', 0, 4, 180, 1, G + CY); holo('Holo_Planet', 0, G + CY + 4.2, 4)
lm('Landmark_SkyTower', '전망대', -1, 37, 3.2, tile=(0, 31.5))
lm('Landmark_Bank', '은행', 30.5, -24.5, 2.9, sign='Sign_Bank', tile=(32, -33)); holo('Holo_Coin', 30.5, G + 7.9, -24.5)
lm('Landmark_DepartmentStore', '백화점', 46, -20.5, 4.1, tile=(46, -30.5)); holo('Holo_Bag', 46, G + 7.9, -20.5)
lm('Landmark_SubwayEntrance', '지하철_동쪽역', 55.2, -12.5, 2.4, 90, tile=(62, -13)); lm('Landmark_SubwayEntrance', '지하철_중앙역', -5.5, -18.8, 2.3, tile=(-7, -28.7)); lm('Landmark_SubwayEntrance', '지하철_서쪽역', -53.5, -14, 2.4, -90, tile=(-62, -14))
lm('Landmark_Racecourse', '경마장', 40.5, 17.3, 5.3, sign='Sign_Casino', tile=(41, 5.7)); holo('Holo_Dice', 40.5, G + 6.4, 17.3)
lm('Landmark_Courthouse', '법원', 8.5, -17.6, 3.3, sign='Sign_Court', tile=(9, -28)); holo('Holo_Scale', 8.5, G + 7.4, -17.6)
lm('Landmark_School', '학교', -41, 20, 3.7, tile=(-40, 27.6)); lm('Landmark_Hospital', '병원', -39.5, -21.5, 3.7, tile=(-45, -29.5)); holo('Holo_Cross', -40, G + 9.4, -21.5)
lm('Landmark_Prison', '감옥', -27.5, 34.6, 4.0, tile=(-32, 28))
[put('Props', 'Boat_Holo', x, z, a, 1, WY - .05) for x, z, a in ((-19, -2, 60), (15, 13, 100), (17, -3.5, -30), (-14, 13.5, 200))]
sx, sz = S0; put('Props', 'Start_Gate', sx, sz + 5.6, 180, .66, G + .1)

# ---------- 채우기 ----------
SHOPS = [('Cy_ShopA', 1.95, 5.4, 10), ('Cy_ShopB', 1.9, 6.6, 9), ('Cy_ShopC', 2.0, 4, 10), ('Cy_BioDome', 2.3, 2.7, 7), ('Cy_Factory', 2.2, 4.8, 6)]
TOWERS = [('Cy_TowerHex', 2.3, 14.2, 8), ('Cy_TowerTwist', 2.2, 16.5, 7), ('Cy_TowerSplit', 2.6, 14.4, 7), ('Cy_TowerRing', 2.2, 13.4, 7), ('Cy_TowerMedia', 2.3, 11, 7), ('Cy_Ziggurat', 2.9, 9.5, 6), ('Cy_PodStack', 2.2, 9, 9)]
front = len(avoid); [avoid.append((x, z - 7, 3.2)) for x, z in ((30.5, -24.5), (46, -21), (40.5, 16), (8.5, -17.6), (-41, 20), (-39.5, -21.5), (-36.5, -19), (-27.5, 34))]   # 특수 건물 앞은 비워 둔다
print('towers', fill(TOWERS, (12, 72, -42, 3), yaw=180, near_path=16), 'towerN', fill(TOWERS, (20, 70, 8, 40), yaw=180), 'towerW', fill(TOWERS, (-72, -12, -42, 40), yaw=180, near_path=16))
print('shops', fill(SHOPS, (-70, 70, -42, 36), near_path=8)); del avoid[front:front + 8]
def hover(R, s, k, side=1, o=2.75):
    r = min(routes[R], key=lambda q: abs(q[6] - s)); x, z = r[0] + r[4] * o * side, r[2] - r[3] * o * side
    if pdist(x, z) > 2.3 and all(math.hypot(x - a, z - b) > c + .8 for a, b, c in avoid): put('Props', k, x, z, math.degrees(math.atan2(r[3], r[4])) + (0 if side > 0 else 180), 1); avoid.append((x, z, 1.3))
for R in ('B1', 'C1', 'E1', 'F1', 'F2'): [hover(R, s, pick(['Hover_Pink', 'Hover_White', 'Hover_Blue']), pick([-1, 1])) for s in range(9, 70, 11)]
for R, o in (('B1', -2.5), ('F1', -2.5), ('C1', 2.5), ('E1', 2.5), ('F2', 2.5), ('A', 2.5)): along(R, 6.5, o, 'Prop_Lamp')
along('C2', 5, 2.4, 'Tree_Pixel', 1, 3); along('E2', 5, 2.4, 'Tree_Pixel', 1, 3); along('D2', 4.2, -2.5, 'Tree_Pixel', 1, 3); along('Q1', 6, 2.6, 'Prop_Vending', 1, 40, 180)
print('hill', scatter([('Prop_Crystal', 1, 1.9), ('Prop_Crystal', 1, 1.6), ('Tree_Neon', 1, 1.5)], 7000, 60, lambda x, z: raw(x, z) > G + .5 and water(x, z) > 2, .8, 1.6), 'lake', scatter([('Tree_Palm', 1, 1.3), ('Tree_Pixel', .8, 1.1)], 3000, 26, lambda x, z: 1.4 < water(x, z) < 4.6, .7))
print('street', scatter([('Tree_Neon', .9, 1.25), ('Tree_Pixel', .9, 1.15), ('Prop_Vending', 1, 1), ('Prop_Holo', 1, 1.1), ('Prop_Drone', 1, 1)], 4500, 66, lambda x, z: raw(x, z) == G, .8), 'edge', scatter([('Tree_Neon', 1.1, 1.6), ('Tree_Palm', 1.1, 1.5), ('Prop_Crystal', .9, 1.4)], 4000, 62, lambda x, z: ell(x, z) > .7, .9))
for k in [o.name for o in objs if o.name.split('_')[0] in ('Terrain', 'Path', 'Plaza')]: put('Terrain', k, 0, 0, 0, 1, 0)
put('Water', 'Water_Lake', 0, 0, 0, 1, 0)
# 하늘을 나는 차의 항로. 말과 다리보다 높게 지난다
rows.append(('L', 'Lake', ';'.join('%.2f,%.2f,%.2f' % (21.5 * math.cos(-a), G + 5.6 + .5 * math.sin(3 * a), 4 + 12.4 * math.sin(-a)) for a in [2 * math.pi * i / 90 for i in range(90)])))
rows.append(('L', 'Shore', ';'.join('%.2f,%.2f,%.2f' % (78 * 1.04 * math.cos(-a), G + 7.5 + 1.2 * math.sin(4 * a), 48 * 1.06 * math.sin(-a)) for a in [2 * math.pi * i / 180 for i in range(180)])))
finish([(38, -8.5), (-3, 31.5)])

# 발전된 도시 맵: 2026년 한국 도심. 남쪽은 고층 업무 지구, 가운데는 큰 강과 다리, 북쪽은 산과 타워, 한옥 마을.
import os, sys
ERA = 'Modern'
TOWN_CELLS = '''
f1f0ea f7f5ee d5d2c8 b3aea4 d9d6cd ecebe4 aeb0ae 4d5560
f6dc7a f1f2ef 2c3646 34455a 7fc0ea 5a9fd8 b0daf2 3c74b0
26507f 8cc4e0 b5dbe8 7fb3d0 33648f 3f7fb5 2b5577 56708c
7b8fa8 44566f e0644c f08a5c b84a3f f5a27c d7776a f7c9a6
e29a7c f0b24a f6d98c d79c4e ffcf4a 9c6b4b b98559 7b5140
a77250 7cc46a 97d277 62ab57 ffd24d 4f9e72 68b487 3f8463
5dab7c 7cbd92 4b9470 ff5a5f ffc83d 78cb83 9aa3a8 dbe8ee
b4cbe0 8aaac9 f4f6f5 a0aeb6 6d8dab c7705b ee9a76 f1f0ea'''
ISLAND_CELLS = '''
88c66a 8fcb70 9ecd76 7cb761
74aa54 568549 639a4d c9c4b6
c2bcae a49d90 8d867b 7a746b
b0a99b 7f786e 625d56 cbc5b8'''
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'era_lib.py'), encoding='utf-8').read())
random.seed(2026)
NAVY = TEAL3; BLUE = TEAL; PINK = T(7, 3); GINKGO = T(4, 5); TILE_ROOF = T(1, 3); NEON = [CORAL, GOLD, T(1, 2), T(6, 5), T(5, 3)]

# ---------- 길 ----------
S0 = (0, -28.8); J1 = (20, -25); J2 = (46, -6); J3 = (44, 15); J4 = (14, 20); J5 = (-17, 20); J6 = (-49, -9); K = (-20, -15); J7 = (-11, -28.4)
route('A', 'S', 'J1', [S0 + (.2,), (8, -28.4, .1), (14, -27, 0), J1], 'road', 'city')
route('B1', 'J1', 'J2', [J1, (31, -34), (47, -31), (58, -21), (56.5, -9.5), J2], 'road', 'city')
route('B2', 'J1', 'J2', [J1, (23, -16, 2.4), (32, -11.5, 4.4), (40, -10, 3), J2], 'sky', 'city')
route('BR1', 'J2', 'J3', [J2, (45.6, -1, .5), (45, 5.5, .8), (44.4, 11.5, .5), J3], 'road', 'river', {1: 'arch', 2: 'arch'})
route('C1', 'J3', 'J4', [J3, (55, 20), (50, 30), (35, 32), (26, 27.5), (20.5, 22.5), J4], 'road', 'north')
route('C2', 'J3', 'J4', [J3, (33, 15.5), (23, 15.5), J4], 'brick', 'north')
route('D1', 'J4', 'J5', [J4, (11.5, 26, 3), (4, 29.5, 5.6), (-5, 29.5, 5.6), (-14, 27, 2.8), J5], 'trail', 'hill')
route('D2', 'J4', 'J5', [J4, (6, 16), (-6, 15.5), J5], 'brick', 'north')
route('E1', 'J5', 'J6', [J5, (-28, 27), (-42, 28), (-53, 20), (-51.6, 9, .5), (-51, 1, .8), (-50, -5.5, .4), J6], 'brick', 'hanok', {4: 'arch', 5: 'arch'})
route('E2', 'J5', 'K', [J5, (-21, 11.5, .1), (-21.4, 0, .1), (-20.6, -9, .1), K], 'brick', 'river', {1: 'bridge', 2: 'bridge'})
route('F1', 'J6', 'J7', [J6, (-59, -16), (-53, -27), (-38, -32), (-22, -31.4), J7], 'road', 'apartment')
route('F2', 'J6', 'K', [J6, (-39, -13), (-29, -16), K], 'road', 'apartment')
route('G1', 'K', 'J7', [K, (-14.5, -21), J7], 'road', 'city')
route('G2', 'J7', 'S', [J7, (-6, -28.6, .1), S0 + (.2,)], 'road', 'city')
rail_loop(); freeze(); avoid.append((S0[0], S0[1], 7.4))

# ---------- 지형 ----------
RZ = lambda x: 3 + 3 * math.sin(x / 22)
def water(x, z): return max(abs(z - RZ(x)) - 4.6, abs(x) - 63)
def raw(x, z):
    h = G; d = math.hypot((x + 1) / 21, (z - 35) / 12.5)
    if d < 1: h = max(h, G + 12.5 * (1 - d) ** .9 * (1 + .07 * nz(x * 1.7, z * 1.7)))
    d = math.hypot((x + 40) / 13, (z - 38) / 6)
    if d < 1: h = max(h, G + 5 * (1 - d) * (1 + .1 * nz(x * 2, z * 2)))
    return h
def ground_color(x, y, z, up):
    if y < WY - .05 and water(x, z) < 1.4: return T(4, 0) if y < 1.2 else TAN
    if water(x, z) < 1.2 and up < .9: return pick([STONE, T(3, 0)])
    if y > G + 1.2: return pick(ROCKS) if up < .6 else pick([I(3, 0), I(0, 1), I(2, 1), T(3, 5)])
    if ell(x, z) > .85: return pick([I(0, 0), I(1, 0), I(3, 0)])
    if water(x, z) < 3.4: return pick([I(0, 0), I(1, 0), I(2, 0)])   # 강변 잔디
    if z > 12 and x < -20: return pick([T(2, 0), T(0, 0), I(1, 0)])   # 한옥 마을 흙마당
    return pick([KERB, WALK, KERB, T(0, 0), T(2, 0)])
ROAD_STYLE = {'road': (3, 1.5, .45, .1, ASPH, CREAM), 'arch': (3, 1.6, .35, .14, ASPH, WHITE), 'brick': (2, 1.4, .22, .1, T(2, 0), STONE), 'bridge': (2, 1.45, .25, .22, KERB, WHITE), 'trail': (1, 1.35, 0, 0, WOOD2, None), 'sky': (0, 1.4, .25, .12, T(2, 2), WHITE)}
terrain()

def p_road(m, s):
    strip(m, s, -1.5, 1.5, -.25, 0, ASPH)
    for a in (-1, 1): strip(m, s, *sorted((a * 1.5, a * 1.95)), -.25, .1, CREAM); strip(m, s, *sorted((a * 1.33, a * 1.41)), 0, .012, WHITE)
    for r in every(s, 1.75): obox(m, r[0], r[1] + .005, r[2], r[3], r[4], .1, .02, .8, GOLD)
def p_brick(m, s):
    strip(m, s, -1.4, 1.4, -.25, 0, T(5, 3), T(2, 0)); [strip(m, s, *sorted((a * 1.4, a * 1.62)), -.25, .1, STONE) for a in (-1, 1)]
    for r in every(s, .9): obox(m, r[0], r[1] + .005, r[2], r[3], r[4], 2.7, .02, .3, T(7, 3))
def p_trail(m, s):   # 산책로 나무 데크
    strip(m, s, -1.35, 1.35, -.4, -.05, T(7, 4))
    for r in every(s, .42): obox(m, r[0], r[1] - .05, r[2], r[3], r[4], 2.8, .1, .36, pick([WOOD2, T(3, 4)]))
    for a in (-1, 1): strip(m, s, *sorted((a * 1.38, a * 1.46)), .55, .63, WHITE); [m.box(r[0] + r[4] * a * 1.42, r[1] + .28, r[2] - r[3] * a * 1.42, .09, .62, .09, WHITE) for r in every(s, 1.6)]
def p_sky(m, s):   # 유리 난간 공중 보행로
    strip(m, s, -1.4, 1.4, -.4, 0, WHITE, T(2, 2))
    for a in (-1, 1): strip(m, s, *sorted((a * 1.4, a * 1.65)), -.5, .12, WHITE); strip(m, s, *sorted((a * 1.49, a * 1.55)), .12, .62, GLASS[2]); strip(m, s, *sorted((a * 1.45, a * 1.6)), .62, .7, CORAL)
    for r in every(s, 6):
        g = H(r[0], r[2])
        if r[1] - g > 1.5 and pdist(r[0], r[2] - .01) < 9: m.cyl(r[0], g - .3, r[1] - 1.2, r[2], .42, .34, 8, WHITE); m.cyl(r[0], r[1] - 1.3, r[1] - .75, r[2], .4, 1.1, 8, WHITE)
def p_arch(m, s):   # 아치가 있는 한강 다리
    strip(m, s, -1.6, 1.6, -.5, 0, STONE, ASPH); L = s[-1][6] - s[0][6]; c = CORAL if s[0][0] > 0 else BLUE
    for r in every(s, 1.75): obox(m, r[0], r[1] + .005, r[2], r[3], r[4], .1, .02, .8, GOLD)
    for a in (-1, 1):
        strip(m, s, *sorted((a * 1.6, a * 1.95)), -.7, .14, WHITE); P = [(r[0] + r[4] * a * 1.8, r[1] + .1 + 3.1 * math.sin(math.pi * (r[6] - s[0][6]) / L), r[2] - r[3] * a * 1.8) for r in s[::3]] + [(s[-1][0] + s[-1][4] * a * 1.8, s[-1][1] + .1, s[-1][2] - s[-1][3] * a * 1.8)]
        for p, q in zip(P, P[1:]): m.rod(p, q, .17, 6, c)
        for r in list(every(s, 1.5))[1:]: h = 3.1 * math.sin(math.pi * (r[6] - s[0][6]) / L); m.box(r[0] + r[4] * a * 1.8, r[1] + h / 2, r[2] - r[3] * a * 1.8, .06, h, .06, WHITE)
    for r in every(s, 5):
        if water(r[0], r[2]) < -1: m.cyl(r[0], .2, r[1] - .4, r[2], .85, 1.1, 8, STONE)
def p_bridge(m, s):   # 물에 낮게 깔린 보행교
    strip(m, s, -1.45, 1.45, -.4, 0, STONE, KERB); [strip(m, s, *sorted((a * 1.45, a * 1.7)), -.5, .22, WHITE, T(1, 2)) for a in (-1, 1)]
    for r in every(s, 3): m.cyl(r[0], .2, r[1] - .3, r[2], .5, .5, 8, STONE)
build_paths({'road': ('Road', p_road), 'brick': ('Brick', p_brick), 'trail': ('Trail', p_trail), 'sky': ('Skywalk', p_sky), 'arch': ('Arch', p_arch), 'bridge': ('LowBridge', p_bridge)})
# 고가 전철: 지상 철로와 같은 선로를 높이 들어 올린다
LIFT = 3.0; rail[:] = [(x, y + LIFT, z) for x, y, z in rail]
m = M('Path_Rail'); R = rails(m, STONE, T(3, 7), STEEL2)
for a in (-1, 1): strip(m, R, *sorted((a * 1.15, a * 1.32)), -.4, .4, WHITE, T(5, 6))
for r in R[::6]: g = H(r[0], r[2]); m.cyl(r[0], g - .4, r[1] - .6, r[2], .34, .3, 8, STONE); obox(m, r[0], r[1] - .45, r[2], r[3], r[4], 2.3, .35, .7, STONE)
m.make(); quadgrid('Water_Lake', [(x, x + 7, RZ(x + 3.5) - 7.2, RZ(x + 3.5) + 7.2) for x in range(-66, 66, 7)], WY)
PLAZA_TOP = .36; m = M('Plaza_Start'); m.cyl(0, G - .6, G + .06, S0[1], 7.6, 7.6, 32, STONE, CREAM); m.cyl(0, G, G + .12, S0[1], 7, 7, 32, T(3, 7)); m.cyl(0, G, G + .32, S0[1], 5.2, 5.2, 32, CORAL); m.cyl(0, G, G + .34, S0[1], 4.9, 4.9, 32, BLUE); m.cyl(0, G, G + PLAZA_TOP, S0[1], 4.6, 4.6, 32, CREAM)
for i in range(12): a = i * math.pi / 6; m.cyl(6.1 * math.cos(a), G + .1, G + .16, S0[1] + 6.1 * math.sin(a), .4, .4, 8, NEON[i % 5])
m.make()

# ---------- 고층 건물 ----------
def lobby(m, w, d, c): m.box(0, .12, 0, w + .8, .24, d + .8, STONE, KERB); m.box(0, .75, 0, w, 1.05, d, DARK); m.box(0, 1.3, .15, w + .4, .16, d + .4, c); m.box(0, .7, d / 2 + .04, .9, .9, .1, GLASS[2])
def floors(m, x, z, w, d, y0, y1, f, g, fr, rot=0, taper=0, gap=.16):
    n = max(1, round((y1 - y0) / f)); f = (y1 - y0) / n
    for i in range(n):
        a = rot * i; k = 1 - taper * i / n; y = y0 + i * f; obox(m, x, y + (f - gap) / 2, z, math.sin(a), math.cos(a), w * k, f - gap, d * k, g[i % len(g)] if isinstance(g, list) else g); obox(m, x, y + f - gap / 2, z, math.sin(a), math.cos(a), w * k + .16, gap, d * k + .16, fr)
def screen(m, x, y, z, w, h, kind, c):   # 전광판. 글자 대신 그림
    m.box(x, y, z, w + .2, h + .2, .16, DARK); m.box(x, y, z + .07, w, h, .08, c); icon(m, kind, x, y, z + .11, 1, min(w, h) * .95)
m = M('City_TowerGlass'); lobby(m, 3.2, 3.2, WHITE); floors(m, 0, 0, 3, 3, 1.38, 14, .9, [GLASS[0], GLASS[0], GLASS[2]], WHITE); [m.box(a * 1.55, 7.8, b * 1.55, .2, 12.9, .2, WHITE) for a in (-1, 1) for b in (-1, 1)]; m.slab([(-1.55, 14), (1.55, 14), (1.55, 16.2), (-1.55, 14.9)], -1.55, 1.55, GLASS[1], WHITE); m.make()
m = M('City_TowerCurve'); lobby(m, 3.4, 2.8, BLUE)
for i in range(15): y = 1.38 + i * 1.02; k = .8 + .3 * math.sin(math.pi * (i + 2) / 17); m.cyl(0, y, y + .84, 0, 1.7 * k, 1.7 * k, 14, GLASS[i % 2]); m.cyl(0, y + .84, y + 1.02, 0, 1.78 * k, 1.78 * k, 14, WHITE)
m.cyl(0, 16.6, 17.4, 0, 1.4, .7, 14, WHITE); m.cyl(0, 17.4, 19.5, 0, .1, .03, 6, CORAL); m.make()
m = M('City_TowerMedia'); lobby(m, 3.4, 3, CORAL); m.box(0, 5.6, 0, 3.2, 8.4, 2.8, T(1, 3)); m.windows(-.95, 1.42, 2, 1, 7, 1, 1.1, .9, .75, [GLASS[0], GLASS[2], T(0, 1)]); m.windows(0, -1.42, 2, 3, 7, 1, 1.1, .7, .75, GLASS[1]); screen(m, .62, 7.3, 1.46, 1.75, 3.6, 'Play', T(1, 2)); screen(m, .62, 3.6, 1.46, 1.75, 1.9, 'Cup', GOLD); m.box(0, 9.9, 0, 3.4, .3, 3, WHITE); m.box(-.6, 10.5, -.4, 1.2, .9, 1.2, STONE); m.make()
m = M('City_TowerStep'); lobby(m, 3.8, 3.2, GOLD); floors(m, 0, 0, 3.6, 3, 1.38, 6, .9, GLASS[3], WHITE); floors(m, -.5, 0, 2.6, 2.7, 6, 10.4, .9, GLASS[0], WHITE); floors(m, -.9, 0, 1.8, 2.3, 10.4, 13.2, .9, GLASS[2], WHITE)
for x, y in ((1.2, 6.1), (.8, 10.5)): m.box(x, y + .06, 0, .9, .1, 2.4, LEAF3); [m.ico(x, y + .35, z, .36, .36, .36, pick([LEAF, LEAF2]), .1) for z in (-.8, 0, .8)]
m.make()
m = M('City_TowerTwin'); lobby(m, 4.6, 2.8, NAVY); [(floors(m, a * 1.35, 0, 1.75, 2.4, 1.38, h, .85, GLASS[1] if a > 0 else GLASS[3], STEEL), m.box(a * 1.35, h + .3, 0, 1.2, .6, 1.6, WHITE)) for a, h in ((-1, 12.6), (1, 14.6))]; m.box(0, 9, 0, 1.2, 1, 1.4, GLASS[2]); m.box(0, 9.6, 0, 1.3, .16, 1.6, WHITE); m.make()
m = M('City_SuperTower'); lobby(m, 4.4, 4.4, WHITE)   # 붓끝처럼 뾰족한 초고층 타워
for i in range(26): y = 1.38 + i; k = 1 - .62 * (i / 26) ** 1.5; m.cyl(0, y, y + .86, 0, 2.7 * k, 2.68 * k, 8, GLASS[0] if i % 3 else GLASS[2]); m.cyl(0, y + .86, y + 1, 0, 2.78 * k, 2.78 * k, 8, WHITE)
[m.slab([(a * .12, 27.3), (a * 1.0, 27.3), (a * .55, 30.6)], -.8, .8, GLASS[2], WHITE) for a in (-1, 1)]; m.make()
def apt(nm, w, h, stripe, n):   # 아파트 한 동
    m = M(nm); m.box(0, .1, 0, w + .8, .2, 2.8, STONE); m.box(0, h / 2, 0, w, h, 2, CREAM); [m.box(a * (w / 2 + .02), h / 2, 0, .1, h, 1.2, stripe) for a in (-1, 1)]
    for i in range(int((h - .7) / .78)): y = .85 + i * .78; m.box(0, y, 1.02, w - .3, .46, .08, GLASS[0] if i % 2 else GLASS[2]); m.box(0, y - .28, 1.1, w - .2, .12, .24, WHITE); m.box(0, y, -1.02, w - .6, .36, .06, GLASS[1])
    for i in range(n + 1): m.box(-w / 2 + .1 + (w - .2) * i / n, h / 2, 1.06, .14, h, .24, stripe if i % 2 == 0 else WHITE)
    m.box(0, h + .1, 0, w + .2, .2, 2.2, stripe); [m.box(x, h + .55, -.2, .9, .8, 1, WHITE) for x in ((-w * .25, w * .25) if n > 2 else (0,))]; m.make()
apt('City_AptA', 4.8, 8.6, BLUE, 4); apt('City_AptB', 3, 11.4, CORAL, 2); apt('City_AptC', 4.2, 10, T(5, 5), 4)
def shop(nm, w, h, wall, items):   # 간판이 층마다 달린 상가
    m = M(nm); m.box(0, .08, 0, w + .3, .16, 3.1, STONE); m.box(0, h / 2, 0, w, h, 2.8, wall); m.box(0, .75, 1.42, w - .4, 1.1, .08, GLASS[2]); m.box(0, .72, 1.47, .7, 1.1, .06, DARK)
    for i, (k, c) in enumerate(items): y = 1.6 + i * 1.3; m.box(0, y, 1.5, w - .1, .6, .24, c); icon(m, k, -w * .32 + (i % 2) * w * .1, y, 1.6, 1, .72); m.box(w * .14, y, 1.63, w * .42, .1, .04, WHITE); m.box(w * .1, y - .16, 1.63, w * .32, .07, .04, WHITE); (y + .68 < h) and m.box(0, y + .66, 1.42, w - .5, .56, .08, GLASS[0])
    screen(m, w / 2 + .32, h * .62, 1.0, .5, 1.5, items[0][0], items[-1][1]); m.box(0, h + .1, 0, w + .15, .2, 2.95, WHITE); m.box(-w * .2, h + .5, -.4, .9, .6, .9, STONE); m.cyl(w * .25, h + .2, h + .9, -.4, .38, .38, 8, T(5, 5)); m.make()
shop('City_ShopA', 3, 4.4, T(7, 3), [('Mug', CORAL), ('Note', NAVY), ('Heart', PINK)]); shop('City_ShopB', 2.8, 5.6, T(5, 0), [('Cup', T(5, 5)), ('Bag', GOLD), ('Play', T(1, 2)), ('Star', NAVY)]); shop('City_ShopC', 3.2, 3.2, T(0, 7), [('Heart', T(1, 2)), ('Cup', NAVY)])
m = M('City_Villa'); m.box(0, .1, 0, 3.2, .2, 3, STONE); m.box(0, 2.2, 0, 2.8, 3, 2.6, T(5, 7)); [m.box(x, .4, z, .22, .8, .22, STONE) for x in (-1.2, 1.2) for z in (-1.1, 1.1)]; m.box(0, .45, -.4, 1.4, .7, 1.4, DARK); m.windows(0, 1.31, 1.5, 2, 2, 1.3, 1.25, .75, .75, GLASS[0], WHITE); [m.box(a * .65, 1.0 + j * 1.25, 1.45, 1.05, .1, .36, WHITE) for a in (-1, 1) for j in (0, 1)]; m.box(0, 3.8, 0, 3, .2, 2.8, WHITE); m.box(-.5, 4.2, -.3, 1.2, .7, 1.2, T(5, 7)); m.box(.8, 4, .5, .8, .12, .8, T(5, 5)); m.make()
m = M('City_Store'); m.box(0, .08, 0, 3, .16, 2.6, STONE); m.box(0, .95, 0, 2.7, 1.7, 2.2, WHITE); m.box(0, .8, 1.12, 2.4, 1.2, .06, GLASS[2]); m.box(0, .75, 1.16, .7, 1.2, .05, GLASS[1]); m.box(0, 1.72, 1.1, 2.8, .5, .3, T(5, 5)); m.box(0, 1.55, 1.27, 2.8, .1, .03, GOLD); icon(m, 'Cup', -.9, 1.74, 1.26, 1, .55); m.box(0, 1.98, 0, 2.9, .14, 2.5, WHITE); m.cyl(.9, .16, .7, 1.75, .06, .06, 5, WHITE); m.cyl(.9, .7, .76, 1.75, .34, .34, 8, CORAL); m.make()
def tiled(m, x, y, z, w, d, h=1.05, c=TILE_ROOF, over=.45):   # 처마 끝이 올라간 기와지붕
    n = 8; W, D = w / 2 + over, d / 2 + over; up = lambda t: .32 * abs(t) ** 2.6; vs = []; fs = []
    for i in range(n + 1): t = -1 + 2 * i / n; q = W * t; r = min(1, max(-1, q / (w / 2 * .86))) * w / 2 * .86; vs += [(x + q, y + up(t), z + D), (x + r, y + h * .42 + up(t) * .35, z + D * .5), (x + r, y + h, z), (x + r, y + h * .42 + up(t) * .35, z - D * .5), (x + q, y + up(t), z - D)]
    for i in range(n): fs += [((5 * i + k, 5 * i + k + 1, 5 * i + 6 + k, 5 * i + 5 + k), c) for k in range(4)] + [((5 * i, 5 * i + 5, 5 * i + 9, 5 * i + 4), WOOD3)]
    fs += [((0, 1, 2, 3, 4), c), ((5 * n, 5 * n + 1, 5 * n + 2, 5 * n + 3, 5 * n + 4), c)]; m.solid(vs, fs); m.box(x, y + h + .05, z, w * .88, .2, .24, T(0, 3)); [m.box(x + a * w * .44, y + h + .14, z, .16, .3, .3, T(0, 3)) for a in (-1, 1)]
m = M('Hanok_A'); m.box(0, .15, 0, 4, .3, 2.7, STONE); m.box(0, .95, -.15, 3.3, 1.35, 1.8, WHITE); [m.box(-1.6 + i * .8, .95, .8, .14, 1.35, .14, WOOD) for i in range(5)]; m.box(0, .38, .85, 3.4, .12, .6, WOOD2); m.windows(0, .77, .98, 4, 1, .8, 1, .56, .95, T(2, 4), WOOD); m.box(0, 1.66, 0, 3.5, .14, 2.1, WOOD); tiled(m, 0, 1.7, 0, 3.5, 2.1); m.make()
m = M('Hanok_B'); m.box(0, .15, 0, 3.8, .3, 3.6, STONE); m.box(-.5, .9, -.9, 2.6, 1.3, 1.3, WHITE); m.box(1, .9, .2, 1.2, 1.3, 3, WHITE); m.windows(-.6, -.24, .9, 3, 1, .72, 1, .5, .9, T(2, 4), WOOD); m.box(1, .85, 1.71, .7, .9, .06, WOOD); tiled(m, -.5, 1.55, -.9, 2.7, 1.4, .85); tiled(m, 1, 1.6, 1.0, 1.4, 1.5, .8); m.cyl(-.9, .3, .75, .9, .25, .3, 8, WOOD3); m.cyl(-.3, .3, .65, 1.1, .2, .25, 8, WOOD3); m.make()
m = M('Hanok_Gate')   # 2층 누각 성문
m.box(0, 1.1, 0, 7, 2.2, 3, STONE, KERB, .06); m.slab([(-.85, 0), (.85, 0), (.85, 1.0), (.5, 1.45), (0, 1.6), (-.5, 1.45), (-.85, 1.0)], -1.6, 1.6, DARK); [m.box(-3 + i * .75, 2.35, z, .5, .3, .2, KERB) for i in range(9) for z in (-1.35, 1.35)]; m.box(0, 2.95, 0, 4.6, 1.4, 1.7, CORAL); [m.box(-2.2 + i * .88, 2.95, .92, .2, 1.4, .2, T(5, 5)) for i in range(6)]; m.box(0, 3.7, 0, 5, .2, 2.1, T(5, 5)); tiled(m, 0, 3.8, 0, 5, 2.1, .8, over=.7); m.box(0, 4.85, 0, 3.6, .8, 1.2, CORAL); m.box(0, 5.3, 0, 3.9, .16, 1.5, T(5, 5)); tiled(m, 0, 5.35, 0, 3.9, 1.6, 1.1, over=.7); m.make()

# ---------- 특수 건물 ----------
m = M('Landmark_Bank'); lobby(m, 4.4, 3.6, GOLD); floors(m, 0, 0, 4.2, 3.4, 1.38, 8.4, 1, [T(1, 2), GLASS[2]], WHITE); [m.box(x, 4.9, 1.74, .22, 7, .2, GOLD) for x in (-2, -1, 1, 2)]; m.box(0, 8.55, 0, 4.6, .3, 3.8, GOLD); m.box(0, 9, 0, 3, .7, 2.4, WHITE); m.rod((0, 10.6, -.18), (0, 10.6, .18), 1.35, 20, GOLD); m.rod((0, 10.6, -.24), (0, 10.6, .24), 1.08, 20, T(4, 4)); plate(m, [(-.62, .55), (-.4, .55), (-.18, -.3), (0, .35), (.18, -.3), (.4, .55), (.62, .55), (.32, -.62), (.08, -.62), (0, -.28), (-.08, -.62), (-.32, -.62)], 0, 10.62, .24, WHITE); plate(m, rect(0, .08, 1.5, .13), 0, 10.62, .24, WHITE, 1, 1, .1); m.box(0, 2.4, 1.84, 2.2, 1, .14, NAVY); icon(m, 'Bank', 0, 2.4, 1.92, 1, 1.05); m.make()
m = M('Landmark_Racecourse')   # 증기 시대의 경마장이 카지노가 됐다
m.box(0, .15, 0, 10.6, .3, 8, STONE, T(3, 7)); m.box(0, .32, 3.2, 2.2, .06, 1.8, CORAL); m.cyl(0, .3, 3.2, -.4, 3.5, 3.5, 20, T(4, 3)); m.cyl(0, 3.2, 3.5, -.4, 3.9, 3.9, 20, GOLD); m.cyl(0, 3.5, 4.6, -.4, 2.9, 2.7, 20, NAVY); [m.box(2.86 * math.cos(a), 4.05, -.4 + 2.86 * math.sin(a), .22, .7, .22, GOLD) for a in [i * math.pi / 8 for i in range(16)]]
for k in range(5): a0, a1 = k * math.pi / 10, (k + 1) * math.pi / 10; m.cyl(0, 4.6 + 2 * math.sin(a0), 4.6 + 2 * math.sin(a1), -.4, 2.8 * math.cos(a0) + .02, 2.8 * math.cos(a1) + .02, 20, GOLD if k % 2 == 0 else CORAL)
m.cyl(0, 6.6, 7, -.4, .3, .25, 8, WHITE); plate(m, star(.85, .36), 0, 7.7, -.45, T(4, 4), 1, 1, .2)
for a in (-1, 1):
    m.box(a * 4.1, 2.3, -.8, 2.2, 4, 4.4, T(5, 7)); m.windows(a * 4.1, 1.42, 1.3, 3, 4, .66, .85, .42, .55, [T(4, 4), GLASS[2], T(6, 5)], GOLD); m.box(a * 4.1, 4.42, -.8, 2.5, .25, 4.7, GOLD)
    for i, c in enumerate((CORAL, NAVY, T(5, 5), CORAL, NAVY)): m.cyl(a * 2.35, .3 + i * .3, .58 + i * .3, 3.15, .62, .62, 12, c); m.cyl(a * 2.35, .58 + i * .3, .6 + i * .3, 3.15, .45, .45, 12, WHITE)
    s = 1.15; c0 = (a * 4.1, 5.35, .4); m.box(*c0, s * 1.5, s * 1.5, s * 1.5, WHITE); [plate(m, disc(.17, 9, u, v), c0[0], c0[1], c0[2] + s * .75, CORAL if a > 0 else DARK, 1, 1, .05) for u, v in (((-.42, -.42), (.42, .42), (0, 0), (.42, -.42), (-.42, .42)) if a > 0 else ((-.42, -.42), (.42, .42), (0, 0)))]; [m.cyl(c0[0] + u, c0[1] + s * .75, c0[1] + s * .75 + .05, c0[2] + v, .17, .17, 8, DARK) for u, v in ((-.35, -.35), (.35, .35))]
m.slab([(-1.9, .3), (-1.5, .3), (-1.5, 2.7), (1.5, 2.7), (1.5, .3), (1.9, .3), (1.9, 3.9), (-1.9, 3.9)], 2.9, 3.4, GOLD) if False else [m.box(a * 1.6, 1.6, 3.1, .4, 2.7, .5, GOLD) for a in (-1, 1)]; m.box(0, 3.35, 3.1, 4, 1.0, .6, CORAL); [m.box(-1.9 + i * .38, y, 3.43, .14, .14, .08, T(4, 4)) for i in range(11) for y in (2.95, 3.75)]; icon(m, 'Dice', 0, 3.35, 3.42, 1, .85); [icon(m, 'Star', a * 1.15, 3.35, 3.42, 1, .8) for a in (-1, 1)]; m.box(0, 1.3, 3.0, 1.6, 2, .1, GLASS[2]); m.make()
m = M('Landmark_Courthouse'); m.box(0, .2, 0, 6.4, .4, 4.8, STONE); [m.box(0, .1 + i * .12, 2.75 - i * .22, 4, .14, .5, KERB) for i in range(3)]; m.box(0, 2.4, -.4, 5.4, 4, 3.4, GLASS[1]); [m.box(x, 2.6, 1.7, .34, 4.4, .5, WHITE) for x in (-2.7, -1.62, -.54, .54, 1.62, 2.7)]; m.box(0, 5, 0, 6.2, .5, 4.6, WHITE); m.box(0, 5.75, -.5, 3.6, 1, 2.8, STONE); m.box(0, 6.3, -.5, 4, .16, 3.2, WHITE); m.box(0, 5.75, 1.0, 1.9, 1.5, .2, NAVY); icon(m, 'Court', 0, 5.78, 1.12, 1, 1.5); m.box(0, 1.2, 1.36, 1.4, 1.8, .1, DARK); m.make()
m = M('Landmark_School')   # 운동장이 있는 학교
m.box(0, .1, 0, 7.4, .2, 6.4, T(2, 0)); m.box(0, 2.1, -1.9, 6.6, 3.8, 1.9, T(5, 7)); m.box(0, 4.08, -1.9, 6.9, .2, 2.2, WHITE); m.windows(0, -.93, 1.2, 7, 3, .88, 1.15, .6, .7, GLASS[0], WHITE); m.box(0, 2.7, -1.6, 1.7, 5.2, 2, WHITE); plate(m, disc(.55, 16), 0, 4.55, -.58, NAVY); plate(m, disc(.44, 16), 0, 4.55, -.58, WHITE, 1, 1, .1); plate(m, rect(0, .13, .07, .3), 0, 4.55, -.58, DARK, 1, 1, .13); plate(m, rect(.1, 0, .24, .07), 0, 4.55, -.58, DARK, 1, 1, .13); m.box(0, 5.4, -1.6, 2, .2, 2.3, BLUE); icon(m, 'School', 0, 3.2, -.58, 1, 1.15); m.box(0, .95, -.56, .9, 1.4, .08, DARK)
m.cyl(0, .2, .24, 1.3, 1, 1, 4, T(2, 0)); L = lambda r: [(math.copysign(1.6, math.cos(t)) + r * math.cos(t), 1.35 + r * math.sin(t)) for t in [2 * math.pi * (i + .5) / 20 for i in range(20)]]
for r, y, c in ((1.55, .26, CORAL), (1.1, .3, LEAF)): P = L(r); vs = [(x, q, z) for q in (.1, y) for x, z in P]; m.solid(vs, [(tuple(range(20)), c), (tuple(range(20, 40)), c)] + [((i, (i + 1) % 20, 20 + (i + 1) % 20, 20 + i), c) for i in range(20)])
[(m.box(a * 2.2, .7, 1.35 - .4, .08, .8, .08, WHITE), m.box(a * 2.2, .7, 1.35 + .4, .08, .8, .08, WHITE), m.box(a * 2.2, 1.1, 1.35, .08, .08, .88, WHITE)) for a in (-1, 1)]; m.make()
m = M('Landmark_SubwayEntrance')   # 유리 지붕 지하철 출입구
m.box(0, .1, 0, 3.6, .2, 4.6, STONE, KERB); m.box(0, .22, .2, 2, .06, 3.6, DARK); [m.box(0, .24 - .0 + .06 * i, 1.7 - i * .32, 1.9, .06, .3, STONE) for i in range(3)]; [(m.box(a * 1.15, .75, 0, .16, 1.1, 4, WHITE), m.box(a * 1.15, 1.6, -.1, .06, .9, 3.8, GLASS[2])) for a in (-1, 1)]; m.box(0, 1.2, -1.95, 2.4, 2, .16, GLASS[1]); m.prism([(-2.2, 2.25), (2.4, 3.1), (2.4, 3.25), (-2.2, 2.4)], -1.4, 1.4, GLASS[2], WHITE, (1, 3)); [m.box(a * 1.25, 1.7, 1.95, .14, 2.9, .14, WHITE) for a in (-1, 1)]; m.box(0, 2.62, 2.35, 2.7, .55, .16, T(5, 5)); icon(m, 'Subway', 0, 2.64, 2.44, 1, .62)
m.cyl(1.75, .2, 3.6, 2, .08, .07, 6, STEEL2); m.rod((1.75, 3.9, 1.9), (1.75, 3.9, 2.1), .55, 14, T(5, 5)); icon(m, 'Subway', 1.75, 3.9, 2.11, 1, .85); m.make()
m = M('Landmark_Hospital'); m.box(0, .12, 0, 7, .24, 5, KERB); m.box(0, 1.3, .3, 6.2, 2.2, 3.8, WHITE); m.windows(0, 2.23, 1.6, 6, 1, 1, 1, .7, .8, GLASS[0]); [(floors(m, a * 1.75, -.5, 2.3, 2.4, 2.4, h, .95, GLASS[2] if a < 0 else GLASS[0], WHITE)) for a, h in ((-1, 9), (1, 7.1))]; m.box(0, 5.4, -.5, 1.4, .9, 1.2, GLASS[1]); m.box(-1.75, 7.6, .78, 1.7, 1.7, .16, WHITE); icon(m, 'Cross', -1.75, 7.6, .88, 1, 1.7); m.cyl(1.75, 7.1, 7.45, -.5, 1.35, 1.6, 14, STONE, T(5, 5)); m.cyl(1.75, 7.45, 7.48, -.5, 1.2, 1.2, 14, WHITE); m.box(1.75, 7.5, -.5, .3, .04, 1.3, CORAL); m.box(1.75, 7.5, -.5, 1.3, .045, .3, CORAL); m.box(0, 1.5, 2.6, 2.8, .2, 1.4, CORAL); [m.box(a * 1.2, .8, 3.1, .14, 1.4, .14, WHITE) for a in (-1, 1)]; m.box(0, .8, 2.24, 1.6, 1.2, .08, GLASS[2])
m.box(2.4, .62, 2.9, .8, .6, 1.5, WHITE) ; m.box(2.4, .7, 2.9, .83, .12, 1.53, CORAL); m.box(2.4, 1.0, 2.9, .3, .14, .3, CORAL); m.make()
m = M('Landmark_DepartmentStore')   # 대형 쇼핑몰
m.box(0, .12, 0, 8, .24, 5.6, KERB); m.box(-.9, 2.5, -.3, 5.6, 4.6, 4.4, WHITE); m.cyl(2.3, .24, 5.2, .2, 2.05, 2.05, 18, GLASS[0]); [m.cyl(2.3, y, y + .16, .2, 2.15, 2.15, 18, WHITE) for y in (1.6, 2.8, 4.0, 5.2)]; m.cyl(2.3, 5.36, 6.2, .2, 1.7, .3, 18, GLASS[2]); screen(m, -1.1, 3.25, 1.98, 4.2, 2.3, 'Bag', PINK); [icon(m, 'Heart', -1.1 + a * 1.45, 3.25, 2.08, 1, .8) for a in (-1, 1)]; m.box(-1.1, 1.0, 1.95, 4.6, 1.3, .1, GLASS[2]); m.box(-1.1, 1.85, 2.3, 5, .16, .9, CORAL); [m.box(-3.1 + i * .8, .95, 1.98, .1, 1.3, .12, WHITE) for i in range(6)]; m.box(-.9, 4.9, -.3, 5.8, .22, 4.6, CORAL); m.box(-2, 5.3, -1, 1.6, .7, 1.4, STONE); [m.ico(x, 5.35, .9, .45, .45, .45, c, 0) for x, c in ((-.2, LEAF), (.7, LEAF2), (-3, LEAF))]; m.make()
m = M('Landmark_Prison')   # 현대식 교도소
m.box(0, .1, 0, 8.4, .2, 7.4, STONE); [m.box(a * 3.9, 1.1, 0, .3, 2, 6.8, T(3, 7), WHITE) for a in (-1, 1)]; m.box(0, 1.1, -3.4, 7.8, 2, .3, T(3, 7), WHITE); [m.box(a * 2.6, 1.1, 3.4, 2.6, 2, .3, T(3, 7), WHITE) for a in (-1, 1)]; m.box(0, 1.5, 3.4, 2.6, 2.8, .8, NAVY); m.box(0, .95, 3.82, 1.6, 1.5, .08, STEEL2); [m.box(-.7 + i * .28, .95, 3.88, .07, 1.5, .06, DARK) for i in range(6)]; icon(m, 'Lock', 0, 2.3, 3.82, 1, .95)
m.cyl(0, .2, 4.2, -.3, 1.5, 1.5, 10, WHITE); m.cyl(0, 4.2, 5, -.3, 1.8, 1.8, 10, GLASS[1]); m.cyl(0, 5, 5.3, -.3, 2, 1.6, 10, CORAL); [(m.box(a * 2.2, 1.7, -1.2, 2.2, 3, 2.2, T(0, 7)), m.windows(a * 2.2, -.08, 1, 4, 2, .5, 1.25, .26, .8, DARK, WHITE), m.box(a * 2.2, 3.3, -1.2, 2.4, .2, 2.4, NAVY)) for a in (-1, 1)]
for a in (-1, 1): m.cyl(a * 3.7, .2, 3.6, 3.2, .3, .26, 8, STEEL2); m.cyl(a * 3.7, 3.6, 4.3, 3.2, .6, .6, 8, GLASS[2]); m.cyl(a * 3.7, 4.3, 4.6, 3.2, .75, .3, 8, CORAL)
m.make()
m = M('Landmark_SkyTower')   # 산꼭대기의 서울 타워
m.cyl(0, -1.5, .4, 0, 3, 2.8, 16, STONE, KERB); m.cyl(0, .4, 1.8, 0, 2, 2, 14, GLASS[1]); m.cyl(0, 1.8, 2.05, 0, 2.3, 2.3, 14, WHITE); m.cyl(0, 2.05, 8.2, 0, .72, .58, 12, WHITE); m.cyl(0, 8.2, 8.9, 0, .9, 1.9, 16, T(3, 7)); m.cyl(0, 8.9, 9.9, 0, 1.95, 1.95, 16, GLASS[0]); m.cyl(0, 9.9, 10.1, 0, 2.1, 2.1, 16, WHITE); m.cyl(0, 10.1, 10.9, 0, 1.7, 1.7, 16, GLASS[2]); m.cyl(0, 10.9, 11.3, 0, 1.85, 1.2, 16, WHITE); m.cyl(0, 11.3, 12.8, 0, .55, .45, 10, WHITE)
for i in range(5): m.cyl(0, 12.8 + i * 1.1, 13.9 + i * 1.1, 0, .3 - i * .05, .28 - i * .05, 8, CORAL if i % 2 == 0 else WHITE)
m.make()
for n, k, c in (('Sign_Bank', 'Bank', NAVY), ('Sign_Court', 'Court', NAVY), ('Sign_Casino', 'Dice', T(4, 3))): sign(n, k, c)

# ---------- 소품과 탈것 ----------
m = M('Tree_Ginkgo'); m.cyl(0, 0, 1, 0, .11, .08, 6, WOOD); m.ico(0, 1.75, 0, .72, .95, .72, [GINKGO, GOLD, GINKGO], .1); m.ico(.25, 1.35, .2, .45, .45, .45, GINKGO, .1); m.make()
m = M('Tree_Cherry'); m.rod((0, 0, 0), (.1, 1, 0), .12, 6, WOOD3, .08); [m.ico(x, y, z, r, r * .85, r, [PINK, T(5, 3), PINK], .1) for x, y, z, r in ((0, 1.6, 0, .75), (.5, 1.35, .2, .5), (-.5, 1.4, -.1, .5))]; m.make()
m = M('Tree_Round'); m.cyl(0, 0, .8, 0, .1, .08, 6, WOOD); m.ico(0, 1.35, 0, .68, .68, .68, [LEAF, LEAF2], .08); m.make()
def wheels(m, w, zs, r=.2): [m.rod((a * w - .08, r, z), (a * w + .08, r, z), r, 9, DARK) for a in (-1, 1) for z in zs]
for nm, c in (('Bus_Blue', BLUE), ('Bus_Green', T(5, 5))): m = M(nm); m.box(0, .85, 0, 1.05, 1.25, 3.2, c); m.box(0, 1.05, 0, 1.09, .5, 2.9, GLASS[2]); m.box(0, 1.02, 1.6, .9, .62, .06, GLASS[2]); m.box(0, 1.5, 0, 1.0, .1, 3.1, WHITE); m.box(0, .42, 0, 1.08, .12, 3.22, WHITE); m.box(0, 1.64, -.6, .7, .2, .9, WHITE); wheels(m, .46, (-1, 1), .22); m.make()
for nm, c, t in (('Car_Taxi', T(1, 4), 1), ('Car_White', WHITE, 0), ('Car_Red', CORAL, 0)): m = M(nm); m.box(0, .42, 0, .85, .36, 1.8, c); m.box(0, .74, -.1, .76, .34, 1.0, GLASS[3], c, .14); t and m.box(0, .98, -.1, .3, .14, .16, T(5, 5)); wheels(m, .38, (-.55, .55), .18); m.make()
m = M('Prop_BusStop'); m.box(0, .06, 0, 2.6, .12, 1, STONE); m.box(0, .95, -.42, 2.4, 1.3, .06, GLASS[2]); m.box(0, 1.85, 0, 2.7, .12, 1.2, BLUE); [m.box(a * 1.2, .95, -.4, .08, 1.7, .08, STEEL2) for a in (-1, 1)]; m.box(0, .45, -.2, 1.6, .1, .34, WOOD2); m.box(1.25, .95, .1, .1, 1.3, .7, CORAL); m.make()
m = M('Prop_LampLED'); m.cyl(0, 0, 2.7, 0, .07, .05, 6, STEEL2); m.box(.35, 2.72, 0, .85, .07, .16, STEEL2); m.box(.55, 2.67, 0, .4, .05, .14, T(4, 4)); m.make()
m = M('Prop_FoodTent')   # 포장마차
[m.box(a * .85, .7, b * .55, .07, 1.4, .07, STEEL2) for a in (-1, 1) for b in (-1, 1)]; m.slab([(-1, 1.35), (1, 1.35), (.8, 1.8), (0, 1.98), (-.8, 1.8)], -.7, .7, T(3, 3), CORAL); m.box(0, .45, .1, 1.5, .7, .6, WHITE); m.box(0, .83, .1, 1.6, .08, .7, WOOD2); m.box(-.4, .92, .1, .4, .12, .4, CORAL); m.box(.35, .92, .1, .4, .1, .4, GOLD); m.box(0, .95, -.68, 1.7, 1, .04, T(5, 3)); [m.cyl(x, 0, .36, .85, .15, .15, 7, BLUE) for x in (-.5, .1, .6)]; m.make()
m = M('Prop_Screen'); m.cyl(0, 0, 1.6, 0, .12, .1, 6, STEEL2); screen(m, 0, 2.4, 0, 1.5, 1.4, 'Play', T(1, 2)); m.make()
m = M('Prop_Jar'); [(m.cyl(x, 0, .3 * k, z, .2 * k, .3 * k, 8, WOOD3), m.cyl(x, .3 * k, .55 * k, z, .3 * k, .18 * k, 8, WOOD3), m.cyl(x, .55 * k, .62 * k, z, .24 * k, .2 * k, 8, DARK)) for x, z, k in ((0, 0, 1.1), (.6, .1, .9), (.25, .5, .8))]; m.make()
m = M('Boat_Cruise'); m.prism([(-3, .05), (2.6, .05), (3.4, .7), (-3, .7)], -.95, .95, BLUE, WHITE, (2,)); m.box(0, 1.1, -.4, 1.6, .8, 4, WHITE); m.box(0, 1.15, -.4, 1.64, .4, 3.7, GLASS[0]); m.box(0, 1.55, -.4, 1.8, .1, 4.4, WHITE); m.box(0, 1.9, .5, 1.1, .6, 1.2, GLASS[2]); m.box(0, 2.25, .5, 1.3, .1, 1.4, CORAL); m.make()
m = M('Boat_Swan'); m.ico(0, .25, 0, .5, .35, .8, WHITE); m.rod((0, .4, .55), (0, 1.15, .75), .12, 6, WHITE); m.ico(0, 1.2, .8, .17, .15, .2, WHITE); m.rod((0, 1.17, .95), (0, 1.12, 1.15), .06, 5, T(3, 3), .01); m.box(0, .95, -.25, .8, .06, .8, CORAL); [m.box(a * .33, .7, -.25, .05, .5, .05, STEEL2) for a in (-1, 1)]; m.make()
m = M('Metro_Head'); m.prism([(-1.7, .2), (1.6, .2), (1.75, .9), (1.2, 1.85), (-1.7, 1.85)], -.72, .72, WHITE); m.box(0, .6, -.05, 1.48, .3, 3.3, T(5, 5)); m.prism([(1.72, 1.0), (1.3, 1.68), (1.36, 1.72), (1.79, 1.02)], -.55, .55, DARK); [m.box(a * .73, 1.3, -.6 + i * .8, .04, .5, .55, GLASS[3]) for a in (-1, 1) for i in range(2)]; m.box(0, 1.9, -.4, 1, .12, 2, STEEL2); m.make()
m = M('Metro_Car'); m.box(0, 1.02, 0, 1.44, 1.65, 3.4, WHITE); m.box(0, .6, 0, 1.48, .3, 3.4, T(5, 5)); [m.box(a * .73, 1.3, -1.15 + i * .76, .04, .5, .5, GLASS[3]) for a in (-1, 1) for i in range(4)]; m.box(0, 1.9, 0, 1, .12, 2.4, STEEL2); m.make()
m = M('Metro_Tail'); m.prism([(1.7, .2), (-1.6, .2), (-1.75, .9), (-1.2, 1.85), (1.7, 1.85)], -.72, .72, WHITE); m.box(0, .6, .05, 1.48, .3, 3.3, T(5, 5)); [m.box(a * .73, 1.3, -.2 + i * .8, .04, .5, .55, GLASS[3]) for a in (-1, 1) for i in range(2)]; m.make()

# ---------- 특수 건물 배치 ----------
lm('Landmark_SkyTower', '전망대', -1, 35.2, 3.2, tile=(0, 29.5))
lm('Landmark_Bank', '은행', 29, -26, 2.8, sign='Sign_Bank', tile=(27, -31.5)); lm('Landmark_DepartmentStore', '백화점', 45.5, -22.5, 4.2, tile=(44, -32)); lm('Landmark_SubwayEntrance', '지하철_강남역', 62.8, -13, 2.2, -90, tile=(58, -14))
lm('Landmark_Racecourse', '경마장', 38, 23.4, 5.2, sign='Sign_Casino', tile=(33, 15.5)); lm('Landmark_SubwayEntrance', '지하철_광장역', 9, -20.6, 2.2, tile=(10, -28)); lm('Landmark_Courthouse', '법원', -6, -17.5, 3.2, sign='Sign_Court', tile=(-15, -20.5))
lm('Landmark_School', '학교', -43.5, 18, 4.0, tile=(-53, 17)); lm('Landmark_Hospital', '병원', -40, -22, 3.7, tile=(-36, -14)); lm('Landmark_Prison', '감옥', -29, 35, 4.0, tile=(-32, 28)); lm('Landmark_SubwayEntrance', '지하철_주택역', -51.5, -18.5, 2.2, -90, tile=(-56, -22))
put('Buildings', 'Hanok_Gate', -30, 21.2, 180); avoid.append((-30, 21.2, 3.4)); put('Buildings', 'City_SuperTower', 29, -4.4, 180); avoid.append((29, -4.4, 2.9))
put('Props', 'Boat_Cruise', 12, RZ(12) + .3, 80, 1, WY - .02); [put('Props', 'Boat_Swan', x, RZ(x) + d, a, 1, WY - .05) for x, d, a in ((-6, 2, 30), (-10, -1.5, -40), (-36, 1, 70), (30, 2, 120))]
sx, sz = S0; put('Props', 'Start_Gate', sx, sz + 5.2, 0, .62, G + .1); [put('Props', 'Tree_Ginkgo', a * 6, sz + b, 0, 1, G + .1) for a in (-1, 1) for b in (-3.2, 3.2)]

# ---------- 채우기 ----------
SHOPS = [('City_ShopA', 1.95, 4.8, 9), ('City_ShopB', 1.9, 6, 8), ('City_ShopC', 2.0, 3.6, 8), ('City_Store', 1.7, 2.1, 5)]
TOWERS = [('City_TowerGlass', 2.3, 16.2, 6), ('City_TowerCurve', 2.2, 18, 4), ('City_TowerMedia', 2.3, 11, 5), ('City_TowerStep', 2.6, 13.2, 5), ('City_TowerTwin', 2.8, 15, 4)]
APTS = [('City_AptA', 2.9, 9.4, 9), ('City_AptB', 2.1, 12.2, 9), ('City_AptC', 2.6, 10.8, 8)]
print('tower', fill(TOWERS, (12, 72, -42, 3), yaw=180, near_path=16), 'towerN', fill(TOWERS, (26, 66, 18, 40), yaw=180, chance=.8), 'apt', fill(APTS, (-72, -12, -42, 0), yaw=180, near_path=16))
print('hanok', fill([('Hanok_A', 2.5, 2.9, 14), ('Hanok_B', 2.4, 2.7, 12)], (-66, -18, 9, 38), near_path=13), 'shopN', fill(SHOPS, (-14, 62, 9, 34), near_path=7), 'shopS', fill(SHOPS + [('City_Villa', 1.9, 4.6, 10)], (-70, 70, -42, 0), near_path=9))
def car(R, s, k, side=1, o=2.65):
    r = min(routes[R], key=lambda q: abs(q[6] - s)); x, z = r[0] + r[4] * o * side, r[2] - r[3] * o * side
    if pdist(x, z) > 2.2 and all(math.hypot(x - a, z - b) > c + .8 for a, b, c in avoid): put('Props', k, x, z, math.degrees(math.atan2(r[3], r[4])) + (0 if side > 0 else 180), 1); avoid.append((x, z, 1.5))
for R, s, k in (('B1', 16, 'Bus_Blue'), ('B1', 27, 'Car_Taxi'), ('B1', 40, 'Bus_Green'), ('B1', 52, 'Car_White'), ('C1', 12, 'Car_Taxi'), ('C1', 26, 'Bus_Blue'), ('F1', 14, 'Bus_Green'), ('F1', 26, 'Car_Red'), ('F1', 40, 'Bus_Blue'), ('F2', 8, 'Car_White'), ('F2', 17, 'Car_Taxi'), ('G1', 6, 'Car_Red'), ('A', 13, 'Car_Taxi')): car(R, s, k, 1); car(R, s + 5, pick(['Car_White', 'Car_Red', 'Car_Taxi']), -1)
for R, s in (('B1', 21, ), ('F1', 32), ('C1', 20)): car(R, s, 'Prop_BusStop', -1, 2.9)
for R, d, o in (('B1', 5, 2.5), ('F1', 5, 2.5), ('C1', 5, -2.5), ('F2', 5, -2.5), ('A', 5, -2.5)): along(R, d, o, 'Tree_Ginkgo', 1.05)
for R, o in (('B1', -2.5), ('F1', -2.5), ('A', 2.5), ('G1', 2.5)): along(R, 9, o, 'Prop_LampLED')
along('C2', 4.5, 2.4, 'Prop_FoodTent', 1, 3, 180); along('D2', 5, -2.4, 'Prop_FoodTent', 1, 3, 180); along('D2', 4, 2.3, 'Tree_Cherry', 1, 2)
print('river', scatter([('Tree_Cherry', .9, 1.2), ('Tree_Cherry', .9, 1.2), ('Tree_Round', .9, 1.2)], 5000, 46, lambda x, z: .8 < water(x, z) < 4.2 and abs(x) < 62, .7), 'hill', scatter([('Tree_CoastalPine', 1.2, 1.8), ('Tree_Round', 1, 1.4), ('Tree_HoneyLocust', 1.1, 1.5)], 6000, 74, lambda x, z: raw(x, z) > G + .5, .8, 1.5))
print('jar', scatter([('Prop_Jar', 1, 1.2)], 900, 12, lambda x, z: x < -20 and z > 12, .5), 'street', scatter([('Tree_Ginkgo', .9, 1.15), ('Tree_Round', .9, 1.2), ('Prop_LampLED', 1, 1)], 4000, 70, lambda x, z: z < 1, .8), 'screen', scatter([('Prop_Screen', 1, 1)], 400, 4, lambda x, z: x > 12 and z < 0 and pdist(x, z) < 5, 1), 'edge', scatter([('Tree_Round', 1, 1.4), ('Tree_CoastalPine', 1.2, 1.7), ('Tree_HoneyLocust', 1.1, 1.5)], 4000, 60, lambda x, z: ell(x, z) > .7, .9))
for k in [o.name for o in objs if o.name.split('_')[0] in ('Terrain', 'Path', 'Plaza')]: put('Terrain', k, 0, 0, 0, 1, 0)
put('Water', 'Water_Lake', 0, 0, 0, 1, 0)
finish([(40, -10), (-46, 27)])

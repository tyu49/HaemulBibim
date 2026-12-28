# 증기 시대 & 서부 시대 맵. 서쪽은 서부 마을, 동쪽은 증기 공업 도시, 북쪽은 협곡과 광산.
import os, sys
ERA = 'Steam'
TOWN_CELLS = '''
f0dcb4 f3e2bd d9a866 b07a4a d8b98a e2c79a b08e6c 9a7657
f0c46a efd9b0 3f3230 4a3a36 f6c866 d99a44 f9dc94 7a5234
6b3f2c c98f5a dcb27c b98352 8c4a34 9a5238 5e3a2e 6d5a52
7d6a62 54433e b4553a cf7448 8f3f2e dd8a52 b9654a eab27c
c77f56 d99c3f eecb80 bf8440 e9b94e 8d5c3a a8703f 6b4230
9a6238 a9a64e bdb55c 8a9145 cbbd66 6f8550 879a5c 566f45
7c8f52 98a560 647a48 c8452f e0a63a 93a356 8d8078 e8dcc4
b39b86 8e7768 f2e6cc a08c7c 7b665b a85a3c d98a55 f0dcb4'''
ISLAND_CELLS = '''
e6b877 ecc286 f0cd95 d9a761
ce9a58 a97a45 b98a4f d59961
d97f4c c0623a a84e31 8c3e2a
b5563a 84392a 6b2d24 cb7444'''
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'era_lib.py'), encoding='utf-8').read())
random.seed(1885)
BRASS = GOLD; IRON = DARK; BRICK = RED1; BRICK2 = RED3; LIT = GLASS[0]; LIT2 = GLASS[2]

# ---------- 길 ----------
S0 = (0, -28.8); J1 = (20, -26); J2 = (50, 8); J3 = (-24, 14); J4 = (-46, -6); J5 = (-13, -28)
route('A', 'S', 'J1', [S0 + (.2,), (8, -28.6, .1), (14, -28, 0), J1], 'brick', 'city')
route('B1', 'J1', 'J2', [J1, (34, -34), (50, -27), (60, -14), (59, -1), J2], 'brick', 'city')
route('B2', 'J1', 'J2', [J1, (24, -16, 1.8), (32, -9, 4.2), (42, -5, 4.2), (49, 0, 2), J2], 'sky', 'city')
route('C1', 'J2', 'J3', [J2, (58, 16, 1.4), (52, 27, 4.6), (40, 31, 7), (26, 31, 7), (12, 30, 7), (-8, 29, 7), (-18, 31, 6), (-26.5, 27, 4), (-26, 20, 1.6), J3], 'dirt', 'canyon', {5: 'trestle'})
route('C2', 'J2', 'J3', [J2, (38, 14), (26, 12.5), (13, 14.5), (7, 14.5, -.25), (-3, 14.5, -.25), (-12, 15), J3], 'dirt', 'canyon', {4: 'stones'})
route('D1', 'J3', 'J4', [J3, (-34, 14.5), (-44, 21.5), (-55, 18.5), (-61, 8), (-56, -3), J4], 'dirt', 'west')
route('D2', 'J3', 'J4', [J3, (-22, 5), (-29, -2), (-38, -4), J4], 'dirt', 'west')
route('E1', 'J4', 'J5', [J4, (-43, -14), (-32, -16), (-20, -14.5), (-14, -20), J5], 'plank', 'west')
route('E2', 'J4', 'J5', [J4, (-55, -14), (-51, -26), (-36, -30), (-22, -31), J5], 'dirt', 'west')
route('F', 'J5', 'S', [J5, (-8, -28.6, .1), S0 + (.2,)], 'dirt', 'west')
rail_loop(); freeze(); avoid.append((S0[0], S0[1], 7.4))

# ---------- 지형 ----------
def water(x, z):
    d = (math.hypot((x - 4) / 12, (z + 6) / 8) - 1) * 9
    if -4 < z: d = min(d, max(abs(x - 2) - 3.4, z - 35.4))
    return d
BUTTE = [(-46, 35, 8, 10), (-13, 40, 6, 13), (17, 40, 6, 12.5), (32, 39, 5, 10), (62, 26, 5, 8), (-66, 14, 4, 7), (-34, 36, 5, 8), (-69, -8, 3.4, 5), (46, 38, 5, 9)]
def raw(x, z):
    h = G + .3 * max(0, nz(x, z)) * sm(2, 10, z)
    mesa = 7 * sm(19.5, 23, z) * sm(-17, -11, x) * (1 - sm(43, 50, x)); h = max(h, G + mesa)
    for px, pz, r, ph in BUTTE:
        d = math.hypot(x - px, z - pz) / r * (1 + .1 * nz(x * 1.6, z * 1.6))
        if d < 1: h = max(h, G + ph * (.55 * sm(1, .8, d) + .45 * sm(.68, .5, d)))
    return h
STRATA = [I(0, 2), I(1, 2), I(3, 3), I(2, 2), I(0, 3), I(0, 2), I(3, 2)]
def ground_color(x, y, z, up):
    if y < WY - .05 and water(x, z) < 1.4: return T(4, 0) if y < 1.2 else TAN
    if up < .78: return STRATA[int((y + .6 * math.sin(x * .2)) / 1.35) % 7]   # 지층 줄무늬
    if water(x, z) < 3.2 and y < G + 1: return pick([LEAF, T(1, 5), T(2, 5)])
    if x > 14 and z < 11 and ell(x, z) < .9 and y < G + .6: return pick([T(6, 0), T(3, 7), T(0, 7), T(6, 0)])
    if y > G + 3: return pick([I(0, 0), I(1, 0), I(3, 1), I(3, 0)])
    return pick([I(0, 0), I(1, 0), I(2, 0), I(0, 0), I(3, 0)])
ROAD_STYLE = {'brick': (3, 1.35, .27, .1, T(7, 0), STEEL2), 'dirt': (2, 1.35, 0, 0, T(2, 0), None), 'plank': (1, 1.3, 0, 0, WOOD2, None), 'sky': (0, 1.4, .22, .1, STEEL2, BRICK2), 'trestle': (2, 1.35, 0, 0, WOOD, None), 'stones': (2, 1.35, 0, 0, T(2, 0), None)}
terrain()

def p_brick(m, s): strip(m, s, -1.35, 1.35, -.25, 0, T(7, 0)); [strip(m, s, *sorted((a * 1.35, a * 1.62)), -.25, .1, STEEL2) for a in (-1, 1)]; [obox(m, r[0], r[1] + .01, r[2], r[3], r[4], 2.6, .04, .1, T(3, 7)) for r in every(s, 1.1)]
def p_dirt(m, s):
    strip(m, s, -1.35, 1.35, -.25, 0, TAN2, T(2, 0))
    for a in (-1, 1): strip(m, s, *sorted((a * .55, a * .8)), 0, .015, T(3, 4))   # 마차 바큇자국
    for r in every(s, 1.7): a = pick((-1, 1)); m.ico(r[0] + r[4] * a * 1.45, r[1], r[2] - r[3] * a * 1.45, .24, .18, .24, pick([ROCKS[1], ROCKS[2], T(6, 0)]), .1)
def p_plank(m, s):
    strip(m, s, -1.3, 1.3, -.3, -.06, WOOD3)
    for r in every(s, .42): obox(m, r[0], r[1] - .05, r[2], r[3], r[4], 2.8, .1, .36, pick([WOOD, WOOD2, T(3, 0)]))
def p_sky(m, s):   # 놋쇠 난간이 있는 철제 고가길, 옆에 증기 파이프
    strip(m, s, -1.4, 1.4, -.28, 0, IRON, STEEL2)
    for a in (-1, 1):
        strip(m, s, *sorted((a * 1.4, a * 1.62)), -.45, .1, BRICK2); strip(m, s, *sorted((a * 1.46, a * 1.56)), .62, .72, BRASS)
        for r in every(s, 1.6): m.box(r[0] + r[4] * a * 1.51, r[1] + .36, r[2] - r[3] * a * 1.51, .09, .6, .09, BRASS)
    strip(m, s, -.5, -.1, -.75, -.4, BRASS); strip(m, s, .2, .45, -.7, -.42, RED2)
    for r in every(s, 5.5):
        g = H(r[0], r[2])
        if r[1] - g > 1.4:
            for a in (-1, 1): m.rod((r[0] + r[4] * a * 1.1, g - .2, r[2] - r[3] * a * 1.1), (r[0] + r[4] * a * .8, r[1] - .3, r[2] - r[3] * a * .8), .14, 6, IRON)
            obox(m, r[0], (g + r[1]) / 2, r[2], r[3], r[4], 2, .14, .14, IRON)
def p_trestle(m, s):   # 협곡을 건너는 목조 교각
    for r in every(s, .42): obox(m, r[0], r[1] - .06, r[2], r[3], r[4], 2.7, .12, .36, pick([WOOD, WOOD2]))
    for a in (-1, 1): strip(m, s, *sorted((a * 1.0, a * 1.2)), -.4, -.12, WOOD3); strip(m, s, *sorted((a * 1.27, a * 1.35)), .7, .8, WOOD3); [m.box(r[0] + r[4] * a * 1.31, r[1] + .3, r[2] - r[3] * a * 1.31, .11, .9, .11, WOOD3) for r in every(s, 1.5)]
    for r in every(s, 2.4):
        g = max(.4, H(r[0], r[2], False)) - .3
        if r[1] - g < 1.5: continue
        P = lambda a, t: (r[0] + r[4] * a * (1.05 + 1.1 * t), r[1] - .3 + (g - r[1] + .3) * t, r[2] - r[3] * a * (1.05 + 1.1 * t))
        for a in (-1, 1): m.rod(P(a, 0), P(a, 1), .13, 5, WOOD3)
        n = max(1, round((r[1] - g) / 2.4))
        for i in range(n): m.rod(P(-1, i / n), P(1, (i + 1) / n), .07, 4, WOOD); m.rod(P(1, i / n), P(-1, (i + 1) / n), .07, 4, WOOD); m.rod(P(-1, (i + .999) / n), P(1, (i + .999) / n), .08, 4, WOOD3)
def p_stones(m, s): pass
build_paths({'brick': ('Brick', p_brick), 'dirt': ('Dirt', p_dirt), 'plank': ('Plank', p_plank), 'sky': ('Catwalk', p_sky), 'trestle': ('Trestle', p_trestle), 'stones': ('Dirt', p_stones)})
m = M('Path_Rail'); rails(m, STONE, WOOD3, STEEL2)
for n in nodes:
    if water(n['x'], n['z']) < .4 and n['y'] < G + 1: m.cyl(n['x'], .2, n['y'], n['z'], 1.75, 1.35, 9, pick([ROCKS[1], ROCKS[2]]), T(6, 0))
m.make()
quadgrid('Water_Lake', [(-8.6, 16.6, -14.6, 2.6), (-2.2, 6.2, 2.6, 36)], WY)
fallobj('Water_Fall_Mountain', -.8, 4.8, [(38.4, G + 7.12), (36.4, G + 7.0), (35.7, G + 6.2), (35.2, G + 3), (34.9, WY - .1)])
# 시작 광장: 기관차 전차대
PLAZA_TOP = .36; m = M('Plaza_Start'); m.cyl(0, G - .6, G + .06, S0[1], 7.6, 7.6, 28, BRICK2, STONE); m.cyl(0, G, G + .12, S0[1], 7, 7, 28, T(7, 0)); m.cyl(0, G, G + .32, S0[1], 5, 5, 28, BRASS); m.cyl(0, G, G + PLAZA_TOP, S0[1], 4.6, 4.6, 28, WOOD2)
for i in range(16): a = i * math.pi / 8; m.cyl(5.9 * math.cos(a), G + .1, G + .2, S0[1] + 5.9 * math.sin(a), .22, .18, 6, BRASS)
for i in range(-6, 7): m.box(i * .7, G + .2, S0[1], .05, .03, 2 * math.sqrt(max(0, 4.5 ** 2 - (i * .7) ** 2)), WOOD3)
m.make()

# ---------- 서부 마을 건물 ----------
def porch(m, w, z, y, d, c, posts=4, roof=None):
    m.box(0, .1, z + d / 2, w, .2, d, WOOD2); m.slab([(-w / 2, y), (w / 2, y), (w / 2, y + .14), (-w / 2, y + .14)], z, z + d, roof or c)
    for i in range(posts): x = -w / 2 + .15 + (w - .3) * i / (posts - 1); m.box(x, y / 2 + .1, z + d - .12, .13, y - .1, .13, c)
def frontier(name, w, d, h, wall, trim, crown, icn=None, door=WOOD3, up=True):   # 가짜 정면이 높은 서부 상점
    m = M(name); m.box(0, .08, 0, w + .3, .16, d + .3, WOOD3); m.box(0, h / 2, -.1, w, h, d - .2, wall); m.gable_z(0, h, -.2, w, .9, d - .4, T(1, 3), wall, .15)
    top = h + 1.15; prof = {'step': [(-w / 2 - .1, 0), (w / 2 + .1, 0), (w / 2 + .1, h + .55), (w * .28, h + .55), (w * .28, top), (-w * .28, top), (-w * .28, h + .55), (-w / 2 - .1, h + .55)], 'arch': [(-w / 2 - .1, 0), (w / 2 + .1, 0), (w / 2 + .1, h + .5)] + [(w * .5 * math.cos(a), h + .5 + .85 * math.sin(a)) for a in [math.pi * k / 7 for k in range(1, 7)]] + [(-w / 2 - .1, h + .5)], 'flat': [(-w / 2 - .1, 0), (w / 2 + .1, 0), (w / 2 + .1, h + .95), (-w / 2 - .1, h + .95)]}[crown]
    m.slab(prof, d / 2 - .3, d / 2 - .08, wall); k = {'step': top, 'arch': h + 1.35, 'flat': h + .95}[crown]; m.box(0, k + .04, d / 2 - .16, w * (.62 if crown == 'step' else .4 if crown == 'arch' else 1.08), .16, .4, trim)
    if up: m.windows(0, d / 2 - .06, h * .8, max(2, int(w / 1.3)), 1, 1.15, 1, .55, .75, LIT, trim)
    m.box(0, .85, d / 2 - .04, .85, 1.4, .1, door); m.windows(0, d / 2 - .06, .95, 2, 1, w * .62, 1, .7, .8, LIT2, trim); porch(m, w + .1, d / 2 - .1, h * .55, 1, trim)
    if icn: icon(m, icn, 0, h + .32 if crown != 'arch' else h + .55, d / 2 - .06, 1, 1.25)
    m.make()
frontier('West_Saloon', 4, 3.6, 3.4, T(3, 3), CREAM, 'step', 'Mug', RED1); frontier('West_ShopA', 3, 3, 2.7, T(1, 4), WOOD3, 'flat'); frontier('West_ShopB', 2.8, 3, 3.1, T(5, 2), CREAM, 'arch'); frontier('West_ShopC', 3.1, 3, 2.5, T(0, 4), WOOD3, 'step', 'Note'); frontier('West_ShopD', 2.7, 2.8, 2.9, T(6, 5), CREAM, 'flat')
m = M('West_Cabin'); m.box(0, .08, 0, 3, .16, 2.8, STONE)
for i in range(6): m.box(0, .3 + i * .28, 0, 2.6 + (i % 2) * .16, .26, 2.3 + (1 - i % 2) * .16, WOOD if i % 2 else WOOD2)
m.gable(0, 1.95, 0, 2.7, 1.1, 2.4, T(1, 3), WOOD2); m.box(.2, .8, 1.24, .7, 1.2, .1, WOOD3); m.box(-.75, 1.05, 1.24, .55, .5, .1, LIT); m.box(1, 2.6, -.3, .45, 1.4, .45, STONE, DARK); m.make()
m = M('West_Barn'); m.box(0, 1.2, 0, 3.6, 2.4, 3.6, RED1); m.slab([(-2, 2.4), (2, 2.4), (1.35, 3.5), (0, 4.1), (-1.35, 3.5)], -1.95, 1.95, T(1, 3)); m.slab([(-1.75, 2.39), (1.75, 2.39), (1.2, 3.35), (0, 3.92), (-1.2, 3.35)], -1.98, 1.98, RED1); m.box(0, .95, 1.84, 1.7, 1.8, .1, WHITE); [m.box(a * .42, .95, 1.9, .72, 1.65, .08, RED3) for a in (-1, 1)]; m.box(0, 3, 2, .8, .7, .08, WHITE); m.box(0, 3, 2.04, .62, .52, .08, DARK); m.make()
m = M('West_Windmill'); [m.rod((a * .9, 0, b * .9), (a * .2, 5, b * .2), .08, 4, WOOD3) for a in (-1, 1) for b in (-1, 1)]
for y in (1.4, 2.8, 4): k = .9 - .7 * y / 5; [m.box(0, y, b * k, 2 * k, .08, .08, WOOD) for b in (-1, 1)]; [m.box(a * k, y, 0, .08, .08, 2 * k, WOOD) for a in (-1, 1)]
m.box(0, 5.1, 0, .5, .4, .9, IRON); m.slab([(-.05, 4.9), (.05, 4.9), (.05, 5.5), (-.05, 5.5)], -1.7, -.5, CORAL)
for i in range(10): a = i * math.pi / 5; u = (math.cos(a), math.sin(a)); w = (-u[1], u[0]); plate(m, [(u[0] * r + w[0] * e, u[1] * r + w[1] * e) for r, e in ((.3, -.08), (1.6, -.3), (1.6, .3), (.3, .08))], 0, 5.1, .5, WHITE if i % 2 else CORAL)
m.make()
m = M('West_WaterTower'); [m.rod((a * 1.1, 0, b * 1.1), (a * .8, 3, b * .8), .13, 5, WOOD3) for a in (-1, 1) for b in (-1, 1)]; m.box(0, 1.5, 0, 2, .12, .12, WOOD); m.box(0, 1.5, 0, .12, .12, 2, WOOD); m.cyl(0, 3, 3.2, 0, 1.5, 1.5, 12, WOOD3); m.cyl(0, 3.2, 5.2, 0, 1.3, 1.25, 12, WOOD2); [m.cyl(0, y, y + .12, 0, 1.34, 1.34, 12, IRON) for y in (3.5, 4.3)]; m.cyl(0, 5.2, 6.2, 0, 1.5, .05, 12, RED1); m.make()

# ---------- 증기 도시 건물 ----------
def chimney(m, x, z, h, r=.42, y=0): m.cyl(x, y, y + h, z, r * 1.25, r * .85, 8, BRICK2); m.cyl(x, y + h * .82, y + h * .88, z, r * 1.08, r * 1.08, 8, CREAM); m.cyl(x, y + h, y + h + .25, z, r * 1.12, r * 1.12, 8, IRON)
m = M('Steam_Factory'); m.box(0, .1, 0, 6, .2, 4.4, STONE); m.box(0, 1.5, 0, 5.6, 2.8, 4, BRICK)
for i in range(3): x = -1.87 + i * 1.87; m.slab([(x - .93, 2.9), (x + .93, 2.9), (x - .93, 4)], -2.05, 2.05, BRICK, T(1, 3)); m.box(x - .88, 3.45, 0, .12, .8, 3.6, LIT)
m.windows(0, 2.01, 1.7, 4, 1, 1.3, 1, .8, 1.1, LIT, CREAM); m.box(0, .8, 2.05, 1.5, 1.5, .1, IRON); gear(m, 1.95, 2.55, 2.05, .55, BRASS); gear(m, 1.1, 2.95, 2.05, .34, T(3, 4), 7); chimney(m, -2.2, -1.2, 6.8, .5); chimney(m, -1, -1.4, 5.6, .42); m.make()
m = M('Steam_Boiler'); m.box(0, .12, 0, 4.6, .24, 3.6, STONE); m.rod((-1.9, 1.35, 0), (1.9, 1.35, 0), 1.1, 14, BRASS); [m.rod((x - .08, 1.35, 0), (x + .08, 1.35, 0), 1.17, 14, IRON) for x in (-1.5, 0, 1.5)]; [m.box(x, .4, 0, .3, .6, 1.9, IRON) for x in (-1.2, 1.2)]
m.cyl(.8, 2.2, 3.2, 0, .5, .5, 10, BRASS); m.ico(.8, 3.2, 0, .52, .4, .52, T(3, 4)); chimney(m, -1.1, 0, 3.6, .4, 2.2); m.rod((1.9, 1.7, .4), (2.2, 1.7, 1.4), .15, 6, RED2); m.rod((2.2, 1.7, 1.4), (2.2, .1, 1.4), .15, 6, RED2); gear(m, 0, 1.35, 1.14, .5, CORAL, 8); m.make()
for nm, w, h, wall, trim in (('Steam_BrickA', 3, 5.2, BRICK, CREAM), ('Steam_BrickB', 3.3, 4.2, T(3, 3), T(2, 4)), ('Steam_BrickC', 2.8, 6.2, BRICK2, T(1, 4))):
    m = M(nm); m.box(0, .1, 0, w + .4, .2, 3.4, STONE); m.box(0, h / 2, 0, w, h, 3, wall); m.box(0, h * .36, 0, w + .2, .14, 3.2, trim); m.box(0, h + .08, 0, w + .3, .22, 3.3, trim)
    m.slab([(-w / 2, h + .2), (w / 2, h + .2), (w / 2 - .45, h + 1.2), (-w / 2 + .45, h + 1.2)], -1.45, 1.45, T(1, 3)); m.box(0, h + .72, 1.4, .8, .8, .5, trim); m.box(0, h + .72, 1.66, .5, .5, .06, LIT)
    m.windows(0, 1.52, h * .36 + .75, 3, max(1, int((h * .6) / 1.15)), w * .3, 1.15, .5, .72, [LIT, LIT2, GLASS[3]], trim); m.box(-w * .22, .85, 1.54, .75, 1.4, .1, IRON); m.box(w * .2, .95, 1.54, 1.1, .85, .08, LIT); m.slab([(-w / 2, 1.62), (w / 2, 1.62), (w / 2, 1.74), (-w / 2, 1.74)], 1.5, 2.15, BRASS if nm == 'Steam_BrickB' else T(5, 2)); m.box(w * .3, h + 1.3, -.8, .5, 1.1, .5, BRICK2, IRON); m.make()
m = M('Steam_Gasometer'); m.cyl(0, 0, .25, 0, 2.1, 2.1, 16, STONE); m.cyl(0, .25, 2.7, 0, 1.75, 1.75, 16, RED2); m.cyl(0, 2.7, 3.2, 0, 1.75, .5, 16, RED1)
for i in range(8): a = i * math.pi / 4; m.box(1.98 * math.cos(a), 2, 1.98 * math.sin(a), .16, 3.8, .16, IRON)
[m.cyl(0, y, y + .1, 0, 2.05, 2.05, 16, BRASS) for y in (3.75,)]; m.make()
m = M('Steam_Crane'); m.box(0, .2, 0, 1.8, .4, 1.8, STONE); [m.rod((a * .6, .4, b * .6), (a * .3, 4.4, b * .3), .09, 4, IRON) for a in (-1, 1) for b in (-1, 1)]; [m.rod((a * .55, 1.2 + i, -.5), (-a * .45, 2.2 + i, -.45), .05, 4, IRON) for i in (0, 1.4) for a in (-1, 1)]; m.box(0, 4.7, 0, 1, .8, 1, CORAL); m.rod((0, 4.9, .2), (0, 6.4, 3), .1, 5, BRASS); m.rod((0, 6.4, 3), (0, 3.4, 3), .03, 4, DARK); m.box(0, 3, 3, .8, .7, .8, WOOD2); m.make()
m = M('Steam_Mine'); m.box(0, 1.5, -.6, 4, 3, 2, ROCKS[2], ROCKS[1], .2); [m.ico(uni(-2, 2), uni(.2, 2.2), uni(-1.4, .1), uni(.6, 1), uni(.6, 1), uni(.5, .8), pick(ROCKS[:4]), .15) for _ in range(9)]; m.box(0, .95, .45, 1.6, 1.9, .2, DARK); [m.box(a * .9, 1, .6, .24, 2, .24, WOOD3) for a in (-1, 1)]; m.box(0, 2.1, .6, 2.3, .28, .28, WOOD); plate(m, disc(.32, 8), 0, 2.75, .5, WHITE)
[m.box(a * .3, .06, 1.6, .08, .1, 2.2, STEEL2) for a in (-1, 1)]; [m.box(0, .03, .8 + i * .5, 1, .06, .2, WOOD3) for i in range(4)]; m.box(0, .5, 1.9, .9, .6, 1.1, IRON); m.ico(0, .85, 1.9, .4, .25, .5, BRASS, .15); m.make()

# ---------- 특수 건물 ----------
m = M('Landmark_Bank'); m.box(0, .15, 0, 5.4, .3, 4.6, STONE); m.box(0, 2, -.2, 4.8, 3.4, 3.8, BRICK); m.box(0, 3.85, -.2, 5.2, .3, 4.2, CREAM); m.slab([(-2.6, 4), (2.6, 4), (0, 5.3)], 1.4, 2.2, CREAM); m.slab([(-1.9, 4.12), (1.9, 4.12), (0, 5.05)], 2.15, 2.26, BRICK2)
[m.cyl(x, .3, 3.8, 1.95, .24, .2, 9, CREAM) for x in (-2.1, -1.1, 1.1, 2.1)]; m.box(0, 4.6, -.8, 3, 1.2, 2.2, T(1, 3)); icon(m, 'Bank', 0, 4.5, 2.24, 1, .9)
m.cyl(0, .3, .35, 1.9, .1, .1, 4, IRON); plate(m, disc(1.0, 18), 0, 1.5, 1.72, STEEL2, 1, 1, .2); plate(m, disc(.8, 18), 0, 1.5, 1.72, BRASS, 1, 1, .28); [plate(m, disc(.09, 6, .66 * math.cos(a), .66 * math.sin(a)), 0, 1.5, 1.72, IRON, 1, 1, .34) for a in [i * math.pi / 4 for i in range(8)]]; plate(m, rect(0, 0, .9, .1), 0, 1.5, 1.72, IRON, 1, 1, .4); plate(m, rect(0, 0, .1, .9), 0, 1.5, 1.72, IRON, 1, 1, .4); m.make()
m = M('Landmark_Courthouse'); m.box(0, .15, 0, 5.6, .3, 4.4, WOOD3); m.box(0, 1.8, -.2, 5, 3, 3.6, CREAM); m.gable_z(0, 3.3, -.2, 5, 1.7, 3.6, RED1, CREAM, .3); [m.box(x, 1.8, 2.1, .24, 3, .24, WHITE) for x in (-2.2, -.9, .9, 2.2)]; m.slab([(-2.6, 3.3), (2.6, 3.3), (0, 4.7)], 1.6, 2.35, WHITE); icon(m, 'Court', 0, 3.85, 2.36, 1, .95); m.box(0, 1.2, 1.63, 1.1, 1.9, .1, RED1); m.windows(0, 1.62, 1.9, 2, 1, 3, 1, .7, 1.3, LIT, WHITE)
m.box(0, 5.2, -.4, 1.5, 1.6, 1.5, CREAM); [m.box(a * .6, 6.4, b * .6 - .4, .16, .9, .16, WHITE) for a in (-1, 1) for b in (-1, 1)]; m.ico(0, 6.3, -.4, .36, .4, .36, BRASS); m.cyl(0, 6.8, 7.9, -.4, 1.15, .05, 4, RED1); [m.box(0, .1 + i * .08, 2.7 - i * .2, 2.4, .1, .4, STONE) for i in range(3)]; m.make()
m = M('Landmark_School'); m.box(0, .1, 0, 5, .2, 4.4, STONE); m.box(0, 1.5, -.2, 4.4, 2.7, 3.8, CORAL); m.gable_z(0, 2.85, -.2, 4.4, 1.9, 3.8, T(1, 3), CORAL, .3); m.box(0, 2.6, 1.6, 1.7, 5, 1.3, CORAL); m.box(0, 5.15, 1.6, 2, .16, 1.6, WHITE); [m.box(a * .7, 5.75, 1.6 + b * .5, .16, 1.1, .16, WHITE) for a in (-1, 1) for b in (-1, 1)]; m.ico(0, 5.75, 1.6, .4, .45, .4, BRASS); m.cyl(0, 6.3, 7.6, 1.6, 1.35, .05, 4, T(1, 3)); m.box(0, 1, 2.28, .95, 1.6, .1, WHITE); m.box(0, .98, 2.33, .75, 1.45, .08, WOOD3); icon(m, 'School', 0, 3.6, 2.28, 1, 1.1); m.windows(0, 1.72, 1.5, 2, 1, 3, 1, .75, 1.2, LIT, WHITE); m.make()
m = M('Landmark_SubwayEntrance')   # 증기 기차역
m.box(0, .15, 0, 5, .3, 3.6, STONE); m.box(0, 1.3, -.7, 4.2, 2.1, 1.9, T(1, 4)); m.gable(0, 2.35, -.4, 4.4, 1.25, 3.2, RED1, T(1, 4), .3); m.slab([(-2.5, 2.25), (2.5, 2.25), (2.5, 2.4), (-2.5, 2.4)], .2, 1.7, RED1); [m.box(x, 1.25, 1.5, .14, 2, .14, CREAM) for x in (-2.2, -.75, .75, 2.2)]; m.box(0, 1, .28, .8, 1.5, .08, RED1); m.windows(0, .28, 1.4, 2, 1, 2.6, 1, .8, .8, LIT, CREAM)
m.box(0, 3.5, .5, 1.3, 1.4, 1, T(1, 4)); m.cyl(0, 4.2, 5.1, .5, 1.05, .05, 4, RED1); plate(m, disc(.46, 14), 0, 3.6, 1.02, CREAM); plate(m, rect(0, .12, .07, .32), 0, 3.6, 1.02, DARK, 1, 1, .1); plate(m, rect(.1, 0, .26, .07), 0, 3.6, 1.02, DARK, 1, 1, .1); m.make()
m = M('Landmark_Hospital'); m.box(0, .1, 0, 5, .2, 4, WOOD3); m.box(0, 1.55, -.2, 4.4, 2.7, 3.4, WHITE); m.slab([(-2.3, 0), (2.3, 0), (2.3, 3.7), (1.2, 3.7), (1.2, 4.9), (-1.2, 4.9), (-1.2, 3.7), (-2.3, 3.7)], 1.45, 1.65, WHITE); m.box(0, 4.98, 1.55, 2.7, .16, .4, CORAL); [m.box(a * 1.75, 3.78, 1.55, 1.2, .16, .4, CORAL) for a in (-1, 1)]; icon(m, 'Cross', 0, 3.95, 1.68, 1, 1.5); m.box(0, .95, 1.68, .9, 1.5, .1, CORAL); m.windows(0, 1.66, 1.2, 2, 1, 2.8, 1, .8, .9, LIT, CORAL); m.windows(0, 1.66, 2.6, 3, 1, 1.4, 1, .55, .6, LIT, CORAL); m.slab([(-2.3, 1.95), (2.3, 1.95), (2.3, 2.08), (-2.3, 2.08)], 1.6, 2.6, CORAL); [m.box(x, 1, 2.45, .12, 1.9, .12, WHITE) for x in (-2.1, -.8, .8, 2.1)]; m.make()
m = M('Landmark_DepartmentStore')   # 잡화점
m.box(0, .1, 0, 6.4, .2, 5, WOOD3); m.box(0, 1.9, -.3, 5.8, 3.4, 4, T(2, 4)); m.slab([(-3, 0), (3, 0), (3, 4.4), (1.7, 4.4), (1.3, 5.7), (-1.3, 5.7), (-1.7, 4.4), (-3, 4.4)], 1.65, 1.88, T(2, 4)); m.box(0, 5.8, 1.76, 2.9, .2, .5, T(5, 2)); [m.box(a * 2.4, 4.48, 1.76, 1.5, .18, .5, T(5, 2)) for a in (-1, 1)]; icon(m, 'Bag', 0, 4.95, 1.9, 1, 1.35); m.windows(0, 1.9, 3.3, 4, 1, 1.35, 1, .8, .95, LIT, T(5, 2)); m.box(0, 1, 1.94, 1.1, 1.7, .1, T(5, 2)); m.windows(0, 1.92, 1.15, 2, 1, 3.6, 1, 1.5, 1.15, LIT2, CREAM)
for i in range(8): m.slab([(-3 + i * .75, 2.3), (-2.25 + i * .75, 2.3), (-2.25 + i * .75, 2.42), (-3 + i * .75, 2.42)], 1.85, 3.0, CORAL if i % 2 else WHITE)
[m.box(x, 1.15, 2.85, .12, 2.2, .12, WOOD3) for x in (-2.85, -1, 1, 2.85)]; [m.cyl(x, .2, .95, 2.5, .28, .28, 8, WOOD) for x in (-2.3, 2.3)]; m.box(1.6, .5, 2.5, .6, .6, .6, WOOD2); m.make()
m = M('Landmark_SkyTower')   # 톱니바퀴 시계탑
m.box(0, .2, 0, 5.4, .4, 5.4, STONE); m.box(0, 1.8, 0, 4.4, 2.9, 4.4, BRICK2); m.box(0, 3.3, 0, 4.8, .3, 4.8, BRASS); m.box(0, 7.4, 0, 3, 8, 3, BRICK); [m.box(a * 1.45, 7.4, b * 1.45, .36, 8.1, .36, CREAM) for a in (-1, 1) for b in (-1, 1)]; m.box(0, 11.5, 0, 3.7, .35, 3.7, BRASS); m.box(0, 13.2, 0, 3.3, 3.1, 3.3, CREAM); m.box(0, 14.9, 0, 3.9, .35, 3.9, BRASS); m.cyl(0, 15.05, 18.4, 0, 2.6, .12, 4, T(5, 2)); m.cyl(0, 18.3, 20, 0, .1, .03, 5, BRASS)
for f, z in ((1, 1.68), (-1, -1.68)): plate(m, disc(1.35, 20), 0, 13.2, z, BRASS, f, 1, .1); plate(m, disc(1.15, 20), 0, 13.2, z, WHITE, f, 1, .14); [plate(m, rect(0, .95, .1, .22) if i % 3 else rect(0, .92, .16, .3), 0, 13.2, z, DARK, f, 1, .16) for i in (0,)]; plate(m, [(-.07, -.15), (.07, -.15), (.04, .85), (-.04, .85)], 0, 13.2, z, DARK, f, 1, .2); plate(m, [(-.12, -.07), (.6, -.05), (.6, .05), (-.12, .07)], 0, 13.2, z, CORAL, f, 1, .2)
gear(m, -.35, 5.2, 1.52, .95, BRASS, 10); gear(m, .85, 6.75, 1.52, .6, T(3, 4), 8); gear(m, -.5, 8.0, 1.52, .75, RED2, 9); m.windows(0, 1.52, 10, 2, 1, 1.2, 1, .5, .9, LIT, CREAM); m.box(0, 1.2, 2.24, 1.4, 2, .12, IRON); m.windows(0, 2.22, 1.7, 2, 1, 3, 1, .7, 1.2, LIT, CREAM); m.make()
m = M('Landmark_Racecourse')   # 흙 트랙 경마장
def ring(m, rx0, rz0, rx1, rz1, y0, y1, c, n=36):
    vs = []; fs = []
    for i in range(n): a = 2 * math.pi * i / n; vs += [(r * math.cos(a), y, q * math.sin(a)) for r, q, y in ((rx0, rz0, y0), (rx1, rz1, y0), (rx1, rz1, y1), (rx0, rz0, y1))]
    for i in range(n): fs += [((4 * i + k, 4 * i + (k + 1) % 4, 4 * ((i + 1) % n) + (k + 1) % 4, 4 * ((i + 1) % n) + k), c) for k in range(4)]
    m.solid(vs, fs)
ring(m, .01, .01, 7, 5.2, -.4, .1, TAN2); ring(m, 3.6, 2.2, 6.6, 4.8, 0, .16, T(2, 0)); ring(m, .01, .01, 3.5, 2.1, 0, .2, LEAF)
for rx, rz in ((6.7, 4.9), (3.5, 2.1)):
    for i in range(26): a = 2 * math.pi * i / 26; m.box(rx * math.cos(a), .45, rz * math.sin(a), .1, .7, .1, WHITE)
    ring(m, rx - .05, rz - .05, rx + .05, rz + .05, .68, .78, WHITE)
for i in range(4): m.box(0, .35 + i * .3, -5.4 - i * .5, 6, .6 + i * .3, .55, WOOD if i % 2 else WOOD2)
[m.box(x, 1.9, z, .16, 3.6, .16, WOOD3) for x in (-2.9, 0, 2.9) for z in (-7.2,)]; m.prism([(-7.5, 3.9), (-7.5, 3.75), (-4.7, 3.15), (-4.7, 3.3)], -3.3, 3.3, CORAL); [m.box(x, 1.7, -4.95, .14, 3, .14, WOOD3) for x in (-3, 3)]
for i in range(4): m.box(5.1 - .0, .17, -.45 + i * .3 - 0, .3, .02, .3, WHITE if i % 2 else DARK); m.box(5.4, .17, -.45 + i * .3, .3, .02, .3, DARK if i % 2 else WHITE)
def horse(m, x, z, a, c, j):
    d = (math.cos(a), math.sin(a)); P = lambda f, y, s=0: (x + d[0] * f - d[1] * s, y + .16, z + d[1] * f + d[0] * s)
    m.rod(P(-.45, .75), P(.45, .8), .22, 6, c); m.rod(P(.4, .85), P(.72, 1.35), .13, 5, c); m.rod(P(.66, 1.35), P(1.0, 1.2), .1, 5, c); m.rod(P(-.45, .85), P(-.85, .65), .05, 4, DARK)
    [m.rod(P(f, .7, s), P(f + q, .02, s), .06, 4, c) for f, q in ((-.36, -.25), (.36, .3)) for s in (-.12, .12)]; m.ico(*P(0, 1.2), .16, .24, .16, j); m.ico(*P(.05, 1.52), .13, .13, .13, CREAM)
for i, (c, j) in enumerate(((WOOD3, CORAL), (WHITE, BRASS), (WOOD2, T(5, 5)))): a = 1.15 + i * .42; r = (4.3 + i * .75, 2.9 + i * .72); horse(m, r[0] * math.cos(a), r[1] * math.sin(a), a + math.pi / 2, c, j)
m.make()
m = M('Landmark_Prison')   # 보안관 사무소와 유치장
m.box(0, .1, 0, 6.6, .2, 5, WOOD3); m.box(1.2, 1.6, -.3, 3.8, 3, 3.8, T(3, 0)); m.slab([(-.8, 0), (3.2, 0), (3.2, 4.3), (-.8, 4.3)], 1.5, 1.74, T(3, 0)); m.box(1.2, 4.38, 1.62, 4.3, .18, .5, WOOD3); icon(m, 'Star', 1.2, 3.5, 1.76, 1, 1.5); m.box(1.2, .95, 1.78, .9, 1.55, .1, RED1); m.box(2.45, 1.2, 1.78, .8, .8, .08, LIT); m.box(0, 1.2, 1.78, .7, .8, .08, LIT); m.slab([(-.8, 2.2), (3.2, 2.2), (3.2, 2.34), (-.8, 2.34)], 1.7, 2.7, WOOD3); [m.box(x, 1.1, 2.55, .12, 2.1, .12, WOOD3) for x in (-.65, .5, 1.9, 3.05)]
m.box(-2.1, 1.35, -.3, 2.4, 2.5, 3.8, STONE); m.box(-2.1, 2.7, -.3, 2.7, .25, 4.1, IRON); m.box(-2.1, 1.35, 1.6, 1.7, 1.7, .12, DARK); [m.box(-2.85 + i * .25, 1.35, 1.7, .08, 1.8, .08, STEEL2) for i in range(7)]; m.box(-2.1, 1.35, 1.72, 1.8, .1, .1, STEEL2); icon(m, 'Lock', -2.1, 3.1, 1.6, 1, .8); m.make()
for n, k, c in (('Sign_Bank', 'Bank', RED1), ('Sign_Court', 'Court', T(5, 2)), ('Sign_School', 'School', T(5, 2)), ('Sign_Train', 'Loco', CORAL), ('Sign_Race', 'Race', T(5, 5))): sign(n, k, c)

# ---------- 소품 ----------
for nm, h in (('Prop_CactusA', 1.9), ('Prop_CactusB', 1.35)):
    m = M(nm); c = LEAF3 if nm[-1] == 'A' else T(7, 5); m.cyl(0, 0, h, 0, .26, .24, 7, c); m.ico(0, h, 0, .24, .2, .24, c)
    for a, y in ((1, .75), (-1, 1.05)) if nm[-1] == 'A' else ((1, .6),): m.rod((0, y, 0), (a * .55, y + .05, 0), .15, 6, c); m.rod((a * .55, y, 0), (a * .55, y + .6, 0), .15, 6, c); m.ico(a * .55, y + .62, 0, .15, .13, .15, c)
    m.ico(0, h + .2, 0, .12, .1, .12, CORAL); m.make()
m = M('Prop_DeadTree'); m.rod((0, 0, 0), (.1, 1.2, 0), .16, 5, WOOD3, .1); [m.rod((.1, 1.1, 0), (.1 + a, 1.1 + b, c), .08, 4, WOOD3, .02) for a, b, c in ((.7, .8, .2), (-.6, .9, .1), (.1, 1.1, -.5), (-.2, .7, .6))]; m.make()
m = M('Prop_Barrels'); [(m.cyl(x, 0, .7, z, .26, .26, 8, WOOD), m.cyl(x, .2, .26, z, .29, .29, 8, IRON), m.cyl(x, .5, .56, z, .29, .29, 8, IRON)) for x, z in ((0, 0), (.62, .1), (.28, .52))]; m.make()
m = M('Prop_Crates'); m.box(0, .32, 0, .64, .64, .64, WOOD2); m.box(.72, .26, .1, .52, .52, .52, WOOD); m.box(.3, .86, .05, .44, .44, .44, T(3, 0)); m.make()
m = M('Prop_GasLamp'); m.cyl(0, 0, .3, 0, .2, .14, 6, IRON); m.cyl(0, .3, 2.2, 0, .06, .05, 6, IRON); m.box(0, 2.45, 0, .34, .45, .34, LIT2, None, -.2); m.cyl(0, 2.68, 2.95, 0, .32, .04, 4, BRASS); m.make()
m = M('Prop_Wagon'); m.box(0, .75, 0, 1.1, .4, 2.1, WOOD); m.slab([(.6 * math.cos(a), .95 + .95 * math.sin(a)) for a in [math.pi * k / 7 for k in range(8)]], -1, 1, WHITE)
for x in (-.65, .65):
    for z in (-.7, .7): m.rod((x - .05, .42, z), (x + .05, .42, z), .42, 10, WOOD3); m.rod((x - .07, .42, z), (x + .07, .42, z), .3, 10, T(3, 0))
m.rod((0, .6, 1), (0, .45, 2), .05, 4, WOOD3); m.make()
m = M('Prop_Rocks'); [m.ico(uni(-.6, .6), uni(.1, .3), uni(-.6, .6), uni(.35, .7), uni(.3, .6), uni(.35, .6), pick(STRATA), .15) for _ in range(4)]; m.make()
m = M('Prop_Fence'); [m.box(x, .45, 0, .12, .9, .12, WOOD3) for x in (-1, 0, 1)]; [m.box(0, y, 0, 2.3, .1, .07, WOOD) for y in (.4, .72)]; m.make()
m = M('Steamboat');
m.prism([(-3.2, .1), (3.0, .1), (3.7, .75), (-3.2, .75)], -1, 1, CORAL, WHITE, (2,)); m.box(0, 1.25, -.2, 1.6, 1, 4.6, WHITE); m.box(0, 1.8, -.2, 2, .12, 5.2, RED1); m.box(0, 2.2, .2, 1.3, .7, 3, WHITE); m.box(0, 2.62, .2, 1.6, .12, 3.4, RED1); m.box(0, 2.95, 1.1, .9, .6, .9, WHITE); m.box(0, 3.3, 1.1, 1.1, .1, 1.1, BRASS)
[m.box(s * .82, 1.3, -2 + i * .8, .05, .5, .45, LIT) for i in range(6) for s in (-1, 1)]; [(m.cyl(a * .45, 2.6, 4.7, .1, .17, .17, 8, IRON), m.cyl(a * .45, 4.7, 4.95, .1, .28, .28, 8, BRASS)) for a in (-1, 1)]; m.rod((-.95, .85, -3.7), (.95, .85, -3.7), .85, 10, CORAL); [m.box(0, .85 + .95 * math.sin(a), -3.7 + .95 * math.cos(a), 1.9, .1, .1, WHITE) for a in [i * math.pi / 5 for i in range(10)]]; m.make()
m = M('Airship'); n = 10; prof = [(-4.6, .15), (-3.8, .95), (-2, 1.55), (0, 1.75), (2, 1.5), (3.6, .85), (4.5, .12)]
vs = [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), z) for z, r in prof for i in range(n)]; m.solid(vs, [((k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i), CORAL if i % 2 else CREAM) for k in range(6) for i in range(n)] + [(tuple(range(n)), BRASS), (tuple(range(6 * n, 7 * n)), BRASS)])
m.box(0, -2.3, .2, .9, .7, 2.6, WOOD); m.box(0, -1.88, .2, 1.1, .1, 2.8, BRASS); [m.box(s * .46, -2.25, -.6 + i * .7, .05, .32, .42, LIT) for i in range(3) for s in (-1, 1)]; [m.rod((a * .4, -1.9, b), (a * .8, -1.2, b * 1.3), .04, 4, DARK) for a in (-1, 1) for b in (-.9, 1.3)]
for a in (0, 1, 2, 3): u = (math.cos(a * math.pi / 2 + math.pi / 4), math.sin(a * math.pi / 2 + math.pi / 4)); m.solid([(u[0] * r + e * u[1], u[1] * r - e * u[0], z) for e in (-.05, .05) for r, z in ((.5, -4.4), (1.9, -4.9), (1.9, -3.9), (1, -3.3))], [((0, 1, 2, 3), RED1), ((4, 5, 6, 7), RED1), ((0, 1, 5, 4), RED1), ((1, 2, 6, 5), RED1), ((2, 3, 7, 6), RED1)])
m.make()
# 기차: 앞(+z)으로 달린다
m = M('Train_Engine'); m.box(0, .62, 0, 1.3, .24, 3.6, IRON); m.rod((0, 1.35, -.2), (0, 1.35, 1.7), .58, 12, CORAL); m.rod((0, 1.35, 1.7), (0, 1.35, 1.86), .5, 12, IRON); [m.rod((0, 1.35, z), (0, 1.35, z + .1), .62, 12, BRASS) for z in (.1, .9)]; m.cyl(0, 1.85, 2.5, 1.25, .16, .16, 8, IRON); m.cyl(0, 2.5, 2.95, 1.25, .2, .42, 8, IRON); m.cyl(0, 1.9, 2.2, .5, .22, .2, 8, BRASS); m.box(0, 1.55, -.95, 1.35, 1.6, 1.3, CORAL); m.box(0, 2.42, -.95, 1.6, .14, 1.6, IRON); [m.box(a * .69, 1.8, -.95, .06, .6, .7, LIT) for a in (-1, 1)]; m.box(0, 1.35, 1.9, .3, .3, .12, LIT2); m.prism([(1.7, .2), (2.3, .12), (1.7, .7)], -.6, .6, BRASS)
[m.rod((a * .56, .42, z), (a * .72, .42, z), .42 if z < .5 else .3, 10, DARK2) for a in (-1, 1) for z in (-1.1, -.15, .8, 1.35)]; [m.box(a * .76, .42, -.45, .06, .1, 1.5, BRASS) for a in (-1, 1)]; m.make()
for nm, c in (('Train_CarA', RED1), ('Train_CarB', T(5, 5))): m = M(nm); m.box(0, .55, 0, 1.25, .2, 3.1, IRON); m.box(0, 1.35, 0, 1.35, 1.4, 3, c); m.box(0, 2.12, 0, 1.55, .16, 3.3, CREAM); m.box(0, 2.28, 0, 1, .2, 3, c); [m.box(a * .69, 1.6, -1.05 + i * .7, .06, .55, .45, LIT) for a in (-1, 1) for i in range(4)]; [m.rod((a * .52, .32, z), (a * .66, .32, z), .3, 9, DARK2) for a in (-1, 1) for z in (-1, 1)]; m.make()
m = M('Train_CarC'); m.box(0, .55, 0, 1.25, .2, 2.6, IRON); m.box(0, 1.0, 0, 1.35, .8, 2.5, WOOD); m.ico(0, 1.35, 0, .55, .4, 1.1, DARK, .15); [m.rod((a * .52, .32, z), (a * .66, .32, z), .3, 9, DARK2) for a in (-1, 1) for z in (-.8, .8)]; m.make()

# ---------- 특수 건물 배치 ----------
lm('Landmark_Bank', '은행', 30, -23.5, 2.8, sign='Sign_Bank', tile=(24, -29))
lm('Landmark_SkyTower', '전망대', 31, -.5, 3, tile=(33, -9)); lm('Landmark_SubwayEntrance', '지하철_도시역', 65.2, -9, 2.4, -90, 'Sign_Train', tile=(60.5, -9))
lm('Landmark_DepartmentStore', '백화점', -63.5, -11, 3.1, 110, tile=(-55, -13)); lm('Landmark_Racecourse', '경마장', -46.5, 6.5, 7, sign='Sign_Race', tile=(-46, -6))
lm('Landmark_School', '학교', -36, 24.5, 2.6, tile=(-39, 19)); lm('Landmark_SubwayEntrance', '지하철_자연역', -52, 25.2, 2.2, sign=None, tile=(-53, 22))
lm('Landmark_Courthouse', '법원', -31, -9.5, 2.9, sign='Sign_Court', tile=(-32, -16)); lm('Landmark_Hospital', '병원', -26, -23.4, 2.6, tile=(-25, -31)); lm('Landmark_Prison', '감옥', -41.5, -22, 3.3, tile=(-42, -15))
lm('Landmark_SubwayEntrance', '지하철_마을역', -37, -34.6, 2.0, 0, tile=(-36, -30))
put('Props', 'Steamboat', 5, -7, 65, 1, WY + .02); put('Props', 'Airship', 24, 4, 60, 1.15, G + 19); put('Props', 'Airship', -30, 34, -70, .9, G + 22)
sx, sz = S0; put('Props', 'Start_Gate', sx, sz + 5.2, 0, .62, G + .1); [put('Props', 'Prop_GasLamp', a * 5.8, sz + b, 0, 1, G + .1) for a in (-1, 1) for b in (-3.4, 3.4)]
put('Buildings', 'Steam_Mine', 25, 36.2, 180, 1.2); avoid.append((25, 36.2, 2.6)); put('Buildings', 'Steam_Mine', -21, 36, 180, 1.0); avoid.append((-21, 36, 2.4))

# ---------- 채우기 ----------
west = lambda x0, x1, z0, z1, **k: fill([('West_Saloon', 2.3, 4.6, 2), ('West_ShopA', 1.9, 3.7, 8), ('West_ShopB', 1.8, 4.4, 8), ('West_ShopC', 1.9, 3.7, 8), ('West_ShopD', 1.8, 3.9, 8), ('West_Cabin', 1.7, 3.1, 9), ('West_Barn', 2.3, 4.1, 3), ('West_WaterTower', 1.6, 6.2, 3), ('West_Windmill', 1.4, 6.5, 4)], (x0, x1, z0, z1), **k)
print('west', west(-70, -13, -40, 12, maxhide=0, near_path=9, chance=.8), 'mesa', fill([('West_Cabin', 1.7, 3.1, 14), ('West_WaterTower', 1.6, 6.2, 5), ('West_Windmill', 1.4, 6.5, 6)], (-20, 46, 24, 38), near_path=8, chance=.5))
print('city', fill([('Steam_Factory', 3.4, 7, 6), ('Steam_Boiler', 2.5, 5.8, 5), ('Steam_BrickA', 2.0, 6.4, 10), ('Steam_BrickB', 2.1, 5.4, 10), ('Steam_BrickC', 1.9, 7.4, 9), ('Steam_Gasometer', 2.1, 3.9, 4), ('Steam_Crane', 1.6, 6.4, 3)], (14, 72, -42, 21), near_path=14, chance=.9))
for n_, o in (('A', 2.2), ('B1', 2.25), ('E1', -2.2)): along(n_, 9, o, 'Prop_GasLamp')
for x, z, a in ((-19, -18.6, 70), (-48.5, -18, 20), (-12, 9, 100), (40, 18, 60)):
    if free(x, z, 1): put('Props', 'Prop_Wagon', x, z, a); avoid.append((x, z, 1.4))
print('small', scatter([('Prop_Barrels', .9, 1.1), ('Prop_Crates', .9, 1.2)], 1500, 34, lambda x, z: z < 12 and pdist(x, z) < 5, .6))
print('desert', scatter([('Prop_CactusA', .9, 1.4), ('Prop_CactusB', .9, 1.4), ('Prop_CactusA', .9, 1.3), ('Prop_Rocks', .8, 1.5), ('Prop_DeadTree', .9, 1.3), ('Tree_CoastalPine', 1.2, 1.8)], 9000, 190, lambda x, z: x < 12 or z > 12, 1.0))
print('fence', scatter([('Prop_Fence', 1, 1)], 800, 14, lambda x, z: x < -14 and z < 8, 1.2)); print('oasis', scatter([('Tree_Windswept', 1.2, 1.6), ('Tree_HoneyLocust', 1.1, 1.5)], 2500, 22, lambda x, z: water(x, z) < 5 and z < 12, 1.0))
for k in [o.name for o in objs if o.name.split('_')[0] in ('Terrain', 'Path', 'Plaza')]: put('Terrain', k, 0, 0, 0, 1, 0)
for k in ('Water_Lake', 'Water_Fall_Mountain'): put('Water', k, 0, 0, 0, 1, 0)
finish([(44, 31), (-58, 3)])

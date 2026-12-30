"""폐병원의 소리와 아이콘을 만든다. 외부 음원은 쓰지 않는다.
실행: blender -b --factory-startup --python 이_파일 (PC에 Python이 없어 Blender의 것을 쓴다)
"""
import numpy as np, wave, os
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); OUT = os.path.join(ROOT, 'Audio'); os.makedirs(OUT, exist_ok=True); SR = 44100; rg = np.random.default_rng(13)
T = lambda s: np.arange(int(s * SR)) / SR
noise = lambda n: rg.uniform(-1, 1, n)
sin = lambda f, t: np.sin(2 * np.pi * f * t)
fm = lambda f: np.sin(2 * np.pi * np.cumsum(f) / SR)


def band(x, lo, hi):
    F = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR); F *= 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4); return np.fft.irfft(F, len(x))


def save(name, x, peak=.85):
    x = x / np.abs(x).max() * peak; w = wave.open(os.path.join(OUT, name + '.wav'), 'wb'); w.setparams((1, 2, SR, 0, 'NONE', '')); w.writeframes((x * 32767).astype('<i2').tobytes()); w.close()


def add(buf, at, x, g=1.0):
    i = int(at * SR); n = min(len(x), len(buf) - i)
    if n > 0: buf[i:i + n] += x[:n] * g


def loopadd(buf, at, x, g=1.0):
    i = (int(at * SR) + np.arange(len(x))) % len(buf); np.add.at(buf, i, x * g)


def room(x, tail=1.2, g=.35, lo=150, hi=2600):
    n = int(tail * SR); h = noise(n) * np.exp(-np.arange(n) / SR * 6.5 / tail); h = band(h, lo, hi); h /= np.sqrt((h ** 2).sum()); m = len(x) + n
    return np.concatenate((x, np.zeros(n))) + g * np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(h, m), m)


def ringroom(x, tail=1.8, g=.6):      # 끊김 없이 도는 소리의 울림
    n = len(x); h = np.zeros(n); m = min(n, int(tail * SR)); h[:m] = band(noise(m) * np.exp(-np.arange(m) / SR * 6.5 / tail), 120, 2200); h /= np.sqrt((h ** 2).sum())
    return x + g * np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(h), n)


def thump(t, low, high, fall, decay): return np.sin(2 * np.pi * (low * t + high * (1 - np.exp(-t * fall)) / fall)) * np.exp(-t * decay)


# 텅 빈 병동의 웅웅거림. 24초 동안 이어지고 멀리서 문과 배관이 운다
L = 24.0; t = T(L); k = lambda f: round(f * L) / L; s = np.zeros(len(t))
for f, a, m in ((41, .5, 1), (55, .42, 2), (58.3, .34, 3), (82.5, .16, 2), (116.7, .10, 5), (123.4, .08, 4)): s += sin(k(f), t) * a * (.65 + .35 * sin(m / L, t + f))
air = band(noise(len(t)), 90, 420); air = air / air.std(); s += air * .09 * (.6 + .4 * sin(2 / L, t))
for at, f in ((3.2, 233), (10.9, 185), (17.6, 277)):
    u = T(4.2); e = np.sin(np.pi * u / 4.2) ** 2; g = fm(f * (1 + .012 * sin(.7, u) - .05 * (u / 4.2) ** 2)); loopadd(s, at, (g + .5 * fm(f * 1.498 * (1 + .01 * sin(.9, u)))) * e, .10)
for at in (6.4, 14.2, 21.5):
    u = T(1.4); loopadd(s, at, thump(u, 62, 130, 30, 6) + sum(sin(f, u) * np.exp(-u * 5) * .25 for f in (311, 498, 733)), .35)
save('Ambience', ringroom(s, 2.4, .8), .7)
# 쫓길 때의 음악: 달리는 심장과 갈리는 현, 16박
b = 60 / 148; L = 32 * b; t = T(L); s = np.zeros(len(t)); u = T(.32)
for i in range(32):
    loopadd(s, i * b, np.tanh(2 * thump(u, 46, 150, 34, 13)), .85 if i % 2 == 0 else .5)
    for j in range(2): v = T(.05); loopadd(s, (i + j * .5) * b, band(noise(len(v)), 3000, 9000) * np.exp(-v * 90), .16 + .1 * (j == 0))
for i in range(16):
    v = T(2 * b); root = (55, 55, 58.27, 58.27, 55, 55, 51.9, 65.4)[i // 2]; e = np.minimum(1, (v[-1] - v) / .03) * np.exp(-v * 1.4)
    loopadd(s, i * 2 * b, np.tanh(3 * (sin(root, v) + .5 * sin(root * 2.01, v))) * e, .34)
for i in range(4):
    v = T(8 * b); e = np.clip(v * 1.2, 0, 1) * np.clip((v[-1] - v) * 9, 0, 1) * (.35 + .65 * v / v[-1])
    for f in (622, 659, 698, 932, 988): loopadd(s, i * 8 * b, np.sign(fm(f * (1 + .006 * sin(6.3 + f / 400, v)) * (1 + .03 * (i % 2) * v / v[-1]))) * e, .035)
save('Chase', ringroom(band(s, 30, 7000), 1.0, .3), .85)
# 심장 한 번
t = T(.62); s = thump(t, 47, 62, 30, 14); add(s, .19, thump(T(.4), 42, 46, 30, 17), .7); save('Heartbeat', band(s, 25, 300), .95)
# 내 발소리(타일)와 괴물의 발소리(맨발로 쿵쿵)
for i in range(3):
    t = T(.2); s = thump(t, 95 + i * 9, 160, 80, 36) * .7 + band(noise(len(t)), 700 + i * 150, 4200) * np.exp(-t * (75 + i * 9)) * .7; add(s, .045, band(noise(1800), 1800, 6000) * np.exp(-np.arange(1800) / SR * 110), .25); save(f'Step_{i + 1}', room(s, .5, .22), .6)
for i in range(3):
    t = T(.6); s = np.tanh(2.6 * thump(t, 40 + i * 3, 170, 40, 11)) + band(noise(len(t)), 120, 1500 + i * 200) * np.exp(-t * 34) * .9; save(f'MonsterStep_{i + 1}', room(s, 1.0, .4), .95)
# 괴물의 숨. 고장 난 산소호흡기처럼 들이쉬고 내쉰다
L = 5.0; t = T(L); s = np.zeros(len(t))
for at, d, lo, hi, g in ((.1, 1.7, 500, 2400, .8), (2.3, 2.2, 220, 1100, 1)):
    u = T(d); e = np.sin(np.pi * np.minimum(1, u / d)) ** 1.4; x = band(noise(len(u)), lo, hi); x /= x.std(); loopadd(s, at, x * e * (.7 + .3 * np.sign(sin(23, u))), .3 * g); loopadd(s, at, np.tanh(4 * fm(58 + 9 * sin(3, u) + 6 * rg.standard_normal(len(u)).cumsum() / 900)) * e, .32 * g)
for at in (1.95, 4.65): u = T(.1); loopadd(s, at, sin(1450, u) * np.exp(-u * 60) + band(noise(len(u)), 2000, 7000) * np.exp(-u * 80), .55)
save('Breath', ringroom(s, .9, .3), .8)
# 들켰다: 전구가 켜지며 쇳소리로 울부짖는다
t = T(1.9); f = 180 + 760 * np.clip(t * 5, 0, 1) - 260 * t; s = np.tanh(2.5 * (fm(f * (1 + .05 * sin(27, t))) + .8 * fm(f * 1.414) + .6 * fm(f * 2.09 * (1 + .03 * sin(41, t))) + band(noise(len(t)), 900, 5000) * .9)) * np.clip(t * 30, 0, 1) * np.exp(-t * 2.1)
add(s, 0, np.tanh(3 * thump(T(1.2), 36, 220, 18, 4)), 1.1); save('Alert', room(s, 1.6, .45), .95)
# 붙잡혔다
t = T(1.5); f = 420 + 900 * np.clip(t * 9, 0, 1) + 160 * sin(17, t); s = sum(np.sign(fm(f * r * (1 + .04 * sin(31 + 9 * r, t)))) * a for r, a in ((1, .5), (1.06, .5), (1.52, .4), (2.13, .3))) + band(noise(len(t)), 700, 8000) * 1.3
s = np.tanh(2 * s) * np.clip(t * 60, 0, 1) * np.where(t < .95, 1, np.exp(-(t - .95) * 30)); add(s, 0, np.tanh(4 * thump(t, 31, 260, 15, 3)), 1.4); save('Caught', s, .97)
# 바닥에 패대기친다 / 함정이 다물린다 / 붕대를 감으며 신음한다
t = T(1.0); s = np.tanh(4 * thump(t, 34, 300, 26, 7)) * 1.2 + band(noise(len(t)), 90, 3000) * np.exp(-t * 22) * 1.6
for _ in range(9): u = T(.08); add(s, .05 + rg.uniform(0, .35), band(noise(len(u)), 900, 5000) * np.exp(-u * 60), rg.uniform(.15, .45))
save('Slam', room(s, 1.0, .4), .97)
t = T(.9); s = band(noise(len(t)), 1500, 9000) * np.exp(-t * 60) * 1.4 + sum(sin(f, t) * np.exp(-t * d) * a for f, d, a in ((523, 9, .5), (1217, 12, .45), (2093, 16, .35), (3370, 22, .25))); add(s, .035, np.tanh(3 * thump(T(.3), 70, 240, 50, 20)), .9); save('Trap', room(s, .9, .35), .9)
t = T(.75); s = band(noise(len(t)), 1400, 7000) * (np.exp(-((t - .12) / .06) ** 2) + .8 * np.exp(-((t - .30) / .05) ** 2)) * .8
v = fm(150 + 34 * np.sin(np.pi * t / .75) + 5 * sin(6, t)); g = band(np.tanh(3 * v) + .15 * noise(len(t)), 180, 1300); s += g * np.sin(np.pi * np.clip((t - .15) / .58, 0, 1)) ** 1.5 * .8; save('Help', room(s, .6, .3), .85)
# 퓨즈, 전기, 출구
t = T(.9); s = np.zeros(len(t)); add(s, 0, thump(T(.2), 160, 500, 70, 30) + band(noise(int(.2 * SR)), 1500, 7000) * np.exp(-T(.2) * 60), .9)
for i, f in enumerate((523, 784, 1047)): u = T(.6); add(s, .07 + i * .07, (sin(f, u) + .3 * sin(f * 3, u)) * np.exp(-u * 7), .4)
save('Fuse', room(s, .8, .3), .8)
L = 1.0; t = T(L); s = np.tanh(3 * (sin(120, t) + .5 * sin(240, t) + .35 * sin(360, t))) * .4
for _ in range(9): u = T(.03); loopadd(s, rg.uniform(0, 1), band(noise(len(u)), 2500, 9000) * np.exp(-u * 130), 1.2)
save('Hum', s, .6)
t = T(3.2); s = np.tanh(2 * thump(t, 50, 260, 20, 2.5)) + np.tanh(3 * (sin(60, t) + .6 * sin(120, t) + .4 * sin(180, t))) * np.clip(t * .8, 0, 1) * np.exp(-np.maximum(0, t - 1.6) * 2) * .5
for i, f in enumerate((660, 880, 660, 880, 660, 880)): u = T(.24); add(s, .7 + i * .34, np.sign(sin(f, u)) * np.minimum(1, (u[-1] - u) / .02) * .22)
save('Power', room(s, 1.4, .4), .9)
t = T(.18); save('Buzz', band(np.sign(sin(120, t)) * .5 + noise(len(t)) * .5, 800, 7000) * np.exp(-t * 22), .5)
t = T(.05); save('Click', band(noise(len(t)), 1200, 7000) * np.exp(-t * 160) + sin(1900, t) * np.exp(-t * 130) * .5, .5)
# 철제 사물함 문
t = T(.75); s = fm(310 + 140 * sin(5, t) + 60 * sin(23, t)) * np.exp(-((t - .18) / .13) ** 2) * .35 + band(noise(len(t)), 900, 4500) * np.exp(-((t - .15) / .12) ** 2) * .3
u = T(.4); add(s, .34, sum(sin(f, u) * np.exp(-u * d) for f, d in ((190, 14), (467, 18), (811, 24), (1390, 30))) * .4 + band(noise(len(u)), 300, 4000) * np.exp(-u * 45), 1); save('Locker', room(s, .7, .3), .85)
# 큰 정문: 삐걱이다 쾅 닫힌다
t = T(1.9); q = np.clip(t / 1.0, 0, 1); s = np.tanh(3 * fm(150 + 190 * q + 50 * np.sign(sin(17 + 14 * q, t)))) * band(noise(len(t)), 5, 60) * 6 * (t < 1.05) * np.sin(np.pi * q) ** .5; u = T(.8); add(s, 1.06, np.tanh(3 * (thump(u, 38, 190, 30, 7) + band(noise(len(u)), 80, 2200) * np.exp(-u * 16))), 1.6); save('Door', room(s, 2.0, .5), .95)
t = T(3.0); s = band(noise(len(t)), 40, 700); s = s / s.std() * (np.exp(-t * 1.5) * .5 + .6 * np.exp(-((t - .35) / .16) ** 2)) + np.tanh(3 * thump(t, 30, 120, 12, 2)) * .7; save('Thunder', s, .85)
t = T(.9); save('Throw', band(noise(len(t)), 200, 2200) * np.exp(-((t - .35) / .16) ** 2), .7)
# 끝: 살았다 / 쫓겨났다
s = np.zeros(int(2.6 * SR))
for i, f in enumerate((392, 523, 659, 784, 1047)): u = T(1.6); add(s, i * .11, (sin(f, u) + .4 * sin(2 * f, u) + .2 * sin(3 * f, u)) * np.exp(-u * 2.6), .3)
save('Escape', room(s, 1.2, .35), .8)
s = np.zeros(int(2.2 * SR))
for i, f in enumerate((311, 294, 277, 208)): u = T(.34 if i < 3 else 1.1); add(s, i * .3, np.tanh(2 * (fm(f * (1 + .012 * sin(5.5, u))) + .5 * fm(2 * f * (1 + .012 * sin(5.5, u))))) * np.minimum(1, u * 40) * np.minimum(1, (u[-1] - u) / .06), .4)
save('Fail', room(band(s, 90, 2600), .8, .3), .75)

# ---------- 아이콘: 흰 그림에 투명 배경 ----------
import bpy
N = 256; S = 4; M = N * S; yy, xx = np.mgrid[0:M, 0:M]; X = (xx + .5) / M * 2 - 1; Y = (yy + .5) / M * 2 - 1      # Y는 위가 +
box = lambda cx, cy, w, h, r=.05: np.hypot(np.maximum(np.abs(X - cx) - w + r, 0), np.maximum(np.abs(Y - cy) - h + r, 0)) < r
disc = lambda cx, cy, r: np.hypot(X - cx, Y - cy) < r


def poly(pts):
    inside = np.zeros_like(X, bool); j = len(pts) - 1
    for i in range(len(pts)):
        (x0, y0), (x1, y1) = pts[i], pts[j]
        if y0 != y1: inside ^= ((y0 > Y) != (y1 > Y)) & (X < (x1 - x0) * (Y - y0) / (y1 - y0) + x0)
        j = i
    return inside


def line(x0, y0, x1, y1, w):
    d = np.array((x1 - x0, y1 - y0)); q = np.clip(((X - x0) * d[0] + (Y - y0) * d[1]) / (d @ d), 0, 1); return np.hypot(X - x0 - q * d[0], Y - y0 - q * d[1]) < w


def icon(name, mask):
    a = mask.reshape(N, S, N, S).mean((1, 3)); px = np.ones((N, N, 4), np.float32); px[..., 3] = a; im = bpy.data.images.new(name, N, N, alpha=True); im.pixels = px.ravel(); im.filepath_raw = os.path.join(ROOT, 'UI', name + '.png'); im.file_format = 'PNG'; im.save()


os.makedirs(os.path.join(ROOT, 'UI'), exist_ok=True)
bolt = poly([(.10, .42), (-.26, -.06), (-.03, -.06), (-.10, -.42), (.26, .08), (.03, .08)])
icon('Fuse', (box(0, 0, .40, .56, .08) & ~bolt) | box(0, .74, .46, .13, .06) | box(0, -.74, .46, .13, .06))
door = box(-.28, 0, .46, .82, .04) & ~box(-.28, -.06, .32, .68, .03); arrow = line(-.28, 0, .55, 0, .085) | poly([(.45, .30), (.92, 0), (.45, -.30)])
icon('Exit', door | arrow)
eye = (np.hypot(X, Y + .62) < 1.0) & (np.hypot(X, Y - .62) < 1.0); slash = line(-.66, .66, .66, -.66, .16)
icon('Hide', (eye & ~(disc(0, 0, .34) & ~disc(0, 0, .17)) & ~slash) | line(-.66, .66, .66, -.66, .075))
icon('Watch', eye & ~(disc(0, 0, .34) & ~disc(0, 0, .17)))
icon('Stamina', poly([(.18, .90), (-.56, -.12), (-.06, -.12), (-.18, -.90), (.56, .16), (.06, .16)]))
beam = poly([(.02, .20), (.86, .62), (.86, -.62), (.02, -.20)]); icon('Light', box(-.56, 0, .36, .16, .05) | poly([(-.22, .16), (.0, .30), (.0, -.30), (-.22, -.16)]) | (beam & (np.abs(((X * 5) % 1) - .5) < .34) & (X > .12)))
heart = disc(-.34, .26, .40) | disc(.34, .26, .40) | (poly([(-.70, .08), (.70, .08), (0, -.80)])); icon('Heart', heart)
coin = disc(0, 0, .86) & ~(disc(0, 0, .70) & ~disc(0, 0, .60)) & ~(line(-.40, .24, -.20, -.28, .06) | line(-.20, -.28, 0, .2, .06) | line(0, .2, .20, -.28, .06) | line(.20, -.28, .40, .24, .06) | line(-.46, 0, .46, 0, .04)); icon('Coin', coin)
icon('Clock', (disc(0, 0, .86) & ~disc(0, 0, .70)) | line(0, 0, 0, .46, .075) | line(0, 0, .32, -.16, .075))
# 괴물: 떡 벌어진 어깨 위의 둥근 머리와 매서운 눈
eyes = poly([(-.34, .56), (-.06, .42), (-.10, .28), (-.30, .34)]) | poly([(.34, .56), (.06, .42), (.10, .28), (.30, .34)])
torso = poly([(-.92, -.10), (-.62, .12), (.62, .12), (.92, -.10), (.96, -.62), (.66, -.70), (.58, -.34), (.46, -.92), (-.46, -.92), (-.58, -.34), (-.66, -.70), (-.96, -.62)])
icon('Monster', (disc(0, .44, .42) & ~eyes) | (torso & ~line(0, 0, 0, -.40, .025) & ~line(-.40, -.36, .40, -.36, .025)))
icon('Person', disc(0, .46, .32) | (box(0, -.62, .56, .62, .5) & (Y > -.86)))
icon('Claw', line(-.62, .78, -.40, -.62, .10) | line(-.10, .90, .04, -.80, .11) | line(.42, .78, .46, -.62, .10))
locker = box(0, 0, .46, .88, .05) & ~(box(0, 0, .37, .79, .03) & ~box(0, 0, .31, .73, .03))
for y in (.50, .32, .14): locker &= ~box(0, y, .19, .04, .02)
icon('Locker', locker & ~box(.18, -.16, .035, .11, .02))
icon('Halo', disc(0, 0, .96) & ~disc(0, 0, .82))
cross = box(0, .10, .13, .36, .03) | box(0, .10, .36, .13, .03); icon('Help', heart & ~cross)
teeth = np.zeros_like(X, bool)
for i in range(-3, 4): teeth |= poly([(i * .24 - .10, -.30 + .5 * (1 - (i / 3.6) ** 2)), (i * .24 + .10, -.30 + .5 * (1 - (i / 3.6) ** 2)), (i * .24, .14 + .5 * (1 - (i / 3.6) ** 2))])
icon('Trap', teeth | ((np.abs(Y + .34 - .5 * np.clip(1 - (X / .86) ** 2, 0, 1)) < .08) & (np.abs(X) < .88)) | box(0, -.52, .92, .10, .05) | disc(0, -.36, .15))
icon('Down', disc(-.62, -.30, .27) | line(-.30, -.46, .82, -.56, .15) | line(-.20, -.44, -.44, -.70, .09) | line(.0, .62, .0, .20, .08) | disc(0, .02, .09))
icon('Ring', (disc(0, 0, .96) & ~disc(0, 0, .86)) | (disc(0, 0, .62) & ~disc(0, 0, .56)))
print('AUDIO OK')

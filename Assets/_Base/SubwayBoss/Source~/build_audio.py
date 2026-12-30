"""지하철 보스전의 소리를 합성한다. 외부 음원은 쓰지 않는다.
실행: blender -b --factory-startup --python 이_파일 (PC에 Python이 없어 Blender의 것을 쓴다)
"""
import numpy as np, wave, os
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Audio'); os.makedirs(OUT, exist_ok=True); SR = 44100; rg = np.random.default_rng(8); PI2 = 2 * np.pi
T = lambda s: np.arange(int(s * SR)) / SR
noise = lambda n: rg.uniform(-1, 1, n)


def band(x, lo, hi):
    F = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR); F *= 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4); return np.fft.irfft(F, len(x))


def save(name, x, peak=.85):
    x = x / np.abs(x).max() * peak; w = wave.open(os.path.join(OUT, name + '.wav'), 'wb'); w.setparams((1, 2, SR, 0, 'NONE', '')); w.writeframes((x * 32767).astype('<i2').tobytes()); w.close()


def add(buf, at, x, g=1.0, loop=False):
    i = int(at * SR)
    if loop: np.add.at(buf, (i + np.arange(len(x))) % len(buf), x * g); return
    n = min(len(x), len(buf) - i)
    if n > 0: buf[i:i + n] += x[:n] * g


def hall(x, tail=1.2, wet=.35):
    """승강장의 울림"""
    n = int(tail * SR); ir = band(noise(n), 200, 4200) * np.exp(-T(tail) * 5 / tail); L = len(x) + n; y = np.fft.irfft(np.fft.rfft(x, L) * np.fft.rfft(ir, L), L); d = np.zeros(L); d[:len(x)] = x; return d + y / np.abs(y).max() * np.abs(x).max() * wet


thud = lambda f, L, k, a=70, g=30: np.sin(PI2 * (f * T(L) + a * (1 - np.exp(-T(L) * g)) / g)) * np.exp(-T(L) * k)
sweep = lambda a, b, L: np.sin(PI2 * np.cumsum(np.linspace(a, b, int(L * SR))) / SR)
def ding(fs, L, k): return sum(np.sin(PI2 * f * T(L)) * np.exp(-T(L) * k * (1 + i * .35)) / (1 + i * .5) for i, f in enumerate(fs))
def whoosh(L, lo, hi, p=2.0): u = T(L) / L; return band(noise(len(u)), lo, hi) * np.sin(np.pi * u ** .7) ** p


for n in range(3): save('Swing_%d' % n, whoosh(.24, 500 + 120 * n, 3600 + 500 * n), .5)
save('HeavySwing', whoosh(.40, 220, 2600, 1.6) + .5 * whoosh(.40, 900, 6000), .7)
for n in range(3):      # 쇠봉이 닿는 소리: 둔탁한 타격과 쇳소리
    s = np.zeros(int(.6 * SR)); add(s, 0, thud(95 - n * 8, .22, 22, 160)); add(s, 0, band(noise(int(.12 * SR)), 900, 7000) * np.exp(-T(.12) * 55), 1.0); add(s, .004, ding((820 + n * 90, 1930 + n * 70, 3270, 4710), .55, 15), .30); save('Hit_%d' % n, np.tanh(s * 1.7), .85)
s = np.zeros(int(1.3 * SR)); add(s, 0, thud(58, .6, 8, 230)); add(s, 0, band(noise(int(.35 * SR)), 300, 6500) * np.exp(-T(.35) * 18), 1.1); add(s, .01, ding((610, 1490, 2630, 3980), 1.2, 5), .42); save('Critical', np.tanh(hall(s, .9, .3) * 1.8), .92)
s = np.zeros(int(.5 * SR)); add(s, 0, thud(120, .16, 26, 90)); add(s, 0, band(noise(int(.2 * SR)), 250, 2600) * np.exp(-T(.2) * 26), 1); save('Hurt', np.tanh(s * 2), .85)
s = np.zeros(int(.5 * SR)); add(s, 0, whoosh(.34, 200, 1500, 1.3), 1); [add(s, a, thud(90, .1, 40, 40) + band(noise(int(.1 * SR)), 200, 1800) * np.exp(-T(.1) * 45), .5) for a in (.05, .20, .31)]; save('Roll', s, .5)
for n in range(3): s = np.zeros(int(.16 * SR)); add(s, 0, thud(105 + n * 12, .1, 45, 40)); add(s, 0, band(noise(int(.09 * SR)), 700, 4200) * np.exp(-T(.09) * 65), .5); save('Step_%d' % n, s, .4)
for n in range(2): s = np.zeros(int(.5 * SR)); add(s, 0, thud(46 + n * 5, .4, 13, 60)); add(s, 0, band(noise(int(.25 * SR)), 90, 900) * np.exp(-T(.25) * 20), .7); save('BossStep_%d' % n, np.tanh(s * 1.4), .7)
s = np.zeros(int(.9 * SR)); add(s, 0, whoosh(.30, 260, 2400, 1.5)); add(s, .02, sweep(420, 160, .28) * np.sin(np.pi * T(.28) / .28), .35); save('BossSwing', s[:int(.4 * SR)], .8)
s = np.zeros(int(1.5 * SR)); add(s, 0, thud(38, 1.1, 5, 190)); add(s, 0, band(noise(int(.8 * SR)), 60, 2600) * np.exp(-T(.8) * 8), 1.2); [add(s, .06 + rg.uniform(0, .6), band(noise(int(.06 * SR)), 500, 3500) * np.exp(-T(.06) * 70), .35) for _ in range(16)]; save('Slam', np.tanh(hall(s, 1.0, .3) * 1.6), .95)
s = np.zeros(int(.7 * SR)); add(s, 0, ding((1760, 2640, 3960, 5280), .65, 7), 1); save('Glint', s, .5)      # 공격 직전의 번쩍임
s = np.zeros(int(1.4 * SR)); add(s, 0, ding((220, 233, 466, 932), 1.3, 3.5), .8); add(s, 0, sweep(140, 70, .7) * np.exp(-T(.7) * 4), .8); save('Danger', np.tanh(s * 1.5), .8)      # 잡기 예고


def danso(f0, L, breath=.30, bend=None, vib=.012, over=0.0):
    """단소: 숨소리가 섞인 맑은 관. over가 크면 거칠게 뒤집힌 소리"""
    u = T(L); f = f0 * (1 + vib * np.sin(PI2 * 5.2 * u) * np.minimum(u / .25, 1)); f = f * (1 - .07 * np.exp(-u * 22)); f = f * bend(u / L) if bend else f; ph = np.cumsum(f) / SR
    x = np.sin(PI2 * ph) + .30 * np.sin(PI2 * 2 * ph + .4) + .13 * np.sin(PI2 * 3 * ph) + over * np.sin(PI2 * 1.503 * ph + 3 * np.sin(PI2 * ph)); return (x + breath * band(noise(len(u)), f0 * .8, f0 * 3.5) * 2.2) * np.minimum(u / .035, 1) * np.minimum((L - u) / .09, 1)


hz = lambda m: 440 * 2 ** ((m - 69) / 12)
save('Note', hall(danso(hz(86), .30, .5, lambda k: 1 + .16 * k, over=.4), .5, .25), .6)
save('Ring', np.tanh(hall(danso(hz(74), 1.0, .7, lambda k: 1.12 - .22 * k, .03, 1.1) + .6 * danso(hz(75), 1.0, .4, lambda k: 1.12 - .26 * k, .03, .9), 1.2, .45) * 1.5), .85)
u = T(1.9); k = u / 1.9; f = 150 + 120 * np.sin(np.pi * k ** .6); ph = np.cumsum(f * (1 + .05 * np.sin(PI2 * 27 * u))) / SR; x = (2 * (ph % 1) - 1) * (.6 + .4 * np.sin(PI2 * 33 * u)) + noise(len(u)) * .5; F = np.fft.rfft(x); q = np.fft.rfftfreq(len(u), 1 / SR)
roar = np.fft.irfft(F * sum(g / (1 + ((q - c) / b) ** 2) for c, b, g in ((520, 160, 1), (1150, 240, .8), (2600, 400, .5))), len(u)) * np.minimum(u / .05, 1) * np.minimum((1.9 - u) / .5, 1); save('Roar', np.tanh(hall(roar / np.abs(roar).max() + .5 * danso(hz(81), 1.9, .8, lambda k: 1.2 - .3 * k, .05, 1.4)[:len(u)] / 2, 1.4, .4) * 1.8), .92)
s = np.zeros(int(1.6 * SR)); add(s, 0, ding((330, 495, 880, 1320, 2217), 1.5, 3.2)); add(s, 0, thud(70, .5, 9, 260), 1.2); add(s, 0, band(noise(int(.2 * SR)), 1500, 9000) * np.exp(-T(.2) * 30), .9); save('Break', np.tanh(hall(s, 1.0, .35) * 1.6), .92)
s = np.zeros(int(1.0 * SR)); [add(s, .08 + i * .13, band(noise(int(.07 * SR)), 300, 1300) * np.sin(np.pi * T(.07) / .07) + sweep(300, 520, .07) * .5, .6) for i in range(3)]; [add(s, .55 + i * .06, ding((hz(m), 2 * hz(m)), .4, 9), .35) for i, m in enumerate((79, 83, 86))]; save('Drink', s, .55)
s = np.zeros(int(1.3 * SR)); [add(s, i * .09, ding((hz(m), 2 * hz(m), 3 * hz(m)), 1.0, 4.5), .5) for i, m in enumerate((67, 71, 74, 79, 83))]; save('Rescue', hall(s, .8, .25), .65)
s = np.zeros(int(1.8 * SR)); add(s, 0, thud(52, .8, 6, 90)); [add(s, .0 + i * .16, ding((hz(m), hz(m) * 1.01), 1.3, 3), .4) for i, m in enumerate((62, 58, 53))]; save('Fall', hall(s, 1, .3), .75)
save('Charged', ding((1318, 1975, 2637), .6, 9) + np.pad(sweep(500, 1500, .15) * .5, (0, int(.6 * SR) - int(.15 * SR)))[:int(.6 * SR)], .5)
s = np.zeros(int(3.6 * SR)); add(s, 0, thud(30, 2.2, 2.2, 260, 18), 1.3); add(s, 0, band(noise(int(3.2 * SR)), 40, 3000) * np.exp(-T(3.2) * 2.2), 1.6); add(s, .05, sweep(2600, 700, 1.3) * np.exp(-T(1.3) * 1.6) * (1 + .5 * np.sin(PI2 * 41 * T(1.3))), .30); [add(s, .3 + rg.uniform(0, 2.4), ding((rg.uniform(500, 2200), rg.uniform(2300, 4600)), .35, 14), .20) for _ in range(26)]; save('Explosion', np.tanh(hall(s, 1.6, .3) * 1.7), .97)
s = np.zeros(int(4.5 * SR)); [add(s, t, ding((hz(m), 2 * hz(m), 3 * hz(m)), 3.6, 1.2), .3) for t, m in ((0, 50), (0, 57), (0, 62), (.5, 66), (1.0, 69), (1.5, 74), (1.5, 78))]; add(s, 0, thud(48, 1.5, 3, 80), 1); save('Victory', hall(s, 1.8, .4), .8)
s = np.zeros(int(4.5 * SR)); [add(s, t, ding((hz(m), 2.01 * hz(m), 2.99 * hz(m)), 4.0, 1.1), .35) for t, m in ((0, 38), (0, 45), (.02, 50), (.9, 49), (1.8, 46))]; add(s, 0, thud(36, 2, 2.4, 60), 1.3); save('Defeat', hall(s, 2.0, .45), .85)
t = T(10); x = band(noise(len(t)), 40, 260) * (.7 + .3 * np.sin(PI2 * t / 10)) + band(noise(len(t)), 1800, 6000) * .10 * np.maximum(0, rg.uniform(-1, 1, len(t)) - .2)
for _ in range(60): i = rg.uniform(0, 9.8); add(x, i, band(noise(int(.03 * SR)), 1200, 7000) * np.exp(-T(.03) * 160), rg.uniform(.1, .45), True)
f = int(.5 * SR); r = np.linspace(0, 1, f); x[:f] = x[:f] * r + x[-f:] * (1 - r); save('Fire', x[:-f], .4)

# 보스 음악. 132BPM, D음 중심의 계면조 가락. 북과 징, 낮은 현, 합창 위로 단소가 운다. 32마디가 이어지고 2페이즈용은 북이 두 배다
b = 60 / 132; bars = 24; N = int(round(bars * 4 * b * SR))


def choir(m, L):
    u = T(L); x = sum((2 * ((hz(m) * d * u + p) % 1) - 1) for d, p in ((1, 0), (1.005, .3), (.996, .6), (1.009, .1))) / 4; F = np.fft.rfft(x); q = np.fft.rfftfreq(len(u), 1 / SR); return np.fft.irfft(F * (1 / (1 + ((q - 600) / 180) ** 2) + .7 / (1 + ((q - 1000) / 200) ** 2) + .12), len(u)) * np.minimum(u / .18, 1) * np.minimum((L - u) / .25, 1)


def string(m, L): u = T(L); x = sum((2 * ((hz(m) * d * u) % 1) - 1) for d in (1, 1.007, .994)) / 3; return band(x, 50, 1700) * np.minimum(u / .012, 1) * np.exp(-u * 5) * np.minimum((L - u) / .02, 1)


drum = thud(52, .5, 9, 130, 26) + .5 * np.pad(band(noise(int(.06 * SR)), 300, 3000) * np.exp(-T(.06) * 60), (0, int(.5 * SR) - int(.06 * SR))); rim = band(noise(int(.07 * SR)), 900, 5000) * np.exp(-T(.07) * 60) + .5 * np.sin(PI2 * 420 * T(.07)) * np.exp(-T(.07) * 50); gong = ding((98, 147, 233, 311, 466, 587), 4, 1.0) * np.minimum(T(4) / .02, 1)
roots = (38, 38, 34, 36, 38, 38, 43, 45) * 3; tune = ((0, 74, 1.5), (1.5, 77, .5), (2, 79, 2), (4, 81, 3), (7, 79, 1), (8, 77, 1), (9, 79, .5), (9.5, 77, .5), (10, 74, 2), (12, 72, 1.5), (13.5, 74, .5), (14, 69, 2), (16, 74, 1), (17, 77, 1), (18, 81, 2), (20, 84, 2), (22, 86, 1), (23, 84, 1), (24, 82, 1.5), (25.5, 81, .5), (26, 79, 2), (28, 81, 2), (30, 73, 2))
for name, fast in (('Battle', 0), ('BattleRage', 1)):
    s = np.zeros(N)
    for bar, root in enumerate(roots):
        t0 = bar * 4 * b
        for q in ((0, 1.5, 2, 3.5) if not fast else (0, .5, 1.5, 2, 2.5, 3, 3.5)): add(s, t0 + q * b, drum, .9 if q in (0, 2) else .55, True)
        for q in ((1, 3) if not fast else (.75, 1, 1.75, 2.75, 3, 3.25, 3.75)): add(s, t0 + q * b, rim, .32, True)
        for e in range(8 if not fast else 16): L = b / (2 if not fast else 4); add(s, t0 + e * L, string(root + (12 if e % 4 == 2 else 0) + (1 if e % 8 == 7 else 0), L * .95), .42, True)
        if bar % 2 == 0: [add(s, t0, choir(root + d, 8 * b), .16 + .05 * fast, True) for d in (12, 19, 24, 27)]
        if bar % 4 == 0: add(s, t0, gong, .22, True)
    for rep in range(3):
        if rep == 0 and not fast: continue
        for q, m, L in tune: add(s, (q + rep * 32) * b, danso(hz(m + (12 if fast and rep == 2 else 0)), L * b * .97, .35, None, .02, .25 * fast), .20, True)
    save(name, np.tanh(s * .8), .8)
# 앉아서 부는 느린 가락
s = np.zeros(int(9 * SR)); [add(s, t, danso(hz(m), L, .45, None, .022), .5) for t, m, L in ((.2, 74, 1.3), (1.6, 77, .5), (2.1, 79, 1.6), (3.9, 77, .4), (4.3, 74, .5), (4.8, 72, 1.0), (5.9, 69, 2.2))]; save('Tune', hall(s, 2.0, .5), .6)
# 기 모으기(반복), 충격파, 한꺼번에 쏘기, 사슬이 이어지는 소리
u = T(2.0); s = sum(np.sin(PI2 * f * u + 2.2 * np.sin(PI2 * 7 * u + i)) / (1 + i * .6) for i, f in enumerate((55, 110, 165, 220.5, 331))) * (.8 + .2 * np.sin(PI2 * 14 * u)); n = band(noise(len(u)), 500, 3800); f = int(.3 * SR); r = np.linspace(0, 1, f); n[:f] = n[:f] * r + n[-f:] * (1 - r); s = s + .5 * n * (.6 + .4 * np.sin(PI2 * 11 * u)); save('Gather', s[:-f] if False else s, .55)
s = np.zeros(int(2.0 * SR)); add(s, 0, thud(34, 1.6, 3.2, 230)); add(s, 0, band(noise(int(1.4 * SR)), 50, 1800) * np.exp(-T(1.4) * 3.6), 1.1); add(s, .04, whoosh(1.0, 120, 1500, .7), .8); save('Wave', np.tanh(hall(s, .9, .3) * 1.4))
s = np.zeros(int(1.0 * SR)); add(s, 0, whoosh(.45, 500, 5200, .8), .8); [add(s, i * .018, danso(hz(m), .34, .5, lambda k: 1 + .3 * k, over=.5), .35) for i, m in enumerate((74, 79, 81, 86))]; add(s, 0, thud(80, .3, 14, 160), .7); save('Volley', hall(s, .6, .3), .75)
s = np.zeros(int(1.8 * SR)); [add(s, t, ding((820 + 90 * i, 1730, 2890 + 60 * i, 4300), .35, 13) + .5 * band(noise(int(.35 * SR)), 2500, 9000) * np.exp(-T(.35) * 40), .55) for i, t in enumerate((0, .05, .11, .20, .26))]; add(s, .28, thud(52, 1.1, 4.5, 260), 1.2); add(s, .28, ding((196, 392, 587, 1175), 1.4, 3), .6); save('Link', hall(s, .9, .3))
print('AUDIO OK', N / SR)

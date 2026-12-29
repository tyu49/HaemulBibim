"""건강걷기의 소리를 합성한다. 외부 음원은 쓰지 않는다.
실행: blender -b --factory-startup --python 이_파일 (PC에 Python이 없어 Blender의 것을 쓴다)
"""
import numpy as np, wave, os
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Audio'); os.makedirs(OUT, exist_ok=True); SR = 44100; rg = np.random.default_rng(3); PI2 = 2 * np.pi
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


sweep = lambda a, b, L: np.sin(PI2 * np.cumsum(np.linspace(a, b, int(L * SR))) / SR)
# 발소리 떼: 크고 작은 발이 쉴 새 없이 바닥을 두드린다. 4초마다 이어진다
s = np.zeros(4 * SR)
for i in range(260):
    u = T(.16); f = rg.uniform(48, 95); add(s, rg.uniform(0, 4), (np.sin(PI2 * (f * u + 40 * (1 - np.exp(-u * 40)) / 40)) * np.exp(-u * 26) + band(noise(len(u)), 150, 900) * np.exp(-u * 45) * .8), rg.uniform(.3, 1), True)
for i in range(8): u = T(.4); add(s, i * .5, np.sin(PI2 * (38 * u + 60 * (1 - np.exp(-u * 22)) / 22)) * np.exp(-u * 9), 2.6, True)      # 거인의 발
save('Stampede', np.tanh(s * .55), .9)
# 파도
t = T(6); save('Waves', band(noise(len(t)), 200, 2600) * (.35 + .65 * np.sin(np.pi * t / 6) ** 2) * (.6 + .4 * np.sin(PI2 * t / 3) ** 2), .4)
# 문 두드리기와 터지기
t = T(.7); save('Thump', np.sin(PI2 * (55 * t + 80 * (1 - np.exp(-t * 30)) / 30)) * np.exp(-t * 11) * 1.4 + band(noise(len(t)), 120, 1800) * np.exp(-t * 32) + sum(np.sin(PI2 * f * t) * np.exp(-t * 22) * .15 for f in (310, 470, 830)), .9)
t = T(2.2); n = noise(len(t)); s = band(n, 60, 5000) * np.exp(-t * 7) * 1.6 + np.sin(PI2 * (36 * t + 110 * (1 - np.exp(-t * 14)) / 14)) * np.exp(-t * 3.2) * 1.9
for i in range(34): u = T(.10); f = rg.uniform(280, 1500); add(s, .05 + rg.uniform(0, 1.2) ** 1.4, (np.sin(PI2 * f * u) * .5 + band(noise(len(u)), 500, 5000)) * np.exp(-u * 48), rg.uniform(.15, .6))
save('Burst', np.tanh(s * 1.5), .95)


def crowd(L, seed, lo=95, hi=300, vowel=((760, 110), (1180, 140), (2600, 220)), n=22):
    """여럿이 "으아아" 하고 지르는 소리. 거친 성대음을 모음 울림에 통과시킨다"""
    r = np.random.default_rng(seed); t = T(L); out = np.zeros(len(t))
    for i in range(n):
        f0 = r.uniform(lo, hi); bend = 1 + .28 * np.sin(np.pi * np.clip(t / L, 0, 1) ** .7) + .03 * np.sin(PI2 * r.uniform(5, 8) * t + r.uniform(0, 6)); ph = np.cumsum(f0 * bend) / SR + r.uniform()
        v = (2 * (ph % 1) - 1) * (1 + .5 * np.sin(PI2 * r.uniform(38, 70) * t)); st = r.uniform(0, .18); out += v * np.clip((t - st) / .06, 0, 1) * np.exp(-np.maximum(0, t - L * .55) * 3.2)
    F = np.fft.rfft(out + noise(len(t)) * n * .12); f = np.fft.rfftfreq(len(t), 1 / SR); return np.fft.irfft(F * sum(g / (1 + ((f - c) / b) ** 2) for (c, b), g in zip(vowel, (1, .7, .3))), len(t))


save('Scream', np.tanh(crowd(2.6, 1) / 9), .9); save('Gasp', crowd(.7, 2, 260, 480, ((560, 90), (900, 110), (2500, 200)), 5), .7)
s = np.zeros(int(1.7 * SR)); add(s, .1, crowd(1.5, 4) / 14)
for i, at in enumerate((0, .14, .27, .42, .62)): u = T(.35); add(s, at, np.sin(PI2 * (62 * u + 70 * (1 - np.exp(-u * 28)) / 28)) * np.exp(-u * 13) + band(noise(len(u)), 150, 2200) * np.exp(-u * 30), 1.1 - i * .12)
save('Tackle', np.tanh(s * 1.3), .95)
# 조작
L = .24; t = T(L); save('Jump', sweep(260, 760, L) * np.exp(-t * 9) + band(noise(len(t)), 600, 4000) * np.sin(np.pi * t / L) * .35, .55)
L = .45; t = T(L); save('Slide', band(noise(len(t)), 700, 5200) * np.minimum(t / .03, 1) * np.exp(-t * 6), .55)
L = .12; t = T(L); save('Lane', band(noise(len(t)), 900, 5200) * np.sin(np.pi * t / L), .5)
L = .32; t = T(L); save('Turn', band(noise(len(t)), 500, 4200) * np.sin(np.pi * t / L) ** 2 + sweep(420, 900, L) * np.exp(-t * 10) * .5, .6)
t = T(.6); s = np.sin(PI2 * (90 * t + 130 * (1 - np.exp(-t * 30)) / 30)) * np.exp(-t * 14) * 1.4 + band(noise(len(t)), 200, 4200) * np.exp(-t * 26); add(s, .05, sweep(900, 330, .4) * np.exp(-T(.4) * 7), .35); save('Hit', np.tanh(s * 1.6), .9)
s = np.zeros(int(.75 * SR)); [add(s, i * .085, sweep(300 + i * 60, 520 + i * 80, .07) * np.sin(np.pi * T(.07) / .07), .8) for i in range(3)]; [add(s, .30 + i * .06, (np.sin(PI2 * f * T(.35)) + .3 * np.sin(PI2 * 2 * f * T(.35))) * np.exp(-T(.35) * 11), .5) for i, f in enumerate((784, 988, 1319))]; save('Drink', s, .6)
s = np.zeros(int(.5 * SR)); [add(s, i * .13, np.sign(np.sin(PI2 * 880 * T(.09))) * np.exp(-T(.09) * 14) * .5 + np.sin(PI2 * 1320 * T(.09)) * np.exp(-T(.09) * 14), 1) for i in range(3)]; save('Warn', s, .5)
s = np.zeros(int(1.6 * SR)); [add(s, at, sum(np.sin(PI2 * f * m * T(d)) * g for m, g in ((1, 1), (2, .4), (3, .2))) * np.minimum(T(d) / .01, 1) * np.exp(-T(d) * k), .6) for at, f, d, k in ((0, 523, .2, 8), (.12, 659, .2, 8), (.24, 784, .2, 8), (.36, 1047, 1.1, 3), (.36, 1319, 1.1, 3), (.36, 784, 1.1, 3))]; save('Finish', s, .75)
# 쫓기는 음악: 168BPM, 여덟 마디가 이어진다
b = 60 / 168; total = 32 * b; s = np.zeros(int(round(total * SR))); hz = lambda m: 440 * 2 ** ((m - 69) / 12)
u = T(.2); kick = np.sin(PI2 * (50 * u + 140 * (1 - np.exp(-u * 36)) / 36)) * np.exp(-u * 15); u = T(.17); snare = band(noise(len(u)), 700, 7000) * np.exp(-u * 24) + np.sin(PI2 * 190 * u) * np.exp(-u * 30) * .8; u = T(.04); hat = band(noise(len(u)), 7000, 16000) * np.exp(-u * 95)


def note(m, L, kind):
    u = T(L); ph = hz(m) * u; e = np.minimum(u / .004, 1) * np.minimum((L - u) / .012, 1)
    if kind == 'bass': return (2 * (ph % 1) - 1 + .8 * np.sin(PI2 * ph)) * np.exp(-u * 6) * e
    if kind == 'brass': d = hz(m) * 1.006 * u; return ((2 * (ph % 1) - 1) + (2 * (d % 1) - 1)) * .5 * np.minimum(u / .03, 1) * np.exp(-u * 3) * e
    return (np.sign(np.sin(PI2 * ph)) * .45 + np.sin(PI2 * ph) * .6) * np.exp(-u * 7) * e


bars = ((40, 'm'), (40, 'm'), (43, 'M'), (45, 'M'), (40, 'm'), (40, 'm'), (36, 'M'), (47, 'M'))
for i in range(32):
    add(s, i * b, kick, 1.0, True); add(s, (i + .5) * b, kick, .45 if i % 4 == 2 else 0, True); [add(s, (i + q) * b, hat, g, True) for q, g in ((0, .25), (.25, .2), (.5, .45), (.75, .2))]
    if i % 2: add(s, i * b, snare, .75, True)
[add(s, (30 + q) * b, snare, .35 + q * .2, True) for q in (0, .5, 1, 1.25, 1.5, 1.75)]
for bar, (root, q3) in enumerate(bars):
    for e in range(8): add(s, (bar * 4 + e * .5) * b, note(root - 12 + (12 if e % 4 == 3 else 0), .42 * b, 'bass'), .42, True)
    for q in (0, .75, 1.5, 3): [add(s, (bar * 4 + q) * b, note(root + 12 + d, .5 * b, 'brass'), .13, True) for d in ((0, 3, 7) if q3 == 'm' else (0, 4, 7))]
for q, m, L in ((0, 76, .5), (.5, 75, .5), (1, 76, .5), (1.5, 79, .5), (2, 76, 1), (3, 71, 1), (4, 76, .5), (4.5, 78, .5), (5, 79, .5), (5.5, 81, .5), (6, 83, 1.5), (8, 86, .5), (8.5, 83, .5), (9, 79, .5), (9.5, 83, .5), (10, 86, 1), (12, 85, .5), (12.5, 81, .5), (13, 76, .5), (13.5, 81, .5), (14, 85, 1.5),
                (16, 88, .5), (16.5, 87, .5), (17, 88, .5), (17.5, 83, .5), (18, 79, 1), (19, 76, 1), (20, 88, .5), (20.5, 90, .5), (21, 91, .5), (21.5, 88, .5), (22, 83, 1.5), (24, 84, .5), (24.5, 79, .5), (25, 76, .5), (25.5, 79, .5), (26, 84, 1), (28, 83, .5), (28.5, 87, .5), (29, 90, .5), (29.5, 87, .5), (30, 83, .5), (30.5, 78, .5), (31, 75, .5)): add(s, q * b, note(m, L * .9 * b, 'lead'), .20, True)
save('Chase', np.tanh(s * .85), .75)
print('AUDIO OK', total)

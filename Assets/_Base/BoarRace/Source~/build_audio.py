"""멧돼지 라이딩의 소리를 합성한다. 외부 음원은 쓰지 않는다.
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
thud = lambda f, L, k, a=70, g=30: np.sin(PI2 * (f * T(L) + a * (1 - np.exp(-T(L) * g)) / g)) * np.exp(-T(L) * k)
# 발굽: 두 발이 겹쳐 떨어지는 한 걸음
for n in range(3):
    s = np.zeros(int(.22 * SR))
    for at, g in ((0, 1), (.055 + n * .006, .7)): u = T(.15); add(s, at, thud(72 + n * 9, .15, 32) + band(noise(len(u)), 250, 1500 + n * 300) * np.exp(-u * 60) * .8, g)
    save('Hoof_%d' % n, np.tanh(s * 1.4), .7)
# 채찍: 휘감는 바람 소리 뒤에 짧고 날카로운 파열음과 메아리
s = np.zeros(int(.75 * SR)); u = T(.17); add(s, 0, band(noise(len(u)), 500, 5200) * (u / .17) ** 2.4, .32)
u = T(.10); crack = band(noise(len(u)), 1400, 15000) * np.exp(-u * 95) * 2.6 + sweep(3400, 500, .10) * np.exp(-u * 60)
for at, g in ((.16, 1), (.27, .16), (.39, .09), (.53, .05)): add(s, at, crack, g)
save('Whip', np.tanh(s * 1.8), .9)


def voice(L, f, growl, vowel, nz=.25, seed=0):
    """성대음을 거칠게 떨어 울림통에 통과시킨 짐승 소리. f는 시간(0~1)에 따른 음높이"""
    r = np.random.default_rng(seed); t = T(L); k = t / L; ph = np.cumsum(f(k) * (1 + .03 * np.sin(PI2 * 23 * t))) / SR
    x = (2 * (ph % 1) - 1) * (1 - growl + growl * np.sin(PI2 * 31 * t + 2 * np.sin(PI2 * 7 * t))) + r.uniform(-1, 1, len(t)) * nz
    F = np.fft.rfft(x); q = np.fft.rfftfreq(len(t), 1 / SR); return np.fft.irfft(F * sum(g / (1 + ((q - c) / b) ** 2) for c, b, g in vowel), len(t)) * np.minimum(t / .015, 1) * np.minimum((L - t) / .05, 1)


low = ((330, 120, 1), (900, 200, .6), (2100, 300, .25)); high = ((900, 220, 1), (1900, 300, .9), (3300, 400, .5))
save('Grunt', np.concatenate([voice(.17, lambda k: 105 - 25 * k, .55, low, .5, 1), np.zeros(int(.05 * SR)), voice(.24, lambda k: 92 - 30 * k, .6, low, .5, 2)]), .8)
save('Squeal', voice(.62, lambda k: 620 + 420 * np.sin(np.pi * k ** .6) - 160 * k, .30, high, .22, 3), .75)
t = T(.5); save('Snort', band(noise(len(t)), 300, 2600) * np.sin(np.pi * np.clip(t / .42, 0, 1)) ** 1.5 * (.6 + .4 * np.sign(np.sin(PI2 * 38 * t))), .65)
s = np.zeros(int(.7 * SR)); add(s, 0, thud(80, .3, 13, 150)); u = T(.3); add(s, 0, band(noise(len(u)), 200, 3800) * np.exp(-u * 22), 1.1)
for i in range(9): u = T(.07); f = rg.uniform(400, 1300); add(s, .03 + rg.uniform(0, .35), np.sin(PI2 * f * u) * np.exp(-u * 60), .25)
save('Crash', np.tanh(s * 1.7), .9)
s = np.zeros(int(.7 * SR)); [add(s, i * .07, band(noise(int(.05 * SR)), 1200, 6500) * np.exp(-T(.05) * 60), .7) for i in range(3)]; [add(s, .20 + i * .055, (np.sin(PI2 * f * T(.32)) + .4 * np.sin(PI2 * 2 * f * T(.32))) * np.exp(-T(.32) * 11), .55) for i, f in enumerate((587, 740, 880, 1175))]; save('Eat', s, .65)
L = .9; t = T(L); save('Leap', band(noise(len(t)), 300, 2600) * np.sin(np.pi * t / L) ** 1.4 + sweep(220, 620, L) * np.sin(np.pi * t / L) * .18, .55)
s = np.zeros(int(.8 * SR)); [add(s, at, thud(50, .4, 11, 110), g) for at, g in ((0, 1), (.07, .8))]; u = T(.6); add(s, 0, band(noise(len(u)), 90, 1500) * np.exp(-u * 9), .8); save('Land', np.tanh(s * 1.4), .9)
t = T(8); save('Wind', band(noise(len(t)), 180, 900) * (.5 + .3 * np.sin(PI2 * t / 8) + .2 * np.sin(PI2 * 3 * t / 8 + 1)) + band(noise(len(t)), 700, 1000) * .5 * np.maximum(0, np.sin(PI2 * 2 * t / 8)) ** 3, .4)
s = np.zeros(int(1.7 * SR)); [add(s, at, sum(np.sin(PI2 * f * m * T(d)) * g for m, g in ((1, 1), (2, .5), (3, .3), (4, .15))) * np.minimum(T(d) / .012, 1) * np.exp(-T(d) * k), .6) for at, f, d, k in ((0, 587, .16, 9), (.10, 587, .16, 9), (.20, 587, .16, 9), (.30, 880, 1.2, 2.6), (.30, 1175, 1.2, 2.6), (.30, 698, 1.2, 2.6))]; save('Finish', s, .75)

# 추격 음악: 152BPM, D단조의 서부극 질주. 말발굽 리듬 위로 울리는 기타와 휘파람. 열여섯 마디가 이어진다
b = 60 / 152; total = 64 * b; s = np.zeros(int(round(total * SR))); hz = lambda m: 440 * 2 ** ((m - 69) / 12)
u = T(.18); kick = np.sin(PI2 * (48 * u + 120 * (1 - np.exp(-u * 34)) / 34)) * np.exp(-u * 16); u = T(.14); snare = band(noise(len(u)), 800, 7500) * np.exp(-u * 27) + np.sin(PI2 * 200 * u) * np.exp(-u * 34) * .7
wood = lambda f: np.sin(PI2 * f * T(.05)) * np.exp(-T(.05) * 75)


def twang(m, L):
    """뜯은 줄: 배음이 많은 톱니를 빠르게 어두워지게 하고 떨림을 건다"""
    u = T(L); f = hz(m); v = 1 + .004 * np.sin(PI2 * 5.6 * u) * np.minimum(u / .15, 1); ph = np.cumsum(f * v) / SR
    return sum(np.sin(PI2 * h * ph) / h ** .8 * np.exp(-u * (2.2 + h * 1.5)) for h in range(1, 9)) * np.minimum(u / .002, 1) * np.minimum((L - u) / .02, 1) * (1 + .25 * np.sin(PI2 * 6 * u))


def whistle(m, L):
    u = T(L); f = hz(m) * (1 - .05 * np.exp(-u * 30)) * (1 + .010 * np.sin(PI2 * 5.8 * u) * np.minimum(u / .2, 1)); ph = np.cumsum(f) / SR
    return (np.sin(PI2 * ph) + .08 * np.sin(PI2 * 2 * ph) + band(noise(len(u)), hz(m) * .9, hz(m) * 1.1) * .25) * np.minimum(u / .035, 1) * np.minimum((L - u) / .06, 1)


def brass(m, L):
    u = T(L); x = sum((2 * ((hz(m) * d * u) % 1) - 1) for d in (1, 1.006, .995)) / 3; return band(x, 60, 2600) * np.minimum(u / .03, 1) * np.exp(-u * 2.2) * np.minimum((L - u) / .03, 1)


chords = [(38, 0), (38, 0), (36, 1), (36, 1), (34, 1), (34, 1), (33, 1), (33, 1)] * 2
for i in range(64):
    add(s, i * b, kick, 1, True); add(s, i * b, wood(900), .30, True); add(s, (i + .5) * b, wood(1150), .24, True); add(s, (i + .75) * b, wood(1150), .30, True)      # 따그닥
    if i % 2: add(s, i * b, snare, .60, True)
    if i % 16 == 15: [add(s, (i + q) * b, snare, .4 + q * .3, True) for q in (.25, .5, .75)]
for bar, (root, major) in enumerate(chords):
    third = 4 if major else 3
    for e, n in enumerate((0, 12, 7, 12, 0, 12, 7, third + 12)): add(s, (bar * 4 + e * .5) * b, twang(root + n, .45 * b), .26 if n else .36, True)
    for q in (.5, 1.5, 2.5, 3.5): [add(s, (bar * 4 + q) * b, twang(root + 24 + d, .22 * b), .09, True) for d in (0, third, 7)]
tune = ((0, 74, 1.5), (1.5, 77, .5), (2, 81, 2), (4, 79, .5), (4.5, 77, .5), (5, 79, .5), (5.5, 81, .5), (6, 74, 2), (8, 72, 1.5), (9.5, 76, .5), (10, 79, 2), (12, 77, .5), (12.5, 76, .5), (13, 77, .5), (13.5, 79, .5), (14, 72, 2),
        (16, 70, 1.5), (17.5, 74, .5), (18, 77, 2), (20, 82, 1), (21, 81, 1), (22, 77, 2), (24, 76, 1), (25, 79, 1), (26, 81, 2), (28, 85, 1), (29, 81, 1), (30, 76, 2))
for q, m, L in tune: add(s, q * b, whistle(m, L * .94 * b), .30, True); add(s, (q + 32) * b, twang(m - 12, L * .94 * b), .36, True); add(s, (q + 32) * b, brass(m - 12, L * .94 * b), .20, True); add(s, (q + 32) * b, whistle(m, L * .94 * b), .14, True)
save('Ride', np.tanh(s * .75), .75)
print('AUDIO OK', total)

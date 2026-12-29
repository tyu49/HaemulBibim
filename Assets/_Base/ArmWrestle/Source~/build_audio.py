"""팔씨름의 소리를 합성한다. 외부 음원은 쓰지 않는다.
실행: blender -b --factory-startup --python 이_파일 (PC에 Python이 없어 Blender의 것을 쓴다)
"""
import numpy as np, wave, os
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Audio'); os.makedirs(OUT, exist_ok=True); SR = 44100; rg = np.random.default_rng(11)
T = lambda s: np.arange(int(s * SR)) / SR
noise = lambda n: rg.uniform(-1, 1, n)
sin = lambda f, t: np.sin(2 * np.pi * f * t)


def band(x, lo, hi):
    F = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR); F *= 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4); return np.fft.irfft(F, len(x))


def save(name, x, peak=.85):
    x = x / np.abs(x).max() * peak; w = wave.open(os.path.join(OUT, name + '.wav'), 'wb'); w.setparams((1, 2, SR, 0, 'NONE', '')); w.writeframes((x * 32767).astype('<i2').tobytes()); w.close()


def add(buf, at, x, g=1.0):
    i = int(at * SR); n = min(len(x), len(buf) - i)
    if n > 0: buf[i:i + n] += x[:n] * g


def thump(t, low, high, fall, decay): return np.sin(2 * np.pi * (low * t + high * (1 - np.exp(-t * fall)) / fall)) * np.exp(-t * decay)


t = T(.10); save('Push', thump(t, 95, 160, 60, 42) + band(noise(len(t)), 300, 2200) * np.exp(-t * 90) * .6, .6)      # 연타 한 번
t = T(.16); save('Open', sin(520, t) * np.exp(-t * 34) + .7 * np.where(t > .05, sin(880, t) * np.exp(-(t - .05) * 32), 0), .5)
t = T(.28); save('Weak', np.sin(2 * np.pi * (210 * t - 240 * t * t)) * np.exp(-t * 13) + .3 * band(noise(len(t)), 200, 900) * np.exp(-t * 30), .5)
t = T(.45); save('Good', thump(t, 70, 200, 40, 14) + band(noise(len(t)), 500, 4000) * np.exp(-t * 26) * .7 + .35 * (sin(660, t) + sin(990, t)) * np.exp(-t * 11), .75)
t = T(1.1); save('Perfect', np.tanh(1.7 * (thump(t, 46, 320, 30, 7) * 1.3 + band(noise(len(t)), 300, 7000) * np.exp(-t * 20) + .4 * sum(sin(f, t) * np.exp(-t * d) for f, d in ((784, 5), (1175, 6), (1568, 7), (2349, 9))))), .95)
t = T(1.4); s = np.tanh(2.2 * (thump(t, 38, 260, 24, 5) * 1.4 + band(noise(len(t)), 120, 3800) * np.exp(-t * 17) * 1.2)); add(s, .09, band(noise(len(t)), 700, 5000) * np.exp(-t * 32), .5); add(s, .16, band(noise(len(t)), 700, 5000) * np.exp(-t * 36), .3); save('Slam', s, .97)
t = T(.22); save('Count', thump(t, 110, 150, 40, 18) + .4 * sin(440, t) * np.exp(-t * 20), .7)
t = T(1.3); s = np.zeros(len(t))      # 땡땡땡
for at in (0, .13, .26): add(s, at, sum(sin(f, t) * np.exp(-t * d) * g for f, d, g in ((1050, 4, 1), (1580, 6, .6), (2630, 9, .4), (3420, 13, .25))) + band(noise(len(t)), 2500, 9000) * np.exp(-t * 90) * .5)
save('Bell', s, .7)
# 관중의 웅성거림. 끝과 처음을 겹쳐 이음매를 없앤다
L, X = 6, 1; t = T(L + X); s = np.zeros(len(t))
for f in (320, 520, 760, 1150): s += band(noise(len(t)), f * .8, f * 1.25) * (1 + .45 * sin(rg.uniform(.7, 2.6), t + rg.uniform(0, 3)))
for _ in range(26): u = T(rg.uniform(.2, .5)); f = rg.uniform(260, 620); add(s, rg.uniform(0, L), band(np.sign(np.sin(2 * np.pi * (f * u + rg.uniform(20, 160) * u * u))), 350, 2200) * np.sin(np.pi * u / u[-1]), rg.uniform(.02, .06))
n = int(X * SR); e = np.linspace(0, 1, n); s[:n] = s[:n] * np.sqrt(e) + s[-n:] * np.sqrt(1 - e); save('Crowd', s[:int(L * SR)], .6)
# 겨루는 동안의 북소리: 150BPM, 네 마디가 이어진다
b = 60 / 150; total = 16 * b; s = np.zeros(int(round(total * SR))); u = T(.45); big = thump(u, 52, 150, 28, 9); u = T(.2); mid = thump(u, 120, 160, 34, 17); u = T(.12); rim = band(noise(len(u)), 1400, 6500) * np.exp(-u * 48)
for i in range(16):
    add(s, i * b, big, 1.0 if i % 4 == 0 else .7); add(s, (i + .5) * b, rim, .28)
    if i % 2: add(s, i * b, rim, .55)
    if i % 4 == 2: add(s, (i + .5) * b, mid, .7)
    if i % 4 == 3: [add(s, (i + q) * b, mid, .5 + .4 * q) for q in (.25, .5, .75)]
    m = (40, 40, 43, 45)[i // 4]
    for q in range(4):      # 낮게 달리는 베이스
        v = T(b / 4 * .9); f = 440 * 2 ** ((m - 69 + (12 if q == 2 else 0)) / 12); add(s, (i + q / 4) * b, np.tanh(2 * np.sin(2 * np.pi * f * v)) * np.exp(-v * 9) * np.minimum(1, (v[-1] - v) / .008), .26)
save('Fight', np.tanh(s * 1.1), .8)

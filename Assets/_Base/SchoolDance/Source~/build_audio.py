"""학교 미니게임의 소리를 합성한다. 외부 음원은 쓰지 않는다.
실행: blender -b --factory-startup --python 이_파일 (PC에 Python이 없어 Blender의 것을 쓴다)
"""
import numpy as np, wave, os
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Audio'); SR = 44100; rg = np.random.default_rng(7)
T = lambda s: np.arange(int(s * SR)) / SR
noise = lambda n: rg.uniform(-1, 1, n)


def band(x, lo, hi):
    F = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR); F *= 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4); return np.fft.irfft(F, len(x))


def save(name, x, peak=.85):
    x = x / np.abs(x).max() * peak; w = wave.open(os.path.join(OUT, name + '.wav'), 'wb'); w.setparams((1, 2, SR, 0, 'NONE', '')); w.writeframes((x * 32767).astype('<i2').tobytes()); w.close()


def add(buf, at, x, g=1.0):
    i = int(at * SR); n = min(len(x), len(buf) - i)
    if n > 0: buf[i:i + n] += x[:n] * g


# 총성: 날카로운 파열음, 낮은 울림, 교실의 잔향
t = T(1.6); n = noise(len(t)); s = n * np.exp(-t * 60) * 1.4 + band(n, 60, 1400) * np.exp(-t * 14) * 2.2 + np.sin(2 * np.pi * (52 * t + 60 * (1 - np.exp(-t * 26)) / 26)) * np.exp(-t * 11) * 1.3
for d, g in ((.031, .4), (.057, .32), (.083, .25), (.131, .18)): add(s, d, band(n, 150, 2600) * np.exp(-t * 7), g)
save('Gunshot', np.tanh(s * 1.8), .95)
# 공이치기를 당기는 두 번의 찰칵
t = T(.34); s = np.zeros(len(t))
for at, f, g in ((.02, 2600, .7), (.13, 1900, 1.0)): u = T(.09); add(s, at, (band(noise(len(u)), 1200, 8000) * 1.5 + np.sin(2 * np.pi * f * u) * .5 + np.sin(2 * np.pi * f * 1.47 * u) * .4) * np.exp(-u * 85), g)
save('Cock', s, .7)
# 분필: 톡 하고 닿아 긋는 소리의 반복. 2초마다 이어진다
s = np.zeros(int(2 * SR)); at = .02
while at < 1.86:
    L = rg.uniform(.07, .19); u = T(L); add(s, at, band(noise(len(u)), 1500, 5200) * np.sin(np.pi * np.minimum(u / L, 1)) ** .6 * (1 + .4 * np.sin(2 * np.pi * 90 * u)), rg.uniform(.35, .7)); v = T(.03); add(s, at, (band(noise(len(v)), 500, 3500) + .5 * np.sin(2 * np.pi * 900 * v)) * np.exp(-v * 180), .9); at += L + rg.uniform(.03, .12)
save('Chalk', s, .5)
# 음악이 긁히며 멈추고 서늘한 현이 남는다
t = T(1.5); u = T(.22); s = np.zeros(len(t)); add(s, 0, band(noise(len(u)), 500, 4500) * np.sin(2 * np.pi * (14 * u - 20 * u * u)) * np.exp(-u * 5) + np.sin(2 * np.pi * (900 * u - 1900 * u * u)) * .4 * np.exp(-u * 9), 1.0)
for f in (92.5, 98, 1108, 1174.7): s += np.sin(2 * np.pi * f * t + 2.2 * np.sin(2 * np.pi * f * t)) * np.exp(-t * (3 if f < 200 else 5)) * (.42 if f < 200 else .10)
save('Turn', s, .85)
# 고개를 돌리기 전의 짧은 긴장음
t = T(.5); save('Halt', np.sin(2 * np.pi * (300 * t + 260 * t * t)) * np.sin(np.pi * t / .5) * .5 * (1 + np.sin(2 * np.pi * 26 * t)) + band(noise(len(t)), 900, 3000) * np.exp(-t * 50), .5)
# 터지기: 부풀다 뻥, 뒤이어 후두둑
t = T(1.1); n = noise(len(t)); s = band(n, 200, 6000) * np.exp(-t * 38) * 2 + np.sin(2 * np.pi * (70 * t + 190 * (1 - np.exp(-t * 30)) / 30)) * np.exp(-t * 13) * 1.6
for i in range(16): u = T(.07); f = rg.uniform(260, 720); add(s, .12 + i * .045 + rg.uniform(0, .03), (np.sin(2 * np.pi * (f * u - f * 3 * u * u)) + .4 * band(noise(len(u)), 300, 2500)) * np.exp(-u * 60), .42 * (1 - i / 20))
save('Pop', np.tanh(s * 1.5), .9)
t = T(.8); f = 180 + 520 * (t / .8) ** 2; save('Inflate', np.sin(2 * np.pi * np.cumsum(f) / SR + 1.5 * np.sin(2 * np.pi * 31 * t)) * (.3 + .7 * t / .8), .5)
# 춤추는 동안의 음악: 128BPM, 네 마디가 이어진다
BPM = 128; b = 60 / BPM; total = 16 * b; s = np.zeros(int(round(total * SR))); hz = lambda m: 440 * 2 ** ((m - 69) / 12)
u = T(.22); kick = np.sin(2 * np.pi * (48 * u + 130 * (1 - np.exp(-u * 34)) / 34)) * np.exp(-u * 13); u = T(.16); clap = band(noise(len(u)), 900, 5200) * (np.exp(-u * 28) + .6 * np.exp(-np.abs(u - .014) * 300)); u = T(.045); hat = band(noise(len(u)), 6500, 15000) * np.exp(-u * 85)


def note(m, L, kind):
    u = T(L); ph = hz(m) * u; e = np.minimum(u / .004, 1) * np.minimum((L - u) / .012, 1)
    if kind == 'bass': return (np.sin(2 * np.pi * ph) + .5 * np.sin(4 * np.pi * ph) * np.exp(-u * 12) + .35 * np.sign(np.sin(2 * np.pi * ph)) * np.exp(-u * 16)) * np.exp(-u * 4) * e
    if kind == 'lead': return (np.sign(np.sin(2 * np.pi * ph + .3 * np.sin(2 * np.pi * 6 * u))) * .5 + np.sin(2 * np.pi * ph) * .6) * np.exp(-u * 5) * e
    return sum(np.sin(2 * np.pi * hz(m + d) * u) + .3 * np.sin(4 * np.pi * hz(m + d) * u) for d in ((0, 3, 7) if kind == 'min' else (0, 4, 7))) * np.exp(-u * 11) * e


for i in range(16):
    add(s, i * b, kick, 1.0); add(s, (i + .5) * b, hat, .5); add(s, (i + .25) * b, hat, .18); add(s, (i + .75) * b, hat, .24)
    if i % 2: add(s, i * b, clap, .75)
add(s, 15.5 * b, clap, .5); add(s, 15.75 * b, clap, .6)
for bar, (root, kind) in enumerate(((45, 'min'), (41, 'maj'), (48, 'maj'), (43, 'maj'))):
    for q in (0, .75, 1.5, 2.5, 3, 3.5): add(s, (bar * 4 + q) * b, note(root - (12 if root > 44 else 0) + (12 if q in (.75, 3.5) else 0), .36 * b if q % 1 else .55 * b, 'bass'), .8)
    for q in (.5, 1.5, 2.5, 3.25): add(s, (bar * 4 + q) * b, note(root + 12, .3 * b, kind), .15)
for q, m in ((0, 76), (.5, 76), (1, 79), (1.75, 76), (2.5, 74), (3, 72), (4, 72), (4.5, 72), (5, 77), (5.75, 76), (6.5, 72), (8, 79), (8.5, 79), (9, 84), (9.75, 83), (10.5, 79), (11, 76), (12, 74), (12.5, 79), (13, 83), (13.75, 81), (14.5, 79), (15, 74)): add(s, q * b, note(m, .42 * b, 'lead'), .22)
save('Dance', np.tanh(s * .9), .75)
print('AUDIO OK', total)

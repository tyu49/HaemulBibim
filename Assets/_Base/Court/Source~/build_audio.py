"""법정의 소리를 합성한다. 외부 음원은 쓰지 않는다.
실행: blender -b --factory-startup --python 이_파일 (PC에 Python이 없어 Blender의 것을 쓴다)
"""
import numpy as np, wave, os
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Audio'); os.makedirs(OUT, exist_ok=True); SR = 44100; rg = np.random.default_rng(7)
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


def room(x, tail=.9, g=.35):      # 넓은 방의 울림
    n = int(tail * SR); h = noise(n) * np.exp(-np.arange(n) / SR * 6.5 / tail); h = band(h, 200, 3500); h /= np.sqrt((h ** 2).sum()); m = len(x) + n
    return np.concatenate((x, np.zeros(n))) + g * np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(h, m), m)


t = T(.35); knock = thump(t, 130, 420, 70, 26) + band(noise(len(t)), 900, 5200) * np.exp(-t * 130) * .9 + .5 * sin(610, t) * np.exp(-t * 55) + .3 * sin(1240, t) * np.exp(-t * 80)
save('Gavel', room(knock, 1.1, .5), .95)
save('GavelFast', np.tanh(1.6 * knock)[:int(.22 * SR)], .85)
t = T(1.8); s = np.tanh(2.6 * (thump(t, 34, 300, 22, 4) * 1.5 + band(noise(len(t)), 90, 4200) * np.exp(-t * 12) * 1.3)); add(s, 0, knock, 1.2); save('GavelFinal', room(s, 1.6, .5), .98)
t = T(.08); save('Tick', sin(1150, t) * np.exp(-t * 60) + .5 * sin(1720, t) * np.exp(-t * 80), .4)
t = T(.5); s = np.zeros(len(t)); u = T(.12)
for i in range(3): add(s, i * .055, (sin(1760 + i * 420, u) + .6 * sin(3300 + i * 500, u)) * np.exp(-u * 26), .8)
save('Coin', s, .55)
t = T(.7); save('Hire', room(thump(t, 80, 220, 45, 12) + sum(sin(f, t) * np.exp(-t * 7) * .22 for f in (392, 494, 587, 784)) + band(noise(len(t)), 2000, 8000) * np.exp(-t * 40) * .4, .6, .3), .75)
# 판결을 기다리는 북 굴림. 3초 동안 커진다
L = 2.6; t = T(L); s = np.zeros(len(t)); at = 0.0; u = T(.09); hit = band(noise(len(u)), 300, 5200) * np.exp(-u * 60) + thump(u, 170, 120, 50, 45)
while at < L: add(s, at, hit, (.25 + .75 * at / L) * rg.uniform(.8, 1.1)); at += .042
save('Drumroll', s, .7)
# 음악이 끊기는 소리
t = T(.55); f = 900 * np.exp(-t * 6) + 120 + 500 * np.abs(np.sin(2 * np.pi * 3.4 * t)); save('Scratch', (np.sign(np.sin(2 * np.pi * np.cumsum(f) / SR)) * .35 + band(noise(len(t)), 700, 6000) * np.abs(np.sin(2 * np.pi * 5 * t))) * np.exp(-t * 5), .75)
# 영역전개: 빨려 들어갔다가 터진다. 0.9초에 폭발
t = T(4.2); s = np.zeros(len(t)); u = T(.9); x = u / .9; add(s, 0, band(noise(len(u)), 200, 6000) * x ** 3 * .8 + np.sin(2 * np.pi * (60 * u + 240 * u ** 3)) * x ** 2 * .6)
u = T(3.3); add(s, .9, np.tanh(3 * (thump(u, 29, 260, 14, 1.6) * 1.6 + band(noise(len(u)), 50, 2600) * np.exp(-u * 5) * 1.4)) + .45 * sum(sin(f, u) * np.exp(-u * 1.3) for f in (110, 116.5, 155.6, 220.8, 233)))
save('Domain', room(s, 1.5, .4), .98)
t = T(.9); save('Blade', band(noise(len(t)), 2500, 11000) * np.clip(t * 6, 0, 1) * np.exp(-t * 5) * .5 + sum(sin(f, t) * np.exp(-t * d) * .3 for f, d in ((2210, 6), (3170, 7), (4630, 9), (5480, 11))), .55)
t = T(1.1); w = np.exp(-((t - .5) / .22) ** 2); save('Throw', band(noise(len(t)), 250, 2600) * w + np.sin(2 * np.pi * (500 * t - 180 * t * t)) * w * .35, .8)
t = T(1.6); s = np.tanh(3 * (thump(t, 42, 420, 26, 5) * 1.6 + band(noise(len(t)), 150, 5200) * np.exp(-t * 11) * 1.4)); [add(s, .1 + rg.uniform(0, .5), band(noise(2200), 900, 5000) * np.exp(-np.arange(2200) / SR * 90), .3) for _ in range(9)]; save('Impact', room(s, 1.2, .4), .98)
# 영역이 깨지는 소리
t = T(1.6); s = band(noise(len(t)), 1500, 9000) * np.exp(-t * 14)
for _ in range(46): u = T(.35); f = rg.uniform(1800, 6800); add(s, rg.uniform(0, .75) ** 1.6, sin(f, u) * np.exp(-u * rg.uniform(14, 34)), rg.uniform(.08, .28))
save('Shatter', room(s, .8, .3), .8)
# 이어지는 심장 소리와 낮은 떨림: 고용하는 동안
b = 60 / 84; total = 8 * b; s = np.zeros(int(total * SR)); u = T(.5)
for i in range(8):
    add(s, i * b, thump(u, 48, 70, 30, 13), .9); add(s, i * b + .2, thump(u, 44, 50, 30, 16), .55); v = T(.05); add(s, (i + .5) * b, sin(1900, v) * np.exp(-v * 120), .12)
    n = (110, 110, 130.8, 130.8, 98, 98, 123.5, 116.5)[i]; v = T(b); add(s, i * b, (sin(n, v) + .5 * sin(n * 2, v) + .3 * sin(n * 3, v)) * np.exp(-v * 3.2) * np.minimum(1, (v[-1] - v) / .02), .28)
    add(s, (i + .5) * b, (sin(n * 1.5, v) + .4 * sin(n * 3, v)) * np.exp(-v * 5) * np.minimum(1, (v[-1] - v) / .02), .14)
save('Tension', s, .7)

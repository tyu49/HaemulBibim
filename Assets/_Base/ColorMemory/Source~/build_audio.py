"""색깔 맞추기의 소리를 합성한다. 외부 음원은 쓰지 않는다.
실행: blender -b --factory-startup --python 이_파일 (PC에 Python이 없어 Blender의 것을 쓴다)
"""
import numpy as np, wave, os
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Audio'); os.makedirs(OUT, exist_ok=True); SR = 44100
T = lambda s: np.arange(int(s * SR)) / SR
sin = lambda f, t: np.sin(2 * np.pi * f * t)


def save(name, x, peak):
    x = x / np.abs(x).max() * peak * np.minimum((len(x) - np.arange(len(x))) / 400, 1)
    w = wave.open(os.path.join(OUT, name + '.wav'), 'wb'); w.setparams((1, 2, SR, 0, 'NONE', '')); w.writeframes((x * 32767).astype('<i2').tobytes()); w.close()


def bell(f, t, decay): return np.minimum(t / .004, 1) * (sin(f, t) * np.exp(-t * decay) + .45 * sin(2 * f, t) * np.exp(-t * decay * 1.7) + .22 * sin(3.01 * f, t) * np.exp(-t * decay * 2.8))


# 색마다 다른 음(도 레 미 솔 라 도). 귀로도 순서를 외울 수 있다.
t = T(.75)
for i, f in enumerate((523.25, 587.33, 659.25, 783.99, 880.0, 1046.5)): save(f'Tone_{i}', bell(f, t, 5.5), .6)
t = T(.6); save('Go', sum(np.where(t > d, bell(f, np.maximum(t - d, 0), 7), 0) for d, f in ((0, 783.99), (.09, 1046.5), (.18, 1567.98))), .7)
t = T(.12); save('Hop', np.sin(2 * np.pi * (260 * t + 1500 * t * t)) * np.exp(-t * 26), .5)
t = T(.36); save('Wrong', np.tanh(2.5 * (sin(138, t) + sin(147, t))) * np.minimum(t / .005, 1) * np.exp(-t * 7), .55)
t = T(.9); save('Right', sum(np.where(t > d, bell(f, np.maximum(t - d, 0), 5), 0) for d, f in ((0, 659.25), (.08, 830.6), (.16, 987.77), (.24, 1318.5))), .65)
t = T(.09); save('Tick', sin(1250, t) * np.exp(-t * 60), .6)
print('AUDIO OK')

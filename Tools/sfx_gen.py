"""
Anathema 효과음·배경음 합성기 (2026-12-06, 초안).
외부 소리 에셋 없이 numpy로 직접 합성해 Assets/Resources/Sfx, Assets/Resources/Music에 wav로 쓴다.
원칙: 타격음은 어택을 강하게, 잔향은 짧게. 무거운 주인공이라 저음 쿵을 많이 섞는다.
사용: python Tools/sfx_gen.py
"""
import os
import wave
import numpy as np
from scipy import signal

SR = 44100
ROOT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources")
rng = np.random.default_rng(7)


def t(d):
    return np.arange(int(SR * d)) / SR


def env(d, attack=0.002, decay=0.2, curve=1.0):
    x = t(d)
    a = np.clip(x / max(attack, 1e-4), 0, 1)
    return a * np.exp(-x / max(decay, 1e-4)) ** curve


def noise(d):
    return rng.uniform(-1, 1, len(t(d)))


def band(x, lo, hi, order=2):
    b, a = signal.butter(order, [lo / (SR / 2), min(hi / (SR / 2), 0.99)], btype="band")
    return signal.lfilter(b, a, x)


def low(x, hz, order=2):
    b, a = signal.butter(order, min(hz / (SR / 2), 0.99), btype="low")
    return signal.lfilter(b, a, x)


def high(x, hz, order=2):
    b, a = signal.butter(order, hz / (SR / 2), btype="high")
    return signal.lfilter(b, a, x)


def sine_sweep(d, f0, f1, curve=2.0):
    x = t(d)
    f = f1 + (f0 - f1) * np.exp(-x * curve / d * 3)
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def partials(d, freqs, decays, amps=None):
    x = t(d)
    out = np.zeros_like(x)
    amps = amps or [1.0] * len(freqs)
    for f, dc, a in zip(freqs, decays, amps):
        out += a * np.sin(2 * np.pi * f * x + rng.uniform(0, 6.28)) * np.exp(-x / dc)
    return out


def pad(x, d):
    n = int(SR * d)
    return np.pad(x, (0, max(0, n - len(x))))[:n]


def mix(d, *parts):
    out = np.zeros(int(SR * d))
    for p in parts:
        p = pad(p, d)
        out += p
    return out


def whoosh(d, lo, hi, amp=1.0):
    n = noise(d)
    x = t(d)
    # 가운데가 가장 큰 휘두름: 대역을 위로 쓸었다 내린다
    shape = np.sin(np.pi * np.clip(x / d, 0, 1)) ** 1.5
    a = band(n, lo, hi, 2) * shape
    b = band(n, lo * 1.8, hi * 1.6, 2) * shape ** 3
    return amp * (a + 0.5 * b)


def rattle(d, rate, lo=2500, hi=7000, decay=0.25):
    out = np.zeros(int(SR * d))
    k = 0.0
    while k < d:
        i = int(k * SR)
        click = band(noise(0.012), lo, hi, 2) * env(0.012, 0.0005, 0.003)
        amp = np.exp(-k / decay) * rng.uniform(0.4, 1.0)
        out[i:i + len(click)] += click[: len(out) - i] * amp
        k += rng.exponential(1 / rate)
    return out


def thump(d, f0, f1, decay, amp=1.0):
    return amp * sine_sweep(d, f0, f1, 3.0) * env(d, 0.001, decay)


def norm(x, peak=0.9):
    m = np.max(np.abs(x)) or 1.0
    return x / m * peak


def fade_out(x, ms=8):
    n = int(SR * ms / 1000)
    if n and len(x) > n:
        x[-n:] *= np.linspace(1, 0, n)
    return x


def write(folder, name, x, peak=0.9):
    x = fade_out(norm(np.tanh(x * 1.2), peak))
    os.makedirs(os.path.join(ROOT, folder), exist_ok=True)
    path = os.path.join(ROOT, folder, name + ".wav")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype(np.int16).tobytes())
    print("wrote", folder + "/" + name, f"{len(x) / SR:.2f}s")


def sfx():
    S = "Sfx"
    # 휘두르기: 무거운 도끼라 낮은 대역
    write(S, "swing", whoosh(0.2, 300, 1400))
    write(S, "swing_heavy", mix(0.34, whoosh(0.34, 160, 900), 0.3 * thump(0.34, 90, 50, 0.2)))
    write(S, "enemy_swing", whoosh(0.15, 700, 2600), 0.7)
    # 타격: 어택 강하게, 잔향 짧게
    write(S, "hit", mix(0.14, band(noise(0.14), 400, 3500) * env(0.14, 0.0005, 0.03), thump(0.14, 180, 70, 0.05)))
    write(S, "hit_heavy", mix(0.4, band(noise(0.4), 300, 4000) * env(0.4, 0.0005, 0.04), thump(0.4, 140, 45, 0.16, 1.4)))
    write(S, "crush", mix(0.6, low(noise(0.6), 900) * env(0.6, 0.001, 0.12) * 1.5, thump(0.6, 120, 35, 0.25, 1.4),
                          rattle(0.6, 60, 400, 2000, 0.15) * 0.6))
    write(S, "slam", mix(1.0, thump(1.0, 110, 30, 0.45, 1.6), low(noise(1.0), 400) * env(1.0, 0.002, 0.3),
                         rattle(1.0, 40, 800, 3000, 0.3) * 0.4))
    write(S, "wall_crash", mix(0.9, thump(0.9, 90, 35, 0.3, 1.5), low(noise(0.9), 1200) * env(0.9, 0.001, 0.15),
                               rattle(0.9, 70, 600, 3000, 0.35) * 0.7))
    write(S, "wood_break", mix(0.8, band(noise(0.8), 700, 4000) * env(0.8, 0.0005, 0.06) * 1.3,
                               rattle(0.8, 90, 500, 2500, 0.3), thump(0.8, 130, 60, 0.12)))
    write(S, "land", mix(0.2, thump(0.2, 100, 45, 0.07, 1.2), low(noise(0.2), 600) * env(0.2, 0.001, 0.03)), 0.7)
    write(S, "step", mix(0.14, thump(0.14, 90, 50, 0.04), rattle(0.14, 120, 3000, 8000, 0.04) * 0.25), 0.45)
    # 금속
    write(S, "clang", mix(0.6, partials(0.6, [523, 1247, 1988, 2871, 3920], [0.25, 0.18, 0.12, 0.08, 0.05]),
                          band(noise(0.6), 2000, 8000) * env(0.6, 0.0005, 0.01) * 2))
    write(S, "guard", mix(0.3, partials(0.3, [310, 742, 1310], [0.08, 0.06, 0.04]), low(noise(0.3), 1500) * env(0.3, 0.0005, 0.02) * 2,
                          thump(0.3, 120, 60, 0.06)))
    write(S, "parry", mix(0.9, partials(0.9, [1480, 2230, 2960, 3710, 5220], [0.45, 0.3, 0.22, 0.15, 0.1], [1, 0.8, 0.6, 0.5, 0.3]),
                          high(noise(0.9), 3000) * env(0.9, 0.0005, 0.015) * 2, thump(0.9, 200, 80, 0.08)))
    write(S, "hurt", mix(0.3, partials(0.3, [260, 610, 1150], [0.07, 0.05, 0.03]), thump(0.3, 150, 60, 0.08, 1.2),
                         band(noise(0.3), 300, 2000) * env(0.3, 0.0005, 0.03)))
    write(S, "brace", partials(0.14, [2093, 3136], [0.05, 0.03]) * env(0.14, 0.001, 0.2), 0.55)  # 패링 타이밍 신호
    # 도끼·사슬
    write(S, "axe_throw", mix(0.4, whoosh(0.4, 400, 2000), rattle(0.4, 50, 3000, 9000, 0.3) * 0.5))
    write(S, "axe_stick", mix(0.22, thump(0.22, 220, 110, 0.05, 1.2), band(noise(0.22), 1500, 6000) * env(0.22, 0.0005, 0.008) * 2))
    write(S, "axe_catch", rattle(0.2, 120, 2500, 8000, 0.06), 0.6)
    write(S, "chain_yank", mix(0.35, rattle(0.35, 140, 2000, 8000, 0.15), whoosh(0.35, 500, 2500) * 0.6))
    write(S, "bow", mix(0.25, partials(0.25, [196, 392, 588], [0.06, 0.04, 0.03]), whoosh(0.25, 1500, 6000) * 0.3), 0.6)
    write(S, "throw", whoosh(0.2, 600, 3000), 0.55)
    # 봉인
    x = t(0.7)
    seal = np.zeros_like(x)
    for f in (220, 277, 330):
        seal += np.sin(2 * np.pi * f * (1 + 0.5 * x / 0.7) * x) * env(0.7, 0.05, 0.3)
    write(S, "debuff", mix(0.7, seal * 0.6, rattle(0.7, 60, 2500, 7000, 0.2) * 0.6, thump(0.7, 90, 50, 0.1)))
    gong = partials(2.4, [55, 82.4, 110, 164.8, 233], [1.2, 0.9, 0.7, 0.5, 0.3], [1, 0.7, 0.6, 0.4, 0.2])
    write(S, "sealed", mix(2.4, gong, rattle(2.4, 50, 1500, 6000, 0.8) * 0.7, thump(2.4, 70, 30, 0.6, 1.2)))
    write(S, "release", mix(0.5, partials(0.5, [880, 1320, 1760], [0.15, 0.1, 0.08]), high(noise(0.5), 4000) * env(0.5, 0.01, 0.1) * 0.5), 0.6)
    # 줍기·UI
    write(S, "coin", mix(0.18, partials(0.18, [1318.5], [0.05]), pad(partials(0.12, [1760], [0.05]), 0.18) * 0) +
          np.concatenate([np.zeros(int(SR * 0.05)), partials(0.13, [1760], [0.05])]), 0.5)
    write(S, "ui_move", band(noise(0.04), 2000, 6000) * env(0.04, 0.0005, 0.008), 0.35)
    write(S, "ui_select", mix(0.14, thump(0.14, 200, 90, 0.04), partials(0.14, [880], [0.04]) * 0.5), 0.5)
    write(S, "enemy_die", mix(0.35, low(noise(0.35), 1200) * env(0.35, 0.001, 0.07), thump(0.35, 160, 60, 0.1)), 0.7)


def loop_fix(x, ms=400):
    """끝을 처음에 겹쳐 이음매 없이 돌게 한다."""
    n = int(SR * ms / 1000)
    head = x[:n].copy()
    x = x[n:].copy()
    ramp = np.linspace(0, 1, n)
    x[-n:] = x[-n:] * (1 - ramp) + head * ramp
    return x


def drone(d, root_hz, detune=0.3):
    x = t(d)
    out = np.zeros_like(x)
    for mult, amp in ((1, 1.0), (1.5, 0.5), (2, 0.35), (3, 0.12)):
        for k in (-detune, detune):
            out += amp * signal.sawtooth(2 * np.pi * (root_hz * mult + k) * x)
    lfo = 0.5 + 0.5 * np.sin(2 * np.pi * x / d * 2)
    return low(out, 300 + 500 * 0.5) * (0.6 + 0.4 * lfo)


def drum(d, bpm, pattern):
    out = np.zeros(int(SR * d))
    beat = 60 / bpm
    i = 0
    k = 0.0
    while k < d:
        hit = pattern[i % len(pattern)]
        if hit:
            s = thump(0.5, 110 if hit == 2 else 80, 40, 0.18 if hit == 2 else 0.25, 1.0)
            s += low(noise(0.5), 500) * env(0.5, 0.001, 0.04) * 0.5
            j = int(k * SR)
            out[j:j + len(s)] += s[: len(out) - j]
        k += beat / 2
        i += 1
    return out


def music():
    M = "Music"
    d = 32.0
    wind = low(noise(d + 0.4), 500) * (0.5 + 0.5 * np.sin(2 * np.pi * t(d + 0.4) / (d + 0.4) * 3))
    write(M, "field", loop_fix(drone(d + 0.4, 36.7) * 0.8 + wind * 0.25), 0.5)
    write(M, "title", loop_fix(drone(d + 0.4, 32.7, 0.2) * 0.9 + wind * 0.15), 0.45)
    bd = 60 / 132 * 32  # 132 BPM 16마디(박 32개)
    boss = drone(bd + 0.4, 36.7, 0.5) * 0.7 + drum(bd + 0.4, 132, [1, 0, 0, 2, 1, 0, 2, 0])
    write(M, "boss", loop_fix(boss, 400), 0.6)


if __name__ == "__main__":
    sfx()
    music()

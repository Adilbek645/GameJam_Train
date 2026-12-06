"""
Музыка боя с задачей тысячелетия и удар появления босса.
  Music/music_boss.wav — 150 BPM, ре минор (гармонический), 24 такта (~38 с), бесшовная петля:
      A: пульсирующий бас восьмыми, бочка на каждую долю, хор-пэд;      Dm  Bb  Gm  A  ×2
      B: героическая мелодия (квадрат + октава), малый барабан на 2 и 4; Dm  Bb  Gm  A | Dm Bb C A
      C: кульминация — арпеджио шестнадцатыми, литавры, сбивка в конце;  Bb  C  Dm  Dm | Gm A A A
  Sfx/boss_intro.wav — удар с низким «бумом», диссонансной медью и хвостом.
Те же 8-битные краски, что у остальной музыки (квадрат, треугольник, шум), плюс расстроенные пилы для хора.
Запуск (из папки Train Hell): python Tools/Audio/make_boss_music.py Assets/Resources/Audio
"""
import os
import sys
import wave

import numpy as np

MSR = 32000  # частота музыки — как у music_battle / music_menu
SSR = 22050  # частота эффектов
BPM = 150
BEAT = 60.0 / BPM
BAR = 4 * BEAT


def hz(m):
    return 440.0 * 2 ** ((m - 69) / 12.0)


def t_axis(dur, sr):
    return np.arange(int(dur * sr)) / sr


def square(f, dur, sr, duty=0.5):
    ph = (f * t_axis(dur, sr)) % 1.0
    return np.where(ph < duty, 1.0, -1.0)


def saw(f, dur, sr):
    ph = (f * t_axis(dur, sr)) % 1.0
    return 2.0 * ph - 1.0


def tri(f, dur, sr):
    ph = (f * t_axis(dur, sr)) % 1.0
    return 4.0 * np.abs(ph - 0.5) - 1.0


def lowpass(x, cutoff, sr):
    a = np.exp(-2 * np.pi * cutoff / sr)
    y = np.empty_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc = (1 - a) * x[i] + a * acc
        y[i] = acc
    return y


def env(n, sr, a=0.005, r=0.05, hold=None):
    e = np.ones(n)
    na = max(1, int(a * sr))
    nr = max(1, int(r * sr))
    e[:na] = np.linspace(0, 1, na)
    e[-nr:] *= np.linspace(1, 0, nr)
    return e


def decay(n, k):
    return np.exp(-k * np.linspace(0, 1, n))


class Track:
    def __init__(self, dur, sr):
        self.sr = sr
        self.buf = np.zeros(int(dur * sr) + sr * 3)  # запас под хвосты — потом заворачивается в начало
        self.length = int(dur * sr)

    def add(self, sig, start):
        i = int(start * self.sr)
        self.buf[i:i + len(sig)] += sig

    def loop(self):
        out = self.buf[:self.length].copy()
        tail = self.buf[self.length:]
        out[:len(tail)] += tail[:self.length]  # хвосты последнего такта — в начало, петля без щелчка
        return out


# ---------------- инструменты ----------------
def bass_note(m, dur, sr):
    n = int(dur * sr)
    s = square(hz(m), dur, sr, 0.5) * 0.55 + np.sin(2 * np.pi * hz(m - 12) * t_axis(dur, sr)) * 0.6
    return lowpass(s, 900, sr) * decay(n, 3.0) * env(n, sr, 0.002, 0.02)


def pad_chord(notes, dur, sr):
    n = int(dur * sr)
    s = np.zeros(n)
    for m in notes:
        for det in (-0.12, 0.0, 0.11):  # три расстроенные пилы — «хор»
            s += saw(hz(m) * 2 ** (det / 12), dur, sr)
    s /= len(notes) * 3
    return lowpass(s, 1400, sr) * env(n, sr, 0.25, 0.3)


def lead_note(m, dur, sr):
    n = int(dur * sr)
    t = t_axis(dur, sr)
    vib = 1 + 0.006 * np.sin(2 * np.pi * 5.5 * t) * np.clip(t / 0.25, 0, 1)  # вибрато на длинных нотах
    ph = np.cumsum(hz(m) * vib / sr) % 1.0
    s = np.where(ph < 0.25, 1.0, -1.0) * 0.6
    ph2 = np.cumsum(hz(m + 12) * vib / sr) % 1.0
    s += np.where(ph2 < 0.5, 1.0, -1.0) * 0.22  # октава выше — «медь»
    return lowpass(s, 3200, sr) * env(n, sr, 0.01, 0.06)


def arp_note(m, dur, sr):
    n = int(dur * sr)
    return tri(hz(m), dur, sr) * decay(n, 4.0) * env(n, sr, 0.002, 0.01)


def kick(sr):
    dur = 0.28
    t = t_axis(dur, sr)
    f = 45 + 110 * np.exp(-t * 28)
    s = np.sin(2 * np.pi * np.cumsum(f) / sr) * np.exp(-t * 11)
    s[:int(0.004 * sr)] += np.random.default_rng(1).uniform(-1, 1, int(0.004 * sr)) * 0.5  # щелчок
    return s


def snare(sr, rng):
    dur = 0.2
    n = int(dur * sr)
    t = t_axis(dur, sr)
    noise = rng.uniform(-1, 1, n)
    noise = noise - lowpass(noise, 1200, sr)
    s = noise * np.exp(-t * 18) * 0.7 + np.sin(2 * np.pi * 185 * t) * np.exp(-t * 30) * 0.5
    return s


def hat(sr, rng, open_=False):
    dur = 0.12 if open_ else 0.04
    n = int(dur * sr)
    noise = rng.uniform(-1, 1, n)
    noise = noise - lowpass(noise, 6000, sr)
    return noise * decay(n, 5 if open_ else 9) * 0.35


def timpani(m, sr):
    dur = 1.2
    t = t_axis(dur, sr)
    f = hz(m) * (1 + 0.08 * np.exp(-t * 12))
    return np.sin(2 * np.pi * np.cumsum(f) / sr) * np.exp(-t * 3.5)


# ---------------- партитура ----------------
D3, F3, G3, A3, Bb3, C4, Cs4, D4 = 50, 53, 55, 57, 58, 60, 61, 62
CHORDS = {  # бас (корень), пэд
    "Dm": (38, [62, 65, 69]),
    "Bb": (34, [62, 65, 70]),
    "Gm": (31, [62, 67, 70]),
    "A": (33, [61, 64, 69]),
    "C": (36, [60, 64, 67]),
}
FORM = (["Dm", "Bb", "Gm", "A"] * 2 +                       # A
        ["Dm", "Bb", "Gm", "A", "Dm", "Bb", "C", "A"] +      # B
        ["Bb", "C", "Dm", "Dm", "Gm", "A", "A", "A"])         # C

# Мелодия раздела B: (доля от начала раздела, длина в долях, MIDI)
MELODY = [
    (0, 1, 74), (1, .5, 69), (1.5, .5, 74), (2, 1, 77), (3, 1, 76),
    (4, 1.5, 74), (5.5, .5, 72), (6, 2, 70),
    (8, 1, 67), (9, 1, 70), (10, 1, 74), (11, 1, 79),
    (12, 2, 76), (14, 1, 73), (15, 1, 69),
    (16, 1.5, 81), (17.5, .5, 79), (18, 1, 77), (19, 1, 76),
    (20, 1, 77), (21, 1, 74), (22, 2, 70),
    (24, 1, 72), (25, 1, 76), (26, 1, 79), (27, 1, 84),
    (28, 3, 81), (31, 1, 85),
]
# Мелодия раздела C — выше и короче, поверх арпеджио
MELODY_C = [
    (0, 2, 82), (2, 2, 81), (4, 2, 79), (6, 2, 76),
    (8, 3, 77), (11, 1, 76), (12, 4, 74),
    (16, 2, 79), (18, 2, 82), (20, 1.5, 81), (21.5, .5, 79), (22, 2, 76),
    (24, 1, 73), (25, 1, 76), (26, 1, 79), (27, 1, 81), (28, 4, 85),
]
ARP = {"Bb": [58, 62, 65, 70], "C": [60, 64, 67, 72], "Dm": [62, 65, 69, 74], "Gm": [55, 58, 62, 67], "A": [57, 61, 64, 69]}


def make_music():
    sr = MSR
    rng = np.random.default_rng(7)
    total = len(FORM) * BAR
    drums, bass, pad, lead, arps = (Track(total, sr) for _ in range(5))
    k, tim = kick(sr), None

    for bar, name in enumerate(FORM):
        root, chord = CHORDS[name]
        t0 = bar * BAR
        section = "A" if bar < 8 else "B" if bar < 16 else "C"
        pad.add(pad_chord(chord, BAR + 0.2, sr), t0)
        # Бас: восьмые «корень — октава»; в C — шестнадцатые
        step = BEAT / (4 if section == "C" else 2)
        for i in range(int(BAR / step)):
            m = root + (12 if i % 2 else 0)
            bass.add(bass_note(m, step * 0.95, sr), t0 + i * step)
        # Ударные
        for b in range(4):
            drums.add(k * 0.9, t0 + b * BEAT)
            if section != "A" and b in (1, 3):
                drums.add(snare(sr, rng) * 0.8, t0 + b * BEAT)
            for h in range(2 if section != "C" else 4):
                drums.add(hat(sr, rng, open_=(h == 1 and section != "C")), t0 + b * BEAT + h * BEAT / (2 if section != "C" else 4))
        if bar % 8 == 0:
            drums.add(timpani(root + 12, sr) * 0.9, t0)  # литавры на начало каждой части
        if section == "C":
            notes = ARP[name]
            for i in range(16):
                arps.add(arp_note(notes[i % 4] + (12 if i // 4 % 2 else 0), BEAT / 4 * 0.9, sr), t0 + i * BEAT / 4)
        if bar == len(FORM) - 1:
            # Сбивка: малый барабан шестнадцатыми на последней доле — обратно в начало
            for i in range(4):
                drums.add(snare(sr, rng) * (0.5 + i * 0.15), t0 + 3 * BEAT + i * BEAT / 4)

    for start, length, m in MELODY:
        lead.add(lead_note(m, length * BEAT * 0.95, sr), 8 * BAR + start * BEAT)
    for start, length, m in MELODY_C:
        lead.add(lead_note(m, length * BEAT * 0.95, sr) * 0.85, 16 * BAR + start * BEAT)
    # В разделе A мелодия — только намёк в 5–8 тактах (ниже на октаву, тише)
    for start, length, m in MELODY[:15]:
        lead.add(lead_note(m - 12, length * BEAT * 0.95, sr) * 0.45, 4 * BAR + start * BEAT)

    song = (drums.loop() * 0.55 + bass.loop() * 0.42 + pad.loop() * 0.32 + lead.loop() * 0.34 + arps.loop() * 0.3)
    song -= lowpass(song, 25, sr)                       # без постоянной составляющей (квадраты с узкой скважностью)
    swell = np.ones(len(song))
    swell[int(16 * BAR * sr):] = 1.15                   # кульминация чуть громче
    song = np.tanh(song * swell / np.max(np.abs(song)) * 3.2)  # мягкое сжатие: плотно, как остальная музыка
    return song


def make_sting():
    sr = SSR
    rng = np.random.default_rng(3)
    dur = 2.2
    n = int(dur * sr)
    t = t_axis(dur, sr)
    boom_f = 30 + 70 * np.exp(-t * 9)
    boom = np.sin(2 * np.pi * np.cumsum(boom_f) / sr) * np.exp(-t * 2.2)
    noise = lowpass(rng.uniform(-1, 1, n), 700, sr) * np.exp(-t * 6) * 1.2
    # Медь: ре и ля-бемоль (тритон) + ре октавой — тревожно
    brass = np.zeros(n)
    for m in (50, 56, 62, 68):
        for det in (-0.1, 0.1):
            brass += saw(hz(m) * 2 ** (det / 12), dur, sr)
    brass = lowpass(brass / 8, 1800, sr) * env(n, sr, 0.02, 1.2) * np.exp(-t * 1.1)
    s = boom * 0.9 + noise * 0.5 + brass * 0.55
    return s


def write(path, x, sr, peak):
    x = x / max(1e-9, np.max(np.abs(x))) * peak
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(data.tobytes())
    print(f"{os.path.basename(path)}: {len(x) / sr:.1f} s")


if __name__ == "__main__":
    root = sys.argv[1] if len(sys.argv) > 1 else os.path.join("Assets", "Resources", "Audio")
    write(os.path.join(root, "Music", "music_boss.wav"), make_music(), MSR, 0.8)
    write(os.path.join(root, "Sfx", "boss_intro.wav"), make_sting(), SSR, 0.9)

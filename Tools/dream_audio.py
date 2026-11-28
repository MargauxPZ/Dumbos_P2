"""Composes and synthesises the "When Elephants Fly" soundtrack, ambience and effects.

Everything is generated here (no third-party audio), so the sound can be shared and re-made freely.
Run with the tracking environment's Python (it has numpy):

    DigiPhantStarter/Tracking/.venv/bin/python Tools/dream_audio.py Assets/WhenElephantsFly/Audio

Music is written in layers that Unity blends by place, like the light:
  Music Pad        - everywhere: slow, warm chords (D major, dreamy extended harmony)
  Music Box        - inflatable landscape: playful music-box arpeggios, bell-like FM tones
  Glass Harp       - gummy meadow: airy glass harmonics and soft water-drop notes
All three share tempo, key and loop length (48 s), so any mix stays in time and in tune.
"""
import sys
import wave
from pathlib import Path

import numpy as np

SR = 44100
BPM = 80
BEAT = 60 / BPM
BARS = 16
LOOP = BARS * 4 * BEAT            # 48 s
rng = np.random.default_rng(20261126)


def midi(n):
    return 440.0 * 2 ** ((n - 69) / 12)


# Dmaj9 | Bm9 | Gmaj7#11 | A6sus4 (each chord 2 bars, cycle twice)
CHORDS = [
    [50, 57, 61, 64, 66],   # D A C# E F#
    [47, 54, 57, 61, 62],   # B F# A C# D
    [43, 50, 54, 59, 61],   # G D F# B C#
    [45, 52, 57, 59, 62],   # A E A B D
]
PENTA = [62, 64, 66, 69, 71, 74, 76, 78, 81, 83]   # D major pentatonic, upper register


def env(n, attack, release, total):
    t = np.arange(n) / SR
    e = np.minimum(1, t / max(attack, 1e-4))
    tail = np.clip((total - t) / max(release, 1e-4), 0, 1)
    return e * tail


def _fft_convolve(x, h):
    n = len(x) + len(h) - 1
    size = 1 << (n - 1).bit_length()
    return np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(h, size), size)[:len(x)]


def lowpass(x, cutoff):
    """One-pole low-pass, computed as a convolution with its (truncated) impulse response."""
    a = np.exp(-2 * np.pi * cutoff / SR)
    length = min(len(x), int(np.log(1e-5) / np.log(a)) + 1)
    h = (1 - a) * a ** np.arange(length)
    return _fft_convolve(x, h)


def _comb(x, d, g):
    """y[n] = x[n] + g * y[n - d], vectorised block by block (each block depends only on the previous one)."""
    y = np.array(x, dtype=float)
    for start in range(d, len(y), d):
        end = min(start + d, len(y))
        y[start:end] += g * y[start - d:end - d]
    return y


def _allpass(x, d, g):
    """y[n] = -g x[n] + x[n - d] + g y[n - d], block-vectorised the same way."""
    y = -g * np.array(x, dtype=float)
    y[d:] += x[:-d]
    for start in range(d, len(y), d):
        end = min(start + d, len(y))
        y[start:end] += g * y[start - d:end - d]
    return y


def reverb(x, decay=2.6, mix=.35, seed=0):
    """Small Schroeder reverb (4 combs + 2 allpasses) per channel for a soft, wide space."""
    out = np.zeros_like(x)
    for ch in range(2):
        sig = x[:, ch]
        wet = np.zeros_like(sig)
        for ms in [29.7, 37.1, 41.1, 43.7]:
            d = int(SR * (ms + ch * 1.3 + seed) / 1000)
            wet += _comb(sig, d, 10 ** (-3 * d / SR / decay))
        wet /= 4
        for ms, g in [(5.0, .7), (1.7, .7)]:
            wet = _allpass(wet, int(SR * ms / 1000), g)
        out[:, ch] = (1 - mix) * sig + mix * wet * 1.6
    return out


def seamless(buf, length):
    """Folds everything past the loop point back onto the start so the loop never clicks."""
    n = int(length * SR)
    out = buf[:n].copy()
    tail = buf[n:]
    out[:len(tail)] += tail[:n]
    return out


def crossfade_loop(buf, length, fade=2.0):
    """Equal-power crossfade of the overrun onto the start: click-free loops for noisy textures."""
    n, f = int(length * SR), int(fade * SR)
    out = buf[:n].copy()
    t = np.linspace(0, np.pi / 2, f)[:, None]
    out[:f] = buf[:f] * np.sin(t) + buf[n:n + f] * np.cos(t)
    return out


def write(path, stereo, gain=.9):
    stereo = stereo - stereo.mean(axis=0)       # no DC offset
    peak = np.max(np.abs(stereo)) or 1
    data = (stereo / peak * gain * 32767).astype(np.int16)
    with wave.open(str(path), 'wb') as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print('wrote', path, f'{len(stereo) / SR:.1f}s')


def canvas(seconds):
    return np.zeros((int(seconds * SR), 2))


def add(buf, start, mono, pan=0.0):
    i = int(start * SR)
    j = min(len(buf), i + len(mono))
    if j <= i:
        return
    l, r = np.sqrt((1 - pan) / 2), np.sqrt((1 + pan) / 2)
    buf[i:j, 0] += mono[:j - i] * l
    buf[i:j, 1] += mono[:j - i] * r


# ---------------- instruments ----------------

def pad_note(f, dur):
    n = int(dur * SR)
    t = np.arange(n) / SR
    x = np.zeros(n)
    for detune, amp in [(-.004, .5), (0, .7), (.005, .5)]:
        ff = f * (1 + detune)
        x += amp * (np.sin(2 * np.pi * ff * t) + .25 * np.sin(2 * np.pi * 2 * ff * t) + .08 * np.sin(2 * np.pi * 3 * ff * t))
    x *= 1 + .06 * np.sin(2 * np.pi * .35 * t + f)          # slow shimmer
    return x * env(n, 1.8, 2.2, dur)


def bell(f, dur=2.2, brightness=1.0):
    """FM music-box / celesta tone."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    index = 2.2 * brightness * np.exp(-t / .35)
    x = np.sin(2 * np.pi * f * t + index * np.sin(2 * np.pi * f * 3.5 * t))
    x += .18 * np.sin(2 * np.pi * f * 2 * t) * np.exp(-t / .5)
    return x * np.exp(-t / .75) * np.minimum(1, t / .002)


def glass(f, dur):
    """Glass-harp tone: pure partials with a slow swell."""
    n = int(dur * SR)
    t = np.arange(n) / SR
    x = np.sin(2 * np.pi * f * t) + .3 * np.sin(2 * np.pi * f * 2.01 * t) + .12 * np.sin(2 * np.pi * f * 3.02 * t)
    swell = np.sin(np.pi * np.clip(t / dur, 0, 1)) ** 1.5
    return x * swell * (1 + .05 * np.sin(2 * np.pi * 5.2 * t))


def drop(f):
    """Water-drop pluck: quick pitch fall, short sine."""
    n = int(.35 * SR)
    t = np.arange(n) / SR
    freq = f * (1 + .9 * np.exp(-t / .012))
    phase = 2 * np.pi * np.cumsum(freq) / SR
    return np.sin(phase) * np.exp(-t / .09) * np.minimum(1, t / .001)


# ---------------- music layers ----------------

def music_pad():
    buf = canvas(LOOP + 6)
    chord_len = 2 * 4 * BEAT
    for k in range(BARS // 2):
        chord = CHORDS[k % 4]
        for i, note in enumerate(chord):
            add(buf, k * chord_len, pad_note(midi(note), chord_len + 1.6) * .16, pan=(i - 2) * .25)
        add(buf, k * chord_len, pad_note(midi(chord[0] - 12), chord_len + 1.6) * .22, 0)    # soft root
    buf[:, 0] = lowpass(buf[:, 0], 2400)
    buf[:, 1] = lowpass(buf[:, 1], 2400)
    return seamless(reverb(buf, 3.2, .4), LOOP)


def music_box():
    buf = canvas(LOOP + 5)
    chord_len = 2 * 4 * BEAT
    step = BEAT / 2
    for k in range(BARS // 2):
        chord_pcs = {n % 12 for n in CHORDS[k % 4]}
        notes = [n for n in PENTA if n % 12 in chord_pcs] or PENTA
        pattern = rng.choice(notes, size=16)
        for s in range(16):
            if rng.random() < .28:      # breathing space: not every step plays
                continue
            t0 = k * chord_len + s * step + rng.normal(0, .008)
            vel = .55 + .45 * rng.random() * (1 if s % 4 == 0 else .7)
            add(buf, t0, bell(midi(int(pattern[s])), 2.0) * vel * .3, pan=rng.uniform(-.6, .6))
    return seamless(reverb(buf, 2.4, .38, seed=3), LOOP)


def glass_harp():
    buf = canvas(LOOP + 6)
    chord_len = 2 * 4 * BEAT
    for k in range(BARS // 2):
        chord = CHORDS[k % 4]
        top = [n + 12 for n in chord[2:]]
        for i, note in enumerate(top):
            add(buf, k * chord_len + i * BEAT * .75, glass(midi(note), chord_len * .9) * .12, pan=(i - 1) * .4)
        for d in range(int(rng.integers(3, 6))):
            t0 = k * chord_len + rng.uniform(0, chord_len)
            add(buf, t0, drop(midi(int(rng.choice(PENTA[3:])))) * .22, pan=rng.uniform(-.8, .8))
    return seamless(reverb(buf, 3.6, .45, seed=5), LOOP)


# ---------------- ambience ----------------

def noise(seconds, colour='brown'):
    n = int(seconds * SR)
    w = rng.normal(0, 1, n)
    if colour == 'brown':
        x = np.cumsum(w)
        x -= lowpass(x, 3)            # remove drift
        return x / (np.max(np.abs(x)) or 1)
    return w


def ambience_inflatables(seconds=24):
    buf = canvas(seconds + 3)
    air = noise(seconds + 3)
    air = lowpass(air, 500) * .25
    buf[:, 0] += air
    buf[:, 1] += np.roll(air, 4410)
    for _ in range(9):                # distant rubbery creaks
        t0 = rng.uniform(0, seconds)
        add(buf, t0, squeak(rng.uniform(140, 260), rng.uniform(.25, .5)) * .07, pan=rng.uniform(-.9, .9))
    return crossfade_loop(reverb(buf, 2.0, .3, seed=7), seconds)


def ambience_meadow(seconds=24):
    buf = canvas(seconds + 3)
    w = noise(seconds + 3, 'white')
    soft = lowpass(lowpass(lowpass(w, 900), 900), 900)   # 18 dB/octave: water, not hiss
    lap = soft - lowpass(soft, 180)
    t = np.arange(len(lap)) / SR
    swell = .5 + .5 * np.sin(2 * np.pi * .18 * t) * np.sin(2 * np.pi * .07 * t + 1)
    lap *= swell * .55
    buf[:, 0] += lap
    buf[:, 1] += np.roll(lap, 3000)
    for _ in range(26):
        add(buf, rng.uniform(0, seconds), drop(rng.uniform(900, 2200)) * rng.uniform(.05, .14), pan=rng.uniform(-.9, .9))
    return crossfade_loop(reverb(buf, 1.8, .3, seed=9), seconds)


def ambience_ocean(seconds=27):
    """Slow surf: three wave breaks per loop (wash builds, breaks, recedes) over a low sea rumble."""
    buf = canvas(seconds + 3)
    n = len(buf)
    t = np.arange(n) / SR
    rumble = lowpass(noise(seconds + 3), 220) * .35
    w = noise(seconds + 3, 'white')
    wash = lowpass(lowpass(w, 1800), 1800) - lowpass(w, 150)
    period = 9.0
    phase = (t % period) / period
    env = np.where(phase < .55, (phase / .55) ** 2.2, np.exp(-(phase - .55) * 6))   # build, break, recede
    env *= .75 + .25 * np.sin(2 * np.pi * t / (period * 3) + 1)
    surf = wash * env * .9
    buf[:, 0] += rumble + surf
    buf[:, 1] += np.roll(rumble, 2205) + np.roll(surf, 1600)
    return crossfade_loop(reverb(buf, 2.2, .25, seed=13), seconds)


# ---------------- effects ----------------

def squeak(f, dur):
    n = int(dur * SR)
    t = np.arange(n) / SR
    freq = f * (1 + .25 * np.sin(np.pi * t / dur)) * (1 + .03 * np.sin(2 * np.pi * 28 * t))
    phase = 2 * np.pi * np.cumsum(freq) / SR
    x = np.sin(phase) + .4 * np.sin(2 * phase) + .2 * np.sin(3 * phase)
    return x * np.sin(np.pi * t / dur) ** 2


def pop(seed):
    r = np.random.default_rng(seed)
    n = int(.12 * SR)
    t = np.arange(n) / SR
    click = r.normal(0, 1, n) * np.exp(-t / .004)
    click = click - lowpass(click, 1500)
    tone = drop(r.uniform(1400, 2200))[:n] * .6
    click = lowpass(click, 4500)               # round, not hissy
    x = click * .35 + tone
    return np.column_stack([x, x])


def boing(seed):
    """Soft gel landing: low squishy wobble."""
    r = np.random.default_rng(seed)
    n = int(.32 * SR)
    t = np.arange(n) / SR
    f = r.uniform(150, 210) * (1 + .35 * np.exp(-t / .05)) * (1 + .06 * np.sin(2 * np.pi * 18 * t))
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / .09) * np.minimum(1, t / .004)
    x = lowpass(x, 1200)
    return np.column_stack([x, x])


def finale_chime():
    """Arrival: a rising music-box cascade over a swelling Dmaj9 pad that resolves on D (about 7 s)."""
    buf = canvas(10)
    for i, note in enumerate([50, 57, 61, 64, 66]):
        add(buf, 0, pad_note(midi(note), 7.5) * .14, pan=(i - 2) * .25)
    cascade = [62, 66, 69, 73, 74, 78, 81, 85, 86]
    for i, note in enumerate(cascade):
        add(buf, .15 + i * .16, bell(midi(note), 2.4, 1.2) * (.30 + .02 * i), pan=-.6 + 1.2 * i / len(cascade))
    for i, note in enumerate([74, 78, 81, 86]):           # final sparkle chord
        add(buf, 1.75, bell(midi(note), 3.5, .8) * .22, pan=(i - 1.5) * .35)
    add(buf, 1.75, glass(midi(98), 4.0) * .08, 0)
    out = reverb(buf, 3.4, .45, seed=11)
    fade = np.clip((10 - np.arange(len(out)) / SR) / 2.5, 0, 1)[:, None]
    return out * fade


def main():
    out = Path(sys.argv[1] if len(sys.argv) > 1 else 'Audio')
    out.mkdir(parents=True, exist_ok=True)
    write(out / 'Music Pad.wav', music_pad(), .7)
    write(out / 'Music Box.wav', music_box(), .7)
    write(out / 'Glass Harp.wav', glass_harp(), .7)
    write(out / 'Ambience Inflatables.wav', ambience_inflatables(), .55)
    write(out / 'Ambience Meadow.wav', ambience_meadow(), .6)
    for i in range(3):
        write(out / f'Bubble Pop {i + 1}.wav', reverb(pop(100 + i), 1.0, .25), .6)
    for i in range(2):
        write(out / f'Gummy Boing {i + 1}.wav', reverb(boing(200 + i), .8, .2), .5)
    write(out / 'Finale Chime.wav', finale_chime(), .75)
    write(out / 'Ambience Ocean.wav', ambience_ocean(), .6)
    for i in range(2):
        s = squeak(rng.uniform(180, 300), .4)
        write(out / f'Vinyl Squeak {i + 1}.wav', reverb(np.column_stack([s, s]), 1.2, .25), .4)


if __name__ == '__main__':
    main()

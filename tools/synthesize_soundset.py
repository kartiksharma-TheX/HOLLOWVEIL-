#!/usr/bin/env python3
"""
HOLLOWVEIL 7-track non-dialogue soundset - original procedural synthesis.

No recorded/copyrighted audio. Rain, building, tape hiss, sari drag, radio static,
an original generative tanpura-style radio instrumental (no vocals, no existing
composition), plus door/lift/tap foley - all synthesized with numpy and written
as 16-bit WAV masters for Assets/Audio (ship OGG conversions inside the audio pack).

Run: .venv/bin/python tools/synthesize_soundset.py
"""
import os
import wave

import numpy as np

OUT = "unity/source/Assets/Audio"
SR = 22050
rng = np.random.default_rng(19980612)


def save(name, audio, sr=SR):
    os.makedirs(OUT, exist_ok=True)
    audio = np.clip(audio, -1, 1)
    data = (audio * 32767).astype(np.int16)
    path = os.path.join(OUT, name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(data.tobytes())
    print(f"{name}: {len(audio) / sr:.1f}s")


def lowpass(x, taps=24):
    kernel = np.ones(taps) / taps
    return np.convolve(x, kernel, mode="same")


def highpass(x, taps=24):
    return x - lowpass(x, taps)


def noise(seconds):
    return rng.normal(0, 1, int(seconds * SR))


def envelope_loop(x, period, depth=0.25):
    t = np.arange(len(x)) / SR
    return x * (1 - depth + depth * (0.5 + 0.5 * np.sin(2 * np.pi * t / period)))


def rain():
    x = lowpass(noise(30), 10) * 0.55 + lowpass(noise(30), 60) * 0.35
    x = envelope_loop(x, 7.0, 0.18)
    save("rain_loop.wav", x * 0.5)


def building():
    t = np.arange(30 * SR) / SR
    x = 0.12 * np.sin(2 * np.pi * 50 * t) + 0.06 * np.sin(2 * np.pi * 100 * t)
    x += lowpass(noise(30), 220) * 0.20                      # fan / air
    x += (rng.random(len(t)) < 0.00004) * 0.4 * np.sin(2 * np.pi * 180 * t)  # distant relay ticks
    save("building_loop.wav", envelope_loop(x, 11.0, 0.1))


def tape_hiss():
    save("tape_hiss.wav", highpass(noise(20), 6) * 0.06)


def sari_drag():
    x = noise(12)
    # band-swept chiffon: amplitude follows slow dragging strokes
    t = np.arange(len(x)) / SR
    strokes = np.clip(np.sin(2 * np.pi * t / 3.0), 0, None) ** 2
    save("sari_drag.wav", lowpass(x, 8) * strokes * 0.28)


def radio_static():
    x = noise(15) * 0.16
    crackle = (rng.random(len(x)) < 0.0006) * rng.normal(0, 0.7, len(x))
    save("radio_static.wav", highpass(x + crackle, 4))


def karplus(freq, seconds, damp=0.996):
    n = int(SR / freq)
    buf = rng.normal(0, 1, n)
    out = np.zeros(int(seconds * SR))
    idx = 0
    ring = buf.copy()
    for i in range(len(out)):
        cur = ring[idx]
        nxt = ring[(idx + 1) % n]
        ring[idx] = damp * 0.5 * (cur + nxt)
        out[i] = cur
        idx = (idx + 1) % n
    return out


def radio_instrumental():
    # Original generative drone in D: tanpura-like plucks, slow, no melody copyright,
    # no vocals - it is the radio's safe noise under static.
    total = np.zeros(30 * SR)
    scale = [73.42, 110.0, 146.83, 220.0, 293.66]  # D2 A2 D3 A3 D4 pluck cycle
    pos = 0
    for i in range(22):
        f = scale[i % len(scale)]
        pluck = karplus(f, 2.6) * 0.20
        end = min(len(total), pos + len(pluck))
        total[pos:end] += pluck[: end - pos]
        pos += int(1.35 * SR)
    total += highpass(noise(30), 4) * 0.012  # radio static bed
    save("radio_ghazal.wav", total * 0.8)


def door_creak():
    t = np.arange(int(1.3 * SR)) / SR
    freq = 320 - 190 * (t / t[-1]) + 24 * np.sin(2 * np.pi * 7 * t)
    phase = np.cumsum(freq) / SR * 2 * np.pi
    x = np.sin(phase) * 0.14 + np.sin(phase * 2.01) * 0.05 + lowpass(noise(1.3), 30) * 0.12
    save("door_creak.wav", x * np.linspace(0.25, 1, len(x)))


def latch_rattle():
    x = np.zeros(int(0.7 * SR))
    for start in [0.02, 0.10, 0.19, 0.33, 0.48]:
        s = int(start * SR)
        burst = noise(0.05) * np.linspace(1, 0, int(0.05 * SR)) * 0.65
        x[s : s + len(burst)] += burst
    save("latch_rattle.wav", highpass(x, 3))


def lift_gate():
    t = np.arange(SR) / SR
    clang = np.sin(2 * np.pi * 196 * t) * np.exp(-t * 6) * 0.35 + np.sin(2 * np.pi * 523 * t) * np.exp(-t * 11) * 0.2
    slide = lowpass(noise(1), 18) * 0.22 * np.sin(np.pi * t)
    save("lift_gate.wav", clang + slide)


def lift_travel():
    t = np.arange(8 * SR) / SR
    x = 0.14 * np.sin(2 * np.pi * 55 * t) + lowpass(noise(8), 90) * 0.3
    save("lift_travel.wav", envelope_loop(x, 4.0, 0.2))


def lift_bell():
    t = np.arange(int(1.6 * SR)) / SR
    x = (np.sin(2 * np.pi * 880 * t) + 0.5 * np.sin(2 * np.pi * 1318 * t)) * np.exp(-t * 4.5)
    save("lift_bell.wav", x * 0.4)


def tap_drip():
    x = np.zeros(6 * SR)
    for start in [0.4, 1.7, 3.1, 4.9]:
        s = int(start * SR)
        tt = np.arange(int(0.22 * SR)) / SR
        drip = np.sin(2 * np.pi * (1250 - 500 * tt) * tt) * np.exp(-tt * 22) * 0.5
        x[s : s + len(drip)] += drip
    save("tap_drip.wav", x + lowpass(noise(6), 120) * 0.03)


def main():
    rain(); building(); tape_hiss(); sari_drag()
    radio_static(); radio_instrumental()
    door_creak(); latch_rattle(); lift_gate(); lift_travel(); lift_bell(); tap_drip()
    print("12 files written to", OUT)


if __name__ == "__main__":
    main()

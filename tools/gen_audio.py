#!/usr/bin/env python3
"""Generates every sound the game ships, from nothing but the standard library.

Sound is the one asset class a design document cannot hand over, and the two
usual answers are both bad: a dependency on numpy and scipy for arithmetic this
simple, or downloaded files with licences nobody checked. Synthesis keeps the
sound in version control as the lines of maths that made it, and lets a
change be a change to a number rather than a hunt for a replacement file.

The author chose the set from a listening page on 20 Dec 2026 (D-150): "Neon
Drive" synthwave as the bed and marimba for the effects, with no knock when the
ball strikes a ring. The candidates were drawn with FFT filters; here every
filter is the matching two-pole biquad, whose magnitude response is the same
curve, so nothing but stdlib is needed.

Every file is verified after it is written, not merely produced: the peak is
measured off the samples that went to disk, and loops are checked for the
discontinuity that makes a seam audible.
"""

import math
import os
import struct
import sys
import wave

RATE = 44100
PEAK_CEILING_DB = -1.0

# A beat carries its loudness in transients, so the bed is levelled by RMS and the
# peak ceiling still has the last word (D-148).
MUSIC_RMS_DB = -19.0
MUSIC_BPM = 100
MUSIC_BARS = 16

OUT_DIR = os.path.join(
    os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
    "Assets", "_Project", "Audio",
)

# Minor pentatonic on E, then the octave: the key of the bed (E minor). CONTRACT.md
# G-13 caps the streak at one octave, so this list is the whole ladder a run can climb.
PENTATONIC_MIDI = [64, 67, 69, 71, 74, 76]
LOSE_MIDI = [71, 67, 64, 52]
CLICK_MIDI = 88

# Effects sit 6 dB under their first level, half the amplitude: on a phone they hurt
# the author's ears while the bed was fine (D-153).
PASS_DB = -7.0
LOSE_DB = -7.0
CLICK_DB = -12.0


def envelope(index, count, attack_s, decay_s, release_s=0.030):
    """A click-free shape: every one-shot starts and ends at exactly zero.

    The release is not decoration. An exponential decay approaches zero and
    never arrives, so the file ends on a non-zero sample and the speaker steps
    to silence in one sample — which is precisely the click this is supposed to
    avoid. The verify pass caught it on the first run; eight of ten files ended
    as much as 0.09 above zero. The taper is a raised cosine so the signal
    reaches silence with no step in value or in slope.
    """
    t = index / RATE
    attack_n = max(1, int(attack_s * RATE))

    shape = index / attack_n if index < attack_n else math.exp(-(t - attack_s) / decay_s)

    release_n = max(1, int(release_s * RATE))
    if index >= count - release_n:
        remaining = (count - index) / release_n
        shape *= 0.5 - 0.5 * math.cos(math.pi * remaining)

    return shape



def _lcg(seed):
    state = seed
    while True:
        state = (1103515245 * state + 12345) % (1 << 31)
        yield (state / (1 << 30)) - 1.0



def midi_hz(note):
    return 440.0 * math.pow(2.0, (note - 69) / 12.0)


def biquad(samples, cutoff_hz, q=0.707, high=False):
    """RBJ two-pole low- or high-pass."""
    w = 2.0 * math.pi * min(cutoff_hz, RATE * 0.45) / RATE
    alpha = math.sin(w) / (2.0 * q)
    cos_w = math.cos(w)
    a0 = 1.0 + alpha
    if high:
        b0, b1 = (1.0 + cos_w) / 2.0, -(1.0 + cos_w)
    else:
        b0, b1 = (1.0 - cos_w) / 2.0, 1.0 - cos_w
    b0, b1, b2 = b0 / a0, b1 / a0, b0 / a0
    a1, a2 = -2.0 * cos_w / a0, (1.0 - alpha) / a0
    out = []
    x1 = x2 = y1 = y2 = 0.0
    for x in samples:
        y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, x, y1, y
        out.append(y)
    return out


def lowpass(samples, cutoff_hz, q=0.707):
    return biquad(samples, cutoff_hz, q)


def highpass(samples, cutoff_hz):
    return biquad(samples, cutoff_hz, high=True)


def bandpass(samples, centre_hz, q=2.0):
    return highpass(lowpass(samples, centre_hz * 1.3, q), centre_hz * 0.77)


def lowpass_loop(samples, cutoff_hz):
    """A filter over a whole loop, warmed up on its own tail so the seam stays shut."""
    warm = min(len(samples), 8192)
    return lowpass(samples[-warm:] + samples, cutoff_hz)[warm:]


def shape(count, attack_s, decay_s, release_s=0.01):
    """Attack, exponential decay and a squared fade to exact silence, as one list."""
    attack_n = max(1, int(attack_s * RATE))
    release_n = int(release_s * RATE)
    out = []
    for i in range(count):
        t = i / RATE
        value = min(i / attack_n, 1.0) * math.exp(-max(t - attack_s, 0.0) / decay_s)
        if 0 < release_n < count and i >= count - release_n:
            value *= ((count - i) / release_n) ** 2
        out.append(value)
    return out


def times(a, b):
    return [x * y for x, y in zip(a, b)]


def mix(*parts):
    return [sum(values) for values in zip(*parts)]


def scaled(samples, gain):
    return [s * gain for s in samples]


def white(count, noise):
    return [next(noise) for _ in range(count)]


def saw(freq, count, detune_cents, noise):
    out = [0.0] * count
    for cents in detune_cents:
        f = freq * math.pow(2.0, cents / 1200.0) / RATE
        phase = (next(noise) + 1.0) / 2.0
        for i in range(count):
            out[i] += 2.0 * ((phase + i * f) % 1.0) - 1.0
    return [s / len(detune_cents) for s in out]


def pulse(freq, count, width):
    f = freq / RATE
    return [1.0 if (i * f) % 1.0 < width else -1.0 for i in range(count)]


class Loop:
    """A circular buffer: a note that runs past the end lands at the start, which is
    where it would be heard on the next pass, so the seam carries no step."""

    def __init__(self, bpm, bars):
        self.beat_s = 60.0 / bpm
        self.beat_n = int(round(self.beat_s * RATE))
        self.count = self.beat_n * 4 * bars
        self.buses = {}

    def add(self, bus, samples, beat, gain=1.0):
        buf = self.buses.setdefault(bus, [0.0] * self.count)
        start = int(round(beat * self.beat_n))
        for k, value in enumerate(samples):
            buf[(start + k) % self.count] += value * gain

    def bus(self, name):
        return self.buses.get(name, [0.0] * self.count)

    def roll(self, samples, offset):
        offset %= self.count
        return samples[-offset:] + samples[:-offset] if offset else list(samples)


def echo(loop, samples, delay_s, feedback, taps, tone_hz):
    out = [0.0] * loop.count
    current = samples
    for _ in range(taps):
        current = scaled(lowpass_loop(loop.roll(current, int(delay_s * RATE)), tone_hz), feedback)
        out = mix(out, current)
    return out


def room(loop, samples, amount, tone_hz):
    out = [0.0] * loop.count
    for ms, gain in ((29, .5), (37, .45), (53, .4), (71, .35), (97, .3),
                     (131, .25), (173, .2), (229, .16), (307, .12), (409, .09)):
        out = mix(out, scaled(loop.roll(samples, int(ms * RATE / 1000)), gain))
    return scaled(lowpass_loop(out, tone_hz), amount)


def master(samples, rms_db):
    mean = sum(samples) / len(samples)
    centred = [s - mean for s in samples]
    peak = max(abs(s) for s in centred) or 1.0
    driven = [math.tanh(s / peak * 1.6) for s in centred]
    return normalise_rms(driven, rms_db)


def kick(noise, start_hz=140.0, end_hz=45.0, decay_s=0.3, click=0.5):
    count = int(0.45 * RATE)
    out, phase = [], 0.0
    body = shape(count, 0.001, decay_s)
    tick = shape(count, 0.0005, 0.004)
    hiss = highpass(white(count, noise), 3000.0)
    for i in range(count):
        t = i / RATE
        phase += 2.0 * math.pi * (end_hz + (start_hz - end_hz) * math.exp(-t / 0.03)) / RATE
        out.append(math.sin(phase) * body[i] + click * hiss[i] * tick[i])
    return out


def snare(noise):
    count = int(0.5 * RATE)
    rattle = times(bandpass(white(count, noise), 2500.0, 0.8), shape(count, 0.001, 0.18))
    body = times([math.sin(2.0 * math.pi * 190.0 * i / RATE) for i in range(count)],
                 shape(count, 0.001, 0.05))
    return mix(scaled(rattle, 0.6), scaled(body, 0.5))


def hat(noise):
    count = int(0.06 * RATE)
    return times(highpass(white(count, noise), 7000.0), shape(count, 0.0005, 0.018))


def neon_drive(bpm=MUSIC_BPM, bars=MUSIC_BARS):
    """Synthwave in E minor: kick on one and three, a big gated snare on two and four,
    eighth-note bass, a chord pad chopped into sixteenths, and from bar nine a square
    lead with an echo. 100 BPM makes a beat exactly 26460 samples."""
    noise = _lcg(1000)
    loop = Loop(bpm, bars)
    chords = [[52, 55, 59], [48, 52, 55], [43, 47, 50], [50, 54, 57]]
    lead = [64, 67, 71, 67, 74, 71, 67, 64]

    kick_s, snare_s, hat_s = kick(noise), snare(noise), hat(noise)
    bass_n, pad_n, lead_n = int(0.28 * RATE), int(4 * loop.beat_s * RATE), int(0.2 * RATE)
    bass_env, pad_env, lead_env = shape(bass_n, 0.003, 0.2), shape(pad_n, 0.3, 3.0, 0.2), shape(lead_n, 0.005, 0.12)
    bass_cache, lead_cache = {}, {}

    for bar in range(bars):
        chord = chords[bar % 4]
        root = chord[0] - 12
        if root not in bass_cache:
            bass_cache[root] = times(lowpass(saw(midi_hz(root), bass_n, (-5, 5), noise), 900.0, 1.5), bass_env)
        for b in range(4):
            beat = bar * 4 + b
            if b in (0, 2):
                loop.add("kick", kick_s, beat, 2.0)
            else:
                loop.add("snare", snare_s, beat, 0.8)
            for half in (0.0, 0.5):
                loop.add("hat", hat_s, beat + half, 0.25)
                loop.add("bass", bass_cache[root], beat + half, 0.5)

        pad = [0.0] * pad_n
        for note in chord:
            pad = mix(pad, lowpass(saw(midi_hz(note), pad_n, (-10, 0, 10), noise), 2200.0, 0.9))
        loop.add("pad", times(pad, pad_env), bar * 4, 0.12)

        if bar >= bars // 2:
            for s in range(8):
                note = lead[(s + bar) % 8]
                if note not in lead_cache:
                    lead_cache[note] = times(lowpass(pulse(midi_hz(note), lead_n, 0.4), 2800.0), lead_env)
                loop.add("lead", lead_cache[note], bar * 4 + s * 0.5, 0.14)

    sixteenth = loop.beat_n / 4.0
    duck = [1.0 - 0.45 * math.exp(-(i % loop.beat_n) / RATE / 0.14) for i in range(loop.count)]
    gate = [0.55 + 0.45 * ((i % sixteenth) < sixteenth / 2.0) for i in range(loop.count)]

    lead_bus = loop.bus("lead")
    lead_bus = mix(lead_bus, echo(loop, lead_bus, loop.beat_s * 0.75, 0.4, 4, 3000.0))
    snare_bus = loop.bus("snare")
    snare_bus = mix(snare_bus, room(loop, snare_bus, 0.9, 5000.0))

    bed = mix(loop.bus("bass"), times(loop.bus("pad"), gate), lead_bus)
    out = mix(loop.bus("kick"), scaled(snare_bus, 0.6), scaled(loop.bus("hat"), 0.6), times(bed, duck))
    return master(out, MUSIC_RMS_DB)


def fade_out(samples, release_s=0.015):
    count = int(release_s * RATE)
    out = list(samples)
    for i in range(count):
        out[len(out) - count + i] *= ((count - i) / count) ** 2
    return out


def mallet(freq, seconds=0.6):
    """A marimba bar: the fundamental rings, the fourth and the tenth partial only knock."""
    count = int(seconds * RATE)
    out = []
    for i in range(count):
        t = i / RATE
        value = (math.sin(2.0 * math.pi * freq * t) * math.exp(-t / 0.18)
                 + 0.5 * math.sin(2.0 * math.pi * freq * 4.0 * t) * math.exp(-t / 0.03)
                 + 0.15 * math.sin(2.0 * math.pi * freq * 9.9 * t) * math.exp(-t / 0.01))
        out.append(value * min(i / (0.001 * RATE), 1.0))
    return fade_out(out)


def lose():
    """A falling marimba run down to the low tonic."""
    out = [0.0] * int(1.2 * RATE)
    for k, note in enumerate(LOSE_MIDI):
        bar = mallet(midi_hz(note), 0.7)
        start = int(k * 0.13 * RATE)
        for i, value in enumerate(bar):
            out[start + i] += value
    return fade_out(out)


def click():
    return mallet(midi_hz(CLICK_MIDI), 0.06)


def normalise(samples, ceiling_db=PEAK_CEILING_DB):
    """Scales to the ceiling. Clipping is not a stylistic choice here."""
    peak = max(abs(s) for s in samples) or 1.0
    target = math.pow(10.0, ceiling_db / 20.0)
    gain = target / peak
    return [s * gain for s in samples]


def normalise_rms(samples, target_db, ceiling_db=PEAK_CEILING_DB):
    """Levels by loudness, then still refuses to go over the peak ceiling."""
    rms = math.sqrt(sum(s * s for s in samples) / len(samples)) or 1.0
    gain = math.pow(10.0, target_db / 20.0) / rms

    peak = max(abs(s) for s in samples) * gain
    ceiling = math.pow(10.0, ceiling_db / 20.0)
    if peak > ceiling:
        gain *= ceiling / peak

    return [s * gain for s in samples]



def write_wav(path, samples):
    data = b"".join(struct.pack("<h", int(max(-1.0, min(1.0, s)) * 32767)) for s in samples)
    with wave.open(path, "wb") as handle:
        handle.setnchannels(1)
        handle.setsampwidth(2)
        handle.setframerate(RATE)
        handle.writeframes(data)
    return len(data)


def read_samples(path):
    with wave.open(path, "rb") as handle:
        frames = handle.readframes(handle.getnframes())
    return [v / 32768.0 for (v,) in struct.iter_unpack("<h", frames)]


def verify(path, looping):
    """Reads back what landed on disk and measures it. Writing is not proof."""
    samples = read_samples(path)
    problems = []

    peak = max(abs(s) for s in samples)
    peak_db = 20.0 * math.log10(peak) if peak > 0 else -999.0
    rms = math.sqrt(sum(s * s for s in samples) / len(samples))
    rms_db = 20.0 * math.log10(rms) if rms > 0 else -999.0
    if peak_db > PEAK_CEILING_DB + 0.05:
        problems.append(f"peak {peak_db:.2f} dBFS exceeds {PEAK_CEILING_DB}")

    if looping:
        # The seam is a one-sample jump from the end back to the start. Compared
        # against the largest step inside the file, so the bar scales with the
        # material instead of being a number guessed in advance.
        seam = abs(samples[0] - samples[-1])
        inner = max(abs(samples[i + 1] - samples[i]) for i in range(0, len(samples) - 1, 7))
        if seam > max(inner * 1.5, 0.002):
            problems.append(f"loop seam steps {seam:.5f} against {inner:.5f} inside")
    else:
        if abs(samples[0]) > 0.002 or abs(samples[-1]) > 0.002:
            problems.append(f"one-shot does not start and end at silence "
                            f"({samples[0]:.4f} .. {samples[-1]:.4f})")

    return peak_db, rms_db, problems



def main():
    os.makedirs(OUT_DIR, exist_ok=True)

    jobs = [("ambient", neon_drive(), True),
            ("lose", normalise(lose(), LOSE_DB), False),
            ("click", normalise(click(), CLICK_DB), False)]
    for step, note in enumerate(PENTATONIC_MIDI):
        jobs.append((f"pass-{step}", normalise(mallet(midi_hz(note)), PASS_DB), False))

    total_bytes = 0
    failures = 0

    for name, samples, looping in jobs:
        path = os.path.join(OUT_DIR, name + ".wav")
        total_bytes += write_wav(path, samples)

        peak_db, rms_db, problems = verify(path, looping)
        mark = "ok   " if not problems else "FAIL "
        print(f"  {mark}{name + '.wav':<14} {os.path.getsize(path) / 1024:7.1f} KiB  "
              f"peak {peak_db:6.2f}  rms {rms_db:6.2f} dBFS")
        for problem in problems:
            print(f"        {problem}")
            failures += 1

    budget = 5 * 1024 * 1024
    print(f"\n  total {total_bytes / 1024 / 1024:.2f} MiB of {budget / 1024 / 1024:.0f} MiB budget")
    if total_bytes > budget:
        print("  FAIL over the audio budget")
        failures += 1

    print("audio: clean" if not failures else f"audio: {failures} problem(s)")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())

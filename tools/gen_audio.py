#!/usr/bin/env python3
"""Generates every sound the game ships, from nothing but the standard library.

Sound is the one asset class a design document cannot hand over, and the two
usual answers are both bad: a dependency on numpy and scipy for arithmetic this
simple, or downloaded files with licences nobody checked. Synthesis keeps the
sound in version control as the twelve lines of maths that made it, and lets a
change be a change to a number rather than a hunt for a replacement file.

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

# The drone is levelled by loudness, not by peak. Normalising a continuous bed to the same
# peak as a decaying one-shot makes it far louder than one: measured, the drone sat at -9.4
# dBFS RMS against -11.8 for a pass tone, so at the default music volume it was level with
# the sound it is supposed to sit underneath, all the time.
AMBIENT_RMS_DB = -24.0

# The background became rhythmic techno at the author's request (D-148). A beat carries its
# loudness in transients, so it is levelled higher than the drone was and the peak ceiling
# still has the last word.
TECHNO_RMS_DB = -19.0
TECHNO_BPM = 126
TECHNO_BARS = 16

OUT_DIR = os.path.join(
    os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
    "Assets", "_Project", "Audio",
)

# Minor pentatonic on A, then the octave. CONTRACT.md G-13 caps the streak at
# one octave, so this list is the whole ladder a run can climb. An octave above
# the stabs of the techno bed (A3..E4), which would otherwise swallow it (D-148).
PENTATONIC_HZ = [440.00, 523.25, 587.33, 659.26, 783.99, 880.00]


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


def tone(freq, seconds, attack_s=0.004, decay_s=0.18, partials=(1.0, 2.0, 3.0),
         weights=(1.0, 0.35, 0.12)):
    """A struck note: a few partials under one decaying envelope."""
    count = int(seconds * RATE)
    out = []
    for i in range(count):
        shape = envelope(i, count, attack_s, decay_s)
        value = 0.0
        for partial, weight in zip(partials, weights):
            value += weight * math.sin(2.0 * math.pi * freq * partial * i / RATE)
        out.append(value * shape)
    return out


def ambient_loop(seconds=8.0, root=110.0):
    """A drone that loops without a seam, by construction rather than by fade.

    Every partial is an exact integer number of cycles long, so the last sample
    runs into the first with no step in value or slope. Cross-fading the ends
    would hide a seam; this one has none to hide.
    """
    count = int(seconds * RATE)
    base = 1.0 / seconds

    # Snapped to the loop's own harmonic grid, which is what keeps the seam shut.
    voices = []
    for ratio, weight in ((1.0, 1.0), (1.5, 0.42), (2.0, 0.3), (3.0, 0.14), (4.02, 0.08)):
        cycles = max(1, round(root * ratio / base))
        voices.append((cycles * base, weight))

    out = []
    for i in range(count):
        phase = i / RATE
        value = 0.0
        for freq, weight in voices:
            value += weight * math.sin(2.0 * math.pi * freq * phase)

        # A slow swell, also an exact whole number of cycles over the loop.
        value *= 0.75 + 0.25 * math.sin(2.0 * math.pi * 2.0 * base * phase)
        out.append(value)
    return out


def _lcg(seed):
    state = seed
    while True:
        state = (1103515245 * state + 12345) % (1 << 31)
        yield (state / (1 << 30)) - 1.0


def techno_loop(bpm=TECHNO_BPM, bars=TECHNO_BARS):
    """Hypnotic techno in A minor that loops without a seam.

    126 BPM makes a beat exactly 21000 samples, so the loop is a whole number of
    samples and every event sits on an exact sample. Every voice is rendered as
    separate notes added into a circular buffer: a tail that runs past the end
    lands at the start, which is exactly where it would be heard on the next
    pass, so the seam carries no step. The slow movement (stab filter, hat
    level) is one whole sine cycle over the loop for the same reason.
    """
    beat = int(round(RATE * 60.0 / bpm))
    step = beat // 4
    count = beat * 4 * bars
    out = [0.0] * count
    duck = [1.0] * count
    noise = _lcg(424242)

    def add(start, samples, gain=1.0, ducked=False):
        for k, value in enumerate(samples):
            index = (start + k) % count
            out[index] += value * gain * (duck[index] if ducked else 1.0)

    def kick():
        n = int(0.38 * RATE)
        res, phase = [], 0.0
        for i in range(n):
            t = i / RATE
            freq = 46.0 + 104.0 * math.exp(-t / 0.035)
            phase += 2.0 * math.pi * freq / RATE
            body = math.sin(phase) * math.exp(-t / 0.20)
            click_ = math.exp(-t / 0.0015) * 0.35
            res.append(math.tanh(1.6 * (body + click_)))
        fade = int(0.01 * RATE)
        for i in range(fade):
            res[n - 1 - i] *= i / fade
        return res

    def hat(seconds, decay, seed_noise):
        n = int(seconds * RATE)
        res, prev = [], 0.0
        for i in range(n):
            white = next(seed_noise)
            high = white - prev
            prev = white
            shape = envelope(i, n, 0.0005, decay, release_s=0.004)
            res.append(high * shape)
        return res

    def clap():
        n = int(0.22 * RATE)
        res, prev, low = [], 0.0, 0.0
        for i in range(n):
            t = i / RATE
            white = next(noise)
            low += 0.35 * (white - low)
            band = low - prev
            prev = low
            bursts = sum(math.exp(-(t - d) / 0.006) for d in (0.0, 0.011, 0.022) if t >= d)
            tail = math.exp(-t / 0.06)
            res.append(band * (0.6 * bursts + tail) * envelope(i, n, 0.0005, 10.0, 0.01))
        return res

    def saw_note(freq, seconds, cutoff_hz, decay, detune=0.0, resonance=0.0):
        n = int(seconds * RATE)
        res = []
        p1 = p2 = 0.0
        low1 = low2 = 0.0
        for i in range(n):
            p1 = (p1 + freq / RATE) % 1.0
            p2 = (p2 + freq * (1.0 + detune) / RATE) % 1.0
            raw = (2.0 * p1 - 1.0) + ((2.0 * p2 - 1.0) if detune else 0.0)
            t = i / RATE
            cut = cutoff_hz * (0.35 + 0.65 * math.exp(-t / (decay * 0.6)))
            a = 1.0 - math.exp(-2.0 * math.pi * cut / RATE)
            low1 += a * (raw - low1 + resonance * (low1 - low2))
            low2 += a * (low1 - low2)
            res.append(low2 * envelope(i, n, 0.002, decay, release_s=0.01))
        return res

    bar = beat * 4
    total_steps = count // step

    kick_s = kick()
    for b in range(bars * 4):
        start = b * beat
        add(start, kick_s, 0.95)
        for i in range(int(0.30 * RATE)):
            index = (start + i) % count
            duck[index] = min(duck[index], 0.25 + 0.75 * (1.0 - math.exp(-i / RATE / 0.07)))

    open_hat = hat(0.16, 0.045, noise)
    closed = hat(0.05, 0.012, noise)
    for s in range(total_steps):
        swell = 0.5 + 0.5 * math.sin(2.0 * math.pi * s / total_steps - math.pi / 2.0)
        start = s * step
        if s % 4 == 2:
            add(start, open_hat, 0.30 + 0.12 * swell)
        elif s % 2 == 1:
            add(start, closed, 0.10 + 0.08 * swell)
        else:
            add(start, closed, 0.05)

    clap_s = clap()
    for b in range(bars * 4):
        if b % 2 == 1:
            add(b * beat, clap_s, 0.55)

    a1 = 55.0
    bass_cache = {}
    bass_line = [0, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, -2, 0]
    for s in range(total_steps):
        if s % 4 == 0:
            continue
        semis = bass_line[(s // 4) % len(bass_line)] if s % 4 == 3 else 0
        if semis not in bass_cache:
            freq = a1 * math.pow(2.0, semis / 12.0)
            bass_cache[semis] = saw_note(freq, step / RATE * 0.95, 420.0, 0.06, resonance=0.4)
        add(s * step, bass_cache[semis], 0.55, ducked=True)

    stab_notes = (220.0, 261.63, 329.63)
    stab_pattern = (0, 3, 6, 10, 13)
    for b in range(bars):
        sweep = 0.5 - 0.5 * math.cos(2.0 * math.pi * b / bars)
        cutoff = 500.0 + 2600.0 * sweep
        decay = 0.07 + 0.10 * sweep
        chord = None
        for position in stab_pattern:
            if chord is None:
                voices = [saw_note(f, 0.26, cutoff, decay, detune=0.006, resonance=0.55)
                          for f in stab_notes]
                chord = [sum(v) / 3.0 for v in zip(*voices)]
            add(b * bar + position * step, chord, 0.42, ducked=True)
            echo = int(step * 3)
            add(b * bar + position * step + echo, chord, 0.13, ducked=True)

    arp = (440.0, 523.25, 659.26, 523.25, 783.99, 659.26, 523.25, 587.33)
    arp_cache = {}
    for s in range(total_steps):
        if s % 2 == 0:
            continue
        b = s // 16
        presence = 0.5 - 0.5 * math.cos(2.0 * math.pi * b / bars)
        if presence < 0.25:
            continue
        freq = arp[(s // 2) % len(arp)]
        if freq not in arp_cache:
            arp_cache[freq] = saw_note(freq, 0.12, 1800.0, 0.035, resonance=0.3)
        add(s * step, arp_cache[freq], 0.12 * presence, ducked=True)

    sub = round(a1 * count / RATE) * RATE / count
    for i in range(count):
        out[i] += 0.10 * math.sin(2.0 * math.pi * sub * i / RATE) * duck[i]

    return [math.tanh(0.6 * v) for v in out]


def knock(seconds=0.08):
    """Ball against ring: a short wooden tick, pitched above the kick and bass of the
    techno bed so a strike still reads over the beat (D-148)."""
    count = int(seconds * RATE)
    out = []
    noise = 0.0
    # A cheap deterministic noise source, so the same build makes the same file.
    state = 123456789
    for i in range(count):
        state = (1103515245 * state + 12345) % (1 << 31)
        noise = (state / (1 << 30)) - 1.0

        shape = envelope(i, count, 0.001, 0.014)
        body = math.sin(2.0 * math.pi * 1250.0 * i / RATE) + 0.5 * math.sin(2.0 * math.pi * 1890.0 * i / RATE)
        out.append((0.6 * body + 0.3 * noise) * shape)
    return out


def lose(seconds=0.9):
    """A fall: pitch slides down while the note dies away."""
    count = int(seconds * RATE)
    out = []
    phase = 0.0
    for i in range(count):
        t = i / RATE
        freq = 330.0 * math.pow(0.35, t / seconds)
        phase += 2.0 * math.pi * freq / RATE
        shape = envelope(i, count, 0.006, 0.42)
        out.append((math.sin(phase) + 0.3 * math.sin(2.0 * phase)) * shape)
    return out


def click(seconds=0.045):
    """A tap for the interface: short enough to feel like the button, not a note."""
    return tone(880.0, seconds, attack_s=0.0015, decay_s=0.012,
                partials=(1.0, 2.5), weights=(1.0, 0.25))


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

    jobs = [("ambient", normalise_rms(techno_loop(), TECHNO_RMS_DB), True),
            ("knock", knock(), False),
            ("lose", lose(), False), ("click", click(), False)]

    for step, freq in enumerate(PENTATONIC_HZ):
        jobs.append((f"pass-{step}", tone(freq, 0.40, decay_s=0.14,
                                          partials=(1.0, 2.0, 3.0, 4.0),
                                          weights=(1.0, 0.45, 0.2, 0.08)), False))

    total_bytes = 0
    failures = 0

    for name, samples, looping in jobs:
        path = os.path.join(OUT_DIR, name + ".wav")
        # The drone arrives already levelled; everything else is brought up to the ceiling.
        total_bytes += write_wav(path, samples if name == "ambient" else normalise(samples))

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

#!/usr/bin/env python3
"""Vibecraft Original Cinematic Soundtrack Synthesizer (CC BY-SA 4.0).

Pure NumPy deterministic orchestral-hybrid DSP synthesizer producing 44.1 kHz
16-bit stereo loopable WAV music and atmospheric ambient soundscapes.
Zero third-party audio samples or soundfonts; 100% original procedural synthesis.

Run standalone to regenerate music tracks and update data/assets/manifest.json:
    python3 tools/music_synth.py --data data
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import wave
from pathlib import Path

import numpy as np

RATE = 44100
CHANNELS = 2
BITS = 16


# ---------------------------------------------------------------------------
# Music theory & pitch helpers
# ---------------------------------------------------------------------------

NOTE_OFFSETS = {
    "C": 0, "C#": 1, "Db": 1, "D": 2, "D#": 3, "Eb": 3,
    "E": 4, "F": 5, "F#": 6, "Gb": 6, "G": 7, "G#": 8,
    "Ab": 8, "A": 9, "A#": 10, "Bb": 10, "B": 11,
}


def note_to_midi(name: str) -> int:
    name = name.strip()
    if len(name) >= 2 and name[1] in ("#", "b"):
        pitch, octave = name[:2], int(name[2:])
    else:
        pitch, octave = name[:1], int(name[1:])
    return (octave + 1) * 12 + NOTE_OFFSETS[pitch]


def midi_to_hz(midi: float) -> float:
    return 440.0 * (2.0 ** ((midi - 69.0) / 12.0))


def n2hz(name: str | float) -> float:
    if isinstance(name, (int, float)):
        return midi_to_hz(float(name))
    return midi_to_hz(note_to_midi(name))


# ---------------------------------------------------------------------------
# Core DSP utilities (fast Chebyshev additive, FFT EQ, circular hall reverb)
# ---------------------------------------------------------------------------

def stereo_pan_gains(pan: float) -> tuple[float, float]:
    """Constant-power stereo panning (-1.0 left .. +1.0 right)."""
    p = max(-1.0, min(1.0, pan))
    angle = (p + 1.0) * (math.pi * 0.25)
    return math.cos(angle), math.sin(angle)


def mix_circular(
    buf_l: np.ndarray,
    buf_r: np.ndarray,
    start_sample: int,
    sig_l: np.ndarray,
    sig_r: np.ndarray | None = None,
    gain: float = 1.0,
    pan: float = 0.0,
) -> None:
    """Add a mono or stereo event into a stereo loop buffer with seamless wrap-around."""
    n_total = buf_l.shape[0]
    n_ev = sig_l.shape[0]
    if n_ev == 0 or gain == 0.0:
        return
    if sig_r is None:
        gl, gr = stereo_pan_gains(pan)
        ev_l = sig_l * np.float32(gain * gl)
        ev_r = sig_l * np.float32(gain * gr)
    else:
        g = np.float32(gain)
        ev_l = sig_l * g
        ev_r = sig_r * g

    pos = start_sample % n_total
    rem = n_ev
    src_off = 0
    while rem > 0:
        chunk = min(rem, n_total - pos)
        buf_l[pos : pos + chunk] += ev_l[src_off : src_off + chunk]
        buf_r[pos : pos + chunk] += ev_r[src_off : src_off + chunk]
        src_off += chunk
        rem -= chunk
        pos = (pos + chunk) % n_total


def fft_filter_1d(sig: np.ndarray, response_fn) -> np.ndarray:
    """Zero-phase spectral shaping using real FFT."""
    n = sig.shape[0]
    freqs = np.fft.rfftfreq(n, d=1.0 / RATE)
    spec = np.fft.rfft(sig)
    resp = response_fn(freqs)
    return np.fft.irfft(spec * resp, n=n).astype(np.float32)


def lp_response(freqs: np.ndarray, cutoff: float, order: float = 2.0) -> np.ndarray:
    return 1.0 / np.sqrt(1.0 + (freqs / max(20.0, cutoff)) ** (2.0 * order))


def hp_response(freqs: np.ndarray, cutoff: float, order: float = 2.0) -> np.ndarray:
    f = np.maximum(freqs, 1e-6)
    resp = 1.0 / np.sqrt(1.0 + (max(10.0, cutoff) / f) ** (2.0 * order))
    resp[0] = 0.0
    return resp


def bp_response(freqs: np.ndarray, center: float, q: float = 2.0) -> np.ndarray:
    bw = max(10.0, center / max(0.3, q))
    return 1.0 / np.sqrt(1.0 + ((freqs - center) / (0.5 * bw)) ** 2)


def peak_eq_response(freqs: np.ndarray, center: float, q: float, gain_db: float) -> np.ndarray:
    """Smooth parametric bell EQ filter in linear magnitude."""
    lin_delta = (10.0 ** (gain_db / 20.0)) - 1.0
    return 1.0 + lin_delta * bp_response(freqs, center, q)


def chebyshev_harmonics(
    base_phase: np.ndarray,
    amps_a: np.ndarray,
    phase_step: float = 0.71,
    phase_bias: float = 0.0,
    amps_b: np.ndarray | None = None,
) -> tuple[np.ndarray, np.ndarray | None]:
    """Ultra-fast exact harmonic sum via Chebyshev trig recurrence (~10x faster than looped np.sin).

    Computes sum_{k=1..nh} amps[k-1] * sin(k * base_phase + (k-1)*phase_step + phase_bias).
    Only calls np.sin and np.cos ONCE per voice instead of nh times!
    """
    n = base_phase.shape[0]
    nh = amps_a.shape[0]
    c1 = np.cos(base_phase).astype(np.float32, copy=False)
    s1 = np.sin(base_phase).astype(np.float32, copy=False)
    two_c1 = np.float32(2.0) * c1

    out_a = np.zeros(n, dtype=np.float32)
    out_b = np.zeros(n, dtype=np.float32) if amps_b is not None else None

    c_prev2 = np.ones(n, dtype=np.float32)
    s_prev2 = np.zeros(n, dtype=np.float32)
    c_prev1 = c1
    s_prev1 = s1

    for idx in range(nh):
        if idx == 0:
            ck, sk = c_prev1, s_prev1
        else:
            ck = two_c1 * c_prev1 - c_prev2
            sk = two_c1 * s_prev1 - s_prev2
            c_prev2, c_prev1 = c_prev1, ck
            s_prev2, s_prev1 = s_prev1, sk

        ph = idx * phase_step + phase_bias
        cp = np.float32(math.cos(ph))
        sp = np.float32(math.sin(ph))
        w = sk * cp + ck * sp
        aa = np.float32(amps_a[idx])
        if aa != 0.0:
            out_a += aa * w
        if out_b is not None:
            ab = np.float32(amps_b[idx])
            if ab != 0.0:
                out_b += ab * w

    return out_a, out_b


def make_adsr(
    n: int,
    attack_s: float,
    decay_s: float,
    sustain: float,
    release_s: float,
    hold_samples: int,
) -> np.ndarray:
    """Smooth musical ADSR envelope with raised-cosine attack and exponential decay/release."""
    env = np.zeros(n, dtype=np.float32)
    a_n = max(1, min(int(attack_s * RATE), hold_samples))
    d_n = max(1, int(decay_s * RATE))
    r_n = max(1, min(int(release_s * RATE), n - hold_samples))

    t_a = np.linspace(0.0, 1.0, a_n, endpoint=False, dtype=np.float32)
    env[:a_n] = 0.5 - 0.5 * np.cos(np.float32(math.pi) * t_a)

    if hold_samples > a_n:
        rem_hold = hold_samples - a_n
        t_d = np.arange(rem_hold, dtype=np.float32) / np.float32(d_n)
        env[a_n:hold_samples] = np.float32(sustain) + np.float32(1.0 - sustain) * np.exp(-np.float32(3.0) * t_d)

    if hold_samples < n:
        start_val = float(env[hold_samples - 1]) if hold_samples > 0 else 1.0
        rel_len = min(r_n, n - hold_samples)
        t_r = np.linspace(0.0, 1.0, rel_len, endpoint=False, dtype=np.float32)
        env[hold_samples : hold_samples + rel_len] = np.float32(start_val) * np.exp(-np.float32(5.5) * t_r) * (1.0 - t_r)
    return env


def build_concert_hall_ir(
    decay_s: float = 2.6,
    pre_delay_ms: float = 24.0,
    brightness: float = 1.0,
    seed: int = 104729,
) -> tuple[np.ndarray, np.ndarray]:
    """Synthesize a lush, frequency-dependent stereo symphony-hall impulse response."""
    rng = np.random.default_rng(seed)
    ir_len = int((decay_s + 0.40) * RATE)
    t = np.arange(ir_len, dtype=np.float32) / RATE

    noise_l = rng.standard_normal(ir_len).astype(np.float32)
    noise_r = rng.standard_normal(ir_len).astype(np.float32)

    low_env = np.exp(-t * (6.8 / decay_s))
    mid_env = np.exp(-t * (8.2 / decay_s))
    hi_env = np.exp(-t * (14.5 / (decay_s * max(0.5, brightness))))

    freqs = np.fft.rfftfreq(ir_len, d=1.0 / RATE)
    mask_low = hp_response(freqs, 130.0, 2) * lp_response(freqs, 560.0, 2)
    mask_mid = hp_response(freqs, 500.0, 2) * lp_response(freqs, 2600.0, 2)
    mask_hi = hp_response(freqs, 2300.0, 2) * lp_response(freqs, 8500.0 * brightness, 2)
    onset = np.clip((t - pre_delay_ms * 0.001) / 0.045, 0.0, 1.0)
    onset = (onset * onset * (3.0 - 2.0 * onset)).astype(np.float32)

    def band_split(noise: np.ndarray) -> np.ndarray:
        spec = np.fft.rfft(noise)
        b_low = np.fft.irfft(spec * mask_low, n=ir_len)
        b_mid = np.fft.irfft(spec * mask_mid, n=ir_len)
        b_hi = np.fft.irfft(spec * mask_hi, n=ir_len)
        tail = (b_low * low_env * 0.85 + b_mid * mid_env * 0.88 + b_hi * hi_env * 0.40).astype(np.float32)
        return tail * onset

    ir_l = band_split(noise_l)
    ir_r = band_split(noise_r)

    # Discrete hall early reflections (wood/stone symphony hall)
    early_taps = [
        (11.3, 0.42, -0.55), (16.7, -0.36, 0.62), (21.4, 0.31, -0.30),
        (27.8, 0.28, 0.48), (33.1, -0.26, -0.70), (39.5, 0.24, 0.25),
        (46.2, -0.21, 0.72), (53.8, 0.19, -0.45), (61.9, 0.16, 0.55),
        (71.4, -0.14, -0.60), (82.0, 0.12, 0.35), (94.3, -0.10, -0.25),
    ]
    for ms, amp, pan in early_taps:
        idx = int(ms * 0.001 * RATE)
        if idx < ir_len:
            gl, gr = stereo_pan_gains(pan)
            ir_l[idx] += amp * gl * 0.34
            ir_r[idx] += amp * gr * 0.34

    rms = math.sqrt(float(np.mean(ir_l * ir_l + ir_r * ir_r)) * ir_len / RATE)
    norm = 1.0 / max(1e-6, rms) * 0.52
    return (ir_l * norm).astype(np.float32), (ir_r * norm).astype(np.float32)


def circular_convolve_stereo(
    sig_l: np.ndarray,
    sig_r: np.ndarray,
    ir_l: np.ndarray,
    ir_r: np.ndarray,
) -> tuple[np.ndarray, np.ndarray]:
    """Seamless circular stereo FFT convolution (reverb tails wrap with zero seam!)."""
    n = sig_l.shape[0]
    m = ir_l.shape[0]
    if m > n:
        folded_l = np.zeros(n, dtype=np.float32)
        folded_r = np.zeros(n, dtype=np.float32)
        for off in range(0, m, n):
            chunk = min(n, m - off)
            folded_l[:chunk] += ir_l[off : off + chunk]
            folded_r[:chunk] += ir_r[off : off + chunk]
        ir_pad_l, ir_pad_r = folded_l, folded_r
    else:
        ir_pad_l = np.zeros(n, dtype=np.float32)
        ir_pad_r = np.zeros(n, dtype=np.float32)
        ir_pad_l[:m] = ir_l
        ir_pad_r[:m] = ir_r

    fl = np.fft.rfft(sig_l)
    fr = np.fft.rfft(sig_r)
    hl = np.fft.rfft(ir_pad_l)
    hr = np.fft.rfft(ir_pad_r)
    wet_l = np.fft.irfft(fl * hl * 0.82 + fr * hr * 0.18, n=n).astype(np.float32)
    wet_r = np.fft.irfft(fr * hr * 0.82 + fl * hl * 0.18, n=n).astype(np.float32)
    return wet_l, wet_r


def _formant_gain(freqs: np.ndarray, formants: list[tuple[float, float, float]]) -> np.ndarray:
    """Evaluate sum of resonant acoustic formant peaks at given frequencies."""
    resp = np.zeros_like(freqs, dtype=np.float64)
    for center, bw, amp in formants:
        resp += amp / np.sqrt(1.0 + ((freqs - center) / max(20.0, bw)) ** 2)
    return resp


# ---------------------------------------------------------------------------
# Acoustic & Cinematic Instrument Synthesizers
# ---------------------------------------------------------------------------

def synth_string_note(
    hz: float,
    dur_s: float,
    vel: float = 0.8,
    section: str = "violins",
    articulation: str = "legato",
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Rich multi-player orchestral string section with razor-sharp spiccato & lush legato."""
    rng = np.random.default_rng(seed)

    if articulation == "spiccato":
        attack_s = 0.0085
        decay_s = 0.09
        sustain = 0.28
        release_s = 0.13
        vib_depth = 0.0012
        n_voices = 5
        detune_cents = 6.5
    elif articulation == "marcato":
        attack_s = 0.018
        decay_s = 0.18
        sustain = 0.72
        release_s = 0.20
        vib_depth = 0.0045
        n_voices = 6
        detune_cents = 8.5
    else:  # legato / lush pad
        attack_s = min(0.26, dur_s * 0.32)
        decay_s = 0.25
        sustain = 0.82
        release_s = min(0.45, max(0.24, dur_s * 0.25))
        vib_depth = 0.0068 if section in ("violins", "violas") else 0.0045
        n_voices = 6
        detune_cents = 10.0

    hold_n = max(1, int(dur_s * RATE))
    total_n = hold_n + int(release_s * RATE)
    t = np.arange(total_n, dtype=np.float64) / RATE

    if section == "bass":
        formants = [(82.0, 50.0, 1.35), (175.0, 75.0, 0.90), (410.0, 130.0, 0.42)]
        max_h = 14
        width = 0.28
        center_pan = 0.30
        rolloff = 1.24
    elif section == "cellos":
        formants = [(130.0, 60.0, 1.15), (270.0, 90.0, 1.08), (580.0, 160.0, 0.72), (1450.0, 340.0, 0.48)]
        max_h = 18
        width = 0.40
        center_pan = 0.22
        rolloff = 1.04 if articulation == "spiccato" else 1.12
    elif section == "violas":
        formants = [(220.0, 80.0, 0.95), (450.0, 130.0, 1.05), (1250.0, 280.0, 0.78), (2600.0, 520.0, 0.44)]
        max_h = 18
        width = 0.46
        center_pan = -0.15
        rolloff = 1.00 if articulation == "spiccato" else 1.08
    else:  # violins
        formants = [(290.0, 95.0, 0.85), (540.0, 140.0, 1.05), (1450.0, 320.0, 0.80), (2900.0, 560.0, 0.58), (4600.0, 800.0, 0.26)]
        max_h = 18
        width = 0.54
        center_pan = -0.26
        rolloff = 1.02

    nyq_limit = int(0.42 * RATE / max(25.0, hz))
    nh = max(2, min(max_h, nyq_limit))
    ks = np.arange(1, nh + 1, dtype=np.float64)
    harm_freqs = ks * hz
    bright_cut = (3600.0 + 4200.0 * vel) if articulation == "spiccato" else (2400.0 + 3600.0 * vel)
    bright_tilt = np.exp(-harm_freqs / bright_cut)
    body = 0.28 + 0.72 * _formant_gain(harm_freqs, formants)
    amps = (1.0 / (ks ** rolloff)) * body * bright_tilt
    amps /= np.sqrt(np.sum(amps * amps) + 1e-12)
    amps_f32 = amps.astype(np.float32)

    out_l = np.zeros(total_n, dtype=np.float32)
    out_r = np.zeros(total_n, dtype=np.float32)

    vib_ramp = np.clip((t - 0.16) / 0.28, 0.0, 1.0)
    vib_ramp = vib_ramp * vib_ramp

    for v in range(n_voices):
        cents = rng.normal(0.0, detune_cents * 0.55)
        f_v = hz * (2.0 ** (cents / 1200.0))
        vib_rate = rng.uniform(5.0, 5.9)
        vib_phase = rng.uniform(0.0, 2.0 * math.pi)
        vib_mod = (vib_depth / (2.0 * math.pi * vib_rate)) * vib_ramp * np.sin(2.0 * math.pi * vib_rate * t + vib_phase)
        base_phase = (2.0 * math.pi * f_v * (t + vib_mod) + rng.uniform(0.0, 2.0 * math.pi)) % (2.0 * math.pi)

        voice, _ = chebyshev_harmonics(base_phase, amps_f32, phase_step=1.17, phase_bias=v * 0.73)
        pan = center_pan + ((v / max(1, n_voices - 1)) - 0.5) * width
        gl, gr = stereo_pan_gains(pan)
        out_l += voice * np.float32(gl)
        out_r += voice * np.float32(gr)

    scale = np.float32(vel / math.sqrt(n_voices))
    out_l *= scale
    out_r *= scale

    # Tactile rosin bow-hair bite (much sharper & punchier on spiccato/marcato!)
    bow_noise = rng.standard_normal(total_n).astype(np.float32)
    bow_noise = fft_filter_1d(bow_noise, lambda f: hp_response(f, 1200.0, 2) * lp_response(f, 5800.0, 2))
    if articulation == "spiccato":
        bow_env = (np.exp(-t * 48.0) * 1.15 + np.exp(-t * 14.0) * 0.35).astype(np.float32)
        bow_amt = 0.15 * vel
    elif articulation == "marcato":
        bow_env = (np.exp(-t * 28.0) * 0.85 + 0.25).astype(np.float32)
        bow_amt = 0.08 * vel
    else:
        bow_env = (np.exp(-t * 6.0) * 0.55 + 0.30).astype(np.float32)
        bow_amt = 0.025 * vel

    gl_c, gr_c = stereo_pan_gains(center_pan)
    out_l += bow_noise * bow_env * np.float32(bow_amt * gl_c)
    out_r += bow_noise * bow_env * np.float32(bow_amt * gr_c)

    env = make_adsr(total_n, attack_s, decay_s, sustain, release_s, hold_n)
    if articulation == "legato" and dur_s >= 0.7:
        swell = (0.78 + 0.22 * np.sin(math.pi * np.clip(t / dur_s, 0.0, 1.0))).astype(np.float32)
        env = env * swell
    elif articulation == "spiccato":
        # Extra crisp transient punch for driving cinematic ostinatos!
        punch = (1.0 + 0.55 * np.exp(-t / 0.022)).astype(np.float32)
        env = env * punch

    return (out_l * env).astype(np.float32), (out_r * env).astype(np.float32)


def synth_brass_note(
    hz: float,
    dur_s: float,
    vel: float = 0.85,
    kind: str = "horn",
    articulation: str = "heroic",
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Blazing cinematic brass section (French horns, heralding trumpets, low brass stabs, BRAAAM)."""
    rng = np.random.default_rng(seed)
    staccato = articulation == "staccato"

    if kind == "braaam":
        attack_s = 0.065
        release_s = min(1.0, max(0.55, dur_s * 0.38))
        n_voices = 6
        detune_cents = 15.0
        center_pan = 0.0
        width = 0.64
        bell_formants = [(105.0, 60.0, 1.45), (245.0, 100.0, 1.35), (620.0, 210.0, 1.25), (1450.0, 420.0, 0.85)]
        max_h = 24
    elif kind == "low_brass":
        attack_s = 0.022 if staccato else 0.048
        release_s = 0.16 if staccato else 0.32
        n_voices = 4
        detune_cents = 9.0
        center_pan = 0.14
        width = 0.36
        bell_formants = [(185.0, 75.0, 1.2), (460.0, 150.0, 1.30), (1050.0, 280.0, 0.92), (2100.0, 480.0, 0.40)]
        max_h = 20
    elif kind == "trumpet":
        attack_s = 0.016 if staccato else 0.024
        release_s = 0.16 if staccato else 0.24
        n_voices = 3
        detune_cents = 6.0
        center_pan = -0.10
        width = 0.28
        bell_formants = [(620.0, 180.0, 0.95), (1380.0, 340.0, 1.45), (2650.0, 580.0, 1.20), (4100.0, 820.0, 0.55)]
        max_h = 20
    else:  # French horn ensemble (warm golden heroic snarl!)
        attack_s = 0.020 if staccato else 0.042
        release_s = 0.18 if staccato else 0.34
        n_voices = 4
        detune_cents = 8.0
        center_pan = -0.04
        width = 0.40
        bell_formants = [(310.0, 105.0, 1.15), (720.0, 195.0, 1.50), (1420.0, 340.0, 1.05), (2450.0, 520.0, 0.48)]
        max_h = 18

    # Subtle phrasing gap at end of long notes so repeated notes breathe like real players!
    eff_dur = dur_s * (0.68 if staccato else (0.93 if dur_s >= 0.45 else 0.88))
    hold_n = max(1, int(eff_dur * RATE))
    total_n = hold_n + int(release_s * RATE)
    t = np.arange(total_n, dtype=np.float64) / RATE

    nyq_limit = int(0.42 * RATE / max(25.0, hz))
    nh = max(3, min(max_h, nyq_limit))
    ks = np.arange(1, nh + 1, dtype=np.float64)
    harm_freqs = ks * hz

    body = 0.22 + 0.78 * _formant_gain(harm_freqs, bell_formants)
    mellow_amps = (1.0 / (ks ** 1.48)) * body * np.exp(-harm_freqs / 1500.0)
    bright_amps = (1.0 / (ks ** 0.72)) * body * np.exp(-harm_freqs / (4200.0 if kind != "trumpet" else 6800.0))
    mellow_amps /= np.sqrt(np.sum(mellow_amps ** 2) + 1e-12)
    bright_amps /= np.sqrt(np.sum(bright_amps ** 2) + 1e-12)
    mellow_f32 = mellow_amps.astype(np.float32)
    bright_f32 = bright_amps.astype(np.float32)

    # Brassiness flare: snappy blare burst on attack + sustained heroic core!
    bloom_t = 0.055 if staccato else (0.11 if kind != "braaam" else 0.22)
    bloom = np.clip((t - 0.008) / bloom_t, 0.0, 1.0)
    bloom = (bloom * bloom * (3.0 - 2.0 * bloom)) * (0.55 + 0.45 * vel)
    # Sharp lip-tongue brass flare right at onset (gives unmistakable real brass bite!)
    flare = np.exp(-((t - 0.032) / 0.045) ** 2) * (0.38 if kind != "braaam" else 0.25) * vel
    bloom = np.clip(bloom + flare, 0.0, 1.0).astype(np.float32)
    if dur_s > 0.75 and not staccato:
        bloom = bloom * (0.80 + 0.20 * np.exp(-np.maximum(0.0, t - bloom_t) * 0.85)).astype(np.float32)

    out_l = np.zeros(total_n, dtype=np.float32)
    out_r = np.zeros(total_n, dtype=np.float32)

    scoop_cents = -28.0 if kind != "braaam" else -42.0
    scoop_tau = 0.024 if kind != "braaam" else 0.068
    ratio_offset = (2.0 ** (scoop_cents / 1200.0) - 1.0)
    scoop_phase_dt = ratio_offset * scoop_tau * (1.0 - np.exp(-t / scoop_tau))

    vib_ramp = np.clip((t - 0.30) / 0.35, 0.0, 1.0)
    vib_depth = 0.0020 if kind == "braaam" else (0.0040 if kind == "trumpet" else 0.0032)

    for v in range(n_voices):
        cents = rng.normal(0.0, detune_cents * 0.5)
        f_v = hz * (2.0 ** (cents / 1200.0))
        vib_rate = rng.uniform(4.8, 5.5)
        vib_ph = rng.uniform(0.0, 2.0 * math.pi)
        vib_dt = (vib_depth / (2.0 * math.pi * vib_rate)) * vib_ramp * np.sin(2.0 * math.pi * vib_rate * t + vib_ph)

        stagger = rng.uniform(0.0, 0.011)
        t_eff = np.maximum(0.0, t - stagger)
        base_phase = (2.0 * math.pi * f_v * (t_eff + scoop_phase_dt + vib_dt) + rng.uniform(0.0, 2.0 * math.pi)) % (2.0 * math.pi)

        v_mellow, v_bright = chebyshev_harmonics(base_phase, mellow_f32, phase_step=0.42, phase_bias=v * 0.31, amps_b=bright_f32)
        voice = (np.float32(1.0) - bloom) * v_mellow + bloom * v_bright
        # Warm brass bell-tube non-linearity (gives authentic brass snarl on fortissimo!)
        drive = np.float32(1.25) + np.float32(1.55 if kind == "braaam" else 0.95) * bloom
        voice = (np.tanh(voice * drive) / np.tanh(drive)).astype(np.float32)

        if kind == "braaam":
            sub_ph = (0.5 * 2.0 * math.pi * f_v * (t_eff + scoop_phase_dt)) % (2.0 * math.pi)
            voice = voice * np.float32(0.76) + np.sin(sub_ph).astype(np.float32) * np.float32(0.42)

        pan = center_pan + ((v / max(1, n_voices - 1)) - 0.5) * width
        gl, gr = stereo_pan_gains(pan)
        out_l += voice * np.float32(gl)
        out_r += voice * np.float32(gr)

    scale = np.float32(vel / math.sqrt(n_voices))
    out_l *= scale
    out_r *= scale

    # Snappy brass tongue/lip-buzz attack chiff
    chiff = rng.standard_normal(total_n).astype(np.float32)
    chiff = fft_filter_1d(chiff, lambda f: bp_response(f, min(2800.0, max(650.0, hz * 3.8)), q=1.6))
    chiff_env = (np.exp(-t / 0.020) * (0.11 if staccato else 0.085) * vel).astype(np.float32)
    gl_c, gr_c = stereo_pan_gains(center_pan)
    out_l += chiff * chiff_env * np.float32(gl_c)
    out_r += chiff * chiff_env * np.float32(gr_c)

    sustain_lvl = 0.62 if staccato else 0.84
    env = make_adsr(total_n, attack_s, 0.16, sustain_lvl, release_s, hold_n)
    # Heroic attack push
    push = (1.0 + 0.28 * np.exp(-t / 0.065)).astype(np.float32)
    env = env * push
    return (out_l * env).astype(np.float32), (out_r * env).astype(np.float32)


VOWEL_FORMANTS = {
    "ah": [(700.0, 82.0, 1.45), (1140.0, 100.0, 1.25), (2750.0, 175.0, 0.72), (3400.0, 240.0, 0.30)],
    "oh": [(460.0, 72.0, 1.50), (830.0, 92.0, 1.15), (2600.0, 165.0, 0.48), (3250.0, 210.0, 0.18)],
    "oo": [(310.0, 62.0, 1.55), (710.0, 82.0, 0.85), (2450.0, 160.0, 0.32)],
    "eh": [(540.0, 78.0, 1.35), (1850.0, 130.0, 1.18), (2680.0, 175.0, 0.62)],
}


def synth_choir_note(
    hz: float,
    dur_s: float,
    vel: float = 0.78,
    vowel: str = "ah",
    morph_from: str | None = None,
    articulation: str = "legato",
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Cathedral choir ensemble (soaring legato OR explosive Skyrim/O-Fortuna war chant!)."""
    rng = np.random.default_rng(seed)
    chant = articulation == "chant"
    if chant:
        attack_s = 0.032
        release_s = min(0.32, max(0.18, dur_s * 0.45))
        n_singers = 7
    else:
        attack_s = min(0.36, max(0.14, dur_s * 0.28))
        release_s = min(0.65, max(0.32, dur_s * 0.28))
        n_singers = 7

    hold_n = max(1, int(dur_s * (0.86 if chant else 0.96) * RATE))
    total_n = hold_n + int(release_s * RATE)
    t = np.arange(total_n, dtype=np.float64) / RATE

    nyq_limit = int(0.40 * RATE / max(50.0, hz))
    nh = max(4, min(26, nyq_limit))
    ks = np.arange(1, nh + 1, dtype=np.float64)
    harm_freqs = ks * hz

    f_target = VOWEL_FORMANTS.get(vowel, VOWEL_FORMANTS["ah"])
    f_start = VOWEL_FORMANTS.get(morph_from, f_target) if morph_from else f_target

    # Pure high-contrast vocal formants (less flat mud -> unmistakable angelic/war voices!)
    glottal = 1.0 / (ks ** (0.92 if chant else 1.08))
    amps_a = glottal * (0.015 + _formant_gain(harm_freqs, f_start))
    amps_b = glottal * (0.015 + _formant_gain(harm_freqs, f_target))
    amps_a /= np.sqrt(np.sum(amps_a ** 2) + 1e-12)
    amps_b /= np.sqrt(np.sum(amps_b ** 2) + 1e-12)
    amps_a_f32 = amps_a.astype(np.float32)
    amps_b_f32 = amps_b.astype(np.float32)

    morph = np.clip(t / max(0.28, dur_s * 0.50), 0.0, 1.0)
    morph = (morph * morph * (3.0 - 2.0 * morph)).astype(np.float32)

    out_l = np.zeros(total_n, dtype=np.float32)
    out_r = np.zeros(total_n, dtype=np.float32)

    vib_ramp = np.clip((t - (0.08 if chant else 0.18)) / 0.30, 0.0, 1.0)
    vib_ramp = vib_ramp * vib_ramp

    for s_idx in range(n_singers):
        cents = rng.normal(0.0, 8.5 if chant else 7.0)
        f_s = hz * (2.0 ** (cents / 1200.0))
        vib_rate = rng.uniform(4.9, 6.1)
        vib_depth = rng.uniform(0.0048, 0.0080)
        vib_ph = rng.uniform(0.0, 2.0 * math.pi)
        vib_dt = (vib_depth / (2.0 * math.pi * vib_rate)) * vib_ramp * np.sin(2.0 * math.pi * vib_rate * t + vib_ph)
        base_phase = (2.0 * math.pi * f_s * (t + vib_dt) + rng.uniform(0.0, 2.0 * math.pi)) % (2.0 * math.pi)

        if morph_from:
            va, vb = chebyshev_harmonics(base_phase, amps_a_f32, phase_step=0.91, phase_bias=s_idx * 0.53, amps_b=amps_b_f32)
            singer = (np.float32(1.0) - morph) * va + morph * vb
        else:
            singer, _ = chebyshev_harmonics(base_phase, amps_b_f32, phase_step=0.91, phase_bias=s_idx * 0.53)

        pan = ((s_idx / (n_singers - 1)) - 0.5) * 1.18
        gl, gr = stereo_pan_gains(pan)
        out_l += singer * np.float32(gl)
        out_r += singer * np.float32(gr)

    scale = np.float32(vel / math.sqrt(n_singers))
    out_l *= scale
    out_r *= scale

    # Vocal breath / explosive consonant onset ("H/D/R" burst for battle chants!)
    breath_l = rng.standard_normal(total_n).astype(np.float32)
    breath_r = rng.standard_normal(total_n).astype(np.float32)
    breath_resp = lambda f: (hp_response(f, 400.0, 2) * lp_response(f, 5000.0, 2) * _formant_gain(f, f_target)).astype(np.float32)
    breath_l = fft_filter_1d(breath_l, breath_resp)
    breath_r = fft_filter_1d(breath_r, breath_resp)
    if chant:
        b_env = (np.exp(-t / 0.045) * 0.22 + 0.04).astype(np.float32)
    else:
        b_env = np.float32(0.048)
    out_l += breath_l * b_env * np.float32(vel)
    out_r += breath_r * b_env * np.float32(vel)

    env = make_adsr(total_n, attack_s, 0.22 if chant else 0.30, 0.68 if chant else 0.86, release_s, hold_n)
    if not chant:
        swell = (0.78 + 0.22 * np.sin(math.pi * np.clip(t / max(0.1, dur_s), 0.0, 1.0))).astype(np.float32)
        env = env * swell
    else:
        accent = (1.0 + 0.45 * np.exp(-t / 0.055)).astype(np.float32)
        env = env * accent
    return (out_l * env).astype(np.float32), (out_r * env).astype(np.float32)


def synth_harp_note(
    hz: float,
    dur_s: float = 2.0,
    vel: float = 0.72,
    pan: float = 0.0,
    style: str = "harp",
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Resonant plucked concert harp / imperial guzheng with stretched partials & pluck comb."""
    rng = np.random.default_rng(seed)
    total_n = max(1, int(max(dur_s, 1.35) * RATE))
    t = np.arange(total_n, dtype=np.float32) / np.float32(RATE)

    pluck_pos = 0.19 if style == "harp" else 0.13
    nyq_limit = int(0.44 * RATE / max(40.0, hz))
    nh = max(4, min(18, nyq_limit))

    inharm = 0.00018 if style == "harp" else 0.00032
    sig = np.zeros(total_n, dtype=np.float32)

    bend_tau = np.float32(0.06)
    bend_dt = (-np.float32(0.012) * bend_tau * (np.float32(1.0) - np.exp(-t / bend_tau))) if style == "guzheng" else np.float32(0.0)
    t_eff = t + bend_dt

    for k in range(1, nh + 1):
        fk = hz * k * math.sqrt(1.0 + inharm * k * k)
        if fk >= 0.45 * RATE:
            break
        comb = abs(math.sin(math.pi * k * pluck_pos)) + 0.15
        amp = np.float32(comb / (k ** (1.26 if style == "harp" else 1.06)))
        tau = np.float32(max(0.05, min(2.6, (1.65 if style == "harp" else 1.35) / (1.0 + 0.38 * (k ** 1.25)) * (440.0 / max(110.0, hz)) ** 0.25)))
        ph = np.float32(rng.uniform(0.0, 2.0 * math.pi))
        sig += amp * np.exp(-t / tau) * np.sin(np.float32(2.0 * math.pi * fk) * t_eff + ph)

    peak = float(np.max(np.abs(sig))) + 1e-9
    sig = sig / np.float32(peak)
    atk = np.minimum(np.float32(1.0), t / np.float32(0.0032 if style == "harp" else 0.0020))
    sig *= atk

    pluck_noise = rng.standard_normal(total_n).astype(np.float32)
    pluck_noise = fft_filter_1d(pluck_noise, lambda f: bp_response(f, min(5000.0, hz * 4.5), q=1.2))
    sig += pluck_noise * np.exp(-t / np.float32(0.012)) * np.float32(0.15 if style == "guzheng" else 0.08)

    fade_n = min(int(0.18 * RATE), total_n // 3)
    sig[-fade_n:] *= np.linspace(1.0, 0.0, fade_n, dtype=np.float32)
    sig *= np.float32(vel)

    gl, gr = stereo_pan_gains(pan)
    return (sig * np.float32(gl)).astype(np.float32), (sig * np.float32(gr)).astype(np.float32)


def synth_piano_note(
    hz: float,
    dur_s: float = 2.5,
    vel: float = 0.72,
    pan: float = 0.0,
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Warm cinematic grand piano (unison stiff strings + felt hammer)."""
    rng = np.random.default_rng(seed)
    hold_n = max(1, int(dur_s * RATE))
    rel_n = int(0.80 * RATE)
    total_n = hold_n + rel_n
    t = np.arange(total_n, dtype=np.float32) / np.float32(RATE)

    nh = max(4, min(14, int(0.42 * RATE / max(28.0, hz))))
    sig = np.zeros(total_n, dtype=np.float32)
    inharm = 0.00022
    for u_ratio in (0.99945, 1.00055):
        for k in range(1, nh + 1):
            fk = hz * u_ratio * k * math.sqrt(1.0 + inharm * k * k)
            if fk >= 0.44 * RATE:
                break
            amp = np.float32((1.0 / (k ** 1.32)) * math.exp(-fk / (2500.0 + 2800.0 * vel)))
            tau = np.float32(max(0.08, min(4.0, (3.3 / (1.0 + 0.34 * (k ** 1.30))) * ((220.0 / max(55.0, hz)) ** 0.3))))
            ph = np.float32(rng.uniform(0.0, 2.0 * math.pi))
            sig += amp * np.exp(-t / tau) * np.sin(np.float32(2.0 * math.pi * fk) * t + ph)

    peak = float(np.max(np.abs(sig))) + 1e-9
    sig = sig / np.float32(peak)

    thump = rng.standard_normal(total_n).astype(np.float32)
    thump = fft_filter_1d(thump, lambda f: lp_response(f, 750.0, 2))
    sig += thump * np.exp(-t / np.float32(0.016)) * np.float32(0.14)

    atk = np.minimum(np.float32(1.0), t / np.float32(0.005))
    rel_env = np.ones(total_n, dtype=np.float32)
    rel_t = np.linspace(0.0, 1.0, rel_n, dtype=np.float32)
    rel_env[hold_n:] = np.exp(-np.float32(4.5) * rel_t) * (np.float32(1.0) - rel_t)
    sig *= atk * rel_env * np.float32(vel)

    gl, gr = stereo_pan_gains(pan)
    return (sig * np.float32(gl)).astype(np.float32), (sig * np.float32(gr)).astype(np.float32)


def synth_flute_note(
    hz: float,
    dur_s: float,
    vel: float = 0.72,
    pan: float = 0.08,
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Expressive solo ancient flute / shakuhachi-inspired wind with breath chiff & singing vibrato."""
    rng = np.random.default_rng(seed)
    attack_s = min(0.13, dur_s * 0.28)
    release_s = 0.26
    hold_n = max(1, int(dur_s * 0.94 * RATE))
    total_n = hold_n + int(release_s * RATE)
    t = np.arange(total_n, dtype=np.float64) / RATE

    scoop_tau = 0.042
    scoop_dt = (2.0 ** (-45.0 / 1200.0) - 1.0) * scoop_tau * (1.0 - np.exp(-t / scoop_tau))
    vib_ramp = np.clip((t - 0.16) / 0.26, 0.0, 1.0) ** 2
    vib_rate = rng.uniform(5.2, 5.7)
    vib_dt = (0.0075 / (2.0 * math.pi * vib_rate)) * vib_ramp * np.sin(2.0 * math.pi * vib_rate * t)
    phase = (2.0 * math.pi * hz * (t + scoop_dt + vib_dt)) % (2.0 * math.pi)

    amps = np.array([0.72, 0.25, 0.12, 0.045, 0.022], dtype=np.float32)
    sig, _ = chebyshev_harmonics(phase, amps, phase_step=0.45)

    air = rng.standard_normal(total_n).astype(np.float32)
    air_chiff = fft_filter_1d(air, lambda f: bp_response(f, min(4200.0, hz * 2.8), q=1.5))
    air_body = fft_filter_1d(air, lambda f: bp_response(f, min(3200.0, hz * 1.4), q=2.5))
    sig += air_chiff * np.exp(-t / 0.060).astype(np.float32) * np.float32(0.22) + air_body * np.float32(0.065)

    env = make_adsr(total_n, attack_s, 0.18, 0.86, release_s, hold_n)
    swell = (0.84 + 0.16 * np.sin(math.pi * np.clip(t / max(0.1, dur_s), 0.0, 1.0))).astype(np.float32)
    sig *= env * swell * np.float32(vel)

    gl, gr = stereo_pan_gains(pan)
    return (sig * np.float32(gl)).astype(np.float32), (sig * np.float32(gr)).astype(np.float32)


def synth_tubular_bell(
    hz: float,
    dur_s: float = 3.8,
    vel: float = 0.72,
    pan: float = 0.2,
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Monumental cathedral tubular bell / bronze chime."""
    rng = np.random.default_rng(seed)
    total_n = int(dur_s * RATE)
    t = np.arange(total_n, dtype=np.float32) / np.float32(RATE)
    modes = [
        (0.50, 0.35, 3.2), (1.00, 1.00, 2.8), (1.183, 0.45, 2.2),
        (1.506, 0.55, 1.9), (2.00, 0.65, 1.5), (2.514, 0.32, 1.1),
        (3.011, 0.25, 0.85), (4.07, 0.16, 0.55),
    ]
    sig = np.zeros(total_n, dtype=np.float32)
    for ratio, amp, tau in modes:
        f = hz * ratio
        if f < 0.45 * RATE:
            sig += np.float32(amp) * np.exp(-t / np.float32(tau)) * (
                np.float32(0.6) * np.sin(np.float32(2.0 * math.pi * f) * t + np.float32(rng.uniform(0, 6.28)))
                + np.float32(0.4) * np.sin(np.float32(2.0 * math.pi * f * 1.0018) * t + np.float32(rng.uniform(0, 6.28)))
            )
    sig /= np.float32(float(np.max(np.abs(sig))) + 1e-9)
    strike = rng.standard_normal(total_n).astype(np.float32)
    strike = fft_filter_1d(strike, lambda f: bp_response(f, min(5500.0, hz * 5.0), q=1.5))
    sig += strike * np.exp(-t / np.float32(0.008)) * np.float32(0.28)
    sig *= np.minimum(np.float32(1.0), t / np.float32(0.0020)) * np.float32(vel)
    fade = min(int(0.35 * RATE), total_n // 3)
    sig[-fade:] *= np.linspace(1.0, 0.0, fade, dtype=np.float32)
    gl, gr = stereo_pan_gains(pan)
    return (sig * np.float32(gl)).astype(np.float32), (sig * np.float32(gr)).astype(np.float32)


# ---------------------------------------------------------------------------
# Cinematic War Percussion Synthesizers (PROPERLY PUNCH-SCALED!)
# ---------------------------------------------------------------------------

def synth_taiko_hit(
    vel: float = 0.9,
    pitch_hz: float = 54.0,
    ensemble: bool = True,
    pan: float = 0.0,
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Earth-shaking cinematic war taiko / epic drum ensemble with crisp hide snap & chest thump."""
    rng = np.random.default_rng(seed)
    dur_s = 1.05
    n = int(dur_s * RATE)
    t = np.arange(n, dtype=np.float32) / np.float32(RATE)
    out_l = np.zeros(n, dtype=np.float32)
    out_r = np.zeros(n, dtype=np.float32)

    if ensemble:
        hits = [
            (0.0, 1.0, pan, 1.0),
            (0.006, 0.68, pan - 0.38, 0.93),
            (0.013, 0.62, pan + 0.38, 1.07),
        ]
    else:
        hits = [(0.0, 1.0, pan, 1.0)]

    for delay_s, w_amp, h_pan, p_mul in hits:
        off = int(delay_s * RATE)
        tn = t[: n - off]
        f0 = pitch_hz * p_mul
        # Aggressive tension pitch drop for huge chest punch
        f_drop = f0 * 1.95
        tau_drop = np.float32(0.036)
        phase = np.float32(2.0 * math.pi) * (np.float32(f0) * tn + np.float32(f_drop) * tau_drop * (np.float32(1.0) - np.exp(-tn / tau_drop)))

        # Sub-boom + chest punch (2x) + circular membrane mode (1.59x)
        body = (
            np.float32(0.90) * np.sin(phase) * np.exp(-tn / np.float32(0.30))
            + np.float32(0.55) * np.sin(np.float32(2.0) * phase + np.float32(0.3)) * np.exp(-tn / np.float32(0.11))
            + np.float32(0.45) * np.sin(np.float32(1.59) * phase + np.float32(0.5)) * np.exp(-tn / np.float32(0.14))
            + np.float32(0.32) * np.sin(np.float32(2.0 * math.pi * f0 * 0.78) * tn) * np.exp(-tn / np.float32(0.36))
        )
        # Crisp leather-hide stick slap + wooden rim crack (cuts right through full orchestra!)
        slap = rng.standard_normal(n - off).astype(np.float32)
        slap_mid = fft_filter_1d(slap, lambda f: hp_response(f, 380.0, 2) * lp_response(f, 3600.0, 2))
        slap_hi = fft_filter_1d(slap, lambda f: hp_response(f, 1800.0, 2) * lp_response(f, 6500.0, 2))
        slap_sig = slap_mid * np.exp(-tn / np.float32(0.022)) * np.float32(0.95) + slap_hi * np.exp(-tn / np.float32(0.008)) * np.float32(0.70)

        drum = np.tanh((body + slap_sig) * np.float32(2.1)) * np.minimum(np.float32(1.0), tn / np.float32(0.0014)) * np.float32(w_amp)
        gl, gr = stereo_pan_gains(h_pan)
        out_l[off:] += drum * np.float32(gl)
        out_r[off:] += drum * np.float32(gr)

    peak = max(float(np.max(np.abs(out_l))), float(np.max(np.abs(out_r)))) + 1e-9
    # Scale to match orchestral RMS punch cleanly!
    norm = np.float32((vel * 2.15) / peak)
    return (out_l * norm).astype(np.float32), (out_r * norm).astype(np.float32)


def synth_timpani_hit(
    hz: float,
    vel: float = 0.85,
    pan: float = -0.18,
    dur_s: float = 1.45,
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Tuned symphonic kettle drum (timpani) with authentic membrane modes & felt mallet crack."""
    rng = np.random.default_rng(seed)
    n = int(dur_s * RATE)
    t = np.arange(n, dtype=np.float32) / np.float32(RATE)

    tau_p = np.float32(0.032)
    phase = np.float32(2.0 * math.pi * hz) * (t + np.float32(0.32) * tau_p * (np.float32(1.0) - np.exp(-t / tau_p)))
    sig = (
        np.float32(0.90) * np.sin(phase) * np.exp(-t / np.float32(0.55))
        + np.float32(0.48) * np.sin(np.float32(1.50) * phase + np.float32(0.4)) * np.exp(-t / np.float32(0.32))
        + np.float32(0.28) * np.sin(np.float32(1.99) * phase + np.float32(0.9)) * np.exp(-t / np.float32(0.18))
        + np.float32(0.18) * np.sin(np.float32(2.44) * phase + np.float32(1.4)) * np.exp(-t / np.float32(0.10))
    )
    mallet = rng.standard_normal(n).astype(np.float32)
    mallet = fft_filter_1d(mallet, lambda f: bp_response(f, max(450.0, hz * 4.5), q=1.0))
    sig += mallet * np.exp(-t / np.float32(0.015)) * np.float32(0.60)
    sig = np.tanh(sig * np.float32(1.65)) * np.minimum(np.float32(1.0), t / np.float32(0.0022))
    sig /= np.float32(float(np.max(np.abs(sig))) + 1e-9)
    sig *= np.float32(vel * 1.75)
    gl, gr = stereo_pan_gains(pan)
    return (sig * np.float32(gl)).astype(np.float32), (sig * np.float32(gr)).astype(np.float32)


def synth_snare_hit(
    vel: float = 0.72,
    pan: float = 0.12,
    tight: bool = True,
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Crisp orchestral military field snare ensemble (multi-player flam + woody shell + sizzling wires)."""
    rng = np.random.default_rng(seed)
    n = int(0.30 * RATE)
    t = np.arange(n, dtype=np.float32) / np.float32(RATE)
    out_l = np.zeros(n, dtype=np.float32)
    out_r = np.zeros(n, dtype=np.float32)

    # 3 military field drummers with subtle 0-9ms flam for huge epic marching sound!
    drummers = [(0.0, 1.0, pan, 1.0), (0.004, 0.58, pan - 0.24, 1.05), (0.009, 0.50, pan + 0.24, 0.95)]
    decay = np.float32(0.055 if tight else 0.095)

    for delay_s, w_amp, d_pan, p_mul in drummers:
        off = int(delay_s * RATE)
        tn = t[: n - off]
        shell_f = 205.0 * p_mul
        shell = np.sin(np.float32(2.0 * math.pi) * (np.float32(shell_f) * tn + np.float32(85.0 * 0.011) * (np.float32(1.0) - np.exp(-tn / np.float32(0.011))))) * np.exp(-tn / np.float32(0.042))
        wires = rng.standard_normal(n - off).astype(np.float32)
        wires = fft_filter_1d(wires, lambda f: hp_response(f, 1350.0, 2) * lp_response(f, 9500.0, 2))
        snap = shell * np.float32(0.62) + wires * np.exp(-tn / decay) * np.float32(1.05)
        snap = np.tanh(snap * np.float32(1.75)) * np.minimum(np.float32(1.0), tn / np.float32(0.0010)) * np.float32(w_amp)
        gl, gr = stereo_pan_gains(d_pan)
        out_l[off:] += snap * np.float32(gl)
        out_r[off:] += snap * np.float32(gr)

    peak = max(float(np.max(np.abs(out_l))), float(np.max(np.abs(out_r)))) + 1e-9
    norm = np.float32((vel * 1.65) / peak)
    return (out_l * norm).astype(np.float32), (out_r * norm).astype(np.float32)


def synth_gong_or_cymbal(
    kind: str = "gong",
    vel: float = 0.85,
    dur_s: float = 4.0,
    pan: float = 0.0,
    seed: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """Bronze war gong (tam-tam), crashing orchestral cymbals, or reverse anticipation swell."""
    rng = np.random.default_rng(seed)
    n = int(dur_s * RATE)
    t = np.arange(n, dtype=np.float32) / np.float32(RATE)

    if kind == "gong":
        sig_l = np.zeros(n, dtype=np.float32)
        sig_r = np.zeros(n, dtype=np.float32)
        freqs = np.geomspace(68.0, 3800.0, 30)
        for idx, f in enumerate(freqs):
            f_j = f * rng.uniform(0.97, 1.03)
            tau = np.float32((3.2 if f < 300 else (2.2 if f < 1200 else 1.3)) * rng.uniform(0.85, 1.15))
            amp = np.float32((1.0 / ((idx + 1) ** 0.55)) * rng.uniform(0.6, 1.2))
            p_l = np.float32(rng.uniform(0, 6.28))
            p_r = np.float32(p_l + rng.uniform(-0.8, 0.8))
            env_m = (np.float32(1.0) - np.exp(-t / np.float32(0.03 + 0.16 * (idx / 30.0)))) * np.exp(-t / tau)
            sig_l += amp * env_m * np.sin(np.float32(2.0 * math.pi * f_j) * t + p_l)
            sig_r += amp * env_m * np.sin(np.float32(2.0 * math.pi * f_j * 1.002) * t + p_r)

        shimmer_l = fft_filter_1d(rng.standard_normal(n).astype(np.float32), lambda f: hp_response(f, 550.0, 2) * lp_response(f, 6800.0, 2))
        shimmer_r = fft_filter_1d(rng.standard_normal(n).astype(np.float32), lambda f: hp_response(f, 550.0, 2) * lp_response(f, 6800.0, 2))
        bloom_env = (np.float32(1.0) - np.exp(-t / np.float32(0.20))) * np.exp(-t / np.float32(2.0))
        sig_l += shimmer_l * bloom_env * np.float32(1.9)
        sig_r += shimmer_r * bloom_env * np.float32(1.9)

        fade = min(int(0.45 * RATE), n // 3)
        fade_arr = np.linspace(1.0, 0.0, fade, dtype=np.float32)
        sig_l[-fade:] *= fade_arr
        sig_r[-fade:] *= fade_arr
        peak = max(float(np.max(np.abs(sig_l))), float(np.max(np.abs(sig_r)))) + 1e-9
        norm = np.float32((vel * 1.70) / peak)
        return (sig_l * norm).astype(np.float32), (sig_r * norm).astype(np.float32)

    nl = fft_filter_1d(rng.standard_normal(n).astype(np.float32), lambda f: hp_response(f, 2400.0, 2) * lp_response(f, 13000.0, 2))
    nr = fft_filter_1d(rng.standard_normal(n).astype(np.float32), lambda f: hp_response(f, 2400.0, 2) * lp_response(f, 13000.0, 2))
    metal_l = np.zeros(n, dtype=np.float32)
    metal_r = np.zeros(n, dtype=np.float32)
    for f in np.geomspace(2600.0, 11500.0, 22):
        fj = f * rng.uniform(0.96, 1.04)
        metal_l += np.sin(np.float32(2.0 * math.pi * fj) * t + np.float32(rng.uniform(0, 6.28))) * np.float32(0.08)
        metal_r += np.sin(np.float32(2.0 * math.pi * fj * 1.003) * t + np.float32(rng.uniform(0, 6.28))) * np.float32(0.08)

    if kind == "swell":
        u = t / np.float32(max(1e-6, dur_s))
        env = (u ** np.float32(3.0)) * np.minimum(np.float32(1.0), (np.float32(1.0) - u) / np.float32(0.012))
        sig_l = (nl * np.float32(0.72) + metal_l * np.float32(0.28)) * env
        sig_r = (nr * np.float32(0.72) + metal_r * np.float32(0.28)) * env
    else:  # crash
        env = np.minimum(np.float32(1.0), t / np.float32(0.006)) * np.exp(-t / np.float32(dur_s * 0.32))
        fade = min(int(0.25 * RATE), n // 3)
        env[-fade:] *= np.linspace(1.0, 0.0, fade, dtype=np.float32)
        sig_l = (nl * np.float32(0.74) + metal_l * np.float32(0.26)) * env
        sig_r = (nr * np.float32(0.74) + metal_r * np.float32(0.26)) * env

    peak = max(float(np.max(np.abs(sig_l))), float(np.max(np.abs(sig_r)))) + 1e-9
    gl, gr = stereo_pan_gains(pan * 0.5)
    scale = vel * 1.65
    return (sig_l * np.float32(scale * gl / peak)).astype(np.float32), (sig_r * np.float32(scale * gr / peak)).astype(np.float32)


def synth_anvil_hit(vel: float = 0.65, pan: float = 0.32, seed: int = 1) -> tuple[np.ndarray, np.ndarray]:
    """Metallic war anvil / bronze sword clash accent."""
    rng = np.random.default_rng(seed)
    n = int(0.85 * RATE)
    t = np.arange(n, dtype=np.float32) / np.float32(RATE)
    partials = [(920.0, 0.8, 0.36), (1495.0, 0.95, 0.30), (2360.0, 1.0, 0.25), (3540.0, 0.72, 0.18), (5220.0, 0.5, 0.12)]
    sig = np.zeros(n, dtype=np.float32)
    for f, a, tau in partials:
        sig += np.float32(a) * np.exp(-t / np.float32(tau)) * np.sin(np.float32(2.0 * math.pi * f) * t + np.float32(rng.uniform(0, 6.28)))
    click = fft_filter_1d(rng.standard_normal(n).astype(np.float32), lambda f: hp_response(f, 2500.0, 2))
    sig += click * np.exp(-t / np.float32(0.008)) * np.float32(0.55)
    sig *= np.minimum(np.float32(1.0), t / np.float32(0.001))
    sig /= np.float32(float(np.max(np.abs(sig))) + 1e-9)
    sig *= np.float32(vel * 1.55)
    gl, gr = stereo_pan_gains(pan)
    return (sig * np.float32(gl)).astype(np.float32), (sig * np.float32(gr)).astype(np.float32)


# ---------------------------------------------------------------------------
# Multi-Bus 4-Stage Orchestral Mixer & Mastering Stage
# ---------------------------------------------------------------------------

class OrchestralStage:
    """4-bus stereo film-scoring stage with spectral separation, drum priority ducking & circular reverb."""

    def __init__(self, duration_s: float, hall_decay: float = 2.6, hall_brightness: float = 1.05, seed: int = 42):
        self.duration_s = duration_s
        self.n = int(round(duration_s * RATE))
        self.seed = seed
        self.hall_decay = hall_decay
        self.hall_brightness = hall_brightness
        # 4 stereo buses for Hollywood blockbuster mix clarity:
        #   perc  -> thunderous drums/snares/anvils (tight punchy front + moderate hall)
        #   lead  -> heroic brass melodies, solo flute, soaring violins, driving spiccato (present & vivid!)
        #   pad   -> warm sustained string beds, piano/harp accompaniment (carved mid-range so lead shines!)
        #   choir -> cathedral choir, bells, bronze gongs, crashes (vast majestic hall!)
        self.perc_l = np.zeros(self.n, dtype=np.float32)
        self.perc_r = np.zeros(self.n, dtype=np.float32)
        self.lead_l = np.zeros(self.n, dtype=np.float32)
        self.lead_r = np.zeros(self.n, dtype=np.float32)
        self.pad_l = np.zeros(self.n, dtype=np.float32)
        self.pad_r = np.zeros(self.n, dtype=np.float32)
        self.choir_l = np.zeros(self.n, dtype=np.float32)
        self.choir_r = np.zeros(self.n, dtype=np.float32)

    def add(self, bus: str, time_s: float, sig_l: np.ndarray, sig_r: np.ndarray, gain: float = 1.0) -> None:
        start = int(round(time_s * RATE))
        if bus == "perc":
            mix_circular(self.perc_l, self.perc_r, start, sig_l, sig_r, gain=gain)
        elif bus == "lead":
            mix_circular(self.lead_l, self.lead_r, start, sig_l, sig_r, gain=gain)
        elif bus == "choir":
            mix_circular(self.choir_l, self.choir_r, start, sig_l, sig_r, gain=gain)
        else:  # "pad" or "orch"
            mix_circular(self.pad_l, self.pad_r, start, sig_l, sig_r, gain=gain)

    def render_master(
        self,
        perc_wet: float = 0.20,
        lead_wet: float = 0.34,
        pad_wet: float = 0.48,
        choir_wet: float = 0.58,
        target_rms: float = 0.21,
        ceiling: float = 0.92,
        duck_depth: float = 0.22,
    ) -> tuple[np.ndarray, np.ndarray]:
        freqs = np.fft.rfftfreq(self.n, d=1.0 / RATE)

        # 1. Spectral bus carving:
        #    - Carve gentle presence pocket (-2.8 dB @ 1.8 kHz) in sustained pad so heroic lead & drums punch cleanly!
        #    - Give lead bus heroic presence (+2.0 dB @ 2.1 kHz) & clean low-cut (< 75 Hz)
        #    - Give perc bus chest thump (+2.2 dB @ 68 Hz) & leather snap (+2.4 dB @ 2.4 kHz)
        pad_eq = hp_response(freqs, 42.0, 2) * peak_eq_response(freqs, 1850.0, 0.9, -2.8)
        lead_eq = hp_response(freqs, 72.0, 2) * peak_eq_response(freqs, 2150.0, 1.1, +2.0)
        perc_eq = hp_response(freqs, 34.0, 2) * peak_eq_response(freqs, 68.0, 1.2, +2.2) * peak_eq_response(freqs, 2400.0, 1.0, +2.4)
        choir_eq = hp_response(freqs, 115.0, 2) * peak_eq_response(freqs, 450.0, 1.0, -1.8) * peak_eq_response(freqs, 3200.0, 1.0, +1.5)

        def shape_stereo(l: np.ndarray, r: np.ndarray, eq: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
            return (
                np.fft.irfft(np.fft.rfft(l) * eq, n=self.n).astype(np.float32),
                np.fft.irfft(np.fft.rfft(r) * eq, n=self.n).astype(np.float32),
            )

        pad_l, pad_r = shape_stereo(self.pad_l, self.pad_r, pad_eq)
        lead_l, lead_r = shape_stereo(self.lead_l, self.lead_r, lead_eq)
        perc_l, perc_r = shape_stereo(self.perc_l, self.perc_r, perc_eq)
        choir_l, choir_r = shape_stereo(self.choir_l, self.choir_r, choir_eq)

        # 2. Subtle Hollywood percussion-transient ducking on sustained pad & choir (~2 dB on massive drum hits)
        if duck_depth > 0.0:
            perc_env = np.maximum(np.abs(perc_l), np.abs(perc_r))
            # Smooth fast-envelope via circular FFT low-pass (~7 Hz = ~140ms musical pump)
            env_smooth = np.abs(np.fft.irfft(np.fft.rfft(perc_env) * lp_response(freqs, 7.5, 2), n=self.n)).astype(np.float32)
            env_peak = float(np.max(env_smooth)) + 1e-6
            duck = np.float32(1.0) - np.float32(duck_depth) * np.clip(env_smooth / np.float32(env_peak), 0.0, 1.0)
            pad_l *= duck
            pad_r *= duck
            choir_l *= (np.float32(0.35) + np.float32(0.65) * duck)
            choir_r *= (np.float32(0.35) + np.float32(0.65) * duck)

        # 3. Seamless circular concert-hall reverb send
        ir_l, ir_r = build_concert_hall_ir(self.hall_decay, pre_delay_ms=22.0, brightness=self.hall_brightness, seed=self.seed)
        send_l = perc_l * np.float32(perc_wet) + lead_l * np.float32(lead_wet) + pad_l * np.float32(pad_wet) + choir_l * np.float32(choir_wet)
        send_r = perc_r * np.float32(perc_wet) + lead_r * np.float32(lead_wet) + pad_r * np.float32(pad_wet) + choir_r * np.float32(choir_wet)
        wet_l, wet_r = circular_convolve_stereo(send_l, send_r, ir_l, ir_r)

        # 4. Final bus balance: punchy drums + vivid heroic lead + lush warm support!
        dry_l = perc_l * np.float32(1.38) + lead_l * np.float32(1.12) + pad_l * np.float32(0.76) + choir_l * np.float32(0.74)
        dry_r = perc_r * np.float32(1.38) + lead_r * np.float32(1.12) + pad_r * np.float32(0.76) + choir_r * np.float32(0.74)

        mix_l = dry_l + wet_l
        mix_r = dry_r + wet_r

        # 5. Mastering EQ & tight mono sub-bass (< 85 Hz)
        fl = np.fft.rfft(mix_l)
        fr = np.fft.rfft(mix_r)

        dc_hp = hp_response(freqs, 28.0, 2)
        air_shelf = 1.0 + 0.14 * (1.0 / np.sqrt(1.0 + (6200.0 / np.maximum(freqs, 1.0)) ** 4))
        low_warmth = 1.0 + 0.10 * bp_response(freqs, 78.0, q=0.95)
        mud_dip = peak_eq_response(freqs, 320.0, 1.1, -1.4)
        eq = dc_hp * air_shelf * low_warmth * mud_dip
        fl *= eq
        fr *= eq

        sub_mask = lp_response(freqs, 85.0, 3)
        mid_sub = 0.5 * (fl + fr) * sub_mask
        fl = fl * (1.0 - sub_mask) + mid_sub
        fr = fr * (1.0 - sub_mask) + mid_sub

        mix_l = np.fft.irfft(fl, n=self.n).astype(np.float64)
        mix_r = np.fft.irfft(fr, n=self.n).astype(np.float64)

        # 6. Loudness calibration + transparent mastering soft-knee limiter
        cur_rms = math.sqrt(0.5 * float(np.mean(mix_l * mix_l + mix_r * mix_r))) + 1e-9
        gain = target_rms / cur_rms
        mix_l *= gain
        mix_r *= gain

        thresh = 0.74
        for arr in (mix_l, mix_r):
            mag = np.abs(arr)
            over = mag > thresh
            if np.any(over):
                excess = (mag[over] - thresh) / (1.0 - thresh)
                compressed = thresh + (1.0 - thresh) * np.tanh(excess * 1.12)
                arr[over] = np.sign(arr[over]) * compressed

        peak = max(float(np.max(np.abs(mix_l))), float(np.max(np.abs(mix_r)))) + 1e-9
        if peak > ceiling:
            scale = ceiling / peak
            mix_l *= scale
            mix_r *= scale

        return mix_l.astype(np.float32), mix_r.astype(np.float32)


# ---------------------------------------------------------------------------
# Musical ensemble helpers
# ---------------------------------------------------------------------------

def add_chord_strings(
    stage: OrchestralStage,
    time_s: float,
    dur_s: float,
    notes: list[str],
    vel: float = 0.65,
    sections: list[str] | None = None,
    articulation: str = "legato",
    bus: str = "pad",
    gain: float = 0.38,
    seed_base: int = 100,
) -> None:
    if sections is None:
        sections = ["bass", "cellos", "violas", "violins", "violins"]
    for idx, note in enumerate(notes):
        sec = sections[min(idx, len(sections) - 1)]
        l, r = synth_string_note(n2hz(note), dur_s, vel=vel, section=sec, articulation=articulation, seed=seed_base + idx * 17)
        stage.add(bus, time_s, l, r, gain=gain)


def add_choir_chord(
    stage: OrchestralStage,
    time_s: float,
    dur_s: float,
    notes: list[str],
    vel: float = 0.65,
    vowel: str = "ah",
    morph_from: str | None = None,
    articulation: str = "legato",
    gain: float = 0.42,
    seed_base: int = 500,
) -> None:
    for idx, note in enumerate(notes):
        l, r = synth_choir_note(n2hz(note), dur_s, vel=vel, vowel=vowel, morph_from=morph_from, articulation=articulation, seed=seed_base + idx * 23)
        stage.add("choir", time_s, l, r, gain=gain)


def add_timpani_roll(
    stage: OrchestralStage,
    start_s: float,
    dur_s: float,
    hz: float,
    start_vel: float = 0.26,
    end_vel: float = 0.96,
    rate_hz: float = 12.0,
    gain: float = 0.68,
    seed_base: int = 900,
) -> None:
    steps = max(4, int(dur_s * rate_hz))
    # Cache 2 alternating mallet strikes for fast crisp roll!
    hit_a = synth_timpani_hit(hz, vel=1.0, pan=-0.22, dur_s=0.52, seed=seed_base)
    hit_b = synth_timpani_hit(hz, vel=1.0, pan=-0.06, dur_s=0.52, seed=seed_base + 1)
    for i in range(steps):
        u = i / max(1, steps - 1)
        vel = start_vel + (end_vel - start_vel) * (u ** 1.75)
        l, r = hit_a if i % 2 == 0 else hit_b
        stage.add("perc", start_s + i * (dur_s / steps), l, r, gain=gain * vel)


def add_snare_roll(
    stage: OrchestralStage,
    start_s: float,
    dur_s: float,
    start_vel: float = 0.24,
    end_vel: float = 0.92,
    rate_hz: float = 15.0,
    gain: float = 0.62,
    seed_base: int = 950,
) -> None:
    steps = max(4, int(dur_s * rate_hz))
    hit_a = synth_snare_hit(vel=1.0, pan=0.14, tight=True, seed=seed_base)
    hit_b = synth_snare_hit(vel=1.0, pan=-0.10, tight=True, seed=seed_base + 1)
    for i in range(steps):
        u = i / max(1, steps - 1)
        vel = start_vel + (end_vel - start_vel) * (u ** 1.6)
        l, r = hit_a if i % 2 == 0 else hit_b
        stage.add("perc", start_s + i * (dur_s / steps), l, r, gain=gain * vel)


# ---------------------------------------------------------------------------
# Track 1: MENU THEME — "Hymn of the Dying Star"
# 24 bars @ 100 BPM = 57.60s | D minor -> Heroic Full Orchestra & Choir Climax
# ---------------------------------------------------------------------------

def compose_menu_theme() -> tuple[np.ndarray, np.ndarray]:
    bpm = 100.0
    beat = 60.0 / bpm
    bar = 4.0 * beat
    n_bars = 24
    stage = OrchestralStage(n_bars * bar, hall_decay=2.9, hall_brightness=1.05, seed=101)

    chords = [
        # Act I (0-7) — Intimate, mythic starlit opening
        ("D2", ["D2", "A2", "F3", "E4"]),
        ("Bb1", ["Bb1", "F2", "D3", "A3", "D4"]),
        ("F2", ["F2", "C3", "A3", "C4"]),
        ("C2", ["C2", "G2", "E3", "G3", "C4"]),
        ("D2", ["D2", "A2", "F3", "D4"]),
        ("Bb1", ["Bb1", "F2", "D3", "F3", "Bb3"]),
        ("G2", ["G2", "D3", "Bb3", "F4"]),
        ("A1", ["A1", "E2", "A2", "D3", "E3"]),
        # Act II (8-15) — Rising horns, driving ostinato & war drums
        ("D2", ["D2", "A2", "D3", "F3", "A3"]),
        ("Bb1", ["Bb1", "F2", "Bb2", "D3", "F3"]),
        ("F2", ["F2", "C3", "F3", "A3", "C4"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("G2", ["G2", "D3", "G3", "Bb3", "D4"]),
        ("F2", ["F2", "A2", "D3", "F3", "A3"]),
        ("Eb2", ["Eb2", "Bb2", "Eb3", "G3", "Bb3"]),
        ("A1", ["A1", "E2", "A2", "C#3", "E3"]),
        # Act III (16-23) — FULL BLOCKBUSTER EPIC CLIMAX!
        ("D2", ["D2", "A2", "D3", "F3", "A3"]),
        ("Bb1", ["Bb1", "F2", "Bb2", "D3", "F3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("D2", ["D2", "A2", "D3", "F3", "A3"]),
        ("Bb1", ["Bb1", "F2", "Bb2", "D3", "F3"]),
        ("F2", ["F2", "C3", "F3", "A3", "C4"]),
        ("G2", ["G2", "D3", "G3", "Bb3", "D4"]),
        ("A1", ["A1", "E2", "A2", "C#3", "E3"]),
    ]

    # --- 1. String Beds (warm pad bus) & Crisp Driving Ostinato (lead bus) ---
    for b_idx, (root, voicing) in enumerate(chords):
        t0 = b_idx * bar
        if b_idx < 8:
            add_chord_strings(stage, t0, bar * 1.01, voicing[:4], vel=0.42 + 0.025 * b_idx, bus="pad", gain=0.36, seed_base=100 + b_idx * 40)
        elif b_idx < 16:
            add_chord_strings(stage, t0, bar * 1.01, voicing[:4], vel=0.58 + 0.02 * (b_idx - 8), bus="pad", gain=0.34, seed_base=500 + b_idx * 40)
            ost_notes = [voicing[1], voicing[2], voicing[3], voicing[2]]
            for step in range(8):
                accent = 0.90 if step in (0, 3, 6) else 0.62
                l, r = synth_string_note(n2hz(ost_notes[step % 4]), beat * 0.42, vel=accent, section="cellos", articulation="spiccato", seed=900 + b_idx * 16 + step)
                stage.add("lead", t0 + step * beat * 0.5, l, r, gain=0.54)
        else:
            add_chord_strings(stage, t0, bar * 1.01, voicing[:4], vel=0.74 if b_idx < 22 else 0.58, bus="pad", gain=0.34, seed_base=1200 + b_idx * 40)
            if b_idx < 23:
                ost_notes = [voicing[1], voicing[2], voicing[3], voicing[4]]
                for step in range(8):
                    accent = 0.96 if step in (0, 3, 6) else 0.68
                    l, r = synth_string_note(n2hz(ost_notes[step % 4]), beat * 0.40, vel=accent, section="cellos", articulation="spiccato", seed=1700 + b_idx * 16 + step)
                    stage.add("lead", t0 + step * beat * 0.5, l, r, gain=0.58)
                if b_idx < 22:
                    hi_notes = [voicing[-1], voicing[-2]]
                    for step in range(8):
                        l, r = synth_string_note(n2hz(hi_notes[step % 2]) * 2.0, beat * 0.34, vel=0.64 if step % 2 == 0 else 0.42, section="violins", articulation="spiccato", seed=2100 + b_idx * 16 + step)
                        stage.add("lead", t0 + step * beat * 0.5, l, r, gain=0.30)

    # --- 2. Act I Cinematic Felt Piano + Concert Harp Arpeggios ---
    piano_arp = [
        ["D3", "A3", "E4", "F4", "A4", "F4", "E4", "A3"],
        ["Bb2", "F3", "A3", "D4", "F4", "D4", "A3", "F3"],
        ["F3", "C4", "G4", "A4", "C5", "A4", "G4", "C4"],
        ["C3", "G3", "D4", "E4", "G4", "E4", "D4", "G3"],
        ["D3", "A3", "D4", "F4", "A4", "F4", "D4", "A3"],
        ["Bb2", "F3", "Bb3", "D4", "F4", "D4", "Bb3", "F3"],
        ["G2", "D3", "G3", "Bb3", "D4", "F4", "D4", "Bb3"],
        ["A2", "E3", "A3", "D4", "C#4", "A3", "E3", "A2"],
    ]
    for b_idx in range(8):
        t0 = b_idx * bar
        l, r = synth_piano_note(n2hz(chords[b_idx][0]), dur_s=bar * 0.95, vel=0.72, pan=-0.22, seed=3000 + b_idx)
        stage.add("pad", t0, l, r, gain=0.66)
        for s_idx, pn in enumerate(piano_arp[b_idx]):
            vel = 0.62 if s_idx in (0, 4) else 0.48
            l, r = synth_piano_note(n2hz(pn), dur_s=beat * 1.8, vel=vel, pan=-0.16 + 0.04 * s_idx, seed=3100 + b_idx * 10 + s_idx)
            stage.add("pad", t0 + s_idx * beat * 0.5, l, r, gain=0.48)
            if s_idx in (0, 2, 4, 6):
                hl, hr = synth_harp_note(n2hz(pn) * 2.0, dur_s=1.8, vel=0.42, pan=0.28 - 0.06 * s_idx, style="harp", seed=3300 + b_idx * 10 + s_idx)
                stage.add("pad", t0 + s_idx * beat * 0.5, hl, hr, gain=0.38)

    # Harp sweeping glissando into Act II, Act III & loop turnaround
    gliss_dmin = ["D3", "E3", "F3", "A3", "Bb3", "C4", "D4", "E4", "F4", "A4", "C5", "D5", "F5", "A5"]
    for gliss_bar, gain_g in [(7.5, 0.52), (15.5, 0.62), (23.25, 0.54)]:
        for idx, gn in enumerate(gliss_dmin):
            l, r = synth_harp_note(n2hz(gn), dur_s=2.0, vel=0.68, pan=-0.35 + 0.055 * idx, style="harp", seed=3800 + int(gliss_bar * 10) + idx)
            stage.add("lead", gliss_bar * bar + idx * 0.062, l, r, gain=gain_g)

    # --- 3. Act I Solo Flute singing the Hearthline Motif ---
    flute_melody = [
        (0.5, 1.5, "A4", 0.62), (2.0, 1.0, "D5", 0.68), (3.0, 1.0, "E5", 0.72),
        (4.0, 2.5, "F5", 0.76), (6.5, 1.5, "E5", 0.68),
        (8.0, 2.0, "C5", 0.70), (10.0, 2.0, "A4", 0.64),
        (12.0, 3.0, "G4", 0.66), (15.0, 1.0, "A4", 0.70),
        (16.0, 2.0, "F4", 0.68), (18.0, 1.0, "G4", 0.72), (19.0, 1.0, "A4", 0.76),
        (20.0, 2.5, "Bb4", 0.78), (22.5, 1.5, "A4", 0.72),
        (24.0, 2.5, "G4", 0.70), (26.5, 1.5, "F4", 0.68),
        (28.0, 3.2, "E4", 0.72),
    ]
    for b_pos, b_dur, m_note, vel in flute_melody:
        l, r = synth_flute_note(n2hz(m_note), b_dur * beat, vel=vel, pan=0.12, seed=4000 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, l, r, gain=0.62)

    # --- 4. Act II Blazing French Horns singing the Hearthline Theme (Bars 8-15) ---
    horn_act2 = [
        (32.0, 2.5, "D4", 0.88), (34.5, 0.75, "F4", 0.84), (35.25, 0.75, "G4", 0.88),
        (36.0, 2.5, "A4", 0.94), (38.5, 1.5, "Bb4", 0.90),
        (40.0, 2.5, "A4", 0.90), (42.5, 1.5, "G4", 0.88),
        (44.0, 3.0, "E4", 0.88), (47.0, 1.0, "G4", 0.86),
        (48.0, 2.0, "G4", 0.92), (50.0, 2.0, "Bb4", 0.94),
        (52.0, 2.5, "A4", 0.96), (54.5, 1.5, "F4", 0.90),
        (56.0, 3.0, "G4", 0.96), (59.0, 1.0, "Bb4", 0.98),
        (60.0, 3.6, "A4", 1.00),
    ]
    for b_pos, b_dur, m_note, vel in horn_act2:
        l, r = synth_brass_note(n2hz(m_note), b_dur * beat, vel=vel, kind="horn", seed=4500 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, l, r, gain=0.78)
        l2, r2 = synth_brass_note(n2hz(m_note) * 0.5, b_dur * beat, vel=vel * 0.65, kind="low_brass", seed=4700 + int(b_pos * 10))
        stage.add("pad", b_pos * beat, l2, r2, gain=0.40)

    # --- 5. Act III FULL EPIC CLIMAX: Soaring Octave Brass + Violins + Cathedral Choir ---
    climax_melody = [
        (64.0, 2.5, "D5", 0.98), (66.5, 0.75, "E5", 0.94), (67.25, 0.75, "F5", 0.98),
        (68.0, 2.5, "D5", 0.96), (70.5, 1.5, "Bb4", 0.94),
        (72.0, 2.5, "C5", 0.96), (74.5, 1.5, "E5", 0.96),
        (76.0, 3.0, "D5", 1.00), (79.0, 1.0, "F5", 0.98),
        (80.0, 2.5, "G5", 1.00), (82.5, 1.5, "F5", 0.96),
        (84.0, 2.5, "A5", 1.00), (86.5, 1.5, "F5", 0.94),
        (88.0, 2.5, "G5", 0.92), (90.5, 1.5, "E5", 0.86),
        (92.0, 3.4, "D5", 0.82),
    ]
    for b_pos, b_dur, m_note, vel in climax_melody:
        l, r = synth_brass_note(n2hz(m_note) * 0.5, b_dur * beat, vel=vel, kind="horn", seed=5100 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, l, r, gain=0.76)
        if b_pos < 88.0:
            tl, tr = synth_brass_note(n2hz(m_note), b_dur * beat, vel=vel * 0.86, kind="trumpet", seed=5300 + int(b_pos * 10))
            stage.add("lead", b_pos * beat, tl, tr, gain=0.52)
        vl, vr = synth_string_note(n2hz(m_note), b_dur * beat, vel=vel * 0.90, section="violins", articulation="marcato", seed=5500 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, vl, vr, gain=0.52)

    # Seismic Low-Brass BRAAAMs on Act III major impacts!
    for b_idx, root_n in [(16, "D2"), (18, "C2"), (20, "Bb1"), (22, "G1")]:
        l, r = synth_brass_note(n2hz(root_n), bar * 0.78, vel=0.96, kind="braaam", seed=5900 + b_idx)
        stage.add("pad", b_idx * bar, l, r, gain=0.68)

    # Cathedral Choir: angelic "Oo/Oh" in Act II (bars 12-15), soaring "Ah" in Act III!
    choir_voicings_act2 = [
        (12, ["G3", "Bb3", "D4"]), (13, ["F3", "A3", "D4"]),
        (14, ["G3", "Bb3", "Eb4"]), (15, ["A3", "C#4", "E4"]),
    ]
    for b_idx, c_notes in choir_voicings_act2:
        add_choir_chord(stage, b_idx * bar, bar * 1.00, c_notes, vel=0.62, vowel="oh", morph_from="oo", gain=0.38, seed_base=6100 + b_idx * 30)

    choir_voicings_act3 = [
        (16, ["D3", "A3", "D4", "F4"], 0.92, "ah", "oh"),
        (17, ["Bb2", "F3", "Bb3", "D4"], 0.92, "ah", None),
        (18, ["C3", "G3", "C4", "E4"], 0.94, "ah", None),
        (19, ["D3", "A3", "D4", "F4"], 0.96, "ah", None),
        (20, ["Bb2", "F3", "D4", "F4"], 0.98, "ah", None),
        (21, ["F3", "C4", "F4", "A4"], 1.00, "ah", None),
        (22, ["G3", "D4", "G4", "Bb4"], 0.86, "oh", "ah"),
        (23, ["A3", "E4", "A4"], 0.64, "oo", "oh"),
    ]
    for b_idx, c_notes, vel, vow, mfrom in choir_voicings_act3:
        add_choir_chord(stage, b_idx * bar, bar * 1.00, c_notes, vel=vel, vowel=vow, morph_from=mfrom, gain=0.40, seed_base=6500 + b_idx * 40)

    # --- 6. THUNDEROUS Cinematic Percussion, Timpani Rolls, Bronze Gongs & Cymbal Swells ---
    gl, gr = synth_gong_or_cymbal("gong", vel=0.58, dur_s=4.4, seed=7001)
    stage.add("choir", 0.0, gl, gr, gain=0.55)

    sw_l, sw_r = synth_gong_or_cymbal("swell", vel=0.72, dur_s=bar * 0.95, seed=7010)
    stage.add("choir", 7.05 * bar, sw_l, sw_r, gain=0.64)
    add_timpani_roll(stage, 7.20 * bar, bar * 0.78, n2hz("A2"), start_vel=0.25, end_vel=0.88, gain=0.72, seed_base=7020)

    sw2_l, sw2_r = synth_gong_or_cymbal("swell", vel=0.96, dur_s=bar * 1.0, seed=7030)
    stage.add("choir", 15.0 * bar, sw2_l, sw2_r, gain=0.82)
    add_timpani_roll(stage, 15.0 * bar, bar * 0.96, n2hz("A2"), start_vel=0.32, end_vel=1.00, gain=0.82, seed_base=7040)
    add_snare_roll(stage, 15.35 * bar, bar * 0.62, start_vel=0.20, end_vel=0.82, gain=0.55, seed_base=7050)

    # Pre-synthesize crisp taiko pitch palette (fast & punchy!)
    taiko_low = synth_taiko_hit(vel=1.0, pitch_hz=50.0, ensemble=True, seed=7101)
    taiko_mid = synth_taiko_hit(vel=1.0, pitch_hz=60.0, ensemble=True, seed=7102)
    taiko_hi = synth_taiko_hit(vel=1.0, pitch_hz=72.0, ensemble=False, pan=0.22, seed=7103)
    snare_epic = synth_snare_hit(vel=1.0, pan=0.14, tight=False, seed=7104)

    # Act II deep noble war-drum heartbeat (bars 8-15)
    for b_idx in range(8, 16):
        t0 = b_idx * bar
        root_hz = max(65.0, n2hz(chords[b_idx][0]))
        for beat_off, vel_h, hit in [(0.0, 0.92, taiko_low), (1.5, 0.60, taiko_hi), (2.0, 0.76, taiko_mid), (3.5, 0.68, taiko_mid)]:
            stage.add("perc", t0 + beat_off * beat, hit[0], hit[1], gain=0.82 * vel_h)
        tl, tr = synth_timpani_hit(root_hz, vel=0.82, pan=-0.18, seed=7300 + b_idx)
        stage.add("perc", t0, tl, tr, gain=0.70)

    # Act III MASSIVE EPIC WAR DRUMS + GONGS + CRASHES + BELLS (bars 16-22)
    for impact_bar in (16, 20):
        gl, gr = synth_gong_or_cymbal("gong", vel=0.98, dur_s=4.4, seed=7500 + impact_bar)
        stage.add("choir", impact_bar * bar, gl, gr, gain=0.78)
        cl, cr = synth_gong_or_cymbal("crash", vel=0.94, dur_s=3.4, seed=7520 + impact_bar)
        stage.add("choir", impact_bar * bar, cl, cr, gain=0.74)
        bl, br = synth_tubular_bell(n2hz("D4" if impact_bar == 16 else "Bb3"), dur_s=4.0, vel=0.82, pan=0.25, seed=7540 + impact_bar)
        stage.add("choir", impact_bar * bar, bl, br, gain=0.68)

    for b_idx in range(16, 23):
        t0 = b_idx * bar
        root_hz = max(62.0, n2hz(chords[b_idx][0]))
        pattern = [
            (0.0, 1.00, taiko_low), (0.75, 0.56, taiko_hi), (1.5, 0.78, taiko_mid),
            (2.0, 0.92, taiko_low), (2.75, 0.58, taiko_hi), (3.0, 0.74, taiko_mid), (3.5, 0.84, taiko_mid),
        ]
        for beat_off, vel_h, hit in pattern:
            stage.add("perc", t0 + beat_off * beat, hit[0], hit[1], gain=0.92 * vel_h)
        for beat_off, vel_t in [(0.0, 0.92), (2.0, 0.72)]:
            tl, tr = synth_timpani_hit(root_hz, vel=vel_t, pan=-0.16, seed=7800 + b_idx * 4 + int(beat_off))
            stage.add("perc", t0 + beat_off * beat, tl, tr, gain=0.74)
        for beat_off in (1.0, 3.0):
            stage.add("perc", t0 + beat_off * beat, snare_epic[0], snare_epic[1], gain=0.64)

    # Bar 23 solemn resolution bell & boom wrapping seamlessly into Bar 0!
    bl, br = synth_tubular_bell(n2hz("A3"), dur_s=3.8, vel=0.72, pan=0.22, seed=7990)
    stage.add("choir", 23.0 * bar, bl, br, gain=0.62)
    stage.add("perc", 23.0 * bar, taiko_low[0], taiko_low[1], gain=0.70)

    return stage.render_master(perc_wet=0.22, lead_wet=0.36, pad_wet=0.48, choir_wet=0.60, target_rms=0.20, ceiling=0.92, duck_depth=0.22)


# ---------------------------------------------------------------------------
# Track 2: BATTLE THEME — "War for the Hearthline"
# 32 bars @ 132 BPM = 58.18s | E minor -> Relentless War Drums, Brass, Chants!
# ---------------------------------------------------------------------------

def compose_battle_theme() -> tuple[np.ndarray, np.ndarray]:
    bpm = 132.0
    beat = 60.0 / bpm
    bar = 4.0 * beat
    n_bars = 32
    stage = OrchestralStage(n_bars * bar, hall_decay=2.1, hall_brightness=1.14, seed=202)

    chords = [
        # Act I (0-7) — Vanguard March
        ("E2", ["E2", "B2", "E3", "G3", "B3"]),
        ("E2", ["E2", "B2", "E3", "G3", "B3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("D2", ["D2", "A2", "D3", "F#3", "A3"]),
        ("E2", ["E2", "B2", "E3", "G3", "B3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("A1", ["A1", "E2", "A2", "C3", "E3"]),
        ("B1", ["B1", "F#2", "B2", "D#3", "F#3"]),
        # Act II (8-15) — Clash of Steel (Blazing Brass & Anvils!)
        ("E2", ["E2", "B2", "E3", "G3", "B3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("G2", ["G2", "D3", "G3", "B3", "D4"]),
        ("D2", ["D2", "A2", "D3", "F#3", "A3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("A1", ["A1", "E2", "A2", "C3", "E3"]),
        ("B1", ["B1", "F#2", "B2", "E3", "F#3"]),
        ("B1", ["B1", "F#2", "B2", "D#3", "F#3"]),
        # Act III (16-23) — Dark Cm Drop -> Massive Rising War Build!
        ("C2", ["C2", "G2", "C3", "Eb3", "G3"]),
        ("Ab1", ["Ab1", "Eb2", "Ab2", "C3", "Eb3"]),
        ("F2", ["F2", "C3", "F3", "Ab3", "C4"]),
        ("G1", ["G1", "D2", "G2", "B2", "D3"]),
        ("E2", ["E2", "B2", "E3", "G3", "B3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("D2", ["D2", "A2", "D3", "F#3", "A3"]),
        ("B1", ["B1", "F#2", "B2", "D#3", "F#3"]),
        # Act IV (24-31) — TOTAL WAR APOCALYPSE!
        ("E2", ["E2", "B2", "E3", "G3", "B3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("D2", ["D2", "A2", "D3", "F#3", "A3"]),
        ("E2", ["E2", "B2", "E3", "G3", "B3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("G2", ["G2", "D3", "G3", "B3", "D4"]),
        ("A1", ["A1", "E2", "A2", "C3", "D#3"]),
        ("E2", ["E2", "B2", "E3", "G3", "B3"]),
    ]

    # --- 1. Razor-Sharp Galloping Spiccato String Engine! ---
    gallop_steps = [0.0, 0.25, 0.5, 1.0, 1.25, 1.5, 2.0, 2.5, 2.75, 3.0, 3.5, 3.75]
    gallop_accents = [1.00, 0.56, 0.74, 0.94, 0.56, 0.74, 0.96, 0.70, 0.58, 0.92, 0.70, 0.78]

    # Cache spiccato notes by (note, section, dur_bucket) for speed & tight ensemble consistency
    spic_cache: dict[tuple, tuple[np.ndarray, np.ndarray]] = {}

    def get_spiccato(hz: float, dur_s: float, section: str, seed: int) -> tuple[np.ndarray, np.ndarray]:
        key = (round(hz, 2), round(dur_s, 3), section, seed % 2)
        if key not in spic_cache:
            spic_cache[key] = synth_string_note(hz, dur_s, vel=1.0, section=section, articulation="spiccato", seed=seed)
        return spic_cache[key]

    for b_idx, (root, voicing) in enumerate(chords):
        t0 = b_idx * bar
        intensity = 0.78 if b_idx < 8 else (0.90 if b_idx < 16 else (0.64 if b_idx < 20 else (0.88 if b_idx < 24 else 1.0)))

        # Keep sustained pad lean so galloping strings & war drums hit like thunder!
        add_chord_strings(stage, t0, bar * 0.98, voicing[:3], vel=0.52 * intensity, bus="pad", gain=0.30, seed_base=10000 + b_idx * 30)

        if not (16 <= b_idx <= 18):
            pattern_notes = [voicing[1], voicing[2], voicing[3], voicing[2], voicing[4], voicing[3]]
            for s_idx, (b_off, acc) in enumerate(zip(gallop_steps, gallop_accents)):
                n_name = pattern_notes[s_idx % len(pattern_notes)]
                l, r = get_spiccato(n2hz(n_name), beat * 0.28, "cellos", 11000 + s_idx)
                stage.add("lead", t0 + b_off * beat, l, r, gain=0.58 * acc * intensity)
                if b_idx >= 8 and (b_idx < 16 or b_idx >= 22):
                    vl, vr = get_spiccato(n2hz(n_name) * 2.0, beat * 0.24, "violas", 12000 + s_idx)
                    stage.add("lead", t0 + b_off * beat, vl, vr, gain=0.40 * acc * intensity)
        else:
            # Bars 16-18: eerie tense guzheng dark arpeggio over seismic BRAAAM!
            arp = [voicing[1], voicing[2], voicing[3], voicing[4], voicing[3], voicing[2], voicing[4], voicing[3]]
            for s_idx, gn in enumerate(arp):
                l, r = synth_harp_note(n2hz(gn) * 2.0, dur_s=1.15, vel=0.78, pan=-0.32 + 0.09 * s_idx, style="guzheng", seed=12800 + b_idx * 10 + s_idx)
                stage.add("lead", t0 + s_idx * beat * 0.5, l, r, gain=0.56)

    # --- 2. Aggressive Low-Brass Stabs & Earth-Shaking BRAAAMs ---
    for b_idx, (root, voicing) in enumerate(chords):
        t0 = b_idx * bar
        if b_idx in (0, 4, 8, 16, 20, 24, 28):
            l, r = synth_brass_note(n2hz(root), bar * 0.68, vel=0.98 if b_idx >= 16 else 0.86, kind="braaam", seed=13000 + b_idx)
            stage.add("pad", t0, l, r, gain=0.72)
        if b_idx < 16 or b_idx >= 20:
            # Punchy staccato low trombone war chugs locking with the war drums!
            for b_off, dur_b, v_b in [(0.0, 0.85, 0.88), (1.5, 0.45, 0.78), (2.5, 0.55, 0.82), (3.5, 0.45, 0.90)]:
                l, r = synth_brass_note(n2hz(root) * 2.0, dur_b * beat, vel=v_b, kind="low_brass", articulation="staccato", seed=13200 + b_idx * 5 + int(b_off * 2))
                stage.add("lead", t0 + b_off * beat, l, r, gain=0.46)

    # --- 3. Heroic Searing Brass & Marcato Violin Battle Themes ---
    # Act I (bars 2-7): Bold snarling French horn vanguard call
    act1_horns = [
        (8.0, 1.5, "E4", 0.90), (9.5, 0.5, "G4", 0.86), (10.0, 2.0, "A4", 0.94),
        (12.0, 1.5, "F#4", 0.92), (13.5, 0.5, "G4", 0.88), (14.0, 2.0, "A4", 0.96),
        (16.0, 2.0, "B4", 0.96), (18.0, 1.0, "A4", 0.90), (19.0, 1.0, "G4", 0.88),
        (20.0, 2.5, "E4", 0.92), (22.5, 1.5, "G4", 0.94),
        (24.0, 2.0, "A4", 0.96), (26.0, 2.0, "C5", 0.98),
        (28.0, 3.5, "B4", 1.00),
    ]
    for b_pos, b_dur, mn, vel in act1_horns:
        l, r = synth_brass_note(n2hz(mn), b_dur * beat, vel=vel, kind="horn", seed=14000 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, l, r, gain=0.82)

    # Act II (bars 8-15): Clash of Steel — Horns + Blazing Trumpets + Marcato Violins!
    act2_theme = [
        (32.0, 1.5, "E5", 0.96), (33.5, 0.5, "D5", 0.90), (34.0, 1.0, "E5", 0.96), (35.0, 1.0, "G5", 0.98),
        (36.0, 2.5, "E5", 0.96), (38.5, 1.5, "C5", 0.90),
        (40.0, 1.5, "D5", 0.96), (41.5, 0.5, "E5", 0.94), (42.0, 2.0, "G5", 0.98),
        (44.0, 3.0, "F#5", 0.98), (47.0, 1.0, "D5", 0.92),
        (48.0, 2.0, "E5", 0.96), (50.0, 1.0, "G5", 0.98), (51.0, 1.0, "F#5", 0.94),
        (52.0, 2.0, "E5", 0.94), (54.0, 2.0, "C5", 0.90),
        (56.0, 2.0, "E5", 0.98), (58.0, 2.0, "D#5", 0.98),
        (60.0, 3.4, "F#5", 1.00),
    ]
    for b_pos, b_dur, mn, vel in act2_theme:
        hl, hr = synth_brass_note(n2hz(mn) * 0.5, b_dur * beat, vel=vel, kind="horn", seed=14500 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, hl, hr, gain=0.74)
        tl, tr = synth_brass_note(n2hz(mn), b_dur * beat, vel=vel * 0.88, kind="trumpet", seed=14700 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, tl, tr, gain=0.58)
        vl, vr = synth_string_note(n2hz(mn), b_dur * beat, vel=vel * 0.86, section="violins", articulation="marcato", seed=14900 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, vl, vr, gain=0.48)

    # Act III (bars 20-23): Dramatic Ascending War Horn Call before Total War!
    act3_build = [
        (80.0, 2.0, "E4", 0.90), (82.0, 2.0, "G4", 0.94),
        (84.0, 2.0, "G4", 0.96), (86.0, 2.0, "C5", 0.98),
        (88.0, 2.0, "A4", 0.98), (90.0, 2.0, "D5", 1.00),
        (92.0, 3.5, "D#5", 1.00),
    ]
    for b_pos, b_dur, mn, vel in act3_build:
        hl, hr = synth_brass_note(n2hz(mn), b_dur * beat, vel=vel, kind="horn", seed=15300 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, hl, hr, gain=0.84)

    # Act IV (bars 24-31): TOTAL WAR ANTHEM — Blazing Octave Brass + Marcato Violins!
    act4_climax = [
        (96.0, 1.5, "E5", 1.00), (97.5, 0.5, "F#5", 0.96), (98.0, 2.0, "G5", 1.00),
        (100.0, 1.5, "E5", 0.98), (101.5, 0.5, "C5", 0.94), (102.0, 2.0, "G5", 1.00),
        (104.0, 2.5, "A5", 1.00), (106.5, 1.5, "F#5", 0.96),
        (108.0, 3.0, "G5", 1.00), (111.0, 1.0, "E5", 0.96),
        (112.0, 2.0, "G5", 1.00), (114.0, 2.0, "E5", 0.96),
        (116.0, 2.5, "B5", 1.00), (118.5, 1.5, "G5", 0.96),
        (120.0, 2.0, "A5", 1.00), (122.0, 2.0, "F#5", 0.98),
        (124.0, 3.4, "E5", 1.00),
    ]
    for b_pos, b_dur, mn, vel in act4_climax:
        hl, hr = synth_brass_note(n2hz(mn) * 0.5, b_dur * beat, vel=vel, kind="horn", seed=15600 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, hl, hr, gain=0.76)
        tl, tr = synth_brass_note(n2hz(mn), b_dur * beat, vel=vel * 0.92, kind="trumpet", seed=15800 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, tl, tr, gain=0.62)
        vl, vr = synth_string_note(n2hz(mn), b_dur * beat, vel=vel * 0.90, section="violins", articulation="marcato", seed=16000 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, vl, vr, gain=0.50)

    # --- 4. FEROCIOUS EPIC WAR CHOIR (Skyrim / O-Fortuna Rhythmic Chants!) ---
    # Act III (bars 16-23): Menacing dark war chants on beats 1 & 3!
    for b_idx in range(16, 24):
        c_notes = chords[b_idx][1][1:4]
        vow = "oh" if b_idx < 20 else "ah"
        vel_c = 0.80 if b_idx < 20 else 0.92
        add_choir_chord(stage, b_idx * bar, beat * 1.6, c_notes, vel=vel_c, vowel=vow, articulation="chant", gain=0.50, seed_base=16500 + b_idx * 30)
        add_choir_chord(stage, b_idx * bar + 2.0 * beat, beat * 1.6, c_notes, vel=vel_c * 0.88, vowel="oh", articulation="chant", gain=0.46, seed_base=16600 + b_idx * 30)

    # Act IV (bars 24-31): Explosive staccato battle-cry chants ("HA! HA! AAAH!")
    for b_idx in range(24, 32):
        c_notes = chords[b_idx][1][1:5]
        add_choir_chord(stage, b_idx * bar, beat * 0.90, c_notes, vel=1.00, vowel="ah", articulation="chant", gain=0.54, seed_base=17000 + b_idx * 40)
        add_choir_chord(stage, b_idx * bar + 1.5 * beat, beat * 0.70, c_notes, vel=0.88, vowel="eh", articulation="chant", gain=0.48, seed_base=17100 + b_idx * 40)
        add_choir_chord(stage, b_idx * bar + 2.5 * beat, beat * 1.35, c_notes, vel=0.96, vowel="ah", articulation="chant", gain=0.52, seed_base=17200 + b_idx * 40)

    # --- 5. THUNDEROUS WAR PERCUSSION (FRONT-AND-CENTER!) ---
    for target_bar, root_roll in [(8, "B2"), (16, "B2"), (24, "B2")]:
        sw_l, sw_r = synth_gong_or_cymbal("swell", vel=0.94, dur_s=bar * 0.95, seed=18000 + target_bar)
        stage.add("choir", (target_bar - 0.95) * bar, sw_l, sw_r, gain=0.78)
        add_timpani_roll(stage, (target_bar - 1.0) * bar, bar * 0.96, n2hz(root_roll), start_vel=0.36, end_vel=1.00, rate_hz=14.0, gain=0.80, seed_base=18100 + target_bar * 20)
        add_snare_roll(stage, (target_bar - 0.6) * bar, bar * 0.56, start_vel=0.28, end_vel=0.96, rate_hz=16.0, gain=0.70, seed_base=18200 + target_bar * 20)

    for impact_bar in (0, 8, 16, 24, 28):
        gl, gr = synth_gong_or_cymbal("gong", vel=0.98 if impact_bar >= 16 else 0.82, dur_s=3.8, seed=18500 + impact_bar)
        stage.add("choir", impact_bar * bar, gl, gr, gain=0.76)
        cl, cr = synth_gong_or_cymbal("crash", vel=0.96, dur_s=2.8, seed=18520 + impact_bar)
        stage.add("choir", impact_bar * bar, cl, cr, gain=0.74)

    # Pre-synthesize crisp battle percussion kit (thunderous + ultra fast!)
    t_doom = synth_taiko_hit(vel=1.0, pitch_hz=48.0, ensemble=True, seed=19001)
    t_mid = synth_taiko_hit(vel=1.0, pitch_hz=58.0, ensemble=True, seed=19002)
    t_hi_l = synth_taiko_hit(vel=1.0, pitch_hz=72.0, ensemble=False, pan=-0.26, seed=19003)
    t_hi_r = synth_taiko_hit(vel=1.0, pitch_hz=76.0, ensemble=False, pan=0.26, seed=19004)
    sn_l = synth_snare_hit(vel=1.0, pan=-0.16, tight=True, seed=19010)
    sn_r = synth_snare_hit(vel=1.0, pan=0.16, tight=True, seed=19011)
    anv_l = synth_anvil_hit(vel=1.0, pan=-0.34, seed=19020)
    anv_r = synth_anvil_hit(vel=1.0, pan=0.34, seed=19021)
    timp_cache: dict[int, tuple[np.ndarray, np.ndarray]] = {}

    def get_timp(hz: float) -> tuple[np.ndarray, np.ndarray]:
        key = int(round(hz))
        if key not in timp_cache:
            timp_cache[key] = synth_timpani_hit(hz, vel=1.0, pan=-0.18, seed=21000 + key)
        return timp_cache[key]

    for b_idx in range(n_bars):
        t0 = b_idx * bar
        root_hz = max(62.0, n2hz(chords[b_idx][0]))
        if 16 <= b_idx <= 19:
            # Cavernous doom pulse during Cm tension break
            for b_off, vh, hit in [(0.0, 1.00, t_doom), (1.5, 0.65, t_mid), (2.5, 0.78, t_mid), (3.5, 0.85, t_doom)]:
                stage.add("perc", t0 + b_off * beat, hit[0], hit[1], gain=0.92 * vh)
            continue

        # Relentless war taiko barrage!
        taiko_pat = [
            (0.0, 1.00, t_doom), (0.75, 0.62, t_hi_l), (1.0, 0.72, t_mid),
            (1.5, 0.90, t_doom), (2.0, 0.92, t_doom), (2.75, 0.64, t_hi_r),
            (3.0, 0.88, t_mid), (3.5, 0.80, t_hi_l), (3.75, 0.74, t_hi_r),
        ]
        p_gain = 0.86 if b_idx < 8 else (0.94 if b_idx < 24 else 1.02)
        for b_off, vel_h, hit in taiko_pat:
            stage.add("perc", t0 + b_off * beat, hit[0], hit[1], gain=p_gain * vel_h)

        # Crisp military marching snare barrage!
        snare_pat = [(0.5, 0.44), (1.0, 0.86), (1.75, 0.50), (2.5, 0.48), (3.0, 0.90), (3.5, 0.56), (3.75, 0.68)]
        sn_gain = 0.64 if b_idx < 8 else (0.74 if b_idx < 24 else 0.82)
        for idx_s, (b_off, vel_s) in enumerate(snare_pat):
            sn = sn_l if idx_s % 2 == 0 else sn_r
            stage.add("perc", t0 + b_off * beat, sn[0], sn[1], gain=sn_gain * vel_s)

        # Booming tuned timpani bass accents
        timp = get_timp(root_hz)
        for b_off, vel_t in [(0.0, 0.92), (1.5, 0.66), (3.0, 0.78)]:
            stage.add("perc", t0 + b_off * beat, timp[0], timp[1], gain=0.72 * vel_t)

        # Clanging bronze war anvils in Act II & Act IV!
        if b_idx in (8, 10, 12, 14) or b_idx >= 24:
            anv = anv_r if b_idx % 2 == 0 else anv_l
            stage.add("perc", t0 + 2.0 * beat, anv[0], anv[1], gain=0.58 if b_idx < 24 else 0.72)

    # Explosive war-drum fill on bar 31.5 slamming right into Bar 0!
    for i, (b_off, hit) in enumerate([(31.5 * 4 + 0.0, t_hi_r), (31.5 * 4 + 0.5, t_hi_l), (31.5 * 4 + 1.0, t_mid), (31.5 * 4 + 1.5, t_doom)]):
        stage.add("perc", b_off * beat, hit[0], hit[1], gain=1.02 * (0.85 + 0.05 * i))

    return stage.render_master(perc_wet=0.18, lead_wet=0.30, pad_wet=0.40, choir_wet=0.52, target_rms=0.22, ceiling=0.92, duck_depth=0.26)


# ---------------------------------------------------------------------------
# Track 3: CAMPAIGN THEME — "Chronicles of the Nine Worlds"
# 24 bars @ 104 BPM = 55.38s | A minor / Dorian — Mythic, Noble, Strategic Majesty
# ---------------------------------------------------------------------------

def compose_campaign_theme() -> tuple[np.ndarray, np.ndarray]:
    bpm = 104.0
    beat = 60.0 / bpm
    bar = 4.0 * beat
    n_bars = 24
    stage = OrchestralStage(n_bars * bar, hall_decay=3.0, hall_brightness=1.02, seed=303)

    chords = [
        ("A1", ["A1", "E2", "A2", "C3", "B3"]),
        ("F1", ["F1", "C2", "F2", "A2", "E3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("G1", ["G1", "D2", "G2", "B2", "D3"]),
        ("D2", ["D2", "A2", "D3", "F3", "C4"]),
        ("C2", ["C2", "E2", "A2", "C3", "E3"]),
        ("F1", ["F1", "C2", "F2", "A2", "C3"]),
        ("E1", ["E1", "B1", "E2", "G#2", "B2"]),
        # Act II
        ("A1", ["A1", "E2", "A2", "C3", "E3"]),
        ("G1", ["G1", "D2", "G2", "B2", "D3"]),
        ("F1", ["F1", "C2", "F2", "A2", "C3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("D2", ["D2", "A2", "D3", "F3", "A3"]),
        ("A1", ["A1", "E2", "A2", "C3", "E3"]),
        ("Bb1", ["Bb1", "F2", "Bb2", "D3", "F3"]),
        ("E1", ["E1", "B1", "E2", "G#2", "B2"]),
        # Act III
        ("A1", ["A1", "E2", "A2", "C3", "E3"]),
        ("F1", ["F1", "C2", "F2", "A2", "C3"]),
        ("G1", ["G1", "D2", "G2", "B2", "D3"]),
        ("A1", ["A1", "E2", "A2", "C3", "E3"]),
        ("F1", ["F1", "C2", "F2", "A2", "C3"]),
        ("C2", ["C2", "G2", "C3", "E3", "G3"]),
        ("D2", ["D2", "A2", "F3", "G#3", "B3"]),
        ("A1", ["A1", "E2", "A2", "C3", "E3"]),
    ]

    # --- 1. Sweeping Strings + Sparkling Harp/Guzheng Star-Map Arpeggios ---
    for b_idx, (root, voicing) in enumerate(chords):
        t0 = b_idx * bar
        vel_s = 0.48 if b_idx < 8 else (0.64 if b_idx < 16 else (0.76 if b_idx < 23 else 0.56))
        add_chord_strings(stage, t0, bar * 1.01, voicing[:4], vel=vel_s, bus="pad", gain=0.35, seed_base=30000 + b_idx * 40)

        arp_seq = [voicing[1], voicing[2], voicing[3], voicing[4], voicing[3], voicing[2], voicing[4], voicing[3]]
        style = "guzheng" if b_idx % 4 in (0, 2) else "harp"
        for s_idx, an in enumerate(arp_seq):
            if b_idx == 23 and s_idx >= 4:
                break
            l, r = synth_harp_note(n2hz(an) * 2.0, dur_s=1.85, vel=0.52 if b_idx < 8 else 0.58, pan=-0.38 + 0.11 * s_idx, style=style, seed=31000 + b_idx * 12 + s_idx)
            stage.add("pad", t0 + s_idx * beat * 0.5, l, r, gain=0.44)

        # Driving noble cello marcato pulse in Act II & III
        if 8 <= b_idx <= 22:
            for s_idx in range(4):
                l, r = synth_string_note(n2hz(voicing[1]) * 2.0, beat * 0.48, vel=0.82 if s_idx in (0, 2) else 0.58, section="cellos", articulation="spiccato", seed=31500 + b_idx * 8 + s_idx)
                stage.add("lead", t0 + s_idx * beat, l, r, gain=0.46)

    # --- 2. Act I Haunting Solo Wind + Felt Piano ---
    wind_act1 = [
        (0.0, 2.5, "E5", 0.68), (2.5, 0.75, "D5", 0.62), (3.25, 0.75, "C5", 0.64),
        (4.0, 3.0, "A4", 0.70), (7.0, 1.0, "B4", 0.64),
        (8.0, 2.5, "C5", 0.70), (10.5, 1.5, "G4", 0.66),
        (12.0, 3.2, "B4", 0.68),
        (16.0, 2.0, "D5", 0.72), (18.0, 1.0, "E5", 0.74), (19.0, 1.0, "F5", 0.76),
        (20.0, 2.5, "E5", 0.72), (22.5, 1.5, "C5", 0.68),
        (24.0, 2.5, "A4", 0.70), (26.5, 1.5, "C5", 0.70),
        (28.0, 3.5, "B4", 0.72),
    ]
    for b_pos, b_dur, mn, vel in wind_act1:
        l, r = synth_flute_note(n2hz(mn), b_dur * beat, vel=vel, pan=0.14, seed=32000 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, l, r, gain=0.64)

    for b_idx in range(8):
        l, r = synth_piano_note(n2hz(chords[b_idx][0]) * 2.0, dur_s=bar * 0.9, vel=0.64, pan=-0.24, seed=32500 + b_idx)
        stage.add("pad", b_idx * bar, l, r, gain=0.56)

    # --- 3. Act II Noble French Horn Section (Bars 8-15) ---
    horn_act2 = [
        (32.0, 2.5, "A4", 0.90), (34.5, 1.5, "B4", 0.86),
        (36.0, 2.5, "G4", 0.90), (38.5, 1.5, "D4", 0.84),
        (40.0, 2.5, "F4", 0.92), (42.5, 1.5, "A4", 0.94),
        (44.0, 3.0, "G4", 0.92), (47.0, 1.0, "E4", 0.88),
        (48.0, 2.0, "F4", 0.94), (50.0, 2.0, "A4", 0.96),
        (52.0, 2.5, "C5", 0.98), (54.5, 1.5, "A4", 0.94),
        (56.0, 2.5, "Bb4", 0.98), (58.5, 1.5, "D5", 1.00),
        (60.0, 3.4, "B4", 1.00),
    ]
    for b_pos, b_dur, mn, vel in horn_act2:
        l, r = synth_brass_note(n2hz(mn), b_dur * beat, vel=vel, kind="horn", seed=33000 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, l, r, gain=0.78)
        l2, r2 = synth_brass_note(n2hz(mn) * 0.5, b_dur * beat, vel=vel * 0.62, kind="low_brass", seed=33200 + int(b_pos * 10))
        stage.add("pad", b_pos * beat, l2, r2, gain=0.38)

    # --- 4. Act III Sweeping Convergence (Horns + Trumpets + Violins + Choir + Bells!) ---
    act3_lead = [
        (64.0, 2.5, "A4", 0.96), (66.5, 0.75, "B4", 0.92), (67.25, 0.75, "C5", 0.96),
        (68.0, 2.5, "C5", 0.98), (70.5, 1.5, "A4", 0.92),
        (72.0, 2.5, "B4", 0.98), (74.5, 1.5, "D5", 0.98),
        (76.0, 3.0, "E5", 1.00), (79.0, 1.0, "C5", 0.96),
        (80.0, 2.5, "F5", 1.00), (82.5, 1.5, "E5", 0.98),
        (84.0, 2.5, "G5", 1.00), (86.5, 1.5, "E5", 0.94),
        (88.0, 2.0, "D5", 0.94), (90.0, 2.0, "B4", 0.90),
        (92.0, 3.4, "A4", 0.82),
    ]
    for b_pos, b_dur, mn, vel in act3_lead:
        hl, hr = synth_brass_note(n2hz(mn), b_dur * beat, vel=vel, kind="horn", seed=34000 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, hl, hr, gain=0.74)
        if b_pos < 88.0:
            tl, tr = synth_brass_note(n2hz(mn) * 2.0 if n2hz(mn) < 520 else n2hz(mn), b_dur * beat, vel=vel * 0.76, kind="trumpet", seed=34100 + int(b_pos * 10))
            stage.add("lead", b_pos * beat, tl, tr, gain=0.42)
        vl, vr = synth_string_note(n2hz(mn) * 2.0 if b_pos < 80 else n2hz(mn), b_dur * beat, vel=vel * 0.88, section="violins", articulation="legato", seed=34200 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, vl, vr, gain=0.50)

    for b_idx in range(8, 16):
        add_choir_chord(stage, b_idx * bar, bar * 1.00, chords[b_idx][1][2:5], vel=0.58, vowel="oh" if b_idx >= 12 else "oo", gain=0.38, seed_base=35000 + b_idx * 30)
    for b_idx in range(16, 24):
        vow = "ah" if b_idx < 22 else ("oh" if b_idx == 22 else "oo")
        vel_c = 0.92 if b_idx < 22 else (0.78 if b_idx == 22 else 0.56)
        add_choir_chord(stage, b_idx * bar, bar * 1.00, chords[b_idx][1][2:5], vel=vel_c, vowel=vow, morph_from="oh" if b_idx == 16 else None, gain=0.40, seed_base=35500 + b_idx * 40)

    # --- 5. Solemn Tubular Bells & Ceremonial War Drums ---
    for b_idx, b_note in [(0, "A3"), (4, "D4"), (8, "A3"), (12, "D4"), (16, "A4"), (20, "F4"), (23, "A3")]:
        bl, br = synth_tubular_bell(n2hz(b_note), dur_s=4.0, vel=0.72 if b_idx < 16 else 0.86, pan=0.28 if b_idx % 8 == 0 else -0.28, seed=36000 + b_idx)
        stage.add("choir", b_idx * bar, bl, br, gain=0.60)

    for tgt in (8, 16):
        sw_l, sw_r = synth_gong_or_cymbal("swell", vel=0.78 if tgt == 8 else 0.94, dur_s=bar * 0.95, seed=36200 + tgt)
        stage.add("choir", (tgt - 0.95) * bar, sw_l, sw_r, gain=0.72)
        add_timpani_roll(stage, (tgt - 0.85) * bar, bar * 0.82, n2hz("E2"), start_vel=0.26, end_vel=0.94, gain=0.78, seed_base=36300 + tgt * 10)

    t_low = synth_taiko_hit(vel=1.0, pitch_hz=50.0, ensemble=True, seed=37001)
    t_mid = synth_taiko_hit(vel=1.0, pitch_hz=62.0, ensemble=True, seed=37002)
    t_hi = synth_taiko_hit(vel=1.0, pitch_hz=72.0, ensemble=False, pan=0.24, seed=37003)

    for b_idx in range(8, 23):
        t0 = b_idx * bar
        root_hz = max(62.0, n2hz(chords[b_idx][0]) * 2.0 if n2hz(chords[b_idx][0]) < 60 else n2hz(chords[b_idx][0]))
        if b_idx < 16:
            pat = [(0.0, 0.92, t_low), (2.0, 0.72, t_mid), (3.5, 0.64, t_hi)]
        else:
            pat = [(0.0, 1.00, t_low), (1.5, 0.68, t_hi), (2.0, 0.86, t_low), (3.0, 0.74, t_mid), (3.5, 0.80, t_mid)]
        for b_off, vh, hit in pat:
            stage.add("perc", t0 + b_off * beat, hit[0], hit[1], gain=0.86 * vh)
        tl, tr = synth_timpani_hit(root_hz, vel=0.84, pan=-0.16, seed=37500 + b_idx)
        stage.add("perc", t0, tl, tr, gain=0.72)
        if b_idx in (16, 20):
            gl, gr = synth_gong_or_cymbal("gong", vel=0.92, dur_s=4.2, seed=37800 + b_idx)
            stage.add("choir", t0, gl, gr, gain=0.74)
            cl, cr = synth_gong_or_cymbal("crash", vel=0.88, dur_s=3.2, seed=37820 + b_idx)
            stage.add("choir", t0, cl, cr, gain=0.70)

    return stage.render_master(perc_wet=0.22, lead_wet=0.36, pad_wet=0.48, choir_wet=0.62, target_rms=0.20, ceiling=0.92, duck_depth=0.20)


# ---------------------------------------------------------------------------
# Track 4: VICTORY THEME — "Crown of the Hearthline"
# 16 bars @ 112 BPM = 34.29s | Radiant D Major — Glorious Hollywood Fanfare!
# ---------------------------------------------------------------------------

def compose_victory_theme() -> tuple[np.ndarray, np.ndarray]:
    bpm = 112.0
    beat = 60.0 / bpm
    bar = 4.0 * beat
    n_bars = 16
    stage = OrchestralStage(n_bars * bar, hall_decay=2.8, hall_brightness=1.15, seed=404)

    chords = [
        # Bars 0-3: Immediate Glorious Trumpet & Horn Fanfare!
        ("D2", ["D2", "A2", "D3", "F#3", "A3"]),
        ("A1", ["C#2", "A2", "C#3", "E3", "A3"]),
        ("B1", ["B1", "F#2", "B2", "D3", "F#3"]),
        ("G1", ["G1", "D2", "G2", "B2", "E3"]),
        # Bars 4-11: Radiant Soaring Anthem!
        ("D2", ["D2", "A2", "D3", "F#3", "A3"]),
        ("G1", ["G1", "D2", "G2", "B2", "D3"]),
        ("A1", ["A1", "E2", "A2", "C#3", "E3"]),
        ("B1", ["B1", "F#2", "B2", "D3", "F#3"]),
        ("G1", ["G1", "D2", "G2", "B2", "D3"]),
        ("D2", ["F#2", "A2", "D3", "F#3", "A3"]),
        ("E2", ["E2", "B2", "E3", "G3", "B3"]),
        ("A1", ["A1", "E2", "A2", "C#3", "E3"]),
        # Bars 12-15: Grand Eternal Dawn Cadence!
        ("B1", ["B1", "F#2", "B2", "D3", "F#3"]),
        ("G1", ["G1", "D2", "G2", "B2", "D3"]),
        ("A1", ["A1", "E2", "A2", "C#3", "E3"]),
        ("D2", ["D2", "A2", "D3", "F#3", "A3"]),
    ]

    # --- 1. Buoyant Strings (lean warm pad + energetic joyful spiccato lift!) + Sparkling Harp ---
    for b_idx, (root, voicing) in enumerate(chords):
        t0 = b_idx * bar
        add_chord_strings(stage, t0, bar * 0.98, voicing[:4], vel=0.70, bus="pad", gain=0.32, seed_base=40000 + b_idx * 40)

        # Joyful rhythmic spiccato cello/viola bounce keeps victory triumphant & alive (not organ-y!)
        bounce_steps = [0.0, 0.5, 1.0, 1.5, 2.0, 2.5, 3.0, 3.5]
        for s_idx, b_off in enumerate(bounce_steps):
            acc = 0.88 if s_idx in (0, 3, 6) else 0.56
            l, r = synth_string_note(n2hz(voicing[1 + (s_idx % 3)]), beat * 0.36, vel=acc, section="cellos", articulation="spiccato", seed=40500 + b_idx * 8 + s_idx)
            stage.add("lead", t0 + b_off * beat, l, r, gain=0.40)

        # Sparkling concert harp arpeggios
        arp = [voicing[1], voicing[2], voicing[3], voicing[4], voicing[3], voicing[4], voicing[2], voicing[4]]
        for s_idx, hn in enumerate(arp):
            l, r = synth_harp_note(n2hz(hn) * 2.0, dur_s=1.9, vel=0.58, pan=-0.42 + 0.12 * s_idx, style="harp", seed=41000 + b_idx * 12 + s_idx)
            stage.add("pad", t0 + s_idx * beat * 0.5, l, r, gain=0.44)

    # Radiant D Major harp glissandos!
    gliss_dmaj = ["D3", "E3", "F#3", "A3", "B3", "C#4", "D4", "E4", "F#4", "A4", "B4", "D5", "F#5", "A5"]
    for g_bar in (3.5, 11.5, 15.25):
        for idx, gn in enumerate(gliss_dmaj):
            l, r = synth_harp_note(n2hz(gn), dur_s=2.1, vel=0.72, pan=-0.4 + 0.06 * idx, style="harp", seed=41500 + int(g_bar * 10) + idx)
            stage.add("lead", g_bar * bar + idx * 0.052, l, r, gain=0.54)

    # --- 2. Heroic Trumpet & Horn Fanfare (Crisp Rhythmic Triplets & Dotted Heroic Motifs!) ---
    victory_melody = [
        # Bars 0-3: Immediate Star-Wars / LOTR-style Radiant Fanfare!
        (0.0, 0.75, "D5", 1.00, "staccato"), (0.75, 0.25, "D5", 0.92, "staccato"), (1.0, 0.5, "E5", 0.96, "staccato"), (1.5, 0.5, "F#5", 0.98, "staccato"), (2.0, 2.0, "A5", 1.00, "heroic"),
        (4.0, 1.5, "G5", 0.96, "heroic"), (5.5, 0.5, "F#5", 0.94, "staccato"), (6.0, 2.0, "E5", 0.98, "heroic"),
        (8.0, 2.25, "F#5", 0.98, "heroic"), (10.25, 0.75, "D5", 0.92, "staccato"), (11.0, 1.0, "F#5", 0.96, "heroic"),
        (12.0, 2.0, "G5", 0.98, "heroic"), (14.0, 1.8, "E5", 1.00, "heroic"),
        # Bars 4-11: Soaring Glorious Anthem!
        (16.0, 2.5, "F#5", 1.00, "heroic"), (18.5, 0.75, "G5", 0.96, "staccato"), (19.25, 0.75, "A5", 1.00, "staccato"),
        (20.0, 2.5, "B5", 1.00, "heroic"), (22.5, 1.5, "G5", 0.96, "heroic"),
        (24.0, 2.5, "A5", 1.00, "heroic"), (26.5, 1.5, "E5", 0.94, "heroic"),
        (28.0, 2.75, "F#5", 0.98, "heroic"), (30.75, 0.5, "D5", 0.92, "staccato"), (31.25, 0.75, "E5", 0.96, "staccato"),
        (32.0, 2.0, "G5", 1.00, "heroic"), (34.0, 2.0, "B5", 1.00, "heroic"),
        (36.0, 2.5, "A5", 1.00, "heroic"), (38.5, 1.5, "F#5", 0.96, "heroic"),
        (40.0, 2.5, "G5", 0.98, "heroic"), (42.5, 1.5, "E5", 0.94, "heroic"),
        (44.0, 3.4, "A5", 1.00, "heroic"),
        # Bars 12-15: Grand Triumphant Resolution!
        (48.0, 2.5, "F#5", 0.98, "heroic"), (50.5, 1.5, "D5", 0.94, "heroic"),
        (52.0, 2.5, "G5", 1.00, "heroic"), (54.5, 1.5, "B5", 1.00, "heroic"),
        (56.0, 1.75, "A5", 1.00, "heroic"), (57.75, 0.75, "G5", 0.96, "staccato"), (58.5, 1.5, "E5", 0.98, "heroic"),
        (60.0, 3.4, "D5", 1.00, "heroic"),
    ]
    for b_pos, b_dur, mn, vel, artic in victory_melody:
        hl, hr = synth_brass_note(n2hz(mn) * 0.5, b_dur * beat, vel=vel, kind="horn", articulation=artic, seed=42000 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, hl, hr, gain=0.76)
        tl, tr = synth_brass_note(n2hz(mn), b_dur * beat, vel=vel * 0.92, kind="trumpet", articulation=artic, seed=42200 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, tl, tr, gain=0.64)
        vl, vr = synth_string_note(n2hz(mn), b_dur * beat, vel=vel * 0.86, section="violins", articulation="marcato" if artic == "staccato" else "legato", seed=42400 + int(b_pos * 10))
        stage.add("lead", b_pos * beat, vl, vr, gain=0.46)

    # Punchy triumphant low-brass fifths on key bar downbeats
    for b_idx in (0, 2, 4, 6, 8, 10, 12, 14, 15):
        l, r = synth_brass_note(n2hz(chords[b_idx][0]) * 2.0, beat * 1.4, vel=0.88, kind="low_brass", articulation="staccato", seed=42800 + b_idx)
        stage.add("pad", b_idx * bar, l, r, gain=0.56)

    # --- 3. Joyful Cathedral Choir (Breathing on Major Swell Phrases!) ---
    for b_idx, (root, voicing) in enumerate(chords):
        # Leave small breath on bar 3 & 11 pick-ups so choir swells majestically instead of droning!
        dur_c = bar * (0.82 if b_idx in (3, 11, 15) else 0.98)
        vel_c = 0.82 if b_idx < 4 else 0.96
        add_choir_chord(stage, b_idx * bar, dur_c, voicing[2:5], vel=vel_c, vowel="ah", gain=0.38, seed_base=43000 + b_idx * 40)

    # --- 4. Celebratory Military March Percussion, Bells & Crashes! ---
    t_low = synth_taiko_hit(vel=1.0, pitch_hz=54.0, ensemble=True, seed=44001)
    t_mid = synth_taiko_hit(vel=1.0, pitch_hz=66.0, ensemble=True, seed=44002)
    sn_m = synth_snare_hit(vel=1.0, pan=0.16, tight=True, seed=44003)
    sn_l = synth_snare_hit(vel=1.0, pan=-0.16, tight=True, seed=44004)

    for b_idx, (root, _) in enumerate(chords):
        t0 = b_idx * bar
        root_hz = max(62.0, n2hz(root) * 2.0 if n2hz(root) < 62 else n2hz(root))
        for b_off, vel_h, hit in [(0.0, 0.96, t_low), (1.5, 0.64, t_mid), (2.0, 0.80, t_low), (3.0, 0.72, t_mid), (3.5, 0.70, t_mid)]:
            stage.add("perc", t0 + b_off * beat, hit[0], hit[1], gain=0.80 * vel_h)
        for b_off, vel_t in [(0.0, 0.94), (2.0, 0.74)]:
            tl, tr = synth_timpani_hit(root_hz, vel=vel_t, pan=-0.16, seed=44500 + b_idx * 4 + int(b_off))
            stage.add("perc", t0 + b_off * beat, tl, tr, gain=0.76)
        # Celebratory triumphant military snare march!
        for idx_s, (b_off, vel_s) in enumerate([(0.5, 0.38), (1.0, 0.78), (2.5, 0.50), (3.0, 0.82), (3.75, 0.64)]):
            sn = sn_m if idx_s % 2 == 0 else sn_l
            stage.add("perc", t0 + b_off * beat, sn[0], sn[1], gain=0.68 * vel_s)

    for c_bar, bell_n in [(0, "D4"), (4, "D5"), (8, "G4"), (12, "B4"), (15, "D5")]:
        cl, cr = synth_gong_or_cymbal("crash", vel=0.94, dur_s=3.2, seed=45000 + c_bar)
        stage.add("choir", c_bar * bar, cl, cr, gain=0.74)
        bl, br = synth_tubular_bell(n2hz(bell_n), dur_s=3.8, vel=0.84, pan=0.22 if c_bar % 4 == 0 else -0.22, seed=45100 + c_bar)
        stage.add("choir", c_bar * bar, bl, br, gain=0.68)

    gl, gr = synth_gong_or_cymbal("gong", vel=0.92, dur_s=4.2, seed=45200)
    stage.add("choir", 0.0, gl, gr, gain=0.68)
    add_timpani_roll(stage, 15.2 * bar, bar * 0.78, n2hz("A2"), start_vel=0.35, end_vel=0.98, gain=0.80, seed_base=45300)
    add_snare_roll(stage, 15.4 * bar, bar * 0.56, start_vel=0.26, end_vel=0.90, gain=0.66, seed_base=45400)

    return stage.render_master(perc_wet=0.20, lead_wet=0.34, pad_wet=0.44, choir_wet=0.56, target_rms=0.21, ceiling=0.92, duck_depth=0.20)


# ---------------------------------------------------------------------------
# Tracks 5-7: SILKY, WARM, NON-CLASHING ATMOSPHERIC AMBIENT SOUNDSCAPES
# Warm pink/brown noise slopes + zero harsh hiss/clanks -> blends smoothly
# underneath ANY music track without harmonic clash!
# ---------------------------------------------------------------------------

def _seamless_colored_noise(n: int, low_hz: float, high_hz: float, slope: float, seed: int) -> np.ndarray:
    """Seamless circular colored noise (slope=1.0 pink, 1.5 warm breeze, 2.0 deep velvet brown)."""
    rng = np.random.default_rng(seed)
    raw = rng.standard_normal(n).astype(np.float32)
    freqs = np.fft.rfftfreq(n, d=1.0 / RATE)
    spec = np.fft.rfft(raw)
    tilt = 1.0 / np.maximum(freqs, 20.0) ** (slope * 0.5)
    resp = tilt * hp_response(freqs, low_hz, 2.5) * lp_response(freqs, high_hz, 3.0)
    out = np.fft.irfft(spec * resp, n=n).astype(np.float32)
    rms = math.sqrt(float(np.mean(out * out)) + 1e-12)
    return out / np.float32(rms)


def _finalize_ambient(mix_l: np.ndarray, mix_r: np.ndarray, target_rms: float = 0.085, lp_hz: float = 2800.0) -> tuple[np.ndarray, np.ndarray]:
    """Gentle silky mastering for ambient beds: warm HF rolloff, zero hiss, gentle dynamics."""
    n = mix_l.shape[0]
    freqs = np.fft.rfftfreq(n, d=1.0 / RATE)
    eq = hp_response(freqs, 32.0, 2.0) * lp_response(freqs, lp_hz, 2.0)
    out_l = np.fft.irfft(np.fft.rfft(mix_l) * eq, n=n).astype(np.float64)
    out_r = np.fft.irfft(np.fft.rfft(mix_r) * eq, n=n).astype(np.float64)
    rms = math.sqrt(0.5 * float(np.mean(out_l * out_l + out_r * out_r))) + 1e-9
    gain = target_rms / rms
    out_l *= gain
    out_r *= gain
    out_l = np.tanh(out_l * 1.4) / 1.4
    out_r = np.tanh(out_r * 1.4) / 1.4
    return np.clip(out_l, -0.55, 0.55).astype(np.float32), np.clip(out_r, -0.55, 0.55).astype(np.float32)


def compose_ambient_hearthline() -> tuple[np.ndarray, np.ndarray]:
    """The Long Garden Breeze — Velvety warm meadow wind & delicate starlight sparkle (zero harsh hiss!)."""
    dur_s = 24.0
    n = int(dur_s * RATE)
    t = np.arange(n, dtype=np.float32) / np.float32(RATE)
    rng = np.random.default_rng(505)

    # Velvety low-mid garden breeze (warm 1/f^1.6 wind — silky, never surf/static!)
    breeze_l = _seamless_colored_noise(n, 75.0, 420.0, slope=1.6, seed=5051)
    breeze_r = _seamless_colored_noise(n, 75.0, 420.0, slope=1.6, seed=5052)
    air_l = _seamless_colored_noise(n, 320.0, 1050.0, slope=1.5, seed=5053)
    air_r = _seamless_colored_noise(n, 320.0, 1050.0, slope=1.5, seed=5054)

    swell_a = (0.62 + 0.38 * np.sin(2.0 * math.pi * (1.0 / dur_s) * t)).astype(np.float32)
    swell_b = (0.55 + 0.45 * np.sin(2.0 * math.pi * (2.0 / dur_s) * t + 1.1)).astype(np.float32)
    pan_drift = (0.50 + 0.28 * np.sin(2.0 * math.pi * (1.0 / dur_s) * t + 0.5)).astype(np.float32)

    out_l = breeze_l * swell_a * np.float32(0.75) + air_l * swell_b * pan_drift * np.float32(0.20)
    out_r = breeze_r * swell_a * np.float32(0.75) + air_r * swell_b * (np.float32(1.0) - pan_drift) * np.float32(0.20)

    # Sparse, gentle crystalline starlight wind-chime glints (soft pure sines, silky airy shimmer)
    for i in range(12):
        pos = int(rng.uniform(0.0, dur_s) * RATE)
        f_glint = rng.uniform(1850.0, 3400.0)
        gn = int(2.2 * RATE)
        gt = np.arange(gn, dtype=np.float32) / np.float32(RATE)
        g_sig = np.sin(np.float32(2.0 * math.pi * f_glint) * gt) * np.sin(np.float32(math.pi) * gt / np.float32(2.2)) ** 2 * np.float32(0.045)
        mix_circular(out_l, out_r, pos, g_sig, gain=1.0, pan=float(rng.uniform(-0.78, 0.78)))

    ir_l, ir_r = build_concert_hall_ir(decay_s=2.4, brightness=0.80, seed=5059)
    wet_l, wet_r = circular_convolve_stereo(out_l, out_r, ir_l, ir_r)
    return _finalize_ambient(out_l * np.float32(0.65) + wet_l * np.float32(0.45), out_r * np.float32(0.65) + wet_r * np.float32(0.45), target_rms=0.085, lp_hz=2600.0)


def compose_ambient_ember() -> tuple[np.ndarray, np.ndarray]:
    """The Living Biosphere (Choir) — Deep warm volcanic hearth breath & subtle dry fireplace embers."""
    dur_s = 24.0
    n = int(dur_s * RATE)
    t = np.arange(n, dtype=np.float32) / np.float32(RATE)
    rng = np.random.default_rng(606)

    # Deep, cozy, warm subterranean earth breath (velvet brown noise 40-180 Hz)
    earth_l = _seamless_colored_noise(n, 40.0, 185.0, slope=2.0, seed=6061)
    earth_r = _seamless_colored_noise(n, 40.0, 185.0, slope=2.0, seed=6062)
    warmth_l = _seamless_colored_noise(n, 170.0, 560.0, slope=1.8, seed=6063)
    warmth_r = _seamless_colored_noise(n, 170.0, 560.0, slope=1.8, seed=6064)

    breath = (0.64 + 0.36 * np.sin(2.0 * math.pi * (2.0 / dur_s) * t)).astype(np.float32)
    glow = (0.58 + 0.42 * np.sin(2.0 * math.pi * (3.0 / dur_s) * t + 0.9)).astype(np.float32)

    bed_l = earth_l * breath * np.float32(0.80) + warmth_l * glow * np.float32(0.24)
    bed_r = earth_r * breath * np.float32(0.80) + warmth_r * glow * np.float32(0.24)

    ir_l, ir_r = build_concert_hall_ir(decay_s=2.0, brightness=0.65, seed=6069)
    wet_l, wet_r = circular_convolve_stereo(bed_l, bed_r, ir_l, ir_r)
    mix_l = bed_l * np.float32(0.68) + wet_l * np.float32(0.42)
    mix_r = bed_r * np.float32(0.68) + wet_r * np.float32(0.42)

    # Subtle, DRY, intimate fireplace ember ticks (added AFTER reverb so zero metallic hall clank!)
    for i in range(42):
        pos = int(rng.uniform(0.0, dur_s) * RATE)
        cn = int(0.018 * RATE)
        ct = np.arange(cn, dtype=np.float32) / np.float32(RATE)
        pop = rng.standard_normal(cn).astype(np.float32)
        pop = fft_filter_1d(pop, lambda f: hp_response(f, 700.0, 2) * lp_response(f, 2400.0, 2))
        p_sig = pop * np.exp(-ct / np.float32(rng.uniform(0.0020, 0.0055))) * np.float32(rng.uniform(0.06, 0.16))
        mix_circular(mix_l, mix_r, pos, p_sig, gain=1.0, pan=float(rng.uniform(-0.75, 0.75)))

    return _finalize_ambient(mix_l, mix_r, target_rms=0.085, lp_hz=2200.0)


def compose_ambient_margin() -> tuple[np.ndarray, np.ndarray]:
    """The Astral Margins (Unwritten) — Velvet deep-space drift & gossamer ethereal glass wisps."""
    dur_s = 24.0
    n = int(dur_s * RATE)
    t = np.arange(n, dtype=np.float32) / np.float32(RATE)
    rng = np.random.default_rng(707)

    # Weightless cosmic velvet (deep warm air 65-420 Hz + soft airy breath 380-1150 Hz)
    void_l = _seamless_colored_noise(n, 65.0, 380.0, slope=1.8, seed=7071)
    void_r = _seamless_colored_noise(n, 65.0, 380.0, slope=1.8, seed=7072)
    ether_l = _seamless_colored_noise(n, 350.0, 1100.0, slope=1.7, seed=7073)
    ether_r = _seamless_colored_noise(n, 350.0, 1100.0, slope=1.7, seed=7074)

    tide_l = (0.60 + 0.40 * np.sin(2.0 * math.pi * (2.0 / dur_s) * t)).astype(np.float32)
    tide_r = (0.60 + 0.40 * np.sin(2.0 * math.pi * (2.0 / dur_s) * t + math.pi * 0.65)).astype(np.float32)
    out_l = void_l * tide_l * np.float32(0.72) + ether_l * tide_r * np.float32(0.22)
    out_r = void_r * tide_r * np.float32(0.72) + ether_r * tide_l * np.float32(0.22)

    # Delicate ethereal glass-harmonica wisps (pure slow swelling sine pairs, dreamy & silky!)
    for i in range(14):
        pos = int(rng.uniform(0.0, dur_s) * RATE)
        wn = int(2.8 * RATE)
        wt = np.arange(wn, dtype=np.float32) / np.float32(RATE)
        f_w = rng.uniform(1150.0, 2600.0)
        env_w = (np.sin(np.float32(math.pi) * wt / np.float32(2.8)) ** 2) * np.float32(0.055)
        w_sig = (np.float32(0.7) * np.sin(np.float32(2.0 * math.pi * f_w) * wt) + np.float32(0.3) * np.sin(np.float32(2.0 * math.pi * f_w * 1.003) * wt)) * env_w
        mix_circular(out_l, out_r, pos, w_sig, gain=1.0, pan=float(rng.uniform(-0.85, 0.85)))

    ir_l, ir_r = build_concert_hall_ir(decay_s=3.2, brightness=0.88, seed=7079)
    wet_l, wet_r = circular_convolve_stereo(out_l, out_r, ir_l, ir_r)
    return _finalize_ambient(out_l * np.float32(0.52) + wet_l * np.float32(0.58), out_r * np.float32(0.52) + wet_r * np.float32(0.58), target_rms=0.085, lp_hz=2800.0)


# ---------------------------------------------------------------------------
# WAV writing & manifest integration
# ---------------------------------------------------------------------------

TRACK_BUILDERS = {
    "menu_theme": compose_menu_theme,
    "battle_theme": compose_battle_theme,
    "campaign_theme": compose_campaign_theme,
    "victory_theme": compose_victory_theme,
    "ambient_hearthline": compose_ambient_hearthline,
    "ambient_ember": compose_ambient_ember,
    "ambient_margin": compose_ambient_margin,
}


def write_stereo_wav(path: Path, sig_l: np.ndarray, sig_r: np.ndarray) -> bytes:
    path.parent.mkdir(parents=True, exist_ok=True)
    n = min(sig_l.shape[0], sig_r.shape[0])
    interleaved = np.empty(n * 2, dtype=np.int16)
    interleaved[0::2] = np.clip(np.rint(sig_l[:n] * 32767.0), -32768, 32767).astype(np.int16)
    interleaved[1::2] = np.clip(np.rint(sig_r[:n] * 32767.0), -32768, 32767).astype(np.int16)
    with wave.open(str(path), "wb") as handle:
        handle.setnchannels(CHANNELS)
        handle.setsampwidth(BITS // 8)
        handle.setframerate(RATE)
        handle.writeframes(interleaved.tobytes())
    return path.read_bytes()


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def build_music_assets(data_root: Path, tracks: list[str] | None = None) -> list[dict]:
    """Generate epic music & ambient WAVs under data_root/assets/audio/music/ and return manifest entries."""
    selected = tracks if tracks else sorted(TRACK_BUILDERS.keys())
    entries: list[dict] = []
    for name in sorted(selected):
        builder = TRACK_BUILDERS[name]
        sig_l, sig_r = builder()
        path = data_root / "assets" / "audio" / "music" / f"{name}.wav"
        raw = write_stereo_wav(path, sig_l, sig_r)
        dur = round(sig_l.shape[0] / RATE, 4)
        rms = math.sqrt(0.5 * float(np.mean(sig_l.astype(np.float64) ** 2 + sig_r.astype(np.float64) ** 2)))
        peak = max(float(np.max(np.abs(sig_l))), float(np.max(np.abs(sig_r))))
        print(f"  rendered {name}.wav: {dur:.2f}s stereo {RATE}Hz ({len(raw) / 1048576:.2f} MB) rms={20*math.log10(max(rms,1e-9)):.1f}dB peak={20*math.log10(max(peak,1e-9)):.1f}dB", flush=True)
        entries.append({
            "id": name,
            "kind": "music",
            "file": f"audio/music/{name}.wav",
            "durationSeconds": dur,
            "sampleRate": RATE,
            "channels": CHANNELS,
            "bits": BITS,
            "loop": True,
            "sha256": sha256_bytes(raw),
        })
    return entries


def update_manifest_music(data_root: Path, music_entries: list[dict]) -> None:
    manifest_path = data_root / "assets" / "manifest.json"
    if not manifest_path.exists():
        return
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    by_id = {e["id"]: e for e in music_entries}
    existing = manifest.get("audio", [])
    updated = []
    seen = set()
    for entry in existing:
        eid = entry.get("id")
        if eid in by_id:
            updated.append(by_id[eid])
            seen.add(eid)
        else:
            updated.append(entry)
    for eid in sorted(by_id):
        if eid not in seen:
            updated.append(by_id[eid])
    manifest["audio"] = updated
    manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--data", default=str(Path(__file__).resolve().parent.parent / "data"), help="Data root (default: ../data)")
    parser.add_argument("--tracks", nargs="*", choices=sorted(TRACK_BUILDERS.keys()), help="Optional subset of tracks to generate")
    parser.add_argument("--no-manifest", action="store_true", help="Do not update manifest.json")
    args = parser.parse_args()
    data_root = Path(args.data).resolve()
    entries = build_music_assets(data_root, tracks=args.tracks)
    if not args.no_manifest:
        update_manifest_music(data_root, entries)
        print(f"updated manifest audio entries: {len(entries)} tracks")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

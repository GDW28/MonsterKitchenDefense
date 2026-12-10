"""
몬스터 키친 디펜스 임시 효과음/배경음악 합성기(외부 음원 없이 직접 만든다).

사용법 (프로젝트 루트에서):
    python Tools/ArtGen/audio.py          # 전부
    python Tools/ArtGen/audio.py sfx      # 효과음만
    python Tools/ArtGen/audio.py music    # 배경음악만

Assets/_Project/Audio/SFX/*.wav, Assets/_Project/Audio/Music/*.wav 로 저장한다.
같은 이름으로 실제 음원을 덮어쓰면 게임이 그대로 새 소리를 쓴다.
"""
import os
import sys
import wave

import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', '_Project', 'Audio')
SR = 44100
rng = np.random.default_rng(7)


# ---------------------------------------------------------------- 기본 도구

def t_axis(seconds):
    return np.arange(int(SR * seconds)) / SR


def env(n, attack=0.005, release=0.1, hold=None, curve=3.0):
    """attack 후 지수 감쇠하는 엔벨로프."""
    total = n / SR
    t = np.arange(n) / SR
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    if hold is None:
        d = np.exp(-curve * np.clip(t - attack, 0, None) / max(total - attack, 1e-4))
    else:
        d = np.where(t < attack + hold, 1.0, np.exp(-curve * (t - attack - hold) / max(release, 1e-4)))
    fade = np.clip((total - t) / 0.004, 0, 1)
    return a * d * fade


def sine(freq, seconds, phase=0.0):
    t = t_axis(seconds)
    if callable(freq):
        f = freq(t)
        ph = 2 * np.pi * np.cumsum(f) / SR
        return np.sin(ph + phase)
    return np.sin(2 * np.pi * freq * t + phase)


def square(freq, seconds, duty=0.5):
    t = t_axis(seconds)
    f = freq(t) if callable(freq) else np.full_like(t, freq)
    ph = np.cumsum(f) / SR
    return np.where((ph % 1.0) < duty, 1.0, -1.0) * 0.6


def tri(freq, seconds):
    t = t_axis(seconds)
    f = freq(t) if callable(freq) else np.full_like(t, freq)
    ph = np.cumsum(f) / SR
    return 2 * np.abs(2 * (ph % 1.0) - 1) - 1


def saw(freq, seconds):
    t = t_axis(seconds)
    f = freq(t) if callable(freq) else np.full_like(t, freq)
    ph = np.cumsum(f) / SR
    return 2 * (ph % 1.0) - 1


def noise(seconds):
    return rng.uniform(-1, 1, int(SR * seconds))


def lowpass(x, cutoff):
    """1차 저역 통과(간단한 필터)."""
    from scipy.signal import lfilter
    rc = 1.0 / (2 * np.pi * cutoff)
    alpha = (1 / SR) / (rc + 1 / SR)
    return lfilter([alpha], [1, alpha - 1], x)


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += p
    return out


def concat(*parts):
    return np.concatenate(parts)


def silence(seconds):
    return np.zeros(int(SR * seconds))


def note(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def normalize(x, peak=0.9):
    m = np.max(np.abs(x)) or 1.0
    return x / m * peak


def save(path, x, peak=0.9):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = (normalize(x, peak) * 32767).astype(np.int16)
    with wave.open(path, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


# ---------------------------------------------------------------- 효과음

def blip(f0, f1, seconds, shape=sine, volume=1.0):
    x = shape(lambda t: f0 + (f1 - f0) * (t / seconds), seconds)
    return x * env(len(x), 0.003, curve=4) * volume


def sfx_library():
    s = {}
    s['ui_click'] = blip(900, 1300, 0.06, tri) * 0.6
    s['pickup'] = mix(blip(520, 980, 0.09, sine), blip(1040, 1500, 0.07, sine) * 0.4)
    s['place'] = mix(blip(260, 140, 0.09, sine), lowpass(noise(0.05), 1500) * env(int(SR * 0.05), 0.001) * 0.5)
    chop = mix(highpass(noise(0.05), 2500) * env(int(SR * 0.05), 0.001, curve=8), blip(1800, 900, 0.03, tri) * 0.4)
    s['chop'] = chop
    s['chop_done'] = concat(blip(700, 700, 0.06, tri), blip(1050, 1050, 0.12, tri))
    sizzle = lowpass(highpass(noise(0.6), 3000), 9000)
    crackle = np.zeros_like(sizzle)
    for i in rng.integers(0, len(crackle) - 200, 40):
        crackle[i:i + 120] += rng.uniform(0.5, 1) * np.exp(-np.arange(120) / 20)
    s['sizzle'] = (sizzle * 0.6 + crackle * 0.5) * env(len(sizzle), 0.05, hold=0.4, release=0.15)
    bubbles = np.zeros(int(SR * 0.7))
    for start in rng.integers(0, len(bubbles) - 4000, 7):
        b = blip(rng.uniform(300, 600), rng.uniform(700, 1100), 0.08, sine) * 0.6
        bubbles[start:start + len(b)] += b
    s['bubble'] = bubbles
    s['cook_done'] = mix(blip(1320, 1320, 0.35, sine), blip(1980, 1980, 0.3, sine) * 0.5)
    beep = blip(1500, 1500, 0.09, square) * 0.5
    s['burn_warning'] = concat(beep, silence(0.06), beep)
    s['burnt'] = mix(blip(400, 120, 0.5, saw) * 0.5, lowpass(noise(0.5), 800) * env(int(SR * 0.5), 0.01) * 0.6)
    chime = mix(*[blip(note(m), note(m), 0.5, sine) * (0.9 - i * 0.2) for i, m in enumerate((84, 88, 91))])
    s['deliver'] = concat(blip(note(79), note(79), 0.07, tri) * 0.6, chime)
    s['deliver_rush'] = concat(blip(note(79), note(79), 0.06, tri) * 0.6, chime, mix(*[blip(note(m), note(m), 0.4, sine) for m in (91, 96)]))
    s['trash'] = lowpass(noise(0.3), 1200) * env(int(SR * 0.3), 0.02, curve=5)
    whoosh = lowpass(noise(0.6), 2000) * np.sin(np.linspace(0, np.pi, int(SR * 0.6))) ** 2
    s['portal'] = mix(whoosh, blip(300, 1200, 0.6, sine) * 0.3)
    s['summon'] = concat(blip(600, 1400, 0.12, tri) * 0.7, mix(*[blip(note(m), note(m), 0.25, sine) * 0.6 for m in (84, 91)]))
    s['evolve'] = concat(*[blip(note(m), note(m) * 1.01, 0.09, tri) * 0.7 for m in (72, 76, 79, 84, 88)],
                         mix(*[blip(note(m), note(m), 0.6, sine) * 0.5 for m in (84, 88, 91, 96)]))
    s['shoot_fire'] = mix(lowpass(noise(0.18), 3000) * env(int(SR * 0.18), 0.005, curve=5), blip(500, 200, 0.15, saw) * 0.3)
    s['shoot_water'] = blip(1200, 500, 0.1, sine) * 0.8
    s['shoot_leaf'] = highpass(noise(0.12), 4000) * env(int(SR * 0.12), 0.02, curve=6) * 0.7
    s['hit'] = mix(blip(220, 90, 0.08, sine), lowpass(noise(0.05), 2500) * env(int(SR * 0.05), 0.001) * 0.4)
    s['hit_strong'] = mix(blip(320, 90, 0.12, square) * 0.5, blip(1600, 1600, 0.08, tri) * 0.3)
    s['enemy_die'] = mix(blip(700, 1600, 0.08, sine), lowpass(noise(0.15), 3000) * env(int(SR * 0.15), 0.002) * 0.5)
    s['explosion'] = mix(lowpass(noise(0.5), 900) * env(int(SR * 0.5), 0.003, curve=4), blip(120, 40, 0.4, sine) * 0.6)
    s['slow'] = blip(900, 400, 0.25, sine) * 0.6
    s['root'] = mix(lowpass(noise(0.25), 1500) * env(int(SR * 0.25), 0.01), blip(200, 150, 0.25, saw) * 0.3)
    s['restaurant_hit'] = mix(blip(160, 50, 0.35, square) * 0.6, lowpass(noise(0.3), 1200) * env(int(SR * 0.3), 0.002) * 0.7)
    horn = mix(saw(note(55), 0.7) * 0.5, saw(note(62), 0.7) * 0.4, saw(note(67), 0.7) * 0.3)
    s['wave_start'] = lowpass(horn, 2500) * env(int(SR * 0.7), 0.04, hold=0.4, release=0.2)
    siren = sine(lambda t: 700 + 300 * np.sin(2 * np.pi * 2.2 * t), 1.4)
    s['rush_alarm'] = (siren * 0.6 + square(lambda t: 700 + 300 * np.sin(2 * np.pi * 2.2 * t), 1.4) * 0.2) * env(int(SR * 1.4), 0.02, hold=1.1, release=0.25)
    roar = lowpass(saw(lambda t: 70 + 20 * np.sin(2 * np.pi * 6 * t) - 25 * t, 1.6) + noise(1.6) * 0.6, 600)
    s['boss_roar'] = roar * env(int(SR * 1.6), 0.15, hold=0.8, release=0.6)
    s['wave_clear'] = concat(*[blip(note(m), note(m), 0.1, tri) * 0.7 for m in (72, 76, 79)], blip(note(84), note(84), 0.45, tri) * 0.8)
    fan = []
    for m, d in ((72, 0.14), (72, 0.14), (72, 0.14), (79, 0.45), (77, 0.14), (79, 0.6)):
        fan.append(mix(blip(note(m), note(m), d, square) * 0.5, blip(note(m - 12), note(m - 12), d, tri) * 0.5))
    s['victory'] = concat(*fan, mix(*[blip(note(m), note(m), 1.0, sine) * 0.4 for m in (72, 76, 79, 84)]))
    sad = [blip(note(m), note(m) * 0.97, d, saw) * 0.5 for m, d in ((67, 0.35), (66, 0.35), (65, 0.35), (64, 1.0))]
    s['defeat'] = lowpass(concat(*sad), 1800)
    s['chat'] = mix(blip(1200, 1600, 0.05, sine) * 0.6, blip(1800, 1800, 0.05, sine) * 0.3)
    s['skill_focus'] = concat(blip(700, 1400, 0.1, tri) * 0.7, mix(*[blip(note(m), note(m), 0.35, sine) * 0.5 for m in (88, 92, 95)]))
    s['skill_rally'] = mix(lowpass(mix(saw(note(60), 0.5) * 0.5, saw(note(67), 0.5) * 0.4), 2200) * env(int(SR * 0.5), 0.02, hold=0.25, release=0.2),
                           drum_kick() * 0.6, highpass(noise(0.3), 3000) * env(int(SR * 0.3), 0.005, curve=6) * 0.3)
    s['join'] = concat(blip(note(76), note(76), 0.08, tri), blip(note(83), note(83), 0.18, tri))
    s['error'] = concat(blip(300, 300, 0.08, square) * 0.4, silence(0.03), blip(220, 220, 0.12, square) * 0.4)
    return s


# ---------------------------------------------------------------- 배경음악(짧은 반복곡)

def drum_kick():
    return blip(140, 45, 0.18, sine) * 1.0


def drum_snare():
    return mix(highpass(noise(0.14), 1500) * env(int(SR * 0.14), 0.001, curve=6) * 0.6, blip(220, 180, 0.08, tri) * 0.3)


def drum_hat():
    return highpass(noise(0.04), 6000) * env(int(SR * 0.04), 0.001, curve=8) * 0.35


def place(track, sample, at):
    i = int(at * SR)
    end = min(len(track), i + len(sample))
    track[i:end] += sample[:end - i]


def song(bpm, bars, progression, melody, lead_shape=square, bass_shape=tri, swing=0.0, drums=True, pad=True, lead_volume=0.35):
    beat = 60 / bpm
    length = bars * 4 * beat
    track = np.zeros(int(SR * length) + SR)
    # 화음(패드)과 베이스
    for bar in range(bars):
        root, quality = progression[bar % len(progression)]
        chord = [root, root + (3 if quality == 'm' else 4), root + 7]
        start = bar * 4 * beat
        if pad:
            p = mix(*[tri(note(m + 12), 4 * beat) * 0.12 for m in chord])
            p = lowpass(p, 2200) * env(len(p), 0.08, hold=4 * beat - 0.3, release=0.2)
            place(track, p, start)
        for k in range(4):
            b = bass_shape(note(root - 12 if k % 2 == 0 else root - 12 + 7), beat * 0.9) * 0.35
            b *= env(len(b), 0.005, curve=3)
            place(track, b, start + k * beat)
        if drums:
            for k in range(4):
                t0 = start + k * beat
                if k in (0, 2):
                    place(track, drum_kick(), t0)
                else:
                    place(track, drum_snare(), t0)
                place(track, drum_hat(), t0 + beat * (0.5 + swing))
                place(track, drum_hat(), t0)
    # 멜로디: (박 위치, 길이(박), midi)
    for (pos, dur, m) in melody:
        if m is None:
            continue
        n = lead_shape(note(m), dur * beat * 0.95) * lead_volume
        n *= env(len(n), 0.01, hold=dur * beat * 0.6, release=dur * beat * 0.3)
        place(track, n, pos * beat)
    track = track[:int(SR * length)]
    # 이어 붙일 때 끊김이 없도록 끝을 살짝 줄인다.
    fade = int(SR * 0.02)
    track[:fade] *= np.linspace(0, 1, fade)
    track[-fade:] *= np.linspace(1, 0, fade)
    return track


def melody_from(phrases, bar_beats=4):
    """phrases: 마디마다 [(길이, midi or None), ...]"""
    out = []
    pos = 0.0
    for bar in phrases:
        for dur, m in bar:
            out.append((pos, dur, m))
            pos += dur
    return out


def music_library():
    C, D, E, F, G, A, B = 60, 62, 64, 65, 67, 69, 71
    menu_prog = [(F - 12 + 12, ''), (G, ''), (E, 'm'), (A, 'm')]
    menu_mel = melody_from([
        [(1, 72), (1, 74), (2, 76)], [(1, 74), (1, 72), (2, 71)], [(1, 72), (1, 71), (1, 67), (1, 64)], [(3, 69), (1, None)],
        [(1, 72), (1, 74), (1, 76), (1, 79)], [(2, 77), (1, 76), (1, 74)], [(1, 76), (1, 72), (1, 71), (1, 67)], [(3, 69), (1, None)],
    ])
    game_prog = [(C, ''), (A, 'm'), (F, ''), (G, '')]
    game_mel = melody_from([
        [(0.5, 76), (0.5, 79), (1, 81), (0.5, 79), (0.5, 76), (1, 74)], [(0.5, 72), (0.5, 74), (1, 76), (1, 72), (1, None)],
        [(0.5, 77), (0.5, 76), (1, 74), (0.5, 72), (0.5, 74), (1, 77)], [(1, 79), (1, 76), (1, 74), (1, None)],
        [(0.5, 76), (0.5, 79), (1, 84), (0.5, 83), (0.5, 81), (1, 79)], [(0.5, 76), (0.5, 77), (1, 79), (1, 76), (1, None)],
        [(0.5, 77), (0.5, 79), (1, 81), (0.5, 79), (0.5, 77), (1, 74)], [(2, 72), (2, None)],
    ])
    rush_prog = [(A - 12, 'm'), (F - 12, ''), (G - 12, ''), (E - 12, '')]
    rush_mel = melody_from([
        [(0.5, 69), (0.5, 72), (0.5, 76), (0.5, 72), (0.5, 69), (0.5, 72), (1, 76)], [(0.5, 77), (0.5, 76), (0.5, 74), (0.5, 72), (2, 74)],
        [(0.5, 67), (0.5, 71), (0.5, 74), (0.5, 71), (0.5, 67), (0.5, 71), (1, 74)], [(0.5, 76), (0.5, 75), (0.5, 76), (0.5, 79), (2, 76)],
    ] * 2)
    return {
        'music_menu': song(92, 16, menu_prog, menu_mel + [(p + 32, d, m) for (p, d, m) in menu_mel], lead_shape=tri, drums=False, lead_volume=0.45),
        'music_game': song(118, 16, game_prog, game_mel + [(p + 32, d, m) for (p, d, m) in game_mel], lead_shape=square, swing=0.08, lead_volume=0.28),
        'music_rush': song(150, 16, rush_prog, rush_mel + [(p + 32, d, m) for (p, d, m) in rush_mel], lead_shape=square, lead_volume=0.3),
    }


def main(groups):
    if 'sfx' in groups:
        for name, data in sfx_library().items():
            save(os.path.join(OUT, 'SFX', name + '.wav'), data, 0.85)
        print('generated sfx')
    if 'music' in groups:
        for name, data in music_library().items():
            save(os.path.join(OUT, 'Music', name + '.wav'), data, 0.7)
        print('generated music')


if __name__ == '__main__':
    main(sys.argv[1:] or ['sfx', 'music'])

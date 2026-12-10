#!/usr/bin/env python3
"""
몬스터 키친 디펜스 시연 영상 편집기.

게임을 -mkd-autotest demo -mkd-record <폴더> 로 녹화하면(호스트 = 요리사 A, 참가자 = 요리사 B)
폴더마다 화면 사진(000000.jpg …), frames.txt(번호·시각·맵·단계), beats.txt(장면 표시), meta.txt가 생긴다.
이 도구는 두 녹화를 시각에 맞춰 나란히 놓고, 장면 표시를 기준으로 잘라 붙인 뒤
한국어 자막·장면 제목·배경 음악(게임 음악)을 넣어 1920x1080 mp4로 만든다.

사용법 (프로젝트 루트에서):
    python Tools/DemoVideo/make_demo.py <녹화 폴더> <출력.mp4>
    python Tools/DemoVideo/make_demo.py <녹화 폴더> <출력.mp4> --beats            # 장면 표시와 편집 길이만 출력
    python Tools/DemoVideo/make_demo.py <녹화 폴더> <출력.mp4> --stills 3,40,95   # 출력 영상의 그 시각 화면을 PNG로

녹화 폴더 구조: <녹화 폴더>/host, <녹화 폴더>/client. 녹화 방법은 README의 '시연 영상' 참고.
편집(어느 장면을 어떤 배치로, 어떤 자막과 함께)은 아래 build_edit()에 있다.
"""
import argparse
import bisect
import functools
import os
import shutil
import subprocess
import sys
import time
import wave
from multiprocessing import Pool
from pathlib import Path

# numpy의 행렬 계산 라이브러리는 CPU 코어 수만큼 스레드용 메모리를 미리 잡는다(24코어에서 프로세스마다 약 0.7GB).
# 이 편집기는 큰 행렬 계산을 하지 않고 프로세스를 여러 개 띄우므로 1개로 묶는다. numpy를 불러오기 전에 정해야 한다.
for _name in ('OPENBLAS_NUM_THREADS', 'OMP_NUM_THREADS', 'MKL_NUM_THREADS'):
    os.environ.setdefault(_name, '1')

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / 'Assets' / '_Project'
FONT_BOLD = str(PROJECT / 'Art' / 'Fonts' / 'Paperlogy-Bold.ttf')
FONT_MEDIUM = str(PROJECT / 'Art' / 'Fonts' / 'Paperlogy-Medium.ttf')
MUSIC = PROJECT / 'Audio' / 'Music'

W, H, FPS = 1920, 1080, 30
MORPH = 0.7   # 같은 순간에서 화면 배치만 바뀔 때 화면이 움직이는 시간(초)
FADE = 0.45   # 장면이 끊길 때 겹쳐 바뀌는 시간(초)

BG_TOP, BG_BOTTOM = (30, 23, 46), (50, 37, 70)
CREAM = (255, 246, 226)
MUTED = (192, 182, 218)
GOLD = (255, 204, 102)
INK = (44, 32, 56)
COLORS = {'A': (74, 143, 231), 'B': (232, 82, 74)}  # 게임 속 요리사 색(Palette.PlayerA·PlayerB)과 같게
NAMES = {'A': '요리사 A', 'B': '요리사 B'}
PLACES = {'D': '필드', 'K': '주방', 'T': '이동 중'}
ROLES = {'A': '필드 · 소환 · 강화 · 스킬', 'B': '주방 · 요리 · 납품 · 지원'}
CHAPTERS = {1: '로비', 2: '정비 시간', 3: '웨이브 1', 4: '웨이브 2', 5: '빨리 감기', 6: '보스 웨이브', 7: '승리'}

# 화면 배치: 각 요리사 화면의 자리(x, y, 너비, 높이)와 이름표 자리(x, y, 글자 크기).
# duo = 두 화면을 나란히, A/B = 그 요리사 화면을 크게(다른 요리사는 왼쪽 아래 작은 화면).
LAYOUTS = {
    'duo': {'focus': 0.0, 'sub_y': 868, 'top': 'B',
            'A': {'rect': (16, 150, 944, 531), 'label': (16, 96, 26)},
            'B': {'rect': (960, 150, 944, 531), 'label': (960, 96, 26)}},
    'A': {'focus': 1.0, 'sub_y': 980, 'top': 'A',
          'A': {'rect': (368, 16, 1536, 864), 'label': (24, 110, 28)},
          'B': {'rect': (16, 642, 336, 189), 'label': (16, 598, 20)}},
    'B': {'focus': 1.0, 'sub_y': 980, 'top': 'B',
          'B': {'rect': (368, 16, 1536, 864), 'label': (24, 110, 28)},
          'A': {'rect': (16, 642, 336, 189), 'label': (16, 598, 20)}},
}

# 개인 정보 가리기: 호스트 로비 화면의 '호스트 주소'(이 PC의 네트워크 주소)를 모자이크로 가린다. 좌표는 1600x900 화면 기준.
PRIVATE_REGIONS = {'A': [('Lobby', (466, 256, 988, 338))]}
PHASE_PLACES = {'Lobby': '로비', 'GameOver': '결과'}


# ---------------------------------------------------------------- 편집

class Scene:
    kind = 'scene'

    def __init__(self, chapter, layout, start, end, speed=1.0):
        self.chapter, self.layout, self.start, self.end, self.speed = chapter, layout, start, end, speed
        self.duration = max(0.0, (end - start) / speed)

    def src(self, local):
        return self.start + local * self.speed


class Card:
    kind = 'card'

    def __init__(self, name, duration):
        self.name, self.duration = name, duration


class Sub:
    def __init__(self, start, end, text, note=None, who=None):
        self.start, self.end, self.text, self.note, self.who = start, end, text, note, who


def build_edit(b):
    """b(이름, 더할 초, n번째) → 녹화 시각(초). 장면 목록과 자막 목록을 돌려준다.
    중요한 순간(강화·진화 등)은 화면 배치가 바뀌는 0.7초 안에 오지 않도록 장면 시작을 그 순간보다 1초 이상 앞에 둔다."""
    scenes = [
        Card('title', 5.0),
        # 1 로비
        Scene(1, 'duo', b('lobby', -0.3), b('start', 1.2)),
        # 2 정비 시간: A 소환 → B 꼬치(크게) → A 강화(크게) → 둘 다 바로 시작
        Scene(2, 'duo', b('start', 1.2), b('b1_chop', -0.3)),
        Scene(2, 'B', b('b1_chop', -0.3), b('b1_deliver', 0.2)),
        Scene(2, 'A', b('b1_deliver', 0.2), b('a_upgrade', 2.0)),
        Scene(2, 'duo', b('a_upgrade', 2.0), b('a_evolve', -1.3)),
        # 3 웨이브 1: A 진화·스킬(크게) → B 샐러드(크게)
        Scene(3, 'A', b('a_evolve', -1.3), b('a_rally', 2.4)),
        Scene(3, 'B', b('a_rally', 2.4), b('clear1', 0.0)),
        # 4 웨이브 2: B 샐러드 납품 → A 풀 몬스터 소환·강화, B 포털로 필드에 와서 함께 막기(뒷부분은 빨리)
        Scene(4, 'B', b('clear1', 0.0), b('b2_deliver', 1.2)),
        Scene(4, 'duo', b('b2_deliver', 1.2), b('a_focus2', 3.0)),
        Scene(4, 'duo', b('a_focus2', 3.0), b('b_rally', -1.5), speed=2.5),
        Scene(4, 'duo', b('b_rally', -1.5), b('b_rally', 4.0)),
        Scene(4, 'duo', b('b_rally', 4.0), b('clear2', -1.5), speed=3.0),
        Scene(4, 'duo', b('clear2', -1.5), b('clear2', 1.8)),
        # 5 빨리 감기
        Scene(5, 'duo', b('clear2', 1.8), b('wave20', 0.0), speed=3.0),
        # 6 보스 웨이브: 졸개(빨리) → 보스 등장 → B 수프(크게) → A 강화(크게) → 보스전(빨리)
        Scene(6, 'duo', b('wave20', 0.0), b('boss', -1.5), speed=2.5),
        Scene(6, 'duo', b('boss', -1.5), b('boss', 5.5)),
        Scene(6, 'B', b('boss', 5.5), b('a_boss_upgrade', -1.2), speed=1.5),
        Scene(6, 'A', b('a_boss_upgrade', -1.2), b('a_boss_upgrade', 3.0)),
        Scene(6, 'duo', b('a_boss_upgrade', 3.0), b('boss_down', 2.5), speed=2.5),
        # 7 승리
        Scene(7, 'duo', b('boss_down', 2.5), b('result', -0.4), speed=3.0),
        Scene(7, 'duo', b('result', -0.4), b('result', 7.0)),
        Card('end', 5.5),
    ]
    boss_mid = (b('a_boss_upgrade', 3.0) + b('boss_down', -0.3)) / 2
    subs = [
        Sub(b('lobby'), b('ready', -0.2), '호스트가 방을 만들고, 친구는 호스트 주소로 참가해요',
            '※ 이 영상은 한 PC에서 게임 두 개를 띄워 녹화했어요'),
        Sub(b('ready', -0.2), b('start', 1.2), '두 사람 모두 준비하면 게임 시작!'),
        Sub(b('start', 1.2), b('a_select'), 'A는 필드, B는 주방에서 시작해요', '몬스터는 음식으로 소환하고, 음식은 주방에서 만들어요'),
        Sub(b('a_select'), b('b1_chop', -0.3), '빈 칸을 골라 음식 1개로 불 몬스터를 소환', who='A'),
        Sub(b('b1_chop', -0.3), b('b1_grill'), '고기를 꺼내 도마에서 손질하고', 'A가 채팅으로 불 음식을 부탁했어요', who='B'),
        Sub(b('b1_grill'), b('b1_cooked', 0.4), '화로에 4초 구우면 매운 꼬치 완성!', who='B'),
        Sub(b('b1_cooked', 0.4), b('b1_deliver', 0.6), '납품대에 올리면 불 음식 +1', '아래 음식 재고가 바로 늘어요', who='B'),
        Sub(b('b1_deliver', 0.6), b('a_upgrade', 2.0), 'B가 보낸 음식으로 몬스터를 Lv.2로 강화', who='A'),
        Sub(b('a_upgrade', 2.0), b('wave1', -0.3), "둘 다 '바로 시작'을 누르면 웨이브가 바로 시작돼요"),
        Sub(b('wave1', -0.3), b('a_evolve', -1.3), '다음 웨이브는 물 적! 상성이 좋은 풀 음식을 미리 부탁해요', who='A'),
        Sub(b('a_evolve', -1.3), b('a_evolve', -0.1), '동굴에서 나온 적들이 식당을 향해 와요'),
        Sub(b('a_evolve', -0.1), b('a_focus', -0.2), 'Lv.3이 되면 진화! 모습도 공격도 강해져요', '불 → 풀 → 물 → 불: 화살표 방향으로 2배 피해', who='A'),
        Sub(b('a_focus', -0.2), b('a_rally', -0.2), 'Q 응원하기: 고른 몬스터의 공격력 2배', who='A'),
        Sub(b('a_rally', -0.2), b('a_rally', 2.4), 'E 다 같이 힘내!: 주변 몬스터의 공격 속도 +50%', who='A'),
        Sub(b('a_rally', 2.4), b('clear1', -0.3), '채소를 손질해 접시에 2개 담으면', '부탁받은 풀 음식, 새싹 샐러드', who='B'),
        Sub(b('clear1', -0.3), b('b2_plate2', -0.5), '웨이브 1 클리어!', '그동안 B는 샐러드를 계속 만들어요'),
        Sub(b('b2_plate2', -0.5), b('b2_deliver', 1.2), '새싹 샐러드 완성! 납품하면 풀 음식 +1', who='B'),
        Sub(b('b2_deliver', 1.2), b('b_portal', -1.0), '받은 풀 음식으로 풀 몬스터를 소환하고 Lv.2로', '풀은 물에게 2배 피해', who='A'),
        Sub(b('b_portal', -1.0), b('wave2', 0.5), '포털을 타고 필드로 도우러 가요', '주방과 필드는 포털로 오가요', who='B'),
        Sub(b('wave2', 0.5), b('b_rally', -0.3), '두 화면이 실시간으로 똑같이 움직여요', '호스트가 게임을 진행하고, 참가자 화면이 그대로 따라가요'),
        Sub(b('b_rally', -0.3), b('clear2', -0.5), "B도 필드에서 '다 같이 힘내!'로 함께 막아요", 'A는 상성이 좋은 풀 몬스터를 응원(Q)', who='B'),
        Sub(b('clear2', -0.5), b('clear2', 1.8), '웨이브 2 클리어!'),
        Sub(b('clear2', 1.8), b('wave20'), '※ 시연용: 음식을 채워 방어선을 완성하고 마지막 웨이브로 건너뛰어요',
            '실제 게임에서는 웨이브마다 요리해서 모아요'),
        Sub(b('wave20'), b('boss', -1.5), '마지막 웨이브 20! 졸개들이 먼저 몰려와요'),
        Sub(b('boss', -1.5), b('boss', 5.5), "보스 '대식가 킹' 등장! 싸우는 동안 속성이 계속 바뀌어요",
            '※ 시연 시간을 줄이려고 보스 체력을 30%로 낮췄어요'),
        Sub(b('boss', 5.5), b('a_boss_upgrade', -1.2), '보스전 중에도 주방에서 물 음식(해물 수프)을 끓여 보내요', who='B'),
        Sub(b('a_boss_upgrade', -1.2), b('a_boss_upgrade', 3.0), 'B가 보낸 수프로 물 몬스터를 Lv.5로!', who='A'),
        Sub(b('a_boss_upgrade', 3.0), boss_mid, '보스의 지금 속성에 강한 몬스터가 2배 피해를 줘요', '위쪽 보스 체력바에 지금 속성과 다음 속성이 보여요'),
        Sub(boss_mid, b('boss_down', -0.3), '두 요리사의 협동으로 보스를 몰아붙여요', 'A는 응원하기(Q)를, B는 주방에서 계속 요리'),
        Sub(b('boss_down', -0.3), b('boss_down', 2.5), '보스 처치!'),
        Sub(b('result', -0.4), b('result', 7.0), '승리! 결과 화면에서 두 사람의 기록을 확인해요'),
    ]
    return scenes, subs


# ---------------------------------------------------------------- 녹화 읽기

class Track:
    def __init__(self, folder):
        self.folder = Path(folder)
        meta = {}
        for line in (self.folder / 'meta.txt').read_text(encoding='utf-8').splitlines():
            if ' ' in line:
                key, value = line.split(' ', 1)
                meta[key] = value.strip()
        self.frequency = int(meta['frequency'])
        self.flip = meta.get('uvStartsAtTop', 'True') == 'True'
        rows = []
        for line in (self.folder / 'frames.txt').read_text(encoding='utf-8').splitlines():
            parts = line.split()
            if len(parts) >= 4 and (self.folder / f'{int(parts[0]):06d}.jpg').exists():
                rows.append((int(parts[1]), int(parts[0]), parts[2], parts[3]))
        rows.sort()
        self.ticks = [r[0] for r in rows]
        self.index = [r[1] for r in rows]
        self.place = [r[2] for r in rows]
        self.phase = [r[3] for r in rows]
        self.beats = []
        beats = self.folder / 'beats.txt'
        if beats.exists():
            for line in beats.read_text(encoding='utf-8').splitlines():
                parts = line.split(' ', 1)
                if len(parts) == 2:
                    self.beats.append((int(parts[0]), parts[1].strip()))
        self.shift = 0  # 다른 녹화와 시각을 맞추기 위해 더하는 값(틱)

    def at(self, tick):
        return max(0, bisect.bisect_right(self.ticks, tick - self.shift) - 1)


class Timeline:
    def __init__(self, take):
        self.tracks = {'A': Track(Path(take) / 'host'), 'B': Track(Path(take) / 'client')}
        host, client = self.tracks['A'], self.tracks['B']
        self.frequency = host.frequency
        # 두 녹화가 같은 시계를 쓰지 않았으면(예전 녹화) 함께 본 사건(웨이브 시작)으로 맞춘다.
        hb, cb = dict((n, t) for t, n in host.beats), dict((n, t) for t, n in client.beats)
        common = [hb[n] - cb[n] for n in ('wave1', 'wave2', 'wave20') if n in hb and n in cb]
        if common:
            offset = sorted(common)[len(common) // 2]
            if abs(offset) > 0.5 * self.frequency:
                client.shift = offset
                client.beats = [(t + offset, n) for t, n in client.beats]
        self.t0 = host.ticks[0]
        self.beats = {}
        for track in (host, client):
            for tick, name in track.beats:
                self.beats.setdefault(name, []).append(self.sec(tick))
        self.scenes, self.subs = build_edit(self.beat)
        # 녹화마다 장면 사이 간격이 달라 아주 짧은(또는 거꾸로 된) 장면이 생기면 빼고, 그 자리는 다음 장면이 이어받는다.
        kept = []
        for item in self.scenes:
            if item.kind == 'scene' and kept and kept[-1].kind == 'scene' and item.duration < 0.4:
                continue
            if item.kind == 'scene' and kept and kept[-1].kind == 'scene' and abs(kept[-1].end - item.start) < 1.0:
                item.start = kept[-1].end
                item.duration = max(0.0, (item.end - item.start) / item.speed)
            kept.append(item)
        self.scenes = kept
        self.starts = []
        total = 0.0
        for item in self.scenes:
            self.starts.append(total)
            total += item.duration
        self.total = total

    def sec(self, tick):
        return (tick - self.t0) / self.frequency

    def tick(self, seconds):
        return self.t0 + seconds * self.frequency

    def beat(self, name, offset=0.0, n=0):
        if name not in self.beats:
            raise KeyError(f"장면 표시 '{name}'이(가) 녹화에 없어요. 있는 표시: {', '.join(sorted(self.beats))}")
        times = sorted(self.beats[name])
        return times[min(n, len(times) - 1)] + offset

    def locate(self, t):
        k = max(0, bisect.bisect_right(self.starts, t) - 1)
        return k, t - self.starts[k]


TL = None


def init_worker(take):
    global TL
    TL = Timeline(take)


# ---------------------------------------------------------------- 그리기 도우미

@functools.lru_cache(maxsize=24)
def font(bold, size):
    return ImageFont.truetype(FONT_BOLD if bold else FONT_MEDIUM, int(size))


@functools.lru_cache(maxsize=1)
def background():
    grad = np.linspace(0, 1, H, dtype=np.float32)[:, None, None]
    top, bottom = np.array(BG_TOP, np.float32), np.array(BG_BOTTOM, np.float32)
    # 가운데가 조금 밝은 은은한 빛
    gy = np.exp(-((np.arange(H, dtype=np.float32) - H * 0.35) / (H * 0.6)) ** 2)[:, None]
    gx = np.exp(-((np.arange(W, dtype=np.float32) - W * 0.5) / (W * 0.55)) ** 2)[None, :]
    img = (top * (1 - grad) + bottom * grad) + (gy * gx)[..., None] * 16
    return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), 'RGB')


@functools.lru_cache(maxsize=32)
def rounded_mask(w, h, r):
    big = Image.new('L', (w * 3, h * 3), 0)
    ImageDraw.Draw(big).rounded_rectangle((0, 0, w * 3 - 1, h * 3 - 1), radius=r * 3, fill=255)
    return big.resize((w, h), Image.LANCZOS)


def rgba(color, alpha):
    return tuple(color[:3]) + (max(0, min(255, int(round(255 * alpha)))),)


def ease(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def lerp(a, b, k):
    return a + (b - a) * k


def mix_layouts(first, second, k):
    out = {'focus': lerp(first['focus'], second['focus'], k), 'sub_y': lerp(first['sub_y'], second['sub_y'], k),
           'top': second['top']}
    for who in ('A', 'B'):
        out[who] = {key: tuple(lerp(x, y, k) for x, y in zip(first[who][key], second[who][key])) for key in ('rect', 'label')}
    return out


def frame_image(who, src, size):
    track = TL.tracks[who]
    i = track.at(TL.tick(src))
    img = Image.open(track.folder / f'{track.index[i]:06d}.jpg')
    w, h = size
    img.draft('RGB', (w, h))
    img = img.convert('RGB')
    if track.flip:
        img = img.transpose(Image.FLIP_TOP_BOTTOM)
    for phase, box in PRIVATE_REGIONS.get(who, []):
        if track.phase[i] == phase:
            sx, sy = img.width / 1600, img.height / 900
            region = tuple(int(v * (sx if n % 2 == 0 else sy)) for n, v in enumerate(box))
            patch = img.crop(region)
            small = patch.resize((max(1, patch.width // 26), max(1, patch.height // 26)), Image.BILINEAR)
            img.paste(small.resize(patch.size, Image.NEAREST).filter(ImageFilter.GaussianBlur(5 * sx)), region[:2])
    if img.size != (w, h):
        img = img.resize((w, h), Image.LANCZOS)
    return img, track.place[i], track.phase[i]


def text_width(text, fnt):
    return fnt.getlength(text)


def draw_pill(d, x, y, text_parts, height, fill, alpha=1.0, pad=None):
    """text_parts = [(글자, 굵게?, 색)], 왼쪽 위 (x, y)에 둥근 이름표를 그리고 오른쪽 끝 x를 돌려준다."""
    size = round(height * 0.56)
    pad = pad if pad is not None else height * 0.42
    widths = [text_width(t, font(bold, size)) for t, bold, _ in text_parts]
    right = x + pad * 2 + sum(widths)
    d.rounded_rectangle((x, y, right, y + height), radius=height / 2, fill=rgba(fill, alpha * (fill[3] / 255 if len(fill) > 3 else 1)))
    cx = x + pad
    for (t, bold, color), width in zip(text_parts, widths):
        d.text((cx, y + height / 2), t, font=font(bold, size), fill=rgba(color, alpha), anchor='lm')
        cx += width
    return right


# ---------------------------------------------------------------- 장면 그리기

def draw_view(canvas, d, who, src, rect):
    x, y, w, h = (int(round(v)) for v in rect)
    if w < 16 or h < 9:
        return '-', '-'
    img, place, phase = frame_image(who, src, (w, h))
    r = 16 if w > 600 else 10
    d.rounded_rectangle((x + 5, y + 9, x + w + 5, y + h + 9), radius=r, fill=(0, 0, 0, 80))
    canvas.paste(img, (x, y), rounded_mask(w, h, r))
    d.rounded_rectangle((x - 3, y - 3, x + w + 2, y + h + 2), radius=r + 3, outline=COLORS[who], width=4 if w > 600 else 3)
    return place, phase


def draw_label(d, who, place, phase, label):
    x, y, size = label
    height = size * 1.75
    parts = [(NAMES[who], True, CREAM)]
    text = PHASE_PLACES.get(phase) or PLACES.get(place)
    if text:
        parts.append(('  ·  ' + text, False, (255, 255, 255)))
    draw_pill(d, x, y, parts, height, COLORS[who])


def draw_chapter(d, chapter, speed):
    x, y, height = 24, 26, 58
    d.rounded_rectangle((x, y, x + height, y + height), radius=height / 2, fill=GOLD)
    d.text((x + height / 2, y + height / 2 + 1), str(chapter), font=font(True, 32), fill=INK, anchor='mm')
    name = CHAPTERS[chapter]
    right = x + height + 14 + text_width(name, font(True, 32)) + 22
    d.rounded_rectangle((x, y, right, y + height), radius=height / 2, outline=GOLD, width=3)
    d.text((x + height + 14, y + height / 2), name, font=font(True, 32), fill=CREAM, anchor='lm')
    if speed > 1.01:
        label = f'▶▶ {speed:g}배속'
        bx = right + 14
        bw = text_width(label, font(True, 24)) + 32
        d.rounded_rectangle((bx, y + 8, bx + bw, y + height - 8), radius=(height - 16) / 2, fill=(255, 255, 255, 235))
        d.text((bx + bw / 2, y + height / 2), label, font=font(True, 24), fill=INK, anchor='mm')


def draw_header(d, alpha):
    if alpha <= 0.01:
        return
    text = '몬스터 키친 디펜스  ·  2인 협동 플레이 시연'
    d.text((W - 28, 55), text, font=font(False, 28), fill=rgba(MUTED, alpha), anchor='rm')


def draw_side(d, alpha):
    if alpha <= 0.01:
        return
    y = 196
    for who in ('A', 'B'):
        d.ellipse((24, y + 6, 44, y + 26), fill=rgba(COLORS[who], alpha))
        d.text((56, y + 16), NAMES[who], font=font(True, 26), fill=rgba(COLORS[who], alpha), anchor='lm')
        d.text((24, y + 52), ROLES[who], font=font(False, 21), fill=rgba(MUTED, alpha), anchor='lm')
        y += 96
    d.text((24, 440), '몬스터 키친 디펜스', font=font(True, 28), fill=rgba(CREAM, alpha * 0.9), anchor='lm')
    d.text((24, 476), '2인 협동 플레이 시연', font=font(False, 21), fill=rgba(MUTED, alpha), anchor='lm')


def draw_subtitle(d, src, center_y):
    active = [s for s in TL.subs if s.start <= src < s.end]
    if not active:
        return
    sub = active[-1]
    alpha = ease(min(1.0, (src - sub.start) / 0.25, (sub.end - src) / 0.25))
    if alpha <= 0.01:
        return
    main_font, note_font = font(True, 48), font(False, 32)
    who_height = 50
    who_width = (text_width(NAMES[sub.who], font(True, 27)) + 42 + 18) if sub.who else 0
    main_width = who_width + text_width(sub.text, main_font)
    note_width = text_width(sub.note, note_font) if sub.note else 0
    width = max(main_width, note_width) + 76
    height = 92 + (50 if sub.note else 0)
    top = center_y - height / 2
    d.rounded_rectangle((W / 2 - width / 2, top, W / 2 + width / 2, top + height), radius=26, fill=(14, 10, 24, int(185 * alpha)))
    line_y = top + 46
    x = W / 2 - main_width / 2
    if sub.who:
        x = draw_pill(d, x, line_y - who_height / 2, [(NAMES[sub.who], True, CREAM)], who_height, COLORS[sub.who], alpha, pad=21) + 18
    d.text((x, line_y), sub.text, font=main_font, fill=rgba(CREAM, alpha), anchor='lm')
    if sub.note:
        d.text((W / 2, line_y + 54), sub.note, font=note_font, fill=rgba(GOLD, alpha), anchor='mm')


def render_scene(scene, local, layout):
    src = scene.src(local)
    canvas = background().copy()
    d = ImageDraw.Draw(canvas, 'RGBA')
    focus = layout['focus']
    draw_header(d, 1 - focus)
    draw_side(d, focus)
    order = ['A', 'B'] if layout['top'] == 'B' else ['B', 'A']
    states = {}
    for who in order:
        states[who] = draw_view(canvas, d, who, src, layout[who]['rect'])
    for who in order:
        draw_label(d, who, *states[who], layout[who]['label'])
    draw_chapter(d, scene.chapter, scene.speed)
    draw_subtitle(d, src, layout['sub_y'])
    return canvas


@functools.lru_cache(maxsize=2)
def card_background(name):
    if name == 'title':
        src, who = TL.beat('a_rally', 0.5), 'A'
    else:
        src, who = TL.beat('result', 2.5), 'A'
    img, _, _ = frame_image(who, src, (1600, 900))
    img = img.resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(10))
    dark = Image.new('RGB', (W, H), (16, 10, 26))
    return Image.blend(img, dark, 0.62)


def render_card(card, local):
    canvas = card_background(card.name).copy()
    d = ImageDraw.Draw(canvas, 'RGBA')
    appear = ease(local / 0.8)
    if card.name == 'title':
        d.text((W / 2, 372), '몬스터 키친 디펜스', font=font(True, 124), fill=rgba(CREAM, appear), anchor='mm')
        d.text((W / 2, 500), '2인 온라인 협동 플레이 시연', font=font(False, 52), fill=rgba(GOLD, appear), anchor='mm')
        chips = ease((local - 0.6) / 0.8)
        y = 618
        widths = []
        parts = {who: [(NAMES[who], True, CREAM), ('   ' + ROLES[who], False, (255, 255, 255))] for who in ('A', 'B')}
        for who in ('A', 'B'):
            size = 64 * 0.56
            widths.append(sum(text_width(t, font(bold, size)) for t, bold, _ in parts[who]) + 64 * 0.42 * 2)
        x = W / 2 - (sum(widths) + 36) / 2
        for who, width in zip(('A', 'B'), widths):
            draw_pill(d, x, y, parts[who], 64, COLORS[who], chips)
            x += width + 36
        d.text((W / 2, 760), '두 요리사가 한 명은 필드를, 한 명은 주방을 맡아 몬스터에게서 식당을 지켜요',
               font=font(False, 32), fill=rgba(MUTED, chips), anchor='mm')
    else:
        d.text((W / 2, 420), '함께 요리하고, 함께 지켜요!', font=font(True, 96), fill=rgba(CREAM, appear), anchor='mm')
        d.text((W / 2, 540), '몬스터 키친 디펜스', font=font(False, 50), fill=rgba(GOLD, appear), anchor='mm')
        later = ease((local - 0.5) / 0.8)
        d.text((W / 2, 640), 'Unity 6  ·  Netcode for GameObjects  ·  2인 온라인 협동', font=font(False, 30),
               fill=rgba(MUTED, later), anchor='mm')
    return canvas


def render_item(k, local, layout=None):
    item = TL.scenes[k]
    if item.kind == 'card':
        return render_card(item, local)
    return render_scene(item, local, layout or LAYOUTS[item.layout])


def render(t):
    k, local = TL.locate(t)
    item = TL.scenes[k]
    prev = TL.scenes[k - 1] if k > 0 else None
    joined = (prev is not None and prev.kind == 'scene' and item.kind == 'scene' and abs(prev.end - item.start) < 0.06)
    if joined:
        layout = LAYOUTS[item.layout]
        if prev.layout != item.layout and local < MORPH:
            layout = mix_layouts(LAYOUTS[prev.layout], layout, ease(local / MORPH))
        img = render_item(k, local, layout)
    else:
        img = render_item(k, local)
        if prev is not None and local < FADE:
            img = Image.blend(render_item(k - 1, prev.duration + local), img, ease(local / FADE))
    black = Image.new('RGB', (W, H))
    if t < 0.8:
        img = Image.blend(black, img, ease(t / 0.8))
    if t > TL.total - 1.4:
        img = Image.blend(black, img, ease((TL.total - t) / 1.4))
    return img


def render_bytes(i):
    return render(i / FPS).tobytes()


# ---------------------------------------------------------------- 음악

def load_music(name):
    with wave.open(str(MUSIC / f'{name}.wav')) as w:
        channels, width, rate = w.getnchannels(), w.getsampwidth(), w.getframerate()
        data = np.frombuffer(w.readframes(w.getnframes()), dtype='<i2' if width == 2 else np.uint8)
    data = data.astype(np.float32)
    data = data / 32768.0 if width == 2 else (data - 128) / 128.0
    return data.reshape(-1, channels).mean(axis=1), rate


def build_music(path, timeline):
    """장면 묶음마다 게임 음악을 이어 붙인다: 처음·로비·끝 = 메뉴 음악, 게임 = 게임 음악, 보스 = 러시 음악."""
    spans, current = [], None
    for item, start in zip(timeline.scenes, timeline.starts):
        if item.kind == 'card':
            name = 'music_menu'
        else:
            name = 'music_menu' if item.chapter in (1, 7) else 'music_rush' if item.chapter == 6 else 'music_game'
        if current and current[2] == name:
            current[1] = start + item.duration
        else:
            current = [start, start + item.duration, name]
            spans.append(current)
    rate = 44100
    total = int(timeline.total * rate)
    out = np.zeros(total, np.float32)
    cross = int(1.6 * rate)
    for start, end, name in spans:
        data, rate = load_music(name)
        a = max(0, int(start * rate) - cross // 2)
        b = min(total, int(end * rate) + cross // 2)
        piece = np.tile(data, (b - a) // len(data) + 2)[:b - a].copy()
        if a > 0:
            piece[:cross] *= np.linspace(0, 1, cross)
        if b < total:
            piece[-cross:] *= np.linspace(1, 0, cross)
        out[a:b] += piece
    fade_in, fade_out = int(1.0 * rate), int(2.8 * rate)
    out[:fade_in] *= np.linspace(0, 1, fade_in)
    out[-fade_out:] *= np.linspace(1, 0, fade_out)
    out = np.clip(out * 0.6, -1, 1)
    with wave.open(str(path), 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((out * 32767).astype('<i2').tobytes())


# ---------------------------------------------------------------- 실행

def ffmpeg_path():
    found = shutil.which('ffmpeg')
    if found:
        return found
    import imageio_ffmpeg  # pip install imageio-ffmpeg
    return imageio_ffmpeg.get_ffmpeg_exe()


def check_glyphs():
    try:
        from fontTools.ttLib import TTFont
    except ImportError:
        return
    texts = [s.text + (s.note or '') for s in TL.subs] + list(CHAPTERS.values()) + list(ROLES.values())
    for path in (FONT_BOLD, FONT_MEDIUM):
        cmap = TTFont(path).getBestCmap()
        missing = sorted({ch for text in texts for ch in text if ord(ch) not in cmap and not ch.isspace()})
        if missing:
            print(f'경고: {Path(path).name}에 없는 글자 {missing}', file=sys.stderr)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('take')
    parser.add_argument('output')
    parser.add_argument('--beats', action='store_true', help='장면 표시와 편집 길이만 출력')
    parser.add_argument('--stills', help='쉼표로 나눈 출력 시각(초)의 화면을 PNG로 저장')
    parser.add_argument('--crf', type=int, default=21)
    parser.add_argument('--workers', type=int, default=min(6, max(2, (os.cpu_count() or 4) - 4)))
    args = parser.parse_args()

    init_worker(args.take)
    check_glyphs()
    if args.beats:
        for name, times in sorted(TL.beats.items(), key=lambda kv: min(kv[1])):
            print(f'{min(times):8.2f}  {name}' + (f'  (x{len(times)})' if len(times) > 1 else ''))
        for item, start in zip(TL.scenes, TL.starts):
            what = item.name if item.kind == 'card' else f'{CHAPTERS[item.chapter]} {item.layout} {item.start:.1f}~{item.end:.1f} x{item.speed:g}'
            print(f'out {start:7.2f} +{item.duration:5.2f}  {what}')
        print(f'total {TL.total:.1f}s')
        return
    if args.stills:
        stem = Path(args.output).with_suffix('')
        for value in args.stills.split(','):
            path = f'{stem}_{float(value):06.2f}.png'
            render(float(value)).save(path)
            print(path)
        return

    output = Path(args.output)
    music = output.with_suffix('.music.wav')
    build_music(music, TL)
    count = int(TL.total * FPS)
    cmd = [ffmpeg_path(), '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS),
           '-i', '-', '-i', str(music), '-map', '0:v', '-map', '1:a', '-c:v', 'libx264', '-preset', 'slow',
           '-crf', str(args.crf), '-tune', 'animation', '-pix_fmt', 'yuv420p', '-c:a', 'aac', '-b:a', '160k',
           '-shortest', '-movflags', '+faststart', str(output)]
    started = time.time()
    encoder = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    batch = args.workers * 4  # 한 번에 이만큼만 그려 두고 넘긴다(그린 화면이 메모리에 쌓이지 않게).
    with Pool(args.workers, initializer=init_worker, initargs=(args.take,), maxtasksperchild=400) as pool:
        for first in range(0, count, batch):
            for data in pool.map(render_bytes, range(first, min(count, first + batch)), chunksize=2):
                encoder.stdin.write(data)
            if first // batch % 12 == 0:
                print(f'{first}/{count} frames, {time.time() - started:.0f}s', flush=True)
    encoder.stdin.close()
    encoder.wait()
    music.unlink(missing_ok=True)
    print(f'done: {output} ({output.stat().st_size / 1e6:.1f} MB, {TL.total:.1f}s) in {time.time() - started:.0f}s')


if __name__ == '__main__':
    main()

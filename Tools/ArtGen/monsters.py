"""
아군 몬스터(레벨 1~5마다 모습이 달라진다)와 적 먹보몽. shade.py의 입체 렌더러로 그린다.
Monsters 폴더(1유닛=128px, 기준점 = 아래에서 10%: 발바닥을 캔버스 높이의 90%에 둔다).

아군 성장 단계(기획서: 레벨 3에서 진화형으로 바뀐다)
- 불: 불꼬몽(Lv1 작은 불꽃 → Lv2 큰 불꽃·꼬리불) → 화산몽(Lv3 화산 돌 어깨·용암 → Lv4 돌 주먹 → Lv5 황금 뿔·불씨 오라)
- 물: 물방몽(Lv1 물방울 → Lv2 지느러미 귀·거품) → 해일몽(Lv3 파도 두건 → Lv4 조개 어깨·진주 → Lv5 물 왕관·물의 고리)
- 풀: 새싹몽(Lv1 새싹 → Lv2 꽃봉오리·잎 귀) → 덩굴몽(Lv3 잎 갈기·덩굴 → Lv4 꽃 피움·나무 갑옷 → Lv5 큰 꽃 왕관·가지 뿔)
"""
import math

import numpy as np

from shade import Fig, col, mix, cute_eye, smile, blush

SCALE = {1: 1.0, 2: 1.08, 3: 1.2, 4: 1.28, 5: 1.36}
CANVAS = {1: 176, 2: 176, 3: 224, 4: 224, 5: 224}

FIRE = dict(body='#FF8A3D', belly='#FFD9A6', feet='#D9612A', iris='#5A2614', outline='#3A1A1A')
FIRE_EVO = dict(body='#F4643A', belly='#FFC27A', feet='#B9452A', iris='#4A1A10', outline='#341414')
WATER = dict(body='#4FB3FF', belly='#D2F1FF', feet='#2F86D6', iris='#1C3C7A', outline='#14264A')
WATER_EVO = dict(body='#3A9CF2', belly='#C4ECFF', feet='#2470C2', iris='#162F66', outline='#102040')
GRASS = dict(body='#6BD36B', belly='#E4F9B6', feet='#3F9E4A', iris='#2C4A1C', outline='#16301A')
GRASS_EVO = dict(body='#4FBF5C', belly='#D8F5A6', feet='#2F8640', iris='#22401A', outline='#12281A')

ROCK = '#5E4040'
LAVA = '#FF8A1F'
LAVA_HOT = '#FFE07A'
GOLD = '#FFC93C'


# ---------------------------------------------------------------- 공용 조각

def leaf(f, cx, cy, length, width, angle):
    """양끝이 뾰족한 잎(angle: 0 = 위쪽, 라디안, 시계 방향)"""
    pts = []
    for i in range(41):
        t = i / 40
        x = math.sin(t * math.pi) * width / 2
        y = -t * length
        pts.append((x, y))
    for i in range(41):
        t = 1 - i / 40
        pts.append((-math.sin(t * math.pi) * width / 2 * 0.85, -t * length))
    ca, sa = math.cos(angle), math.sin(angle)
    return f.poly([(cx + x * ca - y * sa, cy + x * sa + y * ca) for x, y in pts])


def leaf_tip(cx, cy, length, angle, t=1.0):
    return cx + math.sin(angle) * length * t, cy - math.cos(angle) * length * t


def vein(f, cx, cy, length, angle, color, width=1.0):
    x1, y1 = leaf_tip(cx, cy, length, angle, 0.85)
    f.stroke([(cx, cy), (x1, y1)], width, color, width_end=width * 0.4)


def feet(f, cx, ground, k, color, spread=16):
    for sx in (-1, 1):
        f.part(f.ellipse(cx + sx * spread * k, ground - 6 * k, 11 * k, 7.5 * k), color, gloss=0.2)


def arms(f, cx, cy, rx, ry, k, color, raise_=0.0):
    for sx in (-1, 1):
        f.part(f.ellipse(cx + sx * rx * 0.98, cy + ry * (0.25 - raise_), 9 * k, 10.5 * k, rot=sx * (0.5 + raise_)), color)


def face(f, cx, cy, k, pal, brows=False, open_mouth=True, look=(0.0, 0.0)):
    for sx in (-1, 1):
        cute_eye(f, cx + sx * 14 * k, cy - 3 * k, 7 * k, iris=pal['iris'], look=look)
    if brows:
        for sx in (-1, 1):
            x = cx + sx * 14 * k
            f.stroke([(x - sx * 6 * k, cy - 12.5 * k), (x + sx * 5 * k, cy - 15 * k)], 2.6 * k, pal['outline'])
    for sx in (-1, 1):
        blush(f, cx + sx * 25 * k, cy + 8 * k, 6 * k, 3.5 * k)
    smile(f, cx, cy + 8 * k, 5 * k, color=pal['outline'], open_mouth=open_mouth, width=1.5 * k)


def body_part(f, cx, cy, rx, ry, pal, pear=0.06, top=0.0, decals=(), emissive=None, gloss=0.5):
    body = f.blob(cx, cy, rx, ry, pear=pear, top=top)
    belly = f.ellipse(cx, cy + ry * 0.38, rx * 0.6, ry * 0.48)
    f.part(body, pal['body'], decals=[(belly, pal['belly'], 1.0)] + list(decals), emissive=emissive, gloss=gloss)
    return body


def sparkles(f, cx, cy, radius, count, color, size, seed=1):
    rng = np.random.default_rng(seed)
    for i in range(count):
        a = i / count * math.tau + rng.random() * 0.6
        r = radius * (0.75 + rng.random() * 0.35)
        x, y = cx + math.cos(a) * r, cy + math.sin(a) * r * 0.8
        s = size * (0.6 + rng.random() * 0.6)
        star = f.poly([(x, y - s), (x + s * 0.3, y - s * 0.3), (x + s, y), (x + s * 0.3, y + s * 0.3),
                       (x, y + s), (x - s * 0.3, y + s * 0.3), (x - s, y), (x - s * 0.3, y - s * 0.3)])
        f.flat_glow(star, color, glow=1.2)


# ---------------------------------------------------------------- 불

def fire_flames(f, cx, base_y, k, size, hot=False):
    """머리 위 불꽃. size 1 = 세 갈래, 클수록 갈래가 늘고 커진다."""
    tongues = [(0, 15, 44, 2)]
    tongues += [(-13, 10, 28, -9), (13, 10, 28, 9)]
    if size >= 1.5:
        tongues += [(-24, 8, 20, -14), (24, 8, 20, 14)]
    if size >= 2.2:
        tongues += [(-7, 9, 34, -5), (7, 9, 34, 5)]
    shape = None
    for ox, r, h, lean in tongues:
        s = f.teardrop(cx + ox * k * size ** 0.35, base_y + abs(ox) * 0.3 * k, r * k * size ** 0.4, h * k * size ** 0.55, lean=lean * k)
        shape = s if shape is None else shape | s
    core = f.teardrop(cx, base_y + 4 * k, 8 * k * size ** 0.4, 26 * k * size ** 0.55, lean=1 * k)
    if hot:
        grad, core_col, line_col = ('#FFF6D0', '#FF7A1A'), '#FFFFFF', '#B2401A'
    else:
        grad, core_col, line_col = ('#FFD45A', '#FF5A1F'), '#FFF2B0', '#A3321A'
    f.part(shape, '#FF8A2A', gradient=grad, gloss=0, rim=0.0, glow=0.16, glow_col='#FF8A2A', line_col=line_col,
           emissive=[(core, core_col, 0.25)], ramp=0.8, cast=0.15)
    return shape


def lava_crack(f, pts, k, width=2.2):
    s = f.path(pts, width * k, width * 0.5 * k)
    return s


def ally_fire(level):
    k = SCALE[level]
    S = CANVAS[level]
    evo = level >= 3
    pal = FIRE_EVO if evo else FIRE
    f = Fig(S, S, outline=pal['outline'], outline_w=2.6)
    cx, G = S / 2, S * 0.9
    rx, ry = 40 * k, 35 * k
    cy = G - 6 * k - ry
    f.ground_shadow(cx, G - 2, 36 * k, 8 * k)
    if level == 5:
        f.aura(f.ellipse(cx, cy - 10 * k, rx * 1.3, ry * 1.6), '#FF7A2A', alpha=0.55, blur=7)

    # 뒤: 불꽃, 꼬리불, 황금 뿔
    flame_size = {1: 1.0, 2: 1.5, 3: 1.9, 4: 2.3, 5: 2.6}[level]
    fire_flames(f, cx, cy - ry * (0.62 if not evo else 0.5), k, flame_size, hot=level == 5)
    if level >= 2:
        tail = f.teardrop(cx + rx * 0.85, cy + ry * 0.35, 8 * k, 28 * k + level * 3 * k, lean=16 * k)
        f.part(tail, '#FF8A2A', gradient=('#FFD45A', '#FF5A1F'), gloss=0, rim=0, glow=0.3, ramp=0.8, line_col='#A3321A')

    feet(f, cx, G, k, ROCK if level >= 4 else pal['feet'])

    # 몸
    decals, emissive = [], []
    if evo:
        # 몸에 퍼진 용암 무늬
        cracks = (lava_crack(f, [(cx - rx * 0.55, cy + ry * 0.05), (cx - rx * 0.4, cy + ry * 0.3), (cx - rx * 0.5, cy + ry * 0.55)], k) |
                  lava_crack(f, [(cx + rx * 0.6, cy - ry * 0.1), (cx + rx * 0.45, cy + ry * 0.2), (cx + rx * 0.58, cy + ry * 0.45)], k))
        emissive.append((cracks, LAVA, 0.5))
    if level >= 2:
        for sx in (-1, 1):
            for j in range(3):
                emissive.append((f.ellipse(cx + sx * (21 + j * 3.2) * k, cy + (7 + (j % 2) * 2.5) * k, 1.2 * k, 1.2 * k), LAVA_HOT, 0.3))
    body = body_part(f, cx, cy, rx, ry, pal, decals=decals, emissive=emissive)

    # 화산 돌 어깨(진화형)
    if evo:
        for sx in (-1, 1):
            px, py = cx + sx * rx * 0.86, cy - ry * 0.12
            rock = f.blob(px, py, 14 * k, 11 * k, bumps=5, amp=0.12, phase=sx * 1.3)
            crack = f.path([(px - sx * 9 * k, py - 2 * k), (px, py + 1 * k), (px + sx * 4 * k, py + 6 * k)], 2.2 * k, 1 * k)
            f.part(rock, ROCK, gloss=0.15, rim=0.5, rim_col='#FF9A5A', emissive=[(crack, LAVA, 0.6)])

    # 팔(Lv4부터 불타는 돌 주먹)
    if level >= 4:
        for sx in (-1, 1):
            fx, fy = cx + sx * rx * 1.02, cy + ry * 0.12
            fl = f.teardrop(fx + sx * 1 * k, fy - 4 * k, 9 * k, 22 * k, lean=sx * 6 * k)
            f.part(fl, '#FF8A2A', gradient=('#FFE47A', '#FF5A1F'), gloss=0, rim=0, glow=0.35, ramp=0.8, line_col='#A3321A', cast=0.1)
            fist = f.blob(fx, fy + 4 * k, 12 * k, 11 * k, bumps=4, amp=0.08, phase=sx)
            knuckle = f.path([(fx - 6 * k, fy + 2 * k), (fx + 6 * k, fy + 3 * k)], 1.8 * k, 1.2 * k)
            f.part(fist, ROCK, gloss=0.2, rim=0.5, rim_col='#FF9A5A', emissive=[(knuckle, LAVA, 0.6)])
    else:
        arms(f, cx, cy, rx, ry, k, pal['body'])

    if level >= 4:
        # Lv4 화산 돌 뿔(끝이 달아오름) → Lv5 황금 뿔. 머리 양옆에서 위로 휘어 올라간다.
        for sx in (-1, 1):
            horn = f.path([(cx + sx * 24 * k, cy - ry * 0.62), (cx + sx * 36 * k, cy - ry * 0.98), (cx + sx * 33 * k, cy - ry * 1.38)], 10 * k, 2.5 * k)
            if level == 5:
                f.part(horn, GOLD, gloss=0.9, rim=0.3, line_col='#7A4A10')
            else:
                tip = f.ellipse(cx + sx * 34 * k, cy - ry * 1.3, 5 * k, 7 * k)
                f.part(horn, ROCK, gloss=0.2, rim=0.5, rim_col='#FF9A5A', emissive=[(tip, LAVA, 0.4)])
    face(f, cx, cy, k, pal, brows=evo, open_mouth=True)
    if level == 5:
        sparkles(f, cx, cy - 6 * k, rx * 1.35, 9, '#FFD35A', 3.2 * k, seed=5)
    return f


# ---------------------------------------------------------------- 물

def wave_hood(f, cx, cy, rx, ry, k, curls):
    """머리 뒤에서 앞으로 말려 오는 파도 두건"""
    pts = []
    n = 80
    for i in range(n + 1):
        t = i / n
        a = math.pi * (1.05 + t * 0.9)
        r = 1.18 + 0.07 * math.sin(t * math.pi * curls * 2)
        pts.append((cx + math.cos(a) * rx * r, cy - ry * 0.05 + math.sin(a) * ry * (r + 0.32)))
    # 오른쪽 끝에서 말린 물결
    ex, ey = pts[-1]
    for i in range(1, 22):
        t = i / 21
        a = -0.3 - t * 3.6
        rr = 13 * k * (1 - t * 0.55)
        pts.append((ex - 9 * k + math.cos(a) * rr, ey + 9 * k + math.sin(a) * rr))
    pts.append((cx + rx * 0.7, cy + ry * 0.1))
    pts.append((cx - rx * 0.8, cy + ry * 0.1))
    return f.poly(pts)


def ring(f, cx, cy, rx, ry, width, front):
    """몸을 감싸는 고리의 앞(front) 또는 뒤 절반"""
    pts = []
    rng = range(0, 33) if front else range(32, 65)
    for i in rng:
        a = math.pi * i / 32
        pts.append((cx + math.cos(a) * rx, cy + math.sin(a) * ry))
    return f.path(pts, width)


def ally_water(level):
    k = SCALE[level]
    S = CANVAS[level]
    evo = level >= 3
    pal = WATER_EVO if evo else WATER
    f = Fig(S, S, outline=pal['outline'], outline_w=2.6)
    cx, G = S / 2, S * 0.9
    rx, ry = 40 * k, 35 * k
    cy = G - 6 * k - ry
    f.ground_shadow(cx, G - 2, 36 * k, 8 * k)
    if level == 5:
        f.aura(f.ellipse(cx, cy - 8 * k, rx * 1.35, ry * 1.6), '#5ACBFF', alpha=0.5, blur=7)
        f.part(ring(f, cx, cy + ry * 0.1, rx * 1.35, ry * 0.42, 5 * k, front=False), '#9FE3FF', gloss=0.8, rim=0.2, alpha=0.85)

    # 뒤: 파도 두건(진화형), 왕관
    if evo:
        hood = wave_hood(f, cx, cy, rx, ry, k, curls=2 + level - 3)
        foam = (f.blob(cx, cy - ry * 1.5, rx * 1.05, ry * 0.3, bumps=7, amp=0.22, phase=0.4) |
                f.blob(cx + rx * 1.05, cy - ry * 0.75, 9 * k, 9 * k, bumps=5, amp=0.2)) & hood
        f.part(hood, '#5BC4FF', gradient=('#8FDcff', '#2E8BE0'), decals=[(foam, '#F2FBFF', 1.0)], gloss=0.7)
    if level == 5:
        crown_y = cy - ry * 1.32
        spikes = (f.teardrop(cx, crown_y, 7 * k, 30 * k) | f.teardrop(cx - 15 * k, crown_y + 4 * k, 5.5 * k, 20 * k, lean=-5 * k) |
                  f.teardrop(cx + 15 * k, crown_y + 4 * k, 5.5 * k, 20 * k, lean=5 * k))
        f.part(spikes, '#8FE0FF', gradient=('#E6FAFF', '#45AEF5'), gloss=0.9, rim=0.3, glow=0.25, glow_col='#7FD8FF')
        band = f.blob(cx, crown_y + 4 * k, 22 * k, 6 * k)
        f.part(band, GOLD, gloss=0.9, line_col='#7A4A10')
        for ox in (-12, 0, 12):
            f.part(f.ellipse(cx + ox * k, crown_y + 4 * k, 2.8 * k, 2.8 * k), '#FFFFFF', gloss=1.0, rim=0, line_w=0.9)

    if level >= 2 and not evo:
        # 지느러미 귀
        for sx in (-1, 1):
            fin = f.teardrop(cx + sx * rx * 0.7, cy - ry * 0.35, 9 * k, 26 * k, lean=sx * 18 * k)
            f.part(fin, '#7FD3FF', gradient=('#B8EBFF', '#4FA8F0'), gloss=0.6)
    if evo:
        for sx in (-1, 1):
            fin = f.teardrop(cx + sx * rx * 0.92, cy + ry * 0.05, 10 * k, 30 * k, lean=sx * 22 * k)
            f.part(fin, '#7FD3FF', gradient=('#B8EBFF', '#3A96E8'), gloss=0.6)

    feet(f, cx, G, k, pal['feet'])

    # 몸(물방울 모양) — 몸 안의 물결 무늬
    decals = []
    if level >= 2:
        wave = f.path([(cx - rx * 0.5 + i * rx / 10, cy + ry * 0.2 + math.sin(i / 10 * math.tau) * 2.2 * k) for i in range(11)], 2.2 * k)
        decals.append((wave, '#9EDCFF', 0.9))
    body = body_part(f, cx, cy, rx, ry, pal, top=0.0 if evo else 0.55, decals=decals, gloss=0.75)
    # 몸 속 작은 거품(투명한 젤리 느낌)
    for (ox, oy, r) in ((-0.55, -0.35, 3.2), (-0.42, -0.15, 1.8), (0.5, 0.45, 2.2)):
        f.flat(f.ellipse(cx + ox * rx, cy + oy * ry, r * k, r * k), '#E8F8FF', alpha=0.55)

    if level >= 4:
        # 조개 어깨
        for sx in (-1, 1):
            px, py = cx + sx * rx * 0.86, cy - ry * 0.1
            shell = f.blob(px, py, 13 * k, 10 * k, pear=-0.15)
            ridges = None
            for j in range(-2, 3):
                r = f.path([(px + j * 3 * k, py + 7 * k), (px + j * 4.5 * k, py - 7 * k)], 1.3 * k)
                ridges = r if ridges is None else ridges | r
            f.part(shell, '#FF9EB0', decals=[(ridges, '#E0607A', 0.8)], gloss=0.6, rim=0.4)
        # 이마 진주
        pearl = f.ellipse(cx, cy - ry * 0.62, 5 * k, 5 * k)
        f.part(pearl, '#F4FBFF', gloss=1.0, glow=0.4, glow_col='#9FE8FF', line_w=1.0)

    arms(f, cx, cy, rx, ry, k, pal['body'])
    face(f, cx, cy, k, pal, brows=evo, open_mouth=True)

    if level == 2:
        for (bx, by, br) in ((0.62, -1.3, 7.5), (0.95, -1.05, 4.0)):
            bubble = f.ellipse(cx + rx * bx, cy + ry * by, br * k, br * k)
            f.part(bubble, '#DDF6FF', gloss=1.0, rim=0.8, rim_col='#FFFFFF', alpha=0.9, line_w=1.0, line_col='#5AAEE8', cast=0)
    if level == 5:
        f.part(ring(f, cx, cy + ry * 0.1, rx * 1.35, ry * 0.42, 5 * k, front=True), '#9FE3FF', gloss=0.8, rim=0.2, alpha=0.9)
        sparkles(f, cx, cy - 8 * k, rx * 1.3, 7, '#E6FCFF', 3.0 * k, seed=8)
    return f


# ---------------------------------------------------------------- 풀

def flower(f, cx, cy, r, petal='#FF8FB8', center='#FFD84A', petals=5, rot=0.0, glow=0.0):
    shape = None
    for i in range(petals):
        a = rot + i / petals * math.tau
        p = f.ellipse(cx + math.cos(a) * r * 0.62, cy + math.sin(a) * r * 0.62, r * 0.52, r * 0.36, rot=a)
        shape = p if shape is None else shape | p
    f.part(shape, petal, gradient=(mix(petal, '#FFFFFF', 0.45), petal), gloss=0.3, line_w=1.0)
    c = f.ellipse(cx, cy, r * 0.34, r * 0.34)
    f.part(c, center, gloss=0.6, glow=glow, glow_col=center, line_w=1.0)


def sprout(f, cx, top_y, k, height, leaves=2, bud=False):
    stem = f.path([(cx, top_y + 6 * k), (cx + 1 * k, top_y - height * 0.5), (cx - 1 * k, top_y - height)], 3.2 * k, 2.4 * k)
    f.part(stem, '#3E8E3E', gloss=0.2, line_w=1.0)
    tip_y = top_y - height
    angles = [-1.1, 1.1] if leaves == 2 else [-1.25, 0.0, 1.25]
    for a in angles:
        L = 17 * k if a else 14 * k
        lf = leaf(f, cx, tip_y + 2 * k, L, 11 * k, a)
        f.part(lf, '#9BE364', gradient=('#C4F08A', '#5DBB4A'), gloss=0.3, line_w=1.1)
        vein(f, cx, tip_y + 2 * k, L, a, '#4E9E3E', 0.9 * k)
    if bud:
        b = f.teardrop(cx, tip_y - 1 * k, 5.5 * k, 14 * k)
        f.part(b, '#FF8FB8', gradient=('#FFC2D8', '#F0609A'), gloss=0.4, line_w=1.0)


def ally_grass(level):
    k = SCALE[level]
    S = CANVAS[level]
    evo = level >= 3
    pal = GRASS_EVO if evo else GRASS
    f = Fig(S, S, outline=pal['outline'], outline_w=2.6)
    cx, G = S / 2, S * 0.9
    rx, ry = 40 * k, 35 * k
    cy = G - 6 * k - ry
    f.ground_shadow(cx, G - 2, 36 * k, 8 * k)
    if level == 5:
        f.aura(f.ellipse(cx, cy - 8 * k, rx * 1.35, ry * 1.6), '#9BFF6A', alpha=0.45, blur=7)

    # 뒤: 가지 뿔(Lv5), 잎 갈기(진화형)
    if level == 5:
        for sx in (-1, 1):
            branch = f.path([(cx + sx * 18 * k, cy - ry * 0.6), (cx + sx * 30 * k, cy - ry * 1.2), (cx + sx * 44 * k, cy - ry * 1.45)], 6 * k, 3 * k)
            twig = f.path([(cx + sx * 30 * k, cy - ry * 1.2), (cx + sx * 26 * k, cy - ry * 1.6)], 4 * k, 2 * k)
            f.part(branch | twig, '#9A6A44', gloss=0.2, rim=0.3)
            for (tx, ty, a) in ((44, 1.45, sx * 1.2), (26, 1.6, sx * 0.3)):
                lf = leaf(f, cx + sx * tx * k, cy - ry * ty, 13 * k, 9 * k, a)
                f.part(lf, '#9BE364', gradient=('#C4F08A', '#5DBB4A'), line_w=1.0)
    if evo:
        count = 7 + (level - 3) * 2
        for i in range(count):
            t = i / (count - 1)
            a = -1.5 + t * 3.0
            bx = cx + math.sin(a) * rx * 0.78
            by = cy - ry * 0.25 - math.cos(a) * ry * 0.62
            lf = leaf(f, bx, by, (26 + 6 * math.cos(a)) * k, 15 * k, a)
            f.part(lf, '#7ED957', gradient=('#B4EE7A', '#3F9E44'), gloss=0.25, line_w=1.1, cast=0.2)
            vein(f, bx, by, (26 + 6 * math.cos(a)) * k, a, '#3A8A3A', 1.0 * k)
        if level >= 4:
            for (a, r) in ((-1.0, 8), (0.9, 7.5)) + (((-0.2, 6.5),) if level == 5 else ()):
                bx = cx + math.sin(a) * rx * 1.05
                by = cy - ry * 0.25 - math.cos(a) * ry * 0.95
                flower(f, bx, by, r * k, rot=a)

    feet(f, cx, G, k, '#8B5A3C' if level >= 4 else pal['feet'])
    if level >= 2 and not evo:
        for sx in (-1, 1):
            lf = leaf(f, cx + sx * rx * 0.62, cy - ry * 0.55, 20 * k, 12 * k, sx * 1.05)
            f.part(lf, '#9BE364', gradient=('#C4F08A', '#5DBB4A'), line_w=1.1)
            vein(f, cx + sx * rx * 0.62, cy - ry * 0.55, 20 * k, sx * 1.05, '#4E9E3E', 0.9 * k)

    # 몸 — 잎맥 같은 무늬
    decals = []
    spots = None
    for (ox, oy, r) in ((-0.55, -0.1, 4.2), (0.6, 0.05, 3.4), (-0.35, -0.5, 2.6)):
        s = f.ellipse(cx + ox * rx, cy + oy * ry, r * k, r * k * 0.8)
        spots = s if spots is None else spots | s
    decals.append((spots, mix(pal['body'], '#FFFFFF', 0.28), 0.9))
    body_part(f, cx, cy, rx, ry, pal, decals=decals)

    # 앞: 새싹·꽃
    if not evo:
        sprout(f, cx, cy - ry * 0.88, k, (18 if level == 1 else 24) * k, leaves=2, bud=level == 2)
    elif level < 5:
        sprout(f, cx, cy - ry * 0.9, k, 20 * k, leaves=3, bud=level == 4)
    else:
        flower(f, cx, cy - ry * 1.05, 16 * k, petal='#FF7FB0', petals=6, rot=0.3, glow=0.5)

    # 덩굴(진화형): 몸을 감싸는 줄기
    if evo:
        pts = [(cx - rx * 0.98 + i * rx * 1.96 / 20, cy + ry * 0.05 + math.sin(i / 20 * math.pi) * ry * 0.32 + math.sin(i * 1.3) * 1.2 * k) for i in range(21)]
        vine = f.path(pts, 4.2 * k)
        f.part(vine, '#3E8E3E', gloss=0.2, line_w=1.0, cast=0.4)
        for i in (4, 10, 16):
            x, y = pts[i]
            lf = leaf(f, x, y, 10 * k, 7 * k, 2.6 if i % 2 else -2.6)
            f.part(lf, '#8EDC5A', line_w=0.9)
    if level >= 4:
        # 나무 껍질 어깨
        for sx in (-1, 1):
            px, py = cx + sx * rx * 0.86, cy - ry * 0.1
            bark = f.blob(px, py, 13 * k, 10 * k, bumps=3, amp=0.06, phase=sx)
            rings = f.path([(px - sx * 7 * k, py - 3 * k), (px + sx * 2 * k, py + 1 * k), (px + sx * 8 * k, py - 1 * k)], 1.3 * k) | \
                f.path([(px - sx * 6 * k, py + 4 * k), (px + sx * 6 * k, py + 5 * k)], 1.3 * k)
            f.part(bark, '#9A6A44', decals=[(rings, '#6A4228', 0.9)], gloss=0.2, rim=0.35)

    arms(f, cx, cy, rx, ry, k, pal['body'])
    face(f, cx, cy, k, pal, brows=evo, open_mouth=True)
    if level == 5:
        sparkles(f, cx, cy - 8 * k, rx * 1.3, 9, '#FFE76A', 3.0 * k, seed=3)
    return f


ALLY = {'fire': ally_fire, 'water': ally_water, 'grass': ally_grass}


def ally(element, level):
    return ALLY[element](level)


# ---------------------------------------------------------------- 적

ENEMY = {
    'fire': dict(body='#6E2A3A', belly='#A8403A', accent='#FF7A3A', eye='#FFD23F', outline='#1E0C12'),
    'water': dict(body='#2A4474', belly='#3A68A8', accent='#55C0FF', eye='#9EF0FF', outline='#0A1226'),
    'grass': dict(body='#2E583A', belly='#4A8442', accent='#74E06A', eye='#DFFF6B', outline='#0A1A10'),
}


def angry_eyes(f, cx, cy, spread, r, e, k=1.0):
    for sx in (-1, 1):
        x = cx + sx * spread
        white = f.ellipse(x, cy, r * 1.15, r)
        f.part(white, e['eye'], gloss=0.0, rim=0, cast=0.2, line_col=e['outline'], line_w=1.2, glow=0.5, glow_col=e['eye'])
        f.flat(f.ellipse(x + sx * -r * 0.15, cy + r * 0.1, r * 0.32, r * 0.62), '#1A0C14')
        f.flat(f.ellipse(x - r * 0.35, cy - r * 0.35, r * 0.2, r * 0.2), '#FFFFFF', alpha=0.9)
        # 찌푸린 눈썹(눈 위를 가린다)
        # 안쪽(코 쪽)이 낮고 바깥이 높다 = 화난 눈썹
        brow = f.poly([(x - sx * r * 1.5, cy - r * 0.55), (x + sx * r * 1.6, cy - r * 1.55), (x + sx * r * 1.4, cy - r * 2.1), (x - sx * r * 1.6, cy - r * 1.1)])
        f.flat(brow, e['outline'])


def toothy_mouth(f, cx, cy, w, h, e, teeth=6, drool=True):
    mouth = f.blob(cx, cy, w, h, pear=-0.1)
    f.part(mouth, '#5A1A24', gloss=0, rim=0, line_col=e['outline'], line_w=1.4, cast=0.25,
           decals=[(f.ellipse(cx, cy + h * 0.55, w * 0.62, h * 0.45), '#D0485A', 1.0)])
    tw = 2 * w / teeth
    for i in range(teeth):
        x = cx - w + tw * (i + 0.5)
        tooth = f.poly([(x - tw * 0.44, cy - h * 0.75), (x, cy - h * 0.02), (x + tw * 0.44, cy - h * 0.75)]) & mouth
        f.part(tooth, '#FFF8EE', gloss=0.5, rim=0, line_w=0.8, line_col='#8A6A6A', cast=0.1)
    for i in range(teeth - 1):
        x = cx - w + tw * (i + 1)
        tooth = f.poly([(x - tw * 0.36, cy + h * 0.85), (x, cy + h * 0.18), (x + tw * 0.36, cy + h * 0.85)]) & mouth
        f.part(tooth, '#FFF8EE', gloss=0.5, rim=0, line_w=0.8, line_col='#8A6A6A', cast=0.1)
    if drool:
        d = f.ellipse(cx + w * 0.62, cy + h * 1.15, 2.8 * h / 10, 4.5 * h / 10)
        f.part(d, '#BFE8FF', gloss=1.0, rim=0.3, alpha=0.85, line_w=0.9)


def horn(f, x, y, length, lean, width, color='#EDE4D6'):
    h = f.path([(x, y), (x + lean * 0.5, y - length * 0.6), (x + lean, y - length)], width, 1.2)
    f.part(h, color, gloss=0.5, rim=0.3, line_w=1.1)


def enemy(kind, element):
    e = ENEMY[element]
    size = {'normal': 144, 'rusher': 144, 'tank': 176, 'boss': 256}[kind]
    f = Fig(size, size, outline=e['outline'], outline_w=2.8 if kind != 'boss' else 3.4)
    cx, G = size / 2, size * 0.9
    rim = dict(rim=1.6, rim_col=e['accent'])

    if kind == 'normal':
        rx, ry = 40, 35
        cy = G - 7 - ry
        f.ground_shadow(cx, G - 2, 38, 9, alpha=0.38)
        for sx in (-1, 1):
            horn(f, cx + sx * 18, cy - ry * 0.7, 26, sx * 10, 9)
        for sx in (-1, 1):
            f.part(f.ellipse(cx + sx * 18, G - 6, 11, 7), '#1A1018', gloss=0.2)
        body = f.blob(cx, cy, rx, ry, bumps=9, amp=0.24, phase=0.35, spiky=True, pear=0.05)
        f.part(body, e['body'], decals=[(f.ellipse(cx, cy + ry * 0.4, rx * 0.6, ry * 0.42), e['belly'], 0.9)], gloss=0.35, **rim)
        for sx in (-1, 1):
            f.part(f.ellipse(cx + sx * rx * 0.98, cy + ry * 0.3, 9, 10, rot=sx * 0.5), e['body'], **rim)
        angry_eyes(f, cx, cy - 10, 15, 7, e)
        toothy_mouth(f, cx, cy + 12, 21, 11, e, teeth=6)
    elif kind == 'rusher':
        rx, ry = 36, 27
        cy = G - 7 - ry
        f.ground_shadow(cx, G - 2, 34, 8, alpha=0.38)
        # 속도선(뒤쪽)
        for j in range(3):
            y = cy - 12 + j * 13
            f.part(f.path([(cx + 36 + j * 3, y), (cx + 62 + j * 3, y)], 4.5, 1.5), e['accent'], gloss=0, rim=0, line=False, alpha=0.7, cast=0)
        horn(f, cx - 22, cy - ry * 0.75, 30, -14, 10)
        for sx in (-1, 1):
            f.part(f.ellipse(cx + sx * 14, G - 5, 9, 6), '#1A1018', gloss=0.2)
        body = f.blob(cx - 2, cy, rx, ry, bumps=7, amp=0.26, phase=1.2, spiky=True, pear=0.08)
        f.part(body, e['body'], decals=[(f.ellipse(cx - 8, cy + ry * 0.4, rx * 0.5, ry * 0.4), e['belly'], 0.9)], gloss=0.35, **rim)
        angry_eyes(f, cx - 13, cy - 6, 11, 6, e)
        toothy_mouth(f, cx - 15, cy + 10, 15, 8, e, teeth=5, drool=False)
    elif kind == 'tank':
        rx, ry = 54, 46
        cy = G - 9 - ry
        f.ground_shadow(cx, G - 2, 54, 12, alpha=0.4)
        for sx in (-1, 1):
            f.part(f.ellipse(cx + sx * 26, G - 8, 15, 9), '#1A1018', gloss=0.2)
        body = f.blob(cx, cy, rx, ry, bumps=11, amp=0.15, phase=0.2, spiky=True, pear=0.05)
        f.part(body, e['body'], decals=[(f.ellipse(cx, cy + ry * 0.45, rx * 0.6, ry * 0.4), e['belly'], 0.9)], gloss=0.35, **rim)
        # 강철 투구 + 어깨 갑옷
        helmet = f.blob(cx, cy - ry * 0.42, rx * 0.92, ry * 0.62, pear=-0.12)
        helmet = helmet - f.ellipse(cx, cy + ry * 0.35, rx * 1.2, ry * 0.55)
        visor = f.path([(cx - rx * 0.85, cy - ry * 0.12), (cx + rx * 0.85, cy - ry * 0.12)], 6)
        f.part(helmet, '#8E98AC', gloss=0.95, rim=0.5, rim_col=e['accent'], decals=[(visor, '#5E6678', 1.0)], line_col='#2A2E3A')
        f.part(f.path([(cx, cy - ry * 1.02), (cx, cy - ry * 0.2)], 4), '#C9D0DC', gloss=0.9, rim=0, line_w=1.0)
        for sx in (-1, 1):
            spike = f.teardrop(cx + sx * rx * 0.62, cy - ry * 0.72, 6, 26, lean=sx * 10)
            f.part(spike, '#D5DAE4', gloss=0.9, line_col='#2A2E3A')
            pad = f.blob(cx + sx * rx * 0.95, cy + ry * 0.05, 17, 14)
            f.part(pad, '#7A8498', gloss=0.95, rim=0.5, rim_col=e['accent'], line_col='#2A2E3A')
            f.part(f.ellipse(cx + sx * rx * 0.95, cy + ry * 0.0, 2.6, 2.6), '#D5DAE4', gloss=1, rim=0, line_w=0.8)
        angry_eyes(f, cx, cy + 4, 19, 8, e)
        toothy_mouth(f, cx, cy + ry * 0.55, 27, 12, e, teeth=7)
    else:  # 보스: 대식가 킹
        rx, ry = 96, 82
        cy = G - 14 - ry
        f.ground_shadow(cx, G - 4, 100, 22, alpha=0.45)
        # 망토
        cape = f.blob(cx, cy + 8, rx * 1.12, ry * 0.98, pear=0.18)
        f.part(cape, '#8A1E3A', gradient=('#B22A4A', '#5A1028'), gloss=0.2, rim=0.4, rim_col='#FF6A8A')
        for sx in (-1, 1):
            f.part(f.ellipse(cx + sx * 46, G - 12, 26, 15), '#1A1018', gloss=0.2)
        for sx in (-1, 1):
            horn(f, cx + sx * 56, cy - ry * 0.72, 46, sx * 16, 16)
        body = f.blob(cx, cy, rx, ry, bumps=13, amp=0.13, phase=0.3, spiky=True, pear=0.06)
        f.part(body, e['body'], decals=[(f.ellipse(cx, cy + ry * 0.42, rx * 0.62, ry * 0.45), e['belly'], 0.9)], gloss=0.35, **rim)
        # 턱받이(냅킨)
        bib = f.poly([(cx - 40, cy + 46), (cx + 40, cy + 46), (cx + 28, cy + 80), (cx, cy + 90), (cx - 28, cy + 80)])
        trim = f.path([(cx - 40, cy + 48), (cx + 40, cy + 48)], 5)
        f.part(bib, '#FFFDF6', decals=[(trim, '#E8524A', 1.0)], gloss=0.2, rim=0.2, line_col='#6A5A5A')
        # 포크와 나이프를 든 팔
        for sx in (-1, 1):
            hx, hy = cx + sx * 98, cy + 20
            handle = f.path([(hx + sx * 2, hy + 10), (hx + sx * 12, hy - 50)], 7)
            f.part(handle, '#C9D0DC', gloss=0.9, rim=0.2, line_col='#2A2E3A')
            if sx < 0:
                for j in (-1, 0, 1):
                    tine = f.path([(hx - 12 + j * 5, hy - 52), (hx - 13 + j * 5, hy - 74)], 3.2)
                    f.part(tine, '#D5DAE4', gloss=0.9, line_col='#2A2E3A', line_w=0.8)
                f.part(f.blob(hx - 12, hy - 52, 9, 5), '#D5DAE4', gloss=0.9, line_col='#2A2E3A')
            else:
                blade = f.teardrop(hx + 12, hy - 50, 7, 34, lean=-2)
                f.part(blade, '#E2E7EF', gloss=1.0, line_col='#2A2E3A')
            f.part(f.ellipse(hx, hy + 6, 20, 24), e['body'], **rim)
        # 왕관
        crown = f.poly([(cx - 44, cy - 74), (cx - 50, cy - 122), (cx - 22, cy - 96), (cx, cy - 136), (cx + 22, cy - 96),
                        (cx + 50, cy - 122), (cx + 44, cy - 74)])
        f.part(crown, GOLD, gloss=0.95, rim=0.3, rim_col='#FFF0A0', line_col='#6A3A08', line_w=1.6)
        for (x, y, c) in ((cx, cy - 98, '#E8524A'), (cx - 31, cy - 90, '#3DA5FF'), (cx + 31, cy - 90, '#4CC25A')):
            f.part(f.ellipse(x, y, 7, 7), c, gloss=1.0, rim=0.2, line_w=1.0, glow=0.25)
        angry_eyes(f, cx, cy - 28, 34, 14, e)
        toothy_mouth(f, cx, cy + 10, 50, 23, e, teeth=10)
    return f


def generate(out):
    for element in ALLY:
        for level in range(1, 6):
            ally(element, level).save(out('Monsters', f'ally_{element}_lv{level}'))
    for kind in ('normal', 'rusher', 'tank', 'boss'):
        for element in ENEMY:
            enemy(kind, element).save(out('Monsters', f'enemy_{kind}_{element}'))

"""
맵 배경(방어 맵, 주방 맵)과 맵에 놓이는 큰 그림(식당, 포털, 배치 칸, 주방 시설)을 만든다.
배치는 Assets/_Project/Data/MapLayout.json 을 읽어서 맞춘다.
"""
import json
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

from artkit import Canvas, OUTLINE, rgba, lighten, darken, mix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
LAYOUT_PATH = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'MapLayout.json')
PPU = 100  # Map 폴더 스프라이트의 1유닛당 픽셀

# 배경은 맵 영역보다 사방으로 조금 크게 그려 화면 가장자리가 비지 않게 한다.
DEFENSE_MARGIN = (1.6, 1.6)
KITCHEN_MARGIN = (1.6, 1.6)

# 카메라 구도(MapLayout.json의 cameraSize/cameraOffset)는 16:9 기준이다. 화면이 더 넓으면 가로로, 더 좁으면
# (CameraController.FitToAspect) 세로로 더 보이므로, 방어 맵 배경은 4:3~2:1 화면에서도 바깥이 보이지 않을 만큼 크게 그린다.
DESIGN_ASPECT = 16 / 9
WIDEST_ASPECT = 2.0
NARROWEST_ASPECT = 4 / 3
CAVE_SCALE = 0.85


def load_layout():
    with open(LAYOUT_PATH, encoding='utf-8') as f:
        return json.load(f)


def v(p):
    return (p['x'], p['y'])


class WorldImage:
    """월드 좌표(맵 중심 기준, y 위쪽)를 이미지 픽셀(y 아래쪽)로 바꿔 그린다."""

    def __init__(self, size_units, margin, ss=2, base=(0, 0, 0, 0)):
        self.wu = size_units[0] + margin[0] * 2
        self.hu = size_units[1] + margin[1] * 2
        self.ss = ss
        self.w = int(self.wu * PPU)
        self.h = int(self.hu * PPU)
        self.img = Image.new('RGBA', (self.w * ss, self.h * ss), base)
        self.d = ImageDraw.Draw(self.img)

    def px(self, x, y):
        return ((x + self.wu / 2) * PPU * self.ss, (self.hu / 2 - y) * PPU * self.ss)

    def u(self, units):
        return units * PPU * self.ss

    def ellipse(self, x, y, rx, ry, fill):
        cx, cy = self.px(x, y)
        self.d.ellipse([cx - self.u(rx), cy - self.u(ry), cx + self.u(rx), cy + self.u(ry)], fill=fill)

    def rect(self, x0, y0, x1, y1, fill, radius=0):
        a = self.px(x0, y1)
        b = self.px(x1, y0)
        if radius:
            self.d.rounded_rectangle([a, b], radius=self.u(radius), fill=fill)
        else:
            self.d.rectangle([a, b], fill=fill)

    def stamp(self, sprite: Image.Image, x, y, anchor=(0.5, 0.0)):
        """sprite(최종 해상도)를 (x,y)에 찍는다. anchor는 스프라이트 내부 기준점(0.5,0 = 아래 가운데)."""
        sp = sprite.resize((sprite.width * self.ss, sprite.height * self.ss), Image.LANCZOS)
        cx, cy = self.px(x, y)
        left = int(cx - sp.width * anchor[0])
        top = int(cy - sp.height * (1 - anchor[1]))
        self.img.alpha_composite(sp, (left, top)) if left >= 0 and top >= 0 else self._paste_clipped(sp, left, top)

    def _paste_clipped(self, sp, left, top):
        layer = Image.new('RGBA', self.img.size, (0, 0, 0, 0))
        layer.paste(sp, (left, top), sp)
        self.img.alpha_composite(layer)

    def result(self):
        return self.img.resize((self.w, self.h), Image.LANCZOS)


# ---------------------------------------------------------------- 장식 스프라이트

def tree(seed, scale=1.0):
    rnd = random.Random(seed)
    w, h = int(150 * scale), int(190 * scale)
    c = Canvas(w, h)
    s = scale
    c.shadow(w / 2, h - 12 * s, 52 * s, 13 * s, alpha=80, blur=3)
    trunk = c.rrect_mask(w / 2 - 12 * s, h - 70 * s, w / 2 + 12 * s, h - 12 * s, 6 * s)
    c.shape(trunk, '#8A5A3B', outline=3)
    leaf = c.mask()
    base = rnd.choice(['#4FA85A', '#5BB35F', '#47A061'])
    for (ox, oy, r) in ((0, -110, 52), (-36, -84, 40), (36, -84, 40), (-20, -136, 36), (22, -134, 38)):
        c.ellipse_mask(w / 2 + ox * s, h + oy * s, r * s, r * s * 0.95, leaf)
    c.shape(leaf, base, outline=3, shade=0.22, highlight=0.18)
    for _ in range(5):
        x = w / 2 + rnd.uniform(-40, 40) * s
        y = h + rnd.uniform(-150, -80) * s
        c.ellipse(x, y, 9 * s, 6 * s, lighten(base, 0.25))
    return c.result()


def bush(seed, scale=1.0):
    rnd = random.Random(seed)
    w, h = int(110 * scale), int(80 * scale)
    c = Canvas(w, h)
    s = scale
    c.shadow(w / 2, h - 8 * s, 44 * s, 10 * s, alpha=70, blur=3)
    m = c.mask()
    for (ox, oy, r) in ((-24, -30, 24), (0, -40, 28), (24, -30, 24)):
        c.ellipse_mask(w / 2 + ox * s, h + oy * s, r * s, r * s * 0.9, m)
    color = rnd.choice(['#5CB55E', '#68BE5E', '#55AE68'])
    c.shape(m, color, outline=3, shade=0.2, highlight=0.18)
    if rnd.random() < 0.6:
        berry = rnd.choice(['#F0566A', '#FFD166', '#F78CB0'])
        for _ in range(4):
            c.ellipse(w / 2 + rnd.uniform(-30, 30) * s, h + rnd.uniform(-50, -24) * s, 4.5 * s, 4.5 * s, berry, outline=1.5)
    return c.result()


def flower(seed):
    rnd = random.Random(seed)
    c = Canvas(28, 28)
    color = rnd.choice(['#FFFFFF', '#FFD166', '#F78CB0', '#B39DFF', '#FF9F7A'])
    for a in range(5):
        ang = a / 5 * math.tau + rnd.random()
        c.ellipse(14 + math.cos(ang) * 5.5, 14 + math.sin(ang) * 5.5, 4.5, 4.5, color)
    c.ellipse(14, 14, 3.5, 3.5, '#F5A623')
    return c.result()


def rock(seed, scale=1.0):
    rnd = random.Random(seed)
    w, h = int(70 * scale), int(50 * scale)
    c = Canvas(w, h)
    c.shadow(w / 2, h - 6 * scale, 28 * scale, 7 * scale, alpha=60, blur=2)
    m = c.ellipse_mask(w / 2, h - 20 * scale, 26 * scale * rnd.uniform(0.85, 1.1), 17 * scale)
    c.shape(m, '#A9A6B5', outline=2.5, shade=0.25, highlight=0.2)
    return c.result()


def cave():
    """적이 나오는 숲속 동굴 입구."""
    c = Canvas(260, 260)
    m = c.mask()
    for (x, y, r) in ((60, 150, 70), (130, 110, 90), (200, 150, 70), (130, 190, 80)):
        c.ellipse_mask(x, y, r, r * 0.9, m)
    c.shape(m, '#3F7F4C', outline=4, shade=0.3, highlight=0.1)
    hole = c.ellipse_mask(150, 170, 62, 56)
    c.outline(hole, 3)
    c.gradient(hole, '#1D1424', '#3A2741')
    for (x, y) in ((128, 158), (170, 160)):
        c.ellipse(x, y, 7, 5, '#FFE35A')
        c.ellipse(x, y, 3, 3, '#FFF6B0')
    return c.result()


# ---------------------------------------------------------------- 방어 맵

def path_points(layout):
    return [v(p) for p in layout['defense']['path']]


def camera_frame(m):
    """16:9 화면에서 보이는 범위 (왼쪽, 오른쪽, 아래, 위). 맵 중심 기준."""
    size = m['cameraSize']
    ox, oy = v(m['cameraOffset'])
    return ox - size * DESIGN_ASPECT, ox + size * DESIGN_ASPECT, oy - size, oy + size


def view_margin(m, minimum):
    """화면 비율이 4:3~2:1 사이 어디여도 카메라가 배경 밖을 비추지 않게 하는 여백."""
    size = m['cameraSize']
    ox, oy = v(m['cameraOffset'])
    half_w = abs(ox) + size * WIDEST_ASPECT
    half_h = abs(oy) + size * DESIGN_ASPECT / NARROWEST_ASPECT
    return (max(minimum[0], half_w - m['size']['x'] / 2), max(minimum[1], half_h - m['size']['y'] / 2))


def dist_to_segment(p, a, b):
    ax, ay = a
    bx, by = b
    px_, py_ = p
    dx, dy = bx - ax, by - ay
    t = 0 if dx == dy == 0 else max(0, min(1, ((px_ - ax) * dx + (py_ - ay) * dy) / (dx * dx + dy * dy)))
    cx, cy = ax + t * dx, ay + t * dy
    return math.hypot(px_ - cx, py_ - cy)


def dist_to_path(p, pts):
    return min(dist_to_segment(p, pts[i], pts[i + 1]) for i in range(len(pts) - 1))


def defense_background(layout):
    d = layout['defense']
    size = (d['size']['x'], d['size']['y'])
    img = WorldImage(size, view_margin(d, DEFENSE_MARGIN), ss=2, base=rgba('#8CCB6A'))
    rnd = random.Random(42)
    hw, hh = img.wu / 2, img.hu / 2
    # 장식 개수는 넓이에 비례한다(처음 정한 개수는 25.2 x 15.2 유닛 배경 기준).
    density = img.wu * img.hu / (25.2 * 15.2)
    frame_left, frame_right, _, _ = camera_frame(d)

    # 잔디 얼룩
    for _ in range(int(900 * density)):
        x, y = rnd.uniform(-hw, hw), rnd.uniform(-hh, hh)
        img.ellipse(x, y, rnd.uniform(0.15, 0.55), rnd.uniform(0.08, 0.3), rgba(rnd.choice(['#82C462', '#96D173', '#7FBF5E', '#9AD67A']), 255))
    for _ in range(int(500 * density)):
        x, y = rnd.uniform(-hw, hw), rnd.uniform(-hh, hh)
        cx, cy = img.px(x, y)
        img.d.line([(cx, cy), (cx - img.u(0.03), cy - img.u(0.12))], fill=rgba('#6FAF4F'), width=int(img.u(0.025)))

    # 길(흙길): 가장자리 진한 색 → 안쪽 밝은 색
    pts = path_points(layout)
    width = d['pathWidth']

    def stroke(w, color):
        flat = [img.px(x, y) for x, y in pts]
        img.d.line(flat, fill=color, width=int(img.u(w)), joint='curve')
        for x, y in pts:
            img.ellipse(x, y, w / 2, w / 2, color)

    stroke(width + 0.28, rgba('#9C7448'))
    stroke(width + 0.1, rgba('#B98E5A'))
    stroke(width - 0.12, rgba('#D9B27C'))
    # 길 위 자갈
    for i in range(len(pts) - 1):
        (ax, ay), (bx, by) = pts[i], pts[i + 1]
        length = math.hypot(bx - ax, by - ay)
        nx, ny = -(by - ay) / length, (bx - ax) / length  # 길에 수직인 방향
        for _ in range(int(length * 5)):
            t = rnd.random()
            off = rnd.uniform(-0.45, 0.45)
            x = ax + (bx - ax) * t + nx * off
            y = ay + (by - ay) * t + ny * off
            img.ellipse(x, y, rnd.uniform(0.03, 0.07), rnd.uniform(0.02, 0.05), rgba(rnd.choice(['#C9A16C', '#E6C595', '#B48A57'])))

    # 장식 배치: 길, 배치 칸, 포털, 식당과 겹치지 않게
    slots = [v(s) for s in d['slots']]
    blocked = [(v(d['portal']), 1.3), (v(d['restaurant']), 2.4), (v(d['portalExit']), 1.0), (v(d['startA']), 0.8)]
    blocked += [(s, 1.0) for s in slots]

    def free(x, y, r):
        if dist_to_path((x, y), pts) < width / 2 + r:
            return False
        return all(math.hypot(x - bx, y - by) > br + r for (bx, by), br in blocked)

    def on_frame_edge(x, s):
        # 화면 왼쪽·오른쪽 끝에 걸쳐 반쯤 잘려 보이는 나무는 두지 않는다(나무 폭 1.5유닛 x 크기).
        return any(abs(x - edge) < 0.8 * s for edge in (frame_left, frame_right))

    # 동굴(적 출발점): 길의 첫 점(적의 발 위치)에서 적의 몸통 높이만큼 위가 동굴 입구 가운데가 되게 그려,
    # 적이 입구에서 걸어 나오는 것처럼 보이게 한다. 입구 가운데는 동굴 그림(260px)의 (150, 170)이다.
    start = pts[0]
    hole = (start[0], start[1] + 0.4)
    sp = cave()
    sp = sp.resize((round(sp.width * CAVE_SCALE), round(sp.height * CAVE_SCALE)), Image.LANCZOS)
    img.stamp(sp, hole[0], hole[1], anchor=(150 / 260, 90 / 260))
    cave_size = 2.6 * CAVE_SCALE
    cave_center = (hole[0] + (0.5 - 150 / 260) * cave_size, hole[1] + (0.5 - 90 / 260) * cave_size)
    assert cave_center[0] - cave_size / 2 > frame_left, '동굴이 화면 왼쪽 끝에 잘린다. 길의 첫 점을 오른쪽으로 옮기세요.'
    blocked.append((cave_center, cave_size / 2))

    decorations = []
    # 맵 바깥 테두리는 나무로 빽빽하게 둘러싼다.
    for _ in range(int(140 * density)):
        x, y = rnd.uniform(-hw, hw), rnd.uniform(-hh, hh)
        s = rnd.uniform(0.85, 1.15)
        inside = abs(x) < size[0] / 2 - 0.3 and abs(y) < size[1] / 2 - 0.3
        if inside or not free(x, y, 0.6) or on_frame_edge(x, s):
            continue
        decorations.append(('tree', x, y, s))
    for _ in range(26):
        x, y = rnd.uniform(-size[0] / 2 + 0.8, size[0] / 2 - 0.8), rnd.uniform(-size[1] / 2 + 0.6, size[1] / 2 - 0.4)
        s = rnd.uniform(0.8, 1.0)
        if free(x, y, 1.0) and not on_frame_edge(x, s):
            decorations.append(('tree', x, y, s))
            blocked.append(((x, y), 1.0))
    for _ in range(40):
        x, y = rnd.uniform(-size[0] / 2 + 0.5, size[0] / 2 - 0.5), rnd.uniform(-size[1] / 2 + 0.4, size[1] / 2 - 0.4)
        if free(x, y, 0.5):
            decorations.append(('bush', x, y, rnd.uniform(0.8, 1.1)))
            blocked.append(((x, y), 0.5))
    for _ in range(18):
        x, y = rnd.uniform(-size[0] / 2 + 0.5, size[0] / 2 - 0.5), rnd.uniform(-size[1] / 2 + 0.4, size[1] / 2 - 0.4)
        if free(x, y, 0.35):
            decorations.append(('rock', x, y, rnd.uniform(0.7, 1.1)))
            blocked.append(((x, y), 0.35))
    for _ in range(int(160 * density)):
        x, y = rnd.uniform(-hw + 0.5, hw - 0.5), rnd.uniform(-hh + 0.5, hh - 0.5)
        if free(x, y, 0.1):
            decorations.append(('flower', x, y, 1))

    # 위쪽(먼 곳)부터 그려 아래쪽 장식이 앞에 오도록 한다.
    decorations.sort(key=lambda t: -t[2])
    makers = {
        'tree': lambda seed, s: tree(seed, s),
        'bush': lambda seed, s: bush(seed, s),
        'rock': lambda seed, s: rock(seed, s),
        'flower': lambda seed, s: flower(seed),
    }
    cache = {}
    for i, (kind, x, y, s) in enumerate(decorations):
        key = (kind, i % 7, round(s, 1))
        if key not in cache:
            cache[key] = makers[kind](i % 7 + 3, s)
        img.stamp(cache[key], x, y, anchor=(0.5, 0.06 if kind != 'flower' else 0.5))

    return img.result()


def restaurant():
    """식당 건물(320x300 → 3.2 x 3.0 유닛). 아래 가운데가 기준점."""
    c = Canvas(320, 300)
    c.shadow(160, 282, 140, 18, alpha=90, blur=4)
    wall = c.rrect_mask(36, 120, 284, 286, 10)
    c.shape(wall, '#FFE9C7', outline=4, shade=0.12, highlight=0.05)
    # 지붕(줄무늬 차양)
    roof = c.poly_mask([(16, 130), (60, 52), (260, 52), (304, 130)])
    c.outline(roof, 4)
    c.fill(roof, '#E8524A')
    for i in range(7):
        x0 = 16 + i * 41.1
        stripe = c.poly_mask([(x0 + 20, 130), (60 + i * 28.6 + 14, 52), (60 + i * 28.6 + 28.6, 52), (x0 + 41, 130)])
        if i % 2 == 0:
            c.fill(stripe, '#FFF6E8')
    # 차양 끝 물결
    scallop = c.mask()
    for i in range(8):
        c.ellipse_mask(26 + i * 38.3, 132, 19.5, 14, scallop)
    c.outline(scallop, 3)
    c.fill(scallop, '#E8524A')
    # 굴뚝 + 연기
    chim = c.rrect_mask(226, 20, 252, 70, 4)
    c.shape(chim, '#A65E46', outline=3)
    for (x, y, r) in ((240, 12, 9), (252, 2, 7)):
        c.ellipse(x, y, r, r, (255, 255, 255, 180))
    # 간판
    sign = c.rrect_mask(104, 26, 216, 66, 12)
    c.shape(sign, '#6B3E2E', outline=3)
    # 창문
    for x in (70, 250):
        win = c.rrect_mask(x - 26, 160, x + 26, 210, 8)
        c.shape(win, '#9ED8F5', outline=3, highlight=0.3)
        c.stroke_line([(x, 162), (x, 208)], 2.5, OUTLINE)
        c.fill(c.rrect_mask(x - 30, 208, x + 30, 220, 4), '#E8524A')
    # 문
    door = c.rrect_mask(128, 182, 192, 286, 14)
    c.shape(door, '#B5764E', outline=4)
    c.ellipse(180, 236, 4.5, 4.5, '#FFD166', outline=1.5)
    # 문 위 접시 아이콘
    c.ellipse(160, 160, 16, 10, '#FFFFFF', outline=2.5)
    c.ellipse(160, 158, 9, 5, '#FFD166')
    return c


def portal_ring():
    """빙글빙글 도는 포털 소용돌이(160px). 스크립트가 회전시킨다."""
    c = Canvas(160, 160)
    c.glow(c.ellipse_mask(80, 80, 62, 62), (190, 120, 255, 200), radius=10)
    ring = c.ellipse_mask(80, 80, 64, 64)
    c.fill(ring, '#7B4DFF')
    c.fill(c.ellipse_mask(80, 80, 54, 54), '#A47BFF')
    c.fill(c.ellipse_mask(80, 80, 44, 44), '#5B2FD6')
    for k in range(3):
        pts = []
        for i in range(40):
            t = i / 39
            ang = k * math.tau / 3 + t * 3.2
            r = 8 + t * 44
            pts.append((80 + math.cos(ang) * r, 80 + math.sin(ang) * r))
        c.stroke_line(pts, 6 - 2 * k * 0.5, (220, 200, 255, 230))
    c.ellipse(80, 80, 10, 10, (255, 255, 255, 230))
    return c


def portal_base():
    """포털 아래 돌 받침(납작한 원)."""
    c = Canvas(180, 90)
    c.shadow(90, 52, 80, 22, alpha=90, blur=3)
    m = c.ellipse_mask(90, 45, 82, 30)
    c.shape(m, '#9C97B3', outline=3.5, shade=0.25, highlight=0.15)
    c.fill(c.ellipse_mask(90, 42, 66, 21), '#7E7897')
    for a in range(6):
        ang = a / 6 * math.tau
        c.ellipse(90 + math.cos(ang) * 74, 45 + math.sin(ang) * 26, 5, 3.5, '#C9B8FF')
    return c


def slot_pad():
    """배치 칸(120px): 돌 바닥 + 점선 테두리."""
    c = Canvas(120, 120)
    c.shadow(60, 66, 52, 46, alpha=50, blur=3)
    m = c.ellipse_mask(60, 60, 50, 46)
    c.shape(m, '#E8DCC2', outline=3.5, shade=0.12, highlight=0.12)
    c.fill(c.ellipse_mask(60, 62, 40, 36), '#D8C9AA')
    for i in range(16):
        ang = i / 16 * math.tau
        c.ellipse(60 + math.cos(ang) * 44, 60 + math.sin(ang) * 40, 3, 3, (255, 255, 255, 200))
    return c


def slot_glow():
    """선택한 배치 칸에 겹쳐 그리는 반짝이는 테두리(흰색 → 스크립트에서 색을 입힌다)."""
    c = Canvas(140, 140)
    ring = c.ellipse_mask(70, 70, 64, 60)
    inner = c.ellipse_mask(70, 70, 54, 50)
    from PIL import ImageChops
    c.glow(ImageChops.subtract(ring, inner), (255, 255, 255, 255), radius=5)
    c.fill(ImageChops.subtract(ring, inner), (255, 255, 255, 255))
    return c


# ---------------------------------------------------------------- 주방 맵

def kitchen_background(layout):
    k = layout['kitchen']
    size = (k['size']['x'], k['size']['y'])
    img = WorldImage(size, KITCHEN_MARGIN, ss=2, base=rgba('#4A3540'))
    hw, hh = size[0] / 2, size[1] / 2
    fmin, fmax = v(k['floorMin']), v(k['floorMax'])

    # 바닥(체크무늬 타일)
    img.rect(-hw, -hh, hw, hh, rgba('#F3E3C8'))
    tile = 0.8
    y = -hh
    row = 0
    while y < hh:
        x = -hw
        col = 0
        while x < hw:
            if (row + col) % 2 == 0:
                img.rect(x, y, min(x + tile, hw), min(y + tile, hh), rgba('#E7D2B0'))
            x += tile
            col += 1
        y += tile
        row += 1

    # 위쪽 벽(타일 벽 + 몰딩). 화면 위쪽 여백까지 벽이 이어지도록 맵 밖으로 높게 그린다.
    wall_bottom = fmax[1] + 0.25
    wall_top = hh + 1.1
    img.rect(-hw - 0.3, wall_bottom, hw + 0.3, wall_top, rgba('#FFFFFF'))
    by = wall_bottom
    r = 0
    while by < wall_top:
        bx = -hw - 0.3 + (0.25 if r % 2 else 0)
        while bx < hw + 0.3:
            img.rect(bx + 0.02, by + 0.02, bx + 0.48, by + 0.23, rgba('#DDEEF0'), radius=0.03)
            bx += 0.5
        by += 0.25
        r += 1
    img.rect(-hw - 0.3, wall_top, hw + 0.3, hh + 1.8, rgba('#6B4A3E'))
    img.rect(-hw - 0.3, wall_top - 0.15, hw + 0.3, wall_top, rgba('#8A6553'))
    # 선반과 냄비들(장식)
    img.rect(-6.8, hh + 0.2, -3.2, hh + 0.32, rgba('#8A6553'))
    for i, color in enumerate(('#E8524A', '#FFD166', '#4A8FE7')):
        img.rect(-6.4 + i * 1.2, hh + 0.32, -5.8 + i * 1.2, hh + 0.72, rgba(color), radius=0.08)
    img.rect(4.2, hh + 0.2, 7.0, hh + 0.32, rgba('#8A6553'))
    for i in range(4):
        img.ellipse(4.6 + i * 0.7, hh + 0.5, 0.22, 0.18, rgba('#FFFFFF'))
    # 창문(가운데)
    img.rect(0.15, wall_bottom + 0.9, 1.85, hh + 0.75, rgba('#3D2A2E'), radius=0.12)
    img.rect(0.25, wall_bottom + 1.0, 1.75, hh + 0.65, rgba('#9ED8F5'), radius=0.08)
    img.rect(0.97, wall_bottom + 1.0, 1.03, hh + 0.65, rgba('#3D2A2E'))
    img.rect(0.25, (wall_bottom + hh) / 2 + 0.85, 1.75, (wall_bottom + hh) / 2 + 0.91, rgba('#3D2A2E'))

    # 옆/아래 벽
    wall = rgba('#6B4A3E')
    img.rect(-hw - 1.7, -hh - 1.7, -hw + 0.12, hh + 1.7, wall)
    img.rect(hw - 0.12, -hh - 1.7, hw + 1.7, hh + 1.7, wall)
    img.rect(-hw - 1.7, -hh - 1.7, hw + 1.7, -hh + 0.12, wall)
    edge = rgba('#8A6553')
    img.rect(-hw + 0.12, -hh + 0.12, -hw + 0.22, wall_bottom, edge)
    img.rect(hw - 0.22, -hh + 0.12, hw - 0.12, wall_bottom, edge)
    img.rect(-hw + 0.12, -hh + 0.12, hw - 0.12, -hh + 0.22, edge)

    # 바닥 매트(포털 앞)
    p = v(k['portal'])
    img.ellipse(p[0], p[1] - 0.1, 0.95, 0.42, rgba('#C9B8FF', 120))
    return img.result()


def generate(out):
    layout = load_layout()
    defense_background(layout).save(out('Map', 'defense_bg'))
    kitchen_background(layout).save(out('Map', 'kitchen_bg'))
    restaurant().save(out('Map', 'restaurant'))
    portal_ring().save(out('Map', 'portal_ring'))
    portal_base().save(out('Map', 'portal_base'))
    slot_pad().save(out('Map', 'slot_pad'))
    slot_glow().save(out('Map', 'slot_glow'))

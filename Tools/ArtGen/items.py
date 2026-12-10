"""
재료, 요리, 속성 아이콘. Items 폴더(96px, 1유닛=128px → 0.75유닛), Icons 폴더(UI용 128px).
"""
import math

from artkit import Canvas, OUTLINE, rgba, lighten, darken


def steam(c, cx, top, n=3, alpha=170):
    for i in range(n):
        x = cx + (i - (n - 1) / 2) * 12
        pts = [(x + math.sin(t / 6 * math.pi * 2) * 3.5, top - t * 3.2) for t in range(7)]
        c.stroke_line(pts, 3, (255, 255, 255, alpha))


def raw_meat(c, cx=48, cy=50, s=1.0):
    bone = c.rrect_mask(cx + 14 * s, cy - 6 * s, cx + 34 * s, cy + 2 * s, 4 * s)
    c.shape(bone, '#FFF6E8', outline=2.5)
    c.ellipse(cx + 34 * s, cy - 5 * s, 5 * s, 5 * s, '#FFF6E8', outline=2.5)
    c.ellipse(cx + 34 * s, cy + 2 * s, 5 * s, 5 * s, '#FFF6E8', outline=2.5)
    m = c.ellipse_mask(cx - 4 * s, cy, 24 * s, 19 * s)
    c.shape(m, '#F0747E', outline=3, shade=0.2, highlight=0.15)
    pts = [(cx - 14 * s + i * 2.6 * s, cy - 2 * s + math.sin(i / 2) * 6 * s) for i in range(10)]
    c.stroke_line(pts, 3.2 * s, '#FFE1E1')


def raw_fish(c, cx=48, cy=50, s=1.0):
    tail = c.poly_mask([(cx + 18 * s, cy), (cx + 36 * s, cy - 14 * s), (cx + 34 * s, cy + 14 * s)])
    c.shape(tail, '#3D8BD9', outline=2.5)
    body = c.ellipse_mask(cx - 4 * s, cy, 26 * s, 15 * s)
    c.shape(body, '#5AB0F0', outline=3, shade=0.18, highlight=0.2)
    c.fill(c.ellipse_mask(cx - 4 * s, cy + 6 * s, 20 * s, 6 * s), (255, 255, 255, 110))
    c.ellipse(cx - 18 * s, cy - 4 * s, 4 * s, 4 * s, '#FFFFFF')
    c.ellipse(cx - 18 * s, cy - 4 * s, 2.2 * s, 2.2 * s, OUTLINE)
    c.stroke_line([(cx - 8 * s, cy - 8 * s), (cx - 6 * s, cy + 6 * s)], 2 * s, darken('#5AB0F0', 0.25))


def raw_veg(c, cx=48, cy=52, s=1.0):
    m = c.ellipse_mask(cx, cy, 24 * s, 21 * s)
    c.shape(m, '#7FD36A', outline=3, shade=0.2, highlight=0.15)
    for (ox, r) in ((-10, 14), (10, 14), (0, 16)):
        leaf = c.ellipse_mask(cx + ox * s, cy - 6 * s, r * s, 13 * s)
        c.shape(leaf, '#9BE07F', outline=2, shade=0.1, highlight=0.15)
    c.stroke_line([(cx, cy - 16 * s), (cx, cy + 14 * s)], 2.2 * s, '#5BAF4C')


def chopped_meat(c, cx=48, cy=52, s=1.0):
    for (ox, oy) in ((-14, 6), (12, 8), (-1, -8)):
        m = c.rrect_mask(cx + ox * s - 11 * s, cy + oy * s - 9 * s, cx + ox * s + 11 * s, cy + oy * s + 9 * s, 4 * s)
        c.shape(m, '#F0747E', outline=2.5, shade=0.2, highlight=0.15)
        c.fill(c.rrect_mask(cx + ox * s - 8 * s, cy + oy * s - 6 * s, cx + ox * s + 2 * s, cy + oy * s - 2 * s, 2 * s), (255, 225, 225, 200))


def chopped_fish(c, cx=48, cy=52, s=1.0):
    for (ox, oy) in ((-10, 4), (10, -2)):
        m = c.rrect_mask(cx + ox * s - 16 * s, cy + oy * s - 9 * s, cx + ox * s + 16 * s, cy + oy * s + 9 * s, 8 * s)
        c.shape(m, '#FF9E7A', outline=2.5, shade=0.15, highlight=0.2)
        for k in range(3):
            x = cx + ox * s - 8 * s + k * 8 * s
            c.stroke_line([(x, cy + oy * s - 6 * s), (x + 4 * s, cy + oy * s + 6 * s)], 2 * s, (255, 235, 220, 220))


def chopped_veg(c, cx=48, cy=52, s=1.0):
    for (ox, oy, r) in ((-14, 6, 11), (12, 8, 12), (0, -6, 13), (-4, 12, 9)):
        m = c.ellipse_mask(cx + ox * s, cy + oy * s, r * s, r * 0.75 * s)
        c.shape(m, '#8FDB73', outline=2.2, shade=0.2, highlight=0.15)
        c.stroke_line([(cx + ox * s - r * 0.6 * s, cy + oy * s), (cx + ox * s + r * 0.6 * s, cy + oy * s)], 1.6 * s, '#5BAF4C')


def skewer(c, cx=48, cy=52, s=1.0):
    c.stroke_line([(cx - 36 * s, cy + 22 * s), (cx + 36 * s, cy - 22 * s)], 4 * s, OUTLINE)
    c.stroke_line([(cx - 36 * s, cy + 22 * s), (cx + 36 * s, cy - 22 * s)], 2.4 * s, '#E9C38E')
    for k, color in enumerate(('#C8553D', '#E07A3F', '#C8553D')):
        t = (k - 1) * 18
        m = c.rrect_mask(cx + t * s - 11 * s, cy - t * 0.6 * s - 10 * s, cx + t * s + 11 * s, cy - t * 0.6 * s + 10 * s, 5 * s)
        c.shape(m, color, outline=2.5, shade=0.25, highlight=0.12)
        c.ellipse(cx + t * s - 3 * s, cy - t * 0.6 * s - 2 * s, 1.8 * s, 1.8 * s, '#FFD166')
        c.ellipse(cx + t * s + 4 * s, cy - t * 0.6 * s + 3 * s, 1.6 * s, 1.6 * s, '#7A2E22')
    steam(c, cx, cy - 22 * s, 2)


def bowl(c, cx, cy, s, rim, inside):
    body = c.poly_mask([(cx - 32 * s, cy - 4 * s), (cx + 32 * s, cy - 4 * s), (cx + 22 * s, cy + 24 * s), (cx - 22 * s, cy + 24 * s)])
    c.outline(body, 3)
    c.gradient(body, lighten(rim, 0.15), darken(rim, 0.2))
    top = c.ellipse_mask(cx, cy - 4 * s, 32 * s, 10 * s)
    c.outline(top, 3)
    c.fill(top, lighten(rim, 0.3))
    c.fill(c.ellipse_mask(cx, cy - 3 * s, 27 * s, 7 * s), inside)


def soup(c, cx=48, cy=52, s=1.0):
    bowl(c, cx, cy, s, '#4E7FD1', '#8ED3FF')
    c.ellipse(cx - 8 * s, cy - 4 * s, 6 * s, 3 * s, '#FF9E7A', outline=1.6)
    c.ellipse(cx + 9 * s, cy - 2 * s, 4 * s, 2.5 * s, '#FFFFFF', outline=1.2)
    steam(c, cx, cy - 14 * s, 3)


def salad(c, cx=48, cy=52, s=1.0):
    bowl(c, cx, cy, s, '#C99A63', '#7FD36A')
    for (ox, oy, r, color) in ((-12, -10, 9, '#9BE07F'), (8, -12, 10, '#7FD36A'), (0, -16, 8, '#B5EA8F'), (16, -6, 6, '#F0566A'), (-18, -4, 5, '#FFD166')):
        c.ellipse(cx + ox * s, cy + oy * s, r * s, r * 0.8 * s, color, outline=2)


def burnt(c, cx=48, cy=54, s=1.0):
    m = c.mask()
    for (ox, oy, r) in ((-10, 4, 15), (10, 6, 14), (0, -6, 16)):
        c.ellipse_mask(cx + ox * s, cy + oy * s, r * s, r * 0.85 * s, m)
    c.shape(m, '#3A3035', outline=3, shade=0.3, highlight=0.12)
    for (ox, oy) in ((-6, -2), (8, 4)):
        c.ellipse(cx + ox * s, cy + oy * s, 3 * s, 2 * s, '#FF7A3D')
    for i in range(3):
        x = cx + (i - 1) * 13 * s
        pts = [(x + math.sin(t / 5 * math.pi * 2) * 4 * s, cy - 18 * s - t * 3.8 * s) for t in range(7)]
        c.stroke_line(pts, 4 * s, (120, 110, 115, 190))


ITEMS = {
    'raw_meat': raw_meat,
    'raw_fish': raw_fish,
    'raw_veg': raw_veg,
    'chopped_meat': chopped_meat,
    'chopped_fish': chopped_fish,
    'chopped_veg': chopped_veg,
    'skewer': skewer,
    'soup': soup,
    'salad': salad,
    'burnt': burnt,
}


def item_sprite(name, size=96):
    c = Canvas(size, size)
    s = size / 96
    c.shadow(48 * s, 78 * s, 30 * s, 7 * s, alpha=55, blur=2)
    ITEMS[name](c, 48 * s, 50 * s, s)
    return c


# ---------------------------------------------------------------- 속성 아이콘

def element_icon(kind, size=128):
    c = Canvas(size, size)
    s = size / 128
    base = {'fire': '#FF6B3D', 'water': '#3DA5FF', 'grass': '#4CC25A'}[kind]
    circle = c.ellipse_mask(64 * s, 64 * s, 58 * s, 58 * s)
    c.shape(circle, base, outline=4 * s, shade=0.2, highlight=0.25)
    if kind == 'fire':
        flame = c.mask()
        pts = []
        for i in range(41):
            t = i / 40 * math.tau
            r = 30 + 8 * math.sin(3 * t)
            pts.append((64 + math.sin(t) * r * 0.8, 72 - math.cos(t) * r * (1.25 if math.cos(t) > 0 else 0.85)))
        c.poly_mask([(x * s, y * s) for x, y in pts], flame)
        c.shape(flame, '#FFD166', outline=3 * s, shade=0.1, highlight=0.2)
        c.ellipse(64 * s, 82 * s, 12 * s, 14 * s, '#FFF3C4')
    elif kind == 'water':
        drop = c.mask()
        pts = []
        for i in range(41):
            t = i / 40 * math.tau
            x = math.sin(t) * 26 * (1 - max(0, math.cos(t)) * 0.75)
            y = -math.cos(t) * 36
            pts.append((64 + x, 70 + y * (0.9 if y > 0 else 1.1)))
        c.poly_mask([(x * s, y * s) for x, y in pts], drop)
        c.shape(drop, '#D9F1FF', outline=3 * s, shade=0.15, highlight=0.1)
        c.ellipse(56 * s, 76 * s, 6 * s, 9 * s, '#FFFFFF')
    else:
        for (ang, color) in ((-0.6, '#D7F7C2'), (0.6, '#B8EE9C')):
            leaf = c.mask()
            pts = []
            for i in range(31):
                t = i / 30
                w = math.sin(t * math.pi) * 15
                pts.append((t * 46, w))
            pts += [(t * 46, -math.sin(t * math.pi) * 15) for t in [i / 30 for i in range(30, -1, -1)]]
            rot = [(64 + (x * math.cos(ang - math.pi / 2) - y * math.sin(ang - math.pi / 2)) * 1,
                    92 + (x * math.sin(ang - math.pi / 2) + y * math.cos(ang - math.pi / 2))) for x, y in pts]
            c.poly_mask([(x * s, y * s) for x, y in rot], leaf)
            c.shape(leaf, color, outline=3 * s, shade=0.1, highlight=0.1)
        c.stroke_line([(64 * s, 96 * s), (64 * s, 70 * s)], 4 * s, '#3E8E3E')
    return c


def skill_icon(kind, size=128):
    """플레이어 스킬 아이콘: focus=응원 하트, rally=확성기."""
    c = Canvas(size, size)
    s = size / 128
    base = '#FF7A5A' if kind == 'focus' else '#FFC145'
    circle = c.ellipse_mask(64 * s, 64 * s, 58 * s, 58 * s)
    c.shape(circle, base, outline=4 * s, shade=0.2, highlight=0.25)
    if kind == 'focus':
        heart = c.mask()
        c.ellipse_mask(50 * s, 54 * s, 17 * s, 16 * s, heart)
        c.ellipse_mask(78 * s, 54 * s, 17 * s, 16 * s, heart)
        c.poly_mask([(35 * s, 60 * s), (93 * s, 60 * s), (64 * s, 96 * s)], heart)
        c.shape(heart, '#FFFFFF', outline=3 * s, shade=0.08, highlight=0.0)
        for (x, y) in ((92, 30), (34, 32)):
            pts = [(x, y - 9), (x + 3, y - 3), (x + 9, y), (x + 3, y + 3), (x, y + 9), (x - 3, y + 3), (x - 9, y), (x - 3, y - 3)]
            c.fill(c.poly_mask([(px * s, py * s) for px, py in pts]), '#FFF6C9')
    else:
        horn = c.poly_mask([(40 * s, 54 * s), (84 * s, 32 * s), (84 * s, 96 * s), (40 * s, 74 * s)])
        c.shape(horn, '#FFFFFF', outline=3 * s, shade=0.1, highlight=0.0)
        body = c.rrect_mask(28 * s, 52 * s, 44 * s, 76 * s, 4 * s)
        c.shape(body, '#5E6270', outline=3 * s)
        # 확성기 앞쪽으로 퍼지는 소리 물결 세 줄
        for k in range(3):
            r = (14 + k * 9) * s
            angles = [i / 8 * 1.6 - 0.8 for i in range(9)]
            pts = [(92 * s + r * 0.6 * math.cos(a), 64 * s + r * math.sin(a)) for a in angles]
            c.stroke_line(pts, 4 * s, '#FFFFFF')
    return c


def generate(out):
    skill_icon('focus').save(out('Icons', 'icon_skill_focus'))
    skill_icon('rally').save(out('Icons', 'icon_skill_rally'))
    for name in ITEMS:
        item_sprite(name).save(out('Items', name))
        item_sprite(name, 128).save(out('Icons', 'icon_' + name))
    for kind in ('fire', 'water', 'grass'):
        element_icon(kind).save(out('Icons', 'element_' + kind))

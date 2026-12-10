"""
주방 시설 스프라이트(Kitchen 폴더, 1유닛=128px, 기준점은 아래쪽 12% 지점).
모두 위에서 비스듬히 내려다본 모습: 윗면(밝음) + 앞면(어두움).
"""
import os

from PIL import ImageFont

from artkit import Canvas, OUTLINE, rgba, lighten, darken
import items

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
FONT_PATH = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Fonts', 'Paperlogy-Bold.ttf')

W, H = 128, 176
TOP = (6, 34, 122, 112)      # 윗면
FRONT = (6, 100, 122, 168)   # 앞면

WOOD_TOP = '#EBC796'
WOOD_FRONT = '#C48E58'
STEEL_TOP = '#C9CDD6'
STEEL_FRONT = '#8E94A3'


def counter_base(c, top=WOOD_TOP, front=WOOD_FRONT, planks=True):
    c.shadow(64, 166, 60, 9, alpha=80, blur=3)
    fm = c.rrect_mask(*FRONT, 10)
    c.shape(fm, front, outline=3.5, shade=0.18, highlight=0.0)
    tm = c.rrect_mask(*TOP, 12)
    c.shape(tm, top, outline=3.5, shade=0.08, highlight=0.12)
    if planks:
        for y in (60, 86):
            c.stroke_line([(14, y), (114, y)], 1.6, darken(top, 0.12))
        for x in (40, 88):
            c.stroke_line([(x, 118), (x, 160)], 1.6, darken(front, 0.18))


def counter():
    c = Canvas(W, H)
    counter_base(c)
    return c


def board():
    c = Canvas(W, H)
    counter_base(c)
    bm = c.rrect_mask(18, 44, 110, 100, 10)
    c.shape(bm, '#F6E2BC', outline=3, shade=0.1, highlight=0.1)
    c.fill(c.ellipse_mask(98, 54, 4, 4), darken('#F6E2BC', 0.3))
    # 칼
    blade = c.poly_mask([(30, 52), (78, 46), (80, 56), (32, 60)])
    c.shape(blade, '#E6EAF0', outline=2.5, shade=0.12, highlight=0.2)
    handle = c.rrect_mask(78, 44, 104, 58, 4)
    c.shape(handle, '#6B3E2E', outline=2.5)
    return c


def crate(ingredient):
    c = Canvas(W, H)
    c.shadow(64, 166, 60, 9, alpha=80, blur=3)
    fm = c.rrect_mask(*FRONT, 8)
    c.shape(fm, '#B97C47', outline=3.5, shade=0.15)
    tm = c.rrect_mask(*TOP, 10)
    c.shape(tm, '#7A4E2E', outline=3.5, shade=0.0, highlight=0.0)
    inner = c.rrect_mask(16, 44, 112, 104, 8)
    c.fill(inner, '#5A3820')
    # 상자 안 재료 3개
    for (x, y, s) in ((42, 74, 0.55), (84, 72, 0.55), (63, 86, 0.6)):
        getattr(items, ingredient)(c, x, y, s)
    for y in (118, 140):
        c.stroke_line([(10, y), (118, y)], 1.8, darken('#B97C47', 0.22))
    # 앞면 표시
    label = c.ellipse_mask(64, 134, 20, 20)
    c.shape(label, '#FFF6E8', outline=2.5)
    getattr(items, ingredient)(c, 64, 134, 0.36)
    return c


def stove(kind):
    c = Canvas(W, H)
    counter_base(c, STEEL_TOP, '#5E6270', planks=False)
    # 앞면 손잡이
    for x in (34, 64, 94):
        c.ellipse(x, 134, 7, 7, '#2F3138', outline=2)
        c.stroke_line([(x, 128), (x, 133)], 2, '#C9CDD6')
    if kind == 'grill':
        bed = c.rrect_mask(16, 42, 112, 104, 8)
        c.shape(bed, '#3A3035', outline=3, shade=0.1, highlight=0.0)
        c.glow(c.rrect_mask(26, 52, 102, 96, 6), (255, 110, 40, 200), radius=5)
        for x in range(28, 104, 12):
            c.stroke_line([(x, 48), (x, 98)], 3, '#7C7F8C')
        c.stroke_line([(20, 73), (108, 73)], 3, '#7C7F8C')
    else:
        burner = c.ellipse_mask(64, 74, 38, 26)
        c.shape(burner, '#3A3035', outline=3, highlight=0.0)
        c.glow(c.ellipse_mask(64, 78, 30, 18), (90, 160, 255, 200), radius=4)
        # 냄비
        body = c.rrect_mask(30, 48, 98, 96, 12)
        c.shape(body, '#B9C2D0', outline=3.5, shade=0.25, highlight=0.2)
        for x in (22, 106):
            c.ellipse(x, 62, 7, 5, '#5E6270', outline=2.5)
        rim = c.ellipse_mask(64, 50, 34, 10)
        c.shape(rim, '#E2E7EE', outline=3, shade=0.05, highlight=0.0)
        c.fill(c.ellipse_mask(64, 51, 28, 7), '#5E6270')
    return c


def plate_station():
    c = Canvas(W, H)
    counter_base(c)
    plate = c.ellipse_mask(64, 72, 42, 26)
    c.shape(plate, '#FFFFFF', outline=3, shade=0.08, highlight=0.0)
    c.fill(c.ellipse_mask(64, 73, 30, 18), '#F2F4F7')
    return c


def trash():
    c = Canvas(W, H)
    c.shadow(64, 164, 46, 9, alpha=80, blur=3)
    body = c.poly_mask([(26, 70), (102, 70), (94, 166), (34, 166)])
    c.shape(body, '#7BA088', outline=3.5, shade=0.2, highlight=0.12)
    for x in (48, 64, 80):
        c.stroke_line([(x, 84), (x - (x - 64) * 0.1, 152)], 2.5, darken('#7BA088', 0.2))
    lid = c.rrect_mask(18, 52, 110, 76, 10)
    c.shape(lid, '#5E8670', outline=3.5, shade=0.1, highlight=0.15)
    knob = c.rrect_mask(52, 40, 76, 56, 6)
    c.shape(knob, '#5E8670', outline=3)
    return c


def delivery():
    """납품대(1x2 유닛, 오른쪽 벽에 세로로 붙는 컨베이어 + 종)."""
    w, h = 128, 304
    c = Canvas(w, h)
    c.shadow(64, 294, 60, 9, alpha=80, blur=3)
    front = c.rrect_mask(6, 228, 122, 296, 10)
    c.shape(front, '#3E8E5E', outline=3.5, shade=0.15)
    top = c.rrect_mask(6, 22, 122, 240, 12)
    c.shape(top, '#5FBF84', outline=3.5, shade=0.08, highlight=0.12)
    belt = c.rrect_mask(20, 34, 108, 226, 8)
    c.shape(belt, '#3A3035', outline=2.5, highlight=0.0, shade=0.0)
    # 벽 안쪽(오른쪽)으로 들어가는 화살표
    for y in range(58, 224, 36):
        c.stroke_line([(52, y - 12), (72, y), (52, y + 12)], 5, '#FFD166')
    # 종
    bell = c.ellipse_mask(100, 30, 15, 12)
    c.shape(bell, '#FFD166', outline=2.5, shade=0.2, highlight=0.2)
    c.ellipse(100, 20, 4, 4, '#E0A800', outline=2)
    # 글자
    try:
        font = ImageFont.truetype(FONT_PATH, 22 * c.ss)
        from PIL import ImageDraw
        d = ImageDraw.Draw(c.img)
        text = '납품'
        bbox = d.textbbox((0, 0), text, font=font)
        tw = bbox[2] - bbox[0]
        d.text((64 * c.ss - tw / 2, 250 * c.ss), text, font=font, fill=rgba('#FFF6E8'), stroke_width=3 * c.ss, stroke_fill=rgba(OUTLINE))
    except OSError:
        pass
    return c


def generate(out):
    counter().save(out('Kitchen', 'station_counter'))
    board().save(out('Kitchen', 'station_board'))
    crate('raw_meat').save(out('Kitchen', 'station_box_meat'))
    crate('raw_fish').save(out('Kitchen', 'station_box_fish'))
    crate('raw_veg').save(out('Kitchen', 'station_box_veg'))
    stove('grill').save(out('Kitchen', 'station_grill'))
    stove('pot').save(out('Kitchen', 'station_pot'))
    plate_station().save(out('Kitchen', 'station_plate'))
    trash().save(out('Kitchen', 'station_trash'))
    delivery().save(out('Kitchen', 'station_delivery'))

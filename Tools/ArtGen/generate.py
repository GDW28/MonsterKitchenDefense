"""
몬스터 키친 디펜스 임시 스프라이트 생성기.

사용법 (프로젝트 루트에서):
    python Tools/ArtGen/generate.py

Assets/_Project/Art/Sprites/<분류>/<이름>.png 로 저장한다.
실제 아트로 바꿀 때는 같은 경로/이름으로 덮어쓰면 씬과 프리팹이 그대로 새 그림을 쓴다.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from artkit import Canvas, OUTLINE, rgba, lighten, darken, face  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Sprites')

TEAM = {
    'blue': '#4A8FE7',
    'red': '#E8524A',
}
SKIN = '#FFD9B8'
WHITE = '#FFFDF8'


def out(category, name):
    return os.path.join(OUT, category, name + '.png')


# ------------------------------------------------------------------ 캐릭터

def chef(team_color):
    """요리사(128x128, 1.28유닛, 발바닥 = 아래에서 6%). 팀 색 조리복 + 흰 앞치마 + 요리사 모자.
    파랑(A)은 짧은 갈색 머리, 빨강(B)은 옆으로 묶은 주황 머리로 색 말고도 구별된다."""
    from shade import Fig, col, mix, cute_eye, smile, blush
    blue = team_color.upper() == TEAM['blue'].upper()
    f = Fig(128, 128, outline='#2A1A22', outline_w=2.4)
    team = col(team_color)
    hair = '#6A4030' if blue else '#C8642E'
    G = 120
    f.ground_shadow(64, G - 1, 26, 6, alpha=0.3)
    # 뒤: 묶은 머리
    if not blue:
        tail = f.ellipse(95, 52, 8, 15, rot=-0.45)
        f.part(tail, hair, gloss=0.4)
        f.part(f.ellipse(89, 40, 4.5, 4.5), '#FFD84A', gloss=0.6, line_w=1.0)
    # 신발
    for sx in (-1, 1):
        f.part(f.ellipse(64 + sx * 11, G - 4, 9, 5.5), '#4B3B3F', gloss=0.5)
    # 몸통(조리복) + 앞치마
    body = f.blob(64, 97, 24, 20, pear=0.12)
    apron = f.blob(64, 104, 16, 14, pear=0.1) & body
    pocket = f.blob(64, 108, 7, 4.5) & apron
    buttons = f.ellipse(57, 86, 1.6, 1.6) | f.ellipse(71, 86, 1.6, 1.6)
    f.part(body, team, decals=[(apron, '#FFFDF8', 1.0), (pocket, '#EDE4D8', 1.0), (buttons, mix(team, '#FFFFFF', 0.6), 1.0)], gloss=0.3)
    # 팔(손은 살구색)
    for sx in (-1, 1):
        f.part(f.ellipse(64 + sx * 25, 94, 7.5, 10, rot=sx * 0.35), team, gloss=0.3)
        f.part(f.ellipse(64 + sx * 27, 103, 5.5, 5.5), '#FFD9B8', gloss=0.2)
    # 스카프
    f.part(f.blob(64, 78, 14, 5), mix(team, '#000000', 0.25), gloss=0.3)
    # 머리
    head = f.ellipse(64, 54, 27, 25)
    f.part(head, '#FFD9B8', gloss=0.25, rim=0.35, rim_col='#FFF2E4')
    # 앞머리(모자 밑)
    bangs = f.blob(64, 37, 26, 12, bumps=5, amp=0.12, phase=0.5 if blue else 1.4) & f.ellipse(64, 50, 28, 26)
    f.part(bangs, hair, gloss=0.5, cast=0.4)
    for sx in (-1, 1):
        f.part(f.ellipse(64 + sx * 25, 50, 5, 9), hair, gloss=0.4)
    for sx in (-1, 1):
        cute_eye(f, 64 + sx * 10, 56, 4.6, iris='#3A2418')
        blush(f, 64 + sx * 17, 63, 4.5, 2.6)
    smile(f, 64, 63, 3.6, open_mouth=True, width=1.3)
    # 모자: 볼록한 윗부분 + 띠
    puffs = None
    for (px, py, r) in ((49, 21, 11), (64, 16, 13), (79, 21, 11), (56, 25, 10), (72, 25, 10)):
        e = f.ellipse(px, py, r, r)
        puffs = e if puffs is None else puffs | e
    f.part(puffs, '#FFFFFF', gloss=0.2, rim=0.3, rim_col='#DDE8FF', shadow_col='#C9CFE0')
    band = f.blob(64, 32, 23, 6.5)
    stripe = f.path([(40, 34.5), (88, 34.5)], 2.6)
    f.part(band, '#FFFFFF', decals=[(stripe, team, 1.0)], gloss=0.1, shadow_col='#C9CFE0')
    return f


def soft_shadow():
    c = Canvas(128, 48)
    c.shadow(64, 24, 46, 13, alpha=95, blur=3)
    return c


# ------------------------------------------------------------------ UI

def ui_rounded(size, radius, color=(255, 255, 255)):
    c = Canvas(size, size)
    c.fill(c.rrect_mask(0.5, 0.5, size - 0.5, size - 0.5, radius), color)
    return c


def ui_frame(size, radius, thickness):
    c = Canvas(size, size)
    outer = c.rrect_mask(0.5, 0.5, size - 0.5, size - 0.5, radius)
    inner = c.rrect_mask(thickness, thickness, size - thickness, size - thickness, max(1, radius - thickness))
    from PIL import ImageChops
    c.fill(ImageChops.subtract(outer, inner), (255, 255, 255))
    return c


def ui_shadow(size, radius, blur):
    c = Canvas(size, size)
    pad = blur * 1.6
    layer_mask = c.rrect_mask(pad, pad, size - pad, size - pad, radius)
    from PIL import ImageFilter
    blurred = layer_mask.filter(ImageFilter.GaussianBlur(blur * c.ss / 2))
    c.fill(blurred, (0, 0, 0, 255))
    return c


def ui_circle(size):
    c = Canvas(size, size)
    c.fill(c.ellipse_mask(size / 2, size / 2, size / 2 - 0.5, size / 2 - 0.5), (255, 255, 255))
    return c


def ui_vertical_fade(h=128):
    c = Canvas(8, h, ss=1)
    from PIL import ImageDraw
    d = ImageDraw.Draw(c.img)
    for y in range(h):
        d.line([(0, y), (8, y)], fill=(255, 255, 255, int(255 * (1 - y / (h - 1)))))
    return c


def app_icon():
    """실행 파일 아이콘(256px): 요리사 모자를 쓴 불꼬몽."""
    from monsters import ally
    c = Canvas(256, 256)
    bg = c.rrect_mask(8, 8, 248, 248, 56)
    c.outline(bg, 4)
    c.gradient(bg, '#FFB347', '#FF7A45')
    monster = ally('fire', 1).finish().resize((240, 240))
    hat = chef(TEAM['blue']).finish().crop((32, 0, 96, 40)).resize((128, 80))
    img = c.result()
    img.alpha_composite(monster, (8, 20))
    img.alpha_composite(hat, (64, 22))
    path = out('UI', 'app_icon')
    img.save(path)


def generate_characters():
    for name, color in TEAM.items():
        chef(color).save(out('Characters', f'chef_{name}'))
    soft_shadow().save(out('Characters', 'shadow'))


def ui_mic(off=False):
    """마이크 아이콘(흰색, 게임에서 색을 입힌다)."""
    c = Canvas(96, 96)
    white = (255, 255, 255)
    c.fill(c.rrect_mask(34, 10, 62, 58, 14), white)
    from PIL import ImageChops
    arc = ImageChops.subtract(c.ellipse_mask(48, 46, 26, 24), c.ellipse_mask(48, 46, 20, 18))
    arc = ImageChops.subtract(arc, c.rrect_mask(0, 0, 96, 46, 0))
    c.fill(arc, white)
    c.fill(c.rrect_mask(45, 68, 51, 82, 2), white)
    c.fill(c.rrect_mask(34, 80, 62, 86, 3), white)
    if off:
        c.stroke_line([(18, 14), (78, 82)], 8, (61, 42, 46))
        c.stroke_line([(18, 14), (78, 82)], 5, white)
    return c


def generate_ui():
    app_icon()
    ui_mic().save(out('UI', 'ui_mic'))
    ui_mic(True).save(out('UI', 'ui_mic_off'))
    ui_rounded(96, 28).save(out('UI', 'ui_rounded'))
    ui_rounded(48, 12).save(out('UI', 'ui_rounded_small'))
    ui_rounded(96, 47).save(out('UI', 'ui_pill'))
    ui_frame(96, 28, 5).save(out('UI', 'ui_frame'))
    ui_shadow(128, 30, 14).save(out('UI', 'ui_shadow'))
    ui_circle(128).save(out('UI', 'ui_circle'))
    ui_vertical_fade().save(out('UI', 'ui_fade'))


# ------------------------------------------------------------------ 맵 타일

def tile_grass():
    """64x64 잔디 타일(반복 배치용, 이음새가 보이지 않게 가장자리를 맞춘다)."""
    import random
    c = Canvas(64, 64)
    c.fill(c.rrect_mask(-2, -2, 66, 66, 0), '#8CCB6A')
    rnd = random.Random(7)
    for _ in range(26):
        x, y = rnd.uniform(0, 64), rnd.uniform(0, 64)
        shade = rnd.choice(['#7DBE5C', '#9AD478', '#86C565'])
        for ox in (-64, 0, 64):
            for oy in (-64, 0, 64):
                c.ellipse(x + ox, y + oy, rnd.uniform(2.5, 5), rnd.uniform(1.5, 3), shade)
    for _ in range(10):
        x, y = rnd.uniform(4, 60), rnd.uniform(6, 60)
        c.stroke_line([(x, y), (x - 1.5, y - 4)], 1.2, '#6FAF4F')
        c.stroke_line([(x + 2, y), (x + 3, y - 3.5)], 1.2, '#6FAF4F')
    return c


def tile_floor():
    """64x64 주방 바닥 타일(체크무늬)."""
    c = Canvas(64, 64)
    c.fill(c.rrect_mask(-2, -2, 66, 66, 0), '#F3E3C8')
    for (x, y) in ((0, 0), (32, 32)):
        c.fill(c.rrect_mask(x, y, x + 32, y + 32, 0), '#E8D3B2')
    for (x, y) in ((0, 0), (32, 0), (0, 32), (32, 32)):
        c.fill(c.rrect_mask(x + 1, y + 1, x + 31, y + 31, 3), (255, 255, 255, 18))
    return c


def generate_map():
    import maps
    tile_grass().save(out('Map', 'tile_grass'))
    tile_floor().save(out('Map', 'tile_floor'))
    maps.generate(out)


def generate_kitchen():
    import kitchen
    kitchen.generate(out)


def generate_items():
    import items
    items.generate(out)


def generate_monsters():
    import monsters
    monsters.generate(out)


GROUPS = {
    'characters': generate_characters,
    'monsters': generate_monsters,
    'ui': generate_ui,
    'items': generate_items,
    'kitchen': generate_kitchen,
    'map': generate_map,
}


# 납품받은 그림으로 바꾼 묶음(요리사·아군·적). 인자 없이 실행하면 건너뛰고,
# 이름을 직접 적었을 때만 임시 그림으로 덮어쓴다.
HAND_DRAWN = ('characters', 'monsters')


if __name__ == '__main__':
    names = sys.argv[1:] or [n for n in GROUPS if n not in HAND_DRAWN]
    for n in names:
        GROUPS[n]()
        print('generated', n)

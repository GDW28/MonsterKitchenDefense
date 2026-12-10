"""
효과 스프라이트(FX 폴더, 1유닛=128px). 흰색 스프라이트는 게임에서 색을 입혀 쓴다.
"""
import math

from PIL import ImageChops

from artkit import Canvas, OUTLINE, rgba, lighten, darken


def fireball():
    c = Canvas(56, 56)
    c.glow(c.ellipse_mask(28, 28, 18, 18), (255, 120, 40, 230), radius=5)
    c.fill(c.ellipse_mask(28, 28, 15, 15), '#FF6B3D')
    c.fill(c.ellipse_mask(26, 26, 9, 9), '#FFD166')
    c.fill(c.ellipse_mask(24, 24, 4, 4), '#FFF6C9')
    return c


def waterdrop():
    c = Canvas(56, 56)
    c.glow(c.ellipse_mask(28, 28, 16, 16), (90, 180, 255, 200), radius=4)
    m = c.ellipse_mask(28, 28, 14, 14)
    c.shape(m, '#4FB4FF', outline=2.5, highlight=0.35)
    c.ellipse(23, 22, 4, 3, (255, 255, 255, 220))
    return c


def leaf():
    c = Canvas(56, 56)
    pts = []
    for i in range(21):
        t = i / 20
        pts.append((8 + t * 40, 28 - math.sin(t * math.pi) * 12))
    for i in range(20, -1, -1):
        t = i / 20
        pts.append((8 + t * 40, 28 + math.sin(t * math.pi) * 12))
    m = c.poly_mask(pts)
    c.shape(m, '#7FD36A', outline=2.5, highlight=0.25)
    c.stroke_line([(10, 28), (46, 28)], 2, '#3E8E3E')
    return c


def ring(size=128, thickness=10):
    c = Canvas(size, size)
    outer = c.ellipse_mask(size / 2, size / 2, size / 2 - 2, size / 2 - 2)
    inner = c.ellipse_mask(size / 2, size / 2, size / 2 - 2 - thickness, size / 2 - 2 - thickness)
    c.fill(ImageChops.subtract(outer, inner), (255, 255, 255))
    return c


def soft_circle(size=128):
    c = Canvas(size, size)
    m = c.ellipse_mask(size / 2, size / 2, size / 2 - 10, size / 2 - 10)
    c.glow(m, (255, 255, 255, 255), radius=8)
    c.fill(c.ellipse_mask(size / 2, size / 2, size / 2 - 18, size / 2 - 18), (255, 255, 255, 255))
    return c


def burst():
    c = Canvas(112, 112)
    pts = []
    for i in range(16):
        ang = i / 16 * math.tau
        r = 52 if i % 2 == 0 else 22
        pts.append((56 + math.cos(ang) * r, 56 + math.sin(ang) * r))
    c.fill(c.poly_mask(pts), (255, 255, 255))
    return c


def poof():
    c = Canvas(112, 112)
    m = c.mask()
    for (x, y, r) in ((40, 60, 26), (70, 58, 28), (56, 38, 26), (56, 72, 24)):
        c.ellipse_mask(x, y, r, r, m)
    c.shape(m, '#F4EEF6', outline=3, line_color=(120, 100, 130, 255), shade=0.15, highlight=0.0)
    return c


def vines():
    c = Canvas(128, 96)
    for k in range(4):
        pts = []
        for i in range(25):
            t = i / 24
            x = 12 + t * 104
            y = 60 + math.sin(t * math.pi * 2 + k * 1.4) * 16 - k * 6
            pts.append((x, y))
        c.stroke_line(pts, 7, OUTLINE)
        c.stroke_line(pts, 4.5, '#3E9E46')
    for (x, y) in ((28, 44), (64, 70), (98, 46), (46, 64), (84, 58)):
        m = c.ellipse_mask(x, y, 8, 5)
        c.shape(m, '#8FDB73', outline=2)
    return c


def spark():
    c = Canvas(40, 40)
    pts = [(20, 2), (24, 16), (38, 20), (24, 24), (20, 38), (16, 24), (2, 20), (16, 16)]
    c.fill(c.poly_mask(pts), (255, 255, 255))
    return c


def warning():
    """타기 직전 경고 아이콘(빨간 원 + 느낌표)."""
    c = Canvas(96, 96)
    c.glow(c.ellipse_mask(48, 48, 38, 38), (255, 80, 60, 200), radius=5)
    m = c.ellipse_mask(48, 48, 36, 36)
    c.shape(m, '#E8524A', outline=3.5, highlight=0.25)
    c.fill(c.rrect_mask(42, 20, 54, 58, 6), '#FFFFFF')
    c.fill(c.ellipse_mask(48, 70, 7, 7), '#FFFFFF')
    return c


def pip():
    """레벨 표시용 별(흰색, 게임에서 색을 입힌다)."""
    c = Canvas(64, 64)
    pts = []
    for i in range(10):
        ang = -math.pi / 2 + i * math.pi / 5
        r = 30 if i % 2 == 0 else 13
        pts.append((32 + math.cos(ang) * r, 34 + math.sin(ang) * r))
    m = c.poly_mask(pts)
    c.outline(m, 3, (61, 42, 46, 255))
    c.fill(m, (255, 255, 255))
    return c


def generate(out):
    pip().save(out('FX', 'fx_pip'))
    warning().save(out('FX', 'fx_warning'))
    fireball().save(out('FX', 'fx_fireball'))
    waterdrop().save(out('FX', 'fx_waterdrop'))
    leaf().save(out('FX', 'fx_leaf'))
    ring().save(out('FX', 'fx_ring'))
    ring(256, 5).save(out('FX', 'fx_range'))
    soft_circle().save(out('FX', 'fx_soft'))
    burst().save(out('FX', 'fx_burst'))
    poof().save(out('FX', 'fx_poof'))
    vines().save(out('FX', 'fx_vines'))
    spark().save(out('FX', 'fx_spark'))

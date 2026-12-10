"""
몬스터 키친 디펜스 임시 아트 생성용 그리기 도구.
4배 크기로 그린 뒤 축소해서 가장자리를 부드럽게 만든다(슈퍼샘플링).
"""
import math
import os
from PIL import Image, ImageDraw, ImageFilter, ImageChops

SS = 4
OUTLINE = (61, 42, 46, 255)


def rgba(c, a=255):
    if isinstance(c, str):
        c = c.lstrip('#')
        return (int(c[0:2], 16), int(c[2:4], 16), int(c[4:6], 16), a)
    if len(c) == 3:
        return (c[0], c[1], c[2], a)
    return tuple(c)


def mix(a, b, t):
    a, b = rgba(a), rgba(b)
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(4))


def lighten(c, t):
    return mix(c, (255, 255, 255, rgba(c)[3]), t)


def darken(c, t):
    return mix(c, (0, 0, 0, rgba(c)[3]), t)


class Canvas:
    """좌표는 최종 픽셀 단위로 받고 내부에서 SS배 해서 그린다."""

    def __init__(self, w, h, ss=SS):
        self.w, self.h, self.ss = w, h, ss
        self.img = Image.new('RGBA', (w * ss, h * ss), (0, 0, 0, 0))

    # ---- 좌표 변환 ----
    def _b(self, x0, y0, x1, y1):
        s = self.ss
        return [x0 * s, y0 * s, x1 * s, y1 * s]

    def _p(self, pts):
        s = self.ss
        return [(x * s, y * s) for x, y in pts]

    # ---- 마스크 ----
    def mask(self):
        return Image.new('L', self.img.size, 0)

    def ellipse_mask(self, cx, cy, rx, ry, m=None):
        m = m or self.mask()
        ImageDraw.Draw(m).ellipse(self._b(cx - rx, cy - ry, cx + rx, cy + ry), fill=255)
        return m

    def rrect_mask(self, x0, y0, x1, y1, r, m=None):
        m = m or self.mask()
        ImageDraw.Draw(m).rounded_rectangle(self._b(x0, y0, x1, y1), radius=r * self.ss, fill=255)
        return m

    def poly_mask(self, pts, m=None):
        m = m or self.mask()
        ImageDraw.Draw(m).polygon(self._p(pts), fill=255)
        return m

    def line_mask(self, pts, width, m=None):
        m = m or self.mask()
        d = ImageDraw.Draw(m)
        d.line(self._p(pts), fill=255, width=int(width * self.ss), joint='curve')
        r = width * self.ss / 2
        for x, y in self._p(pts):
            d.ellipse([x - r, y - r, x + r, y + r], fill=255)
        return m

    # ---- 칠하기 ----
    def fill(self, m, color):
        layer = Image.new('RGBA', self.img.size, rgba(color))
        self.img.alpha_composite(Image.composite(layer, Image.new('RGBA', self.img.size, (0, 0, 0, 0)), m))

    def gradient(self, m, top, bottom, y0=None, y1=None):
        """세로 그라데이션을 마스크 안에만 칠한다."""
        bbox = m.getbbox()
        if not bbox:
            return
        y0 = bbox[1] if y0 is None else y0 * self.ss
        y1 = bbox[3] if y1 is None else y1 * self.ss
        top, bottom = rgba(top), rgba(bottom)
        grad = Image.new('RGBA', self.img.size)
        gd = ImageDraw.Draw(grad)
        for y in range(self.img.size[1]):
            t = 0 if y <= y0 else 1 if y >= y1 else (y - y0) / max(1, (y1 - y0))
            gd.line([(0, y), (self.img.size[0], y)], fill=mix(top, bottom, t))
        self.img.alpha_composite(Image.composite(grad, Image.new('RGBA', self.img.size, (0, 0, 0, 0)), m))

    def outline(self, m, width=3, color=OUTLINE):
        """마스크 바깥쪽으로 테두리를 칠한다(마스크보다 먼저 호출)."""
        size = int(width * self.ss) * 2 + 1
        grown = m.filter(ImageFilter.MaxFilter(size if size % 2 else size + 1))
        self.fill(grown, color)

    def shape(self, m, color, outline=3, shade=0.18, highlight=0.22, line_color=OUTLINE):
        """테두리 + 아래쪽 그림자 + 위쪽 하이라이트가 있는 기본 도형."""
        if outline:
            self.outline(m, outline, line_color)
        bbox = m.getbbox()
        if bbox is None:
            return
        top = lighten(color, highlight)
        bottom = darken(color, shade)
        self.gradient(m, top, bottom)

    def stroke_line(self, pts, width, color):
        self.fill(self.line_mask(pts, width), color)

    def ellipse(self, cx, cy, rx, ry, color, outline=0, line_color=OUTLINE):
        m = self.ellipse_mask(cx, cy, rx, ry)
        if outline:
            self.outline(m, outline, line_color)
        self.fill(m, color)
        return m

    def shadow(self, cx, cy, rx, ry, alpha=70, blur=4):
        layer = Image.new('RGBA', self.img.size, (0, 0, 0, 0))
        ImageDraw.Draw(layer).ellipse(self._b(cx - rx, cy - ry, cx + rx, cy + ry), fill=(30, 20, 25, alpha))
        layer = layer.filter(ImageFilter.GaussianBlur(blur * self.ss))
        self.img.alpha_composite(layer)

    def glow(self, m, color, radius=6):
        layer = Image.new('RGBA', self.img.size, rgba(color))
        blurred = m.filter(ImageFilter.GaussianBlur(radius * self.ss))
        self.img.alpha_composite(Image.composite(layer, Image.new('RGBA', self.img.size, (0, 0, 0, 0)), blurred))

    def paste(self, other, x=0, y=0):
        self.img.alpha_composite(other.img, (int(x * self.ss), int(y * self.ss)))

    def result(self):
        return self.img.resize((self.w, self.h), Image.LANCZOS)

    def save(self, path):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        self.result().save(path)
        return path


# ---- 공용 그림 조각 ----

def face(c, cx, cy, scale=1.0, mood='happy', eye_color=(40, 28, 32)):
    """귀여운 얼굴(눈, 볼터치, 입)."""
    ex = 9 * scale
    ey = cy - 1 * scale
    if mood == 'happy':
        for sx in (-1, 1):
            c.ellipse(cx + sx * ex, ey, 3.2 * scale, 4.2 * scale, eye_color)
            c.ellipse(cx + sx * ex + 1.1 * scale, ey - 1.6 * scale, 1.2 * scale, 1.3 * scale, (255, 255, 255))
        for sx in (-1, 1):
            c.ellipse(cx + sx * (ex + 5 * scale), ey + 6 * scale, 3.6 * scale, 2.2 * scale, (255, 140, 150, 150))
        pts = [(cx - 4 * scale + i * 8 * scale / 8, cy + 6 * scale + math.sin(i / 8 * math.pi) * 3 * scale) for i in range(9)]
        c.stroke_line(pts, 1.8 * scale, eye_color)


def save_all(items):
    for path, canvas in items:
        canvas.save(path)

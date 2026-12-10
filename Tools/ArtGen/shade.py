"""
입체감 있는 캐릭터용 렌더러(numpy).

도형마다 '부풀린 높이'를 계산해서 표면 방향(법선)을 얻고, 왼쪽 위에서 오는 빛으로 칠한다.
- 부드러운 셀 명암(밝은 면 / 그림자 면 경계가 살짝 번짐) + 하이라이트 + 반짝임
- 그림자 쪽 가장자리에 반사광(림 라이트)
- 위에 그린 도형이 아래 도형에 드리우는 접촉 그림자
- 도형 경계의 안쪽 선 + 전체 실루엣의 굵은 바깥 선(색이 있는 테두리)
- 빛나는 부분(불꽃, 용암, 눈)은 따로 모아서 마지막에 번지는 빛을 더한다
4배 크기로 그린 뒤 줄여서 가장자리를 부드럽게 한다(알파를 곱한 상태로 줄여 테두리가 지저분해지지 않게).
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

SS = 4
LIGHT = np.array([-0.5, -0.78, 0.85])
LIGHT = LIGHT / np.linalg.norm(LIGHT)
HALF = LIGHT + np.array([0.0, 0.0, 1.0])
HALF = HALF / np.linalg.norm(HALF)
SHADOW_TINT = np.array([0.30, 0.18, 0.42])


def col(c):
    """'#RRGGBB' / (r, g, b) → 0~1 numpy 색"""
    if isinstance(c, np.ndarray):
        return c.astype(np.float64)
    if isinstance(c, str):
        c = c.lstrip('#')
        return np.array([int(c[i:i + 2], 16) / 255 for i in (0, 2, 4)])
    c = np.array(c[:3], dtype=np.float64)
    return c / 255 if c.max() > 1 else c


def mix(a, b, t):
    return col(a) * (1 - t) + col(b) * t


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


class Shape:
    """0~1 마스크(그리는 해상도 기준). 높이는 필요할 때 계산한다."""

    def __init__(self, fig, m, roundness=1.0, flat=False):
        self.fig = fig
        self.m = np.clip(m, 0, 1)
        self.roundness = roundness
        self.flat = flat

    # 집합 연산
    def __or__(self, other):
        return Shape(self.fig, np.maximum(self.m, other.m), self.roundness, self.flat)

    def __sub__(self, other):
        return Shape(self.fig, self.m * (1 - other.m), self.roundness, self.flat)

    def __and__(self, other):
        return Shape(self.fig, self.m * other.m, self.roundness, self.flat)

    def shifted(self, dx, dy):
        s = self.fig.ss
        return Shape(self.fig, ndimage.shift(self.m, (dy * s, dx * s), order=1), self.roundness, self.flat)

    def bbox(self, pad=0):
        ys, xs = np.nonzero(self.m > 0.01)
        if len(xs) == 0:
            return None
        h, w = self.m.shape
        return (max(0, ys.min() - pad), min(h, ys.max() + pad + 1), max(0, xs.min() - pad), min(w, xs.max() + pad + 1))

    def normals(self, box):
        """부풀린 높이 → 법선. 높이 = 안쪽으로 흐린 마스크를 이용한 부드러운 돔"""
        y0, y1, x0, x1 = box
        m = self.m[y0:y1, x0:x1]
        if self.flat:
            n = np.zeros(m.shape + (3,))
            n[..., 2] = 1
            n[..., 0] = -0.12
            n[..., 1] = -0.18
            return n / np.linalg.norm(n, axis=-1, keepdims=True)
        inside = ndimage.distance_transform_edt(m > 0.5)
        radius = max(2.0, float(inside.max()))
        sigma = max(1.0, radius * 0.38 * self.roundness)
        b = ndimage.gaussian_filter(m, sigma)
        h = np.sqrt(np.clip((b - 0.5) * 2, 0, 1)) * radius * 0.9
        h = ndimage.gaussian_filter(h, max(1.0, self.fig.ss * 0.6))
        gy, gx = np.gradient(h)
        n = np.stack([-gx, -gy, np.ones_like(h)], axis=-1)
        return n / np.linalg.norm(n, axis=-1, keepdims=True)


class Fig:
    def __init__(self, w, h, outline='#2B1B26', outline_w=3.0, ss=SS):
        self.w, self.h, self.ss = w, h, ss
        self.W, self.H = w * ss, h * ss
        self.rgb = np.zeros((self.H, self.W, 3))
        self.a = np.zeros((self.H, self.W))
        self.glow_rgb = np.zeros((self.H, self.W, 3))
        self.outline_col = col(outline)
        self.outline_w = outline_w
        self.under = []  # 실루엣 테두리 밖, 맨 뒤에 깔리는 것(바닥 그림자, 오라)
        yy, xx = np.mgrid[0:self.H, 0:self.W]
        self.xx = (xx + 0.5) / ss
        self.yy = (yy + 0.5) / ss

    # ------------------------------------------------------------ 도형 만들기

    def ellipse(self, cx, cy, rx, ry, rot=0.0, **kw):
        c, s = math.cos(rot), math.sin(rot)
        dx, dy = self.xx - cx, self.yy - cy
        u = (dx * c + dy * s) / rx
        v = (-dx * s + dy * c) / ry
        r = np.sqrt(u * u + v * v)
        edge = 1.0 / (min(rx, ry) * self.ss)
        return Shape(self, np.clip((1 - r) / edge + 0.5, 0, 1), **kw)

    def poly(self, pts, **kw):
        img = Image.new('L', (self.W, self.H), 0)
        ImageDraw.Draw(img).polygon([(x * self.ss, y * self.ss) for x, y in pts], fill=255)
        return Shape(self, np.asarray(img, dtype=np.float64) / 255, **kw)

    def path(self, pts, width, width_end=None, **kw):
        """굵은 선(끝이 둥글다). width_end를 주면 점점 가늘어진다."""
        img = Image.new('L', (self.W, self.H), 0)
        d = ImageDraw.Draw(img)
        n = len(pts)
        for i in range(n):
            t = i / max(1, n - 1)
            w = width if width_end is None else width + (width_end - width) * t
            r = w * self.ss / 2
            x, y = pts[i][0] * self.ss, pts[i][1] * self.ss
            d.ellipse([x - r, y - r, x + r, y + r], fill=255)
            if i + 1 < n:
                t2 = (i + 1) / max(1, n - 1)
                w2 = width if width_end is None else width + (width_end - width) * t2
                x2, y2 = pts[i + 1][0] * self.ss, pts[i + 1][1] * self.ss
                ang = math.atan2(y2 - y, x2 - x) + math.pi / 2
                r2 = w2 * self.ss / 2
                d.polygon([(x + math.cos(ang) * r, y + math.sin(ang) * r), (x2 + math.cos(ang) * r2, y2 + math.sin(ang) * r2),
                           (x2 - math.cos(ang) * r2, y2 - math.sin(ang) * r2), (x - math.cos(ang) * r, y - math.sin(ang) * r)], fill=255)
        return Shape(self, np.asarray(img, dtype=np.float64) / 255, **kw)

    def blob(self, cx, cy, rx, ry, bumps=0, amp=0.0, phase=0.0, pear=0.0, top=0.0, spiky=False, **kw):
        """둥근 몸: pear>0이면 아래가 넓고, top>0이면 위가 뾰족(물방울), bumps/amp로 울퉁불퉁·가시"""
        pts = []
        steps = 240
        for i in range(steps):
            t = i / steps * math.tau
            s = math.sin(t)
            r = 1.0
            if bumps:
                w = math.cos(t * bumps + phase)
                r += amp * ((max(0.0, w) ** 6) if spiky else w)
            x = math.cos(t) * rx * r * (1 + pear * s)
            y = s * ry * r
            if top and s < 0:
                k = (-s) ** 3
                x *= 1 - top * k * 0.85
                y *= 1 + top * k
            pts.append((cx + x, cy + y))
        return self.poly(pts, **kw)

    def flame(self, cx, base_y, width, height, tongues=3, lean=0.0, seed=0):
        """여러 갈래 불꽃(아래가 둥글고 위로 갈수록 뾰족)"""
        rng = np.random.default_rng(seed)
        pts = []
        # 아래 반원
        for i in range(25):
            t = math.pi * i / 24
            pts.append((cx + math.cos(t) * width / 2, base_y + math.sin(t) * width * 0.32))
        # 위쪽 갈래(오른쪽에서 왼쪽으로)
        for k in range(tongues):
            x_l = cx + width / 2 - width * (k + 1) / tongues
            x_r = cx + width / 2 - width * k / tongues
            mid = (k + 0.5) / tongues - 0.5
            tip_h = height * (1 - abs(mid) * 1.1) * (0.85 + rng.random() * 0.3)
            tip_x = (x_l + x_r) / 2 + lean * tip_h * 0.35 + mid * width * 0.25
            valley = base_y - height * 0.22 * (1 - abs(mid))
            pts.append((x_r, valley if k > 0 else base_y))
            pts.append((tip_x + (x_r - tip_x) * 0.35, base_y - tip_h * 0.55))
            pts.append((tip_x, base_y - tip_h))
            pts.append((tip_x - (tip_x - x_l) * 0.25, base_y - tip_h * 0.5))
        pts.append((cx - width / 2, base_y))
        return self.poly(pts)

    def teardrop(self, cx, cy, r, h, lean=0.0, **kw):
        """아래는 둥글고 위는 (lean만큼 기울어진) 뾰족한 끝 — 불꽃 갈래, 물방울, 잎"""
        # 아래 반원(오른쪽 → 바닥 → 왼쪽)
        pts = [(cx + math.cos(math.pi * i / 32) * r, cy + math.sin(math.pi * i / 32) * r) for i in range(33)]
        tip = (cx + lean, cy - h)

        def curve(side):
            p0 = (cx + side * r, cy)
            ctrl = (cx + side * r * 1.05 + lean * 0.2, cy - h * 0.5)
            return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * ctrl[0] + t * t * tip[0],
                     (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * ctrl[1] + t * t * tip[1]) for t in (i / 24 for i in range(25))]

        # 왼쪽 곡선(아래 → 끝), 오른쪽 곡선(끝 → 아래)
        return self.poly(pts + curve(-1) + curve(1)[::-1], **kw)

    def ring_dist(self, cx, cy):
        return np.sqrt((self.xx - cx) ** 2 + (self.yy - cy) ** 2)

    # ------------------------------------------------------------ 칠하기

    def ground_shadow(self, cx, cy, rx, ry, alpha=0.32):
        m = self.ellipse(cx, cy, rx, ry).m
        m = ndimage.gaussian_filter(m, self.ss * 2.2) * alpha
        self.under.append((m, np.array([0.12, 0.08, 0.12]), 'normal'))

    def aura(self, shape_or_m, color, alpha=0.6, blur=6):
        m = shape_or_m.m if isinstance(shape_or_m, Shape) else shape_or_m
        m = ndimage.gaussian_filter(m, self.ss * blur) * alpha
        self.under.append((np.clip(m, 0, 1), col(color), 'add'))

    def part(self, shape, color, *, line=True, line_w=1.4, line_col=None, gloss=0.35, rim=0.45, rim_col=None, cast=0.32,
             decals=(), emissive=None, glow=0.0, glow_col=None, shadow_col=None, light_col=None, ramp=0.5, alpha=1.0,
             gradient=None):
        """
        도형 하나를 칠해서 지금 그림 위에 얹는다.
        decals: [(Shape 또는 마스크, 색, 불투명도)] — 같은 표면 무늬(배, 점, 줄무늬). 명암을 함께 받는다.
        emissive: [(Shape, 색, 세기)] — 빛나는 무늬(명암 없이 밝게, 빛 번짐도 더한다)
        gradient: (위 색, 아래 색) — 기본 색 대신 세로 그라데이션
        """
        box = shape.bbox(pad=int(self.ss * 6))
        if box is None:
            return shape
        y0, y1, x0, x1 = box
        m = shape.m[y0:y1, x0:x1] * alpha
        base = col(color)

        # 1) 아래에 있는 그림에 접촉 그림자
        if cast > 0:
            sh = ndimage.shift(shape.m[y0:y1, x0:x1], (self.ss * 1.6, self.ss * 0.9), order=1)
            sh = ndimage.gaussian_filter(sh, self.ss * 1.6)
            k = np.clip(sh * cast * (1 - m), 0, 0.6)[..., None]
            region = self.rgb[y0:y1, x0:x1]
            self.rgb[y0:y1, x0:x1] = region * (1 - k) + region * SHADOW_TINT * 1.2 * k

        # 2) 표면 색(무늬 포함)
        albedo = np.empty(m.shape + (3,))
        if gradient:
            top, bottom = col(gradient[0]), col(gradient[1])
            ys = np.nonzero(m.max(axis=1) > 0.01)[0]
            t = np.clip((np.arange(m.shape[0]) - ys.min()) / max(1, ys.max() - ys.min()), 0, 1)[:, None, None]
            albedo[:] = top * (1 - t) + bottom * t
        else:
            albedo[:] = base
        for d in decals:
            dm, dc, da = d
            dmask = (dm.m if isinstance(dm, Shape) else dm)[y0:y1, x0:x1] * da
            albedo = albedo * (1 - dmask[..., None]) + col(dc) * dmask[..., None]

        # 3) 빛
        n = shape.normals(box)
        ndl = n @ LIGHT
        ndh = n @ HALF
        lam = np.clip(ndl, 0, 1)
        cel = smoothstep(0.12, 0.34, ndl)
        tone = (cel * (1 - ramp) + lam * ramp)[..., None]
        sc = col(shadow_col) if shadow_col is not None else None
        # 그림자 색: 감마로 어둡게 해서 채도를 지키고 살짝 보라 쪽으로
        shadow = (albedo ** 1.55) * 0.78 * (1 - 0.18) + SHADOW_TINT * 0.18 if sc is None else albedo * 0.0 + sc
        lit = albedo
        out = shadow * (1 - tone) + lit * tone
        hi = smoothstep(0.80, 0.93, ndl)[..., None]
        lc = col(light_col) if light_col is not None else np.array([1.0, 0.97, 0.9])
        out = out * (1 - hi * 0.42) + (albedo * 0.45 + lc * 0.55) * hi * 0.42
        if gloss > 0:
            spec = smoothstep(0.955, 0.985, ndh)[..., None] * gloss
            out = out * (1 - spec) + np.array([1.0, 1.0, 1.0]) * spec
        if rim > 0:
            fres = (1 - np.clip(n[..., 2], 0, 1)) ** 2.2
            back = smoothstep(0.45, -0.15, ndl)
            rc = col(rim_col) if rim_col is not None else mix(albedo.reshape(-1, 3).mean(axis=0), '#FFFFFF', 0.55)
            r = (fres * back * rim)[..., None]
            out = out * (1 - r) + rc * r

        # 4) 빛나는 무늬
        if emissive:
            for e in emissive:
                em, ec, ei = e
                emask = (em.m if isinstance(em, Shape) else em)[y0:y1, x0:x1] * m
                c = col(ec)
                out = out * (1 - emask[..., None]) + c * emask[..., None]
                self.glow_rgb[y0:y1, x0:x1] += c * emask[..., None] * ei
        if glow > 0:
            self.glow_rgb[y0:y1, x0:x1] += col(glow_col if glow_col is not None else color) * m[..., None] * glow

        # 5) 안쪽 선
        if line:
            lcol = col(line_col) if line_col is not None else mix(base * 0.32, self.outline_col, 0.55)
            inside = ndimage.distance_transform_edt(m > 0.5)
            lw = line_w * self.ss
            la = np.clip((lw - inside) / self.ss + 0.5, 0, 1) * m
            out = out * (1 - la[..., None]) + lcol * la[..., None]

        # 6) 얹기
        a_old = self.a[y0:y1, x0:x1]
        mm = m[..., None]
        self.rgb[y0:y1, x0:x1] = out * mm + self.rgb[y0:y1, x0:x1] * (1 - mm)
        self.a[y0:y1, x0:x1] = m + a_old * (1 - m)
        return shape

    def flat(self, shape, color, alpha=1.0):
        """명암 없이 그대로 칠한다(눈 반짝임, 선 등)."""
        m = shape.m * alpha
        self.rgb = self.rgb * (1 - m[..., None]) + col(color) * m[..., None]
        self.a = m + self.a * (1 - m)

    def flat_glow(self, shape, color, alpha=1.0, glow=0.8):
        self.flat(shape, color, alpha)
        self.glow_rgb += col(color) * (shape.m * alpha * glow)[..., None]

    def soft(self, shape, color, alpha=0.5, blur=1.5):
        """흐린 칠(볼터치) — 이미 있는 그림 위에만"""
        m = ndimage.gaussian_filter(shape.m, self.ss * blur) * alpha * self.a
        self.rgb = self.rgb * (1 - m[..., None]) + col(color) * m[..., None]

    def stroke(self, pts, width, color, width_end=None):
        self.flat(self.path(pts, width, width_end), color)

    # ------------------------------------------------------------ 마무리

    def finish(self, glow_radius=5.0, glow_strength=1.0):
        rgb, a = self.rgb, self.a
        # 실루엣 테두리
        if self.outline_w > 0:
            outside = ndimage.distance_transform_edt(a < 0.5)
            ring = np.clip((self.outline_w * self.ss - outside) / self.ss + 0.5, 0, 1)
            rgb, a = self._under(rgb, a, ring, self.outline_col)
        # 뒤에 깔리는 것(바닥 그림자, 오라)
        for m, c, _ in self.under:
            rgb, a = self._under(rgb, a, m, c)
        # 빛 번짐
        if self.glow_rgb.max() > 0:
            g = np.stack([ndimage.gaussian_filter(self.glow_rgb[..., i], self.ss * glow_radius) for i in range(3)], axis=-1) * glow_strength
            g_a = np.clip(g.max(axis=-1), 0, 1)
            premul = rgb * a[..., None] + g
            a = np.clip(a + g_a * (1 - a), 0, 1)
            rgb = np.where(a[..., None] > 0, premul / np.maximum(a[..., None], 1e-6), 0)
        rgb = np.clip(rgb, 0, 1)
        # 알파를 곱한 채로 줄이기
        premul = np.dstack([rgb * a[..., None], a])
        img = Image.fromarray((premul * 255 + 0.5).astype(np.uint8), 'RGBA')
        small = img.resize((self.w, self.h), Image.LANCZOS)
        arr = np.asarray(small, dtype=np.float64) / 255
        sa = arr[..., 3:4]
        out = np.where(sa > 0, arr[..., :3] / np.maximum(sa, 1e-6), 0)
        out = np.clip(out, 0, 1)
        return Image.fromarray((np.dstack([out, sa]) * 255 + 0.5).astype(np.uint8), 'RGBA')

    @staticmethod
    def _under(rgb, a, under_a, under_c):
        """지금 그림을 under 층 위에 얹는다(일반 알파 합성)."""
        premul = rgb * a[..., None] + under_c * (under_a * (1 - a))[..., None]
        na = a + under_a * (1 - a)
        return np.where(na[..., None] > 0, premul / np.maximum(na[..., None], 1e-6), 0), na

    def save(self, path, **kw):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        self.finish(**kw).save(path)
        return path


# ---------------------------------------------------------------- 얼굴

def cute_eye(f, cx, cy, r, iris='#3B2A4A', look=(0.0, 0.0), squish=1.0, lid=0.0):
    """크고 반짝이는 눈: 흰자 없이 큰 눈동자 + 아래쪽이 밝은 홍채 + 반짝임 두 개"""
    ry = r * 1.18 * squish
    eye = f.ellipse(cx, cy, r, ry)
    iris_c = col(iris)
    f.part(eye, iris_c * 0.35, line=False, gloss=0.0, rim=0.0, cast=0.18,
           gradient=(iris_c * 0.25, mix(iris_c, '#FFFFFF', 0.25)), ramp=1.0)
    inner = f.ellipse(cx + look[0] * r * 0.2, cy + ry * 0.28 + look[1] * r * 0.2, r * 0.62, ry * 0.5)
    f.flat(inner & eye, mix(iris_c, '#FFFFFF', 0.35), alpha=0.55)
    f.flat(f.ellipse(cx - r * 0.32 + look[0] * r * 0.15, cy - ry * 0.36, r * 0.42, r * 0.5), '#FFFFFF')
    f.flat(f.ellipse(cx + r * 0.38, cy + ry * 0.38, r * 0.17, r * 0.17), '#FFFFFF', alpha=0.9)
    if lid > 0:
        f.flat(f.ellipse(cx, cy - ry * (1.6 - lid), r * 1.25, ry) & eye, '#2B1B26')


def smile(f, cx, cy, w, color='#3A2230', open_mouth=False, tongue='#FF7B8A', width=1.6):
    if open_mouth:
        pts = [(cx - w + i * 2 * w / 16, cy + math.sin(i / 16 * math.pi) * w * 0.75) for i in range(17)]
        mouth = f.poly([(cx - w, cy)] + pts + [(cx + w, cy)])
        f.flat(mouth, '#5A1E2E')
        f.flat(f.ellipse(cx, cy + w * 0.62, w * 0.55, w * 0.32) & mouth, tongue)
        f.stroke([(cx - w * 1.05, cy - 0.2), (cx + w * 1.05, cy - 0.2)], width, color)
    else:
        pts = [(cx - w + i * 2 * w / 12, cy + math.sin(i / 12 * math.pi) * w * 0.45) for i in range(13)]
        f.stroke(pts, width, color)


def blush(f, cx, cy, rx, ry, color='#FF6F8A', alpha=0.45):
    f.soft(f.ellipse(cx, cy, rx, ry), color, alpha, blur=1.2)

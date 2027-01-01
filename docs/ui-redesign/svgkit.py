# -*- coding: utf-8 -*-
"""极简 SVG 绘图工具：用于生成 CAS VisionHelper 配置页 UI 示意图。

所有坐标均为设计单位（与 VisionHelperUi 的 900x560 设计基准一致）。
输出 SVG 默认放大 1.5 倍（与游戏内 BaseScale 一致）以便截图清晰。
"""
import base64
import math
import os
from xml.sax.saxutils import escape

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ICON_DIR = os.path.join(ROOT, "assets", "ui")
FONT = "'Microsoft YaHei','Noto Sans SC','Segoe UI',sans-serif"

_icon_b64 = {}


def icon_data(name):
    if name not in _icon_b64:
        with open(os.path.join(ICON_DIR, name), "rb") as f:
            _icon_b64[name] = base64.b64encode(f.read()).decode("ascii")
    return _icon_b64[name]


def rgb(hex_color):
    h = hex_color.lstrip("#")
    return int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)


def hexof(r, g, b):
    return "%02X%02X%02X" % (round(r), round(g), round(b))


def lerp_hex(a, b, t):
    ar, ag, ab = rgb(a)
    br, bg, bb = rgb(b)
    return hexof(ar + (br - ar) * t, ag + (bg - ag) * t, ab + (bb - ab) * t)


class Svg:
    def __init__(self, w, h, scale=1.5, bg="#0C0E11"):
        self.w = w
        self.h = h
        self.scale = scale
        self.bg = bg
        self.body = []
        self.filters = set()

    # ------------------------------------------------------------------ 基础
    def add(self, s):
        self.body.append(s)

    def _tint(self, color):
        key = color.lstrip("#").upper()
        self.filters.add(key)
        return key

    def rect(self, x, y, w, h, r=0, fill="none", stroke=None, sw=1, opacity=1.0, dash=None):
        attrs = [
            'x="%.2f"' % x, 'y="%.2f"' % y, 'width="%.2f"' % w, 'height="%.2f"' % h,
            'rx="%.2f"' % r, 'ry="%.2f"' % r
        ]
        if fill is not None:
            attrs.append('fill="%s"' % (fill if fill.startswith("url(") or fill == "none" else fill))
        if stroke is not None:
            attrs.append('stroke="%s" stroke-width="%.2f"' % (stroke, sw))
        if opacity < 1.0:
            attrs.append('opacity="%.3f"' % opacity)
        if dash:
            attrs.append('stroke-dasharray="%s"' % dash)
        self.add("<rect %s/>" % " ".join(attrs))

    def circle(self, cx, cy, r, fill="none", stroke=None, sw=1, opacity=1.0):
        attrs = ['cx="%.2f"' % cx, 'cy="%.2f"' % cy, 'r="%.2f"' % r, 'fill="%s"' % fill]
        if stroke is not None:
            attrs.append('stroke="%s" stroke-width="%.2f"' % (stroke, sw))
        if opacity < 1.0:
            attrs.append('opacity="%.3f"' % opacity)
        self.add("<circle %s/>" % " ".join(attrs))

    def line(self, x1, y1, x2, y2, color, sw=1, opacity=1.0, cap="butt"):
        self.add('<line x1="%.2f" y1="%.2f" x2="%.2f" y2="%.2f" stroke="%s" stroke-width="%.2f" '
                 'stroke-linecap="%s" opacity="%.3f"/>' % (x1, y1, x2, y2, color, sw, cap, opacity))

    def path(self, d, fill="none", stroke=None, sw=1, opacity=1.0, extra=""):
        attrs = ['d="%s"' % d, 'fill="%s"' % fill]
        if stroke is not None:
            attrs.append('stroke="%s" stroke-width="%.2f" stroke-linejoin="round" stroke-linecap="round"' % (stroke, sw))
        if opacity < 1.0:
            attrs.append('opacity="%.3f"' % opacity)
        if extra:
            attrs.append(extra)
        self.add("<path %s/>" % " ".join(attrs))

    def sq_path(self, x, y, w, h, r, n=4.2, steps=18):
        """连续曲率圆角（超椭圆 squircle）路径，四角由平滑曲线连接。"""
        if r <= 0:
            return "M %.2f,%.2f L %.2f,%.2f L %.2f,%.2f L %.2f,%.2f Z" % (
                x, y, x + w, y, x + w, y + h, x, y + h)
        r = min(r, w / 2.0, h / 2.0)
        exp = 2.0 / n
        corners = [
            (x + w - r, y + r, -90.0, 0.0),
            (x + w - r, y + h - r, 0.0, 90.0),
            (x + r, y + h - r, 90.0, 180.0),
            (x + r, y + r, 180.0, 270.0),
        ]
        pts = []
        for cx, cy, a0, a1 in corners:
            for i in range(steps + 1):
                a = math.radians(a0 + (a1 - a0) * i / steps)
                ca, sa = math.cos(a), math.sin(a)
                px = cx + r * (1 if ca >= 0 else -1) * (abs(ca) ** exp)
                py = cy + r * (1 if sa >= 0 else -1) * (abs(sa) ** exp)
                pts.append((px, py))
        return "M " + " L ".join("%.2f,%.2f" % p for p in pts) + " Z"

    def sq(self, x, y, w, h, r, fill="none", stroke=None, sw=1, opacity=1.0, n=4.2, dash=None):
        attrs = ['d="%s"' % self.sq_path(x, y, w, h, r, n), 'fill="%s"' % fill]
        if stroke is not None:
            attrs.append('stroke="%s" stroke-width="%.2f"' % (stroke, sw))
        if opacity < 1.0:
            attrs.append('opacity="%.3f"' % opacity)
        if dash:
            attrs.append('stroke-dasharray="%s"' % dash)
        self.add("<path %s/>" % " ".join(attrs))

    def text(self, x, y, s, size=12, color="#F2F3F5", weight=400, anchor="start", opacity=1.0,
             baseline="central", family=FONT, letter_spacing=None, italic=False):
        attrs = [
            'x="%.2f"' % x, 'y="%.2f"' % y, 'font-size="%.1f"' % size, 'fill="%s"' % color,
            'font-family="%s"' % family, 'font-weight="%d"' % weight,
            'text-anchor="%s"' % anchor, 'dominant-baseline="%s"' % baseline,
        ]
        if opacity < 1.0:
            attrs.append('opacity="%.3f"' % opacity)
        if letter_spacing is not None:
            attrs.append('letter-spacing="%s"' % letter_spacing)
        if italic:
            attrs.append('font-style="italic"')
        self.add("<text %s>%s</text>" % (" ".join(attrs), escape(s)))

    def label(self, x, y, w, h, s, size=12, color="#F2F3F5", weight=400, anchor="left", opacity=1.0,
              pad=0.0):
        if anchor == "left":
            tx = x + pad
        elif anchor == "center":
            tx = x + w / 2.0
        else:
            tx = x + w - pad
        self.text(tx, y + h / 2.0, s, size=size, color=color, weight=weight, anchor=anchor, opacity=opacity)

    def icon(self, x, y, size, name, color="#9AA0A6", opacity=1.0):
        key = self._tint(color)
        self.add('<image x="%.2f" y="%.2f" width="%.2f" height="%.2f" preserveAspectRatio="xMidYMid meet" '
                 'href="data:image/png;base64,%s" filter="url(#tint-%s)" opacity="%.3f"/>'
                 % (x, y, size, size, icon_data(name), key, opacity))

    def begin_group(self, dx=0.0, dy=0.0):
        self._group = (len(self.body), dx, dy)

    def end_group(self):
        start, dx, dy = self._group
        inner = "\n".join(self.body[start:])
        self.body[start:] = ['<g transform="translate(%.2f,%.2f)">\n%s\n</g>' % (dx, dy, inner)]

    # ------------------------------------------------------------------ 输出
    def render(self):
        pre = []
        if self.filters:
            defs = []
            for key in sorted(self.filters):
                r, g, b = rgb(key)
                defs.append(
                    '<filter id="tint-%s" color-interpolation-filters="sRGB">'
                    '<feColorMatrix type="matrix" values="0 0 0 0 %.4f  0 0 0 0 %.4f  0 0 0 0 %.4f  0 0 0 1 0"/>'
                    '</filter>' % (key, r / 255.0, g / 255.0, b / 255.0))
            pre.append("<defs>%s</defs>" % "".join(defs))
        out_w = round(self.w * self.scale)
        out_h = round(self.h * self.scale)
        return ('<?xml version="1.0" encoding="UTF-8"?>\n'
                '<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" '
                'width="%d" height="%d" viewBox="0 0 %d %d">\n'
                '%s\n%s\n</svg>\n' % (
                    out_w, out_h, self.w, self.h, "\n".join(pre), "\n".join(self.body)))

    def save(self, path):
        with open(path, "w", encoding="utf-8") as f:
            f.write(self.render())

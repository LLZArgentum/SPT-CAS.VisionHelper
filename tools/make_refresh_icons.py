"""生成刷新跟踪 HUD 用的两个图标（192×192，纯白 + 透明）：
  refresh-manual.png   环形箭头 + 居中 "I"
  refresh-blocked.png  环形箭头 + 居中 "X"
与现有 ui 图标同样式：粗线、白字、4 倍超采样后缩小成 192。
"""

import math
import os

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets", "ui")

S = 4                 # 超采样倍数
CANVAS = 192
C = CANVAS * S
CX = CY = C // 2

STROKE = 26 * S       # 环线宽
R_OUT = 74 * S
R_IN = R_OUT - STROKE


def ring(draw, start_deg, end_deg):
    """PIL 的 arc 以 3 点为 0°，逆时针增加；这里按屏幕直觉顺时针使用。"""
    box = (CX - R_OUT, CY - R_OUT, CX + R_OUT, CY + R_OUT)
    draw.arc(box, start_deg, end_deg, fill=(255, 255, 255, 255), width=STROKE)


def arrow_head(draw, angle_deg, size=30 * S):
    """在环的某个角度处画顺时针方向的三角箭头。"""
    a = math.radians(angle_deg)
    # 箭头尖沿着切线方向（顺时针）
    tx, ty = math.sin(a), -math.cos(a)
    nx, ny = math.cos(a), math.sin(a)

    tip = (CX + (R_OUT - STROKE * 0.5) * math.cos(a) + tx * size * 0.9,
           CY + (R_OUT - STROKE * 0.5) * math.sin(a) - ty * size * 0.9)
    side = size * 0.85
    p1 = (tip[0] - tx * size - nx * side, tip[1] + ty * size - ny * side)
    p2 = (tip[0] - tx * size + nx * side, tip[1] + ty * size + ny * side)
    draw.polygon([tip, p1, p2], fill=(255, 255, 255, 255))


def draw_ring(draw):
    # 缺口留在右上方，箭头挂在缺口下端（顺时针方向）
    ring(draw, -56, 250)
    arrow_head(draw, -56)


def glyph_i(draw):
    bar_w = 16 * S
    bar_h = 58 * S
    cap_w = 34 * S
    cap_h = 13 * S

    draw.rounded_rectangle((CX - bar_w // 2, CY - bar_h // 2, CX + bar_w // 2, CY + bar_h // 2),
                           radius=3 * S, fill=(255, 255, 255, 255))
    draw.rounded_rectangle((CX - cap_w // 2, CY - bar_h // 2 - cap_h // 2,
                            CX + cap_w // 2, CY - bar_h // 2 + cap_h // 2),
                           radius=3 * S, fill=(255, 255, 255, 255))
    draw.rounded_rectangle((CX - cap_w // 2, CY + bar_h // 2 - cap_h // 2,
                            CX + cap_w // 2, CY + bar_h // 2 + cap_h // 2),
                           radius=3 * S, fill=(255, 255, 255, 255))


def glyph_x(draw):
    arm = 26 * S
    thick = 14 * S
    half = arm // 2

    for sign in (1, -1):
        draw.line((CX - half, CY - half * sign, CX + half, CY + half * sign),
                  fill=(255, 255, 255, 255), width=thick)
        # 圆头
        for px, py in ((CX - half, CY - half * sign), (CX + half, CY + half * sign)):
            draw.ellipse((px - thick // 2, py - thick // 2, px + thick // 2, py + thick // 2),
                         fill=(255, 255, 255, 255))


def glyph_plain_x(draw):
    arm = 30 * S
    thick = 15 * S
    half = arm // 2

    for sign in (1, -1):
        draw.line((CX - half, CY - half * sign, CX + half, CY + half * sign),
                  fill=(255, 255, 255, 255), width=thick)
        for px, py in ((CX - half, CY - half * sign), (CX + half, CY + half * sign)):
            draw.ellipse((px - thick // 2, py - thick // 2, px + thick // 2, py + thick // 2),
                         fill=(255, 255, 255, 255))


def build(name, glyph, with_ring=True):
    img = Image.new("RGBA", (C, C), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    if with_ring:
        draw_ring(draw)

    glyph(draw)
    img = img.resize((CANVAS, CANVAS), Image.LANCZOS)
    img.save(os.path.join(OUT, name))
    print("saved", name)


if __name__ == "__main__":
    build("refresh-manual.png", glyph_i)
    build("refresh-blocked.png", glyph_x)
    build("refresh-off.png", glyph_plain_x, with_ring=False)

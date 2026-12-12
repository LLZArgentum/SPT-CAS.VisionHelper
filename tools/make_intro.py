"""生成模组介绍图（16:9）：绿底模组图标 + 右侧 CAS / 视觉辅助 / VISION HELPER。"""

import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
UI = os.path.join(ROOT, "assets", "ui")
FONT = os.path.join(ROOT, "assets", "fonts", "HarmonyOS_Sans_SC_Regular.ttf")

W, H = 1920, 1080
ACCENT = (118, 185, 0, 255)
TEXT = (242, 243, 245, 255)
TEXT2 = (154, 160, 166, 255)
BG = (18, 20, 23, 255)  # 与配置界面窗口底色 #121417 一致


def font(size):
    return ImageFont.truetype(FONT, size)


def ink(d, s, f, stroke=0):
    bbox = d.textbbox((0, 0), s, font=f, stroke_width=stroke, anchor="la")
    return bbox[2] - bbox[0], bbox[3] - bbox[1], bbox


def put(d, x, y, s, f, fill, stroke=0):
    bbox = d.textbbox((0, 0), s, font=f, stroke_width=stroke, anchor="la")
    d.text((x - bbox[0], y - bbox[1]), s, font=f, fill=fill,
           stroke_width=stroke, stroke_fill=fill, anchor="la")


def build_lockup():
    """在透明层上以 (0,0) 为左上角画整组标识，返回裁剪后的图。"""
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    square = 280
    sx, sy = 0, 0
    d.rectangle((sx, sy, sx + square, sy + square), fill=ACCENT)

    glyph = Image.open(os.path.join(UI, "logo.png")).convert("RGBA")
    glyph = glyph.resize((square // 2, square // 2), Image.LANCZOS)
    layer.alpha_composite(glyph, (sx + square // 4, sy + square // 4))

    cas_font = font(200)
    cas_stroke = 5
    cas_w, cas_h, _ = ink(d, "CAS", cas_font, cas_stroke)
    cas_x = sx + square + 56
    cas_top = sy + square // 2 - cas_h // 2
    put(d, cas_x, cas_top, "CAS", cas_font, TEXT, stroke=cas_stroke)

    zh_font = font(84)
    en_font = font(38)
    tx = cas_x + cas_w + 44

    zh_w, zh_h, _ = ink(d, "视觉辅助", zh_font, 2)
    zh_center_y = sy + square // 2 - 34
    put(d, tx, zh_center_y - zh_h // 2, "视觉辅助", zh_font, TEXT, stroke=2)

    en_w, en_h, _ = ink(d, "VISION HELPER", en_font)
    en_center_y = zh_center_y + zh_h // 2 + 26 + en_h // 2
    put(d, tx + 2, en_center_y - en_h // 2, "VISION HELPER", en_font, TEXT2)

    bbox = layer.getbbox()
    return layer.crop(bbox)


def main():
    lockup = build_lockup()
    canvas = Image.new("RGBA", (W, H), BG)
    x = (W - lockup.width) // 2
    y = (H - lockup.height) // 2
    canvas.alpha_composite(lockup, (x, y))

    out = os.path.join(ROOT, "assets", "intro.png")
    canvas.convert("RGB").save(out, quality=95)
    print("saved", out, canvas.size, "lockup", lockup.size)


if __name__ == "__main__":
    main()

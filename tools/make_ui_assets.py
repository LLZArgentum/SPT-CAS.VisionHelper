"""生成界面用 PNG 资源（白色、透明背景），Unity 里直接 LoadImage 注入。

产物：assets/ui/*.png
  logo.png      96x96   模组图标（镜像 N + 桥线）
  marker.png    96x96   倒三角
  undo.png      96x96   撤销
  back.png      96x96   返回
  close.png     96x96   关闭
  info.png      96x96   详细信息
  cas.png       300x112 像素风 CAS
"""

import os

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets", "ui")
SS = 4  # 超采样
WHITE = (255, 255, 255, 255)


def canvas(size):
    return Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))


def save(img, name, size):
    out = img.resize((size[0], size[1]), Image.LANCZOS)
    out.save(os.path.join(OUT, name))
    print("saved", name)


def line(d, p1, p2, w):
    d.line((p1[0] * SS, p1[1] * SS, p2[0] * SS, p2[1] * SS), fill=WHITE, width=int(w * SS))


def logo():
    img = canvas(96)
    d = ImageDraw.Draw(img)
    # 左右竖线（加粗）
    line(d, (18, 9), (18, 87), 12)
    line(d, (78, 9), (78, 87), 12)
    # 斜线：左下 → 右上
    line(d, (19, 86), (77, 10), 12)
    # 斜线中点 → 右竖线中点
    line(d, (48, 48), (78, 48), 12)
    save(img, "logo.png", (192, 192))


def marker():
    img = canvas(96)
    d = ImageDraw.Draw(img)
    d.polygon([(48 * SS, 80 * SS), (18 * SS, 20 * SS), (78 * SS, 20 * SS)], fill=WHITE)
    save(img, "marker.png", (192, 192))


def undo():
    """撤销：接近整圆的弧，右上留口，末端带向下的小箭头（参考手绘草图）。"""
    img = canvas(96)
    d = ImageDraw.Draw(img)
    import math

    cx = cy = 48
    r = 26

    # 弧：从 4 点钟方向顺时针画到 1 点钟方向，缺口在右侧偏上
    d.arc(((cx - r) * SS, (cy - r) * SS, (cx + r) * SS, (cy + r) * SS),
          60, 340, fill=WHITE, width=int(7 * SS))

    # 箭头：在弧末端（1 点钟方向），顺圆弧方向指向右下
    theta = math.radians(340)
    px_ = cx + r * math.cos(theta)
    py_ = cy + r * math.sin(theta)
    dx = -math.sin(theta)
    dy = math.cos(theta)
    nx, ny = -dy, dx

    tip = (px_ + dx * 13, py_ + dy * 13)
    b1 = (px_ + nx * 9, py_ + ny * 9)
    b2 = (px_ - nx * 9, py_ - ny * 9)

    d.polygon([(tip[0] * SS, tip[1] * SS), (b1[0] * SS, b1[1] * SS), (b2[0] * SS, b2[1] * SS)], fill=WHITE)
    save(img, "undo.png", (192, 192))


def back():
    img = canvas(96)
    d = ImageDraw.Draw(img)
    line(d, (60, 24), (36, 48), 6)
    line(d, (36, 48), (60, 72), 6)
    save(img, "back.png", (192, 192))


def close():
    img = canvas(96)
    d = ImageDraw.Draw(img)
    line(d, (28, 28), (68, 68), 6)
    line(d, (68, 28), (28, 68), 6)
    save(img, "close.png", (192, 192))


def info():
    img = canvas(96)
    d = ImageDraw.Draw(img)
    d.ellipse((18 * SS, 18 * SS, 78 * SS, 78 * SS), outline=WHITE, width=int(5 * SS))
    d.ellipse((45 * SS, 30 * SS, 51 * SS, 36 * SS), fill=WHITE)
    line(d, (48, 44), (48, 66), 6)
    save(img, "info.png", (192, 192))


def refresh_r():
    """刷新配置图标：圆环 + 字母 R + 缺口处小箭头（草图左侧样式）。"""
    import math
    from PIL import ImageFont

    img = canvas(96)
    d = ImageDraw.Draw(img)

    cx = cy = 48
    r = 28
    # 缺口在右下
    d.arc(((cx - r) * SS, (cy - r) * SS, (cx + r) * SS, (cy + r) * SS),
          20, 300, fill=WHITE, width=int(7 * SS))

    # 箭头（弧末端，指向右下）
    theta = math.radians(20)
    px_ = cx + r * math.cos(theta)
    py_ = cy + r * math.sin(theta)
    dx, dy = -math.sin(theta), math.cos(theta)
    nx, ny = -dy, dx
    tip = (px_ + dx * 13, py_ + dy * 13)
    b1 = (px_ + nx * 9, py_ + ny * 9)
    b2 = (px_ - nx * 9, py_ - ny * 9)
    d.polygon([(tip[0] * SS, tip[1] * SS), (b1[0] * SS, b1[1] * SS), (b2[0] * SS, b2[1] * SS)], fill=WHITE)

    font_path = os.path.join(ROOT, "assets", "fonts", "HarmonyOS_Sans_SC_Regular.ttf")
    f = ImageFont.truetype(font_path, 38 * SS)
    d.text((48 * SS, 50 * SS), "R", font=f, fill=WHITE, anchor="mm", stroke_width=int(2 * SS), stroke_fill=WHITE)

    save(img, "refresh.png", (192, 192))


def occlusion_icon():
    """遮挡剔除：一前一后两个小正方形，被挡住的边用虚线（草图右侧样式）。"""
    img = canvas(96)
    back = Image.new("RGBA", img.size, (0, 0, 0, 0))
    bd = ImageDraw.Draw(back)

    def dashed_rect(draw, box, dash=6, gap=4, width=4):
        x0, y0, x1, y1 = box
        step = (dash + gap) * SS
        # 上/下
        x = x0
        while x < x1:
            xe = min(x + dash * SS, x1)
            draw.line((x, y0, xe, y0), fill=WHITE, width=width * SS)
            draw.line((x, y1, xe, y1), fill=WHITE, width=width * SS)
            x += step
        # 左/右
        y = y0
        while y < y1:
            ye = min(y + dash * SS, y1)
            draw.line((x0, y, x0, ye), fill=WHITE, width=width * SS)
            draw.line((x1, y, x1, ye), fill=WHITE, width=width * SS)
            y += step

    dashed_rect(bd, (40 * SS, 14 * SS, 84 * SS, 58 * SS))

    # 用前面的方块遮住 back 的对应区域
    mask = Image.new("L", img.size, 0)
    md = ImageDraw.Draw(mask)
    md.rectangle((14 * SS, 38 * SS, 58 * SS, 82 * SS), fill=255)
    back.paste((0, 0, 0, 0), mask=mask)
    img.alpha_composite(back)

    d = ImageDraw.Draw(img)
    d.rectangle((14 * SS, 38 * SS, 58 * SS, 82 * SS), outline=WHITE, width=int(5 * SS))
    save(img, "occlusion.png", (192, 192))


def plus_icon():
    img = canvas(96)
    d = ImageDraw.Draw(img)
    d.rectangle((42 * SS, 18 * SS, 54 * SS, 78 * SS), fill=WHITE)
    d.rectangle((18 * SS, 42 * SS, 78 * SS, 54 * SS), fill=WHITE)
    save(img, "plus.png", (192, 192))


def gear():
    """齿轮：八个齿 + 圆环。"""
    import math

    img = canvas(96)
    d = ImageDraw.Draw(img)
    cx = cy = 48
    for i in range(8):
        a = math.radians(i * 45)
        x = cx + math.cos(a) * 30
        y = cy + math.sin(a) * 30
        d.rectangle((x - 7 * SS, y - 7 * SS, x + 7 * SS, y + 7 * SS), fill=WHITE)
    d.ellipse((22 * SS, 22 * SS, 74 * SS, 74 * SS), fill=WHITE)
    d.ellipse((36 * SS, 36 * SS, 60 * SS, 60 * SS), fill=(0, 0, 0, 0))
    save(img, "gear.png", (192, 192))


def search_icon():
    """放大镜。"""
    img = canvas(96)
    d = ImageDraw.Draw(img)
    d.ellipse((18 * SS, 18 * SS, 60 * SS, 60 * SS), outline=WHITE, width=int(8 * SS))
    d.line((58 * SS, 58 * SS, 80 * SS, 80 * SS), fill=WHITE, width=int(10 * SS))
    save(img, "search.png", (192, 192))


def preset():
    """预设配置：列表（三条横线 + 左侧方块）。"""
    img = canvas(96)
    d = ImageDraw.Draw(img)
    for i in range(3):
        y = (24 + i * 24) * SS
        d.rectangle((18 * SS, y, 30 * SS, y + 12 * SS), fill=WHITE)
        d.rectangle((40 * SS, y + 2 * SS, 78 * SS, y + 10 * SS), fill=WHITE)
    save(img, "preset.png", (192, 192))


def palette():
    """颜色配置：四宫格。"""
    img = canvas(96)
    d = ImageDraw.Draw(img)
    d.rectangle((20 * SS, 20 * SS, 46 * SS, 46 * SS), outline=WHITE, width=int(5 * SS))
    d.rectangle((50 * SS, 20 * SS, 76 * SS, 46 * SS), outline=WHITE, width=int(5 * SS))
    d.rectangle((20 * SS, 50 * SS, 46 * SS, 76 * SS), outline=WHITE, width=int(5 * SS))
    d.rectangle((50 * SS, 50 * SS, 76 * SS, 76 * SS), outline=WHITE, width=int(5 * SS))
    save(img, "palette.png", (192, 192))


def chevrons():
    for name, points in (
        ("chevron-down", [(30, 38), (48, 58), (66, 38)]),
        ("chevron-up", [(30, 58), (48, 38), (66, 58)]),
    ):
        img = canvas(96)
        d = ImageDraw.Draw(img)
        d.line([(x * SS, y * SS) for x, y in points], fill=WHITE, width=int(8 * SS), joint="curve")
        save(img, name + ".png", (192, 192))


def circle_icon():
    img = canvas(96)
    d = ImageDraw.Draw(img)
    d.ellipse((24 * SS, 24 * SS, 72 * SS, 72 * SS), outline=WHITE, width=int(8 * SS))
    save(img, "circle.png", (192, 192))


def person():
    """敌人/队友：头 + 肩。"""
    img = canvas(96)
    d = ImageDraw.Draw(img)
    d.ellipse((34 * SS, 16 * SS, 62 * SS, 44 * SS), fill=WHITE)
    d.pieslice((20 * SS, 48 * SS, 76 * SS, 104 * SS), 180, 360, fill=WHITE)
    save(img, "person.png", (192, 192))


def flag():
    """地点：旗杆 + 三角旗。"""
    img = canvas(96)
    d = ImageDraw.Draw(img)
    d.rectangle((26 * SS, 14 * SS, 32 * SS, 84 * SS), fill=WHITE)
    d.polygon([(32 * SS, 16 * SS), (76 * SS, 32 * SS), (32 * SS, 48 * SS)], fill=WHITE)
    save(img, "flag.png", (192, 192))


def box():
    """物品：等距立方体。"""
    img = canvas(96)
    d = ImageDraw.Draw(img)
    top = [(48, 14), (78, 32), (48, 50), (18, 32)]
    left = [(18, 32), (48, 50), (48, 84), (18, 66)]
    right = [(78, 32), (48, 50), (48, 84), (78, 66)]
    for poly in (top, left, right):
        d.line([(x * SS, y * SS) for x, y in poly + [poly[0]]], fill=WHITE, width=int(4 * SS), joint="curve")
    save(img, "box.png", (192, 192))


def io():
    """I/O 文本图标（用字体绘制）。"""
    from PIL import ImageFont

    font_path = os.path.join(ROOT, "assets", "fonts", "HarmonyOS_Sans_SC_Regular.ttf")
    img = Image.new("RGBA", (96 * SS, 96 * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    f = ImageFont.truetype(font_path, 52 * SS)
    bbox = d.textbbox((0, 0), "I/O", font=f)
    w = bbox[2] - bbox[0]
    h = bbox[3] - bbox[1]
    x = (96 * SS - w) / 2 - bbox[0]
    y = (96 * SS - h) / 2 - bbox[1]
    d.text((x, y), "I/O", font=f, fill=WHITE, stroke_width=int(1.5 * SS), stroke_fill=WHITE)
    save(img, "io.png", (192, 192))


def beta():
    """字母 B + 下划线（用字体绘制，保证下划线与 B 对齐）。"""
    from PIL import ImageFont

    font_path = os.path.join(ROOT, "assets", "fonts", "HarmonyOS_Sans_SC_Regular.ttf")
    img = Image.new("RGBA", (96 * SS, 96 * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    f = ImageFont.truetype(font_path, 64 * SS)
    bbox = d.textbbox((0, 0), "B", font=f)
    w = bbox[2] - bbox[0]
    h = bbox[3] - bbox[1]
    x = (96 * SS - w) / 2 - bbox[0]
    y = (96 * SS - h) / 2 - bbox[1] - 6 * SS
    d.text((x, y), "B", font=f, fill=WHITE)
    underline_y = y + bbox[3] + 6 * SS
    d.rectangle((x + bbox[0], underline_y, x + bbox[0] + w, underline_y + 3 * SS), fill=WHITE)
    save(img, "beta.png", (192, 192))


def block_cas():
    """像素风 CAS：字母 56 宽、笔画 12、间距 20（基准 300x112）。"""
    img = Image.new("RGBA", (300 * SS, 112 * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    def rect(x, y, w, h):
        d.rectangle((x * SS, y * SS, (x + w) * SS, (y + h) * SS), fill=WHITE)

    s = 12
    # C
    rect(0, 0, 56, s)
    rect(0, 0, s, 112)
    rect(0, 112 - s, 56, s)
    # A
    rect(76, 0, s, 112)
    rect(76 + 56 - s, 0, s, 112)
    rect(76, 0, 56, s)
    rect(76, 52, 56, s)
    # S
    rect(152, 0, 56, s)
    rect(152, 0, s, 52)
    rect(152, 52, 56, s)
    rect(152 + 56 - s, 52, s, 60)
    rect(152, 112 - s, 56, s)

    save(img, "cas.png", (600, 224))


def main():
    os.makedirs(OUT, exist_ok=True)
    logo()
    marker()
    undo()
    back()
    close()
    info()
    io()
    beta()
    chevrons()
    preset()
    palette()
    gear()
    search_icon()
    plus_icon()
    refresh_r()
    occlusion_icon()
    circle_icon()
    person()
    flag()
    box()
    block_cas()


if __name__ == "__main__":
    main()

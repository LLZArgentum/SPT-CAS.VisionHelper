"""1.5x 配置界面预览（与 VisionHelperUi.cs 的 U() 缩放一致）。"""

import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
UI = os.path.join(ROOT, "assets", "ui")
FONT = os.path.join(ROOT, "assets", "fonts", "HarmonyOS_Sans_SC_Regular.ttf")

S = 1.5
W, H = int(900 * S), int(560 * S)
ACCENT = (118, 185, 0, 255)
WINDOW_BG = (18, 20, 23, 255)
SIDEBAR = (23, 25, 28, 255)
DIVIDER = (42, 45, 49, 255)
TEXT = (242, 243, 245, 255)
TEXT2 = (154, 160, 166, 255)
LINK = (140, 199, 64, 255)

RAIL = 56 * S
CX = 88 * S


def f(size):
    return ImageFont.truetype(FONT, int(size))


def t(d, xy, s, size, color, anchor="lm"):
    d.text(xy, s, font=f(size), fill=color, anchor=anchor)


def soft_rect(img, box, radius, color):
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(layer).rounded_rectangle(box, radius=radius, fill=color)
    img.alpha_composite(layer)


def icon(name, size):
    im = Image.open(os.path.join(UI, name + ".png")).convert("RGBA")
    return im.resize((int(size), int(size)), Image.LANCZOS)


def tint(im, color):
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a:
                px[x, y] = (color[0], color[1], color[2], a)
    return im


def rail(img, d, page):
    d.rectangle((0, 0, RAIL - 1, RAIL - 1), fill=ACCENT)
    g = icon("logo", 28 * S)
    img.alpha_composite(g, (int((RAIL - g.width) / 2), int((RAIL - g.height) / 2)))

    def button(y, name, active):
        img.alpha_composite(tint(icon(name, 22 * S), (255, 255, 255, 255) if active else (200, 205, 210, 255)),
                            (int(8 * S + 20 * S - 11 * S), int(y + 20 * S - 11 * S)))

    marker_y = RAIL + 8 * S
    bottom = H - 18 * S
    info_y = bottom - 40 * S
    close_y = bottom - 88 * S
    back_y = bottom - 136 * S
    undo_y = bottom - 184 * S

    button(marker_y, "marker", page == 1)
    button(undo_y, "undo", False)
    button(back_y, "back", False)
    button(close_y, "close", False)
    button(info_y, "info", page == 0)

    sel = marker_y if page == 1 else info_y
    d.rectangle((RAIL - 6, sel + 9, RAIL - 3, sel + 9 + 42), fill=ACCENT)


def toggle(img, d, y, name, title, desc, value):
    if name:
        bs = 34 * S
        by = y + 7 * S
        soft_rect(img, (CX, by, CX + bs - 1, by + bs - 1), 5 * S, (255, 255, 255, 18))
        g = tint(icon(name, 24 * S), TEXT2)
        img.alpha_composite(g, (int(CX + (bs - g.width) / 2), int(by + (bs - g.height) / 2)))

    tx = CX + 48 * S
    t(d, (tx, y + 18 * S), title, 16 * S, TEXT)
    t(d, (tx, y + 43 * S), desc, 11 * S, TEXT2)

    tw, th = 44 * S, 24 * S
    track_x = W - 44 * S - tw
    d.rounded_rectangle((track_x, y + 8 * S, track_x + tw, y + 8 * S + th), radius=12 * S,
                        fill=ACCENT if value else (65, 70, 76, 255))
    kx = track_x + 22 * S if value else track_x + 2 * S
    ks = 20 * S
    d.ellipse((kx, y + 10 * S, kx + ks, y + 10 * S + ks), fill=(255, 255, 255, 255) if value else (184, 189, 194, 255))


def pill(img, d, rect, radius, color):
    soft_rect(img, rect, radius, color)


def badge(img, x, y, name, size=30, icon_size=18):
    soft_rect(img, (x, y, x + size * S, y + size * S), 5 * S, (255, 255, 255, 18))
    g = tint(icon(name, icon_size * S), TEXT2)
    img.alpha_composite(g, (int(x + (size * S - g.width) / 2), int(y + (size * S - g.height) / 2)))


def switch_toggle(img, d, x, y, value, anim=1.0):
    tw, th = 44 * S, 24 * S
    x = x - tw
    col = tuple(int(a + (b - a) * anim) for a, b in zip((65, 70, 76), (118, 185, 0))) + (255,)
    d.rounded_rectangle((x, y, x + tw, y + th), radius=12 * S, fill=col)
    ks = 20 * S
    kx = x + (2 + 20 * anim) * S
    d.ellipse((kx, y + 2 * S, kx + ks, y + 2 * S + ks), fill=(255, 255, 255, 255))


def control(img, d, x, y, w, h, label, center=True):
    soft_rect(img, (x, y, x + w, y + h), 5 * S, (255, 255, 255, 16))
    t(d, (x + w / 2, y + h / 2), label, 11 * S, TEXT2, anchor="mm")


def hotkey_row(img, d, y, name, title, desc, label):
    bs = 34 * S
    by = y + 7 * S
    soft_rect(img, (CX, by, CX + bs - 1, by + bs - 1), 5 * S, (255, 255, 255, 18))
    g = tint(icon(name, 24 * S), TEXT2)
    img.alpha_composite(g, (int(CX + (bs - g.width) / 2), int(by + (bs - g.height) / 2)))

    tx = CX + 48 * S
    t(d, (tx, y + 18 * S), title, 16 * S, TEXT)
    t(d, (tx, y + 43 * S), desc, 11 * S, TEXT2)

    w, h = 72 * S, 24 * S
    control(img, d, W - 44 * S - w, y + 8 * S, w, h, label)


def render_enemy(img, d):
    x = CX
    y = 0

    img.alpha_composite(icon("person", 32 * S), (int(x), int(28 * S)))
    t(d, (x + 42 * S, 28 * S + 17 * S), "敌人/队友标记", 22 * S, TEXT)

    py, ph = 78 * S, 112 * S
    left_w = 470 * S
    gap = 12 * S
    right_w = W - CX - 44 * S - left_w - gap

    # 左预览
    soft_rect(img, (x, py, x + left_w, py + ph), 8 * S, (26, 28, 32, 255))
    ground = py + ph * 0.74
    d.rectangle((x + 10 * S, ground, x + left_w - 10 * S, ground + max(1, S)), fill=(51, 56, 61, 255))
    wall_w, wall_h = 46 * S, 64 * S
    wall_x = x + left_w / 2 + 8 * S
    d.rectangle((wall_x, ground - wall_h, wall_x + wall_w, ground), fill=(66, 71, 78, 255))
    psize = 38 * S
    px_ = x + left_w * 0.36
    img.alpha_composite(tint(icon("person", psize), TEXT), (int(px_ - psize / 2), int(ground - psize)))
    tri = 16 * S
    img.alpha_composite(tint(icon("marker", tri), ACCENT), (int(px_ - tri / 2), int(ground - psize - tri - 6 * S)))
    d.ellipse((px_ - 3 * S, ground - psize - 4 * S, px_ + 3 * S, ground - psize + 2 * S), fill=(255, 255, 255, 255))

    # 右预览（"标准"样式：类型图标代替倒三角）
    rx = x + left_w + gap
    soft_rect(img, (rx, py, rx + right_w, py + ph), 8 * S, (26, 28, 32, 255))
    d.text((rx + right_w / 2, py + 30 * S), "SCAV TEST", font=f(11 * S), fill=TEXT, anchor="mm")
    d.text((rx + right_w / 2, py + 48 * S), "23m", font=f(10 * S), fill=TEXT2, anchor="mm")
    mk = 27 * S
    img.alpha_composite(tint(icon("person", mk), ACCENT),
                        (int(rx + right_w / 2 - mk / 2), int(py + 58 * S)))
    d.ellipse((rx + right_w / 2 - 4 * S, py + 58 * S + mk + 4 * S,
               rx + right_w / 2 + 4 * S, py + 58 * S + mk + 12 * S), fill=(255, 255, 255, 255))

    # 启用行
    ry = 206 * S
    badge(img, x, ry + 4 * S, "io")
    t(d, (x + 48 * S, ry + 9 * S), "启用敌人/队友标记", 15 * S, TEXT)
    t(d, (x + 48 * S, ry + 29 * S), "启用此功能", 10 * S, TEXT2)
    control(img, d, W - 44 * S - 44 * S - 12 * S - 64 * S, ry + 5 * S, 64 * S, 24 * S, "未定义")
    switch_toggle(img, d, W - 44 * S, ry + 5 * S, True)

    # 刷新配置
    hy = 252 * S
    img.alpha_composite(tint(icon("refresh", 24 * S), TEXT2), (int(x), int(hy + 3 * S)))
    t(d, (x + 34 * S, hy + 8 * S), "标记刷新配置", 15 * S, TEXT)
    t(d, (x + 34 * S, hy + 25 * S), "配置标记刷新规则", 10 * S, TEXT2)
    img.alpha_composite(tint(icon("chevron-up", 14 * S), TEXT2), (int(W - 44 * S - 16 * S), int(hy + 7 * S)))

    row = hy + 38 * S
    for label, ctrl, cw in (("刷新策略", "始终", 120), ("强制刷新热键", "未定义", 90),
                            ("刷新周期（秒）", "4", 70), ("渐隐", "完整渐隐", 120)):
        t(d, (x + 34 * S, row + 10 * S), label, 12 * S, TEXT)
        control(img, d, W - 44 * S - cw * S, row - 2 * S, cw * S, 24 * S, ctrl)
        row += 32 * S

    oy = 414 * S
    badge(img, x, oy + 4 * S, "occlusion")
    t(d, (x + 48 * S, oy + 9 * S), "遮挡剔除", 15 * S, TEXT)
    t(d, (x + 48 * S, oy + 29 * S), "剔除被有明显障碍物遮挡的目标", 10 * S, TEXT2)
    switch_toggle(img, d, W - 44 * S, oy + 5 * S, False)

    my_ = 454 * S
    badge(img, x, my_ + 4 * S, "circle")
    t(d, (x + 48 * S, my_ + 9 * S), "精确标记", 15 * S, TEXT)
    t(d, (x + 48 * S, my_ + 29 * S), "使用小圆点标记目标头部", 10 * S, TEXT2)
    switch_toggle(img, d, W - 44 * S, my_ + 5 * S, True)

    # 标记样式
    sy_ = 494 * S
    badge(img, x, sy_ + 4 * S, "marker")
    t(d, (x + 48 * S, sy_ + 9 * S), "标记样式", 15 * S, TEXT)
    t(d, (x + 48 * S, sy_ + 29 * S), "设置标记的基本样式", 10 * S, TEXT2)
    img.alpha_composite(tint(icon("info", 20 * S), TEXT2),
                        (int(W - 44 * S - 100 * S - 26 * S), int(sy_ + 6 * S)))
    control(img, d, W - 44 * S - 100 * S, sy_ + 4 * S, 100 * S, 24 * S, "标准")


def render(page, path):
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rectangle((0, 0, W - 1, H - 1), fill=WINDOW_BG)
    d.rectangle((0, 0, RAIL - 1, H - 1), fill=SIDEBAR)
    rail(img, d, page)

    if page == 0:
        cas_font = f(46 * S)
        d.text((CX - 2 * S, 32 * S + 32 * S), "CAS", font=cas_font, fill=TEXT, anchor="lm",
               stroke_width=1, stroke_fill=TEXT)
        cas_w = d.textlength("CAS", font=cas_font)
        tx = CX - 2 * S + cas_w + 12 * S
        t(d, (tx, 57 * S), "视觉辅助", 19 * S, TEXT)
        t(d, (tx + 1, 78 * S), "VISION HELPER", 9 * S, TEXT2)

        rows = [
            ("目标版本", "SPT-5.0.0-BEM-20261107/1.3.0.1.48558"),
            ("模组版本", "0.3.0+build.55"),
            ("模组打包时间", "2026/11/21-18:10:47"),
        ]
        y = 140 * S
        for label, value in rows:
            t(d, (CX, y + 16 * S), label, 12 * S, TEXT2)
            t(d, (CX + 104 * S, y + 16 * S), value, 13 * S, TEXT)
            vw = d.textlength(value, font=f(13 * S))
            d.rectangle((CX + 104 * S, y + 20 * S, CX + 104 * S + vw, y + 20 * S + max(1, 1 * S)),
                        fill=(255, 255, 255, 56))
            y += 26 * S

        d.rectangle((CX, 232 * S, W - 44 * S, 232 * S), fill=DIVIDER)

        toggle(img, d, 256 * S, "io", "启用模组", "开启模组功能", True)
        toggle(img, d, 342 * S, "beta", "启用测试/未完成功能", "在模组中未完全准备就绪的功能，可能导致游戏崩溃", False)
        hotkey_row(img, d, 428 * S, "gear", "配置页启用热键", "用于打开/关闭配置页的按键（默认 F9）", "F9")

        footer_y = H - 72 * S
        d.rectangle((CX, footer_y, W - 44 * S, footer_y), fill=DIVIDER)
        t(d, (CX, footer_y + 26 * S), "本模组由 CansolAqr_ 制作", 12 * S, TEXT2)
        prefix = "主页 URL："
        t(d, (CX, footer_y + 48 * S), prefix, 12 * S, TEXT2)
        pw = d.textlength(prefix, font=f(12 * S))
        t(d, (CX + pw, footer_y + 48 * S), "https://sns.oddba.cn/users/CZx3n4Rejxt", 12 * S, LINK)
    elif page == 2:
        render_enemy(img, d)
    else:
        img.alpha_composite(icon("marker", 40 * S), (int(CX), int(40 * S)))
        t(d, (CX + 54 * S, 57 * S), "画面标记", 24 * S, TEXT)
        t(d, (CX + 56 * S, 87 * S), "对特定目标生成画面标记", 12 * S, TEXT2)

        card_w = W - CX - 44 * S
        card_h = 84 * S
        gap = 14 * S
        card_y = 126 * S
        cards = [
            ("person", "敌人/队友标记", "在画面中标记敌人/队友的位置"),
            ("flag", "地点标记", "在画面中标记指定地点"),
            ("box", "物品标记", "在画面中标记指定物品的位置"),
        ]
        for i, (icode, title, desc) in enumerate(cards):
            cy = card_y + (card_h + gap) * i
            soft_rect(img, (CX, cy, CX + card_w, cy + card_h), 8 * S, (255, 255, 255, 10))
            bs = 56 * S
            bx = CX + 16 * S
            by = cy + (card_h - bs) / 2
            soft_rect(img, (bx, by, bx + bs, by + bs), 7 * S, (255, 255, 255, 18))
            g = icon(icode, 34 * S)
            img.alpha_composite(g, (int(bx + (bs - g.width) / 2), int(by + (bs - g.height) / 2)))
            t(d, (CX + 88 * S, cy + 31 * S), title, 17 * S, TEXT)
            t(d, (CX + 88 * S, cy + 57 * S), desc, 12 * S, TEXT2)

    img.save(path)
    print("saved", path)


render(0, os.path.join(ROOT, "assets", "ui-mockup.png"))
render(1, os.path.join(ROOT, "assets", "ui-mockup-marker.png"))
render(2, os.path.join(ROOT, "assets", "ui-mockup-enemy.png"))

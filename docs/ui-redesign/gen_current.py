# -*- coding: utf-8 -*-
"""生成「当前 UI」全部页面的示意图（SVG -> PNG）。

页面清单与 VisionHelperUi*.cs 当前实现一致：
 01 详细信息 / 02 画面标记母页 / 03 辅助HUD母页 / 04 健康状态显示
 05 敌人/队友标记（完整滚动内容） / 06 地点标记（完整滚动内容） / 07 物品标记（完整滚动内容）
 08 自定义物品配置 / 09 新建配置弹窗 / 10 颜色配置弹窗 / 11 下拉与提示浮层 / 12 显示位置配置模式
"""
import os
from svgkit import Svg, lerp_hex, rgb

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "current")

# ---------------------------------------------------------------- 配色（取自 VisionHelperUi.cs）
ACCENT = "#76B900"
WINDOW = "#121417"
SIDEBAR = "#17191C"
PANEL = "#1A1C20"
DIVIDER = "#2A2D31"
PRIMARY = "#F2F3F5"
SECONDARY = "#9AA0A6"
LINK = "#8CC740"
TRACK_OFF = "#41464C"
KNOB_OFF = "#B8BDC2"
WALL = "#42474F"
GROUND = "#33383D"
RAIL_ICON = "#C7CCD1"
CONTROL_BG = "rgba(255,255,255,0.06)"
BADGE_BG = "rgba(255,255,255,0.07)"
ROW_BG = "rgba(255,255,255,0.04)"
POPUP_BG = "#282B30"


def dim(color):
    return lerp_hex(color, WINDOW, 0.62)


def hex2(color):
    return "#" + color.lstrip("#").upper()


# ---------------------------------------------------------------- 通用组件（当前圆角：普通圆弧）
def sidebar(svg, page, height):
    svg.rect(0, 0, 56, height, 0, SIDEBAR)
    svg.rect(0, 0, 56, 56, 0, ACCENT)
    svg.icon(14, 14, 28, "logo.png", "#FFFFFF")

    top = [("marker.png", 64, "marker"), ("hud.png", 112, "assist")]
    bottom = height - 18
    buttons = [
        ("undo.png", bottom - 184, "undo"),
        ("back.png", bottom - 136, "back"),
        ("close.png", bottom - 88, "close"),
        ("info.png", bottom - 40, "info"),
    ]
    active_key = "info" if page in ("info",) else ("assist" if page in ("assist", "health") else "marker")
    for name, y, key in top + buttons:
        if key == active_key:
            svg.rect(52, y + 6, 3, 28, 0, ACCENT)
        svg.icon(8 + 9, y + 9, 22, name, RAIL_ICON)


def window(page, height=560, bg=WINDOW):
    svg = Svg(900, height + 24, bg="#0C0E11")
    svg.win_h = height
    svg.rect(0, 0, 900, height + 24, 0, "#0C0E11")
    svg.rect(0, 0, 900, height, 0, bg)
    sidebar(svg, page, height)
    return svg


def badge(svg, x, y, icon, bs=30, isize=18, enabled=True):
    svg.rect(x, y, bs, bs, 5, BADGE_BG, opacity=1.0 if enabled else 0.35)
    svg.icon(x + (bs - isize) / 2.0, y + (bs - isize) / 2.0, isize, icon,
             SECONDARY if enabled else dim(SECONDARY), 1.0 if enabled else 0.35)


def toggle(svg, x, y, value=True, disabled=False, w=44, h=24):
    if disabled:
        track = "#33363B"
        knob = "#6B7078"
    else:
        track = ACCENT if value else TRACK_OFF
        knob = "#FFFFFF" if value else KNOB_OFF
    svg.rect(x, y, w, h, h / 2.0, track)
    kx = x + (w - 22 if value else 2)
    svg.circle(kx + 10, y + h / 2.0, 10, knob)


def chevron(svg, x, y, up=True, enabled=True, size=14):
    svg.icon(x, y, size, "chevron-up.png" if up else "chevron-down.png",
             SECONDARY if enabled else dim(SECONDARY), 1.0 if enabled else 0.35)


def dropdown(svg, x, y, w, h, value, enabled=True):
    svg.rect(x, y, w, h, 5, CONTROL_BG, opacity=1.0 if enabled else 0.35)
    svg.label(x + 8, y, w - 26, h, value, 11, PRIMARY if enabled else dim(PRIMARY))
    svg.icon(x + w - 20, y + h / 2.0 - 6, 12, "chevron-down.png",
             SECONDARY if enabled else dim(SECONDARY), 1.0 if enabled else 0.35)


def keybtn(svg, x, y, w, h, label, disabled=False):
    svg.rect(x, y, w, h, 5, CONTROL_BG, opacity=1.0 if disabled else 1.0)
    svg.label(x, y, w, h, label, 11, dim(SECONDARY) if disabled else SECONDARY, anchor="center",
              opacity=0.6 if disabled else 1.0)


def numinput(svg, x, y, w, h, value, enabled=True):
    svg.rect(x, y, w, h, 5, CONTROL_BG, opacity=1.0 if enabled else 0.35)
    svg.label(x, y, w, h, value, 11, PRIMARY if enabled else dim(PRIMARY), anchor="center")


def small_button(svg, x, y, w, h, label, enabled=True):
    svg.rect(x, y, w, h, 5, CONTROL_BG)
    svg.label(x, y, w, h, label, 11, PRIMARY if enabled else dim(SECONDARY), anchor="center",
              opacity=1.0 if enabled else 0.55)


def row_labels(svg, x, y, title, desc, size=15, on=True, desc_size=10, title_w=420):
    svg.label(x + 48, y, title_w, 24, title, size, PRIMARY if on else dim(PRIMARY))
    svg.label(x + 48, y + 22, 520, 18, desc, desc_size, SECONDARY if on else dim(SECONDARY))


def preset_header(svg, x, y, icon, title, desc, on=True, expanded=True):
    svg.rect(x, y, 768, 30, 6, "rgba(255,255,255,0.0)")
    badge(svg, x, y + 2, icon, 30, 18, on)
    svg.label(x + 48, y - 2, 300, 22, title, 15, PRIMARY if on else dim(PRIMARY))
    svg.label(x + 48, y + 16, 300, 16, desc, 10, SECONDARY if on else dim(SECONDARY))
    chevron(svg, 840, y + 7, expanded, on)
    svg.rect(x, y, 768, 0.001, 0, "none")


def preset_row(svg, x, row_y, name, color_hex, on=True, available=True, toggle_x=812):
    tc = PRIMARY if on else dim(PRIMARY)
    svg.label(x + 16, row_y, 420, 40, name, 14, tc if available else dim(tc))
    sw_x, sw_y = toggle_x - 14 - 24, row_y + 7
    if available:
        svg.rect(sw_x - 1.5, sw_y - 1.5, 27, 27, 6, "rgba(255,255,255,0.28)")
        svg.rect(sw_x, sw_y, 24, 24, 4, "#" + color_hex)
        toggle(svg, toggle_x, row_y + 8, on, False)
    else:
        svg.rect(sw_x, sw_y, 24, 24, 4, "#" + color_hex, opacity=0.35)
        toggle(svg, toggle_x, row_y + 8, False, True)


def corner_info(svg, text):
    svg.text(12, getattr(svg, "win_h", svg.h) + 12, text, 10, "#7A8088")


# ---------------------------------------------------------------- 01 详细信息
def gen_details():
    svg = window("info", 560)
    svg.label(86, 32, 240, 64, "CAS", 46, PRIMARY, weight=700)
    svg.label(186, 44, 300, 26, "视觉辅助", 19, PRIMARY, weight=700)
    svg.label(187, 70, 300, 16, "VISION HELPER", 9, SECONDARY)

    info_y = 140
    rows = [
        ("目标版本", "SPT-5.0.0-BEM-20261203/1.3.5.1.48982"),
        ("模组版本", "0.4.2.5"),
        ("模组打包时间", "2027/01/01-15:00:00"),
    ]
    for i, (k, v) in enumerate(rows):
        y = info_y + i * 26
        svg.label(88, y, 96, 22, k, 12, SECONDARY)
        svg.label(192, y, 560, 22, v, 13, PRIMARY)
        w = max(30, len(v) * 7.3)
        svg.line(192, y + 21, 192 + w, y + 21, "rgba(255,255,255,0.22)", 1)
    svg.line(88, info_y + 92, 856, info_y + 92, DIVIDER, 1)

    toggle_y = info_y + 116  # 256
    # 启用模组
    badge(svg, 88, toggle_y + 7, "io.png")
    svg.label(136, toggle_y, 420, 24, "启用模组", 16, PRIMARY)
    svg.label(136, toggle_y + 28, 560, 20, "开启模组功能", 11, SECONDARY)
    keybtn(svg, 736, toggle_y + 8, 64, 24, "F8")
    toggle(svg, 812, toggle_y + 8, True)

    # 启用测试/未完成功能（置灰，固定开启）
    y2 = toggle_y + 86
    badge(svg, 88, y2 + 7, "beta.png", enabled=False)
    svg.label(136, y2, 420, 24, "启用测试/未完成功能", 16, dim(PRIMARY))
    svg.label(136, y2 + 28, 560, 20, "在模组中未完全准备就绪的功能，可能导致游戏崩溃", 11, dim(SECONDARY))
    toggle(svg, 812, y2 + 8, True, True)

    # 配置页启用热键
    y3 = toggle_y + 172
    badge(svg, 88, y3 + 7, "gear.png")
    svg.label(136, y3, 420, 24, "配置页启用热键", 16, PRIMARY)
    svg.label(136, y3 + 28, 560, 20, "用于打开/关闭配置页的按键（默认 F9）", 11, SECONDARY)
    keybtn(svg, 784, y3 + 8, 72, 24, "F9")

    footer_y = 560 - 72
    svg.line(88, footer_y, 856, footer_y, DIVIDER, 1)
    svg.label(88, footer_y + 16, 460, 20, "本模组由 CansolAqr_ 制作", 12, SECONDARY)
    svg.label(88, footer_y + 38, 120, 20, "主页 URL：", 12, SECONDARY)
    svg.label(88 + 66, footer_y + 38, 420, 20, "https://sns.oddba.cn/users/CZx3n4Rejxt", 12, LINK)
    corner_info(svg, "01 / 详细信息页（PageDetails）")
    svg.save(os.path.join(OUT, "01_details.svg"))


# ---------------------------------------------------------------- 通用卡片母页
def gen_marker_home():
    svg = window("marker", 560)
    svg.icon(88, 40, 40, "marker.png", RAIL_ICON)
    svg.label(142, 40, 420, 34, "画面标记", 24, PRIMARY, weight=700)
    svg.label(144, 76, 520, 22, "对特定目标生成画面标记", 12, SECONDARY)
    cards = [
        ("person.png", "敌人/队友标记", "在画面中标记敌人/队友的位置", 126),
        ("flag.png", "地点标记", "标记任务地点、撤离点、转移点与路径点", 224),
        ("box.png", "物品标记", "在画面中指定物品的位置", 322),
    ]
    for icon, title, desc, y in cards:
        svg.rect(88, y, 768, 84, 8, ROW_BG)
        badge(svg, 88 + 16, y + 14, icon, 56, 34)
        svg.label(88 + 88, y + 18, 500, 26, title, 17, PRIMARY)
        svg.label(88 + 88, y + 46, 620, 22, desc, 12, SECONDARY)
    corner_info(svg, "02 / 画面标记（母页）")
    svg.save(os.path.join(OUT, "02_marker_home.svg"))


def gen_assist_home():
    svg = window("assist", 560)
    svg.icon(88, 40, 40, "hud.png", RAIL_ICON)
    svg.label(142, 40, 420, 34, "辅助HUD", 24, PRIMARY, weight=700)
    svg.label(144, 76, 560, 22, "提供一些额外信息的显示。", 12, SECONDARY)
    svg.rect(88, 126, 768, 84, 8, ROW_BG)
    badge(svg, 104, 140, "pill.png", 56, 34)
    svg.label(176, 144, 500, 26, "健康状态显示", 17, PRIMARY)
    svg.label(176, 172, 620, 22, "在屏幕左上角显示角色的健康状态信息", 12, SECONDARY)
    corner_info(svg, "03 / 辅助HUD（母页）")
    svg.save(os.path.join(OUT, "03_assist_home.svg"))


# ---------------------------------------------------------------- 04 健康状态显示
def gen_health():
    svg = window("health", 560)
    svg.icon(88, 28, 32, "pill.png", RAIL_ICON)
    svg.label(130, 28, 420, 34, "健康状态显示", 22, PRIMARY, weight=700)

    # 预览
    svg.rect(88, 78, 768, 112, 8, PANEL)
    sx, sy = 88 + 24, 78 + 16
    svg.text(sx + 1, sy + 15, "止疼药生效中", 18, "#000000", weight=700, opacity=0.55)
    svg.text(sx + 1 + 118, sy + 15, "125s", 18, "#000000", weight=700, opacity=0.55)
    svg.text(sx, sy + 14, "止疼药生效中", 18, PRIMARY, weight=700)
    svg.text(sx + 118, sy + 14, "125s", 18, PRIMARY, weight=700)

    row_y = 196
    badge(svg, 88, row_y + 4, "pill.png")
    row_labels(svg, 88, row_y, "启用健康状态显示", "在屏幕左上角显示角色的健康状态信息")
    toggle(svg, 812, row_y + 5, True)

    preset_y = row_y + 44
    preset_header(svg, 88, preset_y, "preset.png", "健康状态预设", "配置健康状态显示的各项内容", True, True)
    r1 = preset_y + 34
    svg.label(104, r1, 460, 40, "止疼药生效中（镇静）", 14, PRIMARY)
    toggle(svg, 812, r1 + 8, True)
    r2 = r1 + 42
    svg.label(104, r2, 300, 40, "显示样式", 14, PRIMARY)
    dropdown(svg, 746, r2 + 8, 110, 24, "文字")
    r3 = r2 + 42
    svg.label(104, r3, 300, 40, "配置显示位置", 14, PRIMARY)
    small_button(svg, 784, r3 + 8, 72, 24, "配置")
    corner_info(svg, "04 / 健康状态显示（PageHealth）")
    svg.save(os.path.join(OUT, "04_health.svg"))


# ---------------------------------------------------------------- 标记绘制小工具
def approx_w(txt, fs):
    return sum(fs * 1.0 if ord(c) > 255 else fs * 0.58 for c in txt)


def demo_marker(svg, cx, top_y, lines, color="#D8C46A", icon_name=None, dist="23m", scale=1.0,
                show_distance=True):
    """在当前 UI 预览中模拟一个标记：图标/三角 → 距离行 → 名称行（与 MarkerPainter 一致）。"""
    size = 18 * scale
    if icon_name:
        svg.icon(cx - size * 0.55, top_y, size * 1.1, icon_name, color)
    else:
        svg.path("M %.1f,%.1f L %.1f,%.1f L %.1f,%.1f Z" % (
            cx, top_y, cx - size * 0.55, top_y + size, cx + size * 0.55, top_y + size), color)
    line_h = 17 * scale
    if show_distance and dist:
        svg.text(cx, top_y - line_h * 0.5 - 2 * scale, dist, 12 * scale, "#FFFFFF", weight=700, anchor="middle")
    if lines:
        fs = 13 * scale
        widths = [approx_w(txt, fs) for txt, _ in lines]
        total = sum(widths)
        x = cx - total / 2.0
        cy = top_y - line_h * 1.5 - 2 * scale
        for (txt, col), w in zip(lines, widths):
            svg.text(x, cy, txt, fs, col, weight=700)
            x += w


# ---------------------------------------------------------------- 05 敌人 / 队友标记（完整展开）
def gen_enemy():
    H = 1810
    svg = window("enemy", H)
    svg.icon(88, 28, 32, "person.png", RAIL_ICON)
    svg.label(130, 28, 420, 34, "敌人/队友标记", 22, PRIMARY, weight=700)

    # 预览 1：场景
    px, py, pw, ph = 88, 78, 470, 104
    svg.rect(px, py, pw, ph, 8, PANEL)
    gy = py + ph - 26
    svg.line(px + 10, gy, px + pw - 10, gy, GROUND, 1)
    wall_x, wall_w, wall_h = px + pw / 2 + 8, 46, 64
    svg.rect(wall_x, gy - wall_h, wall_w, wall_h, 2, WALL)
    person_x, person_y = px + 140, gy - 34
    svg.icon(person_x, person_y, 34, "person.png", "#F2F3F5")
    demo_marker(svg, person_x + 17, person_y - 10, [("拾荒者", "#D8C46A"), (" TEST", "#FFFFFF")],
                "#D8C46A", None, "23", 0.72, True)
    # 预览 2：纯标记
    px2 = px + pw + 12
    pw2 = 900 - 88 - 44 - pw - 12
    svg.rect(px2, py, pw2, ph, 8, PANEL)
    demo_marker(svg, px2 + pw2 / 2.0, py + 50, [("拾荒者", "#D8C46A"), (" TEST", "#FFFFFF")],
                "#D8C46A", None, "23", 0.85, True)

    x = 88
    row = 186
    badge(svg, x, row + 4, "io.png")
    row_labels(svg, x, row, "启用敌人/队友标记", "启用此功能")
    keybtn(svg, 736, row + 5, 64, 24, "F7")
    toggle(svg, 812, row + 5, True)

    header = 230
    preset_header(svg, x, header, "refresh.png", "标记刷新配置", "配置标记刷新规则", True, True)
    r = header + 38
    for label, kind, value, enabled in [
        ("刷新策略", "dropdown", "始终", True),
        ("强制刷新热键", "key", "F8", False),
        ("刷新周期（秒）", "num", "4", False),
        ("渐隐", "dropdown", "从不", False),
        ("启用刷新跟踪", "toggle", None, True),
    ]:
        svg.label(x + 34, r - 2, 300, 24, label, 12, PRIMARY if enabled else dim(PRIMARY))
        if kind == "dropdown":
            dropdown(svg, 736, r - 2, 120, 24, value, enabled)
        elif kind == "key":
            keybtn(svg, 766, r - 2, 90, 24, value, not enabled)
        elif kind == "num":
            numinput(svg, 786, r - 2, 70, 24, value, enabled)
        else:
            toggle(svg, 812, r - 2, True)
        r += 28

    occ = 416
    badge(svg, x, occ + 4, "occlusion.png")
    row_labels(svg, x, occ, "遮挡剔除", "剔除被有明显障碍物遮挡的目标")
    toggle(svg, 812, occ + 5, True)

    dist = 454
    badge(svg, x, dist + 4, "circle.png")
    row_labels(svg, x, dist, "标记距离配置", "超过该距离的目标不显示")
    dropdown(svg, 746, dist + 3, 110, 24, "400")

    precise = 492
    badge(svg, x, precise + 4, "circle.png")
    row_labels(svg, x, precise, "精确标记", "使用小圆点标记目标头部")
    toggle(svg, 812, precise + 5, True)

    preset_y = 534
    preset_header(svg, x, preset_y, "preset.png", "敌人/队友标记预设配置", "配置各阵营是否显示与配色", True, True)
    factions = [
        ("PMC USEC", "4AA3FF"), ("PMC BEAR", "FF5C5C"), ("拾荒者（SCAV）", "D8C46A"),
        ("掠夺者（RAIDER）", "FF9430"), ("黑色军团（BLACK DIV）", "FF2E63"), ("游荡者（ROGUE）", "30D5C8"),
        ("狙击手（MARKSMAN）", "FFE14A"), ("BTR", "9AA7B4"), ("平民（CIVILIAN）", "E0E0E0"),
        ("首领（BOSS）", "FF3FD2"), ("保镖（GUARD）", "FFB03F"), ("邪教徒（CULTIST）", "B070FF"),
        ("感染者（INFECTED）", "7FBF5F"), ("其他（OTHER）", "FFFFFF"),
    ]
    fy = preset_y + 32
    for i, (name, col) in enumerate(factions):
        preset_row(svg, x, fy + i * 40, name, col)

    corpse_y = fy + 14 * 40 + 12
    svg.rect(x, corpse_y, 768, 30, 6, "rgba(255,255,255,0)")
    badge(svg, x, corpse_y + 2, "skull.png", 30, 18, True)
    svg.label(x + 48, corpse_y - 2, 420, 22, "显示目标尸体", 15, PRIMARY)
    svg.label(x + 48, corpse_y + 16, 460, 16, "标记被击杀目标的尸体位置", 10, SECONDARY)
    chevron(svg, 840, corpse_y + 7, True, True)
    toggle(svg, 812, corpse_y + 4, True)
    cy = corpse_y + 32
    for i, (name, _) in enumerate(factions):
        row_y = cy + i * 40
        svg.label(x + 16, row_y, 360, 40, name, 14, PRIMARY)
        svg.icon(812 - 8 - 18, row_y + (40 - 18) / 2.0, 18, "io.png", SECONDARY, 1.0)
        toggle(svg, 812, row_y + 8, True)

    style_y = cy + 14 * 40 + 12
    badge(svg, x, style_y + 4, "marker.png")
    row_labels(svg, x, style_y, "标记样式", "设置标记的基本样式")
    svg.icon(812 - 100 - 26, style_y + 6, 20, "info.png", SECONDARY)
    dropdown(svg, 812 - 100, style_y + 4, 100, 24, "标准")

    corner_info(svg, "05 / 敌人/队友标记（内容区全部展开；游戏内为 900×560 滚动视图）")
    svg.save(os.path.join(OUT, "05_enemy.svg"))


# ---------------------------------------------------------------- 06 地点标记（完整展开）
def gen_place():
    H = 896
    svg = window("place", H)
    svg.icon(88, 28, 32, "flag.png", RAIL_ICON)
    svg.label(130, 28, 420, 34, "地点标记", 22, PRIMARY, weight=700)

    # 预览：四个标记
    svg.rect(88, 78, 768, 112, 8, PANEL)
    cols = [
        ("X", None, "安全通道", "在仓库内消灭 Scav", "#B070FF"),
        (None, "exit.png", "十字路口", None, "#4CD964"),
        (None, "exit.png", "通往街道", None, "#FF9F43"),
        (">", None, "路径点", None, "#FFD24C"),
    ]
    pad = 12
    col_w = (768 - pad * 2) / 4.0
    tip_y = 78 + 112 - 12
    for i, (glyph, icon_name, name, info, col) in enumerate(cols):
        cx = 88 + pad + col_w * (i + 0.5)
        if icon_name:
            svg.icon(cx - 11, tip_y - 26, 22, icon_name, col)
        else:
            svg.text(cx, tip_y - 26, glyph, 17, col, weight=700, anchor="middle")
        svg.text(cx, tip_y - 44, name, 13, col, weight=700, anchor="middle")
        if info:
            svg.text(cx, tip_y - 60, info, 11, "#FFFFFF", anchor="middle", opacity=0.92)

    x = 88
    row = 206
    badge(svg, x, row + 4, "io.png")
    row_labels(svg, x, row, "应用地点标记", "启用此功能")
    keybtn(svg, 736, row + 5, 64, 24, "F10")
    toggle(svg, 812, row + 5, True)

    # 刷新配置
    refresh_y = 246
    preset_header(svg, x, refresh_y, "refresh.png", "标记刷新配置", "配置标记刷新规则", True, True)
    r = refresh_y + 38
    for label, kind, value, enabled in [
        ("刷新策略", "dropdown", "始终", True),
        ("强制刷新热键", "key", "F8", False),
        ("刷新周期（秒）", "dropdown", "4", False),
        ("渐隐", "dropdown", "从不", False),
        ("启用刷新跟踪", "toggle", None, True),
    ]:
        svg.label(x + 34, r - 2, 300, 24, label, 12, PRIMARY if enabled else dim(PRIMARY))
        if kind == "dropdown":
            dropdown(svg, 736, r - 2, 120, 24, value, enabled)
        elif kind == "key":
            keybtn(svg, 766, r - 2, 90, 24, value, not enabled)
        else:
            toggle(svg, 812, r - 2, True)
        r += 28

    dist = 432
    badge(svg, x, dist + 4, "circle.png")
    row_labels(svg, x, dist, "标记距离配置", "超过该距离的目标不显示")
    dropdown(svg, 746, dist + 3, 110, 24, "400")

    occ = 472
    badge(svg, x, occ + 4, "occlusion.png")
    row_labels(svg, x, occ, "遮挡剔除", "剔除被有明显障碍物遮挡的目标")
    toggle(svg, 812, occ + 5, True)

    precise = 512
    badge(svg, x, precise + 4, "circle.png")
    row_labels(svg, x, precise, "精确标记", "使用小圆点标记地点中心位置")
    toggle(svg, 812, precise + 5, True)

    section = 556
    preset_header(svg, x, section, "preset.png", "地点标记预设配置", "配置各类地点的显示与配色", True, True)

    def place_row(y, title, desc, color, has_u=False, u_color="#FF6B6B", on=True, locked=False, config_btn=False, hotkey=None):
        tc = PRIMARY if on else dim(PRIMARY)
        dc = SECONDARY if on else dim(SECONDARY)
        svg.label(x + 16, y, 420, 24, title, 15, tc)
        svg.label(x + 16, y + 21, 480, 18, desc, 10, dc)
        toggle_x = 812
        cursor = toggle_x
        if hotkey:
            hx = cursor - 10 - 56
            keybtn(svg, hx, y + 5, 56, 24, hotkey, not on)
            cursor = hx
        if config_btn:
            bx = cursor - 10 - 56
            small_button(svg, bx, y + 5, 56, 24, "配置", on)
            cursor = bx
        if color:
            if has_u:
                sw_a = cursor - 10 - 24
                svg.rect(sw_a - 1.5, y + 3.5, 27, 27, 5, "rgba(255,255,255,0.28)")
                svg.rect(sw_a, y + 5, 24, 24, 4, color)
                svg.label(sw_a - 16, y + 5, 14, 24, "A", 10, dc)
                toggle_u = sw_a - 16 - 12 - 44
                toggle(svg, toggle_u, y + 4, True, not on)
                sw_u = toggle_u - 10 - 24
                svg.rect(sw_u - 1.5, y + 3.5, 27, 27, 5, "rgba(255,255,255,0.28)")
                svg.rect(sw_u, y + 5, 24, 24, 4, u_color, opacity=1.0 if on else 0.45)
                svg.label(sw_u - 16, y + 5, 14, 24, "U", 10, dc)
                cursor = sw_u - 20
            else:
                sw = cursor - 10 - 24
                svg.rect(sw - 1.5, y + 3.5, 27, 27, 5, "rgba(255,255,255,0.28)")
                svg.rect(sw, y + 5, 24, 24, 4, color, opacity=1.0 if on else 0.45)
                cursor = sw
        toggle(svg, toggle_x, y + 4, False if locked else on, (not on) or locked)

    place_row(596, "主线剧情任务地点", "标记主线剧情要求到达或行动的地点", "#FFB347")
    place_row(638, "支线任务地点", "标记支线任务要求到达或行动的地点", "#B070FF")
    place_row(680, "撤离点", "分别控制可用 / 不可用撤离点的显示与配色", "#4CD964", has_u=True, u_color="#FF6B6B")
    place_row(722, "转移点", "分别控制可用 / 不可用转移点的显示与配色", "#FF9F43", has_u=True, u_color="#8A8F98")
    place_row(764, "路径点", "路径点功能暂未开放", "#FFD24C", locked=True)
    place_row(806, "临时路径点", "按热键在脚下记录 / 更新临时路径点", "#FFD24C", config_btn=True, hotkey="F5")

    corner_info(svg, "06 / 地点标记（内容区全部展开；游戏内为 900×560 滚动视图）")
    svg.save(os.path.join(OUT, "06_place.svg"))


# ---------------------------------------------------------------- 07 物品标记（完整展开）
def gen_item():
    H = 924
    svg = window("item", H)
    svg.icon(88, 26, 32, "box.png", RAIL_ICON)
    svg.label(130, 26, 420, 34, "物品标记", 22, PRIMARY, weight=700)

    # 预览
    svg.rect(88, 74, 470, 96, 8, PANEL)
    demo_marker(svg, 88 + 235, 74 + 52, [("TYPE NAME", "#FFB347")], "#FFB347", None, "25", 0.9, True)

    x = 88
    enable = 178
    badge(svg, x, enable + 4, "io.png")
    row_labels(svg, x, enable, "启用物品标记", "启用此功能")
    keybtn(svg, 736, enable + 4, 64, 24, "F6")
    toggle(svg, 812, enable + 4, True)

    header = 216
    svg.rect(x, header, 768, 30, 6, "rgba(255,255,255,0)")
    badge(svg, x, header + 2, "refresh.png")
    svg.label(x + 48, header - 2, 300, 22, "标记刷新配置", 15, PRIMARY)
    svg.label(x + 48, header + 16, 320, 16, "配置标记刷新规则", 10, SECONDARY)
    chevron(svg, 840, header + 7, True, True)
    r = header + 32
    for label, kind, value, enabled in [
        ("刷新策略", "dropdown", "始终", True),
        ("强制刷新热键", "key", "F8", False),
        ("刷新周期（秒）", "num", "4", False),
        ("渐隐", "dropdown", "从不", False),
        ("启用刷新跟踪", "toggle", None, True),
    ]:
        svg.label(x + 34, r - 2, 300, 24, label, 12, PRIMARY if enabled else dim(PRIMARY))
        if kind == "dropdown":
            dropdown(svg, 736, r - 2, 120, 24, value, enabled)
        elif kind == "key":
            keybtn(svg, 766, r - 2, 90, 24, value, not enabled)
        elif kind == "num":
            numinput(svg, 786, r - 2, 70, 24, value, enabled)
        else:
            toggle(svg, 812, r - 2, True)
        r += 28

    occ = 396
    badge(svg, x, occ + 4, "occlusion.png")
    row_labels(svg, x, occ, "遮挡剔除", "剔除被有明显障碍物遮挡的目标")
    toggle(svg, 812, occ + 4, True)

    dist = 432
    badge(svg, x, dist + 4, "circle.png")
    row_labels(svg, x, dist, "标记距离配置", "超过该距离的目标不显示")
    dropdown(svg, 746, dist + 3, 110, 24, "400")

    precise = 468
    badge(svg, x, precise + 4, "circle.png")
    row_labels(svg, x, precise, "精确标记", "使用圆点标记物品位置")
    toggle(svg, 812, precise + 4, True)

    preset_y = 510
    preset_header(svg, x, preset_y, "preset.png", "物品标记预设配置", "配置各物品类别是否显示与配色", True, True)
    cats = [
        ("主线剧情任务物品", "FFB347", True, True),
        ("支线任务物品", "66E0FF", True, True),
        ("主线剧情需求物品", "FFC46B", True, True),
        ("任务需求物品", "7FE08A", True, True),
        ("愿望单物品", "C08CFF", False, False),
        ("3x4安全箱任务要求物品", "FFD24D", False, False),
    ]
    for i, (name, col, visible, avail) in enumerate(cats):
        preset_row(svg, x, preset_y + 34 + i * 40, name, col, visible, avail)

    custom_y = preset_y + 34 + 6 * 40 + 8
    badge(svg, x, custom_y + 4, "box.png")
    row_labels(svg, x, custom_y, "自定义物品配置", "配置自定义物品标记")
    small_button(svg, 792, custom_y + 3, 64, 26, "配置")

    style_y = custom_y + 40
    badge(svg, x, style_y + 4, "marker.png")
    row_labels(svg, x, style_y, "标记样式", "设置标记的基本样式")
    svg.icon(812 - 100 - 26, style_y + 6, 20, "info.png", SECONDARY)
    dropdown(svg, 812 - 100, style_y + 4, 100, 24, "标准")

    corner_info(svg, "07 / 物品标记（内容区全部展开；游戏内为 900×560 滚动视图）")
    svg.save(os.path.join(OUT, "07_item.svg"))


# ---------------------------------------------------------------- 08 自定义物品配置
def gen_item_custom():
    svg = window("custom", 560)
    svg.icon(88, 24, 32, "box.png", RAIL_ICON)
    svg.label(130, 24, 620, 34, "自定义物品配置", 22, PRIMARY, weight=700)
    svg.label(132, 58, 560, 20, "配置自定义物品标记", 11, SECONDARY)

    bar_y = 560 - 52
    list_top = 96
    list_bottom = bar_y - 18
    lx, lw, lh = 88, 768, list_bottom - list_top
    svg.rect(lx, list_top, lw, lh, 8, "rgba(255,255,255,0.03)")

    items = [
        ("可充电电池", "5d9f5d8a86f7741e8b9a1234", "7FE08A"),
        ("印制电路板", "59e35cbb86f7741778269d83", "FFB347"),
        ("工具", "590c2c9c86f774245b1f02b2", "66E0FF"),
    ]
    row_h = 52
    for i, (name, item_id, col) in enumerate(items):
        y = list_top + i * row_h
        svg.rect(lx + 10, y + 8, 32, 32, 4, BADGE_BG)
        svg.icon(lx + 16, y + 14, 20, "box.png", SECONDARY)
        svg.label(lx + 52, y + 6, lw - 140, 20, name, 13, PRIMARY)
        svg.label(lx + 52, y + 26, lw - 140, 16, "ID: " + item_id, 9, SECONDARY)
        # 右侧：× 色块 开关
        toggle_w = 40
        track_x = lw - 14 - toggle_w
        sw_x = track_x - 10 - 24
        del_x = sw_x - 10 - 18
        svg.icon(lx + del_x + 2, y + (row_h - 18) / 2 + 2, 14, "close.png", SECONDARY)
        svg.rect(lx + sw_x, y + (row_h - 24) / 2, 24, 24, 4, "#" + col)
        svg.line(lx + sw_x, y + (row_h - 24) / 2 + 23, lx + sw_x + 24, y + (row_h - 24) / 2 + 23, DIVIDER, 1)
        toggle(svg, lx + track_x, y + (row_h - 22) / 2, True, False, 40, 22)
        svg.line(lx + 10, y + row_h - 1, lx + lw - 10, y + row_h - 1, DIVIDER, 1)

    # 底部工具栏
    svg.label(lx, bar_y, 84, 26, "排序方式", 11, SECONDARY)
    dropdown(svg, lx + 96, bar_y, 170, 26, "名称（A-Z）")
    sx = lx + 290
    svg.rect(sx, bar_y, 300, 26, 5, CONTROL_BG)
    svg.label(sx + 8, bar_y, 284, 26, "输入名称或 ID 关键字", 11, SECONDARY, opacity=0.8)
    for i, ic in enumerate(("search.png", "plus.png")):
        bx = sx + 300 + 10 + i * 36
        svg.rect(bx, bar_y, 26, 26, 5, CONTROL_BG)
        svg.icon(bx + 5, bar_y + 5, 16, ic, PRIMARY)
    corner_info(svg, "08 / 自定义物品配置（PageItemCustom）")
    svg.save(os.path.join(OUT, "08_item_custom.svg"))


# ---------------------------------------------------------------- 09 新建配置弹窗（覆盖在自定义物品页上）
SWATCHES = [
    "FF0000", "FF7F00", "FFFF00", "7FFF00", "00FF00", "00FF7F",
    "00FFFF", "007FFF", "0000FF", "7F00FF", "FF00FF", "FF007F",
    "FFFFFF", "D9D9D9", "B3B3B3", "8C8C8C", "666666", "404040",
    "1A1A1A", "000000", "7F0000", "007F00", "00007F", "7F7F00",
    "7F007F", "007F7F", "FFCCCC", "CCFFCC", "CCCCFF", "FFFFCC",
    "FFCC99", "CC99FF", "99FFCC", "99CCFF", "FF99CC", "76B900",
]


def gen_add_modal():
    svg = window("custom", 560)
    svg.rect(0, 0, 900, 560, 0, "#000000", opacity=0.45)
    px, py, pw, ph = (900 - 720) / 2.0, (560 - 470) / 2.0, 720, 470
    svg.rect(px, py, pw, ph, 10, PANEL)
    # 标题栏
    svg.label(px + 20, py + 14, 400, 30, "新建配置", 18, PRIMARY, weight=700)
    svg.icon(px + pw - 44, py + 14, 26, "close.png", PRIMARY)
    svg.icon(px + pw - 44 - 34, py + 14, 26, "undo.png", PRIMARY)
    svg.icon(px + pw - 44 - 68, py + 14, 26, "plus.png", PRIMARY)

    left_x = px + 20
    val_x = px + 128
    svg.label(left_x, py + 58, 110, 22, "目标物品名称", 12, SECONDARY)
    svg.label(val_x, py + 58, 200, 22, "可充电电池", 12, PRIMARY)
    svg.label(left_x, py + 90, 110, 22, "目标物品ID", 12, SECONDARY)
    svg.label(val_x, py + 90, 230, 22, "5d9f5d8a86f7741e8b9a1234", 11, PRIMARY)
    svg.label(left_x, py + 122, 110, 22, "标记颜色", 12, SECONDARY)
    svg.rect(val_x, py + 120, 110, 26, 5, CONTROL_BG)
    svg.label(val_x + 6, py + 120, 98, 26, "7FE08A", 12, PRIMARY)
    svg.rect(val_x + 110 + 8, py + 120, 26, 26, 4, "#7FE08A")

    grid_x, grid_y, cell, gap = px + 20, py + 160, 44, 6
    for i, col in enumerate(SWATCHES):
        c, r = i % 6, i // 6
        cx = grid_x + (cell + gap) * c
        cy = grid_y + (cell + gap) * r
        svg.rect(cx, cy, cell, cell, 5, "#" + col)
        if col == "7FE08A":
            svg.rect(cx - 2, cy - 2, cell + 4, cell + 4, 7, "none", ACCENT, 2)

    # 右栏
    right_x = px + 360
    list_top = py + 54
    list_bottom = py + 378
    lw = pw - 380
    svg.rect(right_x, list_top, lw, list_bottom - list_top, 6, "rgba(255,255,255,0.03)")
    results = [
        ("可充电电池", "5d9f5d8a86f7741e8b9a1234"),
        ("可充电电池（军用）", "5d9f5d8a86f7741e8b9a5678"),
        ("电池充电器", "59e35cbb86f7741778269d11"),
    ]
    for i, (name, item_id) in enumerate(results):
        y = list_top + i * 44
        if i == 0:
            svg.rect(right_x, y, lw, 44, 4, "rgba(255,255,255,0.10)")
        svg.icon(right_x + 8, y + 8, 28, "box.png", SECONDARY)
        svg.label(right_x + 44, y + 4, lw - 94, 20, name, 12, PRIMARY)
        svg.label(right_x + 44, y + 22, lw - 94, 16, "ID: " + item_id, 9, SECONDARY)
        svg.text(right_x + lw - 34 + 11, y + 22, "●" if i == 0 else "○", 15,
                 ACCENT if i == 0 else SECONDARY, anchor="middle")

    bar_y = py + 394
    dropdown(svg, right_x, bar_y, 96, 26, "综合")
    sx = right_x + 104
    svg.rect(sx, bar_y, 150, 26, 5, CONTROL_BG)
    svg.label(sx + 6, bar_y, 138, 26, "可充电电池", 11, PRIMARY)
    sbx = sx + 150 + 8
    svg.rect(sbx, bar_y, 26, 26, 5, CONTROL_BG)
    svg.icon(sbx + 5, bar_y + 5, 16, "search.png", PRIMARY)
    corner_info(svg, "09 / 新建配置弹窗（自定义物品页）")
    svg.save(os.path.join(OUT, "09_add_item_modal.svg"))


# ---------------------------------------------------------------- 10 颜色配置弹窗
def gen_color_modal():
    svg = window("enemy", 560)
    svg.rect(0, 0, 900, 560, 0, "#000000", opacity=0.45)
    px, py, pw, ph = (900 - 392) / 2.0, (560 - 436) / 2.0, 392, 436
    svg.rect(px, py, pw, ph, 10, PANEL)
    svg.icon(px + 16, py + 14, 22, "palette.png", SECONDARY)
    svg.label(px + 46, py + 8, 200, 34, "颜色配置", 16, PRIMARY, weight=700)
    svg.icon(px + pw - 82, py + 12, 26, "undo.png", PRIMARY)
    svg.icon(px + pw - 46, py + 12, 26, "close.png", PRIMARY)

    svg.label(px + 18, py + 58, 90, 24, "目标标记", 12, SECONDARY)
    svg.label(px + 112, py + 58, 240, 24, "拾荒者（SCAV）", 14, PRIMARY)
    svg.label(px + 18, py + 90, 90, 24, "目标颜色", 12, SECONDARY)
    svg.rect(px + 112, py + 88, 120, 28, 5, CONTROL_BG)
    svg.label(px + 120, py + 88, 104, 28, "D8C46A", 12, PRIMARY)
    svg.rect(px + 112 + 120 + 8, py + 88, 28, 28, 4, "#D8C46A")

    grid_x, grid_y, cell, gap = px + 18, py + 134, 48, 8
    for i, col in enumerate(SWATCHES[:30]):
        c, r = i % 6, i // 6
        cx = grid_x + (cell + gap) * c
        cy = grid_y + (cell + gap) * r
        svg.rect(cx, cy, cell, cell, 5, "#" + col)
    corner_info(svg, "10 / 颜色配置弹窗（所有颜色块共用）")
    svg.save(os.path.join(OUT, "10_color_modal.svg"))


# ---------------------------------------------------------------- 11 下拉与提示浮层
def gen_popups():
    svg = window("enemy", 560)
    svg.icon(88, 28, 32, "person.png", RAIL_ICON)
    svg.label(130, 28, 420, 34, "敌人/队友标记", 22, PRIMARY, weight=700)
    svg.rect(88, 78, 470, 104, 8, PANEL)
    svg.rect(570, 78, 286, 104, 8, PANEL)
    demo_marker(svg, 758, 130, [("拾荒者", "#D8C46A"), (" TEST", "#FFFFFF")], "#D8C46A", None, "23", 0.85)
    demo_marker(svg, 228, 130, [("拾荒者", "#D8C46A"), (" TEST", "#FFFFFF")], "#D8C46A", None, "23", 0.72)

    # 展开内容局部（刷新配置展开 + 遮挡等）
    badge(svg, 88, 190, "io.png")
    row_labels(svg, 88, 186, "启用敌人/队友标记", "启用此功能")
    keybtn(svg, 736, 191, 64, 24, "F7")
    toggle(svg, 812, 191, True)

    preset_header(svg, 88, 230, "refresh.png", "标记刷新配置", "配置标记刷新规则", True, True)
    r = 268
    svg.label(122, r - 2, 300, 24, "刷新策略", 12, PRIMARY)
    dropdown(svg, 736, r - 2, 120, 24, "始终")
    # 下拉弹窗
    opts = ["始终", "周期", "从不"]
    panel_h = 26 * len(opts) + 8
    ppx, ppy, ppw = 736, r - 2 + 24 + 4, 120
    svg.rect(ppx, ppy, ppw, panel_h, 6, POPUP_BG)
    for i, opt in enumerate(opts):
        ry = ppy + 4 + 26 * i
        if i == 0:
            svg.rect(ppx + 4, ry, ppw - 8, 26, 4, "rgba(255,255,255,0.08)")
        svg.label(ppx + 12, ry, ppw - 20, 26, opt, 11, PRIMARY)

    # 标记样式 (?)
    style_y = 500
    badge(svg, 88, style_y + 4, "marker.png")
    row_labels(svg, 88, style_y, "标记样式", "设置标记的基本样式")
    svg.icon(812 - 100 - 26, style_y + 6, 20, "info.png", ACCENT)
    dropdown(svg, 812 - 100, style_y + 4, 100, 24, "标准")
    # (?) 说明气泡
    tip_x, tip_y, tip_w, tip_h = 656, style_y - 62, 200, 54
    svg.rect(tip_x, tip_y, tip_w, tip_h, 6, POPUP_BG)
    svg.label(tip_x + 10, tip_y + 5, tip_w - 20, 20, "• 简单：倒三角标记", 11, PRIMARY)
    svg.label(tip_x + 10, tip_y + 25, tip_w - 20, 20, "• 标准：类型标记", 11, PRIMARY)

    # 侧栏 tooltip 示例（"画面标记"）
    svg.rect(64, 70, 68, 26, 6, "#3D4247")
    svg.label(73, 70, 54, 26, "画面标记", 11, PRIMARY)

    corner_info(svg, "11 / 下拉弹窗 · 标记样式提示气泡 · 侧栏悬停提示")
    svg.save(os.path.join(OUT, "11_popups.svg"))


# ---------------------------------------------------------------- 12 显示位置配置模式
def gen_position_editor():
    svg = Svg(900, 584, bg="#0E1114")
    svg.win_h = 560
    # 模拟游戏画面背景
    svg.rect(0, 0, 900, 560, 0, "#141A1E")
    svg.path("M 0,420 L 220,360 L 480,400 L 700,330 L 900,380 L 900,560 L 0,560 Z", "#1B2428")
    svg.path("M 0,470 L 260,430 L 520,470 L 900,430 L 900,560 L 0,560 Z", "#202B2E")
    svg.rect(0, 560, 900, 24, 0, "#0C0E11")
    svg.circle(140, 120, 70, "#1A2226")
    svg.text(20, 538, "（模拟屏幕空间 — 配置显示位置模式）", 11, "#5A626A")

    # 顶部居中黑色浮动条
    title = "配置显示位置"
    bar_w = 280
    bar_x = (900 - bar_w) / 2.0
    bar_y = 14
    svg.rect(bar_x, bar_y, bar_w, 42, 8, "#000000", opacity=0.88)
    svg.label(bar_x + 16, bar_y, 150, 42, title, 15, "#FFFFFF", weight=700)
    bx = bar_x + 16 + 120 + 16
    by = bar_y + (42 - 28) / 2.0
    svg.rect(bx, by, 28, 28, 6, "rgba(255,255,255,0.08)")
    svg.icon(bx + 5, by + 5, 18, "close.png", "#FFFFFF")
    svg.rect(bx + 34, by, 28, 28, 6, "rgba(255,255,255,0.08)")
    svg.icon(bx + 34 + 5, by + 5, 18, "check.png", "#FFFFFF")
    svg.rect(bx + 68, by, 28, 28, 6, "rgba(255,255,255,0.08)")
    svg.icon(bx + 68 + 5, by + 5, 18, "undo.png", "#FFFFFF")

    # 示例 HUD + 淡白底影
    hx, hy = 40, 44
    svg.rect(hx - 10, hy - 6, 196, 40, 8, "#FFFFFF", opacity=0.24)
    svg.text(hx, hy + 8, "止疼药生效中", 18, "#000000", weight=700, opacity=0.55)
    svg.text(hx + 1, hy + 21, "止疼药生效中", 18, "#FFFFFF", weight=700)
    svg.text(hx + 1 + 120, hy + 21, "125s", 18, "#FFFFFF", weight=700)
    corner_info(svg, "12 / 配置显示位置（辅助HUD）")
    svg.save(os.path.join(OUT, "12_position_editor.svg"))


def main():
    os.makedirs(OUT, exist_ok=True)
    gen_details()
    gen_marker_home()
    gen_assist_home()
    gen_health()
    gen_enemy()
    gen_place()
    gen_item()
    gen_item_custom()
    gen_add_modal()
    gen_color_modal()
    gen_popups()
    gen_position_editor()
    print("generated current ui svgs in", OUT)


if __name__ == "__main__":
    main()

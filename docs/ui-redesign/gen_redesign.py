# -*- coding: utf-8 -*-
"""新 UI 设计稿（V1 / V2）—— 全部圆角采用连续曲率（squircle / 超椭圆）圆角。

V1 「CAS Dark · 连续曲率精修」：延续现有深黑 + #76B900 绿配色与布局骨架，全部圆角改为连续曲率。
V2 「CAS Slate · 卡片化」：悬浮胶囊侧栏 + 深蓝灰底 + 青绿强调色 + 卡片/两列预设，全部连续曲率圆角。

两版均落实新需求：
  · 移除「启用测试/未完成功能」；
  · 「配置页启用热键」排到第二行；
  · 第三行新增「物品ID查询工具」，右侧「查询」按键打开查询窗口；
  · 查询窗口：右上关闭（X）+ 设置（齿轮），上部搜索框 + 放大镜搜索键，下部三列结果
    （物品名称 / 物品ID / 物品描述），描述列统一 ⓘ 图标，点击显示 tooltip、再点关闭；
    名称优先、其次按 ID 匹配；
  · 查询设置窗口：物品名称查询范围（简体中文 / 多语言下拉）、即时搜索开关。
"""
import os
from svgkit import Svg, lerp_hex

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "redesign")
MONO = "Consolas,'Cascadia Mono','Courier New',monospace"

V1 = dict(
    window="#0F1215", sidebar="#14181B", panel="#161A1E", panel2="#181D22", control="rgba(255,255,255,0.06)",
    stroke="rgba(255,255,255,0.065)", divider="#242A30", primary="#F2F3F5", secondary="#9AA3AC",
    muted="#6E7882", accent="#76B900", accent_soft="rgba(118,185,0,0.13)", accent_stroke="rgba(118,185,0,0.38)",
    ink="#0B1400", track_off="#3A4148", knob_off="#B8BDC2", row="rgba(255,255,255,0.032)",
)

V2 = dict(
    window="#10151B", sidebar="#17202A", panel="#151D26", panel2="#19222D", control="rgba(255,255,255,0.06)",
    stroke="rgba(255,255,255,0.07)", divider="#22303C", primary="#F1F5F9", secondary="#93A3B3",
    muted="#657687", accent="#2FD6A3", accent_soft="rgba(47,214,163,0.12)", accent_stroke="rgba(47,214,163,0.4)",
    ink="#04231A", track_off="#33404D", knob_off="#B7C4D0", row="rgba(255,255,255,0.035)",
)


def dim(color, bg, t=0.55):
    return lerp_hex(color, bg, t)


# ---------------------------------------------------------------- 连续曲率组件
def toggle(svg, x, y, value=True, disabled=False, theme=V1, w=44, h=24, n=4.2):
    if disabled:
        track = "rgba(255,255,255,0.08)"
        knob = "#5C646C"
    else:
        track = theme["accent"] if value else theme["track_off"]
        knob = "#FFFFFF" if value else theme["knob_off"]
    svg.sq(x, y, w, h, h / 2.0, track, n=n)
    kx = x + (w - 22 if value else 2)
    svg.circle(kx + 10, y + h / 2.0, 10, knob)


def info_btn(svg, cx, cy, color, active=False, fill="none", r=11):
    """圈中一个 i 的图标按钮。"""
    if active:
        svg.circle(cx, cy, r, theme_fill(fill), stroke=color, sw=1.6)
    else:
        svg.circle(cx, cy, r, "none", stroke=color, sw=1.4)
    svg.circle(cx, cy - r * 0.38, r * 0.13, color)
    svg.line(cx, cy - r * 0.10, cx, cy + r * 0.48, color, r * 0.17, cap="round")


def theme_fill(fill):
    return fill


def icon_badge(svg, x, y, size, icon, color, fill, stroke=None, r=None, n=4.2, isize=None):
    if r is None:
        r = size * 0.32
    if isize is None:
        isize = size * 0.52
    svg.sq(x, y, size, size, r, fill, stroke=stroke, sw=1, n=n)
    svg.icon(x + (size - isize) / 2.0, y + (size - isize) / 2.0, isize, icon, color)


def chevron(svg, x, y, up=True, color="#9AA3AC", size=12, opacity=1.0):
    svg.icon(x, y, size, "chevron-up.png" if up else "chevron-down.png", color, opacity)


def pill(svg, x, y, w, h, text, theme, fill=None, text_color=None, size=11, weight=400, stroke=None,
         r=None, mono=False):
    svg.sq(x, y, w, h, h / 2.0 if r is None else r, fill if fill else theme["control"],
           stroke=stroke, sw=1)
    if mono:
        svg.text(x + w / 2.0, y + h / 2.0, text, size, text_color or theme["secondary"], weight=weight,
                 anchor="middle", family=MONO)
    else:
        svg.text(x + w / 2.0, y + h / 2.0, text, size, text_color or theme["secondary"], weight=weight,
                 anchor="middle")


def dropdown(svg, x, y, w, h, value, theme, enabled=True, r=10):
    svg.sq(x, y, w, h, r, theme["control"], stroke="rgba(255,255,255,0.07)", sw=1)
    col = theme["primary"] if enabled else dim(theme["primary"], theme["window"])
    svg.text(x + 12, y + h / 2.0, value, 11.5, col)
    chevron(svg, x + w - 22, y + h / 2.0 - 6, False, theme["secondary"] if enabled else theme["muted"])


# ---------------------------------------------------------------- 窗口外壳
def v1_hull(svg, height, active="marker"):
    t = V1
    svg.sq(0, 0, 900, height, 18, t["window"], stroke="rgba(255,255,255,0.08)", sw=1)
    # 侧栏：左侧保留窗口圆角，右侧平直
    svg.sq(0, 0, 58, height, 18, t["sidebar"])
    svg.rect(30, 0, 28, height, 0, t["sidebar"])
    svg.line(58, 0, 58, height, "rgba(255,255,255,0.055)", 1)

    # logo
    svg.sq(9, 9, 40, 40, 12, t["accent"])
    svg.icon(18, 18, 22, "logo.png", t["ink"])
    active_key = "info" if active == "info" else ("assist" if active in ("assist", "health") else "marker")

    def rail_btn(y, icon, key=None):
        is_active = key is not None and key == active_key
        if is_active:
            svg.sq(9, y, 40, 40, 12, t["accent"])
            svg.icon(18, y + 9, 22, icon, t["ink"])
        else:
            svg.icon(18, y + 9, 22, icon, "#C3CBD3")

    rail_btn(66, "marker.png", "marker")
    rail_btn(114, "hud.png", "assist")
    bottom = height - 16
    rail_btn(bottom - 40, "info.png", "info")
    rail_btn(bottom - 88, "close.png")
    rail_btn(bottom - 136, "back.png")
    rail_btn(bottom - 184, "undo.png")


def v2_hull(svg, height, active="marker"):
    t = V2
    svg.sq(0, 0, 900, height, 24, t["window"], stroke="rgba(255,255,255,0.08)", sw=1)
    # 悬浮胶囊侧栏
    svg.sq(14, 14, 52, height - 28, 20, t["sidebar"], stroke="rgba(255,255,255,0.05)", sw=1)

    svg.sq(23, 23, 34, 34, 12, t["accent"])
    svg.icon(30, 30, 20, "logo.png", t["ink"])
    active_key = "info" if active == "info" else ("assist" if active in ("assist", "health") else "marker")

    def rail_btn(y, icon, key=None):
        is_active = key is not None and key == active_key
        x = 21
        if is_active:
            svg.sq(x, y, 38, 38, 12, t["accent"])
            svg.icon(x + 8, y + 8, 22, icon, t["ink"])
        else:
            svg.icon(x + 8, y + 8, 22, icon, "#B9C6D2")

    rail_btn(78, "marker.png", "marker")
    rail_btn(124, "hud.png", "assist")
    bottom = height - 28
    rail_btn(bottom - 38, "info.png", "info")
    rail_btn(bottom - 84, "close.png")
    rail_btn(bottom - 130, "back.png")
    rail_btn(bottom - 176, "undo.png")


def canvas(w, h):
    svg = Svg(w + 36, h + 36 + 26, bg="#07090B")
    svg.rect(0, 0, w + 36, h + 36 + 26, 0, "#07090B")
    return svg


def finish(svg, name, caption, win_h):
    svg.end_group()
    svg.text(18, 18 + win_h + 13, caption, 10, "#838E99")
    svg.save(os.path.join(OUT, name + ".svg"))


# ---------------------------------------------------------------- 预览标记（新版共用）
def approx_w(txt, fs):
    return sum(fs * 1.0 if ord(c) > 255 else fs * 0.58 for c in txt)


def demo_marker(svg, cx, top_y, lines, color="#D8C46A", dist="23m", scale=1.0):
    size = 18 * scale
    svg.path("M %.1f,%.1f L %.1f,%.1f L %.1f,%.1f Z" % (
        cx, top_y, cx - size * 0.55, top_y + size, cx + size * 0.55, top_y + size), color)
    line_h = 17 * scale
    svg.text(cx, top_y - line_h * 0.5 - 2 * scale, dist, 12 * scale, "#FFFFFF", weight=700, anchor="middle")
    fs = 13 * scale
    widths = [approx_w(txt, fs) for txt, _ in lines]
    x = cx - sum(widths) / 2.0
    cy = top_y - line_h * 1.5 - 2 * scale
    for (txt, col), w in zip(lines, widths):
        svg.text(x, cy, txt, fs, col, weight=700)
        x += w


# ================================================================ V1 图
def v1_details():
    t = V1
    H = 560
    svg = canvas(900, H)
    svg.begin_group(18, 18)
    v1_hull(svg, H, active="info")

    # 品牌
    svg.text(88, 56, "CAS", 44, t["primary"], weight=700)
    svg.text(196, 47, "视觉辅助", 18, t["primary"], weight=700)
    svg.text(197, 69, "VISION HELPER", 8.5, t["secondary"], letter_spacing=1.5)
    pill(svg, 764, 40, 92, 26, "v0.4.2.5", t, fill=t["accent_soft"], text_color=t["accent"],
         stroke=t["accent_stroke"], size=11, weight=700)

    # 信息卡
    svg.sq(88, 116, 768, 98, 14, t["panel"], stroke=t["stroke"], sw=1)
    info = [("目标版本", "SPT-5.0.0-BEM-20261203/1.3.5.1.48982"),
            ("模组版本", "0.4.2.5"),
            ("模组打包时间", "2027/01/01-15:00:00")]
    for i, (k, v) in enumerate(info):
        yy = 130 + i * 27
        svg.text(108, yy + 13, k, 12, t["secondary"])
        svg.text(206, yy + 13, v, 12.5, t["primary"])
    svg.line(108, 156, 836, 156, "rgba(255,255,255,0.04)", 1)
    svg.line(108, 183, 836, 183, "rgba(255,255,255,0.04)", 1)

    # 分组标题
    svg.text(88, 236, "通用", 11, t["muted"], letter_spacing=3)

    rows = [
        ("io.png", "启用模组", "开启模组功能"),
        ("gear.png", "配置页启用热键", "用于打开/关闭配置页的按键（默认 F9）"),
        ("search.png", "物品ID查询工具", "按物品名称或物品 ID 查询 SPT 物品并查看描述"),
    ]
    for i, (icon, title, desc) in enumerate(rows):
        y = 252 + i * 64
        svg.sq(88, y, 768, 56, 14, t["panel"], stroke=t["stroke"], sw=1)
        icon_badge(svg, 104, y + 12, 32, icon, t["secondary"], t["control"], r=10, isize=18)
        svg.text(148, y + 19, title, 15, t["primary"])
        svg.text(148, y + 39, desc, 10, t["secondary"])
        if i == 0:
            pill(svg, 744, y + 16, 52, 24, "F8", t, fill=t["control"], stroke="rgba(255,255,255,0.07)",
                 text_color=t["secondary"], r=9)
            toggle(svg, 808, y + 16, True, False, t)
        elif i == 1:
            pill(svg, 786, y + 16, 70, 24, "F9", t, fill=t["control"], stroke="rgba(255,255,255,0.07)",
                 text_color=t["secondary"], r=9)
        else:
            svg.sq(766, y + 14, 90, 28, 10, t["accent"])
            svg.icon(781, y + 21, 14, "search.png", t["ink"])
            svg.text(800, y + 28, "查询", 12.5, t["ink"], weight=700)

    # footer
    svg.line(88, 482, 856, 482, t["divider"], 1)
    svg.text(88, 503, "本模组由 CansolAqr_ 制作", 11.5, t["secondary"])
    svg.text(88, 524, "主页 URL：", 11.5, t["secondary"])
    svg.text(88 + 64, 524, "https://sns.oddba.cn/users/CZx3n4Rejxt", 11.5, "#9BD45A")

    finish(svg, "V1-A_details", "V1-A / 详细信息页 — 移除测试功能、热键排第二、新增物品ID查询工具；全页连续曲率圆角", H)


def query_rows():
    return [
        ("可充电电池", "590a358486f77429692b2790"),
        ("印制电路板", "590a3b0486f7743954552bdb"),
        ("一套工具", "590c2e118f77425357b6124"),
        ("5升丙烷罐", "59fafb5d86f774067a6f2084"),
    ]


def v1_query_body(svg, w=760, h=480):
    t = V1
    svg.sq(0, 0, w, h, 18, t["window"], stroke="rgba(255,255,255,0.08)", sw=1)
    # 标题
    icon_badge(svg, 24, 20, 40, "search.png", t["accent"], t["accent_soft"], stroke=t["accent_stroke"], r=12, isize=20)
    svg.text(76, 32, "物品ID查询工具", 18, t["primary"], weight=700)
    svg.text(76, 51, "按物品名称或物品 ID 查询 SPT 物品数据库", 10, t["secondary"])
    # 右上：关闭 + 设置（从右到左）
    btn_y = 20
    for bx, icon in ((w - 20 - 32, "close.png"), (w - 20 - 32 - 8 - 32, "gear.png")):
        svg.sq(bx, btn_y, 32, 32, 10, t["control"], stroke="rgba(255,255,255,0.07)", sw=1)
        svg.icon(bx + 7, btn_y + 7, 18, icon, t["primary"])
    # 搜索栏
    svg.sq(24, 78, 616, 40, 12, t["panel2"], stroke="rgba(255,255,255,0.09)", sw=1)
    svg.icon(38, 90, 16, "search.png", t["secondary"])
    svg.text(62, 98, "电池", 14, t["primary"])
    svg.line(86, 91, 86, 105, t["accent"], 1.6)
    svg.sq(652, 78, 84, 40, 12, t["accent"])
    svg.icon(668, 90, 16, "search.png", t["ink"])
    svg.text(692, 98, "搜索", 13, t["ink"], weight=700)

    # 表头
    svg.text(42, 150, "物品名称", 10, t["secondary"], letter_spacing=1)
    svg.text(246, 150, "物品ID", 10, t["secondary"], letter_spacing=1)
    svg.text(664, 150, "物品描述", 10, t["secondary"], letter_spacing=1, anchor="middle")
    svg.line(24, 163, w - 24, 163, "rgba(255,255,255,0.07)", 1)

    rows = query_rows()
    for i, (name, item_id) in enumerate(rows):
        y = 171 + i * 58
        hover = (i == 1)
        if hover:
            svg.sq(24, y, w - 48, 52, 10, "rgba(118,185,0,0.075)", stroke="rgba(118,185,0,0.38)", sw=1)
        else:
            svg.sq(24, y, w - 48, 52, 10, t["row"])
        svg.text(42, y + 26, name, 13.5, t["primary"])
        svg.text(246, y + 26, item_id, 11.5, t["secondary"], family=MONO)
        info_btn(svg, 664, y + 26, t["accent"] if hover else t["secondary"], active=hover,
                 fill="rgba(118,185,0,0.16)")

    # tooltip（指向第 2 行 ⓘ）
    tx, ty, tw, th = 318, 288, 336, 96
    svg.sq(tx + 2, ty + 3, tw, th, 12, "#000000", opacity=0.35)
    svg.sq(tx, ty, tw, th, 12, "#232A30", stroke="rgba(255,255,255,0.14)", sw=1)
    svg.text(tx + 16, ty + 18, "物品描述", 10, t["accent"], weight=700, letter_spacing=1)
    svg.text(tx + 16, ty + 42, "微电子产品的通用部件。是一种用于维护", 11.5, t["primary"])
    svg.text(tx + 16, ty + 62, "电子系统的重要资源。", 11.5, t["primary"])
    svg.text(tx + tw - 14, ty + 82, "再次点击 ⓘ 关闭", 9, t["muted"], anchor="end")

    # 底部状态
    svg.line(24, 424, w - 24, 424, t["divider"], 1)
    svg.text(42, 444, "共 4 条结果 · 先按名称匹配，再按物品 ID 匹配", 10, t["muted"])
    svg.text(w - 42, 444, "查询范围：简体中文", 10, t["muted"], anchor="end")


def v1_query():
    H = 480
    svg = canvas(760, H)
    svg.begin_group(18, 18)
    v1_query_body(svg)
    finish(svg, "V1-B_query_tool", "V1-B / 物品ID查询工具窗口 — 上部搜索框 + 放大镜搜索键，下部三列结果；ⓘ 点击展开物品描述 tooltip（再点关闭）", H)


def v1_settings_content(svg, w=420, h=252):
    t = V1
    svg.sq(0, 0, w, h, 16, t["window"], stroke="rgba(255,255,255,0.08)", sw=1)
    svg.text(22, 27, "查询设置", 16, t["primary"], weight=700)
    svg.sq(w - 14 - 30, 12, 30, 30, 9, t["control"], stroke="rgba(255,255,255,0.07)", sw=1)
    svg.icon(w - 14 - 30 + 7, 19, 16, "close.png", t["primary"])

    # 1. 物品名称查询范围
    svg.sq(16, 56, w - 32, 78, 12, t["panel"], stroke=t["stroke"], sw=1)
    svg.text(30, 75, "物品名称查询范围", 13, t["primary"])
    dropdown(svg, w - 16 - 14 - 112, 62, 112, 28, "简体中文", t, r=9)
    svg.text(30, 108, "简体中文：仅按中文名匹配；多语言：匹配 SPT 支持的全部语言", 9.5, t["secondary"])

    # 2. 即时搜索
    svg.sq(16, 144, w - 32, 78, 12, t["panel"], stroke=t["stroke"], sw=1)
    svg.text(30, 163, "即时搜索", 13, t["primary"])
    toggle(svg, w - 16 - 14 - 44, 153, True, False, t)
    svg.text(30, 196, "开启时搜索键禁用；输入非空白内容并失焦时自动查询并提交", 9.5, t["secondary"])


def v1_settings():
    H = 252
    svg = canvas(420, H)
    svg.begin_group(18, 18)
    v1_settings_content(svg)
    finish(svg, "V1-C_query_settings", "V1-C / 查询设置窗口 — 查询范围（简体中文 / 多语言）与即时搜索", H)


def v1_enemy():
    t = V1
    H = 1180
    svg = canvas(900, H)
    svg.begin_group(18, 18)
    v1_hull(svg, H, active="marker")
    svg.icon(88, 28, 32, "person.png", t["primary"])
    svg.text(130, 45, "敌人/队友标记", 22, t["primary"], weight=700)

    # 预览
    for (px, pw) in ((88, 470), (570, 286)):
        svg.sq(px, 78, pw, 104, 14, t["panel"], stroke=t["stroke"], sw=1)
    svg.line(98, 156, 548, 156, "#33383D", 1)
    svg.sq(88 + 470 / 2 + 8, 92, 46, 64, 6, "#42474F")
    svg.icon(88 + 140, 122, 34, "person.png", t["primary"])
    demo_marker(svg, 88 + 157, 112, [("拾荒者", "#D8C46A"), (" TEST", "#FFFFFF")], scale=0.72)
    demo_marker(svg, 570 + 143, 128, [("拾荒者", "#D8C46A"), (" TEST", "#FFFFFF")], scale=0.85)

    # 启用行卡片
    y = 186
    svg.sq(88, y, 768, 52, 14, t["panel"], stroke=t["stroke"], sw=1)
    icon_badge(svg, 102, y + 10, 32, "io.png", t["accent"], t["accent_soft"], r=10, isize=18)
    svg.text(146, y + 18, "启用敌人/队友标记", 15, t["primary"])
    svg.text(146, y + 36, "启用此功能", 10, t["secondary"])
    pill(svg, 740, y + 14, 56, 24, "F7", t, fill=t["control"], stroke="rgba(255,255,255,0.07)", r=9)
    toggle(svg, 808, y + 14, True, False, t)

    # 刷新配置
    icon_badge(svg, 88, 252, 30, "refresh.png", t["secondary"], t["control"], r=10, isize=18)
    svg.text(130, 260, "标记刷新配置", 14, t["primary"])
    svg.text(130, 278, "配置标记刷新规则", 10, t["secondary"])
    chevron(svg, 842, 260, True, t["secondary"], 12)
    sub = [("刷新策略", "dd", "始终", True), ("强制刷新热键", "key", "F8", False),
           ("刷新周期（秒）", "num", "4", False), ("渐隐", "dd", "从不", False),
           ("启用刷新跟踪", "toggle", None, True)]
    r = 296
    for label, kind, value, enabled in sub:
        svg.text(118, r + 12, label, 12, t["primary"] if enabled else t["muted"])
        if kind == "dd":
            dropdown(svg, 736, r, 120, 24, value, t, enabled, r=8)
        elif kind == "key":
            pill(svg, 766, r, 90, 24, value, t, fill=t["control"], stroke="rgba(255,255,255,0.06)", r=8,
                 text_color=t["muted"])
        elif kind == "num":
            pill(svg, 786, r, 70, 24, value, t, fill=t["control"], stroke="rgba(255,255,255,0.06)", r=8,
                 text_color=t["muted"])
        else:
            toggle(svg, 808, r, True, False, t)
        r += 28

    # 遮挡 / 距离 / 精确（卡片行）
    def card_row(y, icon, title, desc, kind, value=None):
        svg.sq(88, y, 768, 48, 14, t["panel"], stroke=t["stroke"], sw=1)
        icon_badge(svg, 102, y + 9, 30, icon, t["secondary"], t["control"], r=9, isize=17)
        svg.text(146, y + 17, title, 14, t["primary"])
        svg.text(146, y + 34, desc, 10, t["secondary"])
        if kind == "toggle":
            toggle(svg, 808, y + 12, True, False, t)
        else:
            dropdown(svg, 736, y + 12, 120, 24, value, t, True, r=8)

    card_row(446, "occlusion.png", "遮挡剔除", "剔除被有明显障碍物遮挡的目标", "toggle")
    card_row(502, "circle.png", "标记距离配置", "超过该距离的目标不显示", "dd", "400")
    card_row(558, "circle.png", "精确标记", "使用小圆点标记目标头部", "toggle")

    # 预设
    icon_badge(svg, 88, 626, 30, "preset.png", t["secondary"], t["control"], r=10, isize=18)
    svg.text(130, 634, "敌人/队友标记预设配置", 14, t["primary"])
    svg.text(130, 652, "配置各阵营是否显示与配色", 10, t["secondary"])
    chevron(svg, 842, 634, True, t["secondary"], 12)
    factions = [
        ("PMC USEC", "4AA3FF"), ("PMC BEAR", "FF5C5C"), ("拾荒者（SCAV）", "D8C46A"),
        ("掠夺者（RAIDER）", "FF9430"), ("黑色军团（BLACK DIV）", "FF2E63"), ("游荡者（ROGUE）", "30D5C8"),
        ("狙击手（MARKSMAN）", "FFE14A"), ("BTR", "9AA7B4"), ("平民（CIVILIAN）", "E0E0E0"),
        ("首领（BOSS）", "FF3FD2"), ("保镖（GUARD）", "FFB03F"), ("邪教徒（CULTIST）", "B070FF"),
        ("感染者（INFECTED）", "7FBF5F"), ("其他（OTHER）", "FFFFFF"),
    ]
    for i, (name, col) in enumerate(factions):
        ry = 668 + i * 36
        svg.sq(88, ry, 768, 32, 10, t["row"])
        svg.text(106, ry + 16, name, 13, t["primary"])
        svg.sq(780, ry + 6, 20, 20, 7, "#" + col, stroke="rgba(255,255,255,0.28)", sw=1)
        toggle(svg, 808, ry + 4, True, False, t, w=44, h=24)

    finish(svg, "V1-D_enemy_page", "V1-D / 敌人·队友标记页（新样式示例）— 所有卡片 / 按钮 / 开关 / 色块统一为连续曲率圆角", H)


# ================================================================ V2 图
def v2_details():
    t = V2
    H = 560
    svg = canvas(900, H)
    svg.begin_group(18, 18)
    v2_hull(svg, H, active="info")

    svg.text(88, 54, "CAS", 42, t["primary"], weight=700)
    svg.text(190, 46, "视觉辅助", 18, t["primary"], weight=700)
    svg.text(191, 67, "VISION HELPER", 8.5, t["secondary"], letter_spacing=1.5)
    pill(svg, 764, 38, 92, 26, "v0.4.2.5", t, fill=t["accent_soft"], text_color=t["accent"],
         stroke=t["accent_stroke"], size=11, weight=700)

    # 三张信息卡
    cards = [("目标版本", "SPT 5.0.0 · 1.3.5.1"), ("模组版本", "0.4.2.5"), ("模组打包时间", "2027/01/01-15:00")]
    for i, (k, v) in enumerate(cards):
        x = 88 + i * 262
        svg.sq(x, 104, 244, 66, 16, t["panel"], stroke=t["stroke"], sw=1)
        svg.text(x + 18, 124, k, 10, t["secondary"], letter_spacing=1.5)
        svg.text(x + 18, 148, v, 13, t["primary"])

    svg.text(88, 202, "通用", 11, t["muted"], letter_spacing=3)

    rows = [
        ("io.png", "启用模组", "开启模组功能"),
        ("gear.png", "配置页启用热键", "用于打开/关闭配置页的按键（默认 F9）"),
        ("search.png", "物品ID查询工具", "按物品名称或物品 ID 查询 SPT 物品并查看描述"),
    ]
    for i, (icon, title, desc) in enumerate(rows):
        y = 220 + i * 68
        svg.sq(88, y, 768, 60, 18, t["panel"], stroke=t["stroke"], sw=1)
        icon_badge(svg, 104, y + 12, 36, icon, t["accent"], t["accent_soft"],
                   stroke="rgba(47,214,163,0.25)", r=12, isize=19)
        svg.text(152, y + 21, title, 15, t["primary"])
        svg.text(152, y + 41, desc, 10, t["secondary"])
        if i == 0:
            pill(svg, 746, y + 18, 52, 24, "F8", t, fill=t["control"], stroke="rgba(255,255,255,0.08)",
                 text_color=t["secondary"], r=10)
            toggle(svg, 812, y + 18, True, False, t)
        elif i == 1:
            pill(svg, 788, y + 18, 68, 24, "F9", t, fill=t["control"], stroke="rgba(255,255,255,0.08)",
                 text_color=t["secondary"], r=10)
        else:
            svg.sq(768, y + 14, 88, 32, 12, t["accent"])
            svg.icon(782, y + 22, 15, "search.png", t["ink"])
            svg.text(803, y + 30.5, "查询", 12.5, t["ink"], weight=700)

    # footer
    svg.line(88, 472, 856, 472, t["divider"], 1)
    svg.text(88, 492, "本模组由 CansolAqr_ 制作", 11, t["secondary"])
    svg.text(88, 512, "主页 URL：", 11, t["secondary"])
    svg.text(88 + 62, 512, "https://sns.oddba.cn/users/CZx3n4Rejxt", 11, "#7FE3C6")

    finish(svg, "V2-A_details", "V2-A / 详细信息页（卡片化版式）— 三张信息卡 + 卡片式设置行；无测试功能，热键第二，第三行为物品ID查询工具", H)


def v2_query_body(svg, w=800, h=500):
    t = V2
    svg.sq(0, 0, w, h, 22, t["window"], stroke="rgba(255,255,255,0.09)", sw=1)
    icon_badge(svg, 24, 22, 40, "search.png", t["accent"], t["accent_soft"], stroke=t["accent_stroke"], r=13, isize=20)
    svg.text(76, 34, "物品ID查询工具", 18, t["primary"], weight=700)
    svg.text(76, 53, "按物品名称或物品 ID 查询 SPT 物品数据库", 10, t["secondary"])
    for bx, icon in ((w - 24 - 34, "close.png"), (w - 24 - 34 - 8 - 34, "gear.png")):
        svg.circle(bx + 17, 22 + 17, 17, t["control"], stroke="rgba(255,255,255,0.09)", sw=1)
        svg.icon(bx + 8, 22 + 8, 18, icon, t["primary"])

    # 胶囊搜索栏
    svg.sq(24, 84, 752, 46, 20, "#0C1218", stroke="rgba(255,255,255,0.09)", sw=1)
    svg.icon(42, 98, 17, "search.png", t["secondary"])
    svg.text(68, 107, "电池", 14, t["primary"])
    svg.line(92, 99, 92, 115, t["accent"], 1.6)
    svg.sq(712, 90, 58, 34, 14, t["accent"])
    svg.icon(733, 99, 16, "search.png", t["ink"])

    # 表头
    svg.sq(24, 148, 752, 28, 8, "rgba(255,255,255,0.04)")
    svg.text(42, 162, "物品名称", 10, t["secondary"], letter_spacing=1.5)
    svg.text(250, 162, "物品ID", 10, t["secondary"], letter_spacing=1.5)
    svg.text(688, 162, "物品描述", 10, t["secondary"], letter_spacing=1.5, anchor="middle")

    rows = query_rows()
    for i, (name, item_id) in enumerate(rows):
        y = 184 + i * 62
        hover = (i == 1)
        if hover:
            svg.sq(24, y, 752, 54, 14, "rgba(47,214,163,0.075)", stroke="rgba(47,214,163,0.38)", sw=1)
            svg.sq(24, y + 12, 3, 30, 1.5, t["accent"])
        svg.text(42, y + 27, name, 13.5, t["primary"])
        svg.text(250, y + 27, item_id, 11.5, t["secondary"], family=MONO)
        info_btn(svg, 688, y + 27, t["accent"] if hover else t["secondary"], active=hover,
                 fill="rgba(47,214,163,0.14)")
        svg.line(24, y + 58, w - 24, y + 58, "rgba(255,255,255,0.05)", 1)

    # tooltip（指向第 2 行 ⓘ）
    tx, ty, tw, th = 380, 308, 340, 100
    svg.path("M 680,%.1f L 688,%.1f L 696,%.1f Z" % (ty + 2, ty - 12, ty + 2), "#0D141B",
             stroke="rgba(47,214,163,0.55)", sw=1)
    svg.sq(tx + 3, ty + 4, tw, th, 14, "#000000", opacity=0.35)
    svg.sq(tx, ty, tw, th, 14, "#0D141B", stroke="rgba(47,214,163,0.55)", sw=1)
    svg.text(tx + 16, ty + 18, "物品描述", 10, t["accent"], weight=700, letter_spacing=1.5)
    svg.text(tx + 16, ty + 44, "微电子产品的通用部件。是一种用于维护", 11.5, t["primary"])
    svg.text(tx + 16, ty + 64, "电子系统的重要资源。", 11.5, t["primary"])
    svg.text(tx + tw - 14, ty + 85, "再次点击 ⓘ 关闭", 9, t["muted"], anchor="end")

    svg.text(42, 448, "共 4 条结果 · 先按名称匹配，再按物品 ID 匹配", 10, t["muted"])
    svg.text(w - 42, 448, "查询范围：简体中文", 10, t["muted"], anchor="end")


def v2_query():
    H = 500
    svg = canvas(800, H)
    svg.begin_group(18, 18)
    v2_query_body(svg)
    finish(svg, "V2-B_query_tool", "V2-B / 物品ID查询工具窗口 — 胶囊搜索栏 + 表格式结果；ⓘ 点击展开物品描述 tooltip（再点关闭）", H)


def v2_settings_content(svg, w=440, h=244):
    t = V2
    svg.sq(0, 0, w, h, 20, t["window"], stroke="rgba(255,255,255,0.09)", sw=1)
    svg.text(24, 29, "查询设置", 16, t["primary"], weight=700)
    svg.circle(w - 16 - 15, 14 + 15, 15, t["control"], stroke="rgba(255,255,255,0.08)", sw=1)
    svg.icon(w - 16 - 15 - 8, 14 + 15 - 8, 16, "close.png", t["primary"])

    svg.sq(16, 60, w - 32, 76, 14, t["panel"], stroke=t["stroke"], sw=1)
    svg.text(32, 79, "物品名称查询范围", 13, t["primary"])
    dropdown(svg, w - 16 - 14 - 124, 66, 124, 30, "简体中文", t, r=10)
    svg.text(32, 112, "简体中文：仅按中文名匹配；多语言：匹配 SPT 支持的全部语言", 9.5, t["secondary"])

    svg.sq(16, 146, w - 32, 76, 14, t["panel"], stroke=t["stroke"], sw=1)
    svg.text(32, 165, "即时搜索", 13, t["primary"])
    toggle(svg, w - 16 - 14 - 44, 155, True, False, t)
    svg.text(32, 198, "开启时搜索键禁用；输入非空白内容并失焦时自动查询并提交", 9.5, t["secondary"])


def v2_settings():
    H = 244
    svg = canvas(440, H)
    svg.begin_group(18, 18)
    v2_settings_content(svg)
    finish(svg, "V2-C_query_settings", "V2-C / 查询设置窗口 — 物品名称查询范围（简体中文 / 多语言）+ 即时搜索开关", H)


def v2_enemy():
    t = V2
    H = 1012
    svg = canvas(900, H)
    svg.begin_group(18, 18)
    v2_hull(svg, H, active="marker")
    svg.icon(88, 28, 32, "person.png", t["primary"])
    svg.text(130, 45, "敌人/队友标记", 22, t["primary"], weight=700)

    for (px, pw) in ((88, 470), (570, 286)):
        svg.sq(px, 78, pw, 104, 16, t["panel"], stroke=t["stroke"], sw=1)
    svg.line(98, 156, 548, 156, "#33383D", 1)
    svg.sq(88 + 470 / 2 + 8, 92, 46, 64, 8, "#42474F")
    svg.icon(88 + 140, 122, 34, "person.png", t["primary"])
    demo_marker(svg, 88 + 157, 112, [("拾荒者", "#D8C46A"), (" TEST", "#FFFFFF")], scale=0.72)
    demo_marker(svg, 570 + 143, 128, [("拾荒者", "#D8C46A"), (" TEST", "#FFFFFF")], scale=0.85)

    def row_card(y, icon, title, desc, right):
        svg.sq(88, y, 768, 56, 16, t["panel"], stroke=t["stroke"], sw=1)
        icon_badge(svg, 104, y + 11, 34, icon, t["accent"], t["accent_soft"], r=12, isize=18)
        svg.text(150, y + 19, title, 15, t["primary"])
        svg.text(150, y + 39, desc, 10, t["secondary"])
        if right == "toggle":
            toggle(svg, 812, y + 17, True, False, t)
        elif right == "hotkey":
            pill(svg, 746, y + 17, 52, 24, "F7", t, fill=t["control"], stroke="rgba(255,255,255,0.08)",
                 text_color=t["secondary"], r=10)
            toggle(svg, 812, y + 17, True, False, t)
        elif right == "dropdown":
            dropdown(svg, 736, y + 17, 120, 24, "400", t, r=9)

    row_card(186, "io.png", "启用敌人/队友标记", "启用此功能", "hotkey")

    # 刷新配置（面板内 5 行）
    icon_badge(svg, 88, 254, 30, "refresh.png", t["accent"], t["accent_soft"], r=10, isize=18)
    svg.text(130, 262, "标记刷新配置", 14, t["primary"])
    svg.text(130, 280, "配置标记刷新规则", 10, t["secondary"])
    chevron(svg, 842, 262, True, t["secondary"], 12)
    svg.sq(88, 292, 768, 148, 14, "rgba(255,255,255,0.025)", stroke=t["stroke"], sw=1)
    sub = [("刷新策略", "dd", "始终", True), ("强制刷新热键", "key", "F8", False),
           ("刷新周期（秒）", "num", "4", False), ("渐隐", "dd", "从不", False),
           ("启用刷新跟踪", "toggle", None, True)]
    r = 299
    for label, kind, value, enabled in sub:
        svg.text(112, r + 12, label, 12, t["primary"] if enabled else t["muted"])
        if kind == "dd":
            dropdown(svg, 736, r, 120, 24, value, t, enabled, r=8)
        elif kind == "key":
            pill(svg, 766, r, 90, 24, value, t, fill=t["control"], stroke="rgba(255,255,255,0.06)", r=8,
                 text_color=t["muted"])
        elif kind == "num":
            pill(svg, 786, r, 70, 24, value, t, fill=t["control"], stroke="rgba(255,255,255,0.06)", r=8,
                 text_color=t["muted"])
        else:
            toggle(svg, 808, r, True, False, t)
        r += 27.2

    row_card(449, "occlusion.png", "遮挡剔除", "剔除被有明显障碍物遮挡的目标", "toggle")
    row_card(512, "circle.png", "标记距离配置", "超过该距离的目标不显示", "dropdown")
    row_card(575, "circle.png", "精确标记", "使用小圆点标记目标头部", "toggle")

    # 预设（两列胶囊网格）
    icon_badge(svg, 88, 638, 30, "preset.png", t["accent"], t["accent_soft"], r=10, isize=18)
    svg.text(130, 646, "敌人/队友标记预设配置", 14, t["primary"])
    svg.text(130, 664, "配置各阵营是否显示与配色", 10, t["secondary"])
    chevron(svg, 842, 646, True, t["secondary"], 12)
    factions = [
        ("PMC USEC", "4AA3FF"), ("PMC BEAR", "FF5C5C"), ("拾荒者（SCAV）", "D8C46A"),
        ("掠夺者（RAIDER）", "FF9430"), ("黑色军团（BLACK DIV）", "FF2E63"), ("游荡者（ROGUE）", "30D5C8"),
        ("狙击手（MARKSMAN）", "FFE14A"), ("BTR", "9AA7B4"), ("平民（CIVILIAN）", "E0E0E0"),
        ("首领（BOSS）", "FF3FD2"), ("保镖（GUARD）", "FFB03F"), ("邪教徒（CULTIST）", "B070FF"),
        ("感染者（INFECTED）", "7FBF5F"), ("其他（OTHER）", "FFFFFF"),
    ]
    for i, (name, col) in enumerate(factions):
        c, rr = i % 2, i // 2
        x = 88 + c * (378 + 12)
        y = 680 + rr * 44
        svg.sq(x, y, 378, 38, 12, t["row"])
        svg.sq(x + 14, y + 9, 20, 20, 7, "#" + col, stroke="rgba(255,255,255,0.28)", sw=1)
        svg.text(x + 46, y + 19, name, 12.5, t["primary"])
        toggle(svg, x + 378 - 14 - 40, y + 8, True, False, t, w=40, h=22)

    finish(svg, "V2-D_enemy_page", "V2-D / 敌人·队友标记页（卡片化 + 两列预设胶囊）— 所有圆角为连续曲率圆角", H)


def main():
    os.makedirs(OUT, exist_ok=True)
    v1_details()
    v1_query()
    v1_settings()
    v1_enemy()
    v2_details()
    v2_query()
    v2_settings()
    v2_enemy()
    print("generated redesign svgs in", OUT)


if __name__ == "__main__":
    main()

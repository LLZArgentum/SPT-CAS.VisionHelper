# -*- coding: utf-8 -*-
"""用 Edge 无头模式把 SVG 批量渲染为 PNG。"""
import glob
import os
import re
import subprocess
import sys
import tempfile

EDGE_CANDIDATES = [
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
]


def find_browser():
    for p in EDGE_CANDIDATES:
        if os.path.exists(p):
            return p
    raise RuntimeError("no Edge/Chrome found")


def render_dir(folder, pattern="*.svg"):
    browser = find_browser()
    profile = os.path.join(tempfile.gettempdir(), "cas_ui_render_profile")
    os.makedirs(profile, exist_ok=True)
    folder = os.path.abspath(folder)
    files = sorted(glob.glob(os.path.join(folder, pattern)))
    for svg_path in files:
        with open(svg_path, "r", encoding="utf-8") as f:
            head = f.read(600)
        m = re.search(r'width="(\d+)" height="(\d+)"', head)
        if not m:
            print("skip (no size):", svg_path)
            continue
        w, h = int(m.group(1)), int(m.group(2))
        png_path = os.path.splitext(svg_path)[0] + ".png"
        url = "file:///" + svg_path.replace("\\", "/")
        cmd = [
            browser, "--headless=new", "--disable-gpu", "--hide-scrollbars",
            "--no-first-run", "--disable-extensions", "--allow-file-access-from-files",
            "--user-data-dir=" + profile,
            "--screenshot=" + png_path.replace("\\", "/"),
            "--window-size=%d,%d" % (w, h),
            url,
        ]
        r = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=120)
        ok = os.path.exists(png_path)
        print(("OK  " if ok else "FAIL") + " %s (%dx%d)" % (os.path.basename(png_path), w, h))
        if not ok:
            print(r.stderr.decode("utf-8", "ignore")[-500:])


if __name__ == "__main__":
    target = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "current")
    render_dir(target)

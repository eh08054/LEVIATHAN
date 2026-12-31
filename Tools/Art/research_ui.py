"""Research page v5 art (no paid generation).

    python Tools/Art/research_ui.py

Writes into Assets/Resources/UiKit3/:
  icons/<name>.png   white line icons (96 px) for every research, branch and panel heading, drawn from the SVG paths
                     below by headless Edge (transparent background), tinted in USS
  tab.png, tab_on.png, node.png, node_sel.png, btn.png, btn_pri.png
                     raised 9-slice pieces: a vertical gradient, a light top edge and a dark bottom lip (USS has no
                     gradients or shadows)
  glow.png           a soft cyan glow for the chosen research card (9-slice)
  city.png           the faint city behind the page: Art/Illust/event_external faded out from the bottom-left corner
"""
import os, subprocess, sys
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Resources", "UiKit3")
EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

ICONS = {
    # branches
    "edu": '<path d="M3 6c3-1.5 6-1.5 9 0v13c-3-1.5-6-1.5-9 0zM21 6c-3-1.5-6-1.5-9 0v13c3-1.5 6-1.5 9 0z"/>',
    "psy": '<path d="M9 4a4 4 0 0 0-4 4 3.5 3.5 0 0 0-1 6 4 4 0 0 0 5 5h1V4zM15 4a4 4 0 0 1 4 4 3.5 3.5 0 0 1 1 6 4 4 0 0 1-5 5h-1V4z"/>',
    "tech": '<rect x="6" y="6" width="12" height="12" rx="1.5"/><rect x="9.5" y="9.5" width="5" height="5"/><path d="M9 2v4M15 2v4M9 18v4M15 18v4M2 9h4M2 15h4M18 9h4M18 15h4"/>',
    "life": '<path d="M7 3c0 6 10 6 10 12s-10 3-10 6M17 3c0 6-10 6-10 12M9 6h6M9 18h6M8.5 12h7"/>',
    # education
    "edu1": '<path d="M2 9l10-5 10 5-10 5z"/><path d="M6 11v5c3 2 9 2 12 0v-5M22 9v6"/>',
    "edu2": '<circle cx="10" cy="10" r="6"/><path d="m14.5 14.5 6 6M7.5 10l2 2 3.5-4"/>',
    "edu_record": '<path d="M6 3h9l4 4v14H6z"/><path d="M15 3v4h4M9 11h7M9 14h7M9 17h4"/>',
    "edu3": '<rect x="3" y="7" width="18" height="13" rx="2"/><path d="M9 7V4h6v3M3 13h18M11 13v2h2v-2"/>',
    "edu_play": '<path d="M12 3l2.5 6 6.5.5-5 4.2 1.6 6.3L12 16.6 6.4 20l1.6-6.3-5-4.2 6.5-.5z"/>',
    "edu_life": '<circle cx="5" cy="18" r="2"/><circle cx="19" cy="6" r="2"/><path d="M7 18h6a3 3 0 0 0 0-6h-2a3 3 0 0 1 0-6h6"/>',
    "edu_rank": '<path d="M3 21h18M5 21v-5h4v5M10 21V11h4v10M15 21V5h4v16"/>',
    "edu_dream": '<path d="M20 14a8 8 0 1 1-10-10 6.5 6.5 0 0 0 10 10z"/><path d="M17 3v3M15.5 4.5h3"/>',
    # psychology
    "psy1": '<rect x="3" y="4" width="18" height="13" rx="1.5"/><path d="M12 14s-3.5-2-3.5-4.2A1.8 1.8 0 0 1 12 9a1.8 1.8 0 0 1 3.5.8C15.5 12 12 14 12 14zM8 21h8"/>',
    "psy2": '<path d="M6 16v-5a6 6 0 0 1 12 0v5l2 2H4z"/><path d="M10 20a2 2 0 0 0 4 0"/>',
    "psy3": '<rect x="3" y="5" width="18" height="5" rx="1"/><rect x="3" y="14" width="18" height="5" rx="1"/><path d="m6 7.5 1 1 2-2"/>',
    "psy_need": '<path d="M4 9h16v11H4z"/><path d="M12 9v11M4 9l2-4h12l2 4M9 5c0 2 3 4 3 4s3-2 3-4"/>',
    "psy_tune": '<path d="M4 6h10M18 6h2M4 12h4M12 12h8M4 18h12"/><circle cx="16" cy="6" r="2"/><circle cx="10" cy="12" r="2"/><circle cx="18" cy="18" r="2"/>',
    "psy_mood": '<path d="M7 17a4 4 0 0 1 0-8 5 5 0 0 1 9.6-1.5A3.5 3.5 0 0 1 17 17z"/><path d="M9 21l1-2M13 21l1-2"/>',
    "psy_bliss": '<circle cx="12" cy="12" r="9"/><path d="M8 14c1 1.5 2.5 2 4 2s3-.5 4-2M9 9.5v.5M15 9.5v.5"/>',
    "psy_calm": '<path d="M4 9h4l5-4v14l-5-4H4z"/><path d="M17 9l4 6M21 9l-4 6"/>',
    # technology
    "tech1": '<circle cx="12" cy="12" r="2"/><path d="M8.5 15.5a5 5 0 0 1 0-7M15.5 8.5a5 5 0 0 1 0 7M5.6 18.4a9 9 0 0 1 0-12.8M18.4 5.6a9 9 0 0 1 0 12.8"/>',
    "tech2": '<path d="M12 3 2.5 20h19z"/><circle cx="12" cy="14" r="2.2"/><path d="M8.5 14q3.5-4 7 0q-3.5 4-7 0"/>',
    "tech_grid": '<path d="M13 2 6 13h5l-1 9 7-11h-5z"/>',
    "tech_open": '<rect x="3" y="4" width="18" height="13" rx="1.5"/><path d="M8 21h8M12 17v4M7 13l3-3 3 2 4-5"/>',
    "tech_shadow": '<rect x="6" y="6" width="12" height="12" rx="1.5"/><path d="M12 6v12M9 2v4M15 2v4M9 18v4M15 18v4M2 9h4M2 15h4M18 9h4M18 15h4"/><path d="M12 6h4.5A1.5 1.5 0 0 1 18 7.5v9a1.5 1.5 0 0 1-1.5 1.5H12" fill="#fff" fill-opacity=".35"/>',
    "tech3": '<circle cx="12" cy="12" r="3"/><path d="M12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9 7 7M17 17l2.1 2.1M4.9 19.1 7 17M17 7l2.1-2.1"/>',
    "tech_limit": '<path d="M12 3v8"/><path d="M6.3 6.3a8 8 0 1 0 11.4 0"/>',
    "tech_assist": '<path d="M4 5h16v10H9l-5 4z"/><path d="M8 9h8M8 12h5"/>',
    "tech_twin": '<path d="M3 8l5-3 5 3v6l-5 3-5-3z"/><path d="M11 10l5-3 5 3v6l-5 3-5-3z" stroke-dasharray="2 2"/>',
    # life science
    "life1": '<path d="M12 20s-7-4.5-7-10a4 4 0 0 1 7-2.6A4 4 0 0 1 19 10c0 5.5-7 10-7 10z"/><path d="M8 12h2l1-2 2 4 1-2h2"/>',
    "life2": '<path d="M12 3l7 3v6c0 4-3 7.5-7 9-4-1.5-7-5-7-9V6z"/><path d="M12 9v6M9 12h6"/>',
    "life_sleep": '<path d="M19 15a7 7 0 1 1-9-9 5.5 5.5 0 0 0 9 9z"/><path d="M15 3h4l-4 4h4"/>',
    "life_care": '<path d="M3 14h3l4 3h5a2 2 0 0 0 0-4h-3M6 14v6M15 17l4-3a1.5 1.5 0 0 1 2 2l-5 4H6"/><path d="M14 9s-3-1.8-3-3.6A1.6 1.6 0 0 1 14 5a1.6 1.6 0 0 1 3 1.4C17 8.2 14 9 14 9z"/>',
    "life_pill": '<rect x="3" y="8" width="18" height="8" rx="4" transform="rotate(-35 12 12)"/><path d="M9.7 8.2l4.6 7.6"/>',
    "life3": '<path d="M6 3h12M6 21h12M7 3c0 5 10 5 10 9s-10 4-10 9M17 3c0 5-10 5-10 9s10 4 10 9"/>',
    "life_youth": '<path d="M12 21v-8"/><path d="M12 13c0-5 4-8 9-8 0 5-4 8-9 8zM12 15c0-3.5-3-6-7-6 0 3.5 3 6 7 6z"/>',
    "life_gene": '<path d="M7 3c0 6 10 6 10 12s-10 3-10 6M17 3c0 6-10 6-10 12M9 6h6M9 18h6M8.5 12h7"/>',
    # panel headings and rows
    "flask": '<path d="M9 3h6M10 3v6l-5 9a2 2 0 0 0 1.8 3h10.4a2 2 0 0 0 1.8-3l-5-9V3"/><path d="M7.5 15h9"/>',
    "clock": '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
    "bolt": '<path d="M13 2 6 13h5l-1 9 7-11h-5z"/>',
    "list": '<path d="M9 6h11M9 12h11M9 18h11"/><circle cx="5" cy="6" r="1"/><circle cx="5" cy="12" r="1"/><circle cx="5" cy="18" r="1"/>',
    "hand": '<path d="M7 11V5.5a1.5 1.5 0 0 1 3 0V10M10 9.5V4a1.5 1.5 0 0 1 3 0v6M13 9.5V5.5a1.5 1.5 0 0 1 3 0V12M16 10a1.5 1.5 0 0 1 3 0v4a7 7 0 0 1-7 7h-1a6 6 0 0 1-5-2.7L3.5 14a1.5 1.5 0 0 1 2.5-1.7L7 14"/>',
    "speed": '<path d="M4 16a8 8 0 1 1 16 0"/><path d="m12 16 4-5"/>',
    "info": '<circle cx="12" cy="12" r="9"/><path d="M12 11v6M12 7.5v.5"/>',
    "power": '<path d="M12 3l7 4v6c0 4-3 7-7 8-4-1-7-4-7-8V7z"/><path d="M12 8v5M10 11h4"/>',
    "check": '<path d="m5 12 5 5 9-10"/>',
    "chart": '<path d="M4 20V4M4 20h16"/><path d="m7 15 4-4 3 3 5-6"/>',
    "lock": '<rect x="6" y="11" width="12" height="9" rx="1"/><path d="M8.5 11V8a3.5 3.5 0 0 1 7 0v3"/>',
    "unlock": '<rect x="6" y="11" width="12" height="9" rx="1"/><path d="M8.5 11V8a3.5 3.5 0 0 1 6.8-1.2"/>',
    "event": '<path d="M5 4h14v16H5z"/><path d="M8 8h8M8 12h8M8 16h5"/>',
    "policy": '<path d="M6 3h9l4 4v14H6z"/><path d="M9 12l2 2 4-4"/>',
    "fork": '<circle cx="6" cy="6" r="2"/><circle cx="6" cy="18" r="2"/><circle cx="18" cy="12" r="2"/><path d="M8 6h4l4 6M8 18h4l4-6"/>',
    "person": '<circle cx="12" cy="8" r="3.5"/><path d="M5 20a7 7 0 0 1 14 0"/>',
    "eye": '<path d="M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
    "arrow": '<path d="M4 12h15M14 7l5 5-5 5"/>',
    "map": '<path d="M3 6l6-2 6 2 6-2v14l-6 2-6-2-6 2z"/><path d="M9 4v14M15 6v14"/>',
    "scale": '<path d="M12 3v18M7 21h10M5 7h14M5 7l-3 7a3 3 0 0 0 6 0zM19 7l-3 7a3 3 0 0 0 6 0z"/>',
}

CELL = 128   # rendered cell; the icon itself is 96 px


def icons():
    names = list(ICONS)
    cols = 8
    rows = (len(names) + cols - 1) // cols
    cells = "".join(
        f'<div style="position:absolute;left:{(i % cols) * CELL + 16}px;top:{(i // cols) * CELL + 16}px;width:96px;height:96px">'
        f'<svg viewBox="0 0 24 24" width="96" height="96" fill="none" stroke="#fff" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round">{ICONS[n]}</svg></div>'
        for i, n in enumerate(names))
    html = os.path.join(OUT, "_icons.html")
    with open(html, "w", encoding="utf-8") as f:
        f.write(f'<!DOCTYPE html><html><body style="margin:0;background:transparent">{cells}</body></html>')
    png = os.path.join(OUT, "_icons.png")
    subprocess.run([EDGE, "--headless", "--disable-gpu", "--hide-scrollbars", "--default-background-color=00000000",
                    f"--window-size={cols * CELL},{rows * CELL}", f"--screenshot={png}", "file:///" + html.replace("\\", "/")],
                   check=True, capture_output=True)
    sheet = Image.open(png).convert("RGBA")
    os.makedirs(os.path.join(OUT, "icons"), exist_ok=True)
    for i, n in enumerate(names):
        x, y = (i % cols) * CELL + 16, (i // cols) * CELL + 16
        icon = sheet.crop((x, y, x + 96, y + 96))
        # white with the rendered coverage as alpha (Edge composites on transparent, so take the max channel)
        a = icon.split()[3]
        white = Image.new("RGBA", icon.size, (255, 255, 255, 0))
        white.putalpha(a)
        white.save(os.path.join(OUT, "icons", n + ".png"))
    os.remove(html); os.remove(png)
    print(f"{len(names)} icons")


def vgrad(w, h, top, bottom):
    img = Image.new("RGBA", (w, h))
    px = img.load()
    for y in range(h):
        t = y / max(1, h - 1)
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(4))
        for x in range(w):
            px[x, y] = c
    return img


def raised(name, w, h, top, bottom, edge, light, lip, r=8):
    """A raised piece: gradient body, 1 px edge, a light line under the top edge and a darker lip at the bottom."""
    s = 4   # draw at 4x and shrink for smooth corners
    W, H = w * s, h * s
    body = vgrad(W, H, top, bottom)
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, W - 1, H - 1 - 3 * s), r * s, fill=255)
    lipmask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(lipmask).rounded_rectangle((0, 3 * s, W - 1, H - 1), r * s, fill=255)
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    out.paste(Image.new("RGBA", (W, H), lip), (0, 0), lipmask)
    out.paste(body, (0, 0), mask)
    d = ImageDraw.Draw(out)
    d.rounded_rectangle((0, 0, W - 1, H - 1 - 3 * s), r * s, outline=edge, width=s)
    d.line((r * s, 2 * s, W - r * s, 2 * s), fill=light, width=s)
    out = out.resize((w, h), Image.LANCZOS)
    out.save(os.path.join(OUT, name + ".png"))


def glow():
    w = h = 160
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((44, 44, w - 44, h - 44), 14, outline=(53, 201, 232, 255), width=16)
    soft = img.filter(ImageFilter.GaussianBlur(14))
    tight = img.filter(ImageFilter.GaussianBlur(5))
    out = Image.alpha_composite(soft, soft)
    out = Image.alpha_composite(out, tight)
    out.save(os.path.join(OUT, "glow.png"))


def city():
    src = Image.open(os.path.join(ROOT, "Assets", "Resources", "Art", "Illust", "event_external.png")).convert("RGB")
    w, h = 1600, int(1600 * src.height / src.width)
    img = src.resize((w, h), Image.LANCZOS)
    # bluer and darker, then faded out from the bottom-left corner
    r, g, b = img.split()
    img = Image.merge("RGB", (r.point(lambda v: v * 0.6), g.point(lambda v: v * 0.8), b.point(lambda v: min(255, v * 1.05))))
    mask = Image.new("L", (w, h), 0)
    px = mask.load()
    for y in range(h):
        for x in range(w):
            dx, dy = x / w, (h - y) / h
            dist = (dx * dx * 0.9 + dy * dy * 1.3) ** 0.5
            v = 1 - (dist - 0.3) / 0.6
            px[x, y] = int(255 * 0.8 * max(0.0, min(1.0, v)))
    img.putalpha(mask)
    img.save(os.path.join(OUT, "city.png"))


def main():
    os.makedirs(OUT, exist_ok=True)
    icons()
    raised("tab", 64, 56, (40, 70, 112, 200), (22, 42, 72, 200), (110, 170, 230, 110), (180, 220, 255, 60), (6, 12, 24, 220))
    raised("tab_on", 64, 56, (46, 100, 162, 235), (26, 60, 108, 235), (53, 201, 232, 255), (200, 240, 255, 110), (8, 30, 56, 235))
    raised("node", 64, 80, (36, 64, 104, 215), (18, 36, 64, 215), (110, 170, 230, 120), (180, 220, 255, 50), (6, 12, 24, 220))
    raised("node_sel", 64, 100, (30, 92, 154, 235), (14, 54, 102, 235), (53, 201, 232, 255), (200, 240, 255, 120), (4, 26, 50, 235), r=10)
    raised("btn", 64, 52, (56, 94, 142, 240), (24, 46, 80, 240), (120, 180, 240, 150), (200, 230, 255, 90), (8, 16, 30, 240))
    raised("btn_pri", 64, 52, (90, 160, 255, 255), (47, 100, 200, 255), (125, 180, 255, 255), (220, 240, 255, 150), (26, 58, 122, 255))
    glow()
    city()
    print("done:", OUT)


if __name__ == "__main__":
    main()

"""Textures for the control-room UI trial (Tools/Mockups/, docs/Dialog.md 2026-12-21).

USS has no gradients, shadows or noise, so the room's materials are drawn here once with PIL (no paid generation):
paper grain, the teleprinter's sprocket holes, tape, a raised hard key (9-slice, its bottom edge baked in),
a soft shadow (9-slice), the red alarm light, the desk lamp's pool, the desk and the vignette.

    python Tools/Art/room_ui.py        -> Assets/Resources/UiKit4/*.png
    python Tools/Art/room_ui.py main   -> only the main screen's room (room_main, holo_over)
    python Tools/Art/room_ui.py tutorial -> only the tutorial (spot_hole, nb_line)
    python Tools/Art/room_ui.py light    -> only the cursor's light (light_hole)
    python Tools/Art/room_ui.py intro  -> only the opening (arch_<i>, graph, eye_ring)
    python Tools/Art/room_ui.py title  -> only the title screen (title_window, title_holo, title_shade, title_grain)
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "UiKit4")
random.seed(7)


def save(img, name):
    os.makedirs(OUT, exist_ok=True)
    img.save(os.path.join(OUT, name + ".png"))
    print(name, img.size)


def grain(w, h, base, amount=6, fibres=120):
    """warm paper: flat colour, fine noise, a few long faint fibres"""
    img = Image.new("RGB", (w, h), base)
    px = img.load()
    for y in range(h):
        for x in range(w):
            n = random.randint(-amount, amount)
            r, g, b = px[x, y]
            px[x, y] = (r + n, g + n, b + n - 1)
    d = ImageDraw.Draw(img)
    for _ in range(fibres):
        x, y = random.randrange(w), random.randrange(h)
        a = random.uniform(0, math.pi)
        l = random.randint(10, 40)
        c = tuple(v - random.randint(8, 16) for v in base)
        d.line([(x, y), (x + math.cos(a) * l, y + math.sin(a) * l)], fill=c, width=1)
    return img.filter(ImageFilter.GaussianBlur(0.4))


def radial(w, h, color, alpha, falloff=1.0, cx=0.5, cy=0.5):
    img = Image.new("RGBA", (w, h))
    px = img.load()
    for y in range(h):
        for x in range(w):
            dx, dy = (x / w - cx) * 2, (y / h - cy) * 2
            t = max(0.0, 1 - math.sqrt(dx * dx + dy * dy))
            px[x, y] = color + (int(alpha * t ** falloff),)
    return img


def main():
    # paper: the teleprinter roll (cool white) and report paper (warm)
    save(grain(512, 512, (241, 237, 226)), "paper_telex")
    save(grain(512, 512, (234, 227, 208)), "paper")

    # sprocket hole, tiled down both edges of the telex paper (18 x 22 tile)
    hole = Image.new("RGBA", (18, 22))
    ImageDraw.Draw(hole).ellipse((5, 7, 12, 14), fill=(28, 23, 21, 255))
    save(hole, "telex_hole")

    # tape: translucent with torn ends
    tape = Image.new("RGBA", (92, 28))
    d = ImageDraw.Draw(tape)
    pts = [(0, 3)] + [(random.randint(0, 4), y) for y in range(4, 26, 3)] + [(0, 26), (92, 25)] + \
          [(92 - random.randint(0, 4), y) for y in range(24, 2, -3)] + [(92, 2)]
    d.polygon(pts, fill=(230, 220, 180, 150))
    save(tape, "tape")

    # hard key: cream face with a light top line, a darker bottom lip and a soft drop, 9-slice (slice 14)
    k = Image.new("RGBA", (64, 64))
    sh = Image.new("RGBA", (64, 64))
    ImageDraw.Draw(sh).rounded_rectangle((3, 10, 60, 62), 10, fill=(0, 0, 0, 120))
    k.alpha_composite(sh.filter(ImageFilter.GaussianBlur(3)))
    d = ImageDraw.Draw(k)
    d.rounded_rectangle((2, 2, 61, 57), 8, fill=(156, 147, 120, 255))     # lip
    face = Image.new("RGBA", (60, 50))
    fd = ImageDraw.Draw(face)
    for y in range(50):
        t = y / 49
        c = tuple(int(a + (b - a) * t) for a, b in zip((243, 238, 223), (216, 208, 184)))
        fd.line([(0, y), (59, y)], fill=c + (255,))
    mask = Image.new("L", (60, 50))
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, 59, 49), 8, fill=255)
    k.paste(face, (2, 2), mask)
    d.line([(10, 3), (53, 3)], fill=(255, 255, 255, 220))
    save(k, "key")

    # soft shadow behind paper, 9-slice (slice 32)
    s = Image.new("RGBA", (96, 96))
    ImageDraw.Draw(s).rectangle((24, 26, 72, 74), fill=(0, 0, 0, 170))
    save(s.filter(ImageFilter.GaussianBlur(10)), "shadow")

    # lights
    save(radial(512, 256, (214, 40, 30), 90, 1.4, 0.5, 0.0), "alarm")
    save(radial(512, 512, (255, 190, 120), 46, 1.6), "lamp")
    v = Image.new("RGBA", (480, 270))
    px = v.load()
    for y in range(270):
        for x in range(480):
            dx, dy = (x / 480 - .5) / .75, (y / 270 - .55) / .7
            r = math.sqrt(dx * dx + dy * dy) * 2
            px[x, y] = (0, 0, 0, int(165 * min(1, max(0, (r - .55) / .45)) ** 1.2))
    save(v.filter(ImageFilter.GaussianBlur(4)), "vignette")

    # the desk in the dark: near-black warm wood with faint grain lines
    desk = Image.new("RGB", (480, 270))
    d = ImageDraw.Draw(desk)
    for y in range(270):
        t = y / 269
        d.line([(0, y), (479, y)], fill=tuple(int(a + (b - a) * t) for a, b in zip((28, 23, 21), (12, 10, 9))))
    px = desk.load()
    for y in range(270):
        for x in range(480):
            n = random.randint(-2, 2)
            r_, g, b_ = px[x, y]
            px[x, y] = (r_ + n, g + n, b_ + n)
    save(desk.filter(ImageFilter.GaussianBlur(0.8)), "desk")

    # scanlines for the camera monitor (tiled)
    sc = Image.new("RGBA", (4, 3))
    ImageDraw.Draw(sc).line([(0, 0), (3, 0)], fill=(0, 0, 0, 70))
    save(sc, "scan")

    room_pages()
    room_main()


ART = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Art")
BLOCKS = ["culture", "shop", "admin", "home", "edu", "logistics", "energy", "research", "medical", "security", "site"]
BRANCHES = ["education", "psychology", "technology", "life"]


def mono(img, sepia=0.0, contrast=1.15, bright=1.0):
    """black-and-white evidence print: grey, a little contrast, an optional warm cast"""
    g = img.convert("L").point(lambda v: max(0, min(255, int(((v - 128) * contrast + 128) * bright))))
    out = Image.merge("RGB", (g, g, g))
    if sepia > 0:
        tint = Image.new("RGB", out.size, (112, 84, 52))
        out = Image.blend(out, Image.composite(tint, out, g.point(lambda v: 255 - v)), sepia)
    return out


def room_pages():
    """the research board and the observation desk (2026-12-22): cork, manila, pins, black-and-white prints"""
    # cork board: dark warm cork with light and dark specks (tiled)
    cork = Image.new("RGB", (256, 256), (43, 38, 32))
    px = cork.load()
    for y in range(256):
        for x in range(256):
            n = random.randint(-5, 5)
            r, g, b = px[x, y]
            px[x, y] = (r + n, g + n, b + n)
    d = ImageDraw.Draw(cork)
    for _ in range(900):
        x, y = random.randrange(256), random.randrange(256)
        c = (62, 54, 44) if random.random() < 0.5 else (28, 24, 20)
        d.ellipse((x, y, x + random.choice((1, 1, 2)), y + random.choice((1, 1, 2))), fill=c)
    save(cork.filter(ImageFilter.GaussianBlur(0.3)), "cork")

    save(grain(512, 512, (199, 174, 126), amount=5, fibres=80), "manila")

    # push pin: a red head with a highlight and a soft shadow
    pin = Image.new("RGBA", (32, 32))
    sh = Image.new("RGBA", (32, 32))
    ImageDraw.Draw(sh).ellipse((9, 12, 27, 30), fill=(0, 0, 0, 140))
    pin.alpha_composite(sh.filter(ImageFilter.GaussianBlur(2.5)))
    d = ImageDraw.Draw(pin)
    d.ellipse((6, 5, 24, 23), fill=(150, 30, 26, 255))
    d.ellipse((8, 6, 22, 20), fill=(196, 48, 42, 255))
    d.ellipse((11, 8, 16, 13), fill=(240, 150, 140, 255))
    save(pin, "pin")

    # black-and-white prints of the district cameras (evidence photos, the map's snapshots)
    for key in BLOCKS:
        src = os.path.join(ART, "Blocks", key + ".png")
        if os.path.exists(src):
            im = Image.open(src).convert("RGB")
            im = im.resize((im.width // 2, im.height // 2), Image.LANCZOS)
            save(mono(im, contrast=1.2), "still_" + key)
    # mug shots of the ten residents
    for i in range(1, 11):
        src = os.path.join(ART, "Cast", f"c{i:02d}_neutral.png")
        if os.path.exists(src):
            im = Image.open(src).convert("RGBA")
            bg = Image.new("RGBA", im.size, (226, 222, 212, 255))
            bg.alpha_composite(im)
            im = bg.convert("RGB")
            if im.width > 512:
                im = im.resize((512, int(im.height * 512 / im.width)), Image.LANCZOS)
            save(mono(im, contrast=1.1), f"face_c{i:02d}")
    # the research cards' photos: one per branch, old print with a warm cast
    for b in BRANCHES:
        src = os.path.join(ART, "Illust", f"branch_{b}.png")
        if os.path.exists(src):
            im = Image.open(src).convert("RGB")
            if im.width > 640:
                im = im.resize((640, int(im.height * 640 / im.width)), Image.LANCZOS)
            save(mono(im, sepia=0.35, contrast=1.1), "branch_" + b)


# The main screen's room (Tools/Mockups/02_main/room_main.html), 1920 x 1080 at the UI's reference size: the dark wall, a long window
# over the night city at the top, the desk along the bottom and the hologram table, with a feathered elliptical hole where the
# 3D model shows through (OpsRoomMain.cs fits the model camera's rect to the hole). holo_over is the table's glowing ring and a
# faint teal wash, laid over the model. Keep HOLE in step with RoomHole in OpsRoomMain.cs.
W, H = 1920, 1080
WINDOW = (420, 0, 1500, 196)
HOLE = (960, 545, 545, 290)      # centre x, y, radius x, y
TABLE = (960, 772, 640, 156)


def room_main():
    import numpy as np
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    # wall: deep teal-black, darker toward the floor
    t = yy / H
    img = np.zeros((H, W, 3), np.float32)
    top, bot = np.array([11, 26, 32], np.float32), np.array([6, 13, 16], np.float32)
    img[:] = (top * (1 - t[..., None]) + bot * t[..., None])
    # wall panels: faint vertical seams every 240 px
    seam = ((xx % 240) < 2) & (yy < H - 190)
    img[seam] += 6
    # the window: the city at night, blurred, in a dark frame with two mullions
    x0, y0, x1, y1 = WINDOW
    city = Image.open(os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "UiKit3", "city.png")).convert("RGB")
    cw, ch = x1 - x0, y1 - y0
    sc = max(cw / city.width, ch / city.height * 2.2)
    city = city.resize((int(city.width * sc), int(city.height * sc)), Image.LANCZOS)
    oy = int(city.height * 0.42)
    crop = city.crop(((city.width - cw) // 2, oy, (city.width - cw) // 2 + cw, oy + ch)).filter(ImageFilter.GaussianBlur(2.5))
    c = np.asarray(crop, np.float32) * 0.62
    c[..., 2] *= 1.08
    img[y0:y1, x0:x1] = c
    # inner shadow of the window frame
    ix = np.minimum(xx[y0:y1, x0:x1] - x0, x1 - 1 - xx[y0:y1, x0:x1])
    iy = y1 - 1 - yy[y0:y1, x0:x1]
    shade = np.clip(np.minimum(ix, iy) / 40.0, 0, 1)
    img[y0:y1, x0:x1] *= (0.35 + 0.65 * shade)[..., None]
    frame = np.array([10, 17, 20], np.float32)
    img[y0:y1 + 6, x0 - 6:x0] = frame
    img[y0:y1 + 6, x1:x1 + 6] = frame
    img[y1:y1 + 6, x0 - 6:x1 + 6] = frame
    for mx in (780, 1140):
        img[y0:y1, mx:mx + 6] = frame
    # lamps: a warm pool top right, a cool glow over the table
    def pool(cx, cy, rx, ry, col, a):
        d = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
        k = np.clip(1 - d, 0, 1) ** 1.6 * a
        return k[..., None] * np.array(col, np.float32)
    img += pool(1650, 300, 700, 560, (255, 196, 120), 0.10)
    img += pool(960, 560, 760, 420, (69, 227, 242), 0.07)
    # the desk along the bottom
    dy0 = H - 190
    desk = (yy >= dy0)
    dt = np.clip((yy - dy0) / 190.0, 0, 1)
    dcol = np.array([42, 38, 32], np.float32) * (1 - dt[..., None]) + np.array([23, 20, 15], np.float32) * dt[..., None]
    img = np.where(desk[..., None], dcol, img)
    img[dy0:dy0 + 2] = np.array([58, 52, 42], np.float32)
    grainx = ((xx % 9) < 3) & desk
    img[grainx] += 2.5
    # shadow above the desk edge
    sh = np.clip(1 - (dy0 - yy) / 40.0, 0, 1) * (yy < dy0)
    img *= (1 - 0.45 * sh)[..., None]
    # the hologram table: a dark round top with a soft rim
    cx, cy, rx, ry = TABLE
    d = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
    inside = d <= 1
    tcol = np.array([31, 42, 46], np.float32) * (1 - d[..., None]) + np.array([15, 20, 22], np.float32) * d[..., None]
    img = np.where(inside[..., None], tcol, img)
    rim = np.clip(1 - np.abs(d - 0.985) / 0.02, 0, 1)
    img += rim[..., None] * np.array([40, 46, 44], np.float32) * (yy < cy)[..., None]
    # table's shadow on the desk
    ds = np.sqrt(((xx - cx) / (rx * 1.05)) ** 2 + ((yy - cy - 40) / (ry * 1.2)) ** 2)
    img *= (1 - 0.5 * np.clip(1 - ds, 0, 1) * (~inside))[..., None]
    # no vignette: the cursor's light (light_hole) darkens the room around the pointer instead (2026-12-23)
    # the hole: the model shows through an ellipse, feathered
    hx, hy, hrx, hry = HOLE
    hd = np.sqrt(((xx - hx) / hrx) ** 2 + ((yy - hy) / hry) ** 2)
    alpha = np.clip((hd - 0.80) / 0.20, 0, 1)
    alpha = alpha * alpha * (3 - 2 * alpha)
    out = np.dstack([np.clip(img, 0, 255), alpha * 255]).astype(np.uint8)
    save(Image.fromarray(out, "RGBA"), "room_main")

    # over the model: the table's glowing ring and a faint teal wash in the hole
    over = np.zeros((H, W, 4), np.float32)
    rd = np.sqrt(((xx - cx) / (rx * 0.74)) ** 2 + ((yy - cy) / (ry * 0.74)) ** 2)
    ring = np.clip(1 - np.abs(rd - 1) / 0.012, 0, 1)
    glow = np.clip(1 - np.abs(rd - 1) / 0.09, 0, 1) ** 2
    a = np.clip(ring * 0.75 + glow * 0.35, 0, 1)
    wash = np.clip(1 - hd, 0, 1) ** 0.5 * 0.08
    a = np.maximum(a, wash)
    over[..., 0], over[..., 1], over[..., 2] = 69, 227, 242
    over[..., 3] = a * 255
    over[ring > 0.5, :3] = (168, 246, 255)
    save(Image.fromarray(over.astype(np.uint8), "RGBA"), "holo_over")


def room_tutorial():
    """the first-month tutorial: the room's lights go down around one target (a soft hole, tinted in USS to the
    darkness's alpha so it meets the four dark bands around it) and the overseer's notebook paper (ruled lines, tiled)"""
    n = 256
    hole = Image.new("RGBA", (n, n))
    px = hole.load()
    for y in range(n):
        for x in range(n):
            dx, dy = (x + .5) / n * 2 - 1, (y + .5) / n * 2 - 1
            r = math.sqrt(dx * dx + dy * dy)
            t = min(1.0, max(0.0, (r - .5) / .5))
            px[x, y] = (0, 0, 0, int(255 * t * t * (3 - 2 * t)))
    save(hole, "spot_hole")
    line = Image.new("RGBA", (16, 30))
    ImageDraw.Draw(line).line([(0, 29), (15, 29)], fill=(43, 74, 120, 36))
    save(line, "nb_line")


def room_light():
    """the cursor's light (2026-12-23, replaces the fixed vignette and lamp pool): the room is evenly dim and a soft round
    hole of light follows the pointer. The texture is drawn at 4400 px in USS (.rm-light), so its middle sits on the
    pointer wherever it is and its dark rim still covers a 1920 x 1080 screen: clear to 300 px, dark from 650 px."""
    n = 512
    img = Image.new("RGBA", (n, n))
    px = img.load()
    for y in range(n):
        for x in range(n):
            r = math.hypot((x + .5) / n - .5, (y + .5) / n - .5) * 4400
            t = min(1.0, max(0.0, (r - 300) / 350))
            px[x, y] = (6, 5, 4, int(255 * t * t * (3 - 2 * t)))
    save(img, "light_hole")


def room_intro():
    """the opening in the room (OpsRoomIntro.cs): the archive's pictures as old black-and-white prints, graph paper
    for the recovery record (tiled), and the hologram table's ring glowing for the first time"""
    import numpy as np
    art = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "Art", "Intro")
    for i in range(7):
        src = os.path.join(art, f"archive_{i}.png")
        if os.path.exists(src):
            im = Image.open(src).convert("RGB").resize((768, 384), Image.LANCZOS)
            save(mono(im, sepia=0.18, contrast=1.15), f"arch_{i}")
    g = Image.new("RGB", (48, 48), (239, 237, 228))
    d = ImageDraw.Draw(g)
    for k in (0, 24):
        d.line([(0, k), (47, k)], fill=(206, 222, 220))
        d.line([(k, 0), (k, 47)], fill=(206, 222, 220))
    save(g, "graph")
    w, h = 760, 240
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    rx, ry = 340.0, 90.0
    dx, dy = (xx - w / 2) / rx, (yy - h / 2) / ry
    r = np.sqrt(dx * dx + dy * dy)
    grad = np.sqrt((dx / rx) ** 2 + (dy / ry) ** 2) / np.maximum(r, 1e-3)
    dist = np.abs(r - 1) / np.maximum(grad, 1e-4)   # px from the ellipse line
    a = np.clip(1 - dist / 2.2, 0, 1) * 0.85 + np.exp(-dist / 9) * 0.45 + np.where(r < 1, np.exp(-(1 - r) * 5) * 0.18, 0)
    edge = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    a *= np.clip(edge / 24.0, 0, 1)   # no hard box at the texture's edge
    out = np.zeros((h, w, 4), np.float32)
    out[..., 0], out[..., 1], out[..., 2] = 69, 227, 242
    out[dist < 1.6, :3] = (168, 246, 255)
    out[..., 3] = np.clip(a, 0, 1) * 255
    save(Image.fromarray(out.astype(np.uint8), "RGBA"), "eye_ring")


def room_title():
    """the title screen (2026-12-23, mock-up Tools/Mockups/03_title/room_title_bg.html?v=t2_window): the picture made for
    it (Tools/Art/painted/city_bg/t2_window.png, the control room's window over the half-built city), a shade that darkens
    the left where the name and the menu sit plus a soft edge, and a tile of film grain laid over everything"""
    import numpy as np
    src = os.path.join(os.path.dirname(__file__), "painted", "city_bg", "t2_window.png")
    Image.open(src).convert("RGB").save(os.path.join(OUT, "title_window.png"))
    print("title_window")
    # the hologram seen through the pointer's lens (made by Tools/Art/title_holo.py from the same picture)
    holo = os.path.join(os.path.dirname(__file__), "painted", "city_bg", "t2_window_holo.png")
    Image.open(holo).convert("RGB").save(os.path.join(OUT, "title_holo.png"))
    print("title_holo")
    w, h = 960, 540
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = xx / w, yy / h
    left = np.clip(1 - u / 0.52, 0, 1)
    left = 0.78 * np.clip(left * 1.55 - 0.55, 0, 1) + 0.35 * np.clip(left * 1.6, 0, 1) * (1 - np.clip(left * 1.55 - 0.55, 0, 1))
    edge = np.sqrt(((u - 0.6) / 0.8) ** 2 + ((v - 0.5) / 0.75) ** 2)
    vig = np.clip((edge - 0.55) / 0.5, 0, 1) * 0.55
    a = 1 - (1 - left) * (1 - vig)
    out = np.zeros((h, w, 4), np.uint8)
    out[..., 0], out[..., 1], out[..., 2] = 3, 7, 10
    out[..., 3] = (np.clip(a, 0, 1) * 255).astype(np.uint8)
    save(Image.fromarray(out, "RGBA"), "title_shade")
    rng = np.random.default_rng(11)
    n = rng.normal(0, 1, (256, 256))
    g = np.zeros((256, 256, 4), np.uint8)
    g[..., :3] = np.where(n[..., None] > 0, 255, 0)
    g[..., 3] = (np.clip(np.abs(n) * 3, 0, 7)).astype(np.uint8)
    save(Image.fromarray(g, "RGBA"), "title_grain")


if __name__ == "__main__":
    import sys
    if sys.argv[1:] == ["main"]:
        room_main()
    elif sys.argv[1:] == ["tutorial"]:
        room_tutorial()
    elif sys.argv[1:] == ["intro"]:
        room_intro()
    elif sys.argv[1:] == ["light"]:
        room_light()
    elif sys.argv[1:] == ["title"]:
        room_title()
    else:
        main()
        room_tutorial()
        room_intro()
        room_light()
        room_title()

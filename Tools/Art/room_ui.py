"""Textures for the control-room UI trial (Tools/Art/proto/room/, docs/Dialog.md 2026-12-21).

USS has no gradients, shadows or noise, so the room's materials are drawn here once with PIL (no paid generation):
paper grain, the teleprinter's sprocket holes, tape, a raised hard key (9-slice, its bottom edge baked in),
a soft shadow (9-slice), the red alarm light, the desk lamp's pool, the desk and the vignette.

    python Tools/Art/room_ui.py        -> Assets/Resources/UiKit4/*.png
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


if __name__ == "__main__":
    main()

"""District outlines, pins, roads and the AI ring for the v9 city picture (2026-11-27, free).

    uv run --with opencv-python-headless --with numpy --with pillow python Tools/Art/city_v9_zones.py [v9b|target]

'target' fits the current main picture (the model look target); see MATCH below.

Tools/Art/painted/city_v9/zones.txt is projected from the Unity camera (capture space). GPT redraws the view a little
wider, so the ground is carried onto day.png by the homography between the city plate's corners in both (CAP from
the 'plate' line, DAY read off gridded crops of day.png). Writes Assets/Resources/Map/zones_v8.txt (the file OpsMap
reads; name kept): 'zone <z> x y ...' outlines, 'pin <z> x y', 'center x y', 'road <wide> x0 y0 x1 y1', 'ring cx cy
rx' in image fractions. Preview: Tools/Art/painted/city_v9/zones_preview.png.
"""
import os

import cv2
import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
D = os.path.join(ROOT, "Tools", "Art", "painted", "city_v9")
OUT = os.path.join(ROOT, "Assets", "Resources", "Map", "zones_v8.txt")
W, H = 1920, 1080
ZONE = {"U": 0, "C": 1, "A": 2, "H": 3, "Dd": 4, "L": 5, "E": 6, "R": 7, "M": 8, "K": 9, "S": 10}
# the plate's corners on day.png (1920 x 1080 px): far-left, far-right, near-right, near-left
DAY = [(175, 244), (1730, 243), (1908, 1032), (6, 1032)]

lines = [l.split() for l in open(os.path.join(D, "zones.txt"), encoding="utf-8") if l.strip() and not l.startswith("#")]
plate = next(l for l in lines if l[0] == "plate")
CAP = [(float(plate[1 + i * 2]) * W, float(plate[2 + i * 2]) * H) for i in range(4)]
import sys
# v9b (Tools/Art/city_v9b.py) is drawn in the camera's own frame: no homography, preview on its stitched picture
CAMERA = "v9b" in sys.argv
Hm = np.eye(3) if CAMERA else cv2.getPerspectiveTransform(np.float32(CAP), np.float32(DAY))
# target (2026-11-29): the main picture is the model look target (painted/model/model_target.png, 1536 x 1024, drawn
# from the code model). Ground landmarks (sports fields, round courts, pools, solar fields) matched by hand between
# city_v9/capture_1920.png and model_target.png; fit error under 4 px.
TARGET = "target" in sys.argv
OW, OH = (1536, 1024) if TARGET else (W, H)
if TARGET:
    MATCH = [((1112, 880), (965, 780)), ((1320, 880), (1137, 780)), ((1218, 985), (1050, 845)), ((1432, 985), (1232, 845)),
             ((900, 885), (793, 778)), ((800, 990), (708, 845)), ((190, 573), (215, 583)), ((360, 573), (355, 583)),
             ((1395, 728), (1192, 683)), ((1485, 722), (1268, 678)), ((1410, 795), (1205, 725))]
    Hm, _ = cv2.findHomography(np.float32([m[0] for m in MATCH]), np.float32([m[1] for m in MATCH]), 0)


def carry(x, y):
    p = cv2.perspectiveTransform(np.float32([[[x * W, y * H]]]), Hm)[0, 0]
    return p[0] / OW, p[1] / OH


SW, SH = (3072, 2048) if TARGET else (3840, 2160)
quads = {k: [] for k in ZONE}
out, pins = [], {}
for f in lines:
    if f[0] in ZONE:
        quads[f[0]].append(np.array([[c[0] * SW, c[1] * SH] for c in (carry(float(f[i]), float(f[i + 1])) for i in range(1, 9, 2))], np.float32))
    elif f[0] == "pin":
        pins[f[1]] = carry(float(f[2]), float(f[3]))
    elif f[0] == "road":
        a, b = carry(float(f[2]), float(f[3])), carry(float(f[4]), float(f[5]))
        out.append(f"road {f[1]} {a[0]:.4f} {a[1]:.4f} {b[0]:.4f} {b[1]:.4f}")
    elif f[0] == "ring":
        c, e = carry(float(f[1]), float(f[2])), carry(float(f[3]), float(f[4]))
        out.append(f"ring {c[0]:.4f} {c[1]:.4f} {abs(e[0] - c[0]):.4f}")

shapes = {}
bodies_preview = []
for k, z in ZONE.items():
    mask = np.zeros((SH, SW), np.uint8)
    for q in quads[k]:
        cv2.fillPoly(mask, [q.astype(np.int32)], 255)
    mask = cv2.morphologyEx(mask, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (71, 51)))
    contours, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    for c in sorted(contours, key=cv2.contourArea, reverse=True):
        if cv2.contourArea(c) < 2000:
            continue
        poly = cv2.approxPolyDP(c, 4.0, True).reshape(-1, 2)
        shapes.setdefault(z, []).append(poly)
        out.insert(0, f"zone {z} " + " ".join(f"{x / SW:.4f} {y / SH:.4f}" for x, y in poly))
for k, z in ZONE.items():
    out.append(f"pin {z} {pins[k][0]:.4f} {pins[k][1]:.4f}")
out.append(f"center {pins['A'][0]:.4f} {pins['A'][1]:.4f}")
if TARGET:
    # Bodies: each district's ground and the space its buildings rise into (hover and select light these). Tools/Art/city_idmap.cs.txt
    # raycasts the Unity model (towers 1.3x taller to match the picture) into city_v9/idmap_tall.png; its building pixels
    # are carried by the same homography, trimmed to what differs from the haze behind the city, and the rest of each
    # district is its ground outline above.
    idm = cv2.imread(os.path.join(D, "idmap_tall.png"))[:, :, ::-1]
    TW, TH = 1536, 1024
    zid = cv2.warpPerspective(np.ascontiguousarray(idm[:, :, 0]), Hm, (TW, TH), flags=cv2.INTER_NEAREST, borderValue=255)
    hgt = cv2.warpPerspective(np.ascontiguousarray(idm[:, :, 1]), Hm, (TW, TH), flags=cv2.INTER_NEAREST, borderValue=0)
    pic = cv2.imread(os.path.join(ROOT, "Tools", "Art", "painted", "model", "model_target.png"))
    lab = cv2.cvtColor(pic, cv2.COLOR_BGR2LAB).astype(np.float32)
    haze = np.median(lab[220:300], axis=0)
    solid = cv2.morphologyEx((np.linalg.norm(lab - haze[None], axis=2) > 18).astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    label = np.full((TH, TW), 255, np.uint8)
    for z, polys in shapes.items():
        for p in polys:
            cv2.fillPoly(label, [np.int32(p * [TW / SW, TH / SH])], int(z))
    tower = (hgt > 6) & (zid < 11) & (solid > 0)
    label[tower] = zid[tower]
    # the painted AI spire is taller than the model's: its column above the drum (picture pixels) joins 관리
    spire = np.zeros_like(label, bool); spire[505:600, 740:790] = True
    label[spire & (solid > 0)] = 2
    # Each body is a simple raised block, not a building-by-building trace: every ground piece swept straight up by
    # the height of its district's tallest building over it (measured on the label map, plus a small margin).
    # the city against the haze, smoothed so the glow's top edge follows the skyline loosely
    city = cv2.morphologyEx(solid, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (15, 15)))
    city = cv2.dilate(city, np.ones((5, 5), np.uint8))
    levels = {}
    for z, polys in shapes.items():
        for p in polys:
            g = np.zeros((TH, TW), np.uint8)
            cv2.fillPoly(g, [np.int32(p * [TW / SW, TH / SH])], 1)
            ys, xs = np.nonzero(g)
            cols = np.zeros(TW, bool); cols[xs.min():xs.max() + 1] = True
            # this piece's own buildings: label pixels of the district above its ground, in its columns
            tall = (label == z) & cols[None, :]
            tall[ys.max() + 1:] = False
            others = np.zeros((TH, TW), np.uint8)
            for q in polys:
                if q is not p:
                    cv2.fillPoly(others, [np.int32(q * [TW / SW, TH / SH])], 1)
            tall &= others == 0
            # the rise follows the buildings column by column (one tall tower lifts only its own stretch of the
            # district, not the whole piece): per column, the ground's top and the highest building pixel near it
            gcols = g.any(axis=0)
            gtop = np.where(gcols, g.argmax(axis=0), TH)
            # only the buildings standing on this ground: from the ground's top, climb the district's pixels
            # without a break (a few pixels of gap allowed), so towers further back that merely share the columns
            # (another piece, or the district behind) don't lift it
            h = np.zeros(TW, np.float32)
            for x in np.nonzero(gcols)[0]:
                y, gap, last = gtop[x], 0, gtop[x]
                while y > 0 and gap <= 4:
                    y -= 1
                    if tall[y, x]:
                        last, gap = y, 0
                    else:
                        gap += 1
                h[x] = gtop[x] - last
            h = cv2.dilate(h[None], np.ones((1, 31), np.uint8))[0]          # a little wider than the tower
            h = cv2.blur(h[None], (41, 1))[0]                                # soft steps between columns
            # the painted towers outgrow even the stretched model, hence the extra 15% and margin
            h = np.where(gcols, h * 1.05 + 6, 0)
            rows = np.arange(TH)[:, None]
            # six nested levels (30% to 140% of that height): filled on top of each other they make a glow that
            # fades upward, so the top edge need not meet the roofs
            for k, f in enumerate((0.25, 0.45, 0.6, 0.75, 0.9, 1.05)):
                gk = ((rows >= (gtop - h * f)[None, :]) & (rows <= ys.max()) & gcols[None, :]).astype(np.uint8)
                gk = (gk & (rows <= gtop[None, :])) | g   # the raised stretch above the ground, plus the ground
                gk = gk & (g | city)   # never into the sky: above the ground only where the picture has city
                levels.setdefault((z, k), np.zeros((TH, TW), np.uint8))
                levels[(z, k)] |= gk
    # one set of pieces per district and level (the pieces' sweeps merged), so they never overlap
    for (z, k), mk in sorted(levels.items()):
        cs, _ = cv2.findContours(mk, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        for c in sorted(cs, key=cv2.contourArea, reverse=True):
            if cv2.contourArea(c) < 150:
                continue
            poly = cv2.approxPolyDP(c, 2.0, True).reshape(-1, 2)
            out.append(f"body {z} {k} " + " ".join(f"{x / TW:.4f} {y / TH:.4f}" for x, y in poly))
            bodies_preview.append((z, poly * [SW / TW, SH / TH]))
# largest polygon of each district first (OpsMap takes the first per district)
zl = sorted([l for l in out if l.startswith("zone")], key=lambda l: (int(l.split()[1]), -len(l)))
rest = [l for l in out if not l.startswith("zone")]
with open(OUT, "w", encoding="utf-8") as f:
    f.write(("# main picture = model look target" if TARGET else "# v9 city picture") + " (Resources/Macro/city_main): districts, pins, roads, AI ring in image fractions; Tools/Art/city_v9_zones.py\n")
    f.write("\n".join(zl + rest) + "\n")
print("wrote", OUT)

COLORS = [(255, 214, 110), (255, 70, 220), (40, 225, 215), (255, 232, 180), (170, 110, 255), (255, 190, 50),
          (255, 130, 40), (110, 200, 255), (110, 255, 200), (60, 120, 255), (225, 230, 240)]
im = Image.open(os.path.join(ROOT, "Tools", "Art", "painted", "model", "model_target.png") if TARGET else os.path.join(ROOT, "Tools", "Art", "painted", "city_v9b", "day_8k.png") if CAMERA else os.path.join(D, "day.png")).convert("RGB").resize((SW, SH))
d = ImageDraw.Draw(im)
for z, polys in shapes.items():
    for p in polys:
        d.line([tuple(v) for v in p] + [tuple(p[0])], fill=COLORS[z], width=2 if TARGET else 5)
for z, p in bodies_preview:
    d.line([tuple(v) for v in p] + [tuple(p[0])], fill=COLORS[z], width=3)
for l in rest:
    f = l.split()
    if f[0] == "road":
        d.line([(float(f[2]) * SW, float(f[3]) * SH), (float(f[4]) * SW, float(f[5]) * SH)], fill=(255, 255, 255) if f[1] == "1" else (120, 220, 255), width=2)
im.resize((1536, 1024) if TARGET else (1920, 1080), Image.LANCZOS).save(os.path.join(D, "zones_preview.png"))

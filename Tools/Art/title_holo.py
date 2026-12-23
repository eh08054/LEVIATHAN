"""The title's hologram (2026-12-23, mock-up Tools/Mockups/03_title/room_title_holo.html): the title picture
(painted/city_bg/t2_window.png) as LEVIATHAN sees it, shown inside the lens that follows the pointer. Made from the
picture itself, so every tower and crane sits where it is in the photograph: its own light and shade in a teal ramp,
soft edges as accents, bloom from the bright parts, scan lines, slow bands, a faint grid, grain and a slight colour
fringe. No paid generation.

    uv run --with opencv-python-headless --with numpy python Tools/Art/title_holo.py

writes painted/city_bg/t2_window_holo.png; `python Tools/Art/room_ui.py title` installs it as UiKit4/title_holo.
"""
import os
import sys

import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "painted", "city_bg", "t2_window.png")
DST = os.path.join(HERE, "painted", "city_bg", "t2_window_holo.png")
src = cv2.imread(SRC); h, w = src.shape[:2]
g = cv2.cvtColor(src, cv2.COLOR_BGR2GRAY)
g = cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8)).apply(g).astype(np.float32) / 255.0
# body: the picture's own light and shade, lifted so dark masses stay readable
body = np.clip(g * 1.3, 0, 1) ** 1.5
# soft edges as accents, not the whole picture
edges = cv2.Canny((g * 255).astype(np.uint8), 40, 110).astype(np.float32) / 255.0
edges = cv2.GaussianBlur(edges, (0, 0), 0.8)
v = body * 0.78 + edges * 0.35
# bloom from bright parts
bright = np.clip(v - 0.45, 0, 1)
bloom = cv2.GaussianBlur(bright, (0, 0), 14) * 1.4 + cv2.GaussianBlur(bright, (0, 0), 4) * 0.6
y = np.arange(h, dtype=np.float32)[:, None]
scan = 0.72 + 0.28 * (np.sin(y * np.pi / 3.0) ** 2)             # scan lines every 3 px
band = 1.0 + 0.06 * np.sin(y / h * np.pi * 9)                     # slow brightness bands
grid = np.zeros((h, w), np.float32); grid[::64, :] = 0.05; grid[:, ::64] = 0.05
rng = np.random.default_rng(3); noise = rng.normal(0, 0.025, (h, w)).astype(np.float32)
v = (v * scan * band + bloom + grid + noise)
# colour ramp: deep teal -> cyan -> near white
def ramp(t):
    t = np.clip(t, 0, 1.4)[..., None]
    dark = np.array([22, 14, 2], np.float32) / 255     # BGR
    mid = np.array([228, 205, 40], np.float32) / 255
    hot = np.array([255, 250, 215], np.float32) / 255
    a = np.clip(t / 0.75, 0, 1); b = np.clip((t - 0.75) / 0.55, 0, 1)
    return dark * (1 - a) + mid * a * (1 - b) + hot * b
out = ramp(v)
# slight chromatic fringe: shift blue channel right, red left
out[..., 0] = np.roll(out[..., 0], 2, axis=1)
out[..., 2] = np.roll(out[..., 2], -2, axis=1)
out = (np.clip(out, 0, 1) * 255).astype(np.uint8)
cv2.imwrite(DST, out); print(out.shape)

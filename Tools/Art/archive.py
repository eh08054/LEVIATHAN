"""Pictures for the opening's archive box, one per archive subtitle (OpsIntro.CineSubs lines 0-6).
GPT Image, no style reference: archive news photographs of 2050-2069.

    python Tools/Art/archive.py gen [semi]     # paid; skips files that already exist ('semi': semi-realistic version)
    python Tools/Art/archive.py sheet [semi]   # contact sheet painted/archive[_semi]/sheet.png to review them
    python Tools/Art/archive.py install [semi] # crop to the box (2:1) into Assets/Resources/Art/Intro/archive[_semi]_<i>.png

Originals stay in Tools/Art/painted/archive/ (photographic) and archive_semi/ (semi-realistic, in the residents'
portrait style: painted/concept/citizen_c03.png as the style reference). Costs money (OpenAI API): ask before generating more.
"""
import os
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Tools", "Art", "painted", "archive")
RES = os.path.join(ROOT, "Assets", "Resources", "Art", "Intro")
SKILL = os.path.expanduser("~/.claude/plugins/cache/wuyoscar-skills/gpt-image/0.3.0/skills/gpt-image/scripts/generate.py")
SEMI = len(sys.argv) > 2 and sys.argv[2] == "semi"
if SEMI:
    OUT = OUT + "_semi"
SEMI_REF = os.path.join(ROOT, "Tools", "Art", "painted", "concept", "citizen_c03.png")
MODEL = "gpt-image-2.6-flare"
QUALITY = os.environ.get("PAINT_QUALITY", "high")

STYLE = ("Archival news photograph from a near-future world crisis (2050s-2060s), kept in a digital records archive: "
         "realistic documentary photography, desaturated muted colours with a slight cold cyan cast, soft film grain, "
         "faint horizontal scan lines. Wide landscape composition, main subject in the middle band. "
         "Fictional places only: no real national flags, no real people, no logos, no text, no letters, no numbers.")
SEMI_STYLE = ("Semi-realistic anime illustration in the painting style of the reference image (take only its rendering "
              "style: painterly, detailed, soft light; not its person or its scene), shown as a record kept in a digital "
              "archive of a near-future world crisis (2050s-2060s): muted desaturated colours with a slight cold cyan "
              "cast, faint horizontal scan lines. Wide landscape composition, main subject in the middle band. "
              "Fictional places only: no real national flags, no real people, no logos, no text, no letters, no numbers.")

SCENES = [
    # 1. the production base collapses
    "At dusk, a vast farmland belt cracked by drought, dead wheat stalks in dry split earth in the foreground. In the "
    "middle distance an idle conventional power plant (a low boiler hall with tall thin smokestacks, no cooling "
    "towers): no smoke or steam, every window dark, the red warning lights on the stacks off, its coal yard empty, "
    "the front gate chained shut. The power lines leading away from it and the small town beside it are completely "
    "dark too, no lit window or street lamp anywhere: a blackout.",
    # 2. food and energy become weapons
    "A sealed grain warehouse complex and a row of fuel storage tanks behind high fences, armed guards in grey "
    "uniforms watching the gate, an empty road outside.",
    # 3. trade breaks down
    "A huge container port standing still: stopped container cranes, stacks of containers, empty quays, a few ships "
    "anchored and idle in the haze.",
    # 4. the world splits in two camps
    "Negotiations that have just failed, in a plain international conference room, realistic and restrained: one "
    "delegation in dark suits walking out through the doors with their backs turned, quietly but firmly; one of them "
    "closing a briefcase at the table. The other delegation stays seated, stiff, some looking away, one with a hand "
    "over his eyes. Empty chairs pushed back, a closed folder and an unsigned document left in the middle of the long "
    "table. Natural body language, no shouting, no pointing, no grabbing, seen from a distance. Bare concrete wall "
    "behind with no emblem, no seal, no flags, no signs.",
    # 5. the first battle over the sea route
    "A narrow sea strait: an oil tanker and grey warships, dark smoke rising from one ship on the horizon, rough "
    "water, overcast sky.",
    # 6. a world war
    "A ruined city of broken concrete towers seen from a distance, a formation of military jets crossing a smoky "
    "sky, fires glowing far away.",
    # 7. the truce and the World Union
    "A truce signing ceremony in a plain hall: two long tables meeting at a central desk, delegates seen from behind "
    "and from afar, a new plain light-blue flag with a simple white circle emblem hanging on the wall.",
]


# the semi version draws people from its style reference unless the scene keeps people out or far away
SEMI_SCENES = {
    2: "A huge container port standing still in the rain: stopped container cranes, stacks of containers, empty wet "
       "quays, ships moored and idle at the berths. No people anywhere in the scene.",
    4: "A narrow sea strait seen from far away: an oil tanker and grey warships on rough water, dark smoke rising from "
       "one ship on the horizon, overcast sky. No people in the foreground, no ship's deck or railing in view.",
    6: "A truce signing ceremony in a plain hall, seen from the back of the room: two long tables meeting at a central "
       "desk where two small distant figures sign, rows of delegates seen from behind, a plain light-blue flag with a "
       "solid filled white circle (not a ring) hanging on the wall. Every person small and far away, no close figure.",
}


def run(i):
    key = f"archive_{i}"
    out = os.path.join(OUT, key + ".png")
    if os.path.exists(out):
        return f"{key}: exists"
    os.makedirs(OUT, exist_ok=True)
    cmd = ["uv", "run", SKILL, "--model", MODEL, "--quality", QUALITY, "--size", "1536x1024", "-f", out]
    cmd += ["-i", SEMI_REF, "-p", f"{SEMI_STYLE} Scene: {SEMI_SCENES.get(i, SCENES[i])}"] if SEMI else ["-p", f"{STYLE} Scene: {SCENES[i]}"]
    for attempt in range(6):
        r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8")
        if r.returncode == 0 and os.path.exists(out):
            return f"{key}: ok"
        if "rate" in (r.stderr + r.stdout).lower():
            time.sleep(25 + attempt * 10)
            continue
        return f"{key}: failed {(r.stderr or r.stdout)[-300:]}"
    return f"{key}: failed after retries"


def crop(im):
    # the archive box is about 2:1; keep the middle band
    w, h = im.size
    ch = w // 2
    top = (h - ch) // 2
    return im.crop((0, top, w, top + ch))


def sheet():
    from PIL import Image
    tiles = [crop(Image.open(os.path.join(OUT, f"archive_{i}.png")).convert("RGB")).resize((768, 384))
             for i in range(len(SCENES)) if os.path.exists(os.path.join(OUT, f"archive_{i}.png"))]
    if not tiles:
        return
    rows = (len(tiles) + 1) // 2
    out = Image.new("RGB", (768 * 2 + 12, rows * 384 + (rows - 1) * 12), (10, 14, 22))
    for k, t in enumerate(tiles):
        out.paste(t, ((k % 2) * 780, (k // 2) * 396))
    out.save(os.path.join(OUT, "sheet.png"))
    print("sheet written")


def install():
    from PIL import Image
    os.makedirs(RES, exist_ok=True)
    for i in range(len(SCENES)):
        src = os.path.join(OUT, f"archive_{i}.png")
        if os.path.exists(src):
            name = f"archive_semi_{i}.png" if SEMI else f"archive_{i}.png"
            crop(Image.open(src).convert("RGB")).resize((1280, 640), Image.LANCZOS).save(os.path.join(RES, name))
    print("installed")


def main():
    if len(sys.argv) < 2:
        print(__doc__)
    elif sys.argv[1] == "gen":
        with ThreadPoolExecutor(3) as pool:
            for line in pool.map(run, range(len(SCENES))):
                print(line, flush=True)
    elif sys.argv[1] == "sheet":
        sheet()
    elif sys.argv[1] == "install":
        install()


if __name__ == "__main__":
    main()

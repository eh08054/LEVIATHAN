"""Background picture candidates for the main screen and the title (2026-12-23): Sector Alpha as a photograph.
GPT Image, no style reference. The user asked for very detailed pictures that fit the world (a World Union test city
built on artificial ground two years after the Ten-Year War, half finished, run by the AI LEVIATHAN; outside its edge
the slow human rebuilding), the control-room UI and the systems (districts, tension, construction).

    python Tools/Art/city_bg.py gen [key ...]   # paid; skips files that already exist
    python Tools/Art/city_bg.py sheet           # contact sheet painted/city_bg/sheet.png

Originals in Tools/Art/painted/city_bg/. Costs money (OpenAI API): ask before generating more.
"""
import os
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Tools", "Art", "painted", "city_bg")
SKILL = os.path.expanduser("~/.claude/plugins/cache/wuyoscar-skills/gpt-image/0.3.0/skills/gpt-image/scripts/generate.py")
MODEL = "gpt-image-2.6-flare"
QUALITY = os.environ.get("PAINT_QUALITY", "high")
SIZE = os.environ.get("PAINT_SIZE", "1536x1024")

STYLE = ("Ultra-detailed photorealistic cinematic photograph, like a still from a big-budget science-fiction film or a "
         "high-end architectural visualisation, shot on a full-frame camera. Year 2071, a near-future city that is "
         "believable, not fantasy: real materials (pale concrete, weathered composite panels, dark tinted glass, steel), "
         "wear and dirt where people live, realistic irregular window lighting (some floors lit, many dark, curtains, "
         "different warm and cool tones, never a uniform grid of identical windows), strong contrast between light and "
         "shadow, atmospheric haze and depth. Restrained colour grading: deep blue-teal shadows, warm sodium and white "
         "practical lights, no neon cyberpunk overload. Calm areas of sky or ground where interface panels can sit. "
         "No text, no letters, no numbers, no logos, no flags, no watermark.")

CITY = ("Sector Alpha: a new planned city built from scratch by the World Union on a vast flat artificial platform two "
        "years after a devastating ten-year world war. In its centre stands the AI centre that runs the city, a slender "
        "pale tapering spire with two or three thin glowing rings around its upper half, clearly the tallest structure. "
        "Around it districts of different character: clusters of residential towers with balconies, a commercial core, "
        "low research and medical campuses, a logistics yard with container stacks, an energy district with solar "
        "fields and storage tanks, parks. The city is only partly finished: one side is complete and lived in, the "
        "other side is a construction frontier of tower cranes, half-built frames wrapped in scaffolding and empty "
        "levelled lots marked out by faint lines of light on the bare platform. Small surveillance and delivery drones "
        "with tiny lights move above the streets.")

OUTSIDE = ("Beyond the city's clean edge lies the human world still rebuilding: a sprawling grey town of stacked "
           "shipping containers and prefabricated huts, half-repaired concrete blocks, idle rusting cranes, a ration "
           "queue under floodlights, ruins of the war on the horizon.")

SCENES = {
    # main-screen candidates: the whole city readable from above, districts distinct
    "aerial_dusk": f"{CITY} {OUTSIDE} View: high oblique aerial shot from a helicopter at blue-hour dusk, the whole "
                   "city in frame from one edge to the other, the AI spire in the middle, the finished half glowing with "
                   "scattered lights, the construction half darker with work lights on cranes; the container town a dim "
                   "band along the bottom edge and the war ruins faint on the far horizon under a deep dusk sky.",
    "aerial_night": f"{CITY} {OUTSIDE} View: high oblique aerial shot at night after rain, wet streets reflecting "
                    "light, thin mist between towers, the AI spire's rings softly lit, searchlight beams from the "
                    "construction frontier, the city's lights sparse and realistic (it is half empty, many dark "
                    "windows), the container town beyond the edge lit only by a few floodlights and fires.",
    "aerial_dawn": f"{CITY} View: very high aerial view at foggy dawn, low sun from the side casting long shadows across "
                   "the platform, districts clearly separated by wide avenues, fog pooling in the unbuilt lots, "
                   "construction drones lifting building modules, the AI spire catching the first sunlight.",
    # title candidates: one cinematic moment
    "title_fence": f"{CITY} {OUTSIDE} View: from inside the container town at night, at eye level, looking across a "
                   "tall security fence with a closed gate and a checkpoint booth towards the gleaming new city and its "
                   "AI spire in the distance. In the foreground, small figures in worn coats wait in a quiet line, seen "
                   "from behind, their breath visible in the cold. Melancholic, hopeful and unsettling at once.",
    "title_street": f"{CITY} View: at street level inside the finished part of the city at night, a clean empty "
                    "boulevard after rain, a few residents walking, a surveillance drone hovering at a crossing with a "
                    "small light, public screens on building walls glowing blank, the AI spire rising at the end of the "
                    "avenue. Quiet, orderly, slightly too perfect.",
    "title_room": f"{CITY} View: from inside a dim control room high in the AI centre at night: the back of an empty "
                  "operator chair, a long desk with paper files and a brass desk lamp, a round hologram table glowing "
                  "faint teal, and a wide window showing the half-built city below with its cranes and scattered lights. "
                  "Warm lamp light inside, cold city light outside.",
}

# Title-screen backgrounds (2026-12-23, second round): made to sit under the title UI, not to be looked at alone. The user
# found the first round too busy behind a UI: these keep one clear subject, wide calm areas for the name and the menu,
# few small details and a narrow range of values.
TITLE_STYLE = ("Cinematic matte-painting style photograph made as the background of a video game's title screen: one "
               "clear subject, large calm empty areas of dark sky, fog or shadow where the game's title and menu will be "
               "placed, very few small details, soft atmospheric depth, low contrast in the empty areas, a restrained "
               "palette of deep blue-teal and charcoal with a few warm lights. Photorealistic but quiet and simple, "
               "like the key art of a serious strategy game. Year 2071, after a world war. "
               "No text, no letters, no logos, no flags, no watermark, no UI.")
SPIRE = ("the AI centre that runs the new city: a slender pale tapering spire with two or three thin softly glowing rings "
         "around its upper half")
TITLE_SCENES = {
    "t2_fog_right": f"Night, from far away and slightly above. Dense low fog covers a new city almost completely; only {SPIRE} "
                    "and the tops of a few towers rise out of it, a handful of warm window lights glowing through the fog. "
                    "The spire stands in the right third of the frame. The left half is empty dark sky over a calm sea of "
                    "fog, with nothing in it.",
    "t2_fog_centre": f"Night, from far away at the height of the fog. A sea of fog under a dark starless sky; in the middle "
                     f"distance {SPIRE} rises alone out of the fog, small in the frame, exactly in the centre, its rings the "
                     "brightest thing in the picture. The top third is plain dark sky and the bottom third smooth fog, both "
                     "empty.",
    "t2_fence": f"Night, at eye level from outside a new city. In the left half, the dark silhouette of a tall chain-link "
                "security fence and a closed gate in deep shadow, almost black, no people. Far away on the right, across "
                f"an empty dark plain, the new city glows low on the horizon with {SPIRE} above it. A cold, quiet, wide "
                "dark sky fills the top.",
    "t2_window": f"Night, inside a dark empty control room. A tall window fills the right two thirds of the frame and shows "
                 f"a half-built city far below in soft haze, with {SPIRE} in it, construction cranes standing still, sparse "
                 "lights. The left third is the room's dark wall and the edge of a desk in shadow, almost black, empty, "
                 "with only a faint warm reflection of a lamp.",
    "t2_dusk_plain": f"Blue-hour dusk, a very wide view across a flat artificial platform at ground level. The new city is a "
                     f"low line of towers on the horizon, slightly right of centre, with {SPIRE} rising above it, a few "
                     "lights coming on, tower cranes along one side. Above, a huge calm gradient sky with a few thin "
                     "clouds; below, smooth dark ground with faint lines of light marking unbuilt lots. Most of the frame "
                     "is sky and empty ground.",
}
SCENES.update(TITLE_SCENES)


def run(key):
    out = os.path.join(OUT, key + ".png")
    if os.path.exists(out):
        return f"{key}: exists"
    os.makedirs(OUT, exist_ok=True)
    cmd = ["uv", "run", SKILL, "--model", MODEL, "--quality", QUALITY, "--size", SIZE, "-f", out,
           "-p", f"{TITLE_STYLE if key in TITLE_SCENES else STYLE} Scene: {SCENES[key]}"]
    for attempt in range(6):
        r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8")
        if r.returncode == 0 and os.path.exists(out):
            return f"{key}: ok"
        if "rate" in (r.stderr + r.stdout).lower():
            time.sleep(25 + attempt * 10)
            continue
        return f"{key}: failed {(r.stderr or r.stdout)[-400:]}"
    return f"{key}: failed after retries"


def sheet():
    from PIL import Image
    keys = [k for k in SCENES if os.path.exists(os.path.join(OUT, k + ".png"))]
    if not keys:
        return
    tw, th = 768, 512
    rows = (len(keys) + 1) // 2
    out = Image.new("RGB", (tw * 2 + 12, rows * th + (rows - 1) * 12), (10, 14, 22))
    for i, k in enumerate(keys):
        im = Image.open(os.path.join(OUT, k + ".png")).convert("RGB").resize((tw, th), Image.LANCZOS)
        out.paste(im, ((i % 2) * (tw + 12), (i // 2) * (th + 12)))
    out.save(os.path.join(OUT, "sheet.png"))
    print("sheet written:", ", ".join(keys))


def main():
    if len(sys.argv) < 2:
        print(__doc__)
    elif sys.argv[1] == "gen":
        keys = sys.argv[2:] or list(SCENES)
        with ThreadPoolExecutor(3) as pool:
            for line in pool.map(run, keys):
                print(line, flush=True)
    elif sys.argv[1] == "sheet":
        sheet()


if __name__ == "__main__":
    main()

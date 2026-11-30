"""Style board for the new 3D city (2026-11-30): three looks (A clean future utopia, B neon cyberpunk, C minimal SF),
each as a city panorama and a sheet of two buildings (the AI centre spire and a residential terrace block), so the
user can pick the direction before the city is modelled in Blender and built in Unity.
Paid: GPT Image (6 pictures at medium quality). Ask before generating.

    python Tools/Art/style_board.py gen [keys...]    # skips existing files

Outputs: Tools/Art/painted/style_board/<key>.png, prompt beside it.
"""
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
GEN = "C:/Users/eh080/.claude/plugins/cache/wuyoscar-skills/gpt-image/0.3.0/skills/gpt-image/scripts/generate.py"
OUT = os.path.join(ROOT, "Tools", "Art", "painted", "style_board")

CITY = (
    "Concept art for a city-management game: SECTOR ALPHA, a planned test city of the year 2071 run by a governing AI. "
    "A high oblique aerial view of the whole city as the game camera sees it (about 40 degrees down, from some distance), "
    "the city filling most of the frame. The plan is radial: at the centre the AI centre, a tall data spire wrapped in "
    "rings above a round plaza; around it a ring of commercial towers; then residential districts, a school campus, a "
    "hospital campus, a research campus with domes, a culture district with an arena and a park; at the outer edge "
    "industry and logistics with automated warehouses and a drone port by the water, an energy district with a "
    "doughnut-shaped fusion plant and solar fields, a security district with a sensor tower, and one construction site "
    "with cranes. Wide avenues radiate from the centre, an elevated maglev ring line on slim pillars circles the inner "
    "city, small pods move on the streets, drones in the air. Clean stylised realism like a high-end modern "
    "city-builder, readable districts, not photographic noise. No text, no labels, no interface, no logos. "
)
BUILDINGS = (
    "Concept art sheet for a city-management game set in the year 2071: two buildings shown side by side as finely "
    "detailed architectural models on a plain soft-grey studio ground, three-quarter view from slightly above, the same "
    "scale, nothing else around them. Left: the AI CENTRE, the city's landmark, a tall data spire wrapped in floating "
    "rings over a round podium. Right: a RESIDENTIAL TERRACE BLOCK, a mid-rise housing block stepping back in terraces "
    "with balconies and roof gardens. Clean stylised realism, clear shapes that could be modelled in 3D, every side "
    "designed (not a flat front). No text, no labels, no people. "
)
LOOK = {
    "a": (
        "LOOK A, CLEAN FUTURE UTOPIA: white and pale warm-grey architecture with soft organic curves, generous glass, "
        "sky bridges between towers, vertical gardens and green terraces everywhere, parks and tree-lined avenues, water "
        "features; bright warm late-afternoon sunlight, soft long shadows, thin cyan light lines just starting to glow. "
        "Calm, friendly, optimistic, a little too perfect."
    ),
    "b": (
        "LOOK B, NEON CYBERPUNK: dense dark towers of concrete, metal and black glass, layered elevated walkways, "
        "holographic advertisement panels without readable text, magenta, cyan and amber neon, rain-wet reflective "
        "streets, steam and haze; night. Crowded, restless, glowing."
    ),
    "c": (
        "LOOK C, MINIMAL SCI-FI: monolithic white and light-grey masses with sharp chamfered edges and clean planes, "
        "thin precise cyan light lines along edges and floors, restrained glass, sensor arrays and small cameras on "
        "rooftops, very ordered grid of landscaping, little decoration; cool even daylight under a pale sky. Quiet, "
        "precise, beautiful and slightly cold, the city of an overseer."
    ),
}

PROMPTS = {}
for k, look in LOOK.items():
    PROMPTS[f"{k}_city"] = CITY + look
    PROMPTS[f"{k}_buildings"] = BUILDINGS + look


def gen(keys):
    os.makedirs(OUT, exist_ok=True)
    for key in keys:
        path = os.path.join(OUT, f"{key}.png")
        with open(path[:-4] + ".prompt.txt", "w", encoding="utf-8") as f:
            f.write(PROMPTS[key])
        if os.path.exists(path):
            print(key, "exists")
            continue
        r = subprocess.run(["uv", "run", GEN, "--model", "gpt-image-2.6-flare", "-p", PROMPTS[key],
                            "--size", "1536x1024", "--quality", "medium", "-f", path], capture_output=True, text=True)
        print(key, r.returncode, r.stderr[-400:] if r.returncode else "ok", flush=True)


if __name__ == "__main__":
    if len(sys.argv) >= 2 and sys.argv[1] == "gen":
        gen(sys.argv[2:] or list(PROMPTS))
    else:
        print(__doc__)

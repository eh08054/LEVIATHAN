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

# Round 2 (2026-11-30): the user liked look C's buildings, wanted less green and a more isolated city (not an empty
# surrounding), and buildings that show the game's districts. Three panoramas, each isolated in a different way and
# lit differently: v1 walled disc in daylight, v2 moat and causeway under overcast, v3 raised platform at dusk.
C_ARCH = (
    "ARCHITECTURE (the same for the whole city): minimal sci-fi, monolithic white and light-grey masses with sharp "
    "chamfered edges and clean planes, thin precise cyan light lines along edges, restrained dark glass, sensor arrays "
    "and small cameras on rooftops, little decoration. Very little greenery: the ground is mostly pale paving, plazas "
    "and roads, with only thin rows of small trees along a few avenues and two or three small square garden pockets; "
    "no forests, no big parks, no lawns between buildings. "
)
C_DISTRICTS = (
    "Eleven clearly separate districts, each readable from its buildings: "
    "ADMINISTRATION at the centre: the AI centre, a tall white data spire wrapped in three floating cyan-edged rings "
    "on a round stepped podium, with low chamfered government halls around a paved round plaza; "
    "COMMERCIAL: a tight cluster of faceted white towers with glass arcades and blank glowing sign panels at street "
    "level; "
    "RESIDENTIAL (the largest): rows of stepped terrace housing blocks with balconies and small roof planters around "
    "paved courtyards; "
    "EDUCATION: a school campus of long low white blocks, a sports field and a round library pavilion; "
    "RESEARCH: laboratory slabs, two white geodesic domes and a slim antenna tower; "
    "CULTURE: a low oval arena with a ring roof, a museum of stacked cubes and a paved amphitheatre plaza; "
    "MEDICAL AND LIFE SCIENCE: a hospital with curved ward wings and a rooftop drone pad, and a sealed white biolab; "
    "ENERGY: a doughnut-shaped fusion plant, a row of cylindrical battery tanks and a compact grid of solar panels; "
    "SECURITY: a tall white watch tower crowned with sensors, a fortified low headquarters and drone hangars; "
    "LOGISTICS AND INDUSTRY: automated warehouses with drone pads on their roofs, a container yard and a freight "
    "rail terminal; "
    "one CONSTRUCTION SITE: an empty fenced plot behind white hoardings with robotic cranes and a half-built "
    "concrete frame. "
    "An elevated maglev ring line on slim pillars circles the inner city, small pods on the streets, a few drones. "
)
C_BASE = (
    "Concept art for a city-management game: SECTOR ALPHA, a planned test city of the year 2071 run by a governing "
    "AI, built after a ten-year war on the cleared site of a ruined old city. A high oblique aerial view of the whole "
    "city as the game camera sees it (about 40 degrees down, from some distance); the city takes the middle two "
    "thirds of the frame and its boundary is visible all the way round. "
)
C_TAIL = "Clean stylised realism like a high-end modern city-builder, readable districts. No text, no labels, no interface, no logos."
C_VARIANT = {
    "v1": (
        "ISOLATION: the city is a compact disc enclosed by a continuous high white perimeter wall with cyan light "
        "strips and watch posts, and only two gates with checkpoint lanes. Outside the wall, after a bare strip of "
        "cleared grey ground, lies the slow-rebuilding human town: low grey prefab housing, stacked containers, "
        "half-repaired concrete buildings, stopped rusty cranes, a ration point with a queue, dusty roads; dull "
        "brown-grey colours that contrast with the bright white city. LIGHT: clear cool midday daylight, crisp "
        "shadows. "
    ),
    "v2": (
        "ISOLATION: the city stands on a round artificial island ringed by a wide still moat, its edge a clean white "
        "embankment wall with sensor posts; one long straight causeway with a gate building crosses the water to the "
        "mainland. On the far shore, the grey sprawl of the war-damaged outer town: broken towers, patched roofs, "
        "temporary housing, a refugee tent camp near the causeway end. LIGHT: soft overcast sky, muted cool palette, "
        "light haze over the outer town so the white city stands out. "
    ),
    "v3": (
        "ISOLATION: the city sits on a raised hexagonal platform several storeys above the surrounding land, its "
        "sloped white edges lined with cyan lights, reached only by two ramped roads with gates. Below it, all "
        "around, the dim rebuilding human town spreads out: container homes, scaffolding on half-built blocks, "
        "warm scattered lamp lights, cooking smoke. LIGHT: dusk, the sky deep blue fading to a thin orange line, "
        "the city's cyan edge lines and windows glowing, the outer town dark with only sparse warm lights. "
    ),
}
for k, v in C_VARIANT.items():
    PROMPTS[f"c2_{k}"] = C_BASE + v + C_ARCH + C_DISTRICTS + C_TAIL

# Round 3: v3 chosen as the base; the city wider and grander, residential towers taller and cleaner, the outside
# barely shown.
PROMPTS["c2_v4"] = (
    "Concept art for a city-management game: SECTOR ALPHA, a vast planned test city of the year 2071 run by a "
    "governing AI. A high oblique aerial view (about 40 degrees down) of a huge, grand metropolis on a raised "
    "hexagonal platform several storeys high, its sloped white edges lined with glowing cyan light lines, reached by "
    "two ramped roads with gates. The city is enormous and dense and fills almost the whole frame: hundreds of "
    "buildings, broad straight avenues, a strong skyline that rises toward the centre, the platform's near edge "
    "across the bottom of the frame and its far edge fading into the distance. Beyond the platform almost nothing is "
    "shown: only dark low land and haze below the edge, no detail. "
    "LIGHT: dusk, deep blue sky fading to a thin orange line at the horizon, the city's cyan edge lines and windows "
    "glowing, grand and monumental. "
    + C_ARCH +
    "Eleven clearly separate districts, each readable from its buildings: "
    "ADMINISTRATION at the centre: the AI centre, a very tall white data spire wrapped in three floating cyan-edged "
    "rings on a round stepped podium, government halls around a vast paved round plaza; "
    "COMMERCIAL: a cluster of tall faceted white and glass skyscrapers with glowing blank sign panels; "
    "RESIDENTIAL (the largest, two or three districts' worth): tall slender residential towers of 30 to 50 floors, "
    "clean white facades with a precise regular grid of windows and flush balconies, chamfered corners, thin cyan "
    "crown lights, standing in orderly rows with sky bridges between some of them; "
    "EDUCATION: a school campus of long white blocks, a sports field and a round library pavilion; "
    "RESEARCH: laboratory slabs, two white geodesic domes and a slim antenna tower; "
    "CULTURE: a large oval arena with a glowing ring roof, a museum of stacked cubes and an amphitheatre plaza; "
    "MEDICAL AND LIFE SCIENCE: a hospital with curved ward wings and a rooftop drone pad, and a sealed white biolab; "
    "ENERGY: a large doughnut-shaped fusion plant, cylindrical battery tanks and a grid of solar panels; "
    "SECURITY: a tall white watch tower crowned with sensors, a fortified headquarters and drone hangars; "
    "LOGISTICS AND INDUSTRY: automated warehouses with drone pads on their roofs, a container yard and a freight "
    "rail terminal; "
    "one CONSTRUCTION SITE: an empty fenced plot behind white hoardings with robotic cranes and a half-built frame. "
    "An elevated maglev ring line on slim pillars circles the inner city, streams of small pod lights on the "
    "avenues, a few drones. " + C_TAIL
)

# Round 4 (chosen: c2_v4): building sheets that fix each district's landmark and filler buildings for modelling.
# Each sheet uses c2_v4 as a reference image so the look matches.
SHEET = (
    "Concept art model sheet for a city-management game set in 2071, matching the architecture of the reference "
    "picture (the city of SECTOR ALPHA at dusk). Several buildings shown side by side as finely detailed "
    "architectural models on a plain dark blue-grey studio ground, each in three-quarter view from slightly above, "
    "evenly lit by soft dusk light with their cyan light lines and some windows glowing, nothing else around them, "
    "clear gaps between them. Minimal sci-fi architecture: monolithic white and light-grey masses with sharp "
    "chamfered edges and clean planes, thin precise cyan light lines along edges, restrained dark glass, small sensor "
    "arrays on rooftops, almost no greenery. Clear shapes that could be modelled in 3D from simple parts, every side "
    "designed (not a flat front). No text, no labels, no people, no logos. "
)
SHEETS = {
    "core": (
        "Buildings, left to right: 1. ADMINISTRATION landmark, the AI centre: a very tall white data spire of "
        "several tapering blades, wrapped in three floating cyan-edged rings, on a round stepped podium with a "
        "glass base. 2. a low chamfered GOVERNMENT HALL with a long colonnade. 3. two COMMERCIAL skyscrapers: a "
        "faceted crystal-like glass tower with white fins, and a tall white tower with a glowing blank sign panel "
        "on its face and a glass arcade podium."
    ),
    "homes": (
        "Buildings, left to right, all RESIDENTIAL: 1. a slender 40-floor housing tower, square plan with chamfered "
        "corners, precise regular grid of windows and flush balconies, thin cyan crown light. 2. a 30-floor "
        "variant with an octagonal plan and vertical white fins. 3. a pair of 50-floor towers joined by two glass "
        "sky bridges. 4. a low residential podium block with shops at street level that the towers stand on. All "
        "clean and orderly, the same family of design."
    ),
    "civic": (
        "Buildings, left to right: 1. EDUCATION: a long low white school block with a round glass library pavilion "
        "beside it. 2. RESEARCH: a white geodesic dome on a laboratory slab and a slim antenna tower. 3. CULTURE: a "
        "large oval arena with a glowing cyan ring roof, and a museum of stacked offset white cubes. 4. MEDICAL AND "
        "LIFE SCIENCE: a hospital with curved ward wings and a rooftop drone pad marked by a cyan cross, and a "
        "sealed windowless white biolab."
    ),
    "works": (
        "Buildings, left to right: 1. ENERGY: a large doughnut-shaped fusion reactor ring with a glowing cyan inner "
        "rim, three cylindrical battery tanks and a small tilted solar panel array. 2. SECURITY: a tall white watch "
        "tower crowned with a sensor ring, next to a fortified low headquarters and a drone hangar with an open "
        "door. 3. LOGISTICS AND INDUSTRY: an automated warehouse with drone landing pads on its roof and a stack of "
        "containers. 4. CONSTRUCTION SITE: a fenced plot behind white hoardings with a robotic crane and a "
        "half-built concrete frame."
    ),
}
REFS = {}
for k, v in SHEETS.items():
    PROMPTS[f"sheet_{k}"] = SHEET + v
    REFS[f"sheet_{k}"] = os.path.join(OUT, "c2_v4.png")


def gen(keys):
    os.makedirs(OUT, exist_ok=True)
    for key in keys:
        path = os.path.join(OUT, f"{key}.png")
        with open(path[:-4] + ".prompt.txt", "w", encoding="utf-8") as f:
            f.write(PROMPTS[key])
        if os.path.exists(path):
            print(key, "exists")
            continue
        cmd = ["uv", "run", GEN, "--model", "gpt-image-2.6-flare", "-p", PROMPTS[key],
               "--size", "1536x1024", "--quality", "medium", "-f", path]
        if key in REFS:
            cmd += ["-i", REFS[key]]
        r = subprocess.run(cmd, capture_output=True, text=True)
        print(key, r.returncode, r.stderr[-400:] if r.returncode else "ok", flush=True)


if __name__ == "__main__":
    if len(sys.argv) >= 2 and sys.argv[1] == "gen":
        gen(sys.argv[2:] or [k for k in PROMPTS if len(k) > 2 and k[1] == "_"])
    else:
        print(__doc__)

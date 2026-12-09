"""The ten residents redrawn for the 2071 story (World Union test city 섹터 알파), in the style the user chose on
2026-11-17 (Tools/Art/painted/concept/citizen_c0x.png: glossy semi-realistic anime, navy/violet/cyan light, ordinary
clothes, real ages, a street at blue hour). GPT Image, paid; every step skips files that already exist.

    python Tools/Art/cast3.py full        # full-body standing shots (style: citizen_c03, identity: cast2/cXX_full)
    python Tools/Art/cast3.py portraits   # half-body portraits from each full-body shot (neutral)
    python Tools/Art/cast3.py faces       # happy / sad edits of each portrait
    python Tools/Art/cast3.py sprites     # new pixel walking sheets for residents whose clothes changed
    python Tools/Art/cast3.py install     # into Assets/Resources/Art/Cast (and Art/Sim/Sprites)

Originals stay in Tools/Art/painted/cast3/ (prompts beside them).
"""
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cast2  # noqa: E402  (run, parallel, sprite_prompt, slice_sheet)

ART = cast2.ART
OUT = os.path.join(ART, "painted", "cast3")
CONCEPT = os.path.join(ART, "painted", "concept")
STYLE = os.path.join(CONCEPT, "citizen_c03.png")

# 2071: everyone was invited (or sent) to a new city built on reclaimed ground after the war.
CAST = {
    "c01": ("32-year-old man, green-space and drainage technician, a former combat engineer. Messy brown hair, thin "
            "rectangular glasses, olive utility work jacket with reflective tape over a grey t-shirt, sturdy work "
            "trousers with knee pads, muddy work boots, work gloves tucked in a pocket", "earnest, a little anxious",
            "a coiled drainage inspection cable over one shoulder"),
    "c02": ("27-year-old woman, logistics centre worker who also delivers to restaurants. Wavy wine-red hair tied back, "
            "light freckles, a dark teal warehouse work jacket with reflective stripes and a name badge, a barcode "
            "scanner on her wrist, cargo pants, safety sneakers", "tired, sharp",
            "carrying a stack of two delivery crates"),
    "c03": None,  # 박만수: the 2026-11-17 test already fits (retired war correspondent, writes a newsletter)
    "c04": ("24-year-old woman, vocational trainee, the daughter of two doctors. Short choppy hair dyed blue, small red "
            "ear stud, a plain grey trainee work jacket with a small training-centre patch over a plum hoodie, black "
            "jeans, headphones around the neck", "restless, unsure", "holding a trainee tablet loosely at her side"),
    "c05": ("41-year-old man, owns a small restaurant and heads the merchants' association; ran a free soup kitchen "
            "during the war. Broad and a little heavy, slicked-back black hair, light stubble, warm tired eyes, dark "
            "shirt with rolled sleeves under a navy apron, a red armband", "proud, stubborn but kind",
            "arms crossed, a slight smile"),
    "c06": ("35-year-old woman, hospital nurse, visibly pregnant (about six months). Chestnut hair in a low bun with a "
            "teal ribbon, light blue nurse scrubs with a soft coral knit cardigan over them, a hospital ID badge, comfortable "
            "white nurse shoes", "gentle, quietly worried", "one hand resting on her belly"),
    "c07": ("45-year-old woman, supervisor sent by the World Union to oversee the AI trial. Neat black bob, thin "
            "black-framed glasses, a charcoal trouser suit, a pale blue World Union ID lanyard (no readable text), a "
            "tablet", "composed, tired, precise", "holding a tablet against her chest"),
    "c08": ("38-year-old man, city police officer and war veteran. Broad build, short black hair, a dark navy police "
            "uniform with a peaked cap and plain shoulder patches (no readable text), a radio on the shoulder, a duty "
            "belt", "steady, kind, conflicted", "thumbs in his duty belt"),
    "c09": ("29-year-old woman, elementary school teacher. Brown ponytail with a mustard scrunchie, teal cardigan over a "
            "cream blouse, beige slacks, a school ID lanyard", "bright, caring", "holding a stack of picture books"),
    "c10": ("22-year-old man, construction worker who plays guitar at night. Lanky, messy hair dyed blond, a white hard "
            "hat under one arm, a hi-vis orange vest over a red hoodie, dusty work trousers, scuffed work boots, an "
            "acoustic guitar in a soft case on his back", "dreamy, eager", "one hand on the guitar strap"),
}

# residents whose clothes changed from the 2041 sprites
NEW_SPRITES = ["c02", "c04", "c06", "c07", "c10"]


def full_prompt(cid):
    look, mood, pose = CAST[cid]
    return ("The first image sets only the art style: semi-realistic anime illustration, polished rendering, soft "
            "cinematic lighting, cool navy and violet palette with a gentle cyan rim light. Do not copy its person. "
            "The second image is this character's identity: keep the same face, hair colour and build, but dress them "
            "as described here. Draw ONE ordinary resident of a newly built city in 2071, a few years after a war: "
            f"{look}. Expression: {mood}. Pose: {pose}. Full-body standing shot from head to shoes, centered, whole "
            "body visible with a little space above the head and below the feet. Plain, everyday, slightly worn "
            "clothes exactly as described; no glowing lines on the clothes, no sci-fi suit, no luxury fashion, "
            "realistic body proportions and age, not idealized. Background: a street of a new city at blue hour, "
            "clean mid-rise blocks, a crane and an unfinished building in the distance, small shops with soft screen "
            "lights, wet pavement, softly blurred, not glamorous. No text, no letters, no logos, no watermark, no panels.")


def portrait_prompt(cid):
    mood = CAST[cid][1] if CAST[cid] else "skeptical, warm underneath"
    return ("Draw the same person as in the reference image, in exactly the same art style, lighting, colours, clothes "
            "and background: same face, hair, age and build. Half-body portrait from the waist up, tall vertical "
            "framing, the head in the upper third, three-quarter view, looking just past the viewer, mouth closed. "
            f"Expression: {mood}. Do not beautify, do not make them younger or slimmer. No text, no logos.")


def full_path(cid):
    return os.path.join(OUT, f"{cid}_full.png")


def save_prompt(path, prompt):
    with open(os.path.splitext(path)[0] + ".prompt.txt", "w", encoding="utf-8") as f:
        f.write(prompt + "\n")


def full():
    os.makedirs(OUT, exist_ok=True)
    jobs = []
    for cid, spec in CAST.items():
        out = full_path(cid)
        if spec is None:
            if not os.path.exists(out):
                shutil.copy(os.path.join(CONCEPT, f"citizen_{cid}.png"), out)
            continue
        prompt = full_prompt(cid)
        save_prompt(out, prompt)
        jobs.append(dict(out=out, prompt=prompt, refs=[STYLE, cast2.crop_path(cid)], size="1024x1536"))
    cast2.parallel(jobs)


def portraits():
    jobs = []
    for cid in CAST:
        out = os.path.join(OUT, f"{cid}_portrait.png")
        prompt = portrait_prompt(cid)
        save_prompt(out, prompt)
        jobs.append(dict(out=out, prompt=prompt, refs=[full_path(cid)], size="1024x1536"))
    cast2.parallel(jobs)


def faces():
    cast2.parallel([dict(out=os.path.join(OUT, f"{c}_{k}.png"), prompt=cast2.face_prompt(k),
                         refs=[os.path.join(OUT, f"{c}_portrait.png")], size="1024x1536")
                    for c in CAST for k in cast2.FACES])


def sprites():
    style = os.path.join(cast2.SIM_DIR, "c01_sheet_test.png")
    cast2.parallel([dict(out=os.path.join(cast2.SIM_DIR, f"{c}_sheet_v3.png"), prompt=cast2.sprite_prompt(CAST[c][0], True),
                         refs=[style, full_path(c)], size="1536x1024", background="transparent") for c in NEW_SPRITES])


def install():
    from PIL import Image
    cast_out = os.path.join(cast2.RES, "Cast")
    for c in CAST:
        for key in ("portrait", "happy", "sad"):
            src = os.path.join(OUT, f"{c}_{key}.png")
            if not os.path.exists(src):
                continue
            img = Image.open(src).convert("RGB")
            w, h = img.size
            face = "neutral" if key == "portrait" else key
            img.resize((512, 768), Image.LANCZOS).save(os.path.join(cast_out, f"{c}_{face}_tall.png"))
            img.crop((0, int(h * 0.02), w, int(h * 0.02) + w)).resize((384, 384), Image.LANCZOS).save(
                os.path.join(cast_out, f"{c}_{face}.png"))
        if os.path.exists(full_path(c)):
            img = Image.open(full_path(c)).convert("RGB")
            img.thumbnail((384, 1024), Image.LANCZOS)
            img.save(os.path.join(cast_out, f"{c}_full.png"))
    sprite_out = os.path.join(cast2.RES, "Sim", "Sprites")
    for c in NEW_SPRITES:
        src = os.path.join(cast2.SIM_DIR, f"{c}_sheet_v3.png")
        if os.path.exists(src):
            cast2.slice_sheet(Image.open(src).convert("RGBA"), c, sprite_out)
    print("installed")


def main():
    steps = {"full": full, "portraits": portraits, "faces": faces, "sprites": sprites, "install": install}
    if len(sys.argv) < 2 or any(a not in steps for a in sys.argv[1:]):
        print(__doc__)
        return
    for step in sys.argv[1:]:
        steps[step]()


if __name__ == "__main__":
    main()

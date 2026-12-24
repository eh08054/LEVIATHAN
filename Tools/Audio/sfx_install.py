"""Sound effects (2026-12-23, the user's call: the synthesized sine tones sounded unnatural, so recorded sounds instead).
Picked from free packs by Kenney (www.kenney.nl), mirrored on OpenGameArt; four are CC0, UI_SFX_Set says "use in
personal and commercial projects, credit not mandatory". The control room's materials lead the choice: paper and
books for documents, real switches for keys, a soft thud for the stamp; the few electronic sounds belong to LEVIATHAN.

    python Tools/Audio/sfx_install.py            # downloads the packs once into Tools/Audio/_cache (not committed)
                                                 # and writes Assets/Resources/Audio/Sfx/<cue>.wav

Each sound is trimmed of silence, faded at the end and brought to a loudness by how often it plays (frequent cues
quiet, rare ones fuller). Sfx.cs loads them by the Cue's name. Change a pick in PICKS and rerun.
    python Tools/Audio/sfx_install.py audition   # candidates per cue to compare by ear (_cache/audition)
Needs: uv run --with soundfile --with numpy python Tools/Audio/sfx_install.py
"""
import os
import urllib.request
import zipfile

import numpy as np
import soundfile as sf

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CACHE = os.path.join(ROOT, "Tools", "Audio", "_cache")
OUT = os.path.join(ROOT, "Assets", "Resources", "Audio", "Sfx")

PACKS = {
    "interface": "https://opengameart.org/sites/default/files/kenney_interfaceSounds.zip",
    "ui": "https://opengameart.org/sites/default/files/UI_SFX_Set.zip",
    "casino": "https://opengameart.org/sites/default/files/kenney_casino-audio.zip",
    "rpg": "https://opengameart.org/sites/default/files/RPGsounds_Kenney.zip",
    "scifi": "https://opengameart.org/sites/default/files/sci-fi_sounds.zip",
}

# cue -> (pack, file name, loudness in dB RMS, why[, low-pass Hz])
# 2026-12-24: most picks moved to the user's packs (p400, p96), first try, to be corrected by ear
PICKS = {
    "Click":    ("p400", "controller_button_press_2.wav", -32, "a plastic button pressed, for every press (60 places): the user's pick by ear (2026-12-24)", 5000),
    "Select":   ("p400", "select_2.wav", -33, "the same soft tick as Click: tabs, picking a card or a row; select_4 was too sharp"),
    "Assign":   ("p96", "socket_switch_on.wav", -30, "a real wall switch: putting a policy in force, starting research", 5000),
    "Deny":     ("p96", "hit_muffled_2.wav", -30, "a dull muffled knock: not allowed, no money"),
    "Alert":    ("p96", "drop_muffled.wav", -26, "a file dropped on the desk: an event arrives"),
    "Choose":   ("p400", "cork_stabbed.wav", -30, "a pin pushed into the cork board: an answer chosen"),
    "Type":     ("interface", "tick_004.ogg", -34, "a teleprinter tick: the opening's boot log and subtitles; played a fifth lower and rounded off, the brighter one tired the ear (2026-12-24)", 2500, 0.75),
    "EndCycle": ("p400", "map_close.wav", -32, "a sheet folded away"),
    "Reveal":   ("p400", "page_turn.wav", -30, "a page turned: news, a banner, a document opens"),
    "Success":  ("p400", "vibraphone_chime_positive.wav", -27, "a soft rising chime: a good year"),
    "Fail":     ("p400", "vibraphone_negative_quick.wav", -27, "a soft falling chime: a bad result"),
    "Glitch":   ("interface", "glitch_001.ogg", -30, "a short signal break: the archive's pictures in the opening"),
    "Concept":  ("p400", "synth_process_complete.wav", -30, "LEVIATHAN's process-complete tone: it takes a new duty"),
    "Settle":   ("p96", "impact_heavy_dull_2.wav", -24, "the stamp coming down: the monthly settlement"),
    "Tab":      ("p96", "socket_switch_on.wav", -33, "the same wall switch as Assign, a little quieter: moving between pages and tabs (the user's call, 2026-12-24)", 5000),
}

# the control room's air handling, looped under everything (Sfx plays the first clip in Resources/Audio/Ambience)
AMBIENCE = ("p96", "aeroplane_drone.wav", -48, "room_hum")  # -40 was too loud (2026-12-24)


# packs the user bought or downloaded (2026-12-24), kept in Tools/Audio/packs (not committed): read in place, never downloaded
# licence: the user confirmed commercial use is allowed (2026-12-24); the seller is not recorded here
LOCAL = {
    "p400": os.path.join(ROOT, "Tools", "Audio", "packs", "400 Sounds Pack"),
    "p96": os.path.join(ROOT, "Tools", "Audio", "packs", "96 Extra SFX"),
}


def pack_dir(name):
    if name in LOCAL:
        return LOCAL[name]
    d = os.path.join(CACHE, name)
    if not os.path.isdir(d):
        os.makedirs(CACHE, exist_ok=True)
        z = os.path.join(CACHE, name + ".zip")
        if not os.path.exists(z):
            req = urllib.request.Request(PACKS[name], headers={"User-Agent": "Mozilla/5.0"})
            with urllib.request.urlopen(req) as r, open(z, "wb") as f:
                f.write(r.read())
        with zipfile.ZipFile(z) as zf:
            zf.extractall(d)
    return d


def find(d, file):
    for base, _, files in os.walk(d):
        if file in files:
            return os.path.join(base, file)
    raise FileNotFoundError(file)


def lowpass(x, sr, hz):
    """a gentle one-pole low-pass run twice: takes the hard edge off bright clicks"""
    a = np.exp(-2 * np.pi * hz / sr)
    for _ in range(2):
        y = np.empty_like(x)
        acc = 0.0
        for i, v in enumerate(x):
            acc = (1 - a) * v + a * acc
            y[i] = acc
        x = y
    return x


def prepare(path, db, lp=None, pitch=None):
    x, sr = sf.read(path, always_2d=True)
    x = x.mean(1)
    if pitch:
        # played slower: lower and a little longer (resampled, so the file keeps its rate)
        x = np.interp(np.arange(0, len(x) - 1, pitch), np.arange(len(x)), x)
    if lp:
        x = lowpass(x, sr, lp)
    # trim silence at both ends (-50 dB under the peak), keep 5 ms before the onset
    env = np.abs(x)
    on = np.where(env > env.max() * 10 ** (-50 / 20))[0]
    a, b = max(0, on[0] - int(sr * 0.005)), on[-1] + 1
    x = x[a:b]
    # 30 ms fade at the end so nothing clicks
    n = min(len(x), int(sr * 0.03))
    x[-n:] *= np.linspace(1, 0, n)
    # loudness: RMS over the louder half of the sound, so short clicks and long rustles compare fairly
    frame = max(1, int(sr * 0.01))
    rms = np.sqrt(np.convolve(x ** 2, np.ones(frame) / frame, "same"))
    loud = np.sqrt(np.mean(np.sort(rms)[len(rms) // 2:] ** 2)) + 1e-9
    x *= 10 ** (db / 20) / loud
    peak = np.abs(x).max()
    if peak > 0.89:
        x *= 0.89 / peak
    return x.astype(np.float32), sr


# candidates from the user's packs, per cue (2026-12-24): `audition` writes <Cue>_0_now.wav (the current pick) and
# <Cue>_<n>_<name>.wav beside it, all at the cue's loudness, so each cue can be compared by ear
CUE_CANDIDATES = {
    "Click":    [("p400", "select_2.wav", None), ("p400", "pop_1.wav", None), ("p400", "controller_button_press_2.wav", 5000),
                 ("p400", "book_close.wav", 5000), ("p400", "cancel.wav", None)],
    "Select":   [("p96", "socket_switch_off.wav", 5000), ("p96", "light_switch_on.wav", 5000), ("ui", "switch10.wav", 5000),
                 ("ui", "switch24.wav", 5000), ("ui", "switch28.wav", 5000), ("interface", "switch_004.ogg", 5000),
                 ("interface", "switch_002.ogg", None), ("interface", "select_002.ogg", None), ("p96", "wood.wav", 5000),
                 ("p400", "controller_button_press_2.wav", 5000)],
    "Assign":   [("p400", "toggle_on.wav", None), ("p96", "socket_switch_on.wav", 5000), ("p400", "lock_quick.wav", None)],
    "Deny":     [("p96", "hit_muffled_2.wav", None), ("p400", "sci_fi_disallow.wav", None), ("p400", "cancel.wav", None)],
    "Alert":    [("p96", "drop_muffled.wav", None), ("p400", "book_close.wav", None), ("p400", "cardboard_hit.wav", None)],
    "Choose":   [("p400", "card_draw_1.wav", None), ("p400", "cork_stabbed.wav", None), ("p96", "plastic_lid_close.wav", None)],
    "Reveal":   [("p400", "page_turn.wav", None), ("p96", "page_turn.wav", 6000), ("p400", "map_open.wav", None)],
    "EndCycle": [("p400", "map_close.wav", None), ("p400", "paper_sort.wav", 6000)],
    "Success":  [("p400", "synth_confirmation.wav", None), ("p400", "vibraphone_chime_positive.wav", None),
                 ("p400", "grand_piano_chime_positive.wav", None), ("p400", "sci_fi_confirm.wav", None)],
    "Fail":     [("p400", "synth_error.wav", None), ("p400", "vibraphone_negative_quick.wav", None), ("p400", "sci_fi_error.wav", None)],
    "Concept":  [("p400", "sci_fi_select_big.wav", None), ("p400", "synth_process_complete.wav", None)],
    "Settle":   [("p96", "impact_heavy_dull_2.wav", None), ("p96", "door_clunk.wav", None), ("p96", "impact_heavy_dull.wav", None)],
}


def audition():
    d = os.path.join(CACHE, "audition")
    os.makedirs(d, exist_ok=True)
    for cue, cands in CUE_CANDIDATES.items():
        pack, file, db = PICKS[cue][:3]
        lp = PICKS[cue][4] if len(PICKS[cue]) > 4 else None
        x, sr = prepare(find(pack_dir(pack), file), db, lp)
        sf.write(os.path.join(d, f"{cue}_0_now.wav"), x, sr, subtype="PCM_16")
        for i, (pack, file, lp) in enumerate(cands, 1):
            x, sr = prepare(find(pack_dir(pack), file), db, lp)
            sf.write(os.path.join(d, f"{cue}_{i}_{os.path.splitext(file)[0]}.wav"), x, sr, subtype="PCM_16")
            print(f"{cue:9s} {i} {file:32s} {len(x) / sr:.2f}s")


def ambience():
    """a seamless loop: the clip's tail crossfaded over its head (1.5 s), low-passed so it is a hum, not a plane"""
    pack, file, db, name = AMBIENCE
    x, sr = sf.read(find(pack_dir(pack), file), always_2d=True)
    x = lowpass(x.mean(1), sr, 900)
    n = int(sr * 1.5)
    head, tail = x[:n], x[-n:]
    w = np.linspace(0, 1, n)
    x = np.concatenate([tail * (1 - w) + head * w, x[n:-n]])
    x *= 10 ** (db / 20) / (np.sqrt(np.mean(x ** 2)) + 1e-9)
    d = os.path.join(os.path.dirname(OUT), "Ambience")
    os.makedirs(d, exist_ok=True)
    sf.write(os.path.join(d, name + ".wav"), x.astype(np.float32), sr, subtype="PCM_16")
    print(f"Ambience  {pack}/{file}  {len(x) / sr:.2f}s")


def main():
    os.makedirs(OUT, exist_ok=True)
    for cue, pick in PICKS.items():
        pack, file, db = pick[:3]
        lp = pick[4] if len(pick) > 4 else None
        pitch = pick[5] if len(pick) > 5 else None
        x, sr = prepare(find(pack_dir(pack), file), db, lp, pitch)
        sf.write(os.path.join(OUT, cue + ".wav"), x, sr, subtype="PCM_16")
        print(f"{cue:9s} {pack}/{file}  {len(x) / sr:.2f}s")
    ambience()


if __name__ == "__main__":
    import sys
    audition() if sys.argv[1:] == ["audition"] else main()

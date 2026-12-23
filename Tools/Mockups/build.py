"""The mock-up catalogue: every mock-up of the game's screens lives in Tools/Mockups/ (and only here).

    python Tools/Mockups/build.py index    # writes Tools/Mockups/index.html (the catalogue, live previews)
    python Tools/Mockups/build.py shots    # screenshots every entry with headless Edge into _build/shots/ (skips existing; --force redoes)
    python Tools/Mockups/build.py pdf      # _build/mockups.pdf from the screenshots (a cover, one divider per category)
    python Tools/Mockups/build.py all      # all three
    python Tools/Mockups/build.py current  # _build/mockups_current.pdf: only the mock-ups the game uses now (see in_game)

Folders are categories (01_system ... 08_report); file names start with the design generation:
hud2_ (main HUD v2 and pages v2, 2026-11-27 ~ 12-18), lux_ (the richer research/observation trials, 2026-12-19),
room_ (the control room, 2026-12-21 ~, the current direction). Shared CSS/JS and pictures sit in _shared/.
Add a new mock-up to CATALOGUE below so the index and the PDF pick it up. _build/ is not committed.
"""
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
BUILD = os.path.join(HERE, "_build")
SHOTS = os.path.join(BUILD, "shots")
EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
FONT = os.path.join(ROOT, "Assets", "Fonts", "Pretendard", "Pretendard-Regular.ttf")
FONT_B = os.path.join(ROOT, "Assets", "Fonts", "Pretendard", "Pretendard-Bold.ttf")

CATEGORIES = [
    ("01_system", "디자인 원칙", "색의 역할과 시안 모음 안내"),
    ("02_main", "메인 화면", "도시를 보는 첫 화면, 지도, 알림"),
    ("03_title", "시작 화면과 안내", "타이틀, 오프닝, 브리핑, 튜토리얼, 도움말"),
    ("04_research", "연구", "연구 화면과 시설·연구 통합안"),
    ("05_observe", "관찰", "감시 화면, 관찰 파일, 동선 지도"),
    ("06_pages", "운영 페이지", "정책, 시민, 시설, 설계도, 기록"),
    ("07_events", "사건과 지시", "긴급 사건, 주민 장면, 세계연합 지시, 목표, 위기 예보"),
    ("08_report", "결산과 결말", "월간 결산, 시민 반응, 연말 판정, 결말"),
]
GENERATIONS = {"hud2": "HUD v2 시기", "lux": "고급화 시안", "room": "관제실 (현재 방향)"}

# (file inside its category, [(query or hash, label), ...]); an empty list means one shot with no query
CATALOGUE = {
    "01_system": [
        ("room_colors.html", []),
        ("room_overview.html", []),
        ("lux_overview.html", []),
    ],
    "02_main": [
        ("hud2_main.html", [("?v=a", "A안"), ("?v=b", "B안 (채택)")]),
        ("room_main.html", []),
        ("room_map.html", []),
        ("room_alerts.html", [("?s=1", "배너와 짧은 안내"), ("?s=2", "결산 도장")]),
    ],
    "03_title": [
        ("hud2_title.html", [("#" + v, v) for v in ["title", "s0", "s1", "s2", "s3", "s4", "s5", "boot", "call"]]),
        ("hud2_opening.html", [(f"?t={t}", f"{t}초") for t in [3, 14, 28, 42, 52, 66]]),
        ("room_title.html", []),
        ("room_title_simple.html", [("?v=a", "A 지상에서 본 야경"), ("?v=b", "B 감시 카메라"), ("?v=c", "C 위에서 본 도시")]),
        ("room_title_bg.html", [(f"?v={k}", l) for k, l in [("t2_fog_right", "안개 위의 탑"), ("t2_fog_centre", "안개 바다 한가운데"),
                                                             ("t2_fence", "철책 너머"), ("t2_window", "관제실 창문"), ("t2_dusk_plain", "해 질 녘 평원")]]),
        ("room_title_holo.html", [("?v=t2_window", "관제실 창문 + 홀로그램 렌즈")]),
        ("room_opening.html", [(f"?s={i}", f"장면 {i}") for i in range(1, 9)]),
        ("room_briefing.html", []),
        ("room_tutorial.html", [(f"?s={i}", f"단계 {i}") for i in range(1, 5)]),
        ("room_help.html", []),
    ],
    "04_research": [
        *[(f"hud2_research_v{v}.html", []) for v in range(4, 11)],
        *[(f"hud2_fac_research_v{v}.html", []) for v in range(1, 4)],
        *[(f"lux_research_{k}.html", []) for k in ["A_holo", "B_dossier", "C_command", "D_complete", "E_radial"]],
        ("room_research.html", []),
    ],
    "05_observe": [
        ("hud2_watch_v2.html", []),
        *[(f"lux_watch_{k}.html", []) for k in ["A_hud", "B_file", "C_wall", "D_scan", "E_twin"]],
        ("room_watch_wall.html", []),
        ("room_watch_file.html", []),
        ("room_watch_map.html", []),
    ],
    "06_pages": [
        ("hud2_pages.html", [("?p=policy", "정책"), ("?p=citizens", "시민"), ("?p=research", "연구")]),
        ("room_policy.html", []),
        ("room_citizens.html", []),
        ("room_facility.html", []),
        ("room_blueprints.html", []),
        ("room_log.html", []),
    ],
    "07_events": [
        ("room_event.html", []),
        ("room_scene.html", []),
        ("room_directive.html", []),
        ("room_goals.html", [("?s=1", "해의 시작"), ("?s=2", "목표 지시서")]),
        ("room_crisis.html", []),
    ],
    "08_report": [
        ("room_report.html", []),
        ("room_report_people.html", []),
        ("room_year_judgment.html", []),
        ("room_ending.html", [("?s=1", "청문회"), ("?s=2", "권한 회수"), ("?s=3", "결말 신문")]),
    ],
}


# room_ mock-ups that are proposals, not in the game: left out of the 'current' PDF
NOT_IN_GAME = {"room_overview.html", "room_title_simple.html", "room_title.html"}


def in_game(name):
    return name.startswith("room_") and name not in NOT_IN_GAME


def title_of(path):
    with open(path, encoding="utf-8") as f:
        m = re.search(r"<title>(.*?)</title>", f.read(), re.S)
    return m.group(1).strip() if m else os.path.basename(path)


def entries(current=False):
    """(category, file, query, label, shot name) for every shot, in catalogue order."""
    for cat, _, _ in CATEGORIES:
        for name, variants in CATALOGUE[cat]:
            if current and not in_game(name):
                continue
            path = os.path.join(HERE, cat, name)
            assert os.path.exists(path), path
            for q, label in variants or [("", "")]:
                key = re.sub(r"[^\w]+", "_", q).strip("_")
                yield cat, name, q, label, f"{cat}__{name[:-5]}{'__' + key if key else ''}.png"


def check_complete():
    listed = {(c, n) for c in CATALOGUE for n, _ in CATALOGUE[c]}
    for cat, _, _ in CATEGORIES:
        for f in os.listdir(os.path.join(HERE, cat)):
            if f.endswith(".html") and (cat, f) not in listed:
                print(f"not in CATALOGUE: {cat}/{f}")


def shots(force=False):
    os.makedirs(SHOTS, exist_ok=True)
    for cat, name, q, label, shot in entries():
        out = os.path.join(SHOTS, shot)
        if os.path.exists(out) and not force:
            continue
        url = "file:///" + os.path.join(HERE, cat, name).replace("\\", "/") + q
        subprocess.run([EDGE, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files",
                        "--window-size=1920,1080", "--virtual-time-budget=3000", f"--screenshot={out}", url],
                       capture_output=True)
        print(("ok   " if os.path.exists(out) else "FAIL ") + shot, flush=True)


def pdf(current=False):
    from PIL import Image, ImageDraw, ImageFont
    W, H, BAR = 1920, 1080, 110
    f_big, f_mid, f_small = ImageFont.truetype(FONT_B, 64), ImageFont.truetype(FONT_B, 34), ImageFont.truetype(FONT, 24)
    bg, line, t1, t2 = (10, 15, 24), (42, 66, 98), (220, 232, 245), (150, 170, 192)
    pages = []

    def page():
        im = Image.new("RGB", (W, H + BAR), bg)
        return im, ImageDraw.Draw(im)

    all_entries = list(entries(current))
    im, d = page()
    d.text((120, 300), "LEVIATHAN 시안 모음" + (" · 지금 게임에 들어간 시안" if current else ""), font=f_big, fill=t1)
    d.text((120, 400), f"Tools/Mockups · 시안 {len({(c, n) for c, n, *_ in all_entries})}개 · 화면 {len(all_entries)}장", font=f_mid, fill=t2)
    y = 500
    for cat, ko, desc in CATEGORIES:
        n = sum(1 for c, *_ in all_entries if c == cat)
        if n == 0:
            continue
        d.text((120, y), f"{cat[:2]}  {ko}", font=f_mid, fill=t1)
        d.text((520, y + 6), f"{desc} · {n}장", font=f_small, fill=t2)
        y += 56
    d.text((120, y + 30), "관제실(room_) 시안 가운데 Unity에 적용한 것만 모았습니다. 제안 단계인 시작 화면 단순안은 뺐습니다." if current else
           "파일 이름의 앞부분은 디자인 세대입니다: " + ", ".join(f"{k}_ = {v}" for k, v in GENERATIONS.items()), font=f_small, fill=t2)
    pages.append(im)

    for cat, ko, desc in CATEGORIES:
        if not any(c == cat for c, *_ in all_entries):
            continue
        im, d = page()
        d.text((120, 380), f"{cat[:2]}  {ko}", font=f_big, fill=t1)
        d.text((120, 480), desc, font=f_mid, fill=t2)
        y = 580
        for name, variants in CATALOGUE[cat]:
            if current and not in_game(name):
                continue
            d.text((120, y), f"{name}  ·  {title_of(os.path.join(HERE, cat, name))}", font=f_small, fill=t2)
            y += 36
        pages.append(im)
        for c, name, q, label, shot in all_entries:
            if c != cat:
                continue
            src = os.path.join(SHOTS, shot)
            im, d = page()
            d.line((0, BAR - 1, W, BAR - 1), fill=line, width=2)
            gen = GENERATIONS.get(name.split("_")[0], "")
            d.text((40, 18), title_of(os.path.join(HERE, cat, name)) + (f"  ·  {label}" if label else ""), font=f_mid, fill=t1)
            d.text((40, 66), f"{ko}  ·  {gen}  ·  Tools/Mockups/{cat}/{name}{q}", font=f_small, fill=t2)
            if os.path.exists(src):
                im.paste(Image.open(src).convert("RGB").resize((W, H)), (0, BAR))
            else:
                d.text((40, BAR + 40), "스크린숏 없음", font=f_mid, fill=(200, 90, 80))
            pages.append(im)

    out = os.path.join(BUILD, "mockups_current.pdf" if current else "mockups.pdf")
    small = [p.resize((1600, int(1600 * p.height / p.width)), Image.LANCZOS) for p in pages]
    small[0].save(out, save_all=True, append_images=small[1:], resolution=120, quality=88)
    print(f"pdf written: {out} ({len(pages)} pages)")


def index():
    rows = []
    for cat, ko, desc in CATEGORIES:
        rows.append(f'<h2>{cat[:2]} {ko}<small>{desc}</small></h2><div class="grid">')
        for name, variants in CATALOGUE[cat]:
            t = title_of(os.path.join(HERE, cat, name))
            gen = GENERATIONS.get(name.split("_")[0], "")
            links = " ".join(f'<a href="{cat}/{name}{q}">{label}</a>' for q, label in variants)
            rows.append(f'<div class="item"><a class="frame" href="{cat}/{name}"><iframe loading="lazy" src="{cat}/{name}{variants[0][0] if variants else ""}"></iframe></a>'
                        f'<div class="cap">{t}<small>{gen} · {cat}/{name}</small>{f"<div class=v>{links}</div>" if links else ""}</div></div>')
        rows.append("</div>")
    html = f"""<!DOCTYPE html>
<html lang="ko">
<head>
<meta charset="utf-8">
<title>LEVIATHAN 시안 모음</title>
<!-- generated by build.py index: edit CATALOGUE there, not this file -->
<style>
  @font-face {{ font-family: Pretendard; src: url("../../Assets/Fonts/Pretendard/Pretendard-Regular.ttf"); }}
  body {{ margin: 0; padding: 32px 40px; background: #0A0F18; color: #DCE8F5; font-family: Pretendard, "Malgun Gothic", sans-serif; }}
  h1 {{ font-size: 30px; margin: 0 0 8px; }} p {{ color: #9FB2C8; margin: 0 0 8px; }}
  h2 {{ font-size: 24px; margin: 44px 0 16px; border-bottom: 1px solid #2A4262; padding-bottom: 8px; }}
  h2 small {{ font-size: 16px; font-weight: 400; color: #9FB2C8; margin-left: 14px; }}
  .grid {{ display: grid; grid-template-columns: repeat(3, 1fr); gap: 22px; }}
  .frame {{ display: block; position: relative; width: 100%; aspect-ratio: 16 / 9; overflow: hidden; border: 1px solid #2A4262; border-radius: 6px; }}
  .frame iframe {{ position: absolute; left: 0; top: 0; width: 1920px; height: 1080px; border: 0; transform-origin: 0 0; pointer-events: none; }}
  .cap {{ margin-top: 8px; font-size: 16px; font-weight: 700; }} .cap small {{ display: block; font-weight: 400; font-size: 14px; color: #9FB2C8; margin-top: 2px; }}
  .v a {{ display: inline-block; margin: 6px 6px 0 0; padding: 2px 8px; font-size: 14px; font-weight: 400; color: #CFE0F0; border: 1px solid #2A4262; border-radius: 4px; text-decoration: none; }}
</style>
</head>
<body>
<h1>LEVIATHAN 시안 모음</h1>
<p>게임 화면의 시안은 모두 이 폴더(Tools/Mockups)에만 둡니다. 폴더는 화면 종류이고, 파일 이름의 앞부분은 디자인 세대입니다: {", ".join(f"{k}_ = {v}" for k, v in GENERATIONS.items())}.</p>
<p>미리보기를 누르면 실제 크기(1920×1080)로 열립니다. 장면이 여러 개인 시안은 아래 단추로 장면을 고릅니다. PDF는 <code>python Tools/Mockups/build.py all</code>로 만듭니다.</p>
{"".join(rows)}
<script>
  const fit = () => document.querySelectorAll(".frame").forEach(f => f.querySelector("iframe").style.transform = `scale(${{f.clientWidth / 1920}})`);
  addEventListener("resize", fit); fit();
</script>
</body>
</html>
"""
    with open(os.path.join(HERE, "index.html"), "w", encoding="utf-8", newline="\n") as f:
        f.write(html)
    print("index written")


def main():
    cmd = sys.argv[1] if len(sys.argv) > 1 else ""
    check_complete()
    if cmd in ("index", "all"):
        index()
    if cmd in ("shots", "all"):
        shots("--force" in sys.argv)
    if cmd in ("pdf", "all"):
        pdf()
    if cmd == "current":
        shots()
        pdf(current=True)
    if not cmd:
        print(__doc__)


if __name__ == "__main__":
    main()

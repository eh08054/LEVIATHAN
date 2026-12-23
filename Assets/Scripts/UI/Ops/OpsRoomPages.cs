using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The control room's research and observation pages (trial, 2026-12-22), built after the mock-ups the user chose
    // (Tools/Mockups/04_research/room_research.html, watch_wall.html, watch_file.html, watch_map.html; docs/Dialog.md):
    //  - research: the supervisors' cork board (the chosen research pinned in the middle, what it needs on the left, what it
    //    opens on the right, red thread between them, a gold dashed line to its 택일 partner), the transfer form on its
    //    clipboard (업무 이관 신청서 with the start button), the printer receipt of the research running now and the ledger;
    //  - observation: 감시 모드 (a bank of monitors, the chosen district live in the big one, anomaly slips from the printer),
    //    관찰 파일 (a full-desk window: the slips, a manila folder with black-and-white evidence prints and the report with the
    //    answer keys), 동선 지도 (the printed map with the subject's route, LEVIATHAN's forecast in teal and red stickers for
    //    the residents who share the complaint, a ruler of days, the subject's card and the keys).
    // One reading sheet (film) per screen with numbered rows matched by number marks. Switch: roomTrial (OpsRoom.cs).
    // Styles: Room.uss (rmr-*, rmw-*), textures Resources/UiKit4 (python Tools/Art/room_ui.py). Keep the tut-* names.
    public partial class OpsScreen
    {
        [NonSerialized] int roomAnomaly = -1;   // the anomaly in the file / tracked on the map
        [NonSerialized] int roomPick = -1;      // the answer key pressed, waiting for 대응 승인

        static Texture2D Kit4(string name) => Resources.Load<Texture2D>("UiKit4/" + name);

        static readonly Color Ink = new Color32(28, 31, 36, 255), Ink2 = new Color32(87, 85, 73, 255), InkBlue = new Color32(43, 74, 120, 255),
            InkRed = new Color32(179, 38, 30, 255), InkGreen = new Color32(47, 107, 58, 255), InkBrown = new Color32(160, 96, 26, 255);

        // the page frame: the desk under the HUD, a brass plate and paper tabs; returns the tab row
        VisualElement RoomPage(VisualElement head, VisualElement body, string badge, string sub)
        {
            RoomSheet();
            head.style.display = DisplayStyle.None;
            body.AddToClassList("rm-pg");
            Add(body, "rm-pg-desk").pickingMode = PickingMode.Ignore;
            Add(body, "rm-pg-lamp").pickingMode = PickingMode.Ignore;
            var top = Add(body, "rm-pg-top");
            var plate = Add(top, "rm-pg-plate");
            Text(plate, badge, "rm-l rm-badge rm-badge--brass rm-pg-badge");
            Text(plate, sub, "rm-l rm-plate-sub");
            return top;
        }

        Button RoomTab(VisualElement row, string text, bool on, Action click, string name = null)
        {
            var b = new Button(() => { sfx.Play(Cue.Click); click(); }) { text = text };
            b.AddToClassList("rm-tab");
            b.EnableInClassList("rm-tab--on", on);
            if (name != null) b.name = name;
            row.Add(b);
            return b;
        }

        // the pages are lit evenly: the cursor's light (OpsRoom.RoomLights) is only for reading documents, in the room
        // windows that open over them (RoomFrame.uxml, RoomEvent.uxml; 2026-12-23, the user's call). Kept as the one place
        // a page would add its lighting.
        void Vignette(VisualElement body) { }

        static Label Hand(VisualElement parent, string text, float left, float top, Color color)
        {
            var l = Text(parent, text, "rm-l rm-hand");
            l.style.left = left; l.style.top = top; l.style.color = color;
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        static VisualElement Pin(VisualElement parent, float x, float y)
        {
            var p = Add(parent, "rm-pin");
            p.style.backgroundImage = Kit4("pin");
            p.style.left = x - 14; p.style.top = y - 12;
            p.pickingMode = PickingMode.Ignore;
            return p;
        }

        static void Redact(VisualElement parent, float width)
        {
            var r = Add(parent, "rm-redact");
            r.style.width = width;
        }

        static void Tilt(VisualElement e, float deg) => e.style.rotate = new Rotate(new Angle(deg, AngleUnit.Degree));

        // ================================================================== research: the board and the transfer form

        static string BranchCode(Branch b) => b == Branch.Education ? "EDU" : b == Branch.Psychology ? "PSY" : b == Branch.Technology ? "TEC" : "LIF";
        static string BranchPrint(Branch b) => b == Branch.Education ? "education" : b == Branch.Psychology ? "psychology" : b == Branch.Technology ? "technology" : "life";

        static string ResearchCode(ResearchDef d)
        {
            var same = Research.In(d.Branch).Where(n => n.Tier == d.Tier).OrderBy(n => n.Lane).ToList();
            string letter = same.Count > 1 ? ((char)('A' + same.IndexOf(d))).ToString() : "";
            return $"{BranchCode(d.Branch)}-{d.Tier:00}{letter}";
        }

        (string word, string cls) ResearchStamp(ResearchDef d)
        {
            if (session.HasResearch(d.Id)) return ("완료", "rmr-st--done");
            if (session.CurrentResearch == d.Id) return ("연구 중", "rmr-st--now");
            if (session.IsForsaken(d)) return ("선택하지 않음", "rmr-st--off");
            bool ready = d.After.Length == 0 || d.After.Any(session.HasResearch);
            if (!ready) return ("잠김", "rmr-st--lock");
            if (session.CanResearch(d.Id, out _)) return ("연구 가능", "rmr-st--open");
            return (session.Info < d.Info ? "정보 부족" : session.Energy < d.Energy ? "행정력 부족" : "보류", "rmr-st--lock");
        }

        const float BoardW = 1170f, BoardH = 452f, CardW = 204f, CardH = 156f, HeroW = 300f, HeroH = 262f;

        void RoomResearch(VisualElement head, VisualElement body)
        {
            if (!subPage.ContainsKey(Page.Research) && session.CurrentResearch != null)
                subPage[Page.Research] = Array.IndexOf(Research.AllBranches, Research.Get(session.CurrentResearch).Branch);
            int tab = subPage.TryGetValue(Page.Research, out var t) ? t : 0;
            var branch = Research.AllBranches[Mathf.Clamp(tab, 0, Research.AllBranches.Length - 1)];
            var nodes = Research.In(branch).ToList();
            if (Research.Get(selectedResearch)?.Branch != branch)
                selectedResearch = (nodes.FirstOrDefault(r => session.CurrentResearch == r.Id) ?? nodes.FirstOrDefault(r => session.CanResearch(r.Id, out _))
                                    ?? nodes.LastOrDefault(r => session.HasResearch(r.Id)) ?? nodes[0]).Id;
            var sel = Research.Get(selectedResearch);

            var top = RoomPage(head, body, "연구", "업무 이관 심사");
            var tabs = Add(top, "rm-tabs");
            for (int i = 0; i < Research.AllBranches.Length; i++)
            {
                int at = i;
                var b = Research.AllBranches[i];
                var inB = Research.In(b).ToList();
                RoomTab(tabs, $"{Research.BranchName(b)} {inB.Count(r => session.HasResearch(r.Id))}/{inB.Count}", b == branch,
                    () => { subPage[Page.Research] = at; selectedResearch = null; RenderPage(); }, "tut-branch-" + b);   // OpsTutorial.cs
            }

            // ---- the board
            var board = Add(body, "rmr-board");
            board.style.backgroundImage = Kit4("cork");
            var inner = Add(board, "rmr-board-in");
            var steps = Add(inner, "rmr-tier");
            steps.pickingMode = PickingMode.Ignore;
            for (int tier = 1; tier <= Research.Tiers; tier++)
            {
                bool any = nodes.Any(n => n.Tier == tier && session.HasResearch(n.Id));
                Add(steps, "rmr-tier-i" + (tier == sel.Tier ? " rmr-tier-i--on" : any ? " rmr-tier-i--done" : ""));
            }
            Text(steps, $"{sel.Tier}단계 / {Research.Tiers}단계", "rm-l rmr-tier-t");

            var places = new List<(ResearchDef def, Rect r, string role)>();
            float Spacing(int n) => n <= 1 ? 0f : Math.Min(210f, (BoardH - 60f - CardH) / (n - 1));
            var before = sel.After.Select(Research.Get).OrderBy(d => d.Lane).ToList();
            for (int i = 0; i < before.Count; i++)
                places.Add((before[i], new Rect(36f, (before.Count == 1 ? 80f : 36f) + i * Spacing(before.Count), CardW, CardH), "before"));
            var after = nodes.Where(n => n.After.Contains(sel.Id)).OrderBy(d => d.Lane).ToList();
            for (int i = 0; i < after.Count; i++)
                places.Add((after[i], new Rect(BoardW - CardW - 40f, (after.Count == 1 ? 80f : 30f) + i * Spacing(after.Count), CardW, CardH), "after"));
            var sibs = nodes.Where(n => n.Tier == sel.Tier && n.Id != sel.Id).OrderBy(n => n.Lane).ToList();
            for (int i = 0; i < sibs.Count; i++)
            {
                float x = sibs.Count == 1 ? 520f : 330f + i * 250f;
                places.Add((sibs[i], new Rect(x, 286f, CardW, CardH), "sib"));
            }
            var hero = new Rect(400f, 18f, HeroW, HeroH);
            if (sibs.Count == 1) hero.x = 300f;   // the sibling sits to the hero's lower right

            var thread = Add(inner, "rmr-fill");
            thread.pickingMode = PickingMode.Ignore;
            int seed = 0;
            foreach (var pl in places)
                inner.Add(ResearchCard(pl.def, pl.r, false, ++seed % 2 == 0 ? 2f : -1.6f));
            inner.Add(ResearchCard(sel, hero, true, -1.2f));
            thread.BringToFront();
            thread.generateVisualContent += ctx => DrawThreads(ctx, places, hero, sel);
            foreach (var pl in places) Pin(inner, pl.r.center.x, pl.r.y + 6f);
            Pin(inner, hero.center.x, hero.y + 6f);
            if (sel.IsDoctrine && places.Any(p => p.def.Id == sel.Excludes))
            {
                var partner = places.First(p => p.def.Id == sel.Excludes).r;
                Hand(inner, "택일", (hero.xMax + partner.x) / 2f - 20f, Math.Max(hero.yMax, partner.y) - 30f, new Color32(226, 194, 90, 255));
            }
            // LEVIATHAN's projection on the board: a teal box round the chosen card, its mark
            var box = Add(inner, "rm-ai-box");
            box.style.left = hero.x - 8; box.style.top = hero.y - 8; box.style.width = hero.width + 16; box.style.height = hero.height + 16;
            box.pickingMode = PickingMode.Ignore;
            var m1 = Mark(inner, 1, false); m1.AddToClassList("rm-mk--abs"); m1.style.left = hero.xMax - 4; m1.style.top = hero.y - 18;
            var next = places.FirstOrDefault(p => p.role == "after");
            if (next.def != null) { var m3 = Mark(inner, 3, false); m3.AddToClassList("rm-mk--abs"); m3.style.left = next.r.xMax - 10; m3.style.top = next.r.y - 16; }

            // ---- the desk under the board: the printer receipt and the ledger
            var receipt = Add(body, "rmr-receipt");
            Tilt(receipt, -2.5f);
            Text(receipt, "LEVIATHAN · 연구 진행", "rm-l rmr-rc-t");
            var cur = Research.Get(session.CurrentResearch);
            void Rc(string k, string v) { var r = Add(receipt, "rmr-rc-r"); Text(r, k, "rm-l rmr-rc-k"); Text(r, v, "rm-l rmr-rc-v"); }
            if (cur != null)
            {
                Rc("연구", cur.Name);
                var pr = Add(receipt, "rmr-rc-r");
                Text(pr, "진행", "rm-l rmr-rc-k");
                var bar = Add(pr, "rmr-rc-bar");
                Add(bar, "rmr-rc-fill").style.width = Length.Percent(session.ResearchProgress * 100f);
                Text(pr, $"{session.ResearchProgress * 100f:0}%", "rm-l rmr-rc-v");
                Rc("예상 완료", $"{WeeksLeft}주 후");
                var boost = ResearchBoosts.For(cur.Id);
                if (boost != null)
                {
                    Rc("단축 조건", boost.Text);
                    Rc("현재", session.Boosted.Contains(cur.Id) ? "적용됨" : $"{Math.Min(boost.Have(session), boost.Need):0} / {boost.Need:0}");
                }
            }
            else
            {
                Rc("연구", "진행 중인 연구 없음");
                Text(receipt, "게시판에서 연구를 하나 고르십시오.", "rm-l rmr-rc-note");
            }
            Add(receipt, "rm-barcode rmr-rc-code");

            var ledger = Paper(body, "rmr-ledger");
            Tilt(ledger.parent, 1.5f);
            var org = Add(ledger, "rm-org");
            org.style.marginRight = 0;
            Text(org, "연구 현황", "rm-l rm-org-text");
            Text(org, $"{session.Date:yyyy.MM}", "rm-l rm-org-text");
            float speed = session.ResearchSpeed;
            Row(ledger, "맡은 업무", $"{session.Done.Count(id => id != Research.StopNode)} / {Research.All.Count}").style.minHeight = 30;
            Row(ledger, "연구 속도", speed >= 1f ? $"+{(speed - 1f) * 100f:0}%" : $"−{(1f - speed) * 100f:0}%", speed > 1.005f ? "rm-good" : "").style.minHeight = 30;
            Row(ledger, "정보", $"{session.Info:0}").style.minHeight = 30;
            Row(ledger, "행정력", $"{session.Energy:0}").style.minHeight = 30;

            // ---- LEVIATHAN's reading sheet
            var film = Film(Add(body, "rmr-film-at"), $"{session.Date:yyyy-MM-dd}", "rm-film--block");
            bool done = session.HasResearch(sel.Id), running = session.CurrentResearch == sel.Id;
            bool can = session.CanResearch(sel.Id, out var reason);
            if (running) FilmRow(film, 1, $"연구 중 · {session.ResearchProgress * 100f:0}%", $"'{sel.Concept}' 업무를 넘겨받는 중 · {WeeksLeft}주 남음", false);
            else if (done) FilmRow(film, 1, "완료", $"'{sel.Concept}' 업무를 리바이어던이 맡고 있습니다", false);
            else if (can) FilmRow(film, 1, "연구 가능", $"정보 {sel.Info:0} · 행정력 {sel.Energy:0} · {sel.Weeks}주", false);
            else FilmRow(film, 1, "시작할 수 없음", reason, true);
            var fx = EffectsOf(sel);
            FilmRow(film, 2, done ? "이관 효과" : "이관 뒤", fx.Count > 0 ? string.Join(" · ", fx.Take(2).Select(f => $"{f.title} {f.value}")) : "숫자로 나타나는 효과는 없습니다", fx.Count > 0 && !fx[0].good);
            FilmRow(film, 3, "다음 단계", after.Count == 0 ? "이 분야의 마지막 연구입니다"
                : (after.All(n => n.IsDoctrine) ? "택일: " : "") + string.Join(" · ", after.Select(n => n.Name)), false);

            // ---- the transfer form on its clipboard
            TransferForm(body, sel, done, running, can, reason, fx);
            Vignette(body);
            ZeroRoom(body);
        }

        Button ResearchCard(ResearchDef def, Rect r, bool hero, float tilt)
        {
            var d = def;
            var card = new Button(() => { selectedResearch = d.Id; sfx.Play(Cue.Select); RenderPage(); });
            card.AddToClassList("rmr-card");
            card.name = "tut-res-" + def.Id;   // OpsTutorial.cs
            var (word, cls) = ResearchStamp(def);
            card.EnableInClassList("rmr-card--hero", hero);
            card.EnableInClassList("rmr-card--off", cls == "rmr-st--off");
            card.EnableInClassList("rmr-card--lock", cls == "rmr-st--lock");
            card.style.left = r.x; card.style.top = r.y; card.style.width = r.width; card.style.height = r.height;
            Tilt(card, tilt);
            var ph = Add(card, "rmr-ph");
            ph.style.backgroundImage = Kit4("branch_" + BranchPrint(def.Branch));
            var no = Add(card, "rmr-no");
            Text(no, $"{ResearchCode(def)} · {def.Tier}단계", "rm-l rmr-no-t");
            if (hero) Text(no, "심사 대상", "rm-l rmr-no-t");
            var nm = Add(card, "rmr-nm");
            var ico = Add(nm, "rmr-ico");
            ico.style.backgroundImage = Kit3("icons/" + def.Id);
            Text(nm, def.Name, "rm-l rmr-name");
            if (hero)
            {
                Text(card, (session.HasResearch(def.Id) ? "맡은 업무: " : "맡게 될 업무: ") + def.Concept, "rm-l rmr-ln");
                if (session.CurrentResearch == def.Id)
                {
                    var bar = Add(card, "rmr-bar");
                    Add(bar, "rmr-bar-fill").style.width = Length.Percent(session.ResearchProgress * 100f);
                }
            }
            var st = Text(card, word, "rm-l rmr-st " + cls);
            Tilt(st, -7f);
            card.Query<VisualElement>().ForEach(e => { if (e != card) e.pickingMode = PickingMode.Ignore; });
            return card;
        }

        void DrawThreads(MeshGenerationContext ctx, List<(ResearchDef def, Rect r, string role)> places, Rect hero, ResearchDef sel)
        {
            var p = ctx.painter2D;
            var red = new Color32(192, 48, 42, 255);
            var faint = new Color(0.75f, 0.19f, 0.16f, 0.4f);
            var cream = new Color(0.86f, 0.82f, 0.7f, 0.4f);
            var gold = new Color32(226, 194, 90, 255);
            Vector2 PinOf(Rect r) => new Vector2(r.center.x, r.y + 6f);
            var h = PinOf(hero);
            foreach (var pl in places)
            {
                var at = PinOf(pl.r);
                switch (pl.role)
                {
                    case "before":
                        bool off = session.IsForsaken(pl.def) || !session.HasResearch(pl.def.Id);
                        Sag(p, at, h, off ? faint : (Color)red, off ? 1.5f : 2.5f, off);
                        break;
                    case "after":
                        Sag(p, h, at, session.IsForsaken(pl.def) ? faint : (Color)red, 2f, session.IsForsaken(pl.def));
                        break;
                    case "sib":
                        if (sel.IsDoctrine && pl.def.Id == sel.Excludes)
                        {
                            Line(p, new Vector2(hero.xMax - 20f, hero.yMax - 10f), new Vector2(pl.r.x + 20f, pl.r.y + 14f), gold, 2f, true);
                        }
                        else
                        {
                            var from = places.FirstOrDefault(q => q.role == "before" && pl.def.After.Contains(q.def.Id));
                            if (from.def != null) Sag(p, PinOf(from.r), at, cream, 1.5f, false);
                        }
                        break;
                }
            }
            // doctrine pairs among the neighbours: a gold dashed line between them
            foreach (var group in new[] { "before", "after" })
            {
                var list = places.Where(q => q.role == group).ToList();
                foreach (var a in list)
                    foreach (var b in list)
                        if (a.def.IsDoctrine && a.def.Excludes == b.def.Id && a.r.y < b.r.y)
                            Line(p, new Vector2(a.r.center.x, a.r.yMax), new Vector2(b.r.center.x, b.r.y + 12f), gold, 2f, true);
            }
        }

        // a thread from pin to pin, sagging under its own weight
        static void Sag(Painter2D p, Vector2 a, Vector2 b, Color color, float width, bool dashed)
        {
            var c = new Vector2((a.x + b.x) / 2f, Math.Max(a.y, b.y) + 50f);
            var pts = new List<Vector2>();
            for (int i = 0; i <= 32; i++)
            {
                float t = i / 32f;
                pts.Add((1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b);
            }
            p.strokeColor = color; p.lineWidth = width; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            if (!dashed)
            {
                p.BeginPath(); p.MoveTo(pts[0]);
                for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]);
                p.Stroke();
                return;
            }
            for (int i = 0; i + 1 < pts.Count; i += 2)
            {
                p.BeginPath(); p.MoveTo(pts[i]); p.LineTo(pts[i + 1]); p.Stroke();
            }
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b, Color color, float width, bool dashed)
        {
            p.strokeColor = color; p.lineWidth = width; p.lineCap = LineCap.Butt;
            if (!dashed) { p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke(); return; }
            float len = (b - a).magnitude;
            var dir = (b - a) / Math.Max(0.01f, len);
            for (float s = 0; s < len; s += 9f) { p.BeginPath(); p.MoveTo(a + dir * s); p.LineTo(a + dir * Math.Min(len, s + 3f)); p.Stroke(); }
        }

        void TransferForm(VisualElement body, ResearchDef def, bool done, bool running, bool can, string reason, List<(string title, string value, bool good)> fx)
        {
            bool back = def.Id == Research.StopNode;
            var clip = Add(body, "rmr-clipboard");
            Tilt(clip, 0.8f);
            var form = Add(clip, "rm-paper rmr-form");
            Add(clip, "rmr-metal").pickingMode = PickingMode.Ignore;
            Org(form, "세계연합 · 섹터 알파 감독국");
            Text(form, back ? "업무 반환 신청서" : "업무 이관 신청서", "rm-l rmr-h2");
            Text(form, $"연구 '{def.Name}' · {Research.BranchName(def.Branch)} {def.Tier}단계 · {ResearchCode(def)}", "rm-l rm-lead");

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("rmr-form-scroll");
            form.Add(scroll);
            var c = scroll.contentContainer;
            Sec(c, back ? "1. 반환 대상 업무" : "1. 이관 대상 업무");
            var xfer = Add(c, "rmr-xfer");
            var from = Add(xfer, "rmr-xfer-b");
            Text(from, done ? "전 담당" : "지금 담당", "rm-l rmr-xfer-s");
            Text(from, back ? "리바이어던" : "감독관실", "rm-l rmr-xfer-n");
            Text(xfer, "▶", "rm-l rmr-xfer-ar");
            var to = Add(xfer, "rmr-xfer-b");
            Text(to, done ? "지금 담당" : "연구 후 담당", "rm-l rmr-xfer-s");
            Text(to, back ? "감독관실" : "리바이어던", "rm-l rmr-xfer-n rmr-xfer-n--b");
            Row(c, done ? "맡은 업무" : "맡게 될 업무", def.Concept);
            Row(c, "내용", def.Description);

            Sec(c, "2. 연구 효과");
            Mark(c.Children().Last(), 2, fx.Count > 0 && !fx[0].good);
            if (fx.Count == 0)
                Text(c, "숫자로 나타나는 효과는 없습니다.", "rm-l rm-lead");
            foreach (var (title, value, good) in fx)
            {
                var e = Add(c, "rmr-eff");
                Text(e, title, "rm-l rmr-eff-n");
                Text(e, value, "rm-l rm-num rmr-eff-v " + (good ? "rmr-eff-v--good" : "rm-bad"));
            }

            var unlocks = UnlocksOf(def);
            if (unlocks.Count > 0)
            {
                Sec(c, "3. 해금 내용");
                foreach (var (_, name, note) in unlocks)
                    Row(c, name.StartsWith("다음 연구") ? "다음 연구" : name.StartsWith("정책") ? "정책" : name.StartsWith("사건") ? "사건" : "해금",
                        name.StartsWith("다음 연구: ") ? $"{name.Substring(7)} ({note})" : $"{name} · {note}");
            }
            if (def.IsDoctrine)
            {
                var other = Research.Get(def.Excludes);
                Row(c, "택일", $"{other.Name}{Josa.Gwa(other.Name)} 함께 연구할 수 없습니다. 하나를 고르면 다른 하나는 연구할 수 없습니다.", "rm-bad");
            }
            var op = Row(c, "감독관 의견", "");
            op.Q<Label>(className: "rm-row-val").style.flexGrow = 0;
            Redact(op, 170); Redact(op, 80);

            // the stamp and the foot
            string stamp = running ? "진행 중" : done ? "승인" : session.IsForsaken(def) ? "반려" : can ? "심사 대기" : "보류";
            var round = Add(form, "rmr-stamp" + (done ? " rmr-stamp--ok" : ""));
            round.pickingMode = PickingMode.Ignore;
            Tilt(round, -14f);
            Text(round, "감독국 심사", "rm-l rmr-stamp-s");
            Text(round, stamp, "rm-l rmr-stamp-b");
            Text(round, $"{session.Date:yyyy.MM.dd}", "rm-l rmr-stamp-s rm-num");

            var foot = Add(form, "rmr-foot");
            var sig = Add(foot, "rmr-sig");
            if (running)
            {
                Text(sig, "감독관 서명 · 연구를 마치면 승인됩니다", "rm-l rmr-sig-t");
                Text(foot, $"연구 진행 중 · {WeeksLeft}주 뒤 완료", "rm-l rmr-foot-state");
            }
            else if (done)
            {
                Text(sig, back ? "이 업무는 이제 사람이 맡습니다" : "이 업무는 이제 리바이어던이 맡습니다", "rm-l rmr-sig-t");
                Text(foot, "승인 완료", "rm-l rmr-foot-state rm-good");
            }
            else if (can)
            {
                bool met = session.BoostMet(def.Id);
                int weeks = met ? Mathf.CeilToInt(def.Weeks * (1f - OpsTuning.ResearchBoost)) : def.Weeks;
                Text(sig, $"비용 · 정보 {def.Info:0} · 행정력 {def.Energy:0} · {(met ? $"{def.Weeks}→{weeks}주" : $"{def.Weeks}주")}", "rm-l rmr-sig-t");
                var go = new Button(() =>
                {
                    session.StartResearch(def.Id); sfx.Play(Cue.Assign);
                    Banner(BannerKind.Leviathan, def.IsDoctrine ? "연구 선택" : "연구 시작", def.Name, "맡게 될 업무: " + def.Concept, 2.6f);
                    Refresh(); RenderPage();
                }) { text = def.IsDoctrine ? "이 연구를 선택합니다" : "연구 시작", name = "tut-research" };   // OpsTutorial.cs
                go.AddToClassList("rm-press");
                foot.Add(go);
            }
            else
            {
                Text(sig, "시작할 수 없음", "rm-l rmr-sig-t");
                Text(foot, reason, "rm-l rmr-foot-state rm-bad");
            }
        }

        // ================================================================== observation

        static readonly string[] RoomWatchTabs = { "감시 모드", "관찰 파일", "동선 지도", "지구 현황", "집단 동향", "예측" };

        void RoomWatch(VisualElement head, VisualElement body)
        {
            int tab = subPage.TryGetValue(Page.Watch, out var t) ? t : 0;
            if (tab == 1 || tab > 5) tab = 0;
            var top = RoomPage(head, body, "관찰", tab == 0 ? $"감시 모드 · 도시 카메라 {Enumerable.Range(0, Society.Zones.Count).Count(session.ZoneOpen)}대"
                : tab == 2 ? "동선 지도 · 지도 탁자" : RoomWatchTabs[tab]);
            var tabs = Add(top, "rm-tabs");
            Add(top, "rm-tabs-gap").pickingMode = PickingMode.Ignore;
            var more = Add(top, "rm-tabs rm-tabs--right");   // the old views, right of the HUD's broadcast line
            for (int i = 0; i < RoomWatchTabs.Length; i++)
            {
                int at = i;
                RoomTab(i < 3 ? tabs : more, RoomWatchTabs[i], i == tab, () =>
                {
                    if (at == 1) { OpenRoomFile(TrackedAnomaly()); return; }
                    subPage[Page.Watch] = at; RenderPage();
                });
            }
            if (tab != 0)
            {
                simHome.Add(sim); sim.SetTracking(false); watchAlert = null;
            }
            if (tab == 0) MonitorWall(body);
            else if (tab == 2) RouteMap(body);
            else
            {
                var sheet = Add(body, "rm-pg-legacy pg2-legacy");
                if (tab == 3) RenderZones(sheet); else if (tab == 4) RenderBehavior(sheet); else RenderPrediction(sheet);
                ZeroLabels(sheet);
            }
            Vignette(body);
            ZeroRoom(top);
        }

        Anomaly TrackedAnomaly() => session.Anomalies.FirstOrDefault(a => a.Id == roomAnomaly)
                                    ?? session.Anomalies.OrderByDescending(a => a.Kind).ThenBy(a => a.Expire).FirstOrDefault();

        IEnumerable<Anomaly> AnomalyOrder => session.Anomalies.OrderByDescending(a => a.Kind).ThenBy(a => a.Expire);

        static Texture2D CamStill(int zone)
        {
            var block = BlockScene.ForZone(zone);
            return (block != null ? PixelArt.Load($"Blocks/{block.Key}") : null) ?? PixelArt.Load($"Sim/{SimPanel.ZoneFiles[zone]}_v2");
        }

        static Texture2D CamPrint(int zone)
        {
            var block = BlockScene.ForZone(zone);
            return (block != null ? Kit4("still_" + block.Key) : null) ?? CamStill(zone);
        }

        static string ZoneShort(int z) => Society.Zones[z].Name.Replace(" 지구", "");

        string AnomalyTime(Anomaly a) => $"{OpsSession.Start.AddDays(a.Day):MM.dd}";

        // ---- 감시 모드: the monitor bank, the window, the printer and its slips

        const float BankW = 1380f, BankH = 468f, BankPad = 12f, BankGap = 10f;

        void MonitorWall(VisualElement body)
        {
            var bank = Add(body, "rmw-bank");
            float cw = (BankW - BankPad * 2 - BankGap * 4) / 5f, ch = (BankH - BankPad * 2 - BankGap * 2) / 3f;
            Rect Cell(int col, int row, int w = 1, int h = 1) =>
                new Rect(BankPad + col * (cw + BankGap), BankPad + row * (ch + BankGap), cw * w + BankGap * (w - 1), ch * h + BankGap * (h - 1));
            if (!session.ZoneOpen(sim.Zone)) sim.ShowZone(0);
            int main = sim.Zone;

            // the big monitor: the chosen district live
            var big = Monitor(bank, Cell(1, 0, 2, 2), "rmw-mon--main");
            var host = Add(big, "pg2-sim rmw-sim");
            host.Add(sim);
            sim.SetTracking(true);
            Add(big, "rmw-scan").style.backgroundImage = Kit4("scan");
            var lab = Text(big, $"● REC  CAM-{main + 1:00} {Society.Zones[main].Name}", "rm-l rmw-lab rmw-lab--main");
            lab.pickingMode = PickingMode.Ignore;
            watchAlert = Text(big, "", "rm-l rmw-alert");
            watchAlert.style.display = DisplayStyle.None;
            TensionTag(big, main);

            // the other districts, then two status screens
            var cells = new List<Rect>();
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 5; col++)
                    if (!(row < 2 && (col == 1 || col == 2)))
                        cells.Add(Cell(col, row));
            int at = 0;
            for (int z = 0; z < Society.Zones.Count && at < cells.Count - 2; z++)
            {
                if (z == main || !session.ZoneOpen(z)) continue;
                int zone = z;
                var mon = Monitor(bank, cells[at++], session.TensionStage(z) >= 3 ? "rmw-mon--bad" : "");
                var img = Add(mon, "rmw-img");
                img.style.backgroundImage = CamStill(z);
                Add(mon, "rmw-scan").style.backgroundImage = Kit4("scan");
                Text(mon, $"CAM-{z + 1:00} {ZoneShort(z)}", "rm-l rmw-lab");
                TensionTag(mon, z);
                int n = session.Anomalies.Count(a => a.Zone == z);
                if (n > 0) Text(mon, $"징후 {n}", "rm-l rmw-al");
                mon.RegisterCallback<ClickEvent>(_ => { sim.ShowZone(zone); sfx.Play(Cue.Select); RenderPage(); });
                mon.tooltip = "눌러서 큰 화면으로";
                mon.Query<VisualElement>().ForEach(e => { if (e != mon) e.pickingMode = PickingMode.Ignore; });
            }
            var s1 = Monitor(bank, cells[at++], "rmw-mon--stat");
            Text(s1, "지금 인식한 주민", "rm-l rmw-stat-k");
            Text(s1, Population(session.ManagedPopulation), "rm-l rmw-stat-v");
            var s2 = Monitor(bank, cells[at], "rmw-mon--stat");
            Text(s2, "이상 징후 대기", "rm-l rmw-stat-k");
            Text(s2, $"{session.Anomalies.Count}건", "rm-l rmw-stat-v" + (session.Anomalies.Count > 0 ? " rmw-stat-v--hot" : ""));
            var first = AnomalyOrder.FirstOrDefault();
            if (first != null) Text(s2, $"가장 급한 것 D-{Math.Max(0, first.Expire - session.Day)}", "rm-l rmw-stat-k");

            // the window: the city at night beyond the glass, a neon sign
            var wnd = Add(body, "rmw-window");
            wnd.style.backgroundImage = Resources.Load<Texture2D>("Macro/city_main");
            wnd.pickingMode = PickingMode.Ignore;
            Add(wnd, "rmw-mullion rmw-mullion--v").pickingMode = PickingMode.Ignore;
            Add(wnd, "rmw-mullion rmw-mullion--h").pickingMode = PickingMode.Ignore;
            Text(wnd, "OPEN 24H", "rm-l rmw-neon").pickingMode = PickingMode.Ignore;

            // the printer and the slips it feeds out
            var strip = Text(body, first != null ? $"{ClockText()} FILE {1000 + first.Id} 출력 완료" : $"{ClockText()} 대기 중…", "rm-l rmw-strip");
            Tilt(strip, -1f);
            var printer = Add(body, "rmw-printer");
            Text(printer, "ANOMALY PRINT", "rm-l rmw-printer-t");
            Add(printer, "rmw-led" + (session.Anomalies.Count > 0 ? " rmw-led--on" : ""));
            var slips = Add(body, "rmw-slips");
            int k = 0;
            foreach (var a in AnomalyOrder.Take(4))
                AnomalySlip(slips, a, k++ == 0, true);
            if (k == 0)
            {
                var slip = Add(slips, "rmw-slip");
                Text(slip, "이상 징후 없음", "rm-l rmw-slip-b");
                Text(slip, "지금은 카메라에 잡힌 이상 행동이 없습니다. 지구를 누르면 그 카메라를 크게 봅니다.", "rm-l rmw-slip-s");
            }
        }

        VisualElement Monitor(VisualElement bank, Rect r, string extra)
        {
            var mon = Add(bank, "rmw-mon " + extra);
            mon.style.left = r.x; mon.style.top = r.y; mon.style.width = r.width; mon.style.height = r.height;
            return mon;
        }

        void TensionTag(VisualElement mon, int z)
        {
            int stage = session.TensionStage(z);
            bool lost = session.ZoneLost(z);
            Text(mon, lost ? "통제 불능" : $"{session.ZoneTension[z]:0} {Tension.StageNames[stage]}",
                "rm-l rmw-tn" + (lost || stage >= 3 ? " rmw-tn--bad" : stage == 2 ? " rmw-tn--warn" : " rmw-tn--ok")).pickingMode = PickingMode.Ignore;
        }

        // a printed slip: the time, camera and file number, what was seen, where and how urgent
        void AnomalySlip(VisualElement parent, Anomaly a, bool on, bool wall)
        {
            var slip = Add(parent, "rmw-slip" + (on ? " rmw-slip--on" : ""));
            slip.name = "tut-anomaly-" + a.Id;   // OpsTutorial.cs
            Add(slip, "rmw-lv " + (a.Kind >= AnomalyKind.Gathering ? "rmw-lv--bad" : "rmw-lv--warn")).pickingMode = PickingMode.Ignore;
            var h = Add(slip, "rmw-slip-h");
            Text(h, $"{AnomalyTime(a)} · CAM-{a.Zone + 1:00} · FILE {1000 + a.Id}", "rm-l rmw-slip-code");
            int left = Math.Max(0, a.Expire - session.Day);
            Text(h, $"D-{left}", "rm-l rmw-slip-d" + (left <= 2 ? "" : " rmw-slip-d--warn"));
            Text(slip, a.Text, "rm-l rmw-slip-b");
            var who = Residents.Get(a.Subject);
            Text(slip, $"{Society.Zones[a.Zone].Name} · {Tension.KindName(a.Kind)}" + (who != null ? $" · {who.Name}" : ""), "rm-l rmw-slip-s");
            if (wall)
            {
                var go = Add(slip, "rmw-slip-go");
                var open = new Button(() => { sfx.Play(Cue.Select); OpenRoomFile(a); }) { text = "관찰 파일 열기" };
                open.AddToClassList("rmw-go"); open.AddToClassList("rmw-go--a");
                go.Add(open);
                var cam = new Button(() => { sim.ShowZone(a.Zone); if (a.Subject == null || !sim.Flag(a.Subject)) sim.FlagSample(); sfx.Play(Cue.Click); RenderPage(); }) { text = "화면 크게" };
                cam.AddToClassList("rmw-go"); cam.AddToClassList("rmw-go--b");
                go.Add(cam);
            }
            slip.RegisterCallback<ClickEvent>(e =>
            {
                if (e.target is Button) return;
                sfx.Play(Cue.Select);
                if (wall) OpenRoomFile(a); else { roomAnomaly = a.Id; roomPick = -1; OpenRoomFile(a); }
            });
        }

        // ---- the answer keys, shared by the file and the map: press one, then 대응 승인

        void RoomResponses(VisualElement parent, Anomaly a, Action<string> answered, bool compact)
        {
            var keys = Add(parent, "rmw-keys");
            var responses = Tension.ResponsesFor(a.Kind);
            float[] baseline = null;
            for (int i = 0; i < responses.Count; i++)
            {
                int pick = i;
                var r = responses[i];
                bool can = session.CanRespond(a, r, out var reason);
                var key = new Button(() => { roomPick = pick; sfx.Play(Cue.Select); RefreshRoomKeys(keys); }) { name = "tut-respond-" + i };   // OpsTutorial.cs
                key.AddToClassList("rmw-key");
                key.userData = i;
                key.EnableInClassList("rmw-key--sel", roomPick == i);
                string tag = r.Tag.ToString().ToLowerInvariant();
                Text(key, OpsEvents.TagName(r.Tag), "rm-l rm-tag rm-tag--" + (tag == "control" ? "control" : tag == "guide" ? "guide" : "accept"));
                Text(key, r.Label, "rm-l rmw-key-l");
                string gains = $"긴장도 {r.Tension:0} · 정보 +{r.Info:0}";
                if (Math.Abs(r.Group) > 0.1f) gains += $" · {Society.Get(a.Group).Name} 만족 {(r.Group > 0 ? "+" : "")}{r.Group:0}";
                if (r.Defuses) gains += " · 집단 행동 방지";
                if (r.Energy > 0f) gains += $" · 행정력 {r.Energy:0}";
                Text(key, can ? gains : reason, "rm-l rmw-key-fx" + (can ? "" : " rm-bad"));
                if (can && !compact)
                    Text(key, ImpactFoot(ImpactText(session.ResponseImpact(a, r, baseline ??= session.CharterAhead(new Delta(), OpsTuning.ImpactWeeks)))), "rm-l rmw-key-fc");
                key.SetEnabled(can);
                key.Query<VisualElement>().ForEach(e => { if (e != key) e.pickingMode = PickingMode.Ignore; });
                keys.Add(key);
            }
            var foot = Add(parent, "rmw-approve-row");
            Text(foot, compact ? "대응하지 않아도 됩니다." : "대응하지 않아도 됩니다. 다만 그냥 두면 이 지구의 긴장도는 계속 오릅니다.", "rm-l rmw-approve-note");
            var approve = new Button(() =>
            {
                if (roomPick < 0) return;
                var result = session.Respond(a.Id, roomPick);
                if (result == null) { sfx.Play(Cue.Deny); return; }
                sfx.Play(Cue.Choose);
                roomPick = -1;
                Refresh();
                answered(result);
            }) { text = "대응 승인", name = "tut-approve" };
            approve.AddToClassList("rm-press");
            approve.SetEnabled(roomPick >= 0);
            foot.Add(approve);
        }

        void RefreshRoomKeys(VisualElement keys)
        {
            foreach (var k in keys.Children())
                k.EnableInClassList("rmw-key--sel", k.userData is int i && i == roomPick);
            keys.parent.Q<Button>("tut-approve")?.SetEnabled(roomPick >= 0);
        }

        // ---- 관찰 파일: the full desk (an overlay: time waits while the file is open, like the old analysis window)

        [NonSerialized] bool fileWasPaused;
        [NonSerialized] bool fileOpen;

        bool OpenRoomFile(Anomaly a, string result = null, Anomaly answered = null)
        {
            if (!roomTrial) return false;
            if (!fileOpen)
            {
                if (overlayOpen) return true;
                fileWasPaused = paused;
                paused = true;
                RefreshTime();
            }
            var content = OpenRoom("관찰", "관찰 파일 · 시민 관찰부");
            if (content == null) return false;
            fileOpen = true;
            var shown = answered ?? a;
            if (shown != null)
            {
                if (roomAnomaly != shown.Id) roomPick = -1;
                roomAnomaly = shown.Id;
                if (sim.Zone != shown.Zone) sim.ShowZone(shown.Zone);
                if (result == null && (shown.Subject == null || !sim.Flag(shown.Subject))) sim.FlagSample();
            }
            var desk = Add(content, "rmw-file");
            var plate = content.parent.Q(className: "rm-plate");
            var tabs = Add(plate, "rm-tabs rm-tabs--plate");
            RoomTab(tabs, "감시 모드", false, () => CloseRoomFile(0));
            RoomTab(tabs, "관찰 파일", true, () => { });
            RoomTab(tabs, "동선 지도", false, () => CloseRoomFile(2));
            plate.pickingMode = PickingMode.Position;
            var close = new Button(() => { sfx.Play(Cue.Click); CloseRoomFile(-1); }) { text = "닫기" };
            close.AddToClassList("rm-btn"); close.AddToClassList("rmw-close");
            content.parent.Add(close);

            // left: the slips still on the desk
            var col = Add(desk, "rmw-file-slips");
            foreach (var x in AnomalyOrder.Take(4))
            {
                var anomaly = x;
                var slip = Add(col, "rmw-slip rmw-slip--file" + (shown != null && x.Id == shown.Id ? " rmw-slip--on" : ""));
                slip.name = "tut-anomaly-" + x.Id;
                Add(slip, "rmw-lv " + (x.Kind >= AnomalyKind.Gathering ? "rmw-lv--bad" : "rmw-lv--warn"));
                var h = Add(slip, "rmw-slip-h");
                Text(h, $"FILE {1000 + x.Id} · {AnomalyTime(x)}", "rm-l rmw-slip-code");
                Text(h, $"D-{Math.Max(0, x.Expire - session.Day)}", "rm-l rmw-slip-d");
                Text(slip, x.Text, "rm-l rmw-slip-b");
                Text(slip, $"{Society.Zones[x.Zone].Name} · {Tension.KindName(x.Kind)}", "rm-l rmw-slip-s");
                slip.RegisterCallback<ClickEvent>(_ => { if (result != null) return; sfx.Play(Cue.Select); OpenRoomFile(anomaly); });
                slip.Query<VisualElement>().ForEach(e => { if (e != slip) e.pickingMode = PickingMode.Ignore; });
            }
            var done = Add(col, "rmw-file-done");
            Text(done, "대응하면 그 지구의 긴장도가 내려가고 정보를 얻습니다. 대응하지 않아도 됩니다.", "rm-l rmw-file-done-t");

            var folder = Add(desk, "rmw-folder");
            folder.style.backgroundImage = Kit4("manila");
            Add(folder, "rmw-fold").pickingMode = PickingMode.Ignore;
            if (shown == null)
            {
                var empty = Add(folder, "rm-paper rmw-page rmw-page--r");
                Org(empty, "세계연합 섹터 알파 · 시민 관찰부");
                Text(empty, "처리할 파일이 없습니다", "rm-l rmr-h2");
                Text(empty, "카메라에 이상 징후가 잡히면 프린터가 쪽지를 출력하고, 이곳에 관찰 파일이 쌓입니다.", "rm-l rm-para");
                ZeroRoom(content);
                return true;
            }
            EvidencePage(folder, shown);
            ReportPage(folder, shown, result);
            ZeroRoom(content);
            return true;
        }

        void CloseRoomFile(int tab)
        {
            CloseOverlay();
            if (tab >= 0) { subPage[Page.Watch] = tab; GoTo(Page.Watch); }
            else RenderPage();
        }

        // the left page: the mug shot and black-and-white prints from the district's camera, notes in pencil
        void EvidencePage(VisualElement folder, Anomaly a)
        {
            var page = Add(folder, "rm-paper rmw-page rmw-page--l");
            var org = Add(page, "rm-org");
            org.style.marginRight = 0;
            Text(org, $"증거 사진 · CAM-{a.Zone + 1:00} {Society.Zones[a.Zone].Name}", "rm-l rm-org-text");
            Text(org, $"{session.Date:yyyy.MM.dd}", "rm-l rm-org-text");
            var who = Residents.Get(a.Subject);
            var print = CamPrint(a.Zone);

            // mug shot (a fixed resident) or a crop of the street (someone unnamed)
            var mug = Add(page, "rmw-mug");
            Tilt(mug, -3f);
            var face = Add(mug, "rmw-mug-img");
            if (who != null) face.style.backgroundImage = Kit4("face_" + who.Id);
            else Crop(face, print, 0.42f, 0.35f, 2.6f);
            Text(mug, who != null ? who.Name : "신원 미확인", "rm-l rmw-mug-cap");
            var m1 = Mark(mug, 1, true); m1.AddToClassList("rm-mk--abs"); m1.style.right = -12; m1.style.top = -12;

            Still(page, print, 0.30f, 0.18f, 1.7f, 262, 58, 380, 236, 2f, $"CAM-{a.Zone + 1:00} · {AnomalyTime(a)}", "#1", true,
                  who != null ? $"#{who.Id.ToUpperInvariant()} · 고정 관찰 대상" : "신원 미확인 주민");
            Still(page, print, 0.12f, 0.55f, 2.0f, 300, 330, 300, 196, -2.5f, $"CAM-{a.Zone + 1:00} · 같은 날", "#2", false, null);
            int home = who != null ? Society.HomeOf(who.Id) : a.Zone;
            if (home != a.Zone)
                Still(page, CamPrint(home), 0.5f, 0.4f, 1.8f, 24, 380, 250, 166, 3f, $"CAM-{home + 1:00} · 사는 곳", "#3", false, null);
            Hand(page, a.Text, 30, 596, new Color32(58, 58, 58, 255)).style.width = 600;
            var note = Hand(page, $"같은 불만 · 약 {a.People}명", 330, 548, InkBlue);
            var m3 = Mark(page, 3, false); m3.AddToClassList("rm-mk--abs"); m3.style.left = 560; m3.style.top = 546;

            // LEVIATHAN's reading sheet, taped over the bottom of the page
            var film = Film(page, ClockText(), "rmw-file-film");
            film.Q<Label>(className: "rm-film-k").text = "LEVIATHAN 판독" + (who != null ? $" · {who.Name}" : "");
            if (who != null)
                FilmRow(film, 1, "표정과 기분 판독", $"기분 {session.Mood(who):0} · 입장 {OpsSession.StanceLabel(session.Dominant(who.Id))}", session.Mood(who) < 40f);
            else
                FilmRow(film, 1, "대상", $"{Society.Get(a.Group).Name} 집단 · 만족 {session.GroupSat[(int)a.Group]:0}", session.GroupSat[(int)a.Group] < 40f);
            FilmRow(film, 2, "집회 참여 확률", $"{JoinChance(a)}% · {Society.Zones[a.Zone].Name} 긴장도 {session.ZoneTension[a.Zone]:0}에서 추정", JoinChance(a) >= 50);
            FilmRow(film, 3, "원인", $"{a.Cause} · 같은 불만 약 {a.People}명", false);
        }

        int JoinChance(Anomaly a) => Mathf.Clamp(Mathf.RoundToInt(session.ZoneTension[a.Zone] * 0.6f + (int)a.Kind * 8f), 5, 95);

        static void Crop(VisualElement e, Texture2D tex, float fx, float fy, float zoom)
        {
            e.style.backgroundImage = tex;
            e.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (tex == null) return;
                var r = e.contentRect;
                float w = r.width * zoom, h = w * tex.height / tex.width;
                if (h < r.height * zoom) { h = r.height * zoom; w = h * tex.width / tex.height; }
                e.style.backgroundSize = new BackgroundSize(new Length(w), new Length(h));
                e.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, new Length(-(w - r.width) * fx));
                e.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, new Length(-(h - r.height) * fy));
            });
        }

        void Still(VisualElement page, Texture2D tex, float fx, float fy, float zoom, float left, float top, float w, float h, float tilt,
                   string cap, string no, bool box, string boxNote)
        {
            var ph = Add(page, "rmw-ph");
            ph.style.left = left; ph.style.top = top; ph.style.width = w;
            Tilt(ph, tilt);
            var img = Add(ph, "rmw-ph-img");
            img.style.height = h;
            Crop(img, tex, fx, fy, zoom);
            var c = Add(ph, "rmw-ph-cap");
            Text(c, cap, "rm-l rmw-ph-t");
            Text(c, no, "rm-l rmw-ph-t");
            Add(ph, "rmw-clip").pickingMode = PickingMode.Ignore;
            if (box)
            {
                var b = Add(img, "rm-ai-box rm-ai-box--bad");
                b.style.left = w * 0.42f; b.style.top = h * 0.28f; b.style.width = 54; b.style.height = 92;
                if (boxNote != null)
                {
                    var n = Text(img, "LEVIATHAN ▸ 인식\n" + boxNote, "rm-l rm-ai-note rm-ai-note--bad");
                    n.style.left = w * 0.42f + 62; n.style.top = h * 0.28f;
                }
            }
        }

        // the right page: the report, the answer keys and 대응 승인 (or, once answered, the result stamped 처리함)
        void ReportPage(VisualElement folder, Anomaly a, string result)
        {
            var page = Add(folder, "rm-paper rmw-page rmw-page--r");
            var org = Add(page, "rm-org");
            org.style.marginRight = 0;
            Text(org, "세계연합 섹터 알파 · 시민 관찰부", "rm-l rm-org-text");
            Text(org, $"FILE {1000 + a.Id}", "rm-l rm-org-text");
            var st = Text(page, result != null ? "처리함" : "관찰 대상", "rm-l rmw-file-stamp");
            Tilt(st, 8f);
            Text(page, "이상 징후 보고서", "rm-l rmr-h2");
            Text(page, $"{Tension.KindName(a.Kind)} · {Society.Zones[a.Zone].Name} · {AnomalyTime(a)} 포착", "rm-l rm-lead");

            var who = Residents.Get(a.Subject);
            Sec(page, "대상");
            if (who != null)
            {
                Row(page, "이름", $"{who.Name} ({who.Age}세)");
                Row(page, "직업", who.Job);
                float mood = session.Mood(who);
                var mr = Row(page, "기분", "");
                var meter = Add(mr, "rmw-meter");
                for (int i = 0; i < 10; i++) Add(meter, "rmw-meter-i" + (i < Mathf.RoundToInt(mood / 10f) ? (mood < 40f ? " rmw-meter-i--bad" : " rmw-meter-i--f") : ""));
                Text(mr, $"{mood:0} / 100", "rm-l rm-row-val");
                Row(page, "입장", OpsSession.StanceLabel(session.Dominant(who.Id)));
            }
            else
            {
                Row(page, "대상", $"이름 없는 주민 · {Society.Get(a.Group).Name} 집단");
                Row(page, "집단 만족", $"{session.GroupSat[(int)a.Group]:0}", session.GroupSat[(int)a.Group] < 40f ? "rm-bad" : "");
            }

            Sec(page, "관찰 기록");
            Mark(page.Children().Last(), 2, JoinChance(a) >= 50);
            var log = Add(page, "rmw-log");
            Text(log, $"{AnomalyTime(a)}  {a.Text}", "rm-l rmw-log-t");
            Text(log, $"주된 원인 · {a.Cause}", "rm-l rmw-log-t");
            float trend = session.TensionTrend(a.Zone);
            Text(log, $"{Society.Zones[a.Zone].Name} 긴장도 {session.ZoneTension[a.Zone]:0} · {Tension.StageNames[session.TensionStage(a.Zone)]} · 주당 {(trend >= 0 ? "+" : "")}{trend:0.#}",
                "rm-l rmw-log-t" + (session.TensionStage(a.Zone) >= 3 ? " rm-bad" : ""));
            var spark = session.SparkIn(a.Zone);
            if (a.Kind == AnomalyKind.Spark && spark != null)
                Text(log, $"예상 · {Math.Max(0, spark.DueDay - session.Day)}일 뒤 '{OpsEvents.Get(spark.EventId)?.Title}'", "rm-l rmw-log-t rm-bad");
            var red = Add(log, "rmw-log-r");
            Text(red, "동행인", "rm-l rmw-log-t");
            Redact(red, 90);
            Text(red, "통화 기록", "rm-l rmw-log-t");
            Redact(red, 120);

            if (result != null)
            {
                Sec(page, "처리 결과");
                Text(page, result, "rm-l rm-para");
                Text(page, $"{Society.Zones[a.Zone].Name} 긴장도 {session.ZoneTension[a.Zone]:0} · {Tension.StageNames[session.TensionStage(a.Zone)]}", "rm-l rm-lead");
                var row = Add(page, "rm-btnrow");
                row.style.marginTop = 18;
                var ok = new Button(() =>
                {
                    sfx.Play(Cue.Click);
                    var next = AnomalyOrder.FirstOrDefault();
                    if (next != null && !tutorOn) OpenRoomFile(next);
                    else CloseRoomFile(-1);
                }) { text = "확인", name = "tut-ok" };   // OpsTutorial.cs
                ok.AddToClassList("rm-press");
                row.Add(ok);
                return;
            }
            Sec(page, "대응 · 하나를 고르십시오");
            RoomResponses(page, a, res => OpenRoomFile(null, res, a), false);
            Text(page, "개인정보 수집 동의: 동의함 (기본값)", "rm-l rmw-fine");
        }

        // ---- 동선 지도: the printed map on the map table, the ruler of days, the subject's card and the keys

        void RouteMap(VisualElement body)
        {
            var a = TrackedAnomaly();
            if (a != null && roomAnomaly != a.Id) { roomAnomaly = a.Id; roomPick = -1; }
            var who = a != null ? Residents.Get(a.Subject) : null;
            int home = who != null ? Society.HomeOf(who.Id) : -1;

            var sheet = Add(body, "rmw-sheet");
            Tilt(sheet, -0.5f);
            var twin = new TwinView(ZoneMap.GridShapes, session.TensionStage,
                z => session.Anomalies.Count(x => x.Zone == z), session.ZoneOpen,
                z => Mathf.Clamp(Mathf.RoundToInt(session.ZonePop[z] / 160f), 3, 30),
                z => $"{Society.Zones[z].Name} · {Tension.StageNames[session.TensionStage(z)]} {session.ZoneTension[z]:0}");
            twin.Paper = true;
            twin.TensionOf = z => session.ZoneTension[z];
            twin.Iso = true;   // the printed isometric plan of the mock-up
            twin.AddToClassList("rmw-twin");
            twin.ZoneClicked += z =>
            {
                var there = AnomalyOrder.FirstOrDefault(x => x.Zone == z);
                if (there != null) { roomAnomaly = there.Id; roomPick = -1; }
                else { sim.ShowZone(z); subPage[Page.Watch] = 0; }
                sfx.Play(Cue.Select);
                RenderPage();
            };
            int predict = -1;
            if (a != null)
            {
                twin.RouteFrom = home >= 0 && home != a.Zone ? home : -1;
                twin.RouteTo = twin.RouteFrom >= 0 ? a.Zone : -1;
                // the forecast: spreading to the hottest neighbour once the district is past the spreading line, else a gathering here
                var near = Tension.Neighbors[a.Zone].Where(session.ZoneOpen).OrderByDescending(z => session.ZoneTension[z]).DefaultIfEmpty(-1).First();
                predict = session.ZoneTension[a.Zone] >= Tension.SpreadFrom && near >= 0 ? near : a.Zone;
                twin.Predict = predict;
                if (twin.RouteTo < 0 && predict != a.Zone) twin.RouteTo = a.Zone;
                var mix = Society.Zones.Select(z => z.Mix != null ? z.Mix[(int)a.Group] * z.Population : 0f).ToArray();
                float total = Math.Max(1f, mix.Sum());
                int stickers = Mathf.Clamp(a.People, 14, 48);
                twin.StickersOf = z => Mathf.RoundToInt(stickers * mix[z] / total);
            }
            sheet.Add(twin);
            Text(sheet, $"섹터 알파 · 지구 배치도 · 인쇄본 {session.Date:yyyy.MM}", "rm-l rmw-sheet-title").pickingMode = PickingMode.Ignore;
            Text(sheet, "N", "rm-l rmw-compass").pickingMode = PickingMode.Ignore;
            var scale = Add(sheet, "rmw-scale");
            scale.pickingMode = PickingMode.Ignore;
            Add(scale, "rmw-scale-bar");
            Text(scale, "500 m", "rm-l rmw-scale-t");
            if (a != null)
            {
                // photos pinned where they were taken, LEVIATHAN's note by the forecast ring
                twin.RegisterCallback<GeometryChangedEvent>(_ => PlaceSnaps(twin, a, who, home, predict));
            }

            Ruler(body, a);

            // right: the subject, how many share the complaint, the keys
            var col = Add(body, "rmw-mapcol");
            var c1 = Paper(col, "rmw-mapcard");
            Tilt(c1.parent, 0.8f);
            CardTitle(c1, "추적 대상");
            if (a == null)
            {
                Text(c1, "지금 추적할 이상 징후가 없습니다. 지도에서 지구를 누르면 그 지구의 카메라를 봅니다.", "rm-l rm-para");
            }
            else
            {
                var whoRow = Add(c1, "rmw-who");
                var f = Add(whoRow, "rmw-who-f");
                if (who != null) f.style.backgroundImage = Kit4("face_" + who.Id);
                else Crop(f, CamPrint(a.Zone), 0.42f, 0.35f, 2.6f);
                Tilt(f, -3f);
                var words = Add(whoRow, "rmw-who-w");
                Text(words, who != null ? who.Name : "신원 미확인 주민", "rm-l rmw-who-n");
                Text(words, who != null ? $"#{who.Id.ToUpperInvariant()} · {who.Age}세 · {who.Job}" : $"{Society.Get(a.Group).Name} 집단", "rm-l rmw-who-s");
                Text(words, $"이상 징후 · {Tension.KindName(a.Kind)} · D-{Math.Max(0, a.Expire - session.Day)}", "rm-l rmw-who-s rm-bad");
                if (who != null) Row(c1, "기분", $"{session.Mood(who):0}", session.Mood(who) < 40f ? "rm-bad" : "");
                Row(c1, "사는 곳", Society.Zones[home >= 0 ? home : a.Zone].Name);
                Row(c1, "포착", $"{Society.Zones[a.Zone].Name} · {a.Text}");

                var note = Add(col, "rm-ai-note rmw-mapnote");
                Text(note, "LEVIATHAN ▸ 이동 예측", "rm-l rm-ai-k");
                Text(note, predict == a.Zone ? $"{Society.Zones[a.Zone].Name}에서 모임 · 집회 참여 확률 {JoinChance(a)}%"
                    : $"{Society.Zones[predict].Name}(으)로 번질 수 있음 · 긴장도 {session.ZoneTension[predict]:0}", "rm-l rm-ai-v");

                var c2 = Paper(col, "rmw-mapcard");
                Tilt(c2.parent, -0.6f);
                CardTitle(c2, "같은 불만을 가진 주민");
                var big = Add(c2, "rmw-big-row");
                Text(big, $"{a.People}", "rm-l rmw-big");
                Text(big, $"'{a.Cause}'에 불만을 가진 주민입니다. 지도에 붉은 스티커로 붙였습니다.", "rm-l rmw-big-t");

                var c3 = Paper(col, "rmw-mapcard rmw-mapcard--keys");
                Tilt(c3.parent, 0.4f);
                CardTitle(c3, "대응");
                RoomResponses(c3, a, res =>
                {
                    Banner(BannerKind.Leviathan, "관찰 대응", Society.Zones[a.Zone].Name, res, 3.4f);
                    roomAnomaly = -1;
                    RenderPage();
                }, true);
            }
            ZeroRoom(body);
        }

        static void CardTitle(VisualElement card, string text)
        {
            var t = Add(card, "rmw-card-t");
            Text(t, text, "rm-l rmw-card-tt");
            Add(t, "rmw-card-line");
        }

        void PlaceSnaps(TwinView twin, Anomaly a, ResidentDef who, int home, int predict)
        {
            twin.Query(className: "rmw-snap").ForEach(e => e.RemoveFromHierarchy());
            twin.Query(className: "rmw-snapnote").ForEach(e => e.RemoveFromHierarchy());
            var r = twin.contentRect;
            if (r.width <= 0) return;
            Vector2 At(int z) => twin.ScreenOf(z);
            void Snap(Vector2 at, Texture2D tex, bool face, string cap, float tilt)
            {
                var s = Add(twin, "rmw-snap");
                s.pickingMode = PickingMode.Ignore;
                s.style.left = Mathf.Clamp(at.x, 8, r.width - 160); s.style.top = Mathf.Clamp(at.y, 8, r.height - 140);
                Tilt(s, tilt);
                var img = Add(s, "rmw-snap-img");
                if (face) img.style.backgroundImage = tex; else Crop(img, tex, 0.5f, 0.4f, 1.6f);
                Text(s, cap, "rm-l rmw-snap-t");
                Pin(s, 75, 0);
                ZeroRoom(s);
            }
            int from = who != null ? home : a.Zone;
            var p0 = At(a.Zone);
            Snap(p0 + new Vector2(-250f, -120f), who != null ? Kit4("face_" + who.Id) : CamPrint(a.Zone), who != null,
                $"{(who != null ? "#" + who.Id.ToUpperInvariant() : "신원 미확인")} · {AnomalyTime(a)}", -4f);
            var pp = At(predict);
            Snap(pp + new Vector2(80f, 30f), CamPrint(predict), false, $"CAM-{predict + 1:00} {ZoneShort(predict)}", 3f);
            if (who != null && from != a.Zone)
            {
                var h = Text(twin, "사는 곳", "rm-l rm-hand rmw-snapnote");
                var ph = At(from);
                h.style.left = ph.x + 12; h.style.top = ph.y - 34; h.style.color = (Color)new Color32(58, 58, 58, 255);
                h.pickingMode = PickingMode.Ignore;
            }
            var here = Text(twin, Tension.KindName(a.Kind), "rm-l rm-hand rmw-snapnote");
            here.style.left = p0.x + 14; here.style.top = p0.y - 32; here.style.color = InkRed;
            here.pickingMode = PickingMode.Ignore;
            var ai = Add(twin, "rm-ai-note rmw-snapnote");
            ai.pickingMode = PickingMode.Ignore;
            Text(ai, "LEVIATHAN ▸ 예측", "rm-l rm-ai-k");
            Text(ai, predict == a.Zone ? $"모임 · 참여 확률 {JoinChance(a)}%" : "긴장 확산", "rm-l rm-ai-v");
            ai.style.left = Mathf.Clamp(pp.x - 90f, 4, r.width - 220); ai.style.top = Mathf.Clamp(pp.y + 42f, 4, r.height - 60);
        }

        // the brass ruler under the map: a week back and three days ahead, what happened and what LEVIATHAN expects
        void Ruler(VisualElement body, Anomaly tracked)
        {
            var ruler = Add(body, "rmw-ruler");
            Add(ruler, "rmw-ticks").pickingMode = PickingMode.Ignore;
            const int back = 7, ahead = 3;
            float Pos(int day) => (day - (session.Day - back)) / (float)(back + ahead) * 100f;
            var days = Add(ruler, "rmw-days");
            for (int d = -back; d <= ahead; d++)
            {
                var date = OpsSession.Start.AddDays(session.Day + d);
                Text(days, $"{date.Month}/{date.Day}", "rm-l rmw-day");
            }
            var fut = Add(ruler, "rmw-fut");
            fut.style.left = Length.Percent(Pos(session.Day));
            var now = Add(ruler, "rmw-now");
            now.style.left = Length.Percent(Pos(session.Day));
            var nowl = Text(ruler, $"지금 · {session.Date:M월 d일} {ClockText()}", "rm-l rmw-nowl");
            nowl.style.left = Length.Percent(Pos(session.Day));

            var evs = new List<(int day, string text, Color color)>();
            foreach (var a in session.Anomalies)
                if (a.Day >= session.Day - back)
                    evs.Add((a.Day, $"{ZoneShort(a.Zone)} {Tension.KindName(a.Kind)}", tracked != null && a.Id == tracked.Id ? InkRed : InkBrown));
            for (int z = 0; z < Society.Zones.Count; z++)
            {
                var spark = session.SparkIn(z);
                if (spark != null && spark.DueDay <= session.Day + ahead)
                    evs.Add((spark.DueDay, $"예측: {OpsEvents.Get(spark.EventId)?.Title}", InkRed));
            }
            var crisis = session.NextCrisis;
            if (crisis != null && session.CrisisDay(crisis) <= session.Day + ahead)
                evs.Add((session.CrisisDay(crisis), $"예보: {crisis.Title}", InkRed));
            int lane = 0;
            foreach (var e in evs.OrderBy(e => e.day).Take(6))
            {
                var ev = Add(ruler, "rmw-ev");
                ev.style.left = Length.Percent(Mathf.Clamp(Pos(e.day), 2f, 96f));
                ev.style.top = 46 + (lane++ % 2) * 20;
                var dot = Add(ev, "rmw-ev-dot");
                dot.style.backgroundColor = e.color;
                Text(ev, e.text, "rm-l rmw-ev-t");
            }
            if (evs.Count == 0)
            {
                var ev = Add(ruler, "rmw-ev");
                ev.style.left = Length.Percent(30f);
                ev.style.top = 50;
                Text(ev, "이번 주에는 기록할 일이 없습니다", "rm-l rmw-ev-t");
            }
        }
    }
}

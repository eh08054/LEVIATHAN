using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The research page, fifth version (2026-12-18, the user's reference picture; mock-ups Tools/Mockups/04_research/hud2_research_v8..v10).
    // Left: the research running now (a ring with its icon, weeks left, the boost condition) and a summary. Centre:
    // raised branch tabs over a graph that shows only the chosen research and its neighbours (what it needs on the
    // left, what it opens on the right, its 택일 partner or same-tier sibling above or below), with arrows. Right: the
    // research's picture, name, the job it moves (업무 이관), 연구 효과 and what it opens, and below it the progress or the
    // start button. Translucent panels over a faint city picture. Art: Resources/UiKit3 (python Tools/Art/research_ui.py:
    // line icons per research, raised 9-slice pieces, the glow, the city). Styles: Pages.uss (rr-*). Keep the tut-*
    // names (OpsTutorial.cs).
    public partial class OpsScreen
    {
        static readonly Dictionary<Branch, Color> BranchTint = new Dictionary<Branch, Color>
        {
            [Branch.Education] = new Color32(255, 197, 102, 255),
            [Branch.Psychology] = new Color32(255, 107, 139, 255),
            [Branch.Technology] = new Color32(53, 201, 232, 255),
            [Branch.LifeScience] = new Color32(61, 220, 151, 255),
        };
        static readonly Dictionary<Branch, string> BranchIconName = new Dictionary<Branch, string>
        {
            [Branch.Education] = "edu", [Branch.Psychology] = "psy", [Branch.Technology] = "tech", [Branch.LifeScience] = "life",
        };

        static Texture2D Kit3(string name) => Resources.Load<Texture2D>("UiKit3/" + name);

        static VisualElement Icon3(VisualElement parent, string icon, string classes)
        {
            var e = Add(parent, "rr-ico " + classes);
            e.style.backgroundImage = Kit3("icons/" + icon);
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        // a panel with a light edge and two bright corner marks
        static VisualElement Panel3(VisualElement parent, string classes)
        {
            var p = Add(parent, "rr-panel " + classes);
            Add(p, "rr-corner rr-corner--tl").pickingMode = PickingMode.Ignore;
            Add(p, "rr-corner rr-corner--br").pickingMode = PickingMode.Ignore;
            return p;
        }

        static void Sec3(VisualElement parent, string icon, string title)
        {
            var s = Add(parent, "rr-sec");
            Icon3(s, icon, "rr-sec-ico");
            Text(s, title, "rr-sec-text");
        }

        int WeeksLeft => Mathf.CeilToInt(session.ResearchLeft / Math.Max(0.01f, session.ResearchSpeed) / 7f);

        void Research3(VisualElement body, VisualElement tools)
        {
            if (!subPage.ContainsKey(Page.Research) && session.CurrentResearch != null)
                subPage[Page.Research] = Array.IndexOf(Research.AllBranches, Research.Get(session.CurrentResearch).Branch);
            int tab = subPage.TryGetValue(Page.Research, out var t) ? t : 0;
            var branch = Research.AllBranches[Mathf.Clamp(tab, 0, Research.AllBranches.Length - 1)];
            var nodes = Research.In(branch).ToList();
            if (Research.Get(selectedResearch)?.Branch != branch)
                selectedResearch = (nodes.FirstOrDefault(r => session.CurrentResearch == r.Id) ?? nodes.FirstOrDefault(r => session.CanResearch(r.Id, out _))
                                    ?? nodes.LastOrDefault(r => session.HasResearch(r.Id)) ?? nodes[0]).Id;
            var selected = Research.Get(selectedResearch);

            body.AddToClassList("rr-body");
            var city = Add(body, "rr-city");
            city.style.backgroundImage = Kit3("city");
            city.pickingMode = PickingMode.Ignore;

            ResearchNow3(Panel3(body, "rr-left"));

            var mid = Add(body, "rr-mid");
            var tabs = Add(mid, "rr-tabs");
            for (int i = 0; i < Research.AllBranches.Length; i++)
            {
                int at = i; var b = Research.AllBranches[i];
                var tb = new Button(() => { subPage[Page.Research] = at; selectedResearch = null; sfx.Play(Cue.Tab); RenderPage(); });
                tb.AddToClassList("rr-tab");
                tb.name = "tut-branch-" + b;   // the tutorial points at it (OpsTutorial.cs)
                tb.EnableInClassList("rr-tab--on", b == branch);
                var ico = Icon3(tb, BranchIconName[b], "rr-tab-ico");
                ico.style.unityBackgroundImageTintColor = BranchTint[b];
                Text(tb, Research.BranchName(b), "rr-tab-name");
                var inB = Research.In(b).ToList();
                Text(tb, $"{inB.Count(r => session.HasResearch(r.Id))} / {inB.Count}", "rr-tab-count num");
                foreach (var child in tb.Children()) child.pickingMode = PickingMode.Ignore;
                tabs.Add(tb);
            }
            ResearchGraph3(Panel3(mid, "rr-graph"), nodes, selected);

            var right = Add(body, "rr-right");
            ResearchDetail3(Panel3(right, "rr-detail"), selected);
            ResearchFoot3(Panel3(right, "rr-foot"), selected);
        }

        // ------------------------------------------------------------------ left: what runs now

        void ResearchNow3(VisualElement left)
        {
            Sec3(left, "flask", "현재 연구 중");
            var cur = Research.Get(session.CurrentResearch);
            var ring = new ProgressRing(cur != null ? session.ResearchProgress : 0f);
            ring.AddToClassList("rr-ring");
            left.Add(ring);
            if (cur != null)
            {
                Icon3(ring, cur.Id, "rr-ring-ico");
                Text(ring, $"{session.ResearchProgress * 100f:0}%", "rr-ring-pct num");
                Text(left, cur.Name, "rr-now-name");
                var due = Add(left, "rr-due");
                Text(due, "예상 완료까지", "rr-due-label");
                Text(due, $"{WeeksLeft}주", "rr-due-value");

                var boost = ResearchBoosts.For(cur.Id);
                if (boost != null)
                {
                    var box = Add(left, "rr-boost");
                    var head = Add(box, "rr-boost-head");
                    Icon3(head, "bolt", "rr-boost-ico");
                    Text(head, "기간 단축 조건", "rr-boost-title");
                    float have = boost.Have(session);
                    bool applied = session.Boosted.Contains(cur.Id);
                    var row = Add(box, "rr-boost-row");
                    Text(row, boost.Text, "rr-boost-text");
                    Text(row, applied ? "적용됨" : $"{Math.Min(have, boost.Need):0} / {boost.Need:0}", "rr-boost-value num");
                    var track = Add(box, "rr-track");
                    Add(track, "rr-fill rr-fill--gold").style.width = Length.Percent(applied ? 100f : 100f * Mathf.Clamp01(have / Math.Max(0.01f, boost.Need)));
                }
            }
            else
            {
                Icon3(ring, "flask", "rr-ring-ico rr-ring-ico--idle");
                Text(ring, "대기", "rr-ring-pct");
                Text(left, "진행 중인 연구 없음", "rr-now-name");
                Text(left, "연구를 하나 골라 시작하십시오.", "rr-now-note");
            }

            var sum = Add(left, "rr-sum");
            Sec3(sum, "list", "연구 현황 요약");
            void Row(string icon, string label, string value, string cls = "")
            {
                var r = Add(sum, "rr-row");
                Icon3(r, icon, "rr-row-ico");
                Text(r, label, "rr-row-label");
                Text(r, value, "rr-row-value num " + cls);
            }
            Row("hand", "맡은 업무", $"{session.Done.Count(id => id != Research.StopNode)} / {Research.All.Count}");
            float speed = session.ResearchSpeed;
            Row("speed", "연구 속도", speed >= 1f ? $"+{(speed - 1f) * 100f:0}%" : $"−{(1f - speed) * 100f:0}%", speed > 1.005f ? "rr-good" : "");
            Row("info", "정보", $"{session.Info:0}");
            Row("power", "행정력", $"{session.Energy:0}");
        }

        // ------------------------------------------------------------------ centre: the chosen research and its neighbours

        enum Spot { Centre, Before, After, Above, Below }

        void ResearchGraph3(VisualElement graph, List<ResearchDef> nodes, ResearchDef sel)
        {
            var grid = Add(graph, "rr-fill-all");
            grid.pickingMode = PickingMode.Ignore;
            grid.generateVisualContent += ctx => DrawGrid3(ctx, grid.contentRect);

            // tier steps
            var steps = Add(graph, "rr-steps");
            for (int tier = 1; tier <= Research.Tiers; tier++)
            {
                if (tier > 1) Add(steps, "rr-step-dash");
                bool any = nodes.Any(n => n.Tier == tier && session.HasResearch(n.Id));
                var st = Add(steps, "rr-step");
                st.EnableInClassList("rr-step--done", any);
                st.EnableInClassList("rr-step--on", tier == sel.Tier);
                if (tier != sel.Tier) Icon3(st, any ? "check" : "lock", "rr-step-ico");
                bool pair = nodes.Any(n => n.Tier == tier && n.IsDoctrine);
                Text(st, $"{tier}단계" + (pair ? " · 택일" : ""), "rr-step-text");
            }
            Text(graph, "앞선 연구", "rr-col rr-col--l");
            Text(graph, "다음 연구", "rr-col rr-col--r");

            // places: (def, x %, y %, spot)
            var places = new List<(ResearchDef def, float x, float y, Spot spot)> { (sel, 50f, 54f, Spot.Centre) };
            float[] Spread(int n) => n <= 1 ? new[] { 54f } : n == 2 ? new[] { 34f, 74f } : new[] { 26f, 54f, 82f };
            var before = sel.After.Select(Research.Get).OrderBy(d => d.Lane).ToList();
            var ys = Spread(before.Count);
            for (int i = 0; i < before.Count; i++) places.Add((before[i], 17f, ys[i], Spot.Before));
            var after = nodes.Where(n => n.After.Contains(sel.Id)).OrderBy(d => d.Lane).ToList();
            ys = Spread(after.Count);
            for (int i = 0; i < after.Count; i++) places.Add((after[i], 83f, ys[i], Spot.After));
            foreach (var other in nodes.Where(n => n.Tier == sel.Tier && n.Id != sel.Id))
                places.Add((other, 50f, other.Lane < sel.Lane ? 20f : 88f, other.Lane < sel.Lane ? Spot.Above : Spot.Below));

            var lines = Add(graph, "rr-fill-all");
            lines.pickingMode = PickingMode.Ignore;
            lines.generateVisualContent += ctx => DrawLinks3(ctx, lines.contentRect, places, sel);

            foreach (var pl in places)
            {
                if (pl.spot == Spot.Centre)
                {
                    var glow = Add(graph, "rr-glow");
                    glow.pickingMode = PickingMode.Ignore;
                    glow.style.left = Length.Percent(pl.x); glow.style.top = Length.Percent(pl.y);
                    glow.style.backgroundImage = Kit3("glow");
                }
                graph.Add(ResearchNode3(pl.def, pl.spot == Spot.Centre, pl.x, pl.y));
            }
            if (sel.IsDoctrine)
            {
                var partner = places.FirstOrDefault(p => p.def.Id == sel.Excludes);
                if (partner.def != null)
                {
                    var tag = Add(graph, "rr-pair");
                    Icon3(tag, "fork", "rr-pair-ico");
                    Text(tag, "택일", "rr-pair-text");
                    tag.style.left = Length.Percent(50f);
                    tag.style.top = Length.Percent((54f + partner.y) / 2f);
                    tag.pickingMode = PickingMode.Ignore;
                }
            }
        }

        VisualElement ResearchNode3(ResearchDef def, bool centre, float x, float y)
        {
            bool done = session.HasResearch(def.Id), running = session.CurrentResearch == def.Id, forsaken = session.IsForsaken(def);
            bool open = !done && !running && !forsaken && session.CanResearch(def.Id, out _);
            bool ready = def.After.Length == 0 || def.After.Any(session.HasResearch);
            var d = def;
            var card = new Button(() => { selectedResearch = d.Id; sfx.Play(Cue.Tab); RenderPage(); });
            card.AddToClassList("rr-node");
            card.name = "tut-res-" + def.Id;
            card.EnableInClassList("rr-node--sel", centre);
            card.EnableInClassList("rr-node--done", done);
            card.EnableInClassList("rr-node--now", running);
            card.EnableInClassList("rr-node--open", open);
            card.EnableInClassList("rr-node--off", forsaken);
            card.EnableInClassList("rr-node--lock", !done && !running && !open && !forsaken);
            card.style.left = Length.Percent(x);
            card.style.top = Length.Percent(y);

            var tile = Add(card, "rr-tile");
            bool locked = !centre && !done && !running && !open && !forsaken && !ready;   // the chosen one always shows its own icon
            Icon3(tile, locked ? "lock" : def.Id, "rr-tile-ico");
            if (done)
            {
                var badge = Add(tile, "rr-badge");
                Icon3(badge, "check", "rr-badge-ico");
            }
            var words = Add(card, "rr-node-words");
            Text(words, def.Name, "rr-node-name");
            string state = done ? "완료" : running ? $"연구 중 · {session.ResearchProgress * 100f:0}%" : forsaken ? "선택하지 않음"
                : !ready ? "선행 연구 필요" : session.Info < def.Info ? "정보 부족" : session.Energy < def.Energy ? "행정력 부족" : "연구 가능";
            Text(words, state, "rr-node-state");
            card.Query<VisualElement>().ForEach(e => { if (e != card) e.pickingMode = PickingMode.Ignore; });
            return card;
        }

        static void DrawGrid3(MeshGenerationContext ctx, Rect r)
        {
            var p = ctx.painter2D;
            p.strokeColor = Palette.Room ? new Color(Palette.Track.r, Palette.Track.g, Palette.Track.b, 0.07f) : new Color(0.31f, 0.67f, 0.94f, 0.06f);
            p.lineWidth = 1f;
            for (float x = 40f; x < r.width; x += 40f) { p.BeginPath(); p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, r.height)); p.Stroke(); }
            for (float y = 40f; y < r.height; y += 40f) { p.BeginPath(); p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(r.width, y)); p.Stroke(); }
        }

        const float NodeHalf = 120f, CentreHalf = 150f, NodeHalfH = 38f, CentreHalfH = 48f;

        void DrawLinks3(MeshGenerationContext ctx, Rect r, List<(ResearchDef def, float x, float y, Spot spot)> places, ResearchDef sel)
        {
            var p = ctx.painter2D;
            Vector2 At(float x, float y) => new Vector2(r.width * x / 100f, r.height * y / 100f);
            var centre = places[0];
            var c = At(centre.x, centre.y);
            Color bright = Palette.Arc(new Color32(53, 201, 232, 255));
            var calm = Palette.Icon(new Color(0.55f, 0.75f, 0.95f, 0.75f));
            var dead = Palette.Arc(new Color(0.95f, 0.43f, 0.47f, 0.45f));
            var gold = Palette.Arc(new Color32(242, 182, 93, 255));
            foreach (var pl in places)
            {
                var at = At(pl.x, pl.y);
                switch (pl.spot)
                {
                    case Spot.Before:
                    {
                        var a = at + new Vector2(NodeHalf, 0); var b = c - new Vector2(CentreHalf, 0);
                        bool off = session.IsForsaken(pl.def);
                        Elbow(p, a, b, off ? dead : session.HasResearch(pl.def.Id) ? bright : calm, off ? 1.5f : 2f, off);
                        break;
                    }
                    case Spot.After:
                    {
                        var a = c + new Vector2(CentreHalf, 0); var b = at - new Vector2(NodeHalf, 0);
                        Elbow(p, a, b, session.IsForsaken(pl.def) ? dead : calm, 2f, session.IsForsaken(pl.def));
                        break;
                    }
                    case Spot.Above:
                    case Spot.Below:
                    {
                        bool up = pl.spot == Spot.Above;
                        if (sel.IsDoctrine && pl.def.Id == sel.Excludes)
                        {
                            var a = c + new Vector2(0, up ? -CentreHalfH : CentreHalfH);
                            var b = at + new Vector2(0, up ? NodeHalfH : -NodeHalfH);
                            Dashed(p, a, b, gold, 1.5f);
                        }
                        else
                        {
                            // a same-tier sibling: from its own prerequisite on the left, when that is shown
                            var from = places.FirstOrDefault(q => q.spot == Spot.Before && pl.def.After.Contains(q.def.Id));
                            if (from.def != null)
                            {
                                var a = At(from.x, from.y) + new Vector2(NodeHalf, 0);
                                var b = at - new Vector2(NodeHalf, 0);
                                float mx = (a.x + (c.x - CentreHalf)) / 2f - 12f;
                                Poly(p, new[] { a, new Vector2(mx, a.y), new Vector2(mx, b.y), b }, calm, 1.5f, false);
                                Arrow(p, b, new Vector2(1, 0), calm);
                            }
                        }
                        break;
                    }
                }
            }
        }

        static void Elbow(Painter2D p, Vector2 a, Vector2 b, Color color, float width, bool dashed)
        {
            float mx = (a.x + b.x) / 2f;
            var pts = Mathf.Abs(a.y - b.y) < 1f ? new[] { a, b } : new[] { a, new Vector2(mx, a.y), new Vector2(mx, b.y), b };
            Poly(p, pts, color, width, dashed);
            Arrow(p, b, new Vector2(1, 0), color);
        }

        static void Poly(Painter2D p, Vector2[] pts, Color color, float width, bool dashed)
        {
            if (dashed)
            {
                for (int i = 1; i < pts.Length; i++) Dashed(p, pts[i - 1], pts[i], color, width);
                return;
            }
            p.strokeColor = color; p.lineWidth = width; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Butt;
            p.BeginPath(); p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            p.Stroke();
        }

        static void Dashed(Painter2D p, Vector2 a, Vector2 b, Color color, float width)
        {
            p.strokeColor = color; p.lineWidth = width; p.lineCap = LineCap.Butt;
            float len = (b - a).magnitude;
            var dir = (b - a) / Math.Max(0.01f, len);
            for (float s = 0; s < len; s += 10f)
            {
                p.BeginPath(); p.MoveTo(a + dir * s); p.LineTo(a + dir * Math.Min(len, s + 5f)); p.Stroke();
            }
        }

        static void Arrow(Painter2D p, Vector2 tip, Vector2 dir, Color color)
        {
            var side = new Vector2(-dir.y, dir.x);
            p.fillColor = color;
            p.BeginPath(); p.MoveTo(tip); p.LineTo(tip - dir * 9f + side * 5f); p.LineTo(tip - dir * 9f - side * 5f); p.ClosePath(); p.Fill();
        }

        // ------------------------------------------------------------------ right: the chosen research

        // Numbers: the charter readings it moves and what it adds each week.
        List<(string title, string value, bool good)> EffectsOf(ResearchDef def)
        {
            var list = new List<(string, string, bool)>();
            if (!session.HasResearch(def.Id))
            {
                var fx = CharterFx("r:" + def.Id, s => s.Done.Add(def.Id));
                var moves = CharterDials.Select(c => (name: CharterInfo.Name(c.clause), v: fx[(int)c.clause], good: fx[(int)c.clause] > 0))
                    .Concat(new[] { (name: "자율성(실질)", v: fx[CharterInfo.Count], good: IsGood(Sector.Ops.Index.AutonomyReal, fx[CharterInfo.Count])) })
                    .Where(m => Math.Abs(m.v) >= 0.5f).OrderByDescending(m => Math.Abs(m.v)).Take(3);
                foreach (var m in moves)
                    list.Add(($"{m.name} ({FxWeeks}주 뒤)", (m.v > 0 ? "+" : "−") + $"{Math.Abs(m.v):0}", m.good));
            }
            if (def.PowerBoost > 0) list.Add(("매주 들어오는 행정력", $"+{def.PowerBoost:0}", true));
            if (def.InfoBoost > 0) list.Add(("매주 얻는 정보", $"+{def.InfoBoost:0}", true));
            if (def.UpkeepCut > 0) list.Add(("모든 정책의 유지비", $"−{def.UpkeepCut * 100f:0}%", true));
            return list;
        }

        // What it opens: policies, event choices, a district, a statement at the hearing, the next research.
        List<(string icon, string title, string note)> UnlocksOf(ResearchDef def)
        {
            var list = new List<(string, string, string)>();
            foreach (var p in Research.Unlocks(def.Id))
                list.Add(("policy", $"정책 '{p.Name}'", "선택할 수 있게 됩니다"));
            int events = OpsEvents.All.Count(e => e.Options.Any(o => o.Requires == def.Id));
            if (events > 0) list.Add(("event", $"사건 선택지 {events}개", "사건에서 새 선택지를 고를 수 있습니다"));
            if (def.Id == "life_gene") list.Add(("map", "유전 설계 지구", "운영할 수 있게 됩니다"));
            if (Research.TakeoverNodes.Contains(def.Id)) list.Add(("scale", "2075년 권한 심사", "장악 조건 중 하나"));
            if (def.Id == Research.StopNode) list.Add(("scale", "2075년 권한 심사", "새 진술을 할 수 있습니다"));
            var next = Research.All.Where(n => n.After.Contains(def.Id)).ToList();
            if (next.Count > 0)
                list.Add(("fork", "다음 연구: " + string.Join(next.All(n => n.IsDoctrine) ? " 또는 " : ", ", next.Select(n => n.Name)),
                          next.All(n => n.IsDoctrine) ? $"{next[0].Tier}단계 · 택일" : $"{next[0].Tier}단계"));
            return list;
        }

        void ResearchDetail3(VisualElement panel, ResearchDef def)
        {
            bool done = session.HasResearch(def.Id);
            var pic = Add(panel, "rr-pic");
            pic.style.backgroundImage = PixelArt.Load(BranchArt(def.Branch));
            Add(pic, "rr-pic-fade");

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("rr-scroll");
            panel.Add(scroll);
            var inner = Add(scroll, "rr-detail-in");

            var title = Add(inner, "rr-title-row");
            Text(title, def.Name, "rr-title");
            Text(title, $"{Research.BranchName(def.Branch)} · {def.Tier}단계" + (def.IsDoctrine ? " · 택일" : ""), "rr-kicker");
            Add(inner, "rr-rule");
            Text(inner, def.Description, "rr-desc");

            // the job that moves
            bool back = def.Id == Research.StopNode;
            Sec3(inner, "hand", back ? "업무 반환" : "업무 이관");
            var move = Add(inner, "rr-move");
            var who = Add(move, "rr-who" + (back ? " rr-who--ai" : ""));
            Icon3(who, back ? "eye" : "person", "rr-who-ico");
            Text(who, back ? "리바이어던" : "인간 관리자", "rr-who-text");
            Icon3(move, "arrow", "rr-move-arrow");
            var to = Add(move, "rr-who" + (back ? "" : " rr-who--ai"));
            Icon3(to, back ? "person" : "eye", "rr-who-ico");
            Text(to, back ? "인간 관리자" : "리바이어던", "rr-who-text");
            Text(inner, (done ? "맡은 업무: " : "맡게 될 업무: ") + def.Concept, "rr-duty");

            var effects = EffectsOf(def);
            if (effects.Count > 0)
            {
                Sec3(inner, "chart", "연구 효과");
                foreach (var (name, value, good) in effects)
                {
                    var row = Add(inner, "rr-fx");
                    Add(row, "rr-dot");
                    Text(row, name, "rr-fx-name");
                    Text(row, value, "rr-fx-value num" + (value.StartsWith("+") || value.StartsWith("−") ? (good ? " rr-good" : " rr-bad") : ""));
                }
            }

            var unlocks = UnlocksOf(def);
            if (unlocks.Count > 0)
            {
                Sec3(inner, "unlock", "연구 완료 시 해금되는 작업");
                foreach (var (icon, name, note) in unlocks)
                {
                    var row = Add(inner, "rr-un");
                    var box = Add(row, "rr-un-box");
                    Icon3(box, icon, "rr-un-ico");
                    var words = Add(row, "rr-un-words");
                    Text(words, name, "rr-un-name");
                    Text(words, note, "rr-un-note");
                }
            }

            if (def.IsDoctrine)
            {
                var other = Research.Get(def.Excludes);
                Sec3(inner, "fork", "택일");
                Text(inner, $"{other.Name}{Josa.Gwa(other.Name)} 함께 연구할 수 없습니다. 하나를 고르면 다른 하나는 연구할 수 없습니다.", "rr-desc");
            }
        }

        void ResearchFoot3(VisualElement foot, ResearchDef def)
        {
            bool done = session.HasResearch(def.Id), running = session.CurrentResearch == def.Id;
            var head = Add(foot, "rr-foot-head");
            if (running)
            {
                Icon3(head, "clock", "rr-foot-ico");
                Text(head, "연구 진행 중", "rr-foot-title");
                Text(foot, $"{WeeksLeft}주 후 완료 예정", "rr-foot-note");
                var track = Add(foot, "rr-track rr-track--big");
                Add(track, "rr-fill").style.width = Length.Percent(session.ResearchProgress * 100f);
            }
            else if (done)
            {
                Icon3(head, "check", "rr-foot-ico rr-foot-ico--done");
                Text(head, "연구 완료", "rr-foot-title");
                Text(foot, def.Id == Research.StopNode ? "이 업무는 이제 사람이 맡습니다." : "이 업무는 이제 리바이어던이 맡습니다.", "rr-foot-note");
            }
            else if (session.CanResearch(def.Id, out var reason))
            {
                bool met = session.BoostMet(def.Id);
                int weeks = met ? Mathf.CeilToInt(def.Weeks * (1f - OpsTuning.ResearchBoost)) : def.Weeks;
                var cost = Add(head, "rr-cost");
                void Cost(string icon, string value) { var c = Add(cost, "rr-cost-item"); Icon3(c, icon, "rr-cost-ico"); Text(c, value, "rr-cost-text num"); }
                Cost("info", $"{def.Info:0}");
                Cost("power", $"{def.Energy:0}");
                Cost("clock", met ? $"{def.Weeks}→{weeks}주" : $"{def.Weeks}주");
                var go = MakeButton(foot, def.IsDoctrine ? "이 연구를 선택합니다" : "연구 시작", () =>
                {
                    session.StartResearch(def.Id); sfx.Play(Cue.Assign);
                    Banner(BannerKind.Leviathan, def.IsDoctrine ? "연구 선택" : "연구 시작", def.Name, "맡게 될 업무: " + def.Concept, 2.6f);
                    Refresh(); RenderPage();
                }, "rr-btn rr-btn--pri");
                go.name = "tut-research";
            }
            else
            {
                Icon3(head, "lock", "rr-foot-ico rr-foot-ico--off");
                Text(head, "시작할 수 없음", "rr-foot-title");
                Text(foot, reason, "rr-foot-note");
            }
        }
    }

    // A ring that fills clockwise from the top.
    public class ProgressRing : VisualElement
    {
        readonly float value;
        public ProgressRing(float value) { this.value = Mathf.Clamp01(value); generateVisualContent += Draw; }
        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 0) return;
            var p = ctx.painter2D;
            float rad = Mathf.Min(r.width, r.height) / 2f - 6f;
            var c = r.center;
            p.lineWidth = 8f; p.lineCap = LineCap.Round;
            p.strokeColor = Palette.Room ? (Color)new Color32(52, 44, 32, 255) : new Color32(34, 56, 90, 255);
            p.BeginPath(); p.Arc(c, rad, 0f, 360f); p.Stroke();
            if (value > 0.001f)
            {
                p.strokeColor = Palette.Arc(new Color32(53, 201, 232, 255));
                p.BeginPath(); p.Arc(c, rad, -90f, -90f + 360f * value); p.Stroke();
            }
        }
    }
}

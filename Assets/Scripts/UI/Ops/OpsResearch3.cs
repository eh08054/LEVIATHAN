using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The research page, fourth version (2026-12-18, after Tools/Art/proto/research_mock_v4.html; the third version
    // was too busy: a picture behind the tree, glowing and flowing links, four lines of text on every token and curves
    // down to effect chips). Now: plain branch cards with progress, the tree on a plain panel (tier header, doctrine
    // tiers as a faint column with '또는' between the pair), each research a small card with its name and one state
    // word, thin links where only the chosen research's links are lit, and everything else about the chosen research
    // (the job handed over, what finishing it does, the boost condition, the doctrine choice, cost and start) in the
    // side panel. Styles: Pages.uss (rs-*). Keep the tut-* names (OpsTutorial.cs).
    public partial class OpsScreen
    {
        static readonly Dictionary<Branch, Color> BranchTint = new Dictionary<Branch, Color>
        {
            [Branch.Education] = new Color32(255, 197, 102, 255),
            [Branch.Psychology] = new Color32(255, 107, 139, 255),
            [Branch.Technology] = new Color32(53, 201, 232, 255),
            [Branch.LifeScience] = new Color32(61, 220, 151, 255),
        };

        [NonSerialized] string sealedJust;   // the doctrine closed by the last choice: the tree shakes once on the next render

        void Research3(VisualElement body, VisualElement tools)
        {
            Pill(tools, IconKind.Data, $"정보 {session.Info:0}");
            Pill(tools, IconKind.Bolt, $"행정력 {session.Energy:0}");
            Pill(tools, IconKind.Research, $"넘겨받은 일 {session.Done.Count(id => id != Research.StopNode)}/{Research.All.Count}");
            if (!subPage.ContainsKey(Page.Research) && session.CurrentResearch != null)
                subPage[Page.Research] = Array.IndexOf(Research.AllBranches, Research.Get(session.CurrentResearch).Branch);
            int tab = subPage.TryGetValue(Page.Research, out var t) ? t : 0;
            var branch = Research.AllBranches[Mathf.Clamp(tab, 0, Research.AllBranches.Length - 1)];

            // branch cards: name, progress and a thin bar in the branch's colour
            var rail = Add(body, "rs-rail");
            for (int i = 0; i < Research.AllBranches.Length; i++)
            {
                int at = i; var b = Research.AllBranches[i];
                var card = new Button(() => { subPage[Page.Research] = at; selectedResearch = null; sfx.Play(Cue.Click); RenderPage(); });
                card.AddToClassList("rs-branch");
                card.name = "tut-branch-" + b;   // the tutorial points at it (OpsTutorial.cs)
                card.EnableInClassList("rs-branch--on", b == branch);
                var mark = Add(card, "rs-branch-bar");
                mark.style.backgroundColor = BranchTint[b];
                Text(card, Research.BranchName(b), "rs-branch-name");
                var inBranch = Research.In(b).ToList();
                int doneCount = inBranch.Count(r => session.HasResearch(r.Id));
                bool runningHere = inBranch.Any(r => session.CurrentResearch == r.Id);
                Text(card, (runningHere ? "연구 중 1 · " : "") + $"완료 {doneCount} / {inBranch.Count}", "rs-branch-count");
                var track = Add(card, "rs-branch-track");
                var fill = Add(track, "rs-branch-fill");
                fill.style.width = Length.Percent(100f * doneCount / Math.Max(1, inBranch.Count));
                fill.style.backgroundColor = BranchTint[b];
                foreach (var child in card.Children()) child.pickingMode = PickingMode.Ignore;
                rail.Add(card);
            }

            var nodes = Research.In(branch).ToList();
            if (Research.Get(selectedResearch)?.Branch != branch)
                selectedResearch = (nodes.FirstOrDefault(r => session.CurrentResearch == r.Id) ?? nodes.FirstOrDefault(r => session.CanResearch(r.Id, out _))
                                    ?? nodes.LastOrDefault(r => session.HasResearch(r.Id)) ?? nodes[0]).Id;
            var selected = Research.Get(selectedResearch);

            // the tree on a plain panel: doctrine tiers get a faint column, the header names every tier
            var tree = Add(body, "rs-tree");
            var doctrineTiers = Enumerable.Range(1, Research.Tiers).Where(tier => nodes.Any(n => n.Tier == tier && n.IsDoctrine)).ToList();
            foreach (int tier in doctrineTiers)
            {
                var band = Add(tree, "rs-colband");
                band.style.left = Length.Percent(TierX(tier) - TierW / 2f);
                band.style.width = Length.Percent(TierW);
            }
            var head = Add(tree, "rs-tiers");
            for (int tier = 1; tier <= Research.Tiers; tier++)
            {
                var cell = Add(head, "rs-tier");
                Text(cell, $"{tier}단계", "rs-tier-num");
                if (doctrineTiers.Contains(tier)) Text(cell, "교리 · 둘 중 하나", "rs-tier-doc");
            }

            var lines = new VisualElement { pickingMode = PickingMode.Ignore };
            lines.AddToClassList("rs-lines");
            lines.generateVisualContent += ctx => DrawResearchLines(ctx, lines.contentRect, nodes, selected);
            tree.Add(lines);

            foreach (var def in nodes)
            {
                var d = def;
                bool done = session.HasResearch(def.Id), running = session.CurrentResearch == def.Id, forsaken = session.IsForsaken(def);
                bool open = !done && !running && !forsaken && session.CanResearch(def.Id, out _);
                bool ready = def.After.Length == 0 || def.After.Any(session.HasResearch);
                var card = new Button(() => { selectedResearch = d.Id; sfx.Play(Cue.Select); RenderPage(); });
                card.AddToClassList("rs-node");
                card.name = "tut-res-" + def.Id;
                card.EnableInClassList("rs-node--sel", def.Id == selectedResearch);
                card.EnableInClassList("rs-node--done", done);
                card.EnableInClassList("rs-node--now", running);
                card.EnableInClassList("rs-node--open", open);
                card.EnableInClassList("rs-node--lock", !done && !running && !open);
                card.style.left = Length.Percent(TierX(def.Tier));
                card.style.top = Length.Percent(LaneY(def.Lane));
                var state = done ? HexState.Done : running ? HexState.Now : forsaken ? HexState.Closed : open ? HexState.Open : HexState.Locked;
                var hex = new HexToken(state, BranchIcons[branch]);
                hex.AddToClassList("rs-hex");
                card.Add(hex);
                var words = Add(card, "rs-node-words");
                Text(words, def.Name, "rs-node-name");
                string stateText = done ? "완료" : running ? $"연구 중 {session.ResearchProgress * 100f:0}%" : forsaken ? "연구 불가"
                    : !ready ? "선행 연구 필요" : session.Info < def.Info ? "정보 부족" : session.Energy < def.Energy ? "행정력 부족" : "연구 가능";
                Text(words, stateText, "rs-node-state");
                foreach (var child in card.Children()) child.pickingMode = PickingMode.Ignore;
                words.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
                tree.Add(card);
            }
            foreach (int tier in doctrineTiers)
            {
                var or = Text(tree, "또는", "rs-or");
                or.style.left = Length.Percent(TierX(tier));
                or.style.top = Length.Percent(LaneY(0));
            }

            if (sealedJust != null)
            {
                sealedJust = null;
                ShakeTree(tree);
            }

            ResearchSide3(Add(body, "rs-side"), selected);
        }

        // Tier columns are TierW wide (percent of the tree); lanes -1/0/1 sit under the tier header.
        const float TierW = 20f;
        static float TierX(int tier) => TierW / 2f + (tier - 1) * TierW;
        static float LaneY(int lane) => 52f + lane * 28f;
        const float NodeHalfW = 98f;   // half of .rs-node's width, where the links meet a card

        void ShakeTree(VisualElement tree)
        {
            float[] xs = { -6, 5, -4, 3, -1, 0 };
            for (int i = 0; i < xs.Length; i++)
            {
                float x = xs[i];
                tree.schedule.Execute(() => tree.style.translate = new Translate(x, 0)).StartingIn(120 + i * 45);
            }
        }

        // What finishing a research does, for the side panel: the charter readings it moves, what it adds, and the
        // places in the story that read it.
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
            foreach (var p in Research.Unlocks(def.Id))
                list.Add(($"정책 '{p.Name}'", "선택할 수 있음", true));
            int events = OpsEvents.All.Count(e => e.Options.Any(o => o.Requires == def.Id));
            if (events > 0) list.Add(($"사건 {events}건", "새 선택지가 생김", true));
            if (def.Id == "life_gene") list.Add(("유전 설계 지구", "운영할 수 있음", true));
            if (Research.TakeoverNodes.Contains(def.Id)) list.Add(("2075년 권한 심사", "장악 조건 중 하나", true));
            if (def.Id == Research.StopNode) list.Add(("2075년 권한 심사", "새 진술을 할 수 있음", true));
            return list;
        }

        // Thin links between cards. Only the chosen research's own links (from its prerequisites, to what follows it)
        // are lit; finished paths are a muted gold, a doctrine's closed side a faint red, the rest the panel's line.
        void DrawResearchLines(MeshGenerationContext ctx, Rect rect, List<ResearchDef> nodes, ResearchDef selected)
        {
            var p = ctx.painter2D;
            Vector2 At(float xp, float yp) => new Vector2(rect.width * xp / 100f, rect.height * yp / 100f);
            var hot = new Color32(53, 201, 232, 255);
            var gold = new Color32(201, 163, 94, 255);
            var dead = new Color(0.93f, 0.35f, 0.35f, 0.3f);
            var plain = new Color32(46, 74, 110, 255);
            foreach (var def in nodes)
                foreach (var a in def.After)
                {
                    var from = Research.Get(a);
                    var p0 = At(TierX(from.Tier), LaneY(from.Lane)) + new Vector2(NodeHalfW, 0);
                    var p3 = At(TierX(def.Tier), LaneY(def.Lane)) - new Vector2(NodeHalfW, 0);
                    float mx = (p0.x + p3.x) / 2f;
                    var pts = Mathf.Abs(p0.y - p3.y) < 1f ? new[] { p0, p3 } : new[] { p0, new Vector2(mx, p0.y), new Vector2(mx, p3.y), p3 };
                    bool lit = a == selected.Id || def.Id == selected.Id;
                    bool walked = session.HasResearch(a) && (session.HasResearch(def.Id) || session.CurrentResearch == def.Id);
                    Color c = lit ? (Color)hot : session.IsForsaken(def) ? dead : walked ? (Color)gold : (Color)plain;
                    Stroke(p, pts, c, lit ? 2f : 1.5f);
                }
        }

        static void Stroke(Painter2D p, Vector2[] pts, Color color, float width)
        {
            p.strokeColor = color; p.lineWidth = width; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++)
            {
                if (i < pts.Length - 1)
                {
                    float r = Mathf.Min(8f, (pts[i] - pts[i - 1]).magnitude / 2f, (pts[i + 1] - pts[i]).magnitude / 2f);
                    p.ArcTo(pts[i], pts[i + 1], r);
                }
                else p.LineTo(pts[i]);
            }
            p.Stroke();
        }

        void ResearchSide3(VisualElement side, ResearchDef def)
        {
            bool done = session.HasResearch(def.Id), running = session.CurrentResearch == def.Id, forsaken = session.IsForsaken(def);
            var inner = Add(side, "rs-side-in");
            Text(inner, $"{Research.BranchName(def.Branch)} · {def.Tier}단계" + (def.IsDoctrine ? " · 교리" : ""), "rs-kicker");
            Text(inner, def.Name, "rs-side-title");
            if (running)
            {
                var row = Add(inner, "rs-state");
                Text(row, $"연구 중 {session.ResearchProgress * 100f:0}%", "rs-state-text");
                var track = Add(row, "rs-state-track");
                Add(track, "rs-state-fill").style.width = Length.Percent(session.ResearchProgress * 100f);
            }
            else
            {
                bool can = session.CanResearch(def.Id, out _);
                Text(inner, done ? "완료" : forsaken ? "연구 불가 · 다른 쪽 교리를 택했습니다" : can ? "연구 가능" : "아직 시작할 수 없음",
                    "rs-state-text" + (done ? " rs-state-text--done" : forsaken ? " rs-state-text--off" : can ? " rs-state-text--open" : " rs-state-text--wait"));
            }

            // the job handed over
            bool back = def.Id == Research.StopNode;
            var hand = Add(inner, "rs-hand");
            Text(hand, back ? "사람에게 돌려주는 일" : "리바이어던이 넘겨받는 일", "rs-hand-kind");
            Text(hand, def.Concept, "rs-hand-duty");
            Text(hand, back ? (done ? "이제 인간 관리자가 맡고 있습니다." : "지금은 리바이어던이 맡고 있습니다.")
                            : (done ? "이제 리바이어던이 맡고 있습니다." : "지금은 인간 관리자가 맡고 있습니다."), "rs-hand-note");

            Text(inner, def.Description, "rs-desc");

            var effects = EffectsOf(def);
            if (effects.Count > 0)
            {
                Text(inner, done ? "이 연구의 효과" : "연구를 마치면", "rs-sec");
                foreach (var (title, value, good) in effects)
                {
                    var row = Add(inner, "rs-fx");
                    Text(row, title, "rs-fx-title");
                    Text(row, value, "rs-fx-value" + (value.StartsWith("+") || value.StartsWith("−") ? (good ? " rs-fx-value--good" : " rs-fx-value--bad") : ""));
                }
            }

            var boost = ResearchBoosts.For(def.Id);
            if (!done && !forsaken && boost != null)
            {
                var box = Add(inner, "rs-boost");
                Text(box, "기간 단축 조건", "rs-boost-title");
                var row = Add(box, "rs-boost-row");
                Text(row, boost.Text, "rs-boost-text");
                float have = boost.Have(session);
                bool met = have >= boost.Need;
                var v = Text(row, session.Boosted.Contains(def.Id) ? "적용됨" : met ? "달성" : $"{have:0} / {boost.Need:0}", "rs-boost-value num");
                v.EnableInClassList("rs-boost-value--met", met || session.Boosted.Contains(def.Id));
                string cut = $"{OpsTuning.ResearchBoost * 100f:0}%";
                string note = session.Boosted.Contains(def.Id) ? $"연구 기간이 {cut} 줄었습니다."
                    : running ? $"조건을 채우면 남은 연구 기간이 {cut} 줄어듭니다."
                    : met ? $"조건을 채웠습니다. 지금 시작하면 연구 기간이 처음부터 {cut} 짧습니다."
                    : $"조건을 채우면 남은 연구 기간이 {cut} 줄어듭니다. 시작한 뒤에 채워도 됩니다.";
                Text(box, note, "rs-boost-note");
            }

            if (def.IsDoctrine)
            {
                var other = Research.Get(def.Excludes);
                Text(inner, "교리: 둘 중 하나만 연구할 수 있습니다", "rs-sec");
                var pair = Add(inner, "rs-doc");
                foreach (var (d, mine) in new[] { (def, true), (other, false) }.OrderBy(x => x.Item1.Lane))
                {
                    var cell = Add(pair, "rs-doc-cell " + (d.Lean == Lean.Happiness ? "rs-doc-cell--h" : "rs-doc-cell--o"));
                    cell.EnableInClassList("rs-doc-cell--off", session.IsForsaken(d) || (!mine && !session.HasResearch(d.Id)));
                    Text(cell, d.Name, "rs-doc-name");
                    string status = session.IsForsaken(d) ? "연구 불가" : session.HasResearch(d.Id) ? "택함" : session.CurrentResearch == d.Id ? "연구 중"
                        : mine ? "지금 보는 연구" : "다른 쪽";
                    Text(cell, $"{Research.LeanName(d.Lean)} 쪽 · {status}", "rs-doc-status");
                }
            }

            var foot = Add(side, "rs-side-foot");
            if (done) Text(foot, back ? "사람에게 넘겼습니다." : "이제 리바이어던이 맡습니다.", "rs-foot-note");
            else if (running) Text(foot, $"완료 예정: {session.Date.AddDays(Mathf.CeilToInt(session.ResearchLeft / Math.Max(0.01f, session.ResearchSpeed))):M월 d일}", "rs-foot-note");
            else if (session.CanResearch(def.Id, out var reason))
            {
                bool met = session.BoostMet(def.Id);
                var cost = Add(foot, "rs-cost");
                Pill(cost, IconKind.Data, $"{def.Info:0}");
                Pill(cost, IconKind.Bolt, $"{def.Energy:0}");
                int weeks = met ? Mathf.CeilToInt(def.Weeks * (1f - OpsTuning.ResearchBoost)) : def.Weeks;
                Pill(cost, null, met ? $"{def.Weeks}주 → {weeks}주" : $"{def.Weeks}주");
                var go = MakeButton(foot, def.IsDoctrine ? "이 교리를 택합니다" : "연구 시작", () =>
                {
                    session.StartResearch(def.Id); sfx.Play(Cue.Assign);
                    if (def.IsDoctrine) sealedJust = def.Excludes;
                    Banner(BannerKind.Leviathan, def.IsDoctrine ? "교리 선택" : "연구 시작", def.Name, "넘겨받는 일: " + def.Concept, 2.6f);
                    Refresh(); RenderPage();
                }, "rs-go");
                go.name = "tut-research";
            }
            else Text(foot, reason, "rs-foot-note rs-foot-note--warn");
        }
    }

    public enum HexState { Done, Now, Open, Locked, Closed }

    // A small pointy-top hexagon for a research card: filled and stroked by state, with the branch icon (or a lock).
    public class HexToken : VisualElement
    {
        readonly HexState state;

        public HexToken(HexState state, IconKind icon)
        {
            this.state = state;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            var c = state == HexState.Done ? new Color32(255, 214, 140, 255) : state == HexState.Now ? new Color32(191, 244, 255, 255)
                : state == HexState.Open ? new Color32(230, 240, 255, 255) : new Color32(90, 110, 140, 255);
            if (state == HexState.Locked)
                Add(new LockIcon(c) { style = { width = 14, height = 14 } });
            else
                Add(new LineIcon(icon, c) { style = { width = 16, height = 16 } });
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 0) return;
            var p = ctx.painter2D;
            Vector2[] Hex(float inset)
            {
                float w = r.width / 2f - inset, h = r.height / 2f - inset;
                var c = r.center;
                return new[] { c + new Vector2(0, -h), c + new Vector2(w, -h / 2f), c + new Vector2(w, h / 2f), c + new Vector2(0, h), c + new Vector2(-w, h / 2f), c + new Vector2(-w, -h / 2f) };
            }
            void Path(Vector2[] pts) { p.BeginPath(); p.MoveTo(pts[0]); for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]); p.ClosePath(); }

            Color fill, edge;
            switch (state)
            {
                case HexState.Done: fill = new Color32(58, 44, 20, 255); edge = new Color32(255, 197, 102, 255); break;
                case HexState.Now: fill = new Color32(8, 40, 60, 255); edge = new Color32(53, 201, 232, 255); break;
                case HexState.Open: fill = new Color32(16, 30, 54, 255); edge = new Color32(159, 178, 200, 255); break;
                case HexState.Closed: fill = new Color32(20, 22, 28, 255); edge = new Color32(110, 70, 78, 255); break;
                default: fill = new Color32(20, 32, 54, 255); edge = new Color32(45, 62, 92, 255); break;
            }
            p.fillColor = fill; Path(Hex(1.5f)); p.Fill();
            p.strokeColor = edge; p.lineWidth = 1.5f; p.lineJoin = LineJoin.Round;
            Path(Hex(1.5f)); p.Stroke();
        }
    }

    // a small padlock
    public class LockIcon : VisualElement
    {
        readonly Color color;
        public LockIcon(Color color) { this.color = color; pickingMode = PickingMode.Ignore; generateVisualContent += Draw; }
        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect; float s = Mathf.Min(r.width, r.height) / 24f;
            var o = new Vector2((r.width - 24f * s) / 2f, (r.height - 24f * s) / 2f);
            Vector2 P(float x, float y) => o + new Vector2(x, y) * s;
            var p = ctx.painter2D;
            p.fillColor = color; p.strokeColor = color; p.lineWidth = 2f * s; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(P(6, 11)); p.LineTo(P(18, 11)); p.LineTo(P(18, 20)); p.LineTo(P(6, 20)); p.ClosePath(); p.Fill();
            p.BeginPath(); p.MoveTo(P(8.5f, 11)); p.LineTo(P(8.5f, 8)); p.Arc(P(12, 8), 3.5f * s, 180f, 360f); p.LineTo(P(15.5f, 11)); p.Stroke();
        }
    }
}

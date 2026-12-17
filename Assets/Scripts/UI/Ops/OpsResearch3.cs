using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The research page, third version (2026-12-09, after Tools/Art/proto/fac_research_mock_v3.html): branch cards with
    // their pictures, the tree as hexagon tokens over the branch's illustration (gold = handed over, cyan = running),
    // elbow links with light flowing along finished paths, doctrine pairs boxed as '둘 중 하나', a band under the tree
    // with lines from the chosen research to what it touches, and a side panel that names the job a human manager
    // hands over, the research's boost condition and the doctrine choice. Choosing a doctrine stamps the other side
    // closed. Styles: Pages.uss (rs-*).
    public partial class OpsScreen
    {
        static readonly Color RsGold = new Color32(255, 197, 102, 255);
        static readonly Color RsCyan = new Color32(53, 201, 232, 255);
        static readonly Dictionary<Branch, (string en, Color tint)> BranchLook = new Dictionary<Branch, (string, Color)>
        {
            [Branch.Education] = ("EDUCATION", new Color32(255, 197, 102, 255)),
            [Branch.Psychology] = ("PSYCHOLOGY", new Color32(255, 107, 139, 255)),
            [Branch.Technology] = ("TECHNOLOGY", new Color32(53, 201, 232, 255)),
            [Branch.LifeScience] = ("LIFE SCIENCE", new Color32(61, 220, 151, 255)),
        };
        static readonly string[] Roman = { "I", "II", "III", "IV", "V" };

        [NonSerialized] string sealedJust;   // the doctrine closed by the last choice, stamped once on the next render

        void Research3(VisualElement body, VisualElement tools)
        {
            Pill(tools, IconKind.Data, $"정보 {session.Info:0}");
            Pill(tools, IconKind.Bolt, $"행정력 {session.Energy:0}");
            Pill(tools, IconKind.Research, $"리바이어던이 넘겨받은 일 {session.Done.Count(id => id != Research.StopNode)}/{Research.All.Count}");
            if (!subPage.ContainsKey(Page.Research) && session.CurrentResearch != null)
                subPage[Page.Research] = Array.IndexOf(Research.AllBranches, Research.Get(session.CurrentResearch).Branch);
            int tab = subPage.TryGetValue(Page.Research, out var t) ? t : 0;
            var branch = Research.AllBranches[Mathf.Clamp(tab, 0, Research.AllBranches.Length - 1)];

            // branch cards
            var rail = Add(body, "rs-rail");
            for (int i = 0; i < Research.AllBranches.Length; i++)
            {
                int at = i; var b = Research.AllBranches[i];
                var card = new Button(() => { subPage[Page.Research] = at; selectedResearch = null; sfx.Play(Cue.Click); RenderPage(); });
                card.AddToClassList("rs-branch");
                card.name = "tut-branch-" + b;   // the tutorial points at it (OpsTutorial.cs)
                card.EnableInClassList("rs-branch--on", b == branch);
                Art(card, BranchArt(b), "rs-branch-art").pickingMode = PickingMode.Ignore;
                Add(card, "rs-branch-shade").pickingMode = PickingMode.Ignore;
                var bar = Add(card, "rs-branch-bar"); bar.pickingMode = PickingMode.Ignore;
                bar.style.backgroundColor = BranchLook[b].tint;
                Text(card, Research.BranchName(b), "rs-branch-name").pickingMode = PickingMode.Ignore;
                var pips = Add(card, "rs-pips"); pips.pickingMode = PickingMode.Ignore;
                foreach (var r in Research.In(b))
                {
                    var pip = Add(pips, "rs-pip");
                    if (session.HasResearch(r.Id)) pip.style.backgroundColor = BranchLook[b].tint;
                    else if (session.CurrentResearch == r.Id) pip.style.backgroundColor = new Color(1f, 1f, 1f, 0.6f);
                }
                rail.Add(card);
            }

            var nodes = Research.In(branch).ToList();
            if (Research.Get(selectedResearch)?.Branch != branch)
                selectedResearch = (nodes.FirstOrDefault(r => session.CurrentResearch == r.Id) ?? nodes.FirstOrDefault(r => session.CanResearch(r.Id, out _))
                                    ?? nodes.LastOrDefault(r => session.HasResearch(r.Id)) ?? nodes[0]).Id;
            var selected = Research.Get(selectedResearch);

            // the tree over the branch picture
            var tree = Add(body, "rs-tree");
            Art(tree, BranchArt(branch), "rs-tree-art");
            Add(tree, "rs-tree-shade");
            for (int tier = 1; tier <= Research.Tiers; tier++)
            {
                bool doctrine = nodes.Any(n => n.Tier == tier && n.IsDoctrine);
                var head = Add(tree, "rs-tier");
                head.style.left = Length.Percent(TierX(tier));
                Text(head, Roman[tier - 1], "rs-tier-num num" + (doctrine ? " rs-tier-num--doc" : ""));
                Text(head, doctrine ? "교리" : " ", "rs-tier-sub");
                if (doctrine)
                {
                    var fork = Add(tree, "rs-fork");
                    fork.style.left = Length.Percent(TierX(tier) - 7.5f);
                    fork.style.width = Length.Percent(15f);
                    fork.style.top = Length.Percent(LaneY(-1) - 8.5f);
                    fork.style.height = Length.Percent(LaneY(1) - LaneY(-1) + 22f);
                    Text(fork, "둘 중 하나", "rs-fork-tag");
                }
            }

            var reach = ReachOf(selected);
            var lines = new VisualElement { pickingMode = PickingMode.Ignore };
            lines.AddToClassList("rs-lines");
            lines.generateVisualContent += ctx => DrawResearchLines(ctx, lines.contentRect, nodes, selected, reach);
            lines.schedule.Execute(() => lines.MarkDirtyRepaint()).Every(40);
            tree.Add(lines);

            VisualElement stamp = null;
            foreach (var def in nodes)
            {
                var d = def;
                bool done = session.HasResearch(def.Id), running = session.CurrentResearch == def.Id, forsaken = session.IsForsaken(def);
                bool open = !done && !running && !forsaken && session.CanResearch(def.Id, out _);
                var token = new Button(() => { selectedResearch = d.Id; sfx.Play(Cue.Select); RenderPage(); });
                token.AddToClassList("rs-tok");
                token.name = "tut-res-" + def.Id;
                token.EnableInClassList("rs-tok--sel", def.Id == selectedResearch);
                token.EnableInClassList("rs-tok--lock", !done && !running && !open);
                token.style.left = Length.Percent(TierX(def.Tier));
                token.style.top = Length.Percent(LaneY(def.Lane));
                var state = done ? HexState.Done : running ? HexState.Now : forsaken ? HexState.Closed : open ? HexState.Open : HexState.Locked;
                var hex = new HexToken(state, BranchIcons[branch]);
                hex.AddToClassList("rs-hex");
                token.Add(hex);
                if (running)
                {
                    var ring = new HudRing(3f) { style = { position = Position.Absolute, left = -10, top = -6, right = -10, bottom = -6 } };
                    ring.Set(session.ResearchProgress, RsCyan);
                    hex.Add(ring);
                }
                Text(token, def.Name, "rs-tok-name");
                Text(token, (done ? "이임 완료 · " : "이임 예정 · ") + def.Concept, "rs-tok-duty" + (done ? " rs-tok-duty--done" : ""));
                if (def.IsDoctrine)
                    Text(token, Research.LeanName(def.Lean) + " 쪽", "rs-lean " + (def.Lean == Lean.Happiness ? "rs-lean--h" : "rs-lean--o"));
                var boost = ResearchBoosts.For(def.Id);
                if (!done && boost != null && !forsaken)
                {
                    float have = Math.Min(boost.Have(session), boost.Need);
                    var row = Add(token, "rs-tok-boost");
                    Text(row, session.Boosted.Contains(def.Id) ? "연구 기간 단축됨" : $"기간 단축 조건 {have:0}/{boost.Need:0}", "rs-tok-boost-text");
                    var barBack = Add(row, "rs-tok-boost-bar");
                    var fill = Add(barBack, "rs-tok-boost-fill");
                    fill.style.width = Length.Percent(session.Boosted.Contains(def.Id) ? 100f : 100f * have / boost.Need);
                }
                if (forsaken)
                {
                    var seal = Text(token, "연구 불가 · 다른 쪽을 선택함", "rs-seal");
                    if (def.Id == sealedJust) stamp = seal; else seal.AddToClassList("rs-seal--on");
                }
                foreach (var child in token.Children()) child.pickingMode = PickingMode.Ignore;
                tree.Add(token);
            }

            // what the chosen research touches
            var band = Add(tree, "rs-band");
            Text(band, "이 연구가 영향을 주는 곳", "rs-band-title");
            for (int i = 0; i < reach.Count; i++)
            {
                var chip = Add(tree, "rs-chip rs-chip--" + reach[i].tone);
                chip.style.left = Length.Percent(ChipX(i, reach.Count));
                Text(chip, reach[i].title, "rs-chip-title");
                if (!string.IsNullOrEmpty(reach[i].sub)) Text(chip, reach[i].sub, "rs-chip-sub");
            }

            if (stamp != null)
            {
                sealedJust = null;
                var s = stamp;
                s.schedule.Execute(() => s.AddToClassList("rs-seal--on")).StartingIn(60);
                ShakeTree(tree);
            }

            ResearchSide3(Add(body, "rs-side"), selected);
        }

        static float TierX(int tier) => 9f + (tier - 1) * 20.5f;
        static float LaneY(int lane) => 42f + lane * 26f;
        static float ChipX(int i, int n) => n <= 1 ? 50f : 10f + i * 80f / (n - 1);
        const float BandTop = 84f;

        void ShakeTree(VisualElement tree)
        {
            float[] xs = { -6, 5, -4, 3, -1, 0 };
            for (int i = 0; i < xs.Length; i++)
            {
                float x = xs[i];
                tree.schedule.Execute(() => tree.style.translate = new Translate(x, 0)).StartingIn(320 + i * 45);
            }
        }

        // What a research touches, for the band under the tree: charter readings it moves, what it unlocks, and the
        // places in the story that read it. tone: good / bad / story.
        List<(string title, string sub, string tone)> ReachOf(ResearchDef def)
        {
            var list = new List<(string, string, string)>();
            if (!session.HasResearch(def.Id))
            {
                var fx = CharterFx("r:" + def.Id, s => s.Done.Add(def.Id));
                var moves = CharterDials.Select(c => (name: CharterInfo.Name(c.clause), v: fx[(int)c.clause], good: fx[(int)c.clause] > 0))
                    .Concat(new[] { (name: "자율성(실질)", v: fx[CharterInfo.Count], good: IsGood(Sector.Ops.Index.AutonomyReal, fx[CharterInfo.Count])) })
                    .Where(m => Math.Abs(m.v) >= 0.5f).OrderByDescending(m => Math.Abs(m.v)).Take(3);
                foreach (var m in moves)
                    list.Add((m.name, (m.v > 0 ? "▲" : "▼") + $"{Math.Abs(m.v):0} · {FxWeeks}주 뒤", m.good ? "good" : "bad"));
            }
            if (def.PowerBoost > 0) list.Add(("행정력", $"+{def.PowerBoost:0}/주", "good"));
            if (def.InfoBoost > 0) list.Add(("정보", $"+{def.InfoBoost:0}/주", "good"));
            if (def.UpkeepCut > 0) list.Add(("정책 유지비", $"-{def.UpkeepCut * 100f:0}%", "good"));
            foreach (var p in Research.Unlocks(def.Id))
                list.Add(($"정책 '{p.Name}'", "선택할 수 있게 됩니다", "story"));
            foreach (var e in OpsEvents.All)
                foreach (var o in e.Options.Where(o => o.Requires == def.Id))
                    list.Add(($"사건 '{e.Title}'", $"새 선택지: '{o.Label}'", "story"));
            if (Research.TakeoverNodes.Contains(def.Id))
                list.Add(("2075년 권한 심사", $"두 연구({string.Join(", ", Research.TakeoverNodes.Select(id => Research.Get(id).Name))})를 모두 갖추면 장악할 수 있습니다", "story"));
            if (def.Id == Research.StopNode)
                list.Add(("2075년 권한 심사", "'스스로 멈출 수 있다'고 진술할 수 있습니다", "story"));
            if (def.Id == "life_gene")
                list.Add(("유전 설계 지구", "이 연구를 끝내면 열립니다", "story"));
            return list.Take(5).ToList();
        }

        void DrawResearchLines(MeshGenerationContext ctx, Rect rect, List<ResearchDef> nodes, ResearchDef selected,
            List<(string title, string sub, string tone)> reach)
        {
            var p = ctx.painter2D;
            Vector2 At(float xp, float yp) => new Vector2(rect.width * xp / 100f, rect.height * yp / 100f);
            float half = 36f, t = Time.realtimeSinceStartup;
            foreach (var def in nodes)
                foreach (var a in def.After)
                {
                    var from = Research.Get(a);
                    var p0 = At(TierX(from.Tier), LaneY(from.Lane)) + new Vector2(half, 0);
                    var p3 = At(TierX(def.Tier), LaneY(def.Lane)) - new Vector2(half, 0);
                    float mx = (p0.x + p3.x) / 2f;
                    var pts = Mathf.Abs(p0.y - p3.y) < 1f ? new[] { p0, p3 } : new[] { p0, new Vector2(mx, p0.y), new Vector2(mx, p3.y), p3 };
                    bool lit = session.HasResearch(a) && (session.HasResearch(def.Id) || session.CurrentResearch == def.Id || session.CanResearch(def.Id, out _));
                    bool dead = session.IsForsaken(def);
                    if (lit)
                    {
                        Stroke(p, pts, new Color(RsGold.r, RsGold.g, RsGold.b, 0.25f), 7f);
                        Stroke(p, pts, new Color(1f, 0.89f, 0.64f, 1f), 2f);
                        FlowDots(p, pts, t, Color.white, 3f, 46f, 70f);
                    }
                    else
                        Stroke(p, pts, dead ? new Color(0.93f, 0.35f, 0.35f, 0.35f) : new Color(0.63f, 0.75f, 0.9f, 0.28f), 2f);
                }

            // lines from the chosen research down to what it touches
            var s0 = At(TierX(selected.Tier), BandTop);
            for (int i = 0; i < reach.Count; i++)
            {
                var end = At(ChipX(i, reach.Count), BandTop + 5.5f);
                var c = reach[i].tone == "good" ? new Color32(61, 220, 151, 170) : reach[i].tone == "bad" ? new Color32(238, 90, 90, 170) : new Color32(255, 232, 180, 170);
                p.strokeColor = c; p.lineWidth = 1.5f;
                p.BeginPath(); p.MoveTo(s0);
                p.BezierCurveTo(s0 + new Vector2(0, 18f), new Vector2(end.x, end.y - 18f), end);
                p.Stroke();
                var curve = Enumerable.Range(0, 21).Select(k => Bezier(s0, s0 + new Vector2(0, 18f), new Vector2(end.x, end.y - 18f), end, k / 20f)).ToArray();
                FlowDots(p, curve, t, c, 2.5f, 30f, 40f);
            }
        }

        static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float u)
        {
            float v = 1f - u;
            return v * v * v * a + 3f * v * v * u * b + 3f * v * u * u * c + u * u * u * d;
        }

        static void Stroke(Painter2D p, Vector2[] pts, Color color, float width)
        {
            p.strokeColor = color; p.lineWidth = width; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++)
            {
                if (i < pts.Length - 1)
                {
                    float r = Mathf.Min(14f, (pts[i] - pts[i - 1]).magnitude / 2f, (pts[i + 1] - pts[i]).magnitude / 2f);
                    p.ArcTo(pts[i], pts[i + 1], r);
                }
                else p.LineTo(pts[i]);
            }
            p.Stroke();
        }

        // short bright dashes moving along a polyline: light flowing from the finished research
        static void FlowDots(Painter2D p, Vector2[] pts, float time, Color color, float width, float spacing, float speed)
        {
            float total = 0f;
            for (int i = 1; i < pts.Length; i++) total += (pts[i] - pts[i - 1]).magnitude;
            if (total < 1f) return;
            p.strokeColor = color; p.lineWidth = width; p.lineCap = LineCap.Round;
            for (float d = (time * speed) % spacing; d < total; d += spacing)
            {
                var a = PointAt(pts, d); var b = PointAt(pts, Mathf.Min(total, d + 4f));
                p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
            }
        }

        static Vector2 PointAt(Vector2[] pts, float d)
        {
            for (int i = 1; i < pts.Length; i++)
            {
                float len = (pts[i] - pts[i - 1]).magnitude;
                if (d <= len) return Vector2.Lerp(pts[i - 1], pts[i], len > 0f ? d / len : 0f);
                d -= len;
            }
            return pts[pts.Length - 1];
        }

        void ResearchSide3(VisualElement side, ResearchDef def)
        {
            bool done = session.HasResearch(def.Id), running = session.CurrentResearch == def.Id, forsaken = session.IsForsaken(def);
            Art(side, BranchArt(def.Branch), "rs-side-pic");
            Add(side, "rs-side-pic-shade");
            var inner = Add(side, "rs-side-in");
            string kicker = $"{Research.BranchName(def.Branch)} · {Roman[def.Tier - 1]}단계" + (def.IsDoctrine ? $" · 교리 ({Research.LeanName(def.Lean)} 쪽)" : "")
                            + (done ? " · 완료" : running ? $" · 연구 중 {session.ResearchProgress * 100f:0}%" : forsaken ? " · 연구 불가" : "");
            Text(inner, kicker, "rs-kicker");
            Text(inner, def.Name, "rs-side-title");

            // the handover
            bool back = def.Id == Research.StopNode;
            var hand = Add(inner, "rs-hand");
            var left = Add(hand, "rs-hand-side");
            var person = Add(left, "rs-hand-person");
            person.Add(new LineIcon(IconKind.People, new Color32(255, 232, 180, 255)) { style = { width = 26, height = 26 } });
            Text(left, back ? "리바이어던" : "인간 관리자", "rs-hand-label");
            var mid = Add(hand, "rs-hand-mid");
            Text(mid, back ? "돌려주는 일" : "이임", "rs-hand-kind");
            Text(mid, def.Concept, "rs-hand-duty");
            Text(mid, "──────▶", "rs-hand-arrow");
            var right = Add(hand, "rs-hand-side");
            if (back)
            {
                var p2 = Add(right, "rs-hand-person");
                p2.Add(new LineIcon(IconKind.People, new Color32(255, 232, 180, 255)) { style = { width = 26, height = 26 } });
            }
            else
            {
                var orb = Add(right, "rs-hand-orb");
                orb.Add(new AiEmblem { style = { flexGrow = 1 } });
            }
            Text(right, back ? "인간 관리자" : "리바이어던", "rs-hand-label");

            Text(inner, def.Description, "rs-desc");

            var boost = ResearchBoosts.For(def.Id);
            if (!done && !forsaken && boost != null)
            {
                var box = Add(inner, "rs-boost");
                Text(box, $"기간 단축 조건 · 달성하면 남은 연구 기간이 {OpsTuning.ResearchBoost * 100f:0}% 줄어듭니다", "rs-boost-title");
                var row = Add(box, "rs-boost-row");
                Text(row, boost.Text, "rs-boost-text");
                float have = boost.Have(session);
                bool met = have >= boost.Need;
                var v = Text(row, session.Boosted.Contains(def.Id) ? "적용됨" : met ? "달성" : $"{have:0} / {boost.Need:0}", "rs-boost-value num");
                v.EnableInClassList("rs-boost-value--met", met || session.Boosted.Contains(def.Id));
                string note = session.Boosted.Contains(def.Id) ? "이미 기간이 줄었습니다."
                    : running ? "조건을 채우는 순간 남은 기간이 줄어듭니다."
                    : met ? "조건을 채웠습니다. 지금 시작하면 처음부터 기간이 짧아집니다."
                    : "시작한 뒤에 채워도 그때 남은 기간이 줄어듭니다.";
                Text(box, note, "rs-boost-note");
            }

            if (def.IsDoctrine)
            {
                var other = Research.Get(def.Excludes);
                var pair = Add(inner, "rs-doc");
                foreach (var (d, mine) in new[] { (def, true), (other, false) }.OrderBy(x => x.Item1.Lane))
                {
                    var cell = Add(pair, "rs-doc-cell " + (d.Lean == Lean.Happiness ? "rs-doc-cell--h" : "rs-doc-cell--o"));
                    cell.EnableInClassList("rs-doc-cell--off", session.IsForsaken(d) || (!mine && !session.HasResearch(d.Id)));
                    Text(cell, d.Name, "rs-doc-name");
                    string status = session.IsForsaken(d) ? "연구 불가" : session.HasResearch(d.Id) ? "선택함" : session.CurrentResearch == d.Id ? "연구 중"
                        : mine ? "지금 보는 연구" : "이쪽을 연구하면 다른 쪽은 연구할 수 없습니다";
                    Text(cell, $"{Research.LeanName(d.Lean)} 쪽 · {status}", "rs-doc-status");
                }
            }

            var foot = Add(side, "rs-side-foot");
            if (done) Text(foot, back ? "사람에게 넘겼습니다." : "이제 리바이어던이 맡습니다.", "rs-foot-note");
            else if (running) Text(foot, $"완료 예정 {session.Date.AddDays(Mathf.CeilToInt(session.ResearchLeft / Math.Max(0.01f, session.ResearchSpeed))):M월 d일}", "rs-foot-note");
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
                    Banner(BannerKind.Leviathan, def.IsDoctrine ? "교리 선택" : "연구 시작", def.Name, "이임: " + def.Concept, 2.6f);
                    Refresh(); RenderPage();
                }, "rs-go");
                go.name = "tut-research";
            }
            else Text(foot, reason, "rs-foot-note rs-foot-note--warn");
        }
    }

    public enum HexState { Done, Now, Open, Locked, Closed }

    // A pointy-top hexagon token for a research: filled and stroked by state, with the branch icon (or a lock) inside.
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
                Add(new LockIcon(c) { style = { width = 24, height = 24 } });
            else
                Add(new LineIcon(icon, c) { style = { width = 28, height = 28 } });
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

            Color fill, edge, glow;
            switch (state)
            {
                case HexState.Done: fill = new Color32(42, 30, 12, 255); edge = new Color32(255, 197, 102, 255); glow = new Color(1f, 0.7f, 0.27f, 0.35f); break;
                case HexState.Now: fill = new Color32(8, 40, 60, 255); edge = new Color32(53, 201, 232, 255); glow = new Color(0.2f, 0.8f, 0.9f, 0.45f); break;
                case HexState.Open: fill = new Color32(16, 30, 54, 255); edge = new Color32(220, 235, 255, 200); glow = new Color(0, 0, 0, 0); break;
                case HexState.Closed: fill = new Color32(20, 22, 28, 255); edge = new Color32(90, 70, 75, 255); glow = new Color(0, 0, 0, 0); break;
                default: fill = new Color32(20, 32, 54, 255); edge = new Color32(45, 62, 92, 255); glow = new Color(0, 0, 0, 0); break;
            }
            if (glow.a > 0f)
            {
                p.strokeColor = glow; p.lineWidth = 10f; p.lineJoin = LineJoin.Round;
                Path(Hex(5f)); p.Stroke();
            }
            p.fillColor = fill; Path(Hex(4f)); p.Fill();
            p.strokeColor = edge; p.lineWidth = state == HexState.Done || state == HexState.Now ? 3.5f : 2f; p.lineJoin = LineJoin.Round;
            Path(Hex(4f)); p.Stroke();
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

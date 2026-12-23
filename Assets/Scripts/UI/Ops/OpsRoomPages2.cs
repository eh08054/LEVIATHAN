using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;
using Index = Sector.Ops.Index;

namespace Sector.UI
{
    // The control room's policy, citizen, facility and log pages (trial, 2026-12-22), built after the mock-ups
    // Tools/Mockups/06_pages/room_policy.html, citizens.html, facility.html and log.html:
    //  - policy: the ordinance cabinet (one drawer per field, a coloured flag where an ordinance is in force), the folder
    //    with one printed ordinance per policy of the field (its effect on the charter readings, the residents who like
    //    or dislike it, the intensity dial, the upkeep and the keys), the brass rack of ordinances in force, the sign of
    //    the amendment window and LEVIATHAN's forecast film;
    //  - citizens: the card box of the ten residents, the open file (profile, mood graph, policies, words; stance bars,
    //    the trail of stances, related residents pinned and tied with red thread), transcripts and the tape cassette;
    //  - facility: the facility list, the blueprint of the district on the drafting table (sites with what stands there,
    //    the next site circled in red), the application to build on a clipboard and the film;
    //  - log: filter keys, the operations calendar, the teleprinter roll of the log, the World Union's directive binder.
    // Switch: roomTrial (OpsRoom.cs). Styles: Room.uss (rmp-*, rmc-*, rmf-*, rml-*). Keep the tut-* names.
    public partial class OpsScreen
    {
        static readonly Color InkFaint = new Color(0.11f, 0.12f, 0.14f, 0.2f);

        static Color StanceInk(int dominant) => dominant switch
        {
            0 => InkGreen,
            1 => InkBlue,
            2 => InkBrown,
            3 => InkRed,
            _ => Ink2,
        };

        static string FieldCode(Field f) => f.ToString().Substring(0, 3).ToUpperInvariant();

        static string Delta(float v) => (v > 0 ? "▲" : "▼") + $"{Math.Abs(v):0}";

        // the readings a change moves (charter readings and real autonomy), biggest first; rows on paper
        void FxRows(VisualElement parent, float[] d, int max = 6)
        {
            var rows = new List<(IconKind icon, string name, float v, bool good)>();
            foreach (var (clause, icon) in CharterDials)
            {
                float v = d[(int)clause];
                if (Math.Abs(v) >= 0.5f) rows.Add((icon, CharterInfo.Name(clause), v, v > 0));
            }
            float auto = d[CharterInfo.Count];
            if (Math.Abs(auto) >= 0.5f) rows.Add((IconKind.Eye, "자율성(실질)", auto, IsGood(Index.AutonomyReal, auto)));
            if (rows.Count == 0)
            {
                Text(parent, "모든 지표의 변화가 1 미만입니다.", "rm-l rm-lead");
                return;
            }
            foreach (var (icon, name, v, good) in rows.OrderByDescending(r => Math.Abs(r.v)).Take(max))
            {
                var row = Add(parent, "rmp-fx");
                row.Add(new LineIcon(icon, Ink2) { pickingMode = PickingMode.Ignore, style = { width = 22, height = 22 } });
                Text(row, name, "rm-l rmp-fx-n");
                Text(row, Delta(v), "rm-l rm-num rmp-fx-v " + (good ? "rm-good" : "rm-bad"));
            }
        }

        static string FxSummary(float[] d, int take = 2)
        {
            var parts = CharterDials.Select(c => (name: CharterInfo.Name(c.clause), v: d[(int)c.clause]))
                .Concat(new[] { (name: "자율성(실질)", v: d[CharterInfo.Count]) })
                .Where(p => Math.Abs(p.v) >= 0.5f).OrderByDescending(p => Math.Abs(p.v)).Take(take).ToList();
            return parts.Count == 0 ? "모든 지표의 변화가 1 미만입니다" : string.Join(" · ", parts.Select(p => $"{p.name} {Delta(p.v)}"));
        }

        static VisualElement Print(VisualElement parent, string id, string classes, float tilt)
        {
            var frame = Add(parent, "rm-print " + classes);
            var ph = Add(frame, "rm-print-ph");
            ph.style.backgroundImage = Kit4("face_" + id);
            Tilt(frame, tilt);
            return frame;
        }

        // ================================================================== policy: the ordinance cabinet

        void RoomPolicy(VisualElement head, VisualElement body)
        {
            var defs = Policies.All.Where(p => p.Field == selectedField).OrderBy(p => p.Kind).ToList();
            if (string.IsNullOrEmpty(selectedPolicy) || defs.All(d => d.Id != selectedPolicy))
                selectedPolicy = (defs.FirstOrDefault(d => session.IsActive(d.Id)) ?? defs.FirstOrDefault(d => session.IsUnlocked(d)) ?? defs[0]).Id;
            RoomPage(head, body, "정책", "도시의 규칙 · 조례 서랍장");

            // ---- the cabinet: one drawer per field
            var cab = Add(body, "rmp-cabinet");
            foreach (var field in Policies.AllFields)
            {
                var f = field;
                bool open = session.OpenFields.Contains(field);
                var d = new Button(() => { selectedField = f; selectedPolicy = null; sfx.Play(Cue.Click); RenderPage(); });
                d.AddToClassList("rmp-drawer");
                d.name = "tut-field-" + field;   // OpsTutorial.cs
                d.EnableInClassList("rmp-drawer--on", field == selectedField);
                d.EnableInClassList("rmp-drawer--locked", !open);
                var card = Add(d, "rmp-drawer-card");
                Text(card, Policies.FieldName(field), "rm-l rmp-drawer-name");
                Add(d, "rmp-handle");
                if (Policies.All.Any(p => p.Field == field && session.IsActive(p.Id))) Add(d, "rmp-flag");
                d.Query<VisualElement>().ForEach(e => { if (e != d) e.pickingMode = PickingMode.Ignore; });
                cab.Add(d);
            }

            // ---- the folder with the field's ordinances
            var folder = Add(body, "rmp-folder");
            var tab = Add(folder, "rmp-folder-tab");
            Text(tab, $"{Policies.FieldName(selectedField)} · {session.Date:yyyy}-{FieldCode(selectedField)}", "rm-l rmp-folder-tab-t");
            if (!session.OpenFields.Contains(selectedField))
                Text(folder, "아직 리바이어던에게 맡기지 않은 분야입니다. 권한 단계가 오르면 이 분야의 조례를 시행할 수 있습니다.", "rm-l rmp-folder-note");
            var sheets = Add(folder, "rmp-sheets");
            for (int i = 0; i < defs.Count; i++)
                OrdinanceSheet(sheets, defs[i], i + 1);

            // ---- the rack of ordinances in force, the window sign and the film
            var col = Add(body, "rmp-col");
            var rack = Add(col, "rmp-rack");
            var rh = Add(rack, "rmp-rack-head");
            Text(rh, "시행 중인 조례", "rm-l rmp-rack-t");
            Text(rh, $"{session.Slots}칸 중 {session.Active.Count}칸", "rm-l rmp-rack-t");
            foreach (var kv in session.Active.ToList())
            {
                var pd = Policies.Get(kv.Key);
                if (pd == null) continue;
                var slot = new Button(() => { selectedField = pd.Field; selectedPolicy = pd.Id; sfx.Play(Cue.Select); RenderPage(); });
                slot.AddToClassList("rmp-slot");
                var sp = Add(slot, "rmp-slot-paper");
                var l = Add(sp, "rmp-slot-l");
                Text(l, pd.Name, "rm-l rmp-slot-n");
                Text(l, $"{Policies.FieldName(pd.Field)} · 강도 {kv.Value.Intensity} · 유지비 {session.PolicyUpkeep(pd.Id, kv.Value.Intensity):0.#}/주", "rm-l rmp-slot-s");
                Text(sp, Policies.KindName(pd.Kind), "rm-l rm-tag " + (pd.Kind == PolicyKind.Control ? "rm-tag--control" : "rm-tag--guide"));
                slot.Query<VisualElement>().ForEach(e => { if (e != slot) e.pickingMode = PickingMode.Ignore; });
                rack.Add(slot);
            }
            for (int i = session.Active.Count; i < session.Slots; i++)
            {
                var empty = Add(rack, "rmp-slot rmp-slot--empty");
                Text(empty, "빈 칸 · 조례 한 장을 더 꽂을 수 있습니다", "rm-l rmp-slot-e");
            }

            var sign = Add(col, "rmp-sign");
            if (session.Report != null)
            {
                sign.AddToClassList("rmp-sign--open");
                Text(sign, "결산 결정 기간", "rm-l rmp-sign-t");
                Text(sign, "조례를 시행하거나 멈춘 뒤 운영을 다시 시작합니다.", "rm-l rmp-sign-s");
                var go = new Button(() => { paused = false; FinishSettlement(); sfx.Play(Cue.Click); RefreshTime(); }) { text = "결정 완료 · 운영 재개" };
                go.AddToClassList("rm-press");
                go.AddToClassList("rmp-sign-go");
                sign.Add(go);
            }
            else if (session.PolicyWindowOpen)
            {
                sign.AddToClassList("rmp-sign--open");
                Text(sign, "개정 창 열림", "rm-l rmp-sign-t");
                Text(sign, "지금은 조례를 새로 시행하거나 멈출 수 있습니다. 시간이 흐르기 시작하면 다음 결산까지 닫힙니다.", "rm-l rmp-sign-s");
            }
            else
            {
                var next = new DateTime(session.Date.Year, session.Date.Month, 1).AddMonths(1);
                Text(sign, "개정 창 닫힘", "rm-l rmp-sign-t");
                Text(sign, $"조례를 새로 시행하거나 멈추는 일은 다음 월간 결산({next.Month}월 1일) 때 할 수 있습니다. 강도는 일주일에 한 번 바꿀 수 있습니다.", "rm-l rmp-sign-s");
            }

            var sel = Policies.Get(selectedPolicy);
            bool on = session.IsActive(sel.Id);
            session.Forecast(null, ForecastWeeks, out var keep);
            session.Forecast(s => s.ForceActive(sel.Id, !on), ForecastWeeks, out var with);
            var film = Film(col, $"{session.Date:yyyy-MM-dd}", "rm-film--block rmp-film");
            film.Q<Label>(className: "rm-film-k").text = $"LEVIATHAN 판독 · {ForecastWeeks}주 뒤";
            var diffs = CharterDials.Select(c => (c.clause, d: with[(int)c.clause] - keep[(int)c.clause]))
                .Where(x => Math.Abs(x.d) >= 0.5f).OrderByDescending(x => Math.Abs(x.d)).Take(2).ToList();
            FilmRow(film, 1, $"'{sel.Name}'{Josa.Eul(sel.Name)} {(on ? "멈추면" : "함께 시행하면")}",
                diffs.Count == 0 ? "헌장 지표의 변화가 1 미만입니다" : string.Join(" · ", diffs.Select(x => $"{CharterInfo.Name(x.clause)} {with[(int)x.clause]:0} {Delta(x.d)}")),
                diffs.Count > 0 && diffs[0].d < 0);
            var worst = CharterInfo.All.OrderBy(c => keep[(int)c] - session.ThisYearThreshold(c)).First();
            float wv = keep[(int)worst], need = session.ThisYearThreshold(worst);
            FilmRow(film, 2, "지금대로 두면 가장 낮은 지표",
                $"{CharterInfo.Name(worst)} {wv:0} · 기준 {need:0}" + (wv < need ? $"에 {need - wv:0} 모자랍니다" : $"보다 {wv - need:0} 높습니다"), wv < need);
            int kb = CharterInfo.All.Count(c => keep[(int)c] >= session.ThisYearThreshold(c));
            int ka = CharterInfo.All.Count(c => with[(int)c] >= session.ThisYearThreshold(c));
            FilmRow(film, 3, "올해 기준치 이상인 지표", $"{kb}개 → {ka}개 · 연말 판정: {CharterInfo.Outcome(ka)}", ka < kb);

            Vignette(body);
            ZeroRoom(body);
        }

        void OrdinanceSheet(VisualElement row, PolicyDef def, int n)
        {
            bool active = session.IsActive(def.Id);
            int level = Math.Max(1, session.IntensityOf(def.Id));
            var paper = Paper(row, "rmp-sheet");
            var wrap = paper.parent;
            Tilt(wrap, n % 2 == 1 ? -0.7f : 0.5f);
            wrap.EnableInClassList("rmp-sheet--sel", def.Id == selectedPolicy);
            wrap.RegisterCallback<ClickEvent>(_ => { if (selectedPolicy == def.Id) return; selectedPolicy = def.Id; sfx.Play(Cue.Select); RenderPage(); });
            Org(paper, $"섹터 알파 조례 · {Policies.KindName(def.Kind)}");
            var tagRow = Add(paper, "rmp-tagrow");
            Text(tagRow, Policies.KindName(def.Kind), "rm-l rm-tag " + (def.Kind == PolicyKind.Control ? "rm-tag--control" : "rm-tag--guide"));
            Text(tagRow, $"{FieldCode(def.Field)}-{n:00} · " + (def.Kind == PolicyKind.Control ? "강도에 따라 효과와 유지비가 커집니다" : "주민에게 알리지 않고 시행합니다"), "rm-l rm-code rmp-code");
            Text(paper, def.Name, "rm-l rmp-name");
            if (def.Id == selectedPolicy)
            {
                var mk = Mark(paper, 1, false);
                mk.AddToClassList("rm-mk--abs");
                mk.style.right = 14; mk.style.top = active ? 118 : 92;   // below the 시행 중 stamp
            }
            if (active)
            {
                var stamp = Text(paper, "시 행 중", "rm-l rmp-stamp");
                Tilt(stamp, -9f);
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("rmp-scroll");
            paper.Add(scroll);
            var c = scroll.contentContainer;
            Text(c, def.Description, "rm-l rm-lead rmp-desc");
            Sec(c, $"시행 효과 · {FxWeeks}주 뒤");
            bool was = active;
            FxRows(c, CharterFx("p:" + def.Id, s => s.ForceActive(def.Id, !was), removing: was));

            var likes = Residents.Cast.Where(r => r.Likes.Contains(def.Id)).Select(r => (r, like: true))
                .Concat(Residents.Cast.Where(r => r.Dislikes.Contains(def.Id)).Select(r => (r, like: false))).Take(3).ToList();
            if (likes.Count > 0)
            {
                var who = Add(c, "rmp-who");
                foreach (var (r, like) in likes)
                {
                    var p = Add(who, "rmp-person");
                    Print(p, r.Id, "rmp-person-ph", like ? -2f : 2f);
                    var t = Add(p, "rmp-person-t");
                    Text(t, $"{r.Name} · {r.Job}", "rm-l rmp-person-n");
                    Text(t, like ? "반기는 정책입니다" : "싫어하는 정책입니다", "rm-l rmp-person-s " + (like ? "rm-good" : "rm-bad"));
                }
            }
            if (!session.IsUnlocked(def))
            {
                var req = Research.Get(def.Requires);
                if (req != null) Row(c, "필요 연구", $"{req.Name} ({Research.BranchName(req.Branch)} {req.Tier}단계)");
            }

            if (active)
            {
                bool canChange = session.CanChangeIntensity(def.Id);
                var dial = Add(c, "rmp-dial");
                var knob = Add(dial, "rmp-knob");
                int lv = level;
                knob.generateVisualContent += ctx => DrawKnob(ctx, knob, lv);
                for (int i = 1; i <= Policies.MaxIntensity; i++)
                {
                    var num = Text(knob, i.ToString(), "rm-l rmp-knob-n");
                    float a = (-60f + (i - 1) * 120f / Math.Max(1, Policies.MaxIntensity - 1)) * Mathf.Deg2Rad;
                    num.style.left = 45 + Mathf.Sin(a) * 31 - 4;
                    num.style.top = 46 - Mathf.Cos(a) * 31 - 10;
                }
                var dt = Add(dial, "rmp-dial-t");
                Text(dt, $"강도 {level} · 주 1회 조정", "rm-l rmp-dial-n");
                Text(dt, canChange ? "이번 주에 바꿀 수 있습니다" : "이번 주에는 이미 바꿨습니다", "rm-l rmp-dial-s");
                var minus = new Button(() => ChangeIntensity(def.Id, -1)) { text = "−" };
                minus.AddToClassList("rm-btn"); minus.AddToClassList("rmp-mini");
                minus.SetEnabled(canChange && level > 1);
                dial.Add(minus);
                var plus = new Button(() => ChangeIntensity(def.Id, +1)) { text = "+" };
                plus.AddToClassList("rm-btn"); plus.AddToClassList("rmp-mini");
                plus.SetEnabled(canChange && level < Policies.MaxIntensity);
                dial.Add(plus);
            }

            var foot = Add(paper, "rmp-foot");
            var cost = Add(foot, "rmp-cost");
            Text(cost, "유지비", "rm-l rmp-cost-k");
            Text(cost, $"{session.PolicyUpkeep(def.Id, level):0.#} / 주", "rm-l rm-num rmp-cost-v");
            if (active)
            {
                if (session.PolicyWindowOpen)
                {
                    var stop = new Button(() => { session.Disable(def.Id); sfx.Play(Cue.Click); Refresh(); RenderPage(); }) { text = "중단" };
                    stop.AddToClassList("rm-btn");
                    foot.Add(stop);
                }
            }
            else if (session.CanEnable(def.Id, out var reason))
            {
                var go = new Button(() => { session.Enable(def.Id); sfx.Play(Cue.Assign); Refresh(); RenderPage(); }) { text = "시행", name = "tut-enable-" + def.Id };   // OpsTutorial.cs
                go.AddToClassList("rm-press");
                foot.Add(go);
            }
            else
                Text(foot, reason, "rm-l rmp-reason");
        }

        static void DrawKnob(MeshGenerationContext ctx, VisualElement knob, int level)
        {
            var p = ctx.painter2D;
            var c = new Vector2(45f, 46f);
            p.fillColor = new Color(0.16f, 0.15f, 0.13f);
            p.BeginPath(); p.Arc(c, 19f, 0f, 360f); p.Fill();
            p.strokeColor = new Color(0.55f, 0.5f, 0.4f); p.lineWidth = 2f;
            p.BeginPath(); p.Arc(c, 19f, 0f, 360f); p.Stroke();
            float a = (-60f + (level - 1) * 60f) * Mathf.Deg2Rad;
            p.strokeColor = new Color(0.95f, 0.93f, 0.86f); p.lineWidth = 3.5f; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(c); p.LineTo(c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * 15f); p.Stroke();
        }

        // ================================================================== citizens: the card box and the file

        void RoomCitizens(VisualElement head, VisualElement body)
        {
            var def = Residents.Get(featured) ?? Residents.Cast[0];
            if (session.ViewProfile(def.Id)) { session.Write($"관찰 기록 열람: {def.Name} (정보 +{OpsTuning.InfoFirstProfile:0})"); Refresh(); }
            int sp = subPage.TryGetValue(Page.Citizens, out var s0) ? s0 : 0;
            var top = RoomPage(head, body, "시민", sp == 1 ? "주민 집단 · 집단별 만족과 요구" : $"관찰 대상 주민 {Residents.Cast.Count}명 · 주민 파일");
            var tabs = Add(top, "rm-tabs");
            string[] names = { "프로필", "입장과 관계", "이야기" };
            for (int i = 0; i < names.Length; i++)
            {
                int at = i;
                RoomTab(tabs, names[i], sp == 0 && citizenTab == i, () => { subPage[Page.Citizens] = 0; citizenTab = at; RenderPage(); });
            }
            Add(top, "rm-tabs-gap").pickingMode = PickingMode.Ignore;
            var more = Add(top, "rm-tabs rm-tabs--right");
            RoomTab(more, "주민 집단", sp == 1, () => { subPage[Page.Citizens] = 1; RenderPage(); });
            if (sp == 1)
            {
                var sheet = Add(body, "rm-pg-legacy pg2-legacy");
                RenderGroups(sheet);
                ZeroLabels(sheet);
                Vignette(body);
                ZeroRoom(top);
                return;
            }

            // ---- the card box
            var box = Add(body, "rmc-box");
            foreach (var r in Residents.Cast)
            {
                var id = r.Id;
                var card = new Button(() => { featured = id; sfx.Play(Cue.Select); RenderPage(); RefreshResident(); });
                card.AddToClassList("rmc-card");
                card.EnableInClassList("rmc-card--sel", id == def.Id);
                int dom = session.Dominant(id);
                card.style.borderTopColor = StanceInk(dom);
                var ph = Add(card, "rmc-card-ph");
                ph.style.backgroundImage = Kit4("face_" + id);
                var tx = Add(card, "rmc-card-tx");
                Text(tx, r.Name, "rm-l rmc-card-n");
                Text(tx, r.Job, "rm-l rmc-card-j");
                var right = Add(card, "rmc-card-r");
                var st = Text(right, OpsSession.StanceLabel(dom), "rm-l rmc-stance");
                st.style.color = StanceInk(dom);
                SetBorder(st, StanceInk(dom));
                float m = session.Mood(r);
                var mv = Text(right, $"{m:0}", "rm-l rm-num rmc-card-m");
                mv.style.color = m < 40f ? InkRed : Ink;
                if (!session.Profiles.Contains(id)) Text(card, "새 파일", "rm-l rmc-new");
                card.Query<VisualElement>().ForEach(e => { if (e != card) e.pickingMode = PickingMode.Ignore; });
                box.Add(card);
            }

            // ---- the open file
            var file = Add(body, "rmc-file");
            var left = Add(file, "rm-paper rmc-page");
            Add(file, "rmc-spine").pickingMode = PickingMode.Ignore;
            var right2 = Add(file, "rm-paper rmc-page");
            if (citizenTab == 1) { StanceSheet(left, def, true); RelationSheet(right2, def); }
            else if (citizenTab == 2) { StorySheet(left, def); TalkSheet(right2, def); }
            else { ProfileSheet(left, def); StanceSheet(right2, def, false); }

            // ---- transcripts, the camera key and the cassette
            var col = Add(body, "rmc-col");
            var talks = session.Overheard.AsEnumerable().Reverse()
                .Select(o => (o.Day, talk: Story.TalkOf(o.Id)))
                .Where(x => x.talk != null && (x.talk.A == def.Id || x.talk.B == def.Id)).ToList();
            var scenes = Story.Scenes.Where(s => (s.A == def.Id || s.B == def.Id) && session.ScenesSeen.Contains(s.Id)).ToList();
            int shown = 0;
            foreach (var (day, talk) in talks.Take(scenes.Count > 0 ? 2 : 3))
            {
                var tp = Paper(col, "rmc-tr");
                Tilt(tp.parent, shown++ % 2 == 0 ? 1.2f : -0.8f);
                var th = Add(tp, "rmc-tr-h");
                Text(th, $"녹취 · {Society.Zones[Society.HomeOf(talk.A)].Name}", "rm-l rmc-tr-t");
                Text(th, $"{OpsSession.Start.AddDays(day):yyyy.MM.dd}", "rm-l rm-code");
                foreach (var line in talk.Lines.Take(3))
                    Text(tp, $"{Residents.Get(line.Who == 0 ? talk.A : talk.B)?.Name}: {line.Text}", "rm-l rmc-tr-l");
            }
            var scene = scenes.LastOrDefault();
            if (scene != null)
            {
                var tp = Paper(col, "rmc-tr");
                Tilt(tp.parent, -0.6f);
                var th = Add(tp, "rmc-tr-h");
                Text(th, $"장면 · {scene.Title}", "rm-l rmc-tr-t");
                Text(th, "다시 읽기 ›", "rm-l rm-code");
                Text(tp, string.Join(" ", scene.Lines.Take(2).Select(l => $"{Residents.Get(l.Who == 0 ? scene.A : scene.B)?.Name}: {l.Text}")), "rm-l rmc-tr-l");
                var sc = scene;
                tp.parent.RegisterCallback<ClickEvent>(_ => { sfx.Play(Cue.Select); ShowTranscript(sc); });
                shown++;
            }
            if (shown == 0)
            {
                var tp = Paper(col, "rmc-tr");
                Text(tp, "녹취 없음", "rm-l rmc-tr-t");
                Text(tp, $"아직 {def.Name}의 대화를 엿듣지 못했습니다. 두 사람이 같은 카메라에 잡히면 대화를 녹취로 남깁니다.", "rm-l rmc-tr-l");
            }

            int home = Society.HomeOf(def.Id);
            var cam = new Button(() =>
            {
                if (home >= 0) sim.ShowZone(home);
                watchCamera = true; subPage[Page.Watch] = 0; GoTo(Page.Watch);
            }) { text = "카메라로 보기" };
            cam.AddToClassList("rm-btn");
            cam.AddToClassList("rmc-cam");
            body.Add(cam);
            var tape = Add(body, "rmc-tape");
            var lbl = Add(tape, "rmc-tape-l");
            Text(lbl, $"청취 기록 · {Society.Zones[home].Name}", "rm-l rmc-tape-t");
            Text(lbl, $"{FileCode(def)} · {talks.Count}건", "rm-l rmc-tape-t");
            var reels = Add(tape, "rmc-reels");
            Add(reels, "rmc-reel"); Add(reels, "rmc-reel");

            // ---- the film
            var film = Film(Add(body, "rmc-film-at"), $"{session.Date:yyyy-MM-dd}", "rm-film--block");
            int dom2 = session.Dominant(def.Id);
            float topV = Enumerable.Range(0, 4).Max(i => session.StanceValue(def.Id, (Stance)i));
            FilmRow(film, 1, "가장 강한 입장", dom2 >= 0
                ? $"{OpsSession.StanceLabel(dom2)} {topV:0} · 네 값 가운데 가장 높고 {Story.StanceFloor:0}을 넘어서 입장이 됩니다"
                : $"가장 높은 값 {topV:0}이 {Story.StanceFloor:0}에 못 미쳐서 관망입니다", dom2 == 3);
            session.MoodHistory.TryGetValue(def.Id, out var moods);
            float mood = session.Mood(def);
            int falling = 0;
            if (moods != null)
                for (int i = moods.Count - 1; i > 0 && moods[i] < moods[i - 1] - 0.05f; i--) falling++;
            FilmRow(film, 2, "기분", $"{mood:0}" + (falling >= 2 ? $" · {falling}주째 내림" : "") + " · 40 아래면 감시 카메라에 표시됩니다", mood < 40f);
            var neighbours = Residents.Cast.Where(r => r.Id != def.Id && Society.HomeOf(r.Id) == home).Select(r => r.Name).ToList();
            FilmRow(film, 3, "관계", neighbours.Count > 0
                ? $"{string.Join(", ", neighbours)}{Josa.Gwa(neighbours.Last())} 같은 {Society.Zones[home].Name}에 삽니다 · 두 사람의 대화가 들리면 녹취로 남깁니다"
                : $"관계가 기록된 주민 {Story.RelationsOf(def.Id).Count()}명 · 같은 지구에 사는 관찰 대상은 없습니다", false);

            Vignette(body);
            ZeroRoom(body);
        }

        static string FileCode(ResidentDef def) => "C-" + def.Id.Substring(1);

        void ProfileSheet(VisualElement page, ResidentDef def)
        {
            Org(page, $"세계연합 감독국 · 주민 파일 {FileCode(def)}");
            Text(page, def.Name, "rm-l rmc-name");
            Text(page, $"{def.Age}세 · {def.Job}", "rm-l rm-lead");
            var rows = Add(page, "rmc-rows");
            Row(rows, "사는 곳", Society.Zones[Society.HomeOf(def.Id)].Name);
            Row(rows, "주제", def.Theme);
            Row(rows, "지금 입장", OpsSession.StanceLabel(session.Dominant(def.Id)));
            var photo = Print(page, def.Id, "rmc-photo", 3f);
            Add(photo, "rmc-clip").pickingMode = PickingMode.Ignore;

            Sec(page, "기분 · 최근 8주");
            session.MoodHistory.TryGetValue(def.Id, out var moods);
            var last = (moods ?? new List<float>()).Skip(Math.Max(0, (moods?.Count ?? 0) - 8)).ToList();
            if (last.Count == 0) last.Add(session.Mood(def));
            var graph = Add(page, "rmc-graph");
            graph.generateVisualContent += ctx => DrawMood(ctx, graph, last);
            var forty = Text(graph, "40", "rm-l rmc-graph-40");
            forty.style.top = MoodY(40f, 110f) - 20f;
            var mk = Mark(graph, 2, session.Mood(def) < 40f);
            mk.AddToClassList("rm-mk--abs");
            mk.style.right = -6; mk.style.top = MoodY(last.Last(), 110f) - 11f;

            Sec(page, "반기는 정책 · 싫어하는 정책");
            var chips = Add(page, "rmc-chips");
            foreach (var (ids, like) in new[] { (def.Likes, true), (def.Dislikes, false) })
                foreach (var pd in ids.Select(Policies.Get).Where(p => p != null))
                {
                    var chip = Text(chips, pd.Name + (session.IsActive(pd.Id) ? " · 시행 중" : ""), "rm-l rmc-chip");
                    chip.style.borderLeftColor = like ? InkGreen : InkRed;
                }
            if (def.Likes.Length + def.Dislikes.Length == 0) Text(chips, "정책에 대한 뚜렷한 반응이 없습니다.", "rm-l rm-lead");

            Sec(page, "하는 말");
            Text(page, $"“{session.Line(def) ?? def.Theme}”", "rm-l rmc-quote");
        }

        const float MoodLo = 20f, MoodHi = 80f;
        static float MoodY(float v, float h) => 8f + (1f - Mathf.InverseLerp(MoodLo, MoodHi, Mathf.Clamp(v, MoodLo, MoodHi))) * (h - 16f);

        static void DrawMood(MeshGenerationContext ctx, VisualElement g, List<float> values)
        {
            var r = g.contentRect;
            if (r.width < 20f || values.Count == 0) return;
            var p = ctx.painter2D;
            float y40 = MoodY(40f, r.height);
            Line(p, new Vector2(0f, y40), new Vector2(r.width, y40), new Color(0.7f, 0.15f, 0.12f, 0.85f), 1.5f, true);
            var pts = values.Select((v, i) => new Vector2(values.Count == 1 ? r.width / 2f : 12f + i * (r.width - 30f) / (values.Count - 1), MoodY(v, r.height))).ToList();
            p.strokeColor = Ink; p.lineWidth = 2.5f; p.lineJoin = LineJoin.Round;
            p.BeginPath(); p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]);
            p.Stroke();
            p.fillColor = Ink;
            foreach (var pt in pts) { p.BeginPath(); p.Arc(pt, 4f, 0f, 360f); p.Fill(); }
        }

        void StanceSheet(VisualElement page, ResidentDef def, bool wide)
        {
            var hd = Add(page, "rm-org");
            hd.style.marginRight = 0;
            Text(hd, "입장 · 리바이어던에 대한 태도", "rm-l rm-org-text");
            Text(hd, $"{session.Date:yyyy.MM}", "rm-l rm-org-text");
            int dom = session.Dominant(def.Id);
            for (int i = 0; i < 4; i++)
            {
                float v = session.StanceValue(def.Id, (Stance)i);
                var row = Add(page, "rmc-bar-row");
                Text(row, Story.StanceName((Stance)i), "rm-l rmc-bar-n");
                var bar = Add(row, "rmc-bar");
                var fill = Add(bar, "rmc-bar-f");
                fill.style.width = Length.Percent(Mathf.Clamp(v, 0f, 100f));
                var ink = StanceInk(i);
                fill.style.backgroundColor = new Color(ink.r, ink.g, ink.b, 0.55f);
                var floor = Add(bar, "rmc-bar-floor");
                floor.style.left = Length.Percent(Story.StanceFloor);
                if (i == dom) { Mark(row, 1, i == 3); }
                var vl = Text(row, $"{v:0}", "rm-l rm-num rmc-bar-v");
                if (i == dom) vl.style.color = ink;
            }
            Text(page, StanceTrail(def.Id), "rm-l rmc-trail");
            var changes = session.StanceLog.Where(c => c.Id == def.Id).ToList();
            if (changes.Count > 0)
            {
                var c = changes.Last();
                Text(page, $"{OpsSession.Start.AddDays(c.Day):yyyy.MM.dd} {OpsSession.StanceLabel(c.To)}" + (string.IsNullOrEmpty(c.Reason) ? "" : $" ({c.Reason})"), "rm-l rmc-trail-s");
            }
            else
                Text(page, "아직 입장이 바뀐 적이 없습니다.", "rm-l rmc-trail-s");

            if (wide)
            {
                Text(page, $"입장을 나타내는 네 값은 매주 바뀝니다. 기분, 이 사람이 반기거나 싫어하는 정책, 통제 정책과 유도 정책의 비중, 숨은 통제를 얼마나 눈치채는지가 영향을 줍니다. 가장 높은 값이 {Story.StanceFloor:0}을 넘으면 그 값이 입장이 됩니다.", "rm-l rm-lead rmc-note");
                Sec(page, "입장 변화 기록");
                foreach (var ch in changes.AsEnumerable().Reverse().Take(6))
                {
                    var row = Add(page, "rmc-log");
                    Text(row, $"{OpsSession.Start.AddDays(ch.Day):yyyy.MM.dd}", "rm-l rm-code rmc-log-d");
                    Text(row, $"{OpsSession.StanceLabel(ch.From)} → {OpsSession.StanceLabel(ch.To)}", "rm-l rmc-log-c");
                    Text(row, ch.Reason, "rm-l rmc-log-r");
                }
                return;
            }

            Sec(page, "관계");
            var rels = Story.RelationsOf(def.Id).Take(3).ToList();
            var board = Add(page, "rmc-rel");
            if (rels.Count == 0) Text(board, "기록된 관계가 없습니다.", "rm-l rm-lead");
            var pins = new List<Vector2>();
            for (int i = 0; i < rels.Count; i++)
            {
                var other = Residents.Get(rels[i].A == def.Id ? rels[i].B : rels[i].A);
                float x = rels.Count == 1 ? 140f : 10f + i * (330f / Math.Max(1, rels.Count - 1));
                float y = i % 2 == 1 ? 16f : 4f;
                var pol = new Button(() => { featured = other.Id; sfx.Play(Cue.Select); RenderPage(); RefreshResident(); });
                pol.AddToClassList("rmc-polaroid");
                pol.style.left = x; pol.style.top = y;
                Tilt(pol, i % 2 == 0 ? -2.5f : 2f);
                var ph = Add(pol, "rmc-polaroid-ph");
                ph.style.backgroundImage = Kit4("face_" + other.Id);
                Text(pol, other.Name, "rm-l rmc-polaroid-n");
                Text(pol, OpsSession.StanceLabel(session.Dominant(other.Id)), "rm-l rmc-polaroid-s");
                pol.tooltip = rels[i].Text;
                pol.Query<VisualElement>().ForEach(e => { if (e != pol) e.pickingMode = PickingMode.Ignore; });
                board.Add(pol);
                pins.Add(new Vector2(x + 60f, y + 4f));
            }
            var thread = Add(board, "rmr-fill");
            thread.pickingMode = PickingMode.Ignore;
            thread.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D;
                for (int i = 0; i + 1 < pins.Count; i++)
                    Sag(p, pins[i], pins[i + 1], new Color32(192, 48, 42, 255), 2f, false);
            };
            foreach (var pt in pins) Pin(board, pt.x, pt.y);
        }

        void RelationSheet(VisualElement page, ResidentDef def)
        {
            Org(page, $"주민 파일 {FileCode(def)} · 관계");
            var rels = Story.RelationsOf(def.Id).ToList();
            if (rels.Count == 0) Text(page, "기록된 관계가 없습니다.", "rm-l rm-lead");
            foreach (var rel in rels)
            {
                var other = Residents.Get(rel.A == def.Id ? rel.B : rel.A);
                var row = new Button(() => { featured = other.Id; sfx.Play(Cue.Select); RenderPage(); RefreshResident(); });
                row.AddToClassList("rmc-relrow");
                Print(row, other.Id, "rmc-relrow-ph", -2f);
                var t = Add(row, "rmc-relrow-t");
                var n = Add(t, "rmc-relrow-h");
                Text(n, other.Name, "rm-l rmc-relrow-n");
                var st = Text(n, OpsSession.StanceLabel(session.Dominant(other.Id)), "rm-l rmc-stance");
                st.style.color = StanceInk(session.Dominant(other.Id));
                SetBorder(st, StanceInk(session.Dominant(other.Id)));
                Text(t, rel.Text, "rm-l rmc-relrow-d");
                row.Query<VisualElement>().ForEach(e => { if (e != row) e.pickingMode = PickingMode.Ignore; });
                page.Add(row);
            }
        }

        void StorySheet(VisualElement page, ResidentDef def)
        {
            Org(page, $"주민 파일 {FileCode(def)} · 이야기");
            Text(page, $"{def.Name}의 이야기", "rm-l rmc-name");
            Text(page, $"주제 '{def.Theme}'", "rm-l rm-lead");
            Sec(page, "장면");
            var arc = Story.Scenes.Where(s => s.Arc == def.Id).OrderBy(s => s.Step).ToList();
            if (arc.Count == 0) Text(page, "이 사람의 이야기는 아직 기록되지 않았습니다.", "rm-l rm-lead");
            foreach (var scene in arc)
            {
                bool seen = session.ScenesSeen.Contains(scene.Id);
                var sc = scene;
                var row = new Button(() => { if (!seen) return; sfx.Play(Cue.Select); ShowTranscript(sc); });
                row.AddToClassList("rmc-scene");
                row.EnableInClassList("rmc-scene--off", !seen);
                Text(row, $"{scene.Step}장", "rm-l rm-num rmc-scene-no");
                Text(row, seen ? scene.Title : "아직 일어나지 않았습니다", "rm-l rmc-scene-t");
                if (seen) Text(row, "다시 읽기 ›", "rm-l rm-code");
                row.Query<VisualElement>().ForEach(e => { if (e != row) e.pickingMode = PickingMode.Ignore; });
                page.Add(row);
            }
            Sec(page, "기록");
            Text(page, def.Bio, "rm-l rm-lead");
        }

        void TalkSheet(VisualElement page, ResidentDef def)
        {
            Org(page, "청취 기록 · 엿들은 대화");
            var talks = session.Overheard.AsEnumerable().Reverse()
                .Select(o => (o.Day, talk: Story.TalkOf(o.Id)))
                .Where(x => x.talk != null && (x.talk.A == def.Id || x.talk.B == def.Id)).Take(4).ToList();
            if (talks.Count == 0) Text(page, "아직 이 사람의 대화를 엿듣지 못했습니다.", "rm-l rm-lead");
            foreach (var (day, talk) in talks)
            {
                var other = Residents.Get(talk.A == def.Id ? talk.B : talk.A);
                Sec(page, $"{OpsSession.Start.AddDays(day):yyyy.MM.dd} · {other?.Name}{Josa.Gwa(other?.Name)}");
                foreach (var line in talk.Lines)
                    Text(page, $"{Residents.Get(line.Who == 0 ? talk.A : talk.B)?.Name}: {line.Text}", "rm-l rmc-tr-l");
            }
        }

        // ================================================================== facility: the drafting table

        static readonly (int u, int v)[] SiteBlocks = { (1, 1), (0, 1), (2, 1), (1, 0), (1, 2), (0, 0), (2, 2), (0, 2), (2, 0) };
        const float BpA = 124f, BpTop = 104f, BpCx = 498f, BpStep = 1.25f;

        static Vector2 BpAt(float u, float v, float z) => new Vector2(BpCx + (u - v) * BpA, BpTop + (u + v) * BpA * 0.5f - z * BpA);

        void RoomFacility(VisualElement head, VisualElement body)
        {
            if (!session.ZoneOpen(buildZone)) buildZone = 3;
            int zone = buildZone;
            var zdef = Society.Zones[zone];
            var all = Facilities.All.OrderBy(f => f.Perk != null && !session.Perks.Contains(f.Perk)).ThenBy(FacilityKind).ToList();
            var usable = all.Where(f => f.Perk == null || session.Perks.Contains(f.Perk)).ToList();
            if (!usable.Any(f => f.Id == selectedFacility))
                selectedFacility = (usable.FirstOrDefault(f => OpsSession.Suits(f.Id, zone)) ?? usable[0]).Id;
            var def = Facilities.Get(selectedFacility);
            var fits = FacilityModules.For(def.Id, zone).ToList();
            if (!fits.Any(m => m.Id == selectedModule))
                selectedModule = fits.FirstOrDefault()?.Id;
            int sites = Math.Min(SiteBlocks.Length, session.ZoneSlots);
            var built = Enumerable.Range(0, session.Built.Count).Where(i => session.BuiltZone[i] == zone).ToList();
            int next = built.Count < sites ? built.Count : -1;
            bool suits = OpsSession.Suits(def.Id, zone);

            var top = RoomPage(head, body, "시설", $"{zdef.Name} · 설계 탁자 · 시설 자리 {sites}곳 중 {Math.Max(0, sites - built.Count)}곳 비어 있음");
            var tabs = Add(top, "rm-tabs");
            for (int z = 0; z < session.Zones; z++)
            {
                if (!session.ZoneOpen(z)) continue;
                int at = z;
                RoomTab(tabs, Society.Zones[z].Name.Replace(" 지구", ""), z == zone, () => { buildZone = at; CenterOn(at); RenderPage(); }, "tut-zone-" + z);   // OpsTutorial.cs
            }

            // ---- the facility list
            var list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("rmf-list");
            body.Add(list);
            foreach (var f in all)
            {
                var fd = f;
                bool locked = f.Perk != null && !session.Perks.Contains(f.Perk);
                var card = new Button(() => { if (locked) return; selectedFacility = fd.Id; selectedModule = null; sfx.Play(Cue.Select); RenderPage(); });
                card.AddToClassList("rmf-item");
                card.name = "tut-fac-" + f.Id;   // OpsTutorial.cs
                card.EnableInClassList("rmf-item--sel", f.Id == selectedFacility);
                card.EnableInClassList("rmf-item--off", locked);
                Art(card, "Facility/" + f.Id, "rmf-item-ph");
                var t = Add(card, "rmf-item-t");
                Text(t, f.Name, "rm-l rmf-item-n");
                Text(t, locked ? "설계도가 필요합니다" : $"행정력 {f.Cost:0}" + (f.Upkeep > 0 ? $" · 유지 {f.Upkeep:0}/주" : ""), "rm-l rmf-item-s");
                if (!locked && OpsSession.Suits(f.Id, zone)) Text(card, "궁합", "rm-l rm-ok rmf-item-fit");
                card.Query<VisualElement>().ForEach(e => { if (e != card) e.pickingMode = PickingMode.Ignore; });
                list.Add(card);
            }

            // ---- the drafting table and the blueprint
            var table = Add(body, "rmf-table");
            var bp = Add(table, "rmf-bp");
            var rnd = new System.Random(zone * 97 + 13);
            var boxes = new List<(float u0, float v0, float u1, float v1, float h, int kind)>();
            var siteAt = new Dictionary<(int, int), int>();
            for (int k = 0; k < sites; k++) siteAt[SiteBlocks[k]] = k;
            float tall = zone == 2 ? 0.45f : zone == 1 ? 0.3f : 0f;
            for (int bu = 0; bu < 3; bu++)
                for (int bv = 0; bv < 3; bv++)
                {
                    float u = bu * BpStep, v = bv * BpStep;
                    if (siteAt.TryGetValue((bu, bv), out int k))
                    {
                        int kind = k < built.Count ? 1 : k == next ? 2 : 3;
                        boxes.Add((u + 0.2f, v + 0.2f, u + 0.8f, v + 0.8f, kind == 1 ? 0.36f : kind == 2 ? 0.3f : 0f, kind));
                        continue;
                    }
                    for (int q = 0; q < 4; q++)
                    {
                        if (rnd.NextDouble() < 0.25) continue;
                        float qu = u + (q % 2) * 0.52f + 0.05f, qv = v + (q / 2) * 0.52f + 0.05f;
                        boxes.Add((qu, qv, qu + 0.4f, qv + 0.4f, 0.12f + (float)rnd.NextDouble() * (0.42f + tall), 0));
                    }
                }
            boxes.Sort((a, b) => (a.u0 + a.v0).CompareTo(b.u0 + b.v0));
            bp.generateVisualContent += ctx => DrawBlueprint(ctx, boxes, siteAt.Where(s => s.Value == next).Select(s => s.Key).ToList());
            // site labels
            foreach (var kv in siteAt)
            {
                int k = kv.Value;
                var (bu, bv) = kv.Key;
                var at = BpAt(bu * BpStep + 0.5f, bv * BpStep + 0.5f, 0.55f);
                string what = k < built.Count ? Facilities.Get(session.Built[built[k]]).Name : k == next ? "착공 예정지" : "빈 자리";
                var l = Text(bp, $"{k + 1} · {what}", "rm-l rmf-site" + (k == next ? " rmf-site--next" : k < built.Count ? " rmf-site--built" : ""));
                l.style.left = at.x - 60f; l.style.top = at.y - 26f;
                l.pickingMode = PickingMode.Ignore;
                if (k == next)
                {
                    var mk = Mark(bp, 1, false);
                    mk.AddToClassList("rm-mk--abs");
                    var g = BpAt(bu * BpStep + 0.5f, bv * BpStep + 1.25f, 0f);
                    mk.style.left = g.x + 24f; mk.style.top = g.y - 20f;
                }
            }
            // the title block (with the facilities standing here and their 철거 keys)
            var tb = Add(bp, "rmf-titleblock");
            Text(tb, $"섹터 알파 · {zdef.Name}", "rm-l rmf-tb-h");
            void Tb(string k, string v) { var r = Add(tb, "rmf-tb-r"); Text(r, k, "rm-l rmf-tb-k"); Text(r, v, "rm-l rmf-tb-v"); }
            Tb("긴장도", $"{session.ZoneTension[zone]:0} · {Tension.StageNames[session.TensionStage(zone)]}");
            Tb("인구", $"{session.ZonePop[zone]:N0}명");
            Tb("시설 자리", $"{sites}곳 중 {built.Count}곳 사용");
            Tb("도면 번호", $"SA-{zone + 1:00}-{session.Date:yyyy-MM}");
            foreach (int i in built)
            {
                int bi = i;
                var r = Add(tb, "rmf-tb-r");
                var m = session.ModuleOf(i);
                Text(r, $"{built.IndexOf(i) + 1} · {Facilities.Get(session.Built[i]).Name}" + (m != null ? $" · {m.Name}" : ""), "rm-l rmf-tb-k rmf-tb-k--wide");
                var x = new Button(() => { session.Demolish(bi); sfx.Play(Cue.Click); Refresh(); RenderPage(); }) { text = "철거" };
                x.AddToClassList("rmf-tb-x");
                r.Add(x);
            }
            Add(table, "rmf-ruler").pickingMode = PickingMode.Ignore;
            var pencil = Add(table, "rmf-pencil");
            pencil.pickingMode = PickingMode.Ignore;
            Tilt(pencil, -24f);

            // ---- the application on its clipboard
            bool can = session.CanBuild(def.Id, zone, out var reason);
            var clip = Add(body, "rmf-clip");
            Tilt(clip, 0.6f);
            var form = Add(clip, "rm-paper rmf-form");
            Add(clip, "rmr-metal rmf-metal").pickingMode = PickingMode.Ignore;
            Org(form, "세계연합 · 섹터 알파 감독국");
            Text(form, "착공 신청서", "rm-l rmr-h2");
            Text(form, $"{def.Name} · {zdef.Name}" + (next >= 0 ? $" {next + 1}번 자리" : ""), "rm-l rm-lead");
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("rmf-scroll");
            form.Add(scroll);
            var c = scroll.contentContainer;
            Sec(c, "1. 시설");
            Row(c, "짓는 곳", next >= 0 ? $"{zdef.Name} · {next + 1}번 자리" : $"{zdef.Name} · 빈 자리 없음", next >= 0 ? "" : "rm-bad");
            Row(c, "건설 비용", $"행정력 {def.Cost:0} (지금 {session.Energy:0})", session.Energy < def.Cost ? "rm-bad" : "");
            Row(c, "유지비", def.Upkeep > 0 ? $"행정력 {def.Upkeep:0} / 주" : "없음");
            Row(c, "지구 궁합", suits ? $"{zdef.Name}에서 효과 ×1.5" : "보통 (×1)", suits ? "rm-good" : "");
            Row(c, "내용", def.Description);
            int sec = 2;
            if (fits.Count > 0)
            {
                Sec(c, $"{sec++}. 모듈 · 하나를 고릅니다");
                foreach (var m in fits)
                {
                    var mm = m;
                    var b = new Button(() => { selectedModule = mm.Id; sfx.Play(Cue.Select); RenderPage(); });
                    b.AddToClassList("rmf-mod");
                    Add(b, "rmf-check" + (m.Id == selectedModule ? " rmf-check--on" : ""));
                    var mt = Add(b, "rmf-mod-t");
                    Text(mt, m.Name, "rm-l rmf-mod-n");
                    float push = m.Push * (suits ? 1.5f : 1f);
                    Text(mt, $"{Society.Get(m.Group).Name} 만족 매주 +{push:0.0#} · {m.Text}", "rm-l rmf-mod-s");
                    b.Query<VisualElement>().ForEach(e => { if (e != b) e.pickingMode = PickingMode.Ignore; });
                    c.Add(b);
                }
            }
            Sec(c, $"{sec}. 지은 뒤 · {FxWeeks}주");
            if (def.Power > 0) Row(c, "행정력", $"+{def.Power:0} / 주", "rm-good");
            if (def.Info > 0) Row(c, "정보", $"+{def.Info:0} / 주", "rm-good");
            string module = selectedModule;
            var fx = CharterFx($"f:{def.Id}@{zone}#{module}", s => s.ForceBuild(def.Id, zone, module));
            FxRows(c, fx);
            var who = Residents.Cast.FirstOrDefault(r => Society.HomeOf(r.Id) == zone);
            if (who != null)
            {
                var card = Add(c, "rmf-who");
                Print(card, who.Id, "rmf-who-ph", -2f);
                var wt = Add(card, "rmf-who-t");
                Text(wt, $"{who.Name} · 이 지구 주민", "rm-l rmf-who-n");
                Text(wt, $"“{session.Line(who) ?? who.Theme}”", "rm-l rmf-who-q");
            }

            var foot = Add(form, "rmr-foot rmf-foot");
            var round = Add(foot, "rmr-stamp rmf-stamp" + (can ? "" : " rmf-stamp--no"));
            round.pickingMode = PickingMode.Ignore;
            Tilt(round, -12f);
            Text(round, "감독국", "rm-l rmr-stamp-s");
            Text(round, can ? "착공 가능" : "보류", "rm-l rmr-stamp-b");
            Text(round, $"{session.Date:yyyy.MM.dd}", "rm-l rmr-stamp-s rm-num");
            Add(foot, "rm-tabs-gap").pickingMode = PickingMode.Ignore;
            if (can)
            {
                var go = new Button(() =>
                {
                    session.Build(def.Id, zone, selectedModule); sfx.Play(Cue.Assign);
                    var m = FacilityModules.Get(def.Id, selectedModule);
                    Banner(BannerKind.Info, "시설 건설", def.Name + (m != null ? $" · {m.Name}" : ""), zdef.Name, 2.6f);
                    Refresh(); RenderPage();
                }) { text = "착공 승인", name = "tut-build" };   // OpsTutorial.cs
                go.AddToClassList("rm-press");
                foot.Add(go);
            }
            else
                Text(foot, reason, "rm-l rmr-foot-state rm-bad");

            // ---- the film
            var film = Film(Add(body, "rmf-film-at"), $"{session.Date:yyyy-MM-dd}", "rm-film--block");
            FilmRow(film, 1, next >= 0 ? $"{next + 1}번 자리 · {def.Name}" : "빈 자리 없음", next >= 0 ? $"지은 뒤 {FxWeeks}주: {FxSummary(fx)}" : "이 지구의 시설 자리를 다 썼습니다", next < 0);
            if (!can) FilmRow(film, 2, "착공할 수 없음", reason, true);
            else FilmRow(film, 2, $"{zdef.Name} 긴장도", $"{session.ZoneTension[zone]:0} · {Tension.StageNames[session.TensionStage(zone)]} · 지구에 선 시설은 그 지구의 긴장을 낮춥니다", session.TensionStage(zone) >= 3);

            Vignette(body);
            ZeroRoom(body);
        }

        static void DrawBlueprint(MeshGenerationContext ctx, List<(float u0, float v0, float u1, float v1, float h, int kind)> boxes, List<(int u, int v)> nextBlocks)
        {
            var p = ctx.painter2D;
            var line = new Color(0.93f, 0.96f, 1f, 0.78f);
            var faint = new Color(0.93f, 0.96f, 1f, 0.28f);
            // paper grid
            p.lineWidth = 1f;
            p.strokeColor = new Color(1f, 1f, 1f, 0.07f);
            for (float x = 0; x < 1000f; x += 24f) { p.BeginPath(); p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, 620f)); p.Stroke(); }
            for (float y = 0; y < 620f; y += 24f) { p.BeginPath(); p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(1000f, y)); p.Stroke(); }

            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color? fill, Color stroke, float w)
            {
                p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.LineTo(c); p.LineTo(d); p.ClosePath();
                if (fill.HasValue) { p.fillColor = fill.Value; p.Fill(); }
                p.strokeColor = stroke; p.lineWidth = w; p.lineJoin = LineJoin.Round; p.Stroke();
            }
            void DashQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color stroke, float w)
            {
                Line(p, a, b, stroke, w, true); Line(p, b, c, stroke, w, true); Line(p, c, d, stroke, w, true); Line(p, d, a, stroke, w, true);
            }
            // the district's plot and its blocks (streets between them)
            float end = 2f * BpStep + 1f;
            Quad(BpAt(-0.15f, -0.15f, 0), BpAt(end + 0.15f, -0.15f, 0), BpAt(end + 0.15f, end + 0.15f, 0), BpAt(-0.15f, end + 0.15f, 0), new Color(1f, 1f, 1f, 0.03f), line, 2f);
            for (int bu = 0; bu < 3; bu++)
                for (int bv = 0; bv < 3; bv++)
                {
                    float u = bu * BpStep, v = bv * BpStep;
                    Quad(BpAt(u, v, 0), BpAt(u + 1, v, 0), BpAt(u + 1, v + 1, 0), BpAt(u, v + 1, 0), null, faint, 1.2f);
                }
            // the next site: a red ring on the ground
            foreach (var (bu, bv) in nextBlocks)
            {
                float cu = bu * BpStep + 0.5f, cv = bv * BpStep + 0.5f;
                p.strokeColor = new Color(0.9f, 0.27f, 0.22f, 0.95f); p.lineWidth = 3f;
                p.BeginPath();
                for (int i = 0; i <= 48; i++)
                {
                    float t = i / 48f * Mathf.PI * 2f;
                    var pt = BpAt(cu + Mathf.Cos(t) * 0.62f, cv + Mathf.Sin(t) * 0.62f, 0);
                    if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.Stroke();
            }
            foreach (var b in boxes)
            {
                var (u0, v0, u1, v1, h, kind) = b;
                if (kind == 3)
                {
                    DashQuad(BpAt(u0, v0, 0), BpAt(u1, v0, 0), BpAt(u1, v1, 0), BpAt(u0, v1, 0), new Color(1f, 1f, 1f, 0.55f), 1.5f);
                    continue;
                }
                if (kind == 2)
                {
                    var hol = new Color(1f, 1f, 1f, 0.8f);
                    DashQuad(BpAt(u0, v0, h), BpAt(u1, v0, h), BpAt(u1, v1, h), BpAt(u0, v1, h), hol, 1.5f);
                    DashQuad(BpAt(u0, v1, 0), BpAt(u1, v1, 0), BpAt(u1, v1, h), BpAt(u0, v1, h), hol, 1.5f);
                    DashQuad(BpAt(u1, v0, 0), BpAt(u1, v1, 0), BpAt(u1, v1, h), BpAt(u1, v0, h), hol, 1.5f);
                    continue;
                }
                bool mine = kind == 1;
                var stroke = mine ? new Color(1f, 1f, 1f, 0.98f) : line;
                float w = mine ? 2.4f : 1.3f;
                // wireframe on the blueprint: faces in the paper's blue (so lines behind stay hidden), white ink lines
                Quad(BpAt(u0, v1, 0), BpAt(u1, v1, 0), BpAt(u1, v1, h), BpAt(u0, v1, h), mine ? new Color32(48, 92, 160, 255) : new Color32(29, 68, 131, 255), stroke, w);
                Quad(BpAt(u1, v0, 0), BpAt(u1, v1, 0), BpAt(u1, v1, h), BpAt(u1, v0, h), mine ? new Color32(42, 84, 150, 255) : new Color32(28, 66, 128, 255), stroke, w);
                Quad(BpAt(u0, v0, h), BpAt(u1, v0, h), BpAt(u1, v1, h), BpAt(u0, v1, h), mine ? new Color32(58, 104, 172, 255) : new Color32(31, 71, 135, 255), stroke, w);
            }
        }

        // ================================================================== log: the teleprinter roll

        [NonSerialized] int logFilter;
        static readonly string[] LogFilters = { "전체", "사건", "정책", "연구", "연쇄", "지구" };

        static (string word, string cls) LogKind(string text)
        {
            if (text.StartsWith("[연쇄]")) return ("연쇄", "rml-k--chain");
            if (text.Length > 8 && char.IsDigit(text[0]) && text.Contains("월 결산")) return ("결산", "rml-k--misc");
            if (text.StartsWith("정책")) return ("정책", "rml-k--policy");
            if (text.StartsWith("연구")) return ("연구", "rml-k--research");
            if (text.StartsWith("목표") || text.StartsWith("세계연합") || text.StartsWith("설계도") || text.Contains("지시")) return ("지시", "rml-k--dir");
            if (text.StartsWith("착공") || text.StartsWith("완공") || text.StartsWith("시설") || text.StartsWith("철거") || text.Contains("통제 불능") ||
                text.Contains("통제 회복") || text.Contains("지구")) return ("지구", "rml-k--zone");
            if (text.StartsWith("[") || text.StartsWith("대응") || text.StartsWith("관찰 대응")) return ("사건", "rml-k--event");
            if (text.StartsWith("입장 변화") || text.StartsWith("관찰 기록")) return ("주민", "rml-k--people");
            return ("기록", "rml-k--misc");
        }

        static DateTime LogDate(string line) =>
            line.Length >= 10 && DateTime.TryParseExact(line.Substring(0, 10), "yyyy.MM.dd", null, System.Globalization.DateTimeStyles.None, out var d) ? d : DateTime.MinValue;

        void RoomLog(VisualElement head, VisualElement body)
        {
            int tab = subPage.TryGetValue(Page.Log, out var t0) ? t0 : 0;
            var top = RoomPage(head, body, "기록", tab == 1 ? "목표 · 세계연합 지시 기록" : $"운영 일지 · {session.Date:yyyy}년 {session.Date.Month}월");
            var tabs = Add(top, "rm-tabs");
            RoomTab(tabs, "운영 기록", tab == 0, () => { subPage[Page.Log] = 0; RenderPage(); });
            RoomTab(tabs, "목표", tab == 1, () => { subPage[Page.Log] = 1; RenderPage(); });
            if (tab == 1)
            {
                var sheet = Add(body, "rm-pg-legacy pg2-legacy");
                var main = Add(sheet, "pg-main");
                RenderGoalLog(main);
                ZeroLabels(sheet);
                Vignette(body);
                ZeroRoom(top);
                return;
            }

            var entries = Enumerable.Reverse(session.Log).Take(120)
                .Select(l => { int sp = l.IndexOf(' '); string text = sp > 0 ? l.Substring(sp + 1) : l; return (date: LogDate(l), text, kind: LogKind(text)); })
                .ToList();

            // ---- the filter keys
            var keys = Add(body, "rml-keys");
            for (int i = 0; i < LogFilters.Length; i++)
            {
                int at = i;
                var k = new Button(() => { logFilter = at; sfx.Play(Cue.Click); RenderPage(); }) { text = LogFilters[i] };
                k.AddToClassList("rm-btn");
                k.AddToClassList("rml-key");
                k.EnableInClassList("rml-key--on", logFilter == i);
                keys.Add(k);
            }

            // ---- the calendar of this month
            var date = session.Date;
            var cal = Paper(body, "rml-cal");
            Tilt(cal.parent, -2f);
            var ch = Add(cal, "rm-org");
            ch.style.marginRight = 0;
            Text(ch, "섹터 알파 관제실", "rm-l rm-org-text");
            Text(ch, "운영 달력", "rm-l rm-org-text");
            var first = new DateTime(date.Year, date.Month, 1);
            int left = (first.AddMonths(1) - date.Date).Days;
            var title = Add(cal, "rml-cal-title");
            Text(title, $"{date.Year}년 {date.Month}월", "rm-l rml-cal-t");
            Text(title, $"결산까지 {left}일", "rm-l rml-cal-s");
            var week = Add(cal, "rml-week rml-week--head");
            foreach (var w in new[] { "일", "월", "화", "수", "목", "금", "토" }) Text(week, w, "rm-l rml-wd");
            int lead = (int)first.DayOfWeek, days = DateTime.DaysInMonth(date.Year, date.Month);
            var month = entries.Where(e => e.date.Year == date.Year && e.date.Month == date.Month).ToList();
            int cells = (lead + days + 6) / 7 * 7;
            for (int cell = 0; cell < cells; cell++)
            {
                if (cell % 7 == 0) week = Add(cal, "rml-week");
                var c = Add(week, "rml-cell");
                int day = cell - lead + 1;
                if (day < 1 || day > days) continue;
                c.EnableInClassList("rml-cell--today", day == date.Day);
                Text(c, day.ToString(), "rm-l rml-cell-n");
                var here = month.Where(e => e.date.Day == day).Select(e => e.kind.word).ToList();
                if (here.Contains("연쇄")) Add(c, "rml-ring");
                var dots = Add(c, "rml-dots");
                foreach (var (word, cls) in new[] { ("사건", "rml-dot--event"), ("정책", "rml-dot--policy"), ("연구", "rml-dot--research"), ("지구", "rml-dot--zone") })
                    if (here.Contains(word)) Add(dots, "rml-dot " + cls);
            }
            var legend = Add(cal, "rml-legend");
            foreach (var (word, cls) in new[] { ("사건", "rml-dot--event"), ("정책", "rml-dot--policy"), ("연구", "rml-dot--research"), ("지구", "rml-dot--zone") })
            {
                Add(legend, "rml-dot " + cls);
                Text(legend, word, "rm-l rml-legend-t");
            }
            Add(legend, "rml-ring rml-ring--legend");
            Text(legend, "연쇄", "rm-l rml-legend-t");

            // ---- the teleprinter
            var printer = Add(body, "rml-printer");
            Text(printer, "TELEPRINTER · LEVIATHAN 운영 기록", "rm-l rml-printer-t");
            Add(printer, "rml-printer-led");
            var roll = Add(body, "rm-telex rml-roll");
            var hl = Add(roll, "rm-holes"); hl.style.left = 8;
            var hr = Add(roll, "rm-holes"); hr.style.right = 8;
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("rml-scroll");
            roll.Add(scroll);
            var list = scroll.contentContainer;
            string want = logFilter == 0 ? null : LogFilters[logFilter];
            int shown = 0;
            foreach (var e in entries)
            {
                if (e.kind.word == "결산")
                {
                    var cut = Add(list, "rml-cut");
                    Text(cut, e.text.Replace(". ", " · ").TrimEnd('.'), "rm-l rml-cut-t");
                    continue;
                }
                if (want != null && e.kind.word != want) continue;
                if (++shown > 80) continue;
                var row = Add(list, "rml-row");
                bool chain = e.kind.word == "연쇄";
                row.EnableInClassList("rml-row--chain", chain);
                row.EnableInClassList("rml-row--hl", e.text.Contains("위험") || e.text.Contains("심각") || e.text.Contains("통제 불능"));
                Text(row, e.date == DateTime.MinValue ? "" : $"{e.date:MM.dd}", "rm-l rml-date");
                Text(row, e.kind.word, "rm-l rml-k " + e.kind.cls);
                Text(row, chain ? e.text.Substring(4).Trim() : e.text, "rm-l rml-text");
            }
            if (shown == 0) Text(list, "이 종류의 기록은 아직 없습니다.", "rm-l rml-text rml-empty");

            // ---- the directive binder
            var binder = Add(body, "rml-binder");
            for (int i = 0; i < 3; i++) Add(binder, "rml-ring-b").style.top = 60 + i * 210;
            var paper = Add(binder, "rm-paper rml-dir");
            Org(paper, $"세계연합 지시 · {Quarter(date)}");
            var g = session.Directive;
            if (g != null)
            {
                var gd = g.Def;
                var pr = session.ProgressOf(g);
                Text(paper, gd.Title, "rm-l rml-dir-t");
                Text(paper, gd.Text, "rm-l rm-lead");
                var bar = Add(paper, "rml-prog");
                var fill = Add(bar, "rml-prog-f");
                fill.style.width = Length.Percent(pr.Ratio * 100f);
                if (pr.Met) fill.AddToClassList("rml-prog-f--met");
                var pl = Add(paper, "rml-prog-l");
                Text(pl, $"지금 {pr.Text}", "rm-l rm-code");
                var due = OpsSession.Start.AddDays(g.DueDay).AddDays(-1);
                Text(pl, $"{due.Month}월 {due.Day}일 판정 · {Math.Max(0, (g.DueDay - session.Day + 6) / 7)}주 남음", "rm-l rm-code");
                Row(paper, "보상", gd.RewardText, "rm-good");
                Row(paper, "실패", gd.PenaltyText, "rm-bad");
                var more = new Button(() => { sfx.Play(Cue.Select); ShowGoal(g); }) { text = "지시서 전체 보기" };
                more.AddToClassList("rm-btn");
                more.AddToClassList("rml-more");
                paper.Add(more);
            }
            else
                Text(paper, session.DirectiveOffer != null ? "이번 분기의 지시가 도착해 고르기를 기다립니다." : "이번 분기에 받은 지시가 없습니다. 다음 분기가 시작되면 새 지시를 고를 수 있습니다.", "rm-l rm-lead rml-none");
            Sec(paper, "지난 결과");
            var past = session.GoalResults.AsEnumerable().Reverse().Where(r => r.Def != null).Take(3).ToList();
            if (past.Count == 0) Text(paper, "아직 판정된 지시가 없습니다.", "rm-l rm-lead");
            foreach (var r in past)
            {
                var row = Add(paper, "rml-past");
                var tx = Add(row, "rml-past-t");
                Text(tx, r.Def.Title, "rm-l rml-past-n");
                Text(tx, $"{Quarter(OpsSession.Start.AddDays(r.Day))} · {OpsSession.Start.AddDays(r.Day):yyyy.MM.dd} 판정", "rm-l rm-code");
                var st = Text(row, r.Success ? "달 성" : "실 패", "rm-l rml-past-st " + (r.Success ? "rm-ok" : "rm-no"));
                Tilt(st, -6f);
            }

            // ---- the film
            var film = Film(Add(body, "rml-film-at"), $"{date:yyyy-MM-dd}", "rm-film--block");
            film.Q<Label>(className: "rm-film-k").text = "LEVIATHAN 판독 · 이번 달";
            int Count(string w) => month.Count(e => e.kind.word == w);
            FilmRow(film, 1, "기록", $"{month.Count}줄 · 사건 {Count("사건")} · 정책 {Count("정책")} · 연구 {Count("연구")} · 지구 {Count("지구")}", false);
            var lastChain = month.FirstOrDefault(e => e.kind.word == "연쇄");
            FilmRow(film, 2, "연쇄", lastChain.text != null ? lastChain.text.Substring(4).Trim() : "이번 달에는 앞선 결정이 불러온 사건이 없습니다", lastChain.text != null);

            Vignette(body);
            ZeroRoom(body);
        }
    }
}

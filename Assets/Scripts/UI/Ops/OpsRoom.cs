using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The control-room trial across the game (2026-12-21; mock-ups Tools/Mockups/, docs/Dialog.md). One switch, roomTrial:
    //  - the skin (RoomSkin.uss, root class .rm-skin) lays the room's materials over the main HUD, the pages and the old modals;
    //  - rebuilt windows on the room frame (RoomFrame.uxml): the event (OpsRoomEvent.cs), its result, the World Union directives;
    //  - the monthly report's summary tab as the stapled World Union report with a reading sheet and the chain cards.
    // Rules of the film: one reading sheet per screen, numbered rows matched by number marks on the paper, a warning is a red row.
    // Styles Room.uss (rm-*), textures Resources/UiKit4 (python Tools/Art/room_ui.py). Keep the tut-* names.
    public partial class OpsScreen
    {
        [SerializeField] bool roomTrial = true;

        StyleSheet RoomSheet()
        {
            var sheet = Resources.Load<StyleSheet>("UI/Room");
            if (sheet != null && !root.styleSheets.Contains(sheet))
                root.styleSheets.Add(sheet);
            return sheet;
        }

        // called at the end of BuildMainHud, after Pages.uss, so the skin's rules win their ties
        void ApplyRoomSkin()
        {
            // Code-drawn icons, rings and charts read this when they paint (statics survive play mode: set it either way).
            Palette.Room = roomTrial;
            Sector.ModelCity.ModelCity.TealNight = roomTrial;
            if (!roomTrial)
                return;
            RoomSheet();
            var skin = Resources.Load<StyleSheet>("UI/RoomSkin");
            if (skin != null && !root.styleSheets.Contains(skin))
                root.styleSheets.Add(skin);
            root.AddToClassList("rm-skin");
        }

        // the room frame on the overlay: desk, lamp, plate; returns the content area
        VisualElement OpenRoom(string badge, string sub, bool alarm = false, bool brass = true)
        {
            var tree = Resources.Load<VisualTreeAsset>("UI/RoomFrame");
            if (tree == null || RoomSheet() == null)
                return null;
            if (zoneCard != null)   // the district ledger sits on the root, over the overlay
                CloseZoneCard();
            overlay.Clear();
            overlay.style.display = DisplayStyle.Flex;
            overlayOpen = true;
            tree.CloneTree(overlay);
            var room = overlay.Q("room-frame");
            var holder = room.parent;
            if (holder != overlay)
            {
                holder.style.position = Position.Absolute;
                holder.style.left = holder.style.top = holder.style.right = holder.style.bottom = 0;
            }
            var b = room.Q<Label>("badge");
            b.text = badge;
            if (brass) b.AddToClassList("rm-badge--brass");
            room.Q<Label>("plate-sub").text = sub;
            room.Q("alarm").style.display = alarm ? DisplayStyle.Flex : DisplayStyle.None;
            ZeroRoom(room);
            RoomLights(room);
            return room.Q("content");
        }

        static void ZeroRoom(VisualElement e) => e.Query<Label>().ForEach(l => l.AddToClassList("rm-l"));

        // The cursor's light (2026-12-23, the user's call: instead of a fixed vignette that leaves only the middle lit, the room
        // is evenly dim and a soft round light follows the pointer). Each .rm-light (UXML or code) is registered here and moved
        // every frame so its middle sits on the pointer; its child .rm-light-pool is the warm lamp glow. Texture light_hole.
        readonly List<VisualElement> roomLights = new List<VisualElement>();
        const float RoomLightSize = 4400f;

        void RoomLights(VisualElement scope)
        {
            scope?.Query(className: "rm-light").ForEach(l =>
            {
                l.pickingMode = PickingMode.Ignore;
                if (l.childCount == 0)
                    Add(l, "rm-light-pool").pickingMode = PickingMode.Ignore;
                if (!roomLights.Contains(l))
                    roomLights.Add(l);
            });
        }

        void TickRoomLights()
        {
            if (roomLights.Count == 0 || root?.panel == null)
                return;
            roomLights.RemoveAll(l => l.panel == null);
            Vector2 at = new Vector2(960, 540);
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                var mp = mouse.position.ReadValue();
                at = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(mp.x, Screen.height - mp.y));
                // a pointer outside the game view would slide the light's edge into the room: keep it inside
                var bounds = root.worldBound;
                at = new Vector2(Mathf.Clamp(at.x, bounds.xMin, bounds.xMax), Mathf.Clamp(at.y, bounds.yMin, bounds.yMax));
            }
            foreach (var l in roomLights)
            {
                if (l.parent == null || l.resolvedStyle.display == DisplayStyle.None)
                    continue;
                var local = l.parent.WorldToLocal(at);
                l.style.left = local.x - RoomLightSize / 2;
                l.style.top = local.y - RoomLightSize / 2;
            }
        }

        VisualElement Paper(VisualElement parent, string extra)
        {
            var wrap = Add(parent, "rm-sheet-wrap " + extra);
            Add(wrap, "rm-shadow").pickingMode = PickingMode.Ignore;
            return Add(wrap, "rm-paper");
        }

        void Org(VisualElement paper, string text)
        {
            var org = Add(paper, "rm-org");
            org.style.marginRight = 0;
            Text(org, text, "rm-l rm-org-text");
            Add(org, "rm-barcode");
        }

        void Sec(VisualElement parent, string text)
        {
            var sec = Add(parent, "rm-sec");
            sec.style.marginTop = 16;
            Text(sec, text, "rm-l rm-sec-label");
            Add(sec, "rm-sec-line");
        }

        VisualElement Row(VisualElement parent, string key, string value, string valueClass = "")
        {
            var row = Add(parent, "rm-row");
            Text(row, key, "rm-l rm-row-key").style.width = 96;
            Text(row, value, "rm-l rm-row-val " + valueClass);
            return row;
        }

        VisualElement Film(VisualElement parent, string time, string extra = "")
        {
            var film = Add(parent, "rm-film " + extra);
            Add(film, "rm-tape rm-tape--l");
            Add(film, "rm-tape rm-tape--r");
            var head = Add(film, "rm-film-head");
            Text(head, "LEVIATHAN 판독", "rm-l rm-film-k");
            Text(head, time, "rm-l rm-film-k");
            return film;
        }

        static Label Mark(VisualElement parent, int n, bool bad) => Text(parent, n.ToString(), "rm-l rm-mk" + (bad ? " rm-mk--bad" : ""));

        string ClockText()
        {
            float h = Mathf.Clamp01(dayClock / DaySeconds) * 24f;
            return $"{(int)h:00}:{(int)(h % 1 * 60):00}";
        }

        // ------------------------------------------------------------------ event result: forecast against what happened

        bool ShowRoomOutcome(string title, string result, EventOutcome outcome, float[] low, float[] high, float[] actualFx, float zoneBefore, int zone)
        {
            var content = OpenRoom("대응 결과", "예측과 실제를 나란히 남깁니다");
            if (content == null)
                return false;
            var res = Add(content, "rm-res");
            var paper = Paper(res, "rm-res-paper");
            Org(paper, "세계연합 감독국 · 섹터 알파 관제실 · 대응 기록");
            Text(paper, $"{session.Date:yyyy-MM-dd} {ClockText()}", "rm-l rm-code");
            Text(paper, title, "rm-l rm-h1");
            Text(paper, result, "rm-l rm-para");

            var film = Film(Add(res, "rm-res-side"), ClockText(), "rm-film--block");
            int n = 0;
            if (outcome != null && low != null && actualFx != null)
            {
                Sec(paper, $"{OpsTuning.ImpactWeeks}주 뒤 도시 평가 지표의 예측과 실제 결과");
                for (int i = 0; i < low.Length; i++)
                {
                    float a = (float)Math.Round(low[i], 1), b = (float)Math.Round(high[i], 1), v = (float)Math.Round(actualFx[i], 1);
                    if (a == 0f && b == 0f && v == 0f)
                        continue;
                    var row = Add(paper, "rm-oc-row");
                    Text(row, ImpactName(i), "rm-l rm-oc-name");
                    Text(row, a == b ? $"예측 {Signed0(a)}" : $"예측 {Signed0(a)} ~ {Signed0(b)}", "rm-l rm-oc-range rm-num");
                    // the range as a band on a track from the lowest to the highest of the three, the outcome as a tick
                    var track = Add(row, "rm-oc-track");
                    float lo = Math.Min(a, Math.Min(b, v)) - 0.1f, hi = Math.Max(a, Math.Max(b, v)) + 0.1f;
                    float P(float x) => (x - lo) / (hi - lo) * 100f;
                    var band = Add(track, "rm-oc-band");
                    band.style.left = Length.Percent(P(a));
                    band.style.width = Length.Percent(Math.Max(1.5f, P(b) - P(a)));
                    Add(track, "rm-oc-dot").style.left = Length.Percent(P(v));
                    float t = b - a > 0.001f ? (v - a) / (b - a) : 0.5f;
                    bool better = ImpactBetterUp(i) ? t > 0.6f : t < 0.4f;
                    bool worse = ImpactBetterUp(i) ? t < 0.4f : t > 0.6f;
                    Text(row, $"실제 {Signed0(v)}", "rm-l rm-oc-actual rm-num" + (better ? " rm-good" : worse ? " rm-bad" : ""));
                }
                string who = outcome.Who != null ? Society.Get(outcome.Who.Value).Name + " 집단" : "주민";
                string note = outcome.Surprise > 0.35f ? $"{who}이 예측보다 쉽게 받아들였습니다 · 예측 모델을 고칩니다"
                    : outcome.Surprise < -0.35f ? $"{who}의 반발이 예측보다 컸습니다 · 예측 모델을 고칩니다"
                    : "결과가 예측 범위 가운데에 들어왔습니다 · 예측 모델을 그대로 둡니다";
                FilmRow(film, ++n, "예측 모델", note, outcome.Surprise < -0.35f);
            }
            if (zone >= 0)
                FilmRow(film, ++n, $"{Society.Zones[zone].Name} 긴장도", $"{zoneBefore:0} → {session.ZoneTension[zone]:0}", session.TensionStage(zone) >= 3);
            if (n == 0)
                FilmRow(film, ++n, "기록", "이 대응은 관제실 기록에 남았습니다", false);

            var foot = Add(paper, "rm-btnrow");
            foot.style.marginTop = 22;
            var ok = new Button(() =>
            {
                CloseOverlay();
                if (session.IsOver)
                    ShowEnd();
            }) { text = "확인", name = "tut-ok" };
            ok.AddToClassList("rm-press");
            foot.Add(ok);
            var stamp = Text(paper, "처리 완료", "rm-l rm-stamp");
            stamp.style.right = 220;
            stamp.style.bottom = 30;
            return true;
        }

        // ------------------------------------------------------------------ World Union directives

        bool ShowRoomDirectives()
        {
            var content = OpenRoom("세계연합 지시", $"{Quarter(session.Date)} · 한 분기에 하나를 받습니다 · 받지 않아도 됩니다");
            if (content == null)
                return false;
            var dirs = Add(content, "rm-dirs");
            var offer = session.DirectiveOffer.ToList();
            var rows = new List<(string title, string value, bool bad)>();
            string[] tilt = { "rm-dir--a", "rm-dir--b", "rm-dir--c" };
            for (int i = 0; i < offer.Count; i++)
            {
                int at = i;
                var def = Goals.Get(offer[i]);
                var paper = Paper(dirs, "rm-dir " + tilt[i % 3]);
                Add(paper.parent, "rm-clip").pickingMode = PickingMode.Ignore;
                Org(paper, $"세계연합 감독국 · 지시 {i + 1}/{offer.Count}");
                Text(paper, $"WU-SA-{session.Date.Year}-Q{(session.Date.Month - 1) / 3 + 1}-0{i + 1}", "rm-l rm-code");
                Text(paper, def.Title, "rm-l rm-h1");
                Text(paper, def.Text, "rm-l rm-para");
                var preview = new ActiveGoal
                {
                    Id = def.Id, StartDay = session.Day, Start = session.Indices.Copy(), StartPopulation = session.ManagedPopulation,
                    StartInfoEarned = session.InfoEarned, StartCrowd = session.EventCounts[(int)EventKind.Crowd],
                    StartDone = session.Done.Count,
                };
                var p = session.ProgressOf(preview);
                Sec(paper, "조건");
                var goal = Row(paper, "지금", p.Text);
                Mark(goal, i + 1, false);
                Row(paper, "판정", def.Check == GoalCheck.Hold ? "분기 말에 판정합니다" : "이루는 즉시 완료합니다");
                var quarterEnd = new DateTime(session.Date.Year, (session.Date.Month - 1) / 3 * 3 + 3, 1).AddMonths(1).AddDays(-1);
                Row(paper, "기한", $"{quarterEnd.Month}월 {quarterEnd.Day}일 · 남은 기간 {Math.Max(0, (quarterEnd - session.Date).Days) / 7}주");
                Row(paper, "보상", def.RewardText, "rm-good");
                Row(paper, "실패", def.PenaltyText, "rm-bad");
                Row(paper, "설계도", "이루면 잠긴 시설 설계도 셋 가운데 하나");
                var accept = new Button(() =>
                {
                    session.ChooseDirective(at);
                    sfx?.Play(Cue.Assign);
                    CloseOverlay();
                    Banner(BannerKind.City, "지시 수락", def.Title, def.RewardText);
                }) { text = "이 지시를 받습니다", name = "tut-directive-" + def.Id };   // the tutorial points at it
                accept.AddToClassList("rm-press");
                paper.Add(accept);
                // pointing at a sheet lifts it and shows where the acceptance stamp would land
                var ghost = Text(paper, "수 락", "rm-l rm-accept");
                ghost.pickingMode = PickingMode.Ignore;
                var sheet = paper.parent;
                sheet.RegisterCallback<PointerEnterEvent>(_ => sheet.AddToClassList("rm-dir--sel"));
                sheet.RegisterCallback<PointerLeaveEvent>(_ => sheet.RemoveFromClassList("rm-dir--sel"));
                rows.Add((def.Title, p.Met ? $"지금 {p.Text} · 이미 조건을 채웠습니다" : $"지금 {p.Text}", false));
            }

            var foot = Add(content, "rm-dir-foot");
            // the envelope they came in: the World Union's wax seal broken, the receipt stamped
            var env = new Envelope();
            env.AddToClassList("rm-env");
            foot.Add(env);
            var lbl = Add(env, "rm-env-lbl");
            Text(lbl, "세계연합 감독국 → 섹터 알파 관제실", "rm-l rm-env-from");
            Text(lbl, $"분기 지시 · {session.Date.Year}년 {(session.Date.Month - 1) / 3 + 1}분기", "rm-l rm-env-what");
            Text(env, "개봉 확인", "rm-l rm-env-stamp");
            Text(env, "세계\n연합", "rm-l rm-env-seal");
            var film = Film(foot, $"{session.Date:yyyy-MM-dd}", "rm-film--block");
            film.style.width = 640;
            for (int i = 0; i < rows.Count; i++)
                FilmRow(film, i + 1, rows[i].title, rows[i].value, rows[i].bad);
            var skip = new Button(() =>
            {
                session.ChooseDirective(-1);
                CloseOverlay();
            }) { text = "이번 분기는 받지 않습니다" };
            skip.AddToClassList("rm-btn");
            foot.Add(skip);
            ZeroRoom(content);
            return true;
        }

        // ------------------------------------------------------------------ monthly report (the summary tab)

        void RoomReport(VisualElement body, MonthlyReport r, bool pending)
        {
            RoomSheet();
            var rep = Add(body, "rm-rep");
            var paper = Paper(rep, "rm-rep-paper");
            // two sheets under the top one, a staple through the corner (report.html)
            var wrap = paper.parent;
            foreach (var (deg, dx) in new[] { (1.6f, 8f), (0.6f, 3f) })
            {
                var under = new VisualElement { pickingMode = PickingMode.Ignore };
                under.AddToClassList("rm-under");
                under.style.left = dx; under.style.top = dx; under.style.right = -dx; under.style.bottom = -dx;
                Tilt(under, deg);
                wrap.Insert(0, under);
            }
            Add(wrap, "rm-staple").pickingMode = PickingMode.Ignore;
            Org(paper, "세계연합 감독국 · 섹터 알파 시범 운영");
            Text(paper, $"{r.Month:yyyy년 M월} 운영 결산", "rm-l rm-h1");
            Text(paper, "다섯 가지 도시 평가 지표를 이달 1일과 말일에 읽어 비교합니다. " + GradeLine(r), "rm-l rm-lead");

            Sec(paper, "이달 1일과 말일의 도시 평가 지표");
            var head = Add(paper, "rm-tbl-head");
            Text(head, "지표", "rm-l rm-c-name");
            Text(head, "1일", "rm-l rm-c-n");
            Text(head, "말일", "rm-l rm-c-n");
            Text(head, "변화", "rm-l rm-c-d");
            Text(head, "가장 크게 움직인 요소", "rm-l rm-c-why");
            Text(head, "기준", "rm-l rm-c-ok");
            int year = Math.Max(2071, Math.Min(2075, r.Month.Year));
            int kept = 0, worst = -1;
            float worstGap = 0f;
            foreach (var clause in CharterInfo.All)
            {
                int k = (int)clause;
                float a = r.CharterAfter[k], b = r.CharterBefore[k], d = a - b;
                float need = CharterInfo.Threshold(year - 2070, clause);
                if (a >= need) kept++;
                else if (need - a > worstGap) { worstGap = need - a; worst = k; }
                var row = Add(paper, "rm-tbl-row");
                Text(row, CharterInfo.Name(clause), "rm-l rm-c-name").style.fontSize = 16;
                Text(row, $"{b:0}", "rm-l rm-c-n rm-num");
                Text(row, $"{a:0}", "rm-l rm-c-n rm-num");
                Text(row, Math.Abs(d) < 0.5f ? "-" : (d > 0 ? "▲" : "▼") + $"{Math.Abs(d):0}", "rm-l rm-c-d rm-num" + (Math.Abs(d) < 0.5f ? "" : d > 0 ? " rm-good" : " rm-bad"));
                Text(row, TopPart(r, k, d) ?? "", "rm-l rm-c-why");
                var okCell = Add(row, "rm-c-ok");
                Text(okCell, a >= need ? "충족" : "미달", "rm-l " + (a >= need ? "rm-ok" : "rm-no")).style.alignSelf = Align.FlexStart;
            }
            if (r.Survey)
                Text(paper, "분기 설문: 주민 신뢰가 이번 결산에서 새로 정해졌습니다.", "rm-l rm-lead");

            Sec(paper, "운영 실적");
            int crowd = r.EventIds.Count(id => OpsEvents.Get(id)?.Kind == EventKind.Crowd);
            Row(paper, "사건", $"{r.EventIds.Count}건 · 그 가운데 집단 행동 {crowd}건");
            Row(paper, "인구", $"{Population(r.PopulationAfter)} · {Signed(r.PopulationAfter - r.PopulationBefore)}");
            Row(paper, "행정력", $"{Signed(r.EnergyChange)} · 지표 상승으로 얻은 행정력 {r.AdminEarned:0} · 정보 {Signed(r.InfoChange)}");
            Row(paper, "위임 판정", r.Judgment ?? "", r.FallStreak > 0 ? "rm-bad" : "");
            if (r.Unlock != null)
                Row(paper, "새로 열림", r.Unlock, "rm-good");
            if (r.Year != null)
            {
                Sec(paper, $"{r.Year.Year}년 헌장 판정");
                Row(paper, "결과", $"기준치 이상인 지표 {r.Year.KeptCount}개 · {CharterInfo.Outcome(r.Year.KeptCount)}", r.Year.KeptCount <= 2 ? "rm-bad" : "");
            }
            Sec(paper, "감독관 의견");
            Text(paper, Opinion(kept, worst, worstGap, year), "rm-l rm-para rm-opinion");
            var sign = Add(paper, "rm-sign");
            Text(sign, "시범 운영 감독관 윤재희", "rm-l rm-sign-who");
            Text(sign, "윤재희", "rm-l rm-sign-hand");

            var stamp = Add(paper, "rm-rep-stamp");
            stamp.pickingMode = PickingMode.Ignore;
            Text(stamp, "세계연합", "rm-l").style.fontSize = 16;
            Text(stamp, $"{kept} / {CharterInfo.Count}", "rm-l rm-num").style.fontSize = 30;
            Text(stamp, "기준 충족", "rm-l").style.fontSize = 15;
            if (pending)
            {
                var foot = Add(paper, "rm-btnrow");
                foot.style.marginTop = 20;
                foot.style.marginRight = 190;
                var adjust = new Button(() => GoTo(Page.Policy)) { text = "정책 조정" };
                adjust.AddToClassList("rm-btn");
                foot.Add(adjust);
                var people = new Button(() => { subPage[Page.Report] = 1; sfx?.Play(Cue.Tab); RenderPage(); }) { text = "시민 반응 보기" };
                people.AddToClassList("rm-btn");
                foot.Add(people);
                var next = new Button(ResumeFromReport) { text = "결산 확인" };
                next.AddToClassList("rm-press");
                foot.Add(next);
            }

            // right: LEVIATHAN's reading sheet, then this month's chain as index cards
            var side = Add(rep, "rm-rep-side");
            TrendCard(side, worst, year);
            var film = Film(side, $"{r.Month:yyyy-MM} 말일", "rm-film--block");
            int n = 0;
            foreach (var (title, sub) in Causes(r).Take(3))
                FilmRow(film, ++n, title, sub ?? "요소별 기록이 없습니다", title.Contains(" -"));
            if (worst >= 0)
                FilmRow(film, ++n, "기준에 가장 못 미친 지표", $"{CharterInfo.Name((Charter)worst)} · 기준까지 {worstGap:0}", true);
            if (n == 0)
                FilmRow(film, ++n, "판독", "이번 달에는 크게 움직인 지표가 없습니다", false);
            if (r.Chains.Count > 0)
            {
                Text(side, "이번 달, 앞선 결정이 불러온 사건", "rm-l rm-side-h");
                var board = Add(side, "rm-chainboard");
                var cards = new List<VisualElement>();
                int ci = 0;
                foreach (var link in r.Chains)
                {
                    int arrow = link.LastIndexOf(" → ", StringComparison.Ordinal);
                    var card = Add(board, "rm-card rm-card--lined");
                    card.style.marginLeft = ci % 2 == 0 ? 0 : 50;
                    card.style.marginRight = ci % 2 == 0 ? 50 : 0;
                    Tilt(card, ci % 2 == 0 ? -1.4f : 1.6f);
                    Text(card, $"연쇄 {++ci}", "rm-l rm-card-m");
                    Text(card, arrow > 0 ? link.Substring(arrow + 3) : link, "rm-l rm-card-t");
                    if (arrow > 0)
                        Text(card, "앞선 결정: " + link.Substring(0, arrow), "rm-l rm-card-s");
                    Pin(card, 190, 4);
                    cards.Add(card);
                }
                // red thread from pin to pin, over the cards
                var thread = new VisualElement { pickingMode = PickingMode.Ignore };
                thread.AddToClassList("rm-thread");
                thread.generateVisualContent += ctx =>
                {
                    var tp = ctx.painter2D;
                    for (int i = 0; i + 1 < cards.Count; i++)
                    {
                        Vector2 a = new Vector2(cards[i].layout.x + 190, cards[i].layout.y + 6), b = new Vector2(cards[i + 1].layout.x + 190, cards[i + 1].layout.y + 6);
                        var c = (a + b) / 2f + new Vector2(i % 2 == 0 ? 70f : -70f, 0f);
                        tp.strokeColor = new Color32(179, 38, 30, 230); tp.lineWidth = 2f; tp.lineCap = LineCap.Round;
                        tp.BeginPath(); tp.MoveTo(a);
                        for (int k = 1; k <= 24; k++) { float t = k / 24f; tp.LineTo((1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b); }
                        tp.Stroke();
                    }
                };
                board.Add(thread);
                board.RegisterCallback<GeometryChangedEvent>(_ => thread.MarkDirtyRepaint());
            }
            ZeroRoom(rep);
        }

        // the overseer's note under the report: the reading furthest under the line, the hottest district, and what the year's
        // judgment would make of the readings as they stand (OpsCharter.JudgeYear: 4+ kept = up a stage, 3 = held, 2 or fewer = warning)
        string Opinion(int kept, int worst, float gap, int year)
        {
            var parts = new List<string>();
            if (worst >= 0)
                { string n = CharterInfo.Name((Charter)worst); parts.Add($"{n}{Josa.IGa(n)} 올해 기준보다 {gap:0} 낮습니다."); }
            int hot = Enumerable.Range(0, Society.Zones.Count).Where(session.ZoneOpen).OrderByDescending(z => session.ZoneTension[z]).DefaultIfEmpty(-1).First();
            if (hot >= 0 && session.TensionStage(hot) >= 3)
                parts.Add($"{Society.Zones[hot].Name}의 긴장도가 {session.ZoneTension[hot]:0}입니다. 다음 달에도 오르면 주변 지구로 번질 수 있습니다.");
            parts.Add(kept >= 4 ? $"지금 지표로 {year}년 말 판정을 받으면 권한이 한 단계 오릅니다."
                : kept == 3 ? $"지금 지표로 {year}년 말 판정을 받으면 권한 단계가 그대로 유지됩니다."
                : $"지금 지표로 {year}년 말 판정을 받으면 세계연합의 경고를 받습니다.");
            return string.Join(" ", parts);
        }

        // graph paper taped to the report: a reading over the last six weeks against this year's line (the one furthest
        // under it, else the one closest to it), with LEVIATHAN's dashed guess for next week
        void TrendCard(VisualElement side, int worst, int year)
        {
            int k = worst;
            if (k < 0)
                k = Enumerable.Range(0, CharterInfo.Count).OrderBy(i => session.CharterNow[i] - CharterInfo.Threshold(year - 2070, (Charter)i)).First();
            float need = CharterInfo.Threshold(year - 2070, (Charter)k);
            var weeks = session.CharterHistory.Skip(Math.Max(0, session.CharterHistory.Count - 6)).Select(w => w[k]).ToList();
            var card = Paper(side, "rm-graphcard");
            Add(card.parent, "rm-tape rm-tape--l").pickingMode = PickingMode.Ignore;
            Text(card, $"{CharterInfo.Name((Charter)k)} · 최근 {Math.Max(weeks.Count, 1)}주", "rm-l rm-graph-t");
            var g = new TrendGraph(weeks, need);
            g.AddToClassList("rm-graph");
            card.Add(g);
            if (weeks.Count < 2)
                Text(card, "주간 기록이 두 주 이상 쌓이면 그래프를 그립니다.", "rm-l rm-graph-note");
            var axis = Add(card, "rm-graph-axis");
            Text(axis, weeks.Count > 0 ? $"{weeks.Count}주 전" : "", "rm-l rm-graph-x");
            Text(axis, $"기준 {need:0} · 점선은 다음 주 예측", "rm-l rm-graph-x rm-bad");
            Text(axis, "이번 주", "rm-l rm-graph-x");
        }

        // the part of a charter reading that moved it most this month (CharterInfo.PartNames), or null when the parts are not known
        static string TopPart(MonthlyReport r, int k, float change)
        {
            if (r.PartsBefore == null || r.PartsAfter == null || Math.Abs(change) < 0.5f)
                return null;
            var names = CharterInfo.PartNames[k];
            var weights = CharterInfo.PartWeights[k];
            int top = Enumerable.Range(0, names.Length)
                .Where(j => Math.Sign(r.PartsAfter[k][j] - r.PartsBefore[k][j]) == Math.Sign(change))
                .OrderByDescending(j => Math.Abs(r.PartsAfter[k][j] - r.PartsBefore[k][j]) * weights[j])
                .DefaultIfEmpty(-1).First();
            return top < 0 ? null : $"{names[top]} {Signed(r.PartsAfter[k][top] - r.PartsBefore[k][top])}";
        }
    }

    // The report's graph paper: faint grid, the year's line dashed in red, the weekly readings in ink, a dashed guess for next week.
    public class TrendGraph : VisualElement
    {
        readonly List<float> values; readonly float line;
        public TrendGraph(List<float> values, float line) { this.values = values; this.line = line; pickingMode = PickingMode.Ignore; generateVisualContent += Draw; }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 0f) return;
            var p = ctx.painter2D;
            p.strokeColor = new Color32(43, 74, 120, 40); p.lineWidth = 1f;
            for (float x = 0; x <= r.width; x += 16f) { p.BeginPath(); p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, r.height)); p.Stroke(); }
            for (float y = 0; y <= r.height; y += 16f) { p.BeginPath(); p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(r.width, y)); p.Stroke(); }
            var all = values.Concat(new[] { line }).ToList();
            float lo = Mathf.Floor((all.Min() - 6f) / 5f) * 5f, hi = Mathf.Ceil((all.Max() + 6f) / 5f) * 5f;
            float Y(float v) => r.height - 8f - (v - lo) / Math.Max(1f, hi - lo) * (r.height - 16f);
            float step = (r.width - 40f) / Math.Max(1, values.Count);
            float X(int i) => 12f + i * step;
            var red = new Color32(192, 57, 43, 255);
            p.strokeColor = red; p.lineWidth = 1.5f; p.lineCap = LineCap.Butt;
            for (float x = 0; x < r.width; x += 11f) { p.BeginPath(); p.MoveTo(new Vector2(x, Y(line))); p.LineTo(new Vector2(Mathf.Min(r.width, x + 6f), Y(line))); p.Stroke(); }
            if (values.Count < 2) return;
            var ink = new Color32(28, 31, 36, 255);
            p.strokeColor = ink; p.lineWidth = 2.5f; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(new Vector2(X(0), Y(values[0])));
            for (int i = 1; i < values.Count; i++) p.LineTo(new Vector2(X(i), Y(values[i])));
            p.Stroke();
            p.fillColor = ink;
            for (int i = 0; i < values.Count; i++) { p.BeginPath(); p.Arc(new Vector2(X(i), Y(values[i])), 4f, 0f, 360f); p.Fill(); }
            // next week, if it keeps the last week's slope
            int n = values.Count - 1;
            var a = new Vector2(X(n), Y(values[n]));
            var b = new Vector2(X(n) + step * 0.8f, Y(values[n] + (values[n] - values[n - 1]) * 0.8f));
            p.strokeColor = new Color32(44, 138, 149, 255); p.lineWidth = 2f; p.lineCap = LineCap.Butt;
            var d = b - a; float len = d.magnitude;
            for (float t = 0; t < len; t += 8f) { p.BeginPath(); p.MoveTo(a + d / len * t); p.LineTo(a + d / len * Mathf.Min(len, t + 4f)); p.Stroke(); }
        }
    }

    // The quarter's envelope (directive.html): the opened flap above the body, a broken red wax seal on the flap's point.
    public class Envelope : VisualElement
    {
        public Envelope() { pickingMode = PickingMode.Ignore; generateVisualContent += Draw; }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 0f) return;
            var p = ctx.painter2D;
            float flap = 70f;
            // the flap, folded open above the body
            p.fillColor = new Color32(168, 138, 85, 255);
            p.BeginPath(); p.MoveTo(new Vector2(0, flap)); p.LineTo(new Vector2(r.width / 2f, 0)); p.LineTo(new Vector2(r.width, flap)); p.ClosePath(); p.Fill();
            p.fillColor = new Color32(184, 154, 100, 255);
            p.BeginPath(); p.MoveTo(new Vector2(0, flap)); p.LineTo(new Vector2(r.width, flap)); p.LineTo(new Vector2(r.width, r.height)); p.LineTo(new Vector2(0, r.height)); p.ClosePath(); p.Fill();
            p.strokeColor = new Color32(140, 112, 66, 255); p.lineWidth = 1f;
            p.BeginPath(); p.MoveTo(new Vector2(0, r.height)); p.LineTo(new Vector2(r.width / 2f, flap + (r.height - flap) * 0.45f)); p.LineTo(new Vector2(r.width, r.height)); p.Stroke();
            // the seal, cracked through: two halves pulled apart
            var c = new Vector2(r.width / 2f, 18f);
            p.fillColor = new Color32(150, 34, 26, 255);
            p.BeginPath(); p.MoveTo(c + new Vector2(-2, -30)); p.Arc(c + new Vector2(-4, 0), 30f, 270f, 90f, ArcDirection.CounterClockwise);
            p.LineTo(c + new Vector2(-6, 12)); p.LineTo(c + new Vector2(2, -2)); p.LineTo(c + new Vector2(-6, -14)); p.ClosePath(); p.Fill();
            p.fillColor = new Color32(170, 44, 34, 255);
            p.BeginPath(); p.MoveTo(c + new Vector2(6, -30)); p.Arc(c + new Vector2(8, 0), 30f, 270f, 90f, ArcDirection.Clockwise);
            p.LineTo(c + new Vector2(4, 12)); p.LineTo(c + new Vector2(12, -2)); p.LineTo(c + new Vector2(4, -14)); p.ClosePath(); p.Fill();
        }
    }
}

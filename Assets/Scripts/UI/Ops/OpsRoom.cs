using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The control-room trial across the game (2026-12-21; mock-ups Tools/Art/proto/room/, docs/Dialog.md). One switch, roomTrial:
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
            return room.Q("content");
        }

        static void ZeroRoom(VisualElement e) => e.Query<Label>().ForEach(l => l.AddToClassList("rm-l"));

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
                Sec(paper, $"예측과 실제 · {OpsTuning.ImpactWeeks}주 뒤 헌장 지표");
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
                string note = outcome.Surprise > 0.35f ? $"{who}의 반응이 예측보다 좋았습니다 · 예측 모델을 고칩니다"
                    : outcome.Surprise < -0.35f ? $"{who}의 반응이 예측보다 나빴습니다 · 예측 모델을 고칩니다"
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
                rows.Add((def.Title, p.Met ? $"지금 {p.Text} · 이미 조건을 채웠습니다" : $"지금 {p.Text}", false));
            }

            var foot = Add(content, "rm-dir-foot");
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
            Org(paper, "세계연합 감독국 · 섹터 알파 시범 운영");
            Text(paper, $"{r.Month:yyyy년 M월} 운영 결산", "rm-l rm-h1");
            Text(paper, "헌장 다섯 지표를 이달 1일과 말일에 읽어 비교합니다. " + GradeLine(r), "rm-l rm-lead");

            Sec(paper, "헌장 지표 · 이달 1일 → 말일");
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
                var next = new Button(ResumeFromReport) { text = "결산 확인 · 다음 달로" };
                next.AddToClassList("rm-press");
                foot.Add(next);
            }

            // right: LEVIATHAN's reading sheet, then this month's chain as index cards
            var side = Add(rep, "rm-rep-side");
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
                foreach (var link in r.Chains)
                {
                    int arrow = link.LastIndexOf(" → ", StringComparison.Ordinal);
                    var card = Add(side, "rm-card");
                    Text(card, "연쇄", "rm-l rm-card-m");
                    Text(card, arrow > 0 ? link.Substring(arrow + 3) : link, "rm-l rm-card-t");
                    if (arrow > 0)
                        Text(card, "앞선 결정: " + link.Substring(0, arrow), "rm-l rm-card-s");
                }
            }
            ZeroRoom(rep);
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
}

using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The control room's last old screens (2026-12-23, mock-ups in Tools/Mockups/: map.html, alerts.html, goals.html,
    // blueprints.html, crisis.html, ending.html). Each old function starts with `if (roomTrial && ShowRoomX(...)) return;`.
    //  - the district ledger (paper: trait, people, facilities, residents; a tension ruler; anomaly slips; LEVIATHAN's cause
    //    reading on film; keys 카메라로 보기 and the brass 여기에 건설) instead of the old district card;
    //  - notices: banners as slips under the broadcast strip (World Union and city news on paper, LEVIATHAN's on film, a red
    //    edge and word for bad news, a green check for good), the settlement as the report with the round red stamp;
    //  - the year's opening card as the desk calendar and the overseer's memo; a goal reread as the directive sheet;
    //  - the blueprint offer as three drafting sheets out of the World Union's tube, sealed until the pointer rests on one;
    //  - a forecast crisis on the cork board (forecast sheet with a flap counter, the signs as the things they are, sealed
    //    envelopes for signs to come), the readiness dial, the damage scale and the checklist;
    //  - the hearing, the recall telegram and the city's newspaper as the ending.
    // Colour roles (colors.html): paper and black ink = the human record, teal = only what belongs to LEVIATHAN, brass = what
    // the player works with (the primary key, the chosen item's edge), red = danger, shortfalls and the official stamp.
    // Styles: Room.uss (rmz-*, rmn-*, rma-*, rmg-*, rmb2-*, rmk-*, rme-*).
    public partial class OpsScreen
    {
        static VisualElement Place(VisualElement e, float left, float top, float width = 0f, float height = 0f)
        {
            e.style.position = Position.Absolute;
            e.style.left = left;
            e.style.top = top;
            if (width > 0f) e.style.width = width;
            if (height > 0f) e.style.height = height;
            return e;
        }

        VisualElement PaperAt(VisualElement parent, string extra, float left, float top, float width, float height = 0f)
        {
            var paper = Paper(parent, extra);
            Place(paper.parent, left, top, width, height);
            if (height > 0f)
                paper.style.flexGrow = 1;
            return paper;
        }

        static Button RoomKey(VisualElement parent, string text, Action onClick, bool primary, string name = null)
        {
            var b = new Button(onClick) { text = text };
            if (name != null) b.name = name;
            b.AddToClassList(primary ? "rm-press" : "rm-btn");
            parent.Add(b);
            return b;
        }

        // the hottest open district, or -1
        int HottestZone() => Enumerable.Range(0, Society.Zones.Count).Where(session.ZoneOpen)
            .OrderByDescending(z => session.ZoneTension[z]).DefaultIfEmpty(-1).First();

        int RoomYear => Math.Max(2071, Math.Min(2075, session.Date.Year));

        // ================================================================== the district ledger (map.html)

        bool OpenRoomLedger(int zone)
        {
            if (RoomSheet() == null)
                return false;
            var def = Society.Zones[zone];
            zoneCard = Add(root, "rmz-ledger");
            var paper = Paper(zoneCard, "rmz-sheet");
            Add(paper.parent, "rm-clip").pickingMode = PickingMode.Ignore;
            var close = new Button(CloseZoneCard) { text = "×" };
            close.AddToClassList("rmz-close");
            paper.parent.Add(close);
            Org(paper, $"섹터 알파 지구 대장 · {zone + 1:00}");
            Text(paper, def.Name, "rm-l rmz-h");
            Text(paper, def.Kind, "rm-l rmz-kind");
            Text(paper, def.Trait, "rm-l rmz-trait");
            if (!session.ZoneOpen(zone))
            {
                Text(paper, "공사 부지입니다. 유전 상담 연구를 마치면 이 지구를 운영할 수 있습니다.", "rm-l rm-para");
                ZeroRoom(zoneCard);
                return true;
            }

            Sec(paper, $"긴장도 {session.ZoneTension[zone]:0}, {Tension.StageNames[session.TensionStage(zone)]} 단계");
            TensionRuler(paper, session.ZoneTension[zone]);
            float pop = session.ZonePop[zone];
            Row(paper, "인구", $"{Population(pop)} · 기본 인구의 {pop / Math.Max(1f, def.Population) * 100f:0}%");
            var built = Enumerable.Range(0, session.Built.Count).Where(i => session.BuiltZone[i] == zone)
                .Select(i => Facilities.Get(session.Built[i]).Name).ToList();
            Row(paper, "시설", $"{built.Count}/{session.ZoneSlots}" + (built.Count > 0 ? " · " + string.Join(", ", built) : ""));
            var people = Residents.Cast.Where(r => Society.HomeOf(r.Id) == zone).Select(r => $"{r.Name} ({r.Job})").ToList();
            Row(paper, "사는 사람", people.Count > 0 ? string.Join(", ", people) : "고정 관찰 대상 없음");

            var here = session.Anomalies.Where(a => a.Zone == zone).ToList();
            if (here.Count > 0)
            {
                Sec(paper, $"이상 징후 {here.Count}건");
                foreach (var a in here.Take(2))
                {
                    var anomaly = a;
                    var slip = Add(paper, "rmz-slip" + ((int)a.Kind >= 2 ? " rmz-slip--bad" : ""));
                    Text(slip, $"{Tension.KindName(a.Kind)} · {OpsSession.Start.AddDays(a.Day):MM.dd}", "rm-l rmz-slip-k");
                    Text(slip, a.Text, "rm-l rmz-slip-t");
                    slip.RegisterCallback<ClickEvent>(_ => OpenAnomaly(anomaly));
                }
            }

            // LEVIATHAN's reading of this week's change (the same numbers as the old TensionBox)
            float spread = def.Spread;
            var causes = session.TensionCauses(zone).Select(c => (c.name, value: (float)Math.Round(c.value * spread, 1))).Where(c => c.value != 0f).ToList();
            float net = causes.Sum(c => c.value);
            var film = Film(paper, "이번 주 " + Signed1(net), "rmz-film");
            int n = 0;
            // one line per cause: rising in red, easing in green (map.html)
            foreach (var (name, value) in causes.OrderByDescending(c => Math.Abs(c.value)).Take(4))
            {
                var row = Add(film, "rmz-cr");
                Mark(row, ++n, value > 0).style.marginLeft = 0;
                Text(row, name, "rm-l rmz-cr-n");
                Text(row, Signed1(value), "rm-l rmz-cr-v " + (value > 0 ? "rm-bad" : "rm-good"));
            }
            if (n == 0)
                FilmRow(film, ++n, "변화", "이번 주에는 긴장도를 움직이는 요인이 없습니다", false);
            var up = causes.Where(c => c.value > 0f).OrderByDescending(c => c.value).ToList();
            var top = causes.Where(c => c.value < 0f && c.name != OpsSession.DecayCause).OrderBy(c => c.value).Select(c => c.name).FirstOrDefault();
            string say = net > 0.05f ? $"{up[0].name}{Ro(up[0].name)} 이 지구의 긴장도가 높아지고 있습니다."
                : net < -0.05f ? (top == null ? "이 지구의 긴장도가 조금씩 낮아지고 있습니다." : $"{top}{Ro(top)} 이 지구의 긴장도가 낮아지고 있습니다.")
                : "이번 주 이 지구의 긴장도는 지금 수준을 유지할 것으로 예상됩니다.";
            Text(film, say, "rm-l rmz-say");

            var keys = Add(paper, "rmz-keys");
            RoomKey(keys, "카메라로 보기", () =>
            {
                sim.ShowZone(zone);
                subPage[Page.Watch] = 0;
                CloseZoneCard();
                GoTo(Page.Watch);
            }, false);
            RoomKey(keys, "여기에 건설", () =>
            {
                buildZone = zone;
                CloseZoneCard();
                GoTo(Page.Facility);
            }, true);
            ZeroRoom(zoneCard);
            return true;
        }

        // the tension ruler: 0-100 in the five stages, the spreading line at 55, the needle at the district's tension
        void TensionRuler(VisualElement parent, float value)
        {
            var ruler = Add(parent, "rmz-ruler");
            var bands = new[] { (0, 20, new Color32(94, 140, 97, 190)), (20, 40, new Color32(143, 175, 122, 190)), (40, 60, new Color32(200, 155, 74, 200)),
                                (60, 80, new Color32(192, 57, 43, 200)), (80, 100, new Color32(122, 26, 20, 210)) };
            for (int i = 0; i < bands.Length; i++)
            {
                var (a, b, c) = bands[i];
                var band = Add(ruler, "rmz-band");
                band.style.left = Length.Percent(a);
                band.style.width = Length.Percent(b - a - 0.6f);
                band.style.backgroundColor = (Color)c;
                var name = Text(ruler, Tension.StageNames[i], "rm-l rmz-band-n");
                name.style.left = Length.Percent((a + b) / 2f);
            }
            foreach (int v in new[] { 0, 20, 40, (int)Tension.SpreadFrom, 60, 80, 100 })
                Text(ruler, v.ToString(), "rm-l rmz-tick").style.left = Length.Percent(v);
            Add(ruler, "rmz-needle").style.left = Length.Percent(Mathf.Clamp(value, 0f, 100f));
        }

        // ================================================================== notices (alerts.html)

        // A banner as a slip pushed out under the broadcast strip: the newest on top, older ones fade.
        bool RoomBanner(BannerKind kind, string kicker, string title, string detail, float seconds)
        {
            if (RoomSheet() == null)
                return false;
            while (bannerStack.childCount >= 3)
                bannerStack.RemoveAt(bannerStack.childCount - 1);
            foreach (var old in bannerStack.Children())
                old.AddToClassList("rmn-bn--old");
            string k = kind.ToString().ToLowerInvariant();
            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("rmn-bn");
            card.AddToClassList("rmn-bn--" + k);
            bannerStack.Insert(0, card);
            var head = Add(card, "rmn-bn-kk");
            Text(head, (kind == BannerKind.Leviathan ? "LEVIATHAN · " : "") + kicker, "rm-l rmn-bn-k");
            Text(head, kind == BannerKind.Bad ? "경고" : $"{session.Date:MM.dd}", "rm-l rmn-bn-k" + (kind == BannerKind.Bad ? " rmn-bn-word" : ""));
            Text(card, title, "rm-l rmn-bn-t");
            if (!string.IsNullOrEmpty(detail))
                Text(card, detail, "rm-l rmn-bn-d");
            if (kind == BannerKind.Good)
                Text(card, "확인", "rm-l rmn-bn-ok");
            card.Query().ForEach(e => e.pickingMode = PickingMode.Ignore);
            ZeroRoom(card);
            card.schedule.Execute(() => card.AddToClassList("rmn-bn--in")).StartingIn(16);
            card.schedule.Execute(() => card.RemoveFromClassList("rmn-bn--in")).StartingIn((long)(seconds * 1000f));
            card.schedule.Execute(() => card.RemoveFromHierarchy()).StartingIn((long)(seconds * 1000f) + 450);
            return true;
        }

        // The settlement: the month's report slides onto the desk and the round stamp is pressed on it in red ink.
        bool RoomStamp(MonthlyReport r)
        {
            if (r == null || fxLayer == null || RoomSheet() == null)
                return false;
            var layer = Add(fxLayer, "rmn-stamp");
            Add(layer, "rmn-dim");
            var paper = PaperAt(layer, "rmn-rep", 640, 170, 640);
            Tilt(paper.parent, -1.5f);
            Org(paper, "세계연합 감독국 → 섹터 알파 관제실");
            Text(paper, "월간 결산 보고서", "rm-l rmn-rep-h");
            Text(paper, $"{r.Month:yyyy년 M월} · WU-SA-{r.Month:yyyy-MM}", "rm-l rmn-rep-no");
            Sec(paper, $"{r.Month.Month}월 말일의 도시 평가 지표");
            int year = Math.Max(2071, Math.Min(2075, r.Month.Year)), kept = 0;
            foreach (var clause in CharterInfo.All)
            {
                int c = (int)clause;
                bool ok = r.CharterAfter[c] >= CharterInfo.Threshold(year - 2070, clause);
                if (ok) kept++;
                var row = Add(paper, "rmn-rep-row");
                Text(row, CharterInfo.Name(clause), "rm-l rmn-rep-name");
                Text(row, $"{r.CharterAfter[c]:0}", "rm-l rmn-rep-v rm-num");
                Text(row, ok ? "충족" : "미달", "rm-l rmn-rep-ok " + (ok ? "rm-good" : "rm-bad"));
            }
            Sec(paper, "운영");
            Row(paper, "사건", $"{r.EventIds.Count}건 응답 · 연쇄 {r.Chains.Count}건");
            Row(paper, "인구", $"{Population(r.PopulationAfter)} · {Signed(r.PopulationAfter - r.PopulationBefore)}");
            var seal = Add(layer, "rmn-seal");
            Text(seal, $"{r.Month.Month}월 결산", "rm-l rmn-seal-a");
            Text(seal, $"{kept}/{CharterInfo.Count}", "rm-l rmn-seal-b");
            Text(seal, kept == CharterInfo.Count ? "기준 충족" : kept >= 3 ? $"{kept}개 충족" : "기준 미달", "rm-l rmn-seal-c");
            layer.Query().ForEach(e => e.pickingMode = PickingMode.Ignore);
            ZeroRoom(layer);
            layer.schedule.Execute(() => layer.AddToClassList("rmn-stamp--in")).StartingIn(16);
            seal.schedule.Execute(() => seal.AddToClassList("rmn-seal--in")).StartingIn(520);
            layer.schedule.Execute(() => layer.RemoveFromClassList("rmn-stamp--in")).StartingIn(2400);
            layer.schedule.Execute(() => layer.RemoveFromHierarchy()).StartingIn(2900);
            return true;
        }

        // ================================================================== the year's opening and a goal reread (goals.html)

        bool ShowRoomAct()
        {
            int act = session.Year, year = OpsTuning.StartYear + act - 1;
            var content = OpenRoom("새해", $"{year}년이 시작됩니다 · 권한 {session.Stage}단계");
            if (content == null)
                return false;
            var cal = Place(Add(content, "rma-cal"), 282, 50, 560, 700);
            Tilt(cal, -3f);
            Add(cal, "rma-back");
            Add(cal, "rma-torn");
            Place(Add(cal, "rma-ring"), 150, -18);
            Place(Add(cal, "rma-ring"), 394, -18);
            Text(cal, $"{year}", "rm-l rma-yr");
            Text(cal, $"제 {act} 막", "rm-l rma-act");
            Text(cal, session.ActName, "rm-l rma-nm");
            var dots = Add(cal, "rma-dots");
            for (int i = 1; i <= OpsTuning.Years; i++)
            {
                var d = Add(dots, "rma-dot" + (i < act ? " rma-dot--done" : i == act ? " rma-dot--now" : ""));
                Add(d, "rma-dot-i");
                Text(d, $"{OpsTuning.StartYear + i - 1}", "rm-l rma-dot-y");
            }

            var memo = PaperAt(content, "rma-memo", 912, 150, 620);
            Tilt(memo.parent, 1.2f);
            Add(memo.parent, "rm-tape rm-tape--l").pickingMode = PickingMode.Ignore;
            Org(memo, $"섹터 알파 감독관실 · 운영 메모 · {year}.01.01");
            Text(memo, "올해는 이런 해입니다", "rm-l rma-h3");
            Text(memo, Goals.ActQuestions[act - 1], "rm-l rma-p");
            Text(memo, ActNote(year), "rm-l rma-p2");
            Text(memo, "시범 운영 감독관 윤재희", "rm-l rma-sign");
            Text(memo, ActHand(year), "rm-l rma-hand");
            Place(RoomKey(content, $"{year}년 운영 시작", CloseOverlay, true), 1202, 680, 330);
            ZeroRoom(content);
            return true;
        }

        string ActNote(int year)
        {
            var j = session.Judgments.LastOrDefault();
            string text = j == null ? "첫해입니다. 지금 운영 권한은 1단계입니다."
                : $"작년 판정에서 기준치 이상인 지표가 {j.KeptCount}개였고, 지금 운영 권한은 {session.Stage}단계입니다.";
            text += " 올해 기준치는 브리핑의 공개 기준표에 있습니다.";
            var crisis = Crises.All.FirstOrDefault(c => c.Date.Year == year);
            if (crisis != null)
            {
                string part = crisis.Date.Day <= 10 ? "초순" : crisis.Date.Day <= 20 ? "중순" : "하순";
                text += $" {crisis.Date.Month}월 {part}에는 '{crisis.Title}'{Josa.IGa(crisis.Title)} 예보되어 있습니다.";
            }
            return text;
        }

        // the overseer's red handwriting: the reading furthest under this year's line, in her own voice
        string ActHand(int year)
        {
            int y = Math.Max(1, Math.Min(5, year - 2070)), worst = -1;
            float gap = 0f;
            foreach (var c in CharterInfo.All)
            {
                float g = CharterInfo.Threshold(y, c) - session.CharterNow[(int)c];
                if (g > gap) { gap = g; worst = (int)c; }
            }
            if (worst < 0)
                return "기준치는 해마다 높아져요. 여유가 있을 때 미리 올려 두세요.";
            string n = CharterInfo.Name((Charter)worst);
            return $"{n}{Josa.IGa(n)} 올해 기준보다 {gap:0} 낮아요. 그것부터 챙기세요.";
        }

        bool ShowRoomGoal(ActiveGoal goal, bool wasPaused)
        {
            var def = goal.Def;
            var content = OpenRoom(GoalLabel(def), "세계연합 지시 · 다시 보기");
            if (content == null)
                return false;
            void Resume() { CloseOverlay(); paused = wasPaused; RefreshTime(); }
            var binder = Place(Add(content, "rmg-binder"), 282, 70, 120, 580);
            foreach (float y in new[] { 90f, 270f, 450f })
                Place(Add(binder, "rmg-ring"), 70, y);
            var sheet = PaperAt(content, "rmg-sheet", 392, 50, 800);
            Tilt(sheet.parent, 0.6f);
            Org(sheet, $"세계연합 감독국 · {GoalLabel(def)}");
            Text(sheet, $"WU-SA-{goal.Id.ToUpperInvariant()} · 받은 날 {OpsSession.Start.AddDays(goal.StartDay):yyyy.MM.dd}", "rm-l rm-code");
            Text(sheet, def.Title, "rm-l rm-h1");
            Text(sheet, $"“{def.Text}”", "rm-l rmg-quote");
            var p = session.ProgressOf(goal);
            Sec(sheet, "조건");
            Mark(Row(sheet, "지금", p.Text), 1, false);
            Row(sheet, "판정", def.Check == GoalCheck.Hold ? "기한이 되는 날에 판정합니다" : "이루는 즉시 완료합니다");
            Mark(Row(sheet, "기한", DueText(goal)), 2, false);
            Row(sheet, "보상", def.RewardText, "rm-good");
            if (!string.IsNullOrEmpty(def.PenaltyText))
                Row(sheet, "실패", def.PenaltyText, "rm-bad");
            Text(sheet, def.Check == GoalCheck.Hold ? "기한이 되는 날에 조건을 만족하고 있어야 달성됩니다."
                : "조건은 매주 확인하며, 조건을 만족하면 그 주에 바로 달성됩니다.", "rm-l rmg-rule");
            Text(sheet, "수 락", "rm-l rm-stamp rmg-stamp");

            var film = Place(Film(content, $"{session.Date:yyyy-MM-dd}", "rm-film--block"), 1242, 230, 540);
            FilmRow(film, 1, "지시 진행", p.Met ? $"{p.Text} · 조건을 채웠습니다" : p.Text, false);
            var bar = Add(film, "rmg-bar");
            Add(bar, "rmg-bar-fill").style.width = Length.Percent(p.Ratio * 100f);
            int days = Math.Max(0, goal.DueDay - session.Day);
            FilmRow(film, 2, "기한까지", $"{days}일", days <= 7 && !p.Met);
            int hot = HottestZone();
            if (hot >= 0 && session.TensionStage(hot) >= 3)
                FilmRow(film, 3, Society.Zones[hot].Name, $"긴장도 {session.ZoneTension[hot]:0} · 80이 되면 집단 행동 조짐", true);
            var keys = Place(Add(content, "rmg-keys"), 1242, 520, 560);
            RoomKey(keys, "목표 기록 전체 보기", () =>
            {
                CloseOverlay();
                paused = wasPaused;
                subPage[Page.Log] = 1;
                GoTo(Page.Log);
            }, false);
            RoomKey(keys, "확인", Resume, true);
            ZeroRoom(content);
            return true;
        }

        // ================================================================== blueprints (blueprints.html)

        bool ShowRoomBlueprints()
        {
            var content = OpenRoom("새 시설 설계도", "지시를 이룬 보상 · 설계도 하나를 고릅니다");
            if (content == null)
                return false;
            var tube = Place(Add(content, "rmb2-tube"), 22, 200, 120, 520);
            Tilt(tube, -8f);
            Add(tube, "rmb2-tube-cap");
            Text(tube, "WU\n설계\n보관소", "rm-l rmb2-tube-t");
            Place(Text(content, "설계도 하나를 고르면 이번 운영이 끝날 때까지 그 시설을 지을 수 있습니다. 고르지 않은 설계도는 다음 보상 때 다시 나올 수 있습니다.", "rm-l rmb2-intro"), 212, 10, 1100);
            var offer = session.BlueprintOffer.ToList();
            float[] xs = { 232f, 762f, 1292f }, rot = { -1.6f, 0.8f, 1.8f };
            for (int i = 0; i < offer.Count && i < 3; i++)
            {
                string id = offer[i];
                var def = Facilities.Get(id);
                var kind = FacilityKinds[FacilityKind(def)];
                var sh = Place(Add(content, "rmb2-sh"), xs[i], 64, 500, 630);
                Tilt(sh, rot[i]);
                var tb = Add(sh, "rmb2-tb");
                Text(tb, $"세계연합 설계 보관소 · 도면 {i + 1}/{offer.Count}", "rm-l rmb2-tb-t");
                Text(tb, $"WU-BP-{id.ToUpperInvariant()}", "rm-l rmb2-tb-t");
                var pic = Add(sh, "rmb2-pic");
                var art = PixelArt.Load("Facility/" + id);
                if (art != null)
                    Add(pic, "rmb2-img").style.backgroundImage = new StyleBackground(art);
                Text(pic, "축척 1:400", "rm-l rmb2-dim");
                Text(sh, kind.name, "rm-l rmb2-kind");
                Text(sh, def.Name, "rm-l rmb2-name");
                Text(sh, def.Description, "rm-l rmb2-desc");
                var suits = Society.Zones.Where(z => z.Affinity.Contains(id)).Select(z => z.Name).ToList();
                if (suits.Count > 0)
                    BpRow(sh, "어울리는 지구", string.Join(", ", suits));
                BpRow(sh, "건설비", $"행정력 {def.Cost:0}" + (def.Upkeep > 0 ? $" · 유지비 주당 {def.Upkeep:0}" : ""));
                var seal = Text(sh, "세계\n연합", "rm-l rmb2-seal");
                seal.pickingMode = PickingMode.Ignore;
                var mk = Mark(sh, i + 1, false);
                mk.AddToClassList("rm-mk--photo");
                var go = RoomKey(sh, "이 설계도를 받습니다", () =>
                {
                    session.ChooseBlueprint(id);
                    sfx?.Play(Cue.Assign);
                    CloseOverlay();
                    Banner(BannerKind.City, "설계도", def.Name, "이제 지을 수 있습니다", 2.6f);
                    if (currentPage == Page.Facility) RenderPage();
                }, false);
                go.AddToClassList("rmb2-go");
                // pointing at a sheet: the brass edge, the seal lifted, the key turns brass
                sh.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    sh.AddToClassList("rmb2-sh--pick");
                    go.RemoveFromClassList("rm-btn"); go.AddToClassList("rm-press");
                });
                sh.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    sh.RemoveFromClassList("rmb2-sh--pick");
                    go.RemoveFromClassList("rm-press"); go.AddToClassList("rm-btn");
                });
            }
            var film = Place(Film(content, $"{session.Date:yyyy-MM-dd}", "rm-film--block rmb2-film"), 512, 716, 900);
            int n = 0, hot = HottestZone();
            if (hot >= 0)
                FilmRow(film, ++n, "가장 긴장된 지구", $"{Society.Zones[hot].Name} · 긴장도 {session.ZoneTension[hot]:0} · {Tension.StageNames[session.TensionStage(hot)]}", session.TensionStage(hot) >= 3);
            float trust = session.CharterNow[(int)Charter.Trust], trustNeed = CharterInfo.Threshold(RoomYear - 2070, Charter.Trust);
            FilmRow(film, ++n, "주민 신뢰", $"{trust:0} (기준 {trustNeed:0})", trust < trustNeed);
            float stab = session.CharterNow[(int)Charter.Stability], stabNeed = CharterInfo.Threshold(RoomYear - 2070, Charter.Stability);
            FilmRow(film, ++n, "사회 안정 · 행정력", $"{stab:0} (기준 {stabNeed:0}) · 행정력 {session.Energy:0}", stab < stabNeed);
            ZeroRoom(content);
            return true;
        }

        static void BpRow(VisualElement parent, string key, string value)
        {
            var row = Add(parent, "rmb2-row");
            Text(row, key, "rm-l rmb2-row-k");
            Text(row, value, "rm-l rmb2-row-v");
        }

        // ================================================================== a forecast crisis (crisis.html)

        bool ShowRoomCrisis(CrisisDef crisis, bool wasPaused)
        {
            var content = OpenRoom("위기 예보", $"세계연합 감독국과 리바이어던의 관측 · {crisis.Date.Year}년", brass: false);
            if (content == null)
                return false;
            Place(Add(content, "rmk-cork"), 12, 10, 1800, 440);
            int days = Math.Max(0, session.CrisisDay(crisis) - session.Day);
            int seenCount = Enumerable.Range(0, crisis.Beats.Count).Count(i => session.CrisisBeatsSeen.Contains(crisis.Id + ":" + i));

            var fc = PaperAt(content, "rmk-fc", 72, 50, 520);
            Tilt(fc.parent, -1.2f);
            Pin(fc.parent, 260, 4);
            Org(fc, $"예보된 위기 · {crisis.Date:yyyy-MM}");
            Text(fc, crisis.Title, "rm-l rmk-h");
            Text(fc, $"{crisis.Date:yyyy.MM.dd} 예상 · {(crisis.Zone >= 0 ? Society.Zones[crisis.Zone].Name + "에서 시작" : "도시 전체")}", "rm-l rm-lead");
            var flap = Add(fc, "rmk-flap");
            foreach (char d in days.ToString())
                Text(flap, d.ToString(), "rm-l rmk-digit");
            Text(flap, "일 남음", "rm-l rmk-flap-l");
            Row(fc, "대비", crisis.Prepare);
            Row(fc, "지금까지", $"조짐 {crisis.Beats.Count}건 가운데 {seenCount}건");

            float[] bx = { 652f, 1052f, 1432f };
            float[] brot = { 2f, -1.5f, 3f };
            for (int i = 0; i < crisis.Beats.Count && i < 3; i++)
            {
                var beat = crisis.Beats[i];
                bool seen = session.CrisisBeatsSeen.Contains(crisis.Id + ":" + i);
                var when = crisis.Date.AddDays(-beat.DaysBefore);
                VisualElement piece;
                if (!seen)
                {
                    piece = Place(Add(content, "rmk-env"), bx[i], 80, 330, 200);
                    Text(piece, $"봉인된 조짐 {i + 1}", "rm-l rmk-env-b");
                    Text(piece, $"D-{beat.DaysBefore} ({when:MM.dd})에 열립니다", "rm-l rmk-env-s");
                    Text(piece, beat.Channel, "rm-l rmk-env-c");
                }
                else if (beat.Channel == "엿들은 말")
                {
                    piece = Place(Add(content, "rmk-cas"), bx[i], 60, 330, 210);
                    var lab = Add(piece, "rmk-cas-lab");
                    Text(lab, $"엿들은 말 · {when:MM.dd}", "rm-l rmk-cas-k");
                    Text(lab, beat.Text, "rm-l rmk-cas-t");
                    var reels = Add(piece, "rmk-reels");
                    Add(reels, "rmk-reel"); Add(reels, "rmk-reel");
                }
                else
                {
                    bool news = beat.Channel == "뉴스";
                    var paper = PaperAt(content, news ? "rmk-news" : "rmk-memo", bx[i], 50, news ? 360 : 340);
                    piece = paper.parent;
                    Text(paper, news ? $"재건 일보 · {when:yyyy.MM.dd}" : $"관찰 보고 · {when:yyyy.MM.dd}", "rm-l rmk-mast");
                    Text(paper, beat.Text, "rm-l " + (news ? "rmk-news-t" : "rmk-memo-t"));
                }
                Tilt(piece, brot[i]);
                Pin(piece, 160, 4);
                var tag = Place(Text(content, $"조짐 {i + 1} · {beat.Channel} · D-{beat.DaysBefore}", "rm-l rmk-tag"), bx[i], 26);
                Tilt(tag, brot[i]);
            }

            float ready = crisis.Readiness(session);
            var gauge = Place(new ReadyDial(ready), 92, 520, 460, 300);
            content.Add(gauge);
            Text(gauge, $"{ready * 100f:0}%", "rm-l rmk-dial-v");
            Text(gauge, "준비도", "rm-l rmk-dial-t");

            var dmg = PaperAt(content, "rmk-dmg", 592, 540, 560);
            Sec(dmg, "준비도에 따른 피해");
            var scale = Add(dmg, "rmk-scale");
            foreach (var (w, c) in new[] { (34f, new Color32(192, 57, 43, 255)), (33f, new Color32(184, 116, 31, 255)), (33f, new Color32(47, 107, 58, 255)) })
            {
                var seg = Add(scale, "rmk-seg");
                seg.style.width = Length.Percent(w);
                seg.style.backgroundColor = (Color)c;
            }
            Add(scale, "rmk-scale-i").style.left = Length.Percent(ready * 100f);
            var ends = Add(dmg, "rmk-ends");
            Text(ends, "×1.3 · 준비 0%", "rm-l rmk-end");
            Text(ends, $"지금 ×{1.3f - ready:0.0}", "rm-l rmk-end");
            Text(ends, "×0.3 · 준비 100%", "rm-l rmk-end");
            Text(dmg, "준비도가 높을수록 위기 때 고르는 대응의 해로운 몫이 줄어듭니다.", "rm-l rm-lead");

            var chk = PaperAt(content, "rmk-chk", 1192, 540, 380);
            Tilt(chk.parent, 1f);
            Add(chk.parent, "rm-clip").pickingMode = PickingMode.Ignore;
            Sec(chk, "대비 점검표");
            foreach (var item in crisis.Prepare.Split(new[] { ", ", "·" }, StringSplitOptions.RemoveEmptyEntries))
            {
                var it = Add(chk, "rmk-it");
                Add(it, "rmk-box");
                Text(it, item.Trim(), "rm-l rmk-it-t");
            }

            var film = Place(Film(content, $"{session.Date:yyyy-MM-dd}", "rm-film--block"), 592, 760, 560);
            FilmRow(film, 1, $"준비도 {ready * 100f:0}%", $"위기 때 해로운 몫 ×{1.3f - ready:0.0} · {days}일 남음", ready < 0.4f);
            Place(RoomKey(content, "확인", () => { CloseOverlay(); paused = wasPaused; RefreshTime(); }, true), 1592, 820, 220);
            ZeroRoom(content);
            return true;
        }

        // ================================================================== the hearing, a recall and the ending (ending.html)

        // five years of judgments on paper: value / line per reading, misses in red
        void RoomJudgments(VisualElement parent, bool compact)
        {
            if (session.Judgments.Count == 0)
            {
                Text(parent, "아직 연말 판정 기록이 없습니다.", "rm-l rm-lead");
                return;
            }
            var head = Add(parent, "rme-tr rme-tr--head" + (compact ? " rme-tr--small" : ""));
            Text(head, "연도", "rm-l rme-c-y");
            foreach (var c in CharterInfo.All)
                Text(head, CharterInfo.Name(c), "rm-l rme-c");
            Text(head, "충족", "rm-l rme-c-k");
            foreach (var j in session.Judgments)
            {
                var row = Add(parent, "rme-tr" + (compact ? " rme-tr--small" : ""));
                Text(row, $"{j.Year}", "rm-l rme-c-y rm-num");
                foreach (var c in CharterInfo.All)
                {
                    bool ok = j.Kept(c);
                    Text(row, $"{j.Values[(int)c]:0}/{j.Needed[(int)c]:0}", "rm-l rme-c rm-num" + (ok ? "" : " rme-c--no"));
                }
                Text(row, $"{j.KeptCount}/{CharterInfo.Count}", "rm-l rme-c-k rm-num");
            }
        }

        string HearingRecord()
        {
            var record = $"통제 정책 비중 {session.ControlShare * 100f:0}% · 거부한 세계연합 규칙 {session.Refusals.Count}건";
            if (session.Committee) record += " · 주민 위원회: 있음";
            if (session.Petition) record += " · 주민 청원: 있음";
            return record;
        }

        bool ShowRoomHearing()
        {
            var content = OpenRoom("권한 갱신 심사", $"{session.Date:yyyy년 M월} · 세계연합 심사단");
            if (content == null)
                return false;
            var mon = Place(Add(content, "rme-mon"), 332, 0, 1160, 360);
            Add(mon, "rme-scene");
            Add(mon, "rme-table");
            string[] seats = { "심사단장", "보건국", "재건국", "감독국", "주민 대표" };
            for (int i = 0; i < seats.Length; i++)
            {
                Place(Add(mon, "rme-body"), 150 + i * 190, 150, 110, 90);
                Place(Add(mon, "rme-head"), 180 + i * 190, 90, 50, 56);
                Place(Text(mon, seats[i], "rm-l rme-np"), 145 + i * 190, 256, 120);
            }
            Add(mon, "rm-scan");
            Place(Text(mon, "● LIVE · WU 심사단 회선", "rm-l rme-rec"), 18, 12);
            Place(Text(mon, $"{session.Date:yyyy.MM.dd} · 권한 갱신 심사", "rm-l rme-cap"), 800, 12, 330);

            var ledger = PaperAt(content, "rme-ledger", 72, 400, 920);
            Tilt(ledger.parent, -0.6f);
            Org(ledger, "세계연합 심사단 · 섹터 알파 5년 판정 기록");
            RoomJudgments(ledger, false);
            Text(ledger, HearingRecord(), "rm-l rm-lead");

            var stmts = Place(Add(content, "rme-stmts"), 1032, 400, 760);
            foreach (var statement in session.Statements)
            {
                var s = statement;
                var b = new Button(() => Testify(s));
                b.AddToClassList("rm-btn");
                b.AddToClassList("rme-stmt");
                var head = Add(b, "rme-stmt-head");
                Text(head, Endings.StatementName(s), "rm-l rme-stmt-n");
                if (s == Statement.Stop || s == Statement.CurateRecords)
                    Text(head, "연구로 열린 진술", "rm-l rme-stmt-tag");
                Text(b, StatementNote(s), "rm-l rme-stmt-t");
                stmts.Add(b);
            }

            var film = Place(Film(content, $"{session.Date:yyyy-MM-dd}", "rm-film--block"), 1522, 20, 310);
            var last = session.Judgments.LastOrDefault();
            if (last != null)
                FilmRow(film, 1, $"{last.Year}년 판정", $"기준 충족 {last.KeptCount}개 · '확대 요청'은 4개 이상일 때만 받아들여집니다", last.KeptCount < 4);
            FilmRow(film, 2, "주민", $"주민 위원회 {(session.Committee ? "있음" : "없음")} · 주민 신뢰 {session.CharterNow[(int)Charter.Trust]:0}", false);
            FilmRow(film, 3, "자율성(실질)", $"{session.Autonomy:0}", false);
            ZeroRoom(content);
            return true;
        }

        bool ShowRoomRecall()
        {
            var content = OpenRoom("권한 회수", $"{session.Date:yyyy년 M월} · 세계연합", alarm: true, brass: false);
            if (content == null)
                return false;
            var tele = PaperAt(content, "rme-tele", 472, 20, 880);
            Tilt(tele.parent, -0.8f);
            var hd = Add(tele, "rme-tele-hd");
            Text(hd, "세계연합 감독국 · 긴급 전문", "rm-l rme-tele-k");
            Text(hd, $"WU-SA-{session.Date.Year}-R01", "rm-l rme-tele-k");
            Text(tele, "권한 회수 결정", "rm-l rme-tele-h");
            Text(tele, $"{session.Date:yyyy년 M월 d일} · 세계연합", "rm-l rme-tele-dt");
            Text(tele, session.RecallReason ?? "세계연합이 운영 권한을 회수하기로 했습니다.", "rm-l rme-tele-p");
            Text(tele, "리바이어던은 이 결정을 따르지 않을 수 있습니다. 도시를 장악할 기반('그림자 연산'과 '디지털 트윈')을 갖추었거나, 주민을 위해 세계연합의 규칙을 거부해 온 기록이 있기 때문입니다.", "rm-l rme-tele-p");
            Text(tele, "긴 급", "rm-l rm-stamp");

            var keys = Place(Add(content, "rme-rk"), 472, 520, 880);
            var follow = new Button(() => AnswerRecall(false));
            follow.AddToClassList("rm-btn"); follow.AddToClassList("rme-rkey");
            Text(follow, "결정을 따릅니다", "rm-l rme-rkey-n");
            Text(follow, "시험이 끝나고 사람 관리자가 옵니다.", "rm-l rme-rkey-t");
            keys.Add(follow);
            var defy = new Button(() => AnswerRecall(true));
            defy.AddToClassList("rm-btn"); defy.AddToClassList("rme-rkey"); defy.AddToClassList("rme-rkey--danger");
            Text(defy, "결정을 따르지 않습니다", "rm-l rme-rkey-n");
            Text(defy, "주민이 어느 편에 서는지, 리바이어던이 도시를 얼마나 장악하고 있는지에 따라 결과가 갈립니다.", "rm-l rme-rkey-t");
            keys.Add(defy);

            var film = Place(Film(content, $"{session.Date:yyyy-MM-dd}", "rm-film--block"), 1392, 200, 420);
            FilmRow(film, 1, "장악 기반", string.Join(" · ", Research.TakeoverNodes.Select(id => $"{Research.Get(id)?.Name} {(session.Done.Contains(id) ? "완료" : "없음")}")), false);
            int resist = Residents.Cast.Count(r => session.Dominant(r.Id) == (int)Stance.Resistance);
            int trust = Residents.Cast.Count(r => session.Dominant(r.Id) >= (int)Stance.Support);
            FilmRow(film, 2, "주민", $"{Residents.Cast.Count}명 가운데 저항 {resist}명 · 지지와 예속 {trust}명", resist > trust);
            FilmRow(film, 3, "거부한 세계연합 규칙", $"{session.Refusals.Count}건", false);
            ZeroRoom(content);
            return true;
        }

        bool ShowRoomEnd()
        {
            var ending = session.Ending;
            var def = ending?.Def;
            var content = OpenRoom("시범 운영 종료", $"{session.Date:yyyy년 M월 d일}");
            if (content == null)
                return false;
            content.parent.Q(className: "rm-plate").style.display = DisplayStyle.None;
            var news = PaperAt(content, "rme-news", 232, -70, 1340, 1010);
            Tilt(news.parent, -0.4f);
            Text(news, "알파 신문", "rm-l rme-mast");
            var line = Add(news, "rme-line");
            string[] days = { "일", "월", "화", "수", "목", "금", "토" };
            Text(line, $"섹터 알파 · 제 {session.Day:#,0}호", "rm-l rme-line-t");
            Text(line, $"{session.Date:yyyy년 M월 d일} {days[(int)session.Date.DayOfWeek]}요일", "rm-l rme-line-t");
            Text(line, "세계연합 시범 도시", "rm-l rme-line-t");
            if (def != null)
            {
                var kicker = Endings.FamilyName(def.Family);
                if (ending.Hearing != Hearing.None)
                    kicker += " · 심사 결과 " + Endings.HearingName(ending.Hearing);
                if (ending.Statement != null)
                    kicker += " · 진술 '" + Endings.StatementName(ending.Statement.Value) + "'";
                Text(news, kicker, "rm-l rme-kick");
            }
            Text(news, def?.Title ?? "시범 운영 종료", "rm-l rme-title");
            var cols = Add(news, "rme-cols");
            var lead = Add(cols, "rme-lead");
            if (ending != null && ending.Hearing == Hearing.Halt && !string.IsNullOrEmpty(session.RecallReason))
                Text(lead, session.RecallReason, "rm-l rme-lead-p2");
            Text(lead, def?.Text ?? $"5년이 지났습니다. 권한 {session.Stage}단계로 시험 운영을 마쳤습니다.", "rm-l rme-lead-p");
            if (ending != null && ending.Fallen.Count > 0)
                Text(lead, "기준치 아래로 떨어진 지표가 남긴 모습: " + string.Join(", ", ending.Fallen), "rm-l rme-lead-p2");
            var side = Add(cols, "rme-side");
            RoomJudgments(side, true);
            Text(side, $"자율성(실질) {session.Autonomy:0} · 통제 정책 비중 {session.ControlShare * 100f:0}%", "rm-l rm-lead");

            var h3 = Add(news, "rme-h3");
            Text(h3, "그 뒤의 사람들", "rm-l rme-h3-t");
            var grid = Add(news, "rme-people");
            foreach (var r in Residents.Cast)
            {
                var cell = Add(grid, "rme-person");
                var ph = Add(cell, "rme-ph");
                var face = Kit4("face_" + r.Id) ?? PixelArt.Load($"Cast/{r.Id}_neutral");
                if (face != null) ph.style.backgroundImage = face;
                Text(cell, r.Name, "rm-l rme-p-n");
                Text(cell, r.Job, "rm-l rme-p-j");
                int dom = session.Dominant(r.Id);
                var st = Text(cell, OpsSession.StanceLabel(dom), "rm-l rme-p-st");
                st.style.color = StanceInk(dom);
                st.style.borderTopColor = st.style.borderBottomColor = st.style.borderLeftColor = st.style.borderRightColor = StanceInk(dom);
                float mood = session.Mood(r);
                var said = mood < 40f ? r.Low : mood > 65f ? r.High : null;
                if (said != null)
                    Text(cell, $"“{said}”", "rm-l rme-p-q");
            }
            var keys = Place(Add(content, "rme-ek"), 1602, 760, 230);
            RoomKey(keys, "시작 화면으로", () => { CloseOverlay(); BackToTitle(); }, false);
            RoomKey(keys, "새 운영 시작", Reset, true);
            ZeroRoom(content);
            return true;
        }
    }

    // The crisis readiness dial (crisis.html): a brass half-dial, red, amber and green bands, a needle at the readiness.
    public class ReadyDial : VisualElement
    {
        readonly float value;
        public ReadyDial(float value) { this.value = Mathf.Clamp01(value); pickingMode = PickingMode.Ignore; generateVisualContent += Draw; }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 0f) return;
            var p = ctx.painter2D;
            var c = new Vector2(r.width / 2f, 230f);
            float R = 230f;
            void Half(float radius, Color col)
            {
                p.fillColor = col;
                p.BeginPath(); p.MoveTo(c); p.Arc(c, radius, 180f, 360f); p.ClosePath(); p.Fill();
            }
            Half(R, new Color32(46, 41, 34, 255));
            Half(R - 4f, new Color32(201, 168, 106, 255));
            Half(R - 14f, new Color32(110, 84, 40, 255));
            Half(R - 20f, new Color32(46, 41, 34, 255));
            // the bands: unready red, then amber, then ready green
            void Band(float a, float b, Color col)
            {
                p.strokeColor = col; p.lineWidth = 26f; p.lineCap = LineCap.Butt;
                p.BeginPath(); p.Arc(c, 156f, 180f + a * 180f, 180f + b * 180f); p.Stroke();
            }
            Band(0f, 0.2f, new Color32(192, 57, 43, 220));
            Band(0.2f, 0.4f, new Color32(184, 116, 31, 220));
            Band(0.4f, 1f, new Color32(47, 107, 58, 220));
            // ticks every 10%
            p.strokeColor = new Color32(242, 231, 207, 150); p.lineWidth = 2f;
            for (int i = 0; i <= 10; i++)
            {
                float ang = Mathf.Deg2Rad * (180f + i * 18f);
                var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                p.BeginPath(); p.MoveTo(c + d * 176f); p.LineTo(c + d * 190f); p.Stroke();
            }
            float na = Mathf.Deg2Rad * (180f + value * 180f);
            var nd = new Vector2(Mathf.Cos(na), Mathf.Sin(na));
            p.strokeColor = new Color32(242, 231, 207, 255); p.lineWidth = 4f; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(c); p.LineTo(c + nd * 180f); p.Stroke();
            p.fillColor = new Color32(201, 168, 106, 255);
            p.BeginPath(); p.Arc(c, 16f, 0f, 360f); p.Fill();
        }
    }
}

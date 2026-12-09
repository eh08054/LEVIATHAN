using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;
using Index = Sector.Ops.Index;

namespace Sector.UI
{
    // Getting started: the briefing (background, goal, the city right now, how to play), a spotlight tour of the
    // main screen, and the 운영 가이드 card on the overview (first steps checklist, then the current goal).
    // Everything shown is read from the session; nothing here changes the game.
    public partial class OpsScreen
    {
        // ------------------------------------------------------------------ briefing

        const int BriefingPages = 4;

        void ShowIntro() => ShowBriefing(0);

        void ShowBriefing(int page)
        {
            paused = true;
            RefreshTime();
            var titles = new[] { "배경", "목표", "현재 상황", "운영 방법" };
            var body = OpenOverlay($"운영 브리핑 · {titles[page]}", "ops-modal--narrow", closable: false);

            var steps = Add(body, "briefing-steps");
            for (int i = 0; i < BriefingPages; i++)
            {
                var step = Text(steps, $"{i + 1}  {titles[i]}", "briefing-step");
                step.EnableInClassList("briefing-step--on", i == page);
                step.EnableInClassList("briefing-step--done", i < page);
            }

            switch (page)
            {
                case 0: BriefBackground(body); break;
                case 1: BriefGoal(body); break;
                case 2: BriefNow(body); break;
                default: BriefHow(body); break;
            }

            var row = Add(body, "ops-row briefing-nav");
            if (page > 0)
                MakeButton(row, "이전", () => ShowBriefing(page - 1), "ops-small");
            Add(row, "spacer");
            if (page < BriefingPages - 1)
            {
                MakeButton(row, "건너뛰기", FinishBriefing, "ops-small");
                MakeButton(row, "다음", () => ShowBriefing(page + 1), "ops-primary");
            }
            else
            {
                MakeButton(row, "바로 시작", FinishBriefing, "ops-small");
                MakeButton(row, "화면 안내 보기", () =>
                {
                    CloseOverlay();
                    StartTour();
                }, "ops-primary");
            }
        }

        void FinishBriefing()
        {
            CloseOverlay();
            GoTo(Page.Overview);
            Toast(mainHud != null ? "오른쪽 '지금 할 일'을 따라 하세요. 반짝이는 단추부터." :"운영 가이드를 따라 첫 정책부터 정하세요.");
        }

        VisualElement Fact(VisualElement parent, string name, string value, string tone = null)
        {
            var row = Add(parent, "brief-fact");
            Text(row, name, "brief-fact-name");
            var v = Text(row, value, "brief-fact-value num");
            if (tone != null)
                v.AddToClassList(tone);
            return row;
        }

        void BriefBackground(VisualElement body)
        {
            Text(body, $"{OpsSession.Start:yyyy년 M월 d일}. 전쟁이 끝나고, 세계연합은 인공 대지 위에 새 도시 섹터 알파를 세웠다. 그 운영을 AI에게 맡기는 5년의 시험이 시작된다. 당신이 그 AI, 리바이어던이다.", "ops-para brief-lead");
            Text(body, "주민은 세계연합이 초청한 사람들이다. 도시는 아직 다 지어지지 않았고, 사람들은 서로를 모른다. " +
                       "세계연합은 운영 헌장의 다섯 조항으로 해마다 당신을 판정한다.", "ops-para");
            var facts = Add(body, "brief-facts");
            Fact(facts, "도시", $"{session.Zones}개 지구 · 인구 {Population(session.ManagedPopulation)}");
            Fact(facts, "맡겨진 분야", string.Join(" · ", session.OpenFields.Select(Policies.FieldName)));
            Fact(facts, "시험 기간", $"{OpsSession.Start:yyyy.MM} ~ {OpsSession.End.AddDays(-1):yyyy.MM} ({OpsTuning.Years}년)");
        }

        void BriefGoal(VisualElement body)
        {
            Text(body, "해마다 연말에 헌장의 다섯 조항(사회 안정·생활 복지·도시 발전·주민 신뢰·사회 균형)을 그해 기준과 비교한다. 기준표는 처음부터 공개되어 있다.", "ops-para brief-lead");
            var table = Add(body, "brief-facts");
            foreach (var c in CharterInfo.All)
                Fact(table, CharterInfo.Name(c), string.Join(" · ", Enumerable.Range(2071, 5).Select(y => $"{y % 100:00}년 {CharterInfo.Threshold(y - 2070, c):0}")));
            var box = Add(body, "brief-box brief-box--good");
            Text(box, "연말 판정", "brief-box-title");
            Text(box, "· 조항 5개를 지키면 권한 +1단계와 행정력 상한 +30, 4개면 +1단계, 3개면 유지, 2개면 경고, 1개 이하면 -1단계.\n" +
                      "· 권한 단계가 오르면 새 분야와 정책 슬롯이 열린다.\n" +
                      "· 주민 신뢰는 분기마다 세계연합 설문으로 정해진다. 그 사이에는 바뀌지 않는다.", "ops-para ops-para--dim");
            var bad = Add(body, "brief-box brief-box--bad");
            Text(bad, "끝나는 경우", "brief-box-title");
            Text(bad, $"· 조항 2개 이하인 해가 두 번 이어지거나, 1단계에서 더 내려가면 권한이 회수된다.\n" +
                      $"· 사회 안정 {OpsTuning.EmergencyStability:0} 미만이 {OpsTuning.EmergencyMonths}개월 이어지면 긴급 감사로 한 단계 내려간다.\n" +
                      $"· 통제할 수 없는 지구가 {OpsTuning.RiotZones}곳을 넘거나, 사람들이 도시를 떠나거나, 의료와 배급이 무너지면 도시가 무너진다.\n" +
                      "· 2075년 말에는 권한 갱신 심사가 열리고, 리바이어던이 진술한다. 결말은 도시가 된 모습과 심사 결과로 정해진다.", "ops-para ops-para--dim");
        }

        void BriefNow(VisualElement body)
        {
            Text(body, "도시는 막 문을 열었다. 서로 모르는 사람들이 한 도시에서 살기 시작했다. 아무것도 하지 않으면 지구마다 긴장이 쌓이고 번진다.", "ops-para brief-lead");
            var facts = Add(body, "brief-facts");
            foreach (var c in CharterInfo.All)
            {
                float v = session.CharterValue(c), need = session.ThisYearThreshold(c);
                Fact(facts, CharterInfo.Name(c), $"{v:0} / 올해 기준 {need:0}", v >= need ? "tone-good" : "tone--warn");
            }
            Fact(facts, "자율성(체감) · 실질", $"{session.Indices[Index.AutonomyFelt]:0} · {session.Autonomy:0}");
            Text(body, "자율성은 판정 조항이 아니다. 주민이 스스로 고르는 정도이고, 결말이 그것을 본다.", "ops-para ops-para--dim");
        }

        void BriefHow(VisualElement body)
        {
            void Item(IconKind icon, string title, string text)
            {
                var row = Add(body, "brief-item");
                Badge(row, icon, null, "badge badge--small");
                var t = Add(row, "brief-item-text");
                Text(t, title, "brief-item-title");
                Text(t, text, "brief-item-desc");
            }
            Item(IconKind.Policy, "정책", $"분야마다 [통제]와 [유도]가 있다. 슬롯 {session.Slots}개까지 동시에 시행한다. 켜고 끄는 것은 월간 결산 직후에만, 강도(1~3)는 주 1회 바꿀 수 있다. " +
                                         "통제는 바로 쓸 수 있지만 주민이 알아채고(체감 자율성 하락) 효과가 점점 약해진다. 유도는 연구가 필요하지만 주민은 모른다.");
            Item(IconKind.Research, "연구", "정보를 써서 교육·심리·기술·생명 과학을 연구한다. 유도 정책이 열리고, 행정력과 유지비가 나아진다. 한 번에 하나씩.");
            Item(IconKind.Facility, "시설", "행정력으로 짓는다. 발전소는 기관의 여유(행정력)를, 센서망은 정보를, 공원·상담소는 행복과 안정을 준다.");
            Item(IconKind.Bolt, "행정력과 정보", "행정력은 기관과 사람들이 지시를 따라 주는 양이다. 매주 기본 몫이 들어오고, 헌장 지표가 올해 최고값을 넘어설 때와 이상 징후를 해결할 때 더 얻는다. 정책 유지비와 대응에 쓴다. 정보는 아는 것으로, 연구와 분석에 쓴다.");
            Item(IconKind.Alert, "사건", "사건이 오면 시간이 멈추고 대응을 고른다. 고른 답은 뒤의 사건으로 이어진다. 이어진 일은 운영 기록과 보고서의 '이번 달의 연쇄'에 남는다.");
            Item(IconKind.Gauge, "시간", "▶로 시간을 흐르게 한다 (하루 = 8초, 1×·2×·4×). 매달 1일에 결산이 나오고, 1월 결산에서 지난해 조항을 판정한다.");
        }

        // ------------------------------------------------------------------ spotlight tour

        sealed class TourStep
        {
            public Func<IEnumerable<VisualElement>> Targets;
            public string Title, Text;
        }

        VisualElement tour, tourFrame, tourCard;
        readonly VisualElement[] tourShades = new VisualElement[4];
        Label tourTitle, tourText, tourCount;
        Button tourBack, tourNext;
        List<TourStep> tourSteps;
        int tourAt;
        IVisualElementScheduledItem tourTick;

        IEnumerable<VisualElement> Q(string className) => root.Query(className: className).ToList();

        List<TourStep> BuildTourSteps() => mainHud != null ? BuildHudTourSteps() : new List<TourStep>
        {
            new TourStep { Targets = () => Q("resource"), Title = "자원",
                Text = "행정력(현재/최대, 주당 증감)은 정책·시설 유지비와 건설에 쓴다. 정보는 연구에 쓴다. 인구는 관리 구역에 사는 주민 수다." },
            new TourStep { Targets = () => Q("clock"), Title = "시간",
                Text = "▶로 시간을 흐르게 하고 1×·2×·4×로 빠르게 한다. 지금은 멈춰 있다. 아래 줄에 다음 월간 결산까지 남은 날이 보인다." },
            new TourStep { Targets = () => Q("delegation").Concat(Q("delegation-panel")), Title = "위임 게이지",
                Text = $"칸 하나가 한 달이다. 공개 지표(실제 자율성을 뺀 네 지표)의 합이 다음 단계 기준을 넘은 채로 한 달을 마치면 한 칸이 차고, {OpsTuning.StreakMonths}칸이 다 차면 위임 단계가 오른다. " +
                       "기준 아래로 한 달을 마치면 처음부터 다시. 이번 달 칸은 기준을 넘는 동안 날짜만큼 차오르고, 미달이면 주황 테두리로 비어 있다. " +
                       "왼쪽 '위임 현황'에서 기준까지 남은 점수와 다음에 열릴 권한을 본다." },
            new TourStep { Targets = () => Q("status"), Title = "핵심 지표",
                Text = $"가장 위가 사회 안정이다. 0이 되면 끝난다. 행복과 사회 정합이 아래에 있다. ▲▼는 지난주 대비 변화다. " +
                       "자율성은 두 가지다. 주민이 체감 자율성은 통제 정책에 떨어지고, 실제 자율성은 유도 정책에 조용히 떨어진다." },
            new TourStep { Targets = () => Q("city-window"), Title = "도시",
                Text = "관리 구역이 표시된다. 표지를 누르면 그 구역 현황을 본다. 사건이 나면 해당 구역에서 붉은 파동이 퍼진다. 빈 곳을 드래그해 이동하고 휠로 확대한다." },
            new TourStep { Targets = () => Q("policy"), Title = "정책 요약",
                Text = "시행 중인 정책과 남은 슬롯이다. '정책 결정'에서 정책을 켜고 끈다. " +
                       (session.PolicyWindowOpen ? "지금은 결산 직후라 정책을 바꿀 수 있는 기간이다." : "켜고 끄는 것은 다음 결산 직후에 다시 열린다.") },
            new TourStep { Targets = () => Q("research"), Title = "연구",
                Text = "진행 중인 연구와 예상 완료일이다. '연구 개발'에서 과제를 고른다. 유도 정책은 연구로 열린다." },
            new TourStep { Targets = () => Q("sidebar"), Title = "메뉴",
                Text = "정책·연구·시민 관찰·관찰 시스템·도시 시설·결산 보고서·운영 기록 화면으로 간다. 도시 현황으로 언제든 돌아온다." },
            new TourStep { Targets = () => Q("guide"), Title = "운영 가이드",
                Text = "처음 할 일과 지금의 목표가 여기 나온다. 항목을 누르면 해당 화면으로 간다. 오른쪽 위 ⓘ 버튼으로 이 안내를 다시 볼 수 있다." },
        };

        // The tour of the main HUD v2 (MainHud.uxml): the old top bar, side menu and overview panels are hidden there.
        List<TourStep> BuildHudTourSteps() => new List<TourStep>
        {
            new TourStep { Targets = () => Q("mh-emblem").Concat(Q("mh-stage")), Title = "권한 단계",
                Text = $"세계연합이 맡긴 권한 단계와, 지금 지키고 있는 헌장 조항 수(칸 다섯)다. 연말에 4개 이상이면 단계가 오르고 1개 이하면 내려간다. " +
                       "엠블럼을 누르면 결산 보고서로 간다." },
            new TourStep { Targets = () => Q("mh-clock"), Title = "시간",
                Text = "▶로 시간을 흐르게 하고 1×·2×·4×로 빠르게 한다 (하루 = 8초). 지금은 멈춰 있다. 매달 1일에 결산이 나오고, 1월 결산에서 지난해 조항을 판정한다." },
            new TourStep { Targets = () => Q("mh-crisis"), Title = "위기 예보",
                Text = "다가오는 위기와 남은 날(D-), 준비 정도다. 누르면 예보를 본다. 준비가 될수록 위기의 피해가 줄어든다." },
            new TourStep { Targets = () => Q("mh-res"), Title = "자원",
                Text = "행정력은 정책 유지비와 사건 대응, 건설에 쓴다. 정보는 연구와 분석에 쓴다. 마지막은 도시의 인구다. 오른쪽 끝 버튼은 도움말·저장·초기화 메뉴다." },
            new TourStep { Targets = () => Q("mh-gauges"), Title = "헌장 지표",
                Text = "다섯 조항의 지금 값과 올해 기준이다. 기준 아래로 내려가면 주황, 한참 아래면 빨강이다. " +
                       "주민 신뢰는 분기 설문 때만 바뀐다. 누르면 결산 보고서로 간다." },
            new TourStep { Targets = () => Q("city-window"), Title = "도시",
                Text = "구역에 마우스를 올리면 그 구역이 빛나고 상태가 보인다. 누르면 구역 카드(긴장, 원인, 시설, 건설)가 열린다. " +
                       "드래그로 이동, 휠로 확대, 더블클릭으로 처음 위치로 돌아온다. 사건이 나면 그 구역에서 붉은 파동이 퍼진다." },
            new TourStep { Targets = () => Q("mh-feed"), Title = "소식",
                Text = "가장 긴장한 구역과 최근 기록이 카드로 올라온다. 누르면 해당 화면으로 간다." },
            new TourStep { Targets = () => Q("mh-corner"), Title = "지도 겹과 보기",
                Text = "지도·긴장·만족·인구·에너지 겹으로 구역을 색칠해 본다. 아래 단추로 도시 그림과 입체 모형을 바꾼다." },
            new TourStep { Targets = () => Q("mh-mini"), Title = "미니맵",
                Text = "도시 전체 모습이다. 누르면 처음 위치로 돌아온다." },
            new TourStep { Targets = () => Q("mh-dock"), Title = "명령",
                Text = "도시·정책·연구·시민·관찰·시설·보고서·기록 화면으로 간다. 같은 단추를 다시 누르면 도시로 돌아온다. " +
                       (session.PolicyWindowOpen ? "지금은 결산 직후라 '정책'에서 정책을 켜고 끌 수 있다." : "정책을 켜고 끄는 것은 다음 결산 직후에 열린다.") },
            new TourStep { Targets = () => Q("mh-todo"), Title = "지금 할 일",
                Text = "무엇을 할지 모르겠으면 여기를 본다. 다음에 할 일 하나가 크게 나오고, 누르면 그 화면으로 간다. 필요한 단추는 금색으로 반짝인다. " +
                       "처음 한 달은 첫 걸음을, 그 뒤로는 기다리는 일과 목표를 보여 준다. 이 안내는 오른쪽 위 메뉴의 '도움말'에서 다시 볼 수 있다." },
        };

        // a step whose targets are all hidden (e.g. no crisis ahead) is passed over
        bool TourVisible(TourStep step) => step.Targets().Any(e =>
            e.resolvedStyle.display != DisplayStyle.None && e.worldBound.width > 0f && !float.IsNaN(e.worldBound.width));

        void StartTour()
        {
            GoTo(Page.Overview);
            paused = true;
            RefreshTime();
            overlayOpen = true;
            tourSteps = BuildTourSteps().Where(TourVisible).ToList();
            tourAt = 0;
            if (tour == null)
                BuildTour();
            tour.style.display = DisplayStyle.Flex;
            tour.BringToFront();
            ShowTourStep();
            tourTick?.Pause();
            tourTick = tour.schedule.Execute(PlaceTour).Every(50);
        }

        void BuildTour()
        {
            tour = Add(root, "tour");
            for (int i = 0; i < 4; i++)
                tourShades[i] = Add(tour, "tour-shade");
            tourFrame = Add(tour, "tour-frame");
            tourFrame.pickingMode = PickingMode.Ignore;
            tourCard = Add(tour, "tour-card");
            var head = Add(tourCard, "tour-head");
            tourTitle = Text(head, "", "tour-title");
            tourCount = Text(head, "", "tour-count num");
            tourText = Text(tourCard, "", "tour-text");
            var row = Add(tourCard, "ops-row");
            MakeButton(row, "안내 종료", EndTour, "ops-small tour-skip");
            Add(row, "spacer");
            tourBack = MakeButton(row, "이전", () => StepTour(-1), "ops-small");
            tourNext = MakeButton(row, "다음", () => StepTour(+1), "ops-primary");
        }

        void StepTour(int step)
        {
            sfx?.Play(Cue.Click);
            if (tourAt + step >= tourSteps.Count)
            {
                EndTour();
                return;
            }
            tourAt = Mathf.Clamp(tourAt + step, 0, tourSteps.Count - 1);
            ShowTourStep();
        }

        void ShowTourStep()
        {
            var step = tourSteps[tourAt];
            tourTitle.text = step.Title;
            tourText.text = step.Text;
            tourCount.text = $"{tourAt + 1} / {tourSteps.Count}";
            tourBack.SetEnabled(tourAt > 0);
            tourNext.text = tourAt == tourSteps.Count - 1 ? "시작하기" : "다음";
            PlaceTour();
        }

        void EndTour()
        {
            tourTick?.Pause();
            tour.style.display = DisplayStyle.None;
            overlayOpen = false;
            Refresh();
            Toast(mainHud != null ? "오른쪽 '지금 할 일'을 따라 하세요. 반짝이는 단추부터."
                : "▶를 눌러 시간을 흐르게 하세요. 먼저 운영 가이드의 할 일부터.");
        }

        // Shades the screen except the step's targets, frames them and puts the card beside them.
        void PlaceTour()
        {
            if (tour == null || tour.style.display == DisplayStyle.None || tourSteps == null)
                return;
            var screen = root.contentRect;
            Rect? box = null;
            foreach (var e in tourSteps[tourAt].Targets())
            {
                var b = e.worldBound;
                if (b.width <= 0f || float.IsNaN(b.width) || e.resolvedStyle.display == DisplayStyle.None)
                    continue;
                var r = new Rect(root.WorldToLocal(b.position), b.size);
                box = box == null ? r : Rect.MinMaxRect(Mathf.Min(box.Value.xMin, r.xMin), Mathf.Min(box.Value.yMin, r.yMin),
                    Mathf.Max(box.Value.xMax, r.xMax), Mathf.Max(box.Value.yMax, r.yMax));
            }
            var t = box ?? new Rect(screen.width / 2f, screen.height / 2f, 0f, 0f);
            const float pad = 6f;
            t = Rect.MinMaxRect(Mathf.Max(0f, t.xMin - pad), Mathf.Max(0f, t.yMin - pad),
                Mathf.Min(screen.width, t.xMax + pad), Mathf.Min(screen.height, t.yMax + pad));

            void Set(VisualElement e, float x, float y, float w, float h)
            {
                e.style.left = x;
                e.style.top = y;
                e.style.width = Mathf.Max(0f, w);
                e.style.height = Mathf.Max(0f, h);
            }
            Set(tourShades[0], 0f, 0f, screen.width, t.yMin);                           // above
            Set(tourShades[1], 0f, t.yMax, screen.width, screen.height - t.yMax);       // below
            Set(tourShades[2], 0f, t.yMin, t.xMin, t.height);                           // left
            Set(tourShades[3], t.xMax, t.yMin, screen.width - t.xMax, t.height);        // right
            Set(tourFrame, t.x, t.y, t.width, t.height);
            tourFrame.style.display = box == null ? DisplayStyle.None : DisplayStyle.Flex;

            // Card: right of the target, else left, else below, else above; kept on screen.
            float cw = tourCard.layout.width > 0f ? tourCard.layout.width : 380f;
            float ch = tourCard.layout.height > 0f && !float.IsNaN(tourCard.layout.height) ? tourCard.layout.height : 200f;
            const float gap = 16f, margin = 16f;
            float x, y;
            if (t.xMax + gap + cw <= screen.width - margin)
            {
                x = t.xMax + gap;
                y = t.yMin;
            }
            else if (t.xMin - gap - cw >= margin)
            {
                x = t.xMin - gap - cw;
                y = t.yMin;
            }
            else if (t.yMax + gap + ch <= screen.height - margin)
            {
                x = t.center.x - cw / 2f;
                y = t.yMax + gap;
            }
            else
            {
                x = t.center.x - cw / 2f;
                y = t.yMin - gap - ch;
            }
            tourCard.style.left = Mathf.Clamp(x, margin, Mathf.Max(margin, screen.width - margin - cw));
            tourCard.style.top = Mathf.Clamp(y, margin, Mathf.Max(margin, screen.height - margin - ch));
        }

        // ------------------------------------------------------------------ 운영 가이드 card

        VisualElement guideBody, guideCard;
        Label guideTitle;
        bool guideFolded;

        void BuildGuide(VisualElement window)
        {
            var card = guideCard = Add(window, "guide");
            var head = Add(card, "guide-head");
            Badge(head, IconKind.Target, null, "badge badge--small");
            guideTitle = Text(head, "운영 가이드", "guide-title");
            var fold = MakeButton(head, "접기", null, "ops-small guide-fold");
            fold.clicked += () =>
            {
                guideFolded = !guideFolded;
                fold.text = guideFolded ? "펼치기" : "접기";
                RefreshGuide();
            };
            guideBody = Add(card, "guide-body");
        }

        // First steps, read from the session (so a loaded game shows the right ticks).
        IEnumerable<(string text, bool done, Action go)> GuideSteps()
        {
            yield return ("정책을 하나 이상 시행한다", session.Active.Count > 0, () => GoTo(Page.Policy));
            yield return ("연구 과제를 시작한다", session.CurrentResearch != null || session.Done.Count > 0, () => GoTo(Page.Research));
            yield return ("▶로 시간을 흐르게 한다", session.Day > 0, null);
            yield return ("주민 사건에 대응한다", session.Seen.Count > 0, null);
            yield return ("첫 월간 결산을 확인한다", session.Day >= 31, () => GoTo(Page.Report));
        }

        void RefreshGuide()
        {
            if (guideBody == null || session == null)
                return;
            guideBody.Clear();
            guideBody.style.display = guideFolded ? DisplayStyle.None : DisplayStyle.Flex;
            var steps = GuideSteps().ToList();
            int done = steps.Count(s => s.done);
            // First steps show for the first two months at most; after that only the goal.
            bool learning = done < steps.Count && session.Day < 62;
            guideTitle.text = learning ? $"운영 가이드 · 처음 할 일 {done}/{steps.Count}" : $"{session.Year}막 {session.ActName} · 목표";
            if (guideFolded)
                return;

            if (learning)
            {
                bool nextMarked = false;
                foreach (var (text, isDone, go) in steps)
                {
                    var row = new Button(() => go?.Invoke());
                    row.AddToClassList("guide-step");
                    row.EnableInClassList("guide-step--done", isDone);
                    bool next = !isDone && !nextMarked;
                    nextMarked |= next;
                    row.EnableInClassList("guide-step--next", next);
                    row.SetEnabled(go != null || isDone || next);
                    Text(row, isDone ? "●" : next ? "▶" : "○", "guide-mark").pickingMode = PickingMode.Ignore;
                    Text(row, text, "guide-text").pickingMode = PickingMode.Ignore;
                    if (go != null && !isDone)
                        Text(row, "›", "guide-go").pickingMode = PickingMode.Ignore;
                    guideBody.Add(row);
                }
            }

            // The goals: this year's audit and this quarter's directive, then the danger line.
            var goal = Add(guideBody, "guide-goal");
            RenderGoalTracker(goal);
            float stability = session.Indices[Index.Stability];
            if (session.FallStreak > 0)
                Text(goal, $"경고: 사회 안정 {OpsTuning.FallStability:0} 미만 {session.FallStreak}/{OpsTuning.FallMonths}개월. 이어지면 단계가 내려간다.", "guide-warn tone--bad");
            else if (stability < 35f)
                Text(goal, $"사회 안정 {stability:0}: 0이 되면 붕괴한다. 안정부터 끌어올려야 한다.", "guide-warn tone--warn");
        }
    }
}

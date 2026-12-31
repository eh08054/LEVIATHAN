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
            if (roomTrial && RoomBriefing(page))   // the control room's folder (OpsRoomScreens.cs)
                return;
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
                MakeButton(row, tutorAhead ? "브리핑 건너뛰기" : "건너뛰기", FinishBriefing, "ops-small");
                MakeButton(row, "다음", () => ShowBriefing(page + 1), "ops-primary");
            }
            else if (tutorAhead)
                MakeButton(row, "튜토리얼 시작", FinishBriefing, "ops-primary");   // the first game's tutorial follows (OpsTutorial.cs)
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
            if (tutorAhead)
            {
                StartTutorial();
                return;
            }
            GoTo(Page.Overview);
            Toast(mainHud != null ? "화면 오른쪽의 '지금 할 일'을 따라 진행하십시오. 금색으로 반짝이는 단추부터 누르면 됩니다." : "운영 가이드를 따라 첫 정책부터 정하십시오.");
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

        string[] BriefBackgroundText() => new[]
        {
            $"{OpsSession.Start:yyyy년 M월 d일}, 세계연합이 인공 대지 위에 세운 도시 섹터 알파에 첫 주민들이 입주합니다. " +
                       $"세계연합은 이 도시의 운영을 {OpsTuning.Years}년 동안 AI 리바이어던에게 맡기는 시험을 시작했습니다.",
            "주민은 세계연합이 골라서 초청한 기술자와 노동자, 그리고 그 가족들입니다. 도시는 아직 다 지어지지 않았고, 주민들은 서로를 알지 못합니다. " +
                       "세계연합은 해마다 연말에 운영 헌장에 정한 다섯 가지 도시 평가 지표를 확인해서 운영 결과를 평가합니다.",
        };

        void BriefBackground(VisualElement body)
        {
            var text = BriefBackgroundText();
            Text(body, text[0], "ops-para brief-lead");
            Text(body, text[1], "ops-para");
            var facts = Add(body, "brief-facts");
            Fact(facts, "도시 규모", $"{session.Zones}개 지구 · 인구 {Population(session.ManagedPopulation)}");
            Fact(facts, "리바이어던이 맡은 정책 분야", string.Join(" · ", session.OpenFields.Select(Policies.FieldName)));
            Fact(facts, "시험 운영 기간", $"{OpsSession.Start:yyyy.MM} ~ {OpsSession.End.AddDays(-1):yyyy.MM} ({OpsTuning.Years}년)");
        }

        const string BriefGoalLead = "세계연합은 해마다 연말에 다섯 가지 도시 평가 지표(사회 안정, 생활 복지, 도시 발전, 주민 신뢰, 사회 균형)를 확인하고, 각 지표가 그해의 기준치 이상인지 판정합니다. " +
                       "해마다의 기준치는 아래 기준표에 처음부터 공개되어 있습니다.";

        const string BriefJudgeRules = "· 다섯 지표가 모두 기준치 이상이면 권한이 한 단계 오르고, 행정력 상한이 30 늘어납니다.\n" +
                      "· 기준치 이상인 지표가 4개이면 권한이 한 단계 오르고, 3개이면 권한 단계가 그대로 유지됩니다.\n" +
                      "· 기준치 이상인 지표가 2개뿐이면 세계연합이 경고하고, 1개 이하이면 권한이 한 단계 내려갑니다.\n" +
                      "· 권한 단계가 오르면 리바이어던이 맡는 정책 분야가 늘어나고, 동시에 시행할 수 있는 정책의 수(정책 슬롯)도 늘어납니다.\n" +
                      "· 주민 신뢰 값은 세계연합이 분기마다 하는 주민 설문으로 정해지며, 설문과 설문 사이에는 바뀌지 않습니다.";

        static string BriefEndRules => "· 기준치 이상인 지표가 2개 이하인 해가 두 해 연속으로 나오거나, 권한 1단계에서 한 단계 더 내려가게 되면 세계연합이 권한을 회수합니다.\n" +
                      $"· 사회 안정 값이 {OpsTuning.EmergencyStability:0} 미만인 상태가 {OpsTuning.EmergencyMonths}개월 동안 이어지면 긴급 감사가 열리고, 권한이 한 단계 내려갑니다.\n" +
                      $"· 통제 불능인 지구가 동시에 {OpsTuning.RiotZones}곳 이상이 되거나, 주민들이 도시를 떠나거나, 의료와 배급 체계가 무너지면 도시가 무너지고 운영이 끝납니다.\n" +
                      "· 2075년 말에는 세계연합이 권한 갱신 심사를 열고, 리바이어던은 그 심사에서 진술합니다. 게임의 결말은 그때까지 도시가 바뀐 모습과 심사 결과에 따라 정해집니다.";

        void BriefGoal(VisualElement body)
        {
            Text(body, BriefGoalLead, "ops-para brief-lead");
            var table = Add(body, "brief-facts");
            foreach (var c in CharterInfo.All)
                Fact(table, CharterInfo.Name(c), string.Join(" · ", Enumerable.Range(2071, 5).Select(y => $"{y % 100:00}년 {CharterInfo.Threshold(y - 2070, c):0}")));
            var box = Add(body, "brief-box brief-box--good");
            Text(box, "연말 판정", "brief-box-title");
            Text(box, BriefJudgeRules, "ops-para ops-para--dim");
            var bad = Add(body, "brief-box brief-box--bad");
            Text(bad, "운영이 끝나는 경우", "brief-box-title");
            Text(bad, BriefEndRules, "ops-para ops-para--dim");
        }

        const string BriefNowLead = "도시는 이제 막 문을 열었고, 서로 모르는 사람들이 한 도시에서 함께 살기 시작했습니다. " +
                       "리바이어던이 아무것도 하지 않으면 지구마다 주민들의 긴장이 쌓이고, 쌓인 긴장은 이웃 지구로 번집니다.";

        const string BriefAutonomy = "자율성(실질)은 주민이 리바이어던의 간섭 없이 스스로 결정하는 생활이 실제로 얼마나 남아 있는지를 나타냅니다. 세계연합의 연말 판정에는 들어가지 않고 리바이어던만 보는 값이며, 게임의 결말에 영향을 줍니다. " +
                       "주민이 스스로 결정한다고 느끼는 정도는 따로 주민 신뢰 설문의 '내 생활은 내가 정한다' 항목에 나타납니다.";

        void BriefNow(VisualElement body)
        {
            Text(body, BriefNowLead, "ops-para brief-lead");
            var facts = Add(body, "brief-facts");
            foreach (var c in CharterInfo.All)
            {
                float v = session.CharterValue(c), need = session.ThisYearThreshold(c);
                Fact(facts, CharterInfo.Name(c), $"현재 {v:0} · 올해 기준치 {need:0}", v >= need ? "tone-good" : "tone--warn");
            }
            Fact(facts, "자율성(실질)", $"{session.Autonomy:0}");
            Text(body, BriefAutonomy, "ops-para ops-para--dim");
        }

        void BriefHow(VisualElement body)
        {
            foreach (var (icon, title, text) in BriefHowItems())
            {
                var row = Add(body, "brief-item");
                Badge(row, icon, null, "badge badge--small");
                var t = Add(row, "brief-item-text");
                Text(t, title, "brief-item-title");
                Text(t, text, "brief-item-desc");
            }
        }

        List<(IconKind icon, string title, string text)> BriefHowItems()
        {
            var items = new List<(IconKind, string, string)>();
            void Item(IconKind icon, string title, string text) => items.Add((icon, title, text));
            Item(IconKind.Policy, "정책", $"정책 분야마다 [통제] 정책과 [유도] 정책이 있으며, 정책 슬롯 수({session.Slots}개)만큼 동시에 시행할 수 있습니다. " +
                                         "정책을 켜고 끄는 일은 월간 결산 직후에만 할 수 있고, 정책의 강도(1~3)는 일주일에 한 번 바꿀 수 있습니다. " +
                                         "통제 정책은 처음부터 시행할 수 있지만, 주민이 통제를 알아채서 주민 신뢰가 떨어지고, 시간이 지날수록 효과가 약해집니다. " +
                                         "유도 정책은 대부분 연구를 마쳐야 선택할 수 있지만, 주민은 유도를 알아채지 못합니다.");
            Item(IconKind.Research, "연구", "정보를 써서 교육, 심리, 기술, 생명 과학 분야를 연구합니다. 연구를 마치면 리바이어던이 맡는 업무가 늘어나고, 일부 연구는 새 정책을 선택할 수 있게 해 줍니다. " +
                                           "연구는 한 번에 하나씩만 진행할 수 있습니다.");
            Item(IconKind.Facility, "시설", "행정력을 써서 지구에 시설을 짓습니다. 발전소는 매주 들어오는 행정력을, 센서망은 매주 들어오는 정보를 늘립니다. " +
                                           "공원, 상담소, 돌봄 센터 같은 생활 시설은 생활 복지와 사회 안정을 높입니다.");
            Item(IconKind.Bolt, "행정력과 정보", "행정력은 기관과 주민이 리바이어던의 지시를 따라 주는 정도를 나타냅니다. 행정력은 매주 기본 수입이 들어오고, " +
                                              "도시 평가 지표가 올해의 최고값을 넘어섰을 때와 이상 징후에 대응했을 때 더 얻습니다. 행정력은 정책과 시설의 유지비, 연구 시작, 시설 건설, 사건과 이상 징후 대응에 씁니다. " +
                                              "정보는 리바이어던이 도시에 대해 알고 있는 양을 나타내며, 연구와 분석에 씁니다.");
            Item(IconKind.Alert, "사건", "사건이 일어나면 시간이 멈추고, 리바이어던이 대응 방법을 고릅니다. 고른 대응은 이후의 사건으로 이어지며, " +
                                        "이렇게 이어진 일은 운영 기록과 보고서의 '이번 달, 앞선 결정이 불러온 사건'에 기록됩니다.");
            Item(IconKind.Gauge, "시간", "▶ 단추를 누르면 시간이 흐릅니다. 게임 속 하루는 실제 시간 8초이며, 1×·2×·4× 단추로 속도를 바꿀 수 있습니다. " +
                                        "매달 1일에 월간 결산이 나오고, 1월 결산에서는 지난해 연말에 각 지표가 기준치 이상이었는지 판정합니다.");
            return items;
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
                Text = "행정력(현재/최대, 주당 증감)은 정책·시설 유지비와 건설에 씁니다. 정보는 연구에 씁니다. 인구는 리바이어던이 관리하는 지구에 사는 주민 수입니다." },
            new TourStep { Targets = () => Q("clock"), Title = "시간",
                Text = "▶로 시간을 흐르게 하고 1×·2×·4×로 빠르게 합니다. 지금은 멈춰 있습니다. 아래 줄에 다음 월간 결산까지 남은 날이 보입니다." },
            new TourStep { Targets = () => Q("delegation").Concat(Q("delegation-panel")), Title = "위임 게이지",
                Text = $"칸 하나가 한 달입니다. 공개 지표(실제 자율성을 뺀 네 지표)의 합이 다음 단계 기준을 넘은 채로 한 달을 마치면 한 칸이 차고, {OpsTuning.StreakMonths}칸이 다 차면 위임 단계가 오릅니다. " +
                       "기준 아래로 한 달을 마치면 칸을 처음부터 다시 채웁니다. 이번 달 칸은 기준을 넘는 동안 날짜만큼 차오르고, 미달이면 주황 테두리로 비어 있습니다. " +
                       "왼쪽 '위임 현황'에서 기준까지 남은 점수와 다음에 열릴 권한을 봅니다." },
            new TourStep { Targets = () => Q("status"), Title = "핵심 지표",
                Text = $"가장 위가 사회 안정입니다. 0이 되면 끝납니다. 행복과 사회 정합이 아래에 있습니다. ▲▼는 지난주 대비 변화입니다. " +
                       "자율성은 두 가지입니다. 주민이 체감하는 자율성은 통제 정책에 떨어지고, 실제 자율성은 유도 정책에 조용히 떨어집니다." },
            new TourStep { Targets = () => Q("city-window"), Title = "도시",
                Text = "리바이어던이 관리하는 지구가 표시됩니다. 표지를 누르면 그 지구의 현황을 봅니다. 사건이 나면 해당 지구에서 붉은 파동이 퍼집니다. 빈 곳을 드래그해 이동하고 휠로 확대합니다." },
            new TourStep { Targets = () => Q("policy"), Title = "정책 요약",
                Text = "시행 중인 정책과 남은 슬롯입니다. '정책 결정'에서 정책을 켜고 끕니다. " +
                       (session.PolicyWindowOpen ? "지금은 결산 직후라 정책을 바꿀 수 있는 기간입니다." : "정책을 켜고 끄는 일은 다음 결산 직후에 다시 할 수 있습니다.") },
            new TourStep { Targets = () => Q("research"), Title = "연구",
                Text = "진행 중인 연구와 예상 완료일입니다. '연구 개발'에서 과제를 고릅니다. 유도 정책은 연구를 마치면 선택할 수 있습니다." },
            new TourStep { Targets = () => Q("sidebar"), Title = "메뉴",
                Text = "정책·연구·시민 관찰·관찰 시스템·도시 시설·결산 보고서·운영 기록 화면으로 갑니다. 도시 현황으로 언제든 돌아옵니다." },
            new TourStep { Targets = () => Q("guide"), Title = "운영 가이드",
                Text = "처음 할 일과 지금의 목표가 여기 나옵니다. 항목을 누르면 해당 화면으로 갑니다. 오른쪽 위 ⓘ 버튼으로 이 안내를 다시 볼 수 있습니다." },
        };

        // The tour of the main HUD v2 (MainHud.uxml): the old top bar, side menu and overview panels are hidden there.
        List<TourStep> BuildHudTourSteps() => new List<TourStep>
        {
            new TourStep { Targets = () => Q("mh-emblem").Concat(Q("mh-stage")), Title = "권한 단계",
                Text = "세계연합이 리바이어던에게 맡긴 권한의 단계를 보여 줍니다. 아래 다섯 칸 가운데 불이 켜진 칸의 수는 지금 기준치 이상인 도시 평가 지표의 수입니다. " +
                       "연말 판정에서 기준치 이상인 지표가 4개 이상이면 권한 단계가 오르고, 1개 이하이면 내려갑니다. 엠블럼을 누르면 결산 보고서 화면으로 갑니다." },
            new TourStep { Targets = () => Q("mh-clock"), Title = "시간",
                Text = "▶ 단추를 누르면 시간이 흐르고, 1×·2×·4× 단추로 속도를 바꿀 수 있습니다. 게임 속 하루는 실제 시간 8초입니다. 지금은 시간이 멈춰 있습니다. " +
                       "매달 1일에 월간 결산이 나오고, 1월 결산에서는 지난해 연말에 각 지표가 기준치 이상이었는지 판정합니다." },
            new TourStep { Targets = () => Q("mh-crisis"), Title = "위기 예보",
                Text = "다가오는 위기까지 남은 날 수(D-)와, 그 위기에 대비한 준비 정도를 보여 줍니다. 누르면 위기 예보를 볼 수 있습니다. " +
                       "준비 정도가 높을수록 위기가 주는 피해가 줄어듭니다." },
            new TourStep { Targets = () => Q("mh-res"), Title = "자원",
                Text = "행정력은 정책과 시설의 유지비, 연구 시작, 시설 건설, 사건과 이상 징후 대응에 쓰고, 정보는 연구와 분석에 씁니다. 마지막 숫자는 도시의 인구입니다. " +
                       "오른쪽 끝 단추를 누르면 도움말, 저장, 초기화 메뉴가 열립니다." },
            new TourStep { Targets = () => Q("mh-gauges"), Title = "도시 평가 지표",
                Text = "다섯 가지 도시 평가 지표의 현재 값과 올해의 기준치를 보여 줍니다. 현재 값이 기준치보다 조금 낮으면 주황색으로, 기준치보다 한참 낮으면 빨간색으로 표시됩니다. " +
                       "주민 신뢰 값은 분기마다 하는 주민 설문 때만 바뀝니다. 누르면 결산 보고서 화면으로 갑니다." },
            new TourStep { Targets = () => Q("city-window"), Title = "도시",
                Text = "지구에 마우스를 올리면 그 지구가 빛나고 상태가 표시됩니다. 지구를 누르면 긴장, 긴장의 원인, 시설, 건설 정보가 담긴 지구 카드가 열립니다. " +
                       "드래그하면 화면이 이동하고, 휠을 돌리면 확대하거나 축소하며, 더블클릭하면 처음 위치로 돌아옵니다. 긴장도가 높아질수록 지구는 점점 붉게 빛납니다." },
            new TourStep { Targets = () => Q("mh-feed"), Title = "소식",
                Text = "긴장이 가장 높은 지구와 최근 운영 기록이 카드로 올라옵니다. 카드를 누르면 관련된 화면으로 갑니다." },
            new TourStep { Targets = () => Q("mh-corner"), Title = "지도 보기 방식",
                Text = "지도, 긴장, 만족, 인구, 에너지 가운데 하나를 고르면, 지구마다 그 값에 따라 색을 칠해서 보여 줍니다." },
            new TourStep { Targets = () => Q("mh-mini"), Title = "미니맵",
                Text = "도시 전체의 모습을 작게 보여 줍니다. 누르면 화면이 처음 위치로 돌아옵니다." },
            new TourStep { Targets = () => Q("mh-dock"), Title = "명령",
                Text = "도시, 정책, 연구, 시민, 관찰, 시설, 보고서, 기록 화면으로 이동하는 단추입니다. 지금 열린 화면의 단추를 한 번 더 누르면 도시 화면으로 돌아옵니다. " +
                       (session.PolicyWindowOpen ? "지금은 월간 결산 직후라서 '정책' 화면에서 정책을 켜고 끌 수 있습니다." : "정책을 켜고 끄는 일은 다음 월간 결산 직후에 할 수 있습니다.") },
            new TourStep { Targets = () => Q("mh-todo"), Title = "지금 할 일",
                Text = "무엇을 해야 할지 모르겠으면 여기를 봅니다. 다음에 할 일 하나가 크게 표시되고, 누르면 그 일을 하는 화면으로 갑니다. 그 일에 필요한 단추는 금색으로 반짝입니다. " +
                       "첫 한 달 동안은 처음 해야 할 일을 차례로 보여 주고, 그 뒤로는 처리를 기다리는 일과 목표를 보여 줍니다. " +
                       "오른쪽 위 메뉴의 '도움말'에서 게임의 구조를 주제별로 읽을 수 있고, 브리핑과 이 화면 안내도 다시 볼 수 있습니다." },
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
            Toast(mainHud != null ? "화면 오른쪽의 '지금 할 일'을 따라 하십시오. 반짝이는 단추부터 누르면 됩니다."
                : "먼저 운영 가이드의 할 일을 마친 다음, ▶를 눌러 시간을 흐르게 하십시오.");
        }

        // Shades the screen except the step's targets, frames them and puts the card beside them.
        void PlaceTour()
        {
            if (tour == null || tour.style.display == DisplayStyle.None || tourSteps == null)
                return;
            PlaceSpot(BoxOf(tourSteps[tourAt].Targets()), tourShades, tourFrame, tourCard);
        }

        // the screen rectangle (root space) around the shown elements, null when none is shown
        Rect? BoxOf(IEnumerable<VisualElement> targets)
        {
            Rect? box = null;
            foreach (var e in targets)
            {
                if (e == null)
                    continue;
                var b = e.worldBound;
                if (b.width <= 0f || float.IsNaN(b.width) || e.resolvedStyle.display == DisplayStyle.None)
                    continue;
                var r = new Rect(root.WorldToLocal(b.position), b.size);
                box = box == null ? r : Rect.MinMaxRect(Mathf.Min(box.Value.xMin, r.xMin), Mathf.Min(box.Value.yMin, r.yMin),
                    Mathf.Max(box.Value.xMax, r.xMax), Mathf.Max(box.Value.yMax, r.yMax));
            }
            return box;
        }

        // Four shades around the box (they also stop clicks outside it), a frame on it and the card beside it.
        // With no box the shades cover the whole screen.
        void PlaceSpot(Rect? box, VisualElement[] shades, VisualElement frame, VisualElement card)
        {
            var screen = root.contentRect;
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
            Set(shades[0], 0f, 0f, screen.width, t.yMin);                           // above
            Set(shades[1], 0f, t.yMax, screen.width, screen.height - t.yMax);       // below
            Set(shades[2], 0f, t.yMin, t.xMin, t.height);                           // left
            Set(shades[3], t.xMax, t.yMin, screen.width - t.xMax, t.height);        // right
            Set(frame, t.x, t.y, t.width, t.height);
            frame.style.display = box == null ? DisplayStyle.None : DisplayStyle.Flex;

            // Card: right of the target, else left, else below, else above; kept on screen.
            float cw = card.layout.width > 0f ? card.layout.width : 380f;
            float ch = card.layout.height > 0f && !float.IsNaN(card.layout.height) ? card.layout.height : 200f;
            const float gap = 16f, margin = 16f;
            float x, y;
            if (box == null)
            {
                x = screen.width / 2f - cw / 2f;
                y = screen.height / 2f - ch / 2f;
            }
            else if (t.xMax + gap + cw <= screen.width - margin)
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
            card.style.left = Mathf.Clamp(x, margin, Mathf.Max(margin, screen.width - margin - cw));
            card.style.top = Mathf.Clamp(y, margin, Mathf.Max(margin, screen.height - margin - ch));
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
            yield return ("정책을 하나 이상 시행합니다", session.Active.Count > 0, () => GoTo(Page.Policy));
            yield return ("연구 과제를 시작합니다", session.CurrentResearch != null || session.Done.Count > 0, () => GoTo(Page.Research));
            yield return ("▶로 시간을 흐르게 합니다", session.Day > 0, null);
            yield return ("주민 사건에 대응합니다", session.Seen.Count > 0, null);
            yield return ("첫 월간 결산을 확인합니다", session.Day >= 31, () => GoTo(Page.Report));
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
                Text(goal, $"경고: 사회 안정 {OpsTuning.FallStability:0} 미만 {session.FallStreak}/{OpsTuning.FallMonths}개월. 이어지면 단계가 내려갑니다.", "guide-warn tone--bad");
            else if (stability < 35f)
                Text(goal, $"사회 안정 {stability:0}: 0이 되면 붕괴합니다. 안정부터 끌어올려야 합니다.", "guide-warn tone--warn");
        }
    }
}

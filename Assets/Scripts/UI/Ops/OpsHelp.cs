using System;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The help window (2026-12-17): how the game works, one topic at a time. The HUD's menu '도움말' opens it; the
    // briefing and the screen tour are replayed from its side buttons. Layout Resources/UI/Help.uxml, styles hp-* in
    // Pages.uss. Numbers come from OpsTuning, Tension and the session, so the text follows retuning. Tags on the model
    // show only a district's state word; what the states mean (and that tension spreads) is explained here.
    public sealed partial class OpsScreen
    {
        static readonly string[] HelpTopics =
        {
            "게임의 목표", "도시 평가 지표와 권한", "지구와 긴장", "정책", "연구", "시설", "사건과 위기", "세계연합 지시", "시간과 결산",
        };

        int helpTopic;

        void ShowHelp(int topic = -1)
        {
            if (overlayOpen || session == null)
                return;
            var tree = Resources.Load<VisualTreeAsset>("UI/Help");
            if (tree == null)
            {
                ShowIntro();
                return;
            }
            if (topic >= 0)
                helpTopic = topic;
            if (roomTrial && RoomHelp())   // the control room's binder (OpsRoomScreens.cs)
                return;
            overlay.Clear();
            overlay.style.display = DisplayStyle.Flex;
            overlayOpen = true;
            tree.CloneTree(overlay);
            var help = overlay.Q("help");
            help.Q<Button>("close").clicked += () => { sfx.Play(Cue.Click); CloseOverlay(); };
            help.Q<Button>("replay-brief").clicked += () => { CloseOverlay(); ShowIntro(); };
            help.Q<Button>("replay-tour").clicked += () => { CloseOverlay(); StartTour(); };
            var topics = help.Q("topics");
            var title = help.Q<Label>("topic-title");
            var body = help.Q<ScrollView>("body");
            void Render()
            {
                int i = 0;
                foreach (var b in topics.Children())
                    b.EnableInClassList("hp-topic--on", i++ == helpTopic);
                title.text = HelpTopics[helpTopic];
                body.Clear();
                HelpBody(body.contentContainer, helpTopic);
                body.scrollOffset = Vector2.zero;
            }
            for (int i = 0; i < HelpTopics.Length; i++)
            {
                int at = i;
                var b = new Button(() => { sfx.Play(Cue.Tab); helpTopic = at; Render(); }) { text = HelpTopics[i] };
                b.AddToClassList("hp-topic");
                topics.Add(b);
            }
            Render();
        }

        void HelpPara(VisualElement body, string text) => Text(body, text, "hp-para");
        void HelpHead(VisualElement body, string text) => Text(body, text, "hp-h");

        void HelpBody(VisualElement body, int topic)
        {
            switch (topic)
            {
                case 0:
                    HelpPara(body, $"리바이어던은 세계연합이 세운 시험 도시 섹터 알파를 {OpsSession.Start:yyyy}년부터 {OpsTuning.Years}년 동안 운영합니다. " +
                                   "세계연합은 해마다 연말에 운영 헌장에 정한 다섯 가지 도시 평가 지표를 확인하고, 그 결과에 따라 리바이어던의 권한을 늘리거나 줄입니다.");
                    HelpPara(body, "리바이어던은 정책을 시행하고, 연구를 하고, 시설을 짓고, 주민 사건에 대응해서 다섯 지표를 그해의 기준치 이상으로 유지해야 합니다. " +
                                   "동시에 지구마다 쌓이는 주민들의 불만이 집단 행동과 폭동으로 커지지 않도록 막아야 합니다.");
                    HelpPara(body, $"{OpsSession.End.AddDays(-1):yyyy}년 말에는 세계연합이 권한 갱신 심사를 엽니다. 그때까지 도시가 바뀐 모습과 심사에서 리바이어던이 한 진술이 게임의 결말을 정합니다.");
                    HelpHead(body, "운영이 끝나는 경우");
                    HelpPara(body, "· 기준치 이상인 지표가 2개 이하인 해가 두 해 연속으로 나오거나, 권한 1단계에서 한 단계 더 내려가게 되면 세계연합이 권한을 회수합니다.\n" +
                                   $"· 사회 안정이 {OpsTuning.EmergencyStability:0} 미만인 상태가 {OpsTuning.EmergencyMonths}개월 동안 이어지면 긴급 감사가 열리고, 권한이 한 단계 내려갑니다.\n" +
                                   $"· 통제 불능인 지구가 동시에 {OpsTuning.RiotZones}곳 이상이 되거나, 주민들이 도시를 떠나거나, 의료와 배급 체계가 무너지면 도시가 무너지고 운영이 끝납니다.");
                    break;

                case 1:
                    HelpPara(body, "운영 헌장에는 세계연합이 리바이어던의 운영을 평가하는 다섯 가지 도시 평가 지표가 정해져 있습니다. 세계연합은 해마다 지표별 기준치를 정해 두고, 그 기준표를 처음부터 공개합니다.");
                    var table = Add(body, "hp-table");
                    foreach (var c in CharterInfo.All)
                    {
                        float v = session.CharterValue(c), need = session.ThisYearThreshold(c);
                        var row = Add(table, "hp-row");
                        Text(row, CharterInfo.Name(c), "hp-cell");
                        Text(row, $"현재 {v:0} · 올해 기준치 {need:0}", "hp-cell").style.color = v >= need ? Good : Caution;
                    }
                    HelpHead(body, "연말 판정");
                    HelpPara(body, "· 다섯 지표가 모두 기준치 이상이면 권한이 한 단계 오르고, 행정력 상한이 30 늘어납니다.\n" +
                                   "· 기준치 이상인 지표가 4개이면 권한이 한 단계 오르고, 3개이면 권한 단계가 그대로입니다.\n" +
                                   "· 기준치 이상인 지표가 2개뿐이면 세계연합이 경고하고, 1개 이하이면 권한이 한 단계 내려갑니다.");
                    HelpPara(body, "권한 단계가 오르면 리바이어던이 맡는 정책 분야가 늘어나고, 동시에 시행할 수 있는 정책의 수와 지구마다 시설을 지을 수 있는 부지가 늘어납니다.");
                    HelpPara(body, "세계연합은 분기마다 주민 설문을 해서 주민 신뢰를 매깁니다. 그래서 주민 신뢰는 설문과 설문 사이에는 바뀌지 않습니다.");
                    HelpHead(body, "자율성(실질)");
                    HelpPara(body, "자율성(실질)은 주민이 리바이어던의 간섭 없이 스스로 내리는 선택이 실제로 얼마나 남아 있는지를 나타냅니다. " +
                                   "세계연합의 판정에는 들어가지 않고 리바이어던만 보는 값이며, 게임의 결말에 영향을 줍니다. 유도 정책과 많은 연구가 이 값을 낮춥니다.");
                    break;

                case 2:
                    HelpPara(body, "지구마다 주민들의 불만이 쌓인 정도를 긴장도(0~100)로 나타냅니다. 긴장도는 집단의 불만, 주민이 반대하는 정책, 인구 과밀, 공사 소음 같은 원인으로 오르고, " +
                                   "시설과 도시 전반의 안정 덕분에 내려갑니다. 지구를 누르면 그 지구의 긴장도 변화 요인을 볼 수 있습니다.");
                    HelpHead(body, "긴장 상태");
                    HelpPara(body, "도시 화면의 지구 이름표는 그 지구의 지금 상태를 색과 함께 보여 줍니다.");
                    var stages = Add(body, "hp-table");
                    string[] ranges = { "0~19", "20~39", "40~59", "60~79", "80 이상" };
                    float[] mids = { 10f, 30f, 50f, 70f, 90f };
                    string[] meaning =
                    {
                        "주민들이 별다른 불만 없이 지냅니다.",
                        "카메라에서 혼자 불만을 말하는 주민을 볼 수 있습니다(이상 징후: 개인 불만).",
                        $"불만이 주민들 사이에 퍼지고(이상 징후: 불만 확산), 지구가 붉게 빛나기 시작합니다. 긴장도가 {Tension.SpreadFrom:0} 이상이면 이웃 지구의 긴장도도 오릅니다.",
                        "주민들이 모여 집회를 준비합니다(이상 징후: 집회 조짐). 이웃 지구의 긴장도를 계속 올립니다.",
                        $"집단 행동을 일으킬 계기가 생깁니다. {Tension.SparkDays}일 안에 대응하지 않으면 시위, 파업, 폭동 같은 사건이 일어납니다.",
                    };
                    for (int i = 0; i < 5; i++)
                    {
                        var row = Add(stages, "hp-row");
                        var col = Sector.ModelCity.ModelHud.StageColor(mids[i]);
                        var chip = Text(row, Tension.StageNames[i], "hp-chip");
                        chip.style.color = col;
                        SetBorder(chip, col);
                        chip.style.backgroundColor = new Color(col.r, col.g, col.b, 0.14f);
                        Text(row, ranges[i], "hp-range num");
                        Text(row, meaning[i], "hp-cell");
                    }
                    HelpHead(body, "긴장의 확산");
                    HelpPara(body, $"긴장도가 {Tension.SpreadFrom:0} 이상인 지구는 매주 이웃 지구의 긴장도를 올립니다. 긴장도가 높을수록 더 많이 올리므로, 한 지구를 그냥 두면 주변 지구까지 차례로 위험해집니다. " +
                                   "'소음 차단벽'을 지은 지구는 이웃 지구로 퍼지는 양이 절반으로 줄어듭니다.");
                    HelpHead(body, "통제 불능");
                    HelpPara(body, $"긴장도가 {Tension.LostAt:0}에 이르면 그 지구에서 폭동이 일어나고, {Tension.LostDays / 7}주 동안 통제 불능 상태가 됩니다. " +
                                   "그동안 리바이어던은 그 지구를 운영할 수 없고, 그 지구의 시설은 효과를 내지 못합니다. 사회 안정과 생활 복지가 매주 낮아지고, 그 지구의 주민 일부가 도시를 떠나며, 이웃 지구의 긴장도는 더 빨리 오릅니다. " +
                                   $"기간이 끝나면 긴장도 {Tension.LostReturn:0}에서 다시 운영합니다.");
                    HelpHead(body, "이상 징후와 대응");
                    HelpPara(body, $"긴장도가 20 이상인 지구에서는 카메라로 이상 징후를 찾을 수 있습니다. '관찰' 화면에서 이상 징후에 대응하면 그 지구의 긴장도가 내려가고 정보와 행정력 {OpsTuning.AdminPerResolved:0}을 얻습니다. " +
                                   "'집단 행동 임박' 징후에 대응하면 집단 행동을 미리 막을 수 있습니다. 대응하지 않아도 되지만, 그냥 두면 긴장도는 계속 오릅니다.");
                    break;

                case 3:
                    HelpPara(body, "정책은 분야마다 [통제] 정책과 [유도] 정책이 있습니다. 리바이어던에게 맡겨진 분야의 정책만 시행할 수 있고, 맡겨진 분야는 권한 단계가 오를수록 늘어납니다.");
                    HelpPara(body, $"동시에 시행할 수 있는 정책의 수는 정책 슬롯의 수(지금 {session.Slots}개)와 같습니다. 정책을 시행하거나 중단하는 일은 월간 결산 직후, 시간을 다시 흐르게 하기 전까지만 할 수 있습니다. " +
                                   "정책의 강도(1~3)는 일주일에 한 번 바꿀 수 있고, 강도가 높을수록 효과와 유지비가 커집니다. 정책마다 매주 행정력이 유지비로 나갑니다.");
                    HelpHead(body, "통제와 유도");
                    HelpPara(body, "통제 정책은 처음부터 시행할 수 있고 효과가 바로 나타납니다. 하지만 주민들이 통제를 알아채서 주민 신뢰가 떨어지고, 주민들이 통제에 익숙해지면서 시간이 지날수록 효과가 약해집니다.");
                    HelpPara(body, "유도 정책은 대부분 연구를 마쳐야 선택할 수 있습니다. 주민들은 유도를 알아채지 못하므로 주민 신뢰는 떨어지지 않지만, 자율성(실질)이 조용히 낮아집니다.");
                    HelpHead(body, "정책끼리의 관계");
                    HelpPara(body, "어떤 정책들은 함께 시행하면 서로의 효과를 높이고, 어떤 정책들은 서로를 방해합니다. " +
                                   "또 주민 집단마다 지지하는 정책과 반대하는 정책이 있어서, 반대하는 정책을 시행하면 그 집단이 많이 사는 지구의 긴장도가 오릅니다.");
                    break;

                case 4:
                    HelpPara(body, "연구는 교육, 심리, 기술, 생명 과학의 네 분야로 나뉩니다. 연구를 시작할 때 정보와 행정력이 들고, 연구는 한 번에 하나씩만 진행할 수 있습니다.");
                    HelpPara(body, "연구를 마치면 사람이 맡던 업무 하나를 리바이어던이 맡습니다(연구 화면의 '맡게 될 업무'). 일부 연구는 새 유도 정책을 선택할 수 있게 해 주고, 일부 연구는 매주 들어오는 행정력이나 정보를 늘립니다.");
                    HelpHead(body, "택일 연구");
                    HelpPara(body, "3단계와 5단계의 연구는 두 개씩 짝을 이루며, 그중 하나만 고를 수 있습니다(택일). 한쪽 연구를 시작하면 다른 쪽은 이번 운영이 끝날 때까지 연구할 수 없습니다. " +
                                   "짝을 이루는 두 연구는 사람들을 만족시키는 행복 쪽과, 사람들을 도시의 계획에 맞춰 두는 질서 쪽으로 나뉩니다.");
                    HelpHead(body, "기간 단축 조건");
                    HelpPara(body, $"연구마다 기간 단축 조건이 있습니다. 조건을 달성하면 그 연구의 남은 기간이 {OpsTuning.ResearchBoost * 100f:0}% 줄어듭니다. 연구를 시작하기 전에 조건을 채워 두면 처음부터 기간이 짧아집니다.");
                    break;

                case 5:
                    HelpPara(body, "시설은 리바이어던이 행정력을 들여 지구에 짓습니다. 시설마다 건설비가 한 번 들고, 매주 유지비가 나갑니다. 시설을 지으면 그 지구의 긴장도도 내려갑니다.");
                    HelpPara(body, $"지구마다 시설을 지을 수 있는 부지가 정해져 있습니다(지금 지구마다 {session.ZoneSlots}곳). 권한 단계가 오르면 부지가 늘어납니다.");
                    HelpHead(body, "어울리는 지구");
                    HelpPara(body, "지구마다 잘 어울리는 시설이 있습니다. 어울리는 지구에 지은 시설은 효과가 1.5배가 됩니다. 시설 화면에서 지구를 고르면 그 지구에 어울리는 시설을 볼 수 있습니다.");
                    HelpHead(body, "모듈");
                    HelpPara(body, "공원, 상담소, 학습 센터, 돌봄 센터, 야간 진료소에는 지구에 따라 모듈을 하나 붙일 수 있습니다. 모듈은 특정 주민 집단의 만족도를 매주 올립니다.");
                    HelpHead(body, "설계도");
                    HelpPara(body, "일부 시설은 처음에는 지을 수 없습니다. 세계연합의 지시를 달성하면 새 시설의 설계도 세 장 가운데 하나를 고를 수 있고, 고른 시설은 이번 운영이 끝날 때까지 지을 수 있습니다.");
                    break;

                case 6:
                    HelpPara(body, "사건이 일어나면 시간이 멈추고, 리바이어던이 대응 방법을 고릅니다. 대응에는 [통제], [유도], [수용] 세 종류가 있습니다.");
                    HelpPara(body, $"대응마다 {OpsTuning.ImpactWeeks}주 뒤 도시 평가 지표가 바뀔 범위를 미리 보여 줍니다. [통제] 대응은 결과의 범위가 좁고, [유도]와 [수용] 대응은 범위가 넓습니다. " +
                                   "대응 위의 '… 기준 최선' 표시는 그 대응이 어떤 기준에서 가장 나은지를 알려 줍니다. 대응을 고르면 예측과 실제 결과를 비교해서 보여 줍니다.");
                    HelpHead(body, "이어지는 사건");
                    HelpPara(body, "어떤 대응은 나중에 다른 사건으로 이어집니다. 이렇게 이어진 사건은 운영 기록과 결산 보고서의 '이번 달, 앞선 결정이 불러온 사건'에 남습니다.");
                    HelpHead(body, "예보된 위기");
                    HelpPara(body, "해마다 한 번 큰 위기가 옵니다(감염병, 폭염과 전력 부족, 보급 축소, 주민 총회, 권한 갱신 심사). 위기가 오기 며칠 전부터 뉴스와 보고, 주민들의 말로 조짐이 나타납니다. " +
                                   "위기마다 대비에 도움이 되는 것(시설, 비축한 정보나 행정력, 도시 평가 지표, 지구의 긴장도)이 따로 있고, 이것을 갖춘 정도를 준비도라고 합니다. 다가오는 위기에 무엇이 도움이 되는지는 위기 예보에서 확인할 수 있습니다. 준비도가 100%이면 위기의 피해가 30%로 줄고, 0%이면 130%로 늘어납니다. " +
                                   "위기가 오면 모든 지구의 긴장도도 함께 오릅니다.");
                    break;

                case 7:
                    HelpPara(body, "세계연합은 분기마다 지시 세 가지를 내리고, 리바이어던은 그 가운데 하나를 고릅니다. 지시를 받지 않아도 됩니다.");
                    HelpPara(body, "지시를 달성하면 지시마다 정해진 보상을 받고, 새 시설의 설계도를 고를 기회를 얻습니다. 기한까지 달성하지 못하면 세계연합이 예산을 깎아서 행정력이 줄어듭니다.");
                    HelpPara(body, "지시는 두 종류입니다. 조건을 만족하는 즉시 달성하는 지시가 있고, 기한이 되는 날에 조건을 만족하고 있어야 달성하는 지시가 있습니다. 지시 카드에서 어느 쪽인지 확인할 수 있습니다.");
                    break;

                default:
                    HelpPara(body, "▶ 단추를 누르면 시간이 흐르고, 1×·2×·4× 단추로 속도를 바꿀 수 있습니다. 게임 속 하루는 실제 시간 8초입니다. 사건이 일어나거나 창이 열리면 시간이 저절로 멈춥니다.");
                    HelpHead(body, "월간 결산");
                    HelpPara(body, "매달 1일에 지난달의 결산 보고서가 나옵니다. 보고서에는 도시 평가 지표가 얼마나, 왜 바뀌었는지와 각 지표가 올해 기준치를 넘고 있는지가 나옵니다. " +
                                   "결산 직후에는 정책을 시행하거나 중단할 수 있고, '다음 달로'를 누르면 시간이 다시 흐릅니다.");
                    HelpHead(body, "행정력과 정보");
                    HelpPara(body, "행정력은 기관과 주민이 리바이어던의 지시를 따라 주는 정도를 나타냅니다. 매주 기본 수입이 들어오고, 도시 평가 지표가 올해의 최고값을 넘어섰을 때와 이상 징후에 대응했을 때 더 얻습니다. " +
                                   "행정력은 정책과 시설의 유지비, 연구 시작, 시설 건설, 사건과 이상 징후 대응에 씁니다. 행정력이 바닥나면 강도가 가장 높은 정책부터 자동으로 약해집니다.");
                    HelpPara(body, "정보는 리바이어던이 도시에 대해 알고 있는 양을 나타내며, 연구와 주민 분석에 씁니다.");
                    break;
            }
        }

        static void SetBorder(VisualElement e, Color c)
        {
            e.style.borderTopColor = c; e.style.borderBottomColor = c; e.style.borderLeftColor = c; e.style.borderRightColor = c;
        }
    }
}

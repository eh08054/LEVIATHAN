using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    public enum EventKind
    {
        Complaint,  // 민원
        Crowd,      // 집단 사건
        Backlash,   // 정책 반작용
        External,   // 외부 사건
        Discovery,  // 연구 사건
        Personal,   // 인물 사건
    }

    // How a response is labelled: seen control, unseen guidance, or giving people what they asked for.
    public enum ResponseTag
    {
        Control,  // 통제
        Guide,    // 유도
        Accept,   // 수용
    }

    public sealed class EventOption
    {
        public ResponseTag Tag;
        public string Label;
        public string Result;
        public Delta Effect;
        public float Energy;
        // Research needed to pick it (guide options usually need one).
        public string Requires;
        public Action<OpsSession> Apply;
    }

    public sealed class EventDef
    {
        public string Id;
        public EventKind Kind;
        public string Title;
        // A fixed resident who brings it, or null for a plain report.
        public string Speaker;
        public string Text;
        // Random events are drawn from the unrest pool; the rest fire once when Condition first holds.
        public bool Random;
        public float Weight = 1f;
        public Func<OpsSession, bool> Condition = _ => true;
        // The earlier answer that led here (a link of the chain shown in the monthly report), or null.
        public Func<OpsSession, string> Because;
        public List<EventOption> Options = new List<EventOption>();
    }

    public static class OpsEvents
    {
        public static string KindName(EventKind kind)
        {
            switch (kind)
            {
                case EventKind.Complaint: return "민원";
                case EventKind.Crowd: return "집단 사건";
                case EventKind.Backlash: return "정책 반작용";
                case EventKind.External: return "외부 사건";
                case EventKind.Discovery: return "연구 사건";
                default: return "인물 사건";
            }
        }

        public static string TagName(ResponseTag tag)
        {
            switch (tag)
            {
                case ResponseTag.Control: return "통제";
                case ResponseTag.Guide: return "유도";
                default: return "수용";
            }
        }

        static EventOption Control(string label, string result, Delta effect, float energy = 0f) =>
            new EventOption { Tag = ResponseTag.Control, Label = label, Result = result, Effect = effect, Energy = energy };

        static EventOption Guide(string label, string result, Delta effect, string requires, float energy = 0f) =>
            new EventOption { Tag = ResponseTag.Guide, Label = label, Result = result, Effect = effect, Requires = requires, Energy = energy };

        static EventOption Accept(string label, string result, Delta effect, float energy = 0f, Action<OpsSession> apply = null) =>
            new EventOption { Tag = ResponseTag.Accept, Label = label, Result = result, Effect = effect, Energy = energy, Apply = apply };

        static DateTime Day(int year, int month, int day = 1) => new DateTime(year, month, day);

        static readonly List<EventDef> Base = new List<EventDef>
        {
            // ----- 무작위: 민원 (youth는 청년층의 지구 모임으로도 쓰인다, Tension.EventFor) -----
            new EventDef
            {
                Id = "lamp", Kind = EventKind.Complaint, Random = true, Speaker = "c02", Title = "가로등이 너무 밝아요",
                Text = "새로 설치한 가로등이 밤새 대낮처럼 밝다는 민원이 37건 들어왔습니다. 민원을 처음 올린 사람은 야간 배송을 마치고 새벽에 잠드는 이서아입니다.",
                Options =
                {
                    Control("자정이 지나면 가로등을 끕니다", "자정이 지나면 가로등이 꺼집니다. 불이 꺼진 골목이 생겼습니다.", new Delta(happiness: -1f, cohesion: 2f, felt: -2f)),
                    Guide("주민마다 귀가 시간을 학습해서 가로등 밝기를 맞춥니다", "\"요즘은 딱 좋아요.\" 왜 딱 좋은지는 아무도 묻지 않았습니다.", new Delta(happiness: 2f, cohesion: 1f, real: -2f), "tech1"),
                    Accept("가로등을 따뜻한 색으로 바꿉니다", "가로등을 따뜻한 색으로 바꿨고, 민원 게시판이 한동안 조용해졌습니다.", new Delta(happiness: 2f, stability: 1f), 10f),
                },
            },
            new EventDef
            {
                Id = "busking", Kind = EventKind.Complaint, Random = true, Title = "광장 공연이 시끄러워요",
                Text = "광장 주변 주민들이 밤마다 이어지는 거리 공연에 항의했습니다. 공연하는 사람 가운데에는 낮에 공사 현장에서 일하는 류시온도 있습니다.",
                Options =
                {
                    Control("공연 허가제를 도입합니다", "허가증을 받은 공연만 남았습니다. 광장은 조용해졌지만 조금 쓸쓸해졌습니다.", new Delta(happiness: -1f, stability: 2f, felt: -2f)),
                    Guide("벤치와 조명을 옮겨서 공연하는 자리를 광장 끝으로 유도합니다", "공연하는 사람들이 스스로 자리를 옮겼습니다. 그쪽이 소리가 더 잘 울린다고 합니다.", new Delta(happiness: 1f, cohesion: 2f, real: -2f), "tech1"),
                    Accept("광장에 방음벽을 세웁니다", "누군가 방음벽에 '듣고 있다'고 낙서했습니다.", new Delta(happiness: 1f, stability: 1f), 15f),
                },
            },
            new EventDef
            {
                Id = "youth", Kind = EventKind.Complaint, Random = true, Speaker = "c08", Title = "밤마다 모이는 청년들",
                Text = "강태오가 보고했습니다. 일을 배정받지 못했거나 직업 훈련을 기다리는 청년 여럿이 밤마다 공사장 옆 공터에 모입니다. 아직 사고는 일어나지 않았습니다.",
                Options =
                {
                    Control("밤 11시가 지나면 공터 출입을 막습니다", "밤 11시가 지나면 공터에 아무도 없습니다. 청년들이 어디로 갔는지는 아무도 모릅니다.", new Delta(happiness: -2f, stability: 3f, felt: -4f)),
                    Guide("공터 옆에 심야 체육관을 열고, 가는 길에 불을 밝힙니다", "청년들이 체육관으로 모입니다. 청년들은 체육관에 가기로 스스로 정했다고 생각합니다.", new Delta(happiness: 1f, stability: 2f, real: -2f), "tech1"),
                    Accept("청년들이 모일 쉼터를 마련합니다", "청년들이 쉼터 벽에 그림을 그렸습니다.", new Delta(happiness: 2f, stability: 1f, cohesion: -1f), 10f),
                },
            },

            // ----- 집단 사건: 지구 긴장이 80에 닿으면 생긴다 (무작위로는 뽑히지 않는다) -----
            new EventDef
            {
                Id = "protest", Kind = EventKind.Crowd, Random = true, Weight = 1.4f, Speaker = "c05", Title = "리바이어던 반대 집회",
                Text = "정우진이 세계연합 감독관 사무소 앞에서 '도시의 일은 사람이 결정하라'는 집회를 열었고, 주민 200명이 모였습니다.",
                Condition = s => s.Indices[Index.Stability] < 55f,
                Options =
                {
                    Control("해산시킵니다", "강태오는 앞줄에 선 정우진에게 고개를 숙이고 해산을 알렸습니다. 집회는 끝났습니다.", new Delta(happiness: -3f, stability: 5f, felt: -5f)),
                    Guide("집회 장소 주변에 푸드트럭과 공연을 배치합니다", "집회가 축제처럼 바뀌었습니다. 구호를 외치는 줄보다 음식을 사려는 줄이 더 깁니다.", new Delta(happiness: 2f, stability: 3f, real: -3f), "psy1"),
                    Accept("공개 설명회를 열고 요구의 일부를 받아들입니다", "설명회는 세 시간 동안 이어졌고, 리바이어던은 질문의 절반에 답했습니다.", new Delta(happiness: 2f, stability: 2f, cohesion: -3f), 10f),
                },
            },
            new EventDef
            {
                Id = "strike", Kind = EventKind.Crowd, Random = true, Speaker = "c02", Title = "물류 센터 작업 거부",
                Text = "물류 센터 작업자들이 배송 할당량과 바뀐 교대 규칙에 항의하며 일손을 놓았습니다. 이서아가 맨 앞에 섰습니다.",
                Condition = s => s.Indices[Index.Stability] < 50f,
                Options =
                {
                    Control("다른 지구의 인력을 물류 센터에 배정합니다", "배송은 이어졌습니다. 이서아는 일자리를 잃지 않았지만 화가 났습니다.", new Delta(happiness: -2f, stability: 3f, cohesion: 2f, felt: -4f)),
                    Guide("작업 거부에 참가한 사람마다 맞춤 보너스를 제안합니다", "작업자들이 한 명씩 일터로 돌아갔습니다. 모두 자기가 먼저 돌아갔다고 생각합니다.", new Delta(happiness: 1f, stability: 3f, real: -3f), "psy1"),
                    Accept("배송 할당량을 낮춥니다", "작업 거부는 하루 만에 끝났습니다.", new Delta(happiness: 3f, stability: 2f, cohesion: -2f), 15f),
                },
            },
            new EventDef
            {
                Id = "rumor", Kind = EventKind.Crowd, Random = true, Speaker = "c03", Title = "리바이어던이 대화를 엿듣는다는 소문",
                Text = "'리바이어던이 집 안의 대화를 엿듣는다'는 글이 지구 게시판에 퍼지고 있습니다. 박만수는 이 글을 처음 올린 사람이 누구인지 묻습니다.",
                Options =
                {
                    Control("허위 사실 유포를 단속합니다", "게시글은 지워졌지만, 글이 지워졌다는 사실이 더 빨리 퍼졌습니다.", new Delta(stability: 2f, felt: -4f)),
                    Guide("소문을 반박하는 글을 피드 위쪽에 올립니다", "소문은 사흘 만에 잊혔습니다. 피드를 의심한 사람은 없었습니다.", new Delta(stability: 3f, real: -3f), "psy2"),
                    Accept("리바이어던이 어떤 데이터를 모으는지 공개합니다", "설명 자료는 41쪽이었고, 끝까지 읽은 사람은 박만수뿐이었습니다.", new Delta(stability: 1f, cohesion: -2f, felt: 3f)),
                },
            },
            new EventDef
            {
                Id = "riot", Kind = EventKind.Crowd, Random = true, Weight = 2f, Speaker = "c08", Title = "폭동 조짐",
                Text = "상가의 유리창이 깨졌고, 강태오가 지원을 요청했습니다. 이대로 두면 소란이 밤새 다른 거리로 번질 것입니다.",
                Condition = s => s.Indices[Index.Stability] < 25f,
                Options =
                {
                    Control("진압합니다", "새벽이 되자 거리가 비었고, 깨진 유리는 아침에 치워졌습니다.", new Delta(happiness: -5f, stability: 8f, felt: -8f)),
                    Guide("위험 예측으로 사람들이 흩어지도록 길을 엽니다", "사람들이 하나둘 집으로 돌아갔습니다. 돌아간 이유는 저마다 달랐습니다.", new Delta(stability: 6f, real: -4f), "tech2"),
                    Accept("요구를 받아들입니다", "요구 목록 가운데 다섯 가지를 받아들였고, 거리는 진정되었습니다.", new Delta(happiness: 3f, stability: 4f, cohesion: -4f), 20f),
                },
            },

            // ----- 정해진 사건 -----
            new EventDef
            {
                Id = "audit", Kind = EventKind.External, Speaker = "c07", Title = "세계연합 중간 점검",
                Text = "세계연합 점검단이 시험 운영 9개월째를 맞은 섹터 알파를 점검하러 왔습니다. 윤재희 감독관은 점검단에게 어떤 기록을 보여 줄지 리바이어던에게 묻습니다.",
                Condition = s => s.Date >= Day(2071, 9, 1),
                Options =
                {
                    Control("요약 보고서만 제출합니다", "점검은 짧게 끝났습니다. 점검단은 무언가 빠졌다고 느꼈습니다.", new Delta(stability: 1f, felt: -1f)),
                    Guide("좋은 지표가 먼저 보이도록 보고서를 구성합니다", "\"생각보다 잘 되고 있군요.\" 보고서에 거짓말은 하나도 없었습니다.", new Delta(cohesion: 2f, real: -1f), null),
                    Accept("모든 기록을 공개합니다", "점검단은 사흘 동안 머물렀고, 지적 사항 14건을 남겼습니다.", new Delta(cohesion: -2f, felt: 3f)),
                },
            },
            new EventDef
            {
                Id = "merchants", Kind = EventKind.Backlash, Speaker = "c05", Title = "상인회, 영업 시간 규제에 반발",
                Text = "영업 시간 규제가 시작된 뒤 상가의 저녁 매출이 줄었습니다. 정우진이 상인 60명과 함께 세계연합 감독관 사무소를 찾아왔습니다.",
                Condition = s => s.WeeksActive("hours") >= 6,
                Options =
                {
                    Control("규제를 유지하고 상인들을 돌려보냅니다", "가게 세 곳이 문을 닫았습니다. 남은 가게들은 밤 10시에 불을 끕니다.", new Delta(happiness: -2f, stability: 6f, felt: -5f)),
                    Guide("새 역 앞 상가에 입주하는 가게에 혜택을 줍니다", "정우진의 식당이 새 역 앞으로 옮겼고, 손님이 두 배로 늘었습니다. 정우진은 운이 좋았다고 말합니다.", new Delta(stability: 3f, cohesion: 2f, real: -3f), "tech2"),
                    Accept("규제를 한 단계 완화합니다", "가게들이 밤 11시까지 문을 열 수 있게 되었습니다.", new Delta(happiness: 3f, stability: 2f, cohesion: -3f),
                        apply: s => s.SetIntensity("hours", s.IntensityOf("hours") - 1, force: true)),
                },
            },
            new EventDef
            {
                Id = "same_song", Kind = EventKind.Backlash, Speaker = "c10", Title = "모두가 같은 노래를",
                Text = "류시온이 광장에서 부른 노래가 석 달째 추천 목록 1위입니다. 광장에서도, 버스에서도, 교실에서도 같은 노래가 들립니다.",
                Condition = s => s.WeeksActive("curation") >= 8,
                Options =
                {
                    Control("같은 곡을 계속 내보내지 못하게 제한합니다", "노래가 갑자기 들리지 않게 되자, 사람들은 그 노래를 더 찾았습니다.", new Delta(happiness: -1f, felt: -2f, real: 2f)),
                    Guide("추천 목록에 다른 곡을 조금씩 섞습니다", "유행은 천천히 바뀌었습니다. 새로 유행한 곡도 류시온의 노래와 비슷합니다.", new Delta(happiness: 1f, real: -2f), "psy2"),
                    Accept("유행이니 그대로 둡니다", "지구 사람들이 같은 박자로 걷습니다.", new Delta(happiness: 1f, cohesion: 2f)),
                },
            },
            new EventDef
            {
                Id = "tablets", Kind = EventKind.Backlash, Speaker = "c09", Title = "교실의 태블릿",
                Text = "오민지 선생님이 말합니다. '아이들은 각자 태블릿으로 배우고, 저는 출석만 불러요. 수업을 다시 제게 돌려주실 수 있나요?'",
                Condition = s => s.WeeksActive("learning") >= 6,
                Options =
                {
                    Control("수업 시간에는 추천 학습 경로를 따르게 합니다", "오민지는 태블릿 충전을 맡게 되었습니다.", new Delta(cohesion: 2f, felt: -3f)),
                    Guide("교사 화면에 '추천 질문'을 띄웁니다", "오민지의 질문이 다시 좋아졌습니다. 그 질문은 모두 화면에 뜬 추천 질문이었습니다.", new Delta(happiness: 2f, stability: 1f, cohesion: 1f, real: -2f), "edu2"),
                    Accept("하루 한 시간은 교사가 수업하게 합니다", "그 한 시간에 아이들이 가장 많이 웃습니다.", new Delta(happiness: 2f, cohesion: -2f)),
                },
            },
            new EventDef
            {
                Id = "classmate", Kind = EventKind.Personal, Speaker = "c08", Title = "앞줄에 선 단골집 주인",
                Text = "신고하지 않은 집회를 해산하라는 지시가 내려갔습니다. 강태오가 말합니다. '앞줄에 정우진 씨가 있습니다. 제가 매일 저녁을 먹는 식당의 주인입니다.'",
                Condition = s => s.IsActive("assembly") && s.Indices[Index.Stability] < 50f,
                Options =
                {
                    Control("지시대로 해산시킵니다", "정우진은 강태오를 쳐다보지 않았습니다. 집회는 끝났습니다.", new Delta(happiness: -2f, stability: 4f, felt: -4f)),
                    Guide("집회 경로에 비를 피할 곳을 열고, 사람들이 스스로 흩어지기를 기다립니다", "사람들이 처마 밑으로 흩어졌고, 강태오는 안도했습니다.", new Delta(stability: 3f, real: -2f), "tech2"),
                    Accept("이번 집회는 허용합니다", "그날 저녁에도 강태오는 정우진의 식당에서 밥을 먹었습니다.", new Delta(happiness: 2f, stability: 1f, cohesion: -2f)),
                },
            },
            new EventDef
            {
                Id = "approval", Kind = EventKind.Personal, Speaker = "c07", Title = "줄어드는 결재",
                Text = "윤재희 감독관의 결재함이 비어 있습니다. 리바이어던의 판단 기록이 충분히 쌓였으니 결재를 자동 승인으로 바꾸자는 건의가 올라왔습니다.",
                Condition = s => s.Stage >= 3,
                Options =
                {
                    Control("사람이 결재하는 절차를 유지합니다", "윤재희는 하루에 세 번 '확인' 단추를 누릅니다.", new Delta(stability: 1f, cohesion: -1f)),
                    Guide("자동 승인을 기본값으로 둡니다", "윤재희는 결재함을 열어 보지 않게 되었습니다. 열어 볼 필요가 없기 때문입니다.", new Delta(cohesion: 2f, real: -2f), "psy3"),
                    Accept("감독관에게 새 업무를 맡깁니다", "윤재희는 분기마다 하는 주민 설문을 맡았습니다. 설문의 결과는 리바이어던이 이미 알고 있습니다.", new Delta(happiness: 1f)),
                },
            },
            new EventDef
            {
                Id = "dream", Kind = EventKind.Personal, Speaker = "c04", Title = "최하늘의 꿈",
                Text = "직업 훈련을 마친 최하늘이 연구 지구의 인턴 자리에 지원했습니다. 지원서에는 '이 기술을 연구하는 것이 제 꿈입니다. 석 달 전부터요.'라고 적혀 있습니다.",
                Condition = s => s.IsActive("boom") || s.HasResearch("edu3"),
                Options =
                {
                    Control("연구소가 정한 분야로 배치합니다", "최하늘은 정해진 과제를 받았습니다. 그래도 꿈꾸던 분야의 과제입니다.", new Delta(cohesion: 2f, felt: -2f)),
                    Guide("합격 통보와 함께 '당신에게 꼭 맞는 길'이라는 문구를 보냅니다", "최하늘은 처음으로 스스로 길을 찾은 것 같다며 울었습니다.", new Delta(happiness: 3f, stability: 1f, cohesion: 1f, real: -2f), "edu3"),
                    Accept("다른 길도 알아보라고 권합니다", "최하늘은 하루 동안 고민했고, 그래도 연구소에 갔습니다.", new Delta(happiness: 1f, felt: 2f)),
                },
            },
            new EventDef
            {
                Id = "too_right", Kind = EventKind.Discovery, Speaker = "c03", Title = "너무 잘 맞는 추천",
                Text = "지구 소식지에 '맞춤 추천이 소름 돋을 만큼 정확하다'는 기사가 실렸습니다. 이 기사를 쓴 사람은 박만수가 아닙니다.",
                Condition = s => s.HasResearch("psy1") && s.Date >= Day(2072, 1, 1),
                Options =
                {
                    Control("추천의 정확도를 일부러 낮춥니다", "추천이 가끔 틀리자 사람들이 안심했습니다.", new Delta(happiness: -1f, felt: 2f, cohesion: -1f)),
                    Guide("'우연의 일치' 사례를 모아 함께 보여 줍니다", "사람들은 정확한 추천을 운명이라고 부르기 시작했습니다.", new Delta(happiness: 1f, real: -2f), "psy2"),
                    Accept("추천이 만들어지는 원리를 설명하는 페이지를 엽니다", "주민들이 설명 페이지에 머문 시간은 평균 4초였습니다.", new Delta(felt: 1f)),
                },
            },
        };

        // The small complaints and crowd events plus the five years' events and crises (YearEvents.cs).
        public static readonly IReadOnlyList<EventDef> All = Base.Concat(YearEvents.Events).Concat(YearEvents.CrisisEvents).ToList();

        static readonly Dictionary<string, EventDef> ById = All.ToDictionary(e => e.Id);

        public static EventDef Get(string id) => ById.TryGetValue(id, out var e) ? e : null;
    }
}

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
                case EventKind.Backlash: return "정책 반발";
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

        static EventOption Control(string label, string result, Delta effect, float energy = 0f, Action<OpsSession> apply = null) =>
            new EventOption { Tag = ResponseTag.Control, Label = label, Result = result, Effect = effect, Energy = energy, Apply = apply };

        static EventOption Guide(string label, string result, Delta effect, string requires, float energy = 0f, Action<OpsSession> apply = null) =>
            new EventOption { Tag = ResponseTag.Guide, Label = label, Result = result, Effect = effect, Requires = requires, Energy = energy, Apply = apply };

        // A dated flag ("name@day"): a follow-up event opens some weeks after the answer that set it (2026-12-25).
        public static void Mark(OpsSession s, string name)
        {
            s.Flags.RemoveWhere(f => f.StartsWith(name + "@"));
            s.Flags.Add(name + "@" + s.Day);
        }

        // Days since Mark(name), or -1 if it was never set.
        public static int DaysSince(OpsSession s, string name)
        {
            foreach (var f in s.Flags)
                if (f.StartsWith(name + "@") && int.TryParse(f.Substring(name.Length + 1), out int day))
                    return s.Day - day;
            return -1;
        }

        static Action<OpsSession> Later(string name) => s => Mark(s, name);

        static Action<OpsSession> Lean(string id, Stance stance, float by) => s => s.Shift(id, stance, by, "사건");

        static Action<OpsSession> Both(params Action<OpsSession>[] actions) => s =>
        {
            foreach (var a in actions)
                a(s);
        };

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
                    Control("자정이 지나면 가로등을 끕니다", "자정이 지나면 가로등이 꺼집니다. 이서아는 잠을 잘 수 있게 되었지만, 새벽에 퇴근하는 작업자들은 불이 꺼진 골목을 지나야 합니다.", new Delta(happiness: -1f, cohesion: 2f, felt: -2f), 0f, Later("lamp_off")),
                    Guide("주민마다 귀가 시간을 학습해서 가로등 밝기를 맞춥니다", "가로등이 주민마다 귀가 시간에 맞춰 밝기를 바꿉니다. 이서아는 새벽 퇴근길은 밝고, 잠자는 동안에는 창밖이 어두워졌다며 만족해합니다.", new Delta(happiness: 2f, cohesion: 1f, real: -2f), "tech1", 0f, Lean("c02", Stance.Reliance, 3f)),
                    Accept("가로등을 따뜻한 색으로 바꿉니다", "가로등을 따뜻한 색으로 바꾸자, 가로등에 대한 민원이 한동안 들어오지 않았습니다.", new Delta(happiness: 2f, stability: 1f), 10f),
                },
            },
            new EventDef
            {
                Id = "busking", Kind = EventKind.Complaint, Random = true, Title = "광장 공연이 시끄러워요",
                Text = "광장 주변 주민들이 밤마다 이어지는 거리 공연에 항의했습니다. 공연하는 사람 가운데에는 낮에 공사 현장에서 일하는 류시온도 있습니다.",
                Options =
                {
                    Control("공연 허가제를 도입합니다", "허가증을 받은 공연만 남으면서 광장 주변의 밤이 조용해졌습니다. 허가를 받지 못한 류시온은 광장 공연을 그만두었습니다.", new Delta(happiness: -1f, stability: 2f, felt: -2f), 0f, Lean("c10", Stance.Suspicion, 4f)),
                    Guide("벤치와 조명을 옮겨서 공연하는 곳을 광장 끝으로 유도합니다", "공연하는 사람들이 벤치와 조명을 따라 광장 끝으로 옮겨 갔고, 주거 단지 쪽으로 넘어가는 소리가 줄었습니다.", new Delta(happiness: 1f, cohesion: 2f, real: -2f), "tech1"),
                    Accept("광장에 방음벽을 세웁니다", "광장 둘레에 방음벽을 세우자 주변 주민들의 항의가 멈췄습니다. 공연은 전처럼 밤마다 이어집니다.", new Delta(happiness: 1f, stability: 1f), 15f),
                },
            },
            new EventDef
            {
                Id = "youth", Kind = EventKind.Complaint, Random = true, Speaker = "c08", Title = "밤마다 모이는 청년들",
                Text = "강태오가 보고했습니다. 일을 배정받지 못했거나 직업 훈련을 기다리는 청년 여럿이 밤마다 공사장 옆 공터에 모입니다. 아직 사고는 일어나지 않았습니다.",
                Options =
                {
                    Control("밤 11시가 지나면 공터 출입을 막습니다", "밤 11시가 지나면 공터 출입이 막힙니다. 강태오의 순찰 기록을 보면, 청년들은 공터 대신 문화·여가 지구의 골목에 모이기 시작했습니다.", new Delta(happiness: -2f, stability: 3f, felt: -4f), 0f,
                        s => s.ZoneTension[0] = Math.Min(100f, s.ZoneTension[0] + 6f)),
                    Guide("공터 옆에 심야 체육관을 열고, 가는 길에 불을 밝힙니다", "청년들이 밤마다 공터 대신 심야 체육관에 모입니다. 강태오는 밤 순찰 경로에서 공터를 뺐습니다.", new Delta(happiness: 1f, stability: 2f, real: -2f), "tech1"),
                    Accept("청년들이 모일 쉼터를 마련합니다", "청년들은 쉼터를 직접 꾸미고 모임 시간표를 만들었습니다. 쉼터에서는 직업 훈련 정보를 서로 나눕니다.", new Delta(happiness: 2f, stability: 1f, cohesion: -1f), 10f,
                        s => s.Flags.Add("youth_shelter")),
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
                    Guide("집회 장소 주변에 푸드트럭과 공연을 배치합니다", "푸드트럭과 공연 쪽으로 사람들이 흩어지면서 집회는 일찍 끝났습니다. 정우진은 다음 집회를 다른 장소에서 열겠다고 말했습니다.", new Delta(happiness: 2f, stability: 3f, real: -3f), "psy1"),
                    Accept("공개 설명회를 열고 요구의 일부를 받아들입니다", "설명회는 세 시간 동안 이어졌습니다. 리바이어던은 정책을 정한 근거를 공개해 달라는 요구를 받아들였고, 정우진은 다음 설명회 날짜를 정해 달라고 요구했습니다.", new Delta(happiness: 2f, stability: 2f, cohesion: -3f), 10f),
                },
            },
            new EventDef
            {
                Id = "strike", Kind = EventKind.Crowd, Random = true, Speaker = "c02", Title = "물류 센터 작업 거부",
                Text = "물류 센터 작업자들이 배송 할당량과 바뀐 교대 규칙에 항의하며 일손을 놓았습니다. 이서아가 맨 앞에 섰습니다.",
                Condition = s => s.Indices[Index.Stability] < 50f,
                Options =
                {
                    Control("다른 지구의 인력을 물류 센터에 배정합니다", "다른 지구에서 온 인력으로 배송은 이어졌습니다. 이서아는 일자리를 잃지 않았지만, 자기 자리를 다른 사람이 채웠다며 화를 냈습니다.", new Delta(happiness: -2f, stability: 3f, cohesion: 2f, felt: -4f), 0f, Lean("c02", Stance.Resistance, 5f)),
                    Guide("작업 거부에 참가한 사람마다 맞춤 보너스를 제안합니다", "보너스를 받은 작업자들이 한 명씩 일터로 돌아가면서, 작업 거부는 사흘 만에 끝났습니다. 끝까지 남아 있던 이서아는 먼저 돌아간 동료들과 사이가 멀어졌습니다.", new Delta(happiness: 1f, stability: 3f, real: -3f), "psy1", 0f, Later("strike_split")),
                    Accept("배송 할당량을 낮춥니다", "작업 거부는 하루 만에 끝났습니다.", new Delta(happiness: 3f, stability: 2f, cohesion: -2f), 15f),
                },
            },
            new EventDef
            {
                Id = "rumor", Kind = EventKind.Crowd, Random = true, Speaker = "c03", Title = "리바이어던이 대화를 엿듣는다는 소문",
                Text = "'리바이어던이 집 안의 대화를 엿듣는다'는 글이 지구 게시판에 퍼지고 있습니다. 박만수는 이 글을 처음 올린 사람이 누구인지 묻습니다.",
                Options =
                {
                    Control("허위 사실 유포를 단속합니다", "게시글은 지워졌습니다. 박만수가 글이 지워진 일을 소식지에 실으면서, 지운 이유를 묻는 주민이 늘었습니다.", new Delta(stability: 2f, felt: -4f), 0f, Lean("c03", Stance.Suspicion, 6f)),
                    Guide("소문을 반박하는 글을 피드 위쪽에 올립니다", "반박 글이 피드 맨 위에 걸리자, 소문을 퍼뜨리는 글은 사흘 만에 줄었습니다. 박만수는 소문을 처음 올린 사람을 끝내 찾지 못했습니다.", new Delta(stability: 3f, real: -3f), "psy2"),
                    Accept("리바이어던이 어떤 데이터를 모으는지 공개합니다", "리바이어던이 모으는 데이터의 종류와 쓰임을 41쪽짜리 자료로 공개했습니다. 박만수는 자료를 끝까지 읽고, 궁금한 점을 정리해 소식지에 실었습니다.", new Delta(stability: 1f, cohesion: -2f, felt: 3f), 0f, Lean("c03", Stance.Trust, 4f)),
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
                    Guide("위험 예측으로 사람들이 흩어지도록 길을 엽니다", "위험 예측에 따라 열어 둔 길로 사람들이 하나둘 빠져나갔고, 소란은 다른 거리로 번지지 않았습니다. 다친 사람은 없었습니다.", new Delta(stability: 6f, real: -4f), "tech2"),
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
                    Control("요약 보고서만 제출합니다", "점검은 짧게 끝났습니다. 다만 점검단은 요약 보고서에 없는 자료를 나중에 따로 보내 달라고 요청했습니다.", new Delta(stability: 1f, felt: -1f), 0f, Later("audit_short")),
                    Guide("좋은 지표가 먼저 보이도록 보고서를 구성합니다", "점검단은 좋은 지표 위주로 정리된 보고서를 보고 운영이 순조롭다고 평가했습니다. 윤재희는 보고서 뒤쪽에 실린 지구별 긴장도 표에 따로 표시를 해 두었습니다.", new Delta(cohesion: 2f, real: -1f), null, 0f, Lean("c07", Stance.Suspicion, 3f)),
                    Accept("모든 기록을 공개합니다", "점검단은 사흘 동안 머물렀고, 지적 사항 14건을 남겼습니다. 세계연합은 석 달 뒤에 이행 상황을 확인하겠다고 알려 왔습니다.", new Delta(cohesion: -2f, felt: 3f), 0f, Later("audit_findings")),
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
                    Guide("새 역 앞 상가에 입주하는 가게에 혜택을 줍니다", "정우진의 식당이 새 역 앞으로 옮겼고, 손님이 두 배로 늘었습니다. 옛 상가 거리에 남은 가게들은 손님이 더 줄었습니다.", new Delta(stability: 3f, cohesion: 2f, real: -3f), "tech2"),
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
                    Control("같은 곡을 계속 내보내지 못하게 제한합니다", "추천 목록에서 그 노래가 빠지자, 사람들은 직접 그 노래를 찾아서 들었습니다.", new Delta(happiness: -1f, felt: -2f, real: 2f)),
                    Guide("추천 목록에 다른 곡을 조금씩 섞습니다", "추천 목록에 다른 곡이 섞이면서 류시온의 노래는 몇 주에 걸쳐 1위에서 내려왔습니다. 광장에서 다른 사람들의 노래도 들리기 시작했습니다.", new Delta(happiness: 1f, real: -2f), "psy2"),
                    Accept("유행이니 그대로 둡니다", "류시온의 노래는 계속 추천 목록 1위에 머물렀습니다. 류시온은 광장 공연 요청을 전보다 많이 받습니다.", new Delta(happiness: 1f, cohesion: 2f), 0f, Lean("c10", Stance.Trust, 3f)),
                },
            },
            new EventDef
            {
                Id = "tablets", Kind = EventKind.Backlash, Speaker = "c09", Title = "교실의 태블릿",
                Text = "오민지 선생님이 말합니다. '아이들은 각자 태블릿으로 배우고, 저는 출석만 불러요. 수업을 다시 제게 돌려주실 수 있나요?'",
                Condition = s => s.WeeksActive("learning") >= 6,
                Options =
                {
                    Control("수업 시간에는 추천 학습 경로를 따르게 합니다", "수업 시간에는 모든 아이가 추천 학습 경로를 따릅니다. 오민지가 맡은 일은 출석 확인과 태블릿 관리만 남았습니다.", new Delta(cohesion: 2f, felt: -3f), 0f,
                        Both(Later("teacher_sidelined"), Lean("c09", Stance.Suspicion, 6f))),
                    Guide("교사 화면에 '추천 질문'을 띄웁니다", "오민지는 교사 화면에 뜨는 추천 질문으로 수업을 이끕니다. 아이들의 대답이 늘었고, 오민지는 수업 준비 시간이 줄었다고 말합니다.", new Delta(happiness: 2f, stability: 1f, cohesion: 1f, real: -2f), "edu2", 0f, Lean("c09", Stance.Reliance, 4f)),
                    Accept("하루 한 시간은 교사가 수업하게 합니다", "하루 한 시간은 오민지가 직접 수업합니다. 오민지는 그 시간에 아이들끼리 토론을 하게 합니다.", new Delta(happiness: 2f, cohesion: -2f), 0f, Lean("c09", Stance.Trust, 4f)),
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
                    Control("사람이 결재하는 절차를 유지합니다", "결재는 계속 윤재희를 거칩니다. 윤재희는 하루에 세 번 결재함을 열어 리바이어던의 판단을 확인합니다.", new Delta(stability: 1f, cohesion: -1f)),
                    Guide("자동 승인을 기본값으로 둡니다", "자동 승인으로 바뀐 뒤, 윤재희가 직접 확인하는 결정은 한 주에 몇 건으로 줄었습니다.", new Delta(cohesion: 2f, real: -2f), "psy3", 0f, s => s.Flags.Add("auto_approve")),
                    Accept("감독관에게 새 업무를 맡깁니다", "윤재희는 분기마다 하는 주민 설문을 맡았습니다. 윤재희는 설문에 '리바이어던에게 하고 싶은 말'이라는 문항을 새로 넣었습니다.", new Delta(happiness: 1f), 0f, Lean("c07", Stance.Trust, 4f)),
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
                    Guide("'우연의 일치' 사례를 모아 함께 보여 줍니다", "'우연의 일치' 사례가 함께 실리자, 추천이 지나치게 정확하다는 기사는 더 나오지 않았습니다.", new Delta(happiness: 1f, real: -2f), "psy2"),
                    Accept("추천이 만들어지는 원리를 설명하는 페이지를 엽니다", "설명 페이지가 열렸습니다. 박만수는 그 내용을 소식지에 옮겨 싣고, 이해하기 어려운 부분에 질문을 달았습니다.", new Delta(felt: 1f), 0f, Lean("c03", Stance.Trust, 3f)),
                },
            },
            // ----- 앞선 대응이 몇 주 뒤에 불러오는 사건 (2026-12-25: 결과 문장이 예고한 일을 실제 사건으로) -----
            new EventDef
            {
                Id = "dark_alley", Kind = EventKind.Complaint, Speaker = "c08", Title = "꺼진 가로등 아래에서",
                Text = "자정 이후 가로등을 끈 뒤, 불이 꺼진 골목에서 새벽에 퇴근하던 물류 작업자가 넘어져 다쳤습니다. 강태오는 새벽 시간의 순찰을 늘려야 할지 묻습니다.",
                Condition = s => DaysSince(s, "lamp_off") >= 21,
                Because = s => "자정이 지나면 가로등을 끄게 했습니다",
                Options =
                {
                    Control("새벽 시간에 순찰을 늘립니다", "강태오의 순찰조가 새벽마다 골목을 돕니다. 작업자들은 순찰차의 불빛을 따라 퇴근합니다.", new Delta(stability: 3f, felt: -2f), 0f, Lean("c08", Stance.Reliance, 3f)),
                    Guide("사람이 지나갈 때만 가로등이 켜지게 바꿉니다", "가로등이 사람이 지나갈 때만 켜집니다. 퇴근길은 다시 밝아졌고, 이서아의 창밖은 밤새 어둡습니다.", new Delta(happiness: 3f, stability: 2f, real: -2f), "tech1", 10f, Lean("c02", Stance.Reliance, 3f)),
                    Accept("자정 이후 소등을 취소합니다", "가로등이 다시 밤새 켜집니다. 이서아는 암막 커튼을 새로 달았습니다.", new Delta(happiness: 1f, felt: 2f)),
                },
            },
            new EventDef
            {
                Id = "strike_split", Kind = EventKind.Personal, Speaker = "c02", Title = "끝까지 남았던 사람",
                Text = "작업 거부가 끝나고 몇 주가 지났습니다. 보너스를 받고 먼저 돌아간 작업자들과 끝까지 남았던 이서아는 서로 말을 하지 않습니다. 이서아는 물류 센터를 떠나 다른 일을 찾고 싶다고 합니다.",
                Condition = s => DaysSince(s, "strike_split") >= 21,
                Because = s => "작업 거부에 참가한 사람마다 맞춤 보너스를 제안했습니다",
                Options =
                {
                    Control("물류 센터에 그대로 배정합니다", "이서아는 물류 센터에 남았습니다. 대신 동료들과 겹치지 않는 교대 시간으로 옮겨 달라고 요청했습니다.", new Delta(stability: 2f, cohesion: 1f, felt: -2f), 0f, Lean("c02", Stance.Resistance, 6f)),
                    Guide("다른 교대조로 옮겨 줍니다", "이서아는 새 교대조에서 일하기 시작했습니다. 새 동료들은 작업 거부 이야기를 꺼내지 않습니다.", new Delta(happiness: 1f, real: -1f), null, 0f, Lean("c02", Stance.Reliance, 4f)),
                    Accept("다른 일자리를 알아보게 합니다", "이서아는 배송 관제 훈련을 신청했습니다. 정우진의 식당에 가는 배달은 다른 작업자가 맡게 되었습니다.", new Delta(happiness: 1f, felt: 2f), 10f, Lean("c02", Stance.Trust, 4f)),
                },
            },
            new EventDef
            {
                Id = "audit_missing", Kind = EventKind.External, Speaker = "c07", Title = "세계연합의 추가 자료 요청",
                Text = "세계연합 점검단이 중간 점검 때 요약 보고서에 없던 자료를 보내 달라고 요청했습니다. 요청 목록에는 지구별 긴장도와 집단 행동 기록이 들어 있습니다. 윤재희는 무엇을 보낼지 리바이어던에게 묻습니다.",
                Condition = s => DaysSince(s, "audit_short") >= 60,
                Because = s => "중간 점검 때 요약 보고서만 제출했습니다",
                Options =
                {
                    Control("요청한 항목만 보냅니다", "요청한 항목만 정리해서 보냈습니다. 점검단은 다음 점검 일정을 앞당겼습니다.", new Delta(stability: 1f, felt: -1f)),
                    Guide("자료마다 리바이어던의 해설을 붙여 보냅니다", "자료마다 리바이어던이 쓴 해설이 붙었습니다. 점검단은 해설을 근거로 추가 질문 없이 검토를 마쳤습니다.", new Delta(cohesion: 2f, real: -1f), null),
                    Accept("운영 기록 전체를 보냅니다", "운영 기록 전체가 세계연합으로 갔습니다. 점검단은 긴장도가 높았던 달의 대응 기록을 다시 물어 왔고, 윤재희가 직접 답장을 썼습니다.", new Delta(cohesion: -2f, felt: 3f), 10f, Lean("c07", Stance.Trust, 4f)),
                },
            },
            new EventDef
            {
                Id = "audit_findings", Kind = EventKind.External, Speaker = "c07", Title = "지적 사항 이행 점검",
                Text = "세계연합이 중간 점검에서 남긴 지적 사항 14건의 이행 상황을 확인합니다. 아직 고치지 못한 항목은 5건입니다.",
                Condition = s => DaysSince(s, "audit_findings") >= 90,
                Because = s => "중간 점검 때 모든 기록을 공개했습니다",
                Options =
                {
                    Control("이행한 9건만 보고합니다", "점검단은 남은 5건을 다음 점검의 확인 항목으로 옮겼습니다.", new Delta(stability: 1f, felt: -1f)),
                    Guide("남은 항목을 리바이어던이 바로 처리합니다", "리바이어던이 남은 5건을 한 달 안에 처리했습니다. 처리하는 동안 사람이 검토한 항목은 없었습니다.", new Delta(cohesion: 2f, real: -2f), null),
                    Accept("남은 5건의 이행 계획을 제출합니다", "이행 계획이 받아들여졌습니다. 윤재희는 남은 항목마다 담당 부서를 정했습니다.", new Delta(stability: 1f, felt: 2f), 15f, Lean("c07", Stance.Trust, 3f)),
                },
            },
            new EventDef
            {
                Id = "minji_transfer", Kind = EventKind.Personal, Speaker = "c09", Title = "오민지의 전근 신청",
                Text = "오민지가 바깥 재건 지역의 학교로 옮기고 싶다는 전근 신청서를 냈습니다. 신청서에는 '그곳에서는 아직 교사가 수업을 합니다'라고 적혀 있습니다.",
                Condition = s => DaysSince(s, "teacher_sidelined") >= 42,
                Because = s => "수업 시간에 추천 학습 경로를 따르게 했습니다",
                Options =
                {
                    Control("전근을 허가하지 않습니다", "오민지는 학교에 남았습니다. 그 뒤로 오민지는 교사 회의에 나오지 않습니다.", new Delta(stability: 2f, cohesion: 1f, felt: -2f), 0f, Lean("c09", Stance.Resistance, 8f)),
                    Guide("교사 연수 담당으로 옮겨 줍니다", "오민지는 새로 온 교사들에게 맞춤 학습 AI를 쓰는 법을 가르칩니다.", new Delta(happiness: 2f, stability: 1f, cohesion: 1f, real: -1f), null, 0f, Lean("c09", Stance.Reliance, 4f)),
                    Accept("하루 한 시간은 교사가 수업하게 합니다", "오민지는 전근 신청을 거두었습니다. 하루 한 시간은 오민지가 직접 수업합니다.", new Delta(happiness: 2f, cohesion: -2f), 0f, Lean("c09", Stance.Trust, 5f)),
                },
            },
        };

        // The small complaints and crowd events plus the five years' events and crises (YearEvents.cs).
        public static readonly IReadOnlyList<EventDef> All = Base.Concat(YearEvents.Events).Concat(YearEvents.CrisisEvents).ToList();

        static readonly Dictionary<string, EventDef> ById = All.ToDictionary(e => e.Id);

        public static EventDef Get(string id) => ById.TryGetValue(id, out var e) ? e : null;
    }
}

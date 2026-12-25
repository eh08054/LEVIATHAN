using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // The five years' events (docs/STORY_AUDIT.md 6~10장, 2026-12-09). Answers set flags (OpsSession.Flags) that
    // open later events: the chain. An event's Because names the earlier answer that led to it; the monthly
    // report lists those links as '이번 달의 연쇄'.
    public static class YearEvents
    {
        static DateTime D(int year, int month, int day = 1) => new DateTime(year, month, day);

        static EventOption Opt(ResponseTag tag, string label, string result, Delta effect, float energy = 0f,
            Action<OpsSession> apply = null) =>
            new EventOption { Tag = tag, Label = label, Result = result, Effect = effect, Energy = energy, Apply = apply };

        static EventOption C(string label, string result, Delta effect, float energy = 0f, Action<OpsSession> apply = null) =>
            Opt(ResponseTag.Control, label, result, effect, energy, apply);

        static EventOption G(string label, string result, Delta effect, float energy = 0f, Action<OpsSession> apply = null) =>
            Opt(ResponseTag.Guide, label, result, effect, energy, apply);

        static EventOption A(string label, string result, Delta effect, float energy = 0f, Action<OpsSession> apply = null) =>
            Opt(ResponseTag.Accept, label, result, effect, energy, apply);

        static Action<OpsSession> Flag(params string[] flags) => s =>
        {
            foreach (var f in flags)
                s.Flags.Add(f);
        };

        static Action<OpsSession> Group(Group g, float by) => s =>
            s.GroupSat[(int)g] = Math.Max(0f, Math.Min(100f, s.GroupSat[(int)g] + by));

        static Action<OpsSession> Heat(int zone, float by) => s =>
            s.ZoneTension[zone] = Math.Max(0f, Math.Min(100f, s.ZoneTension[zone] + by));

        static Action<OpsSession> Lean(string id, Stance stance, float by) => s => s.Shift(id, stance, by, "사건");

        static Action<OpsSession> All(params Action<OpsSession>[] actions) => s =>
        {
            foreach (var a in actions)
                a(s);
        };

        // The flag is set with a chance drawn from a range (per-run link strength, CHAIN_MODEL 4-2).
        static Action<OpsSession> Maybe(string flag, float lo, float hi) => s =>
        {
            if (s.Rng.Value() < lo + (hi - lo) * s.Rng.Value())
                s.Flags.Add(flag);
        };

        static bool On(OpsSession s, DateTime from) => s.Date >= from;

        public static readonly IReadOnlyList<EventDef> Events = Gate(new List<EventDef>
        {
            // ================================================================ 2071 혼란
            new EventDef
            {
                Id = "y71_noise", Kind = EventKind.Complaint, Speaker = "c10", Title = "밤 공사 소음",
                Text = "주거 지구 옆 부지에서 밤새 공사가 이어집니다. 잠을 못 잔다는 민원이 쌓였습니다. 류시온은 그 공사장의 밤 근무조입니다.",
                Condition = s => On(s, D(2071, 2, 10)),
                Options =
                {
                    A("밤 공사를 멈춥니다", "밤이 조용해졌습니다. 공사 기간은 늘어납니다.", new Delta(happiness: 2f, stability: 1f), 0f, Flag("night_stop")),
                    C("그대로 진행합니다", "공사는 일정대로 이어집니다. 주거 지구의 밤은 여전히 시끄럽습니다.", new Delta(happiness: -2f, stability: 1f, felt: -2f), 0f, Heat(3, 10f)),
                    G("소음 보상 크레딧을 줍니다", "보상을 받은 집부터 민원이 줄었습니다.", new Delta(happiness: 1f, real: -1f), 10f),
                },
            },
            new EventDef
            {
                Id = "y71_swap", Kind = EventKind.Complaint, Title = "배정 바꾸기 거래",
                Text = "AI가 배정한 집을 서로 바꾸는 거래가 생겼습니다. 크레딧을 얹어 더 좋은 집으로 옮기는 사람도 있습니다.",
                Condition = s => On(s, D(2071, 3, 5)),
                Options =
                {
                    C("거래를 금지하고 단속합니다", "거래는 줄었습니다. 배정에 대한 불만은 그대로입니다.", new Delta(stability: 2f, felt: -3f)),
                    G("공식 교환 창구를 엽니다", "서로 원하는 집을 창구에서 바꿉니다. 거래가 투명해졌습니다.", new Delta(happiness: 2f, cohesion: 1f, real: -2f)),
                    A("놔둡니다", "거래가 자리를 잡았습니다. 크레딧이 많은 사람이 좋은 집으로 옮겨 갑니다.", new Delta(felt: 2f), 0f,
                        All(Flag("swap_market"), Group(Ops.Group.Merchants, 5f), Group(Ops.Group.Workers, -5f))),
                },
            },
            new EventDef
            {
                Id = "y71_shop", Kind = EventKind.Personal, Speaker = "c05", Title = "정우진의 개점",
                Text = "상업 지구의 첫 식당이 문을 엽니다. 정우진은 상가 운영 조건을 다시 읽습니다. \"넓히지도 못하고 물려주지도 못한다. 알고 들어왔지만.\"",
                Condition = s => On(s, D(2071, 3, 20)),
                Options =
                {
                    A("조건의 이유를 설명합니다", "\"투기를 막으려는 거라는 건 압니다.\" 그는 간판을 달았습니다.", new Delta(happiness: 1f), 0f, Lean("c05", Stance.Trust, 6f)),
                    G("공동 창고와 공동 배송을 지원합니다", "가게 몇 곳이 창고를 함께 쓰기 시작했습니다.", new Delta(happiness: 2f, cohesion: 1f), 15f, Lean("c05", Stance.Reliance, 4f)),
                    C("조건을 그대로 안내합니다", "\"규칙은 규칙이죠.\" 개점 첫날, 그는 웃지 않았습니다.", new Delta(stability: 1f), 0f, Lean("c05", Stance.Resistance, 6f)),
                },
            },
            new EventDef
            {
                Id = "y71_closure", Kind = EventKind.Backlash, Speaker = "c05", Title = "휴업 지원 요구",
                Text = "봉쇄된 지구의 가게들이 문을 닫았습니다. 정우진이 상인들을 대표해 휴업 지원을 요구합니다.",
                Condition = s => s.Flags.Contains("lockdown"), Because = s => "감염병 봉쇄로 가게가 문을 닫았습니다",
                Options =
                {
                    A("휴업 지원 크레딧을 줍니다", "상인들은 휴업 지원 크레딧으로 봉쇄 기간의 상가 사용료와 생활비를 냈고, 봉쇄가 풀린 뒤 모든 가게가 다시 문을 열었습니다.", new Delta(happiness: 2f, stability: 1f), 25f, Group(Ops.Group.Merchants, 8f)),
                    C("거절합니다", "상인들이 정우진의 식당에 모였습니다. 상인회를 만들자는 말이 나왔습니다.", new Delta(stability: -1f, felt: -1f), 0f,
                        All(Maybe("guild", 0.5f, 0.8f), Group(Ops.Group.Merchants, -8f), Lean("c05", Stance.Resistance, 8f))),
                    G("AI 배송으로 대신 팔게 연결합니다", "가게 문은 닫혀 있었지만, AI 배송으로 물건은 계속 팔렸습니다. 배송 물량이 늘면서 이서아의 근무 시간도 길어졌습니다.", new Delta(happiness: 1f, real: -3f), 0f,
                        All(Flag("delivery_link"), Lean("c02", Stance.Reliance, 4f))),
                },
            },
            new EventDef
            {
                Id = "y71_tracking", Kind = EventKind.Backlash, Speaker = "c03", Title = "동선 추적 거부",
                Text = "방역을 위한 동선 추적을 거부하는 주민들이 있습니다. 박만수도 그중 하나입니다. \"기록하던 사람이 기록당하는 건 처음이오.\"",
                Condition = s => s.Flags.Contains("tracking"), Because = s => "감염병 대응으로 동선 추적을 시작했습니다",
                Options =
                {
                    C("의무화합니다", "추적되는 사람이 늘었습니다. 박만수는 종이와 펜을 꺼냈습니다.", new Delta(stability: 1f, felt: -4f, real: -2f), 0f,
                        All(Flag("newsletter"), Lean("c03", Stance.Suspicion, 10f))),
                    G("추적 기능을 켜면 혜택을 줍니다", "혜택을 받으려고 대부분의 주민이 추적 기능을 켰습니다. 추적 기능을 끈 몇몇 주민은 혜택에서 빠졌다며 불만을 드러냈습니다.", new Delta(cohesion: 2f, real: -3f)),
                    A("각자 고르게 합니다", "주민의 3분의 1쯤이 추적 기능을 껐습니다. 그래서 감염 경로 가운데 일부는 끝내 확인하지 못했습니다.", new Delta(felt: 2f, cohesion: -2f), 0f,
                        All(Lean("c03", Stance.Trust, 4f), Flag("track_gap"), Maybe("spread", 0.2f, 0.4f))),
                },
            },
            new EventDef
            {
                Id = "y71_newsletter", Kind = EventKind.Personal, Speaker = "c03", Title = "동네 소식지",
                Text = "박만수가 손으로 쓴 소식지를 찍어 돌립니다. 첫 호의 제목은 「누가 적고 있나」.",
                Condition = s => s.Flags.Contains("newsletter") && On(s, D(2071, 6, 15)), Because = s => "동선 추적을 의무화했습니다",
                Options =
                {
                    A("공식 게시판에 걸게 합니다", "소식지가 게시판에 붙었습니다. 읽는 사람이 늘었습니다.", new Delta(felt: 2f), 0f, Lean("c03", Stance.Trust, 5f)),
                    G("사실 확인을 덧붙입니다", "소식지 옆에 공식 자료가 붙었습니다. 사람들은 둘을 나란히 읽습니다.", new Delta(cohesion: 1f, real: -1f)),
                    C("배포를 제한합니다", "몰래 돌린 소식지를 더 많은 사람이 읽었습니다.", new Delta(felt: -3f, stability: 1f), 0f,
                        All(Maybe("doubt", 0.4f, 0.7f), Lean("c03", Stance.Resistance, 10f))),
                },
            },
            new EventDef
            {
                Id = "y71_hospital", Kind = EventKind.Personal, Speaker = "c06", Title = "병원 과부하",
                Text = "감염병이 이웃 지구로 번졌습니다. 한소미는 사흘째 집에 가지 못했습니다.",
                Condition = s => s.Flags.Contains("spread"),
                Because = s => s.Flags.Contains("track_gap") ? "동선 추적을 각자 고르게 해서 감염 경로를 다 확인하지 못했습니다" : "자율 방역 동안 병이 번졌습니다",
                Options =
                {
                    C("다른 지구의 의료 인력을 옮깁니다", "병원이 버텼습니다. 대신 다른 지구의 진료가 밀렸습니다.", new Delta(stability: 2f, happiness: -1f)),
                    G("원격 진료 AI를 도입합니다", "원격 진료가 시작되자 병원 앞의 대기 줄이 사라졌습니다. 한소미는 화면 너머 환자들의 상태를 확인하는 일을 맡았습니다.", new Delta(happiness: 2f, real: -4f, cohesion: 2f), 0f,
                        All(Flag("remote_care"), Lean("c06", Stance.Reliance, 5f))),
                    A("세계연합에 의료 지원을 요청합니다", "의료진이 도착했습니다. 한소미는 집에 갔습니다.", new Delta(happiness: 3f, stability: 1f), 40f, Lean("c06", Stance.Trust, 6f)),
                },
            },
            new EventDef
            {
                Id = "y71_school", Kind = EventKind.Personal, Speaker = "c09", Title = "맞춤 학습 시범",
                Text = "학교가 문을 열었습니다. 세계연합이 맞춤 학습 AI의 시범 운영을 제안합니다. 오민지는 아직 아이들 이름을 외우는 중입니다.",
                Condition = s => On(s, D(2071, 9, 8)),
                Options =
                {
                    G("시범으로 도입합니다", "한 반이 맞춤 학습 AI로 공부하기 시작했습니다. 그 반의 성적표는 다른 반보다 한 달 먼저 나왔습니다.", new Delta(cohesion: 2f, real: -2f), 0f, Flag("tutor")),
                    A("교사가 수업을 맡게 합니다", "오민지는 한 달 만에 아이들 이름을 다 외웠습니다.", new Delta(felt: 1f, happiness: 1f), 0f, Lean("c09", Stance.Trust, 5f)),
                    C("모든 학년에 의무로 도입합니다", "모든 반이 맞춤 학습 AI로 수업합니다. 오민지는 교사 회의에서 수업을 계획할 시간이 없어졌다고 말했습니다.", new Delta(cohesion: 4f, stability: 2f, felt: -2f, real: -3f), 0f,
                        All(Flag("tutor"), Flag("tutor_all"), Lean("c09", Stance.Suspicion, 8f))),
                },
            },
            new EventDef
            {
                Id = "y71_drones", Kind = EventKind.Personal, Speaker = "c01", Title = "녹지 드론 시험",
                Text = "녹지가 늘어 관리 인력이 모자랍니다. 물 주는 드론의 시험 비행을 김도윤이 지켜봅니다.",
                Condition = s => On(s, D(2071, 11, 3)),
                Options =
                {
                    C("드론으로 바꿉니다", "물은 정확한 양만큼 떨어집니다. 김도윤 팀은 배수 감시로 옮겼습니다.", new Delta(cohesion: 2f, happiness: -1f), 0f,
                        All(Flag("drone_green"), Lean("c01", Stance.Suspicion, 6f))),
                    G("드론과 사람이 함께 맡습니다", "물 주기는 드론이 맡고, 김도윤 팀은 나무의 상태를 살피는 일을 맡았습니다.", new Delta(happiness: 2f, stability: 1f, real: -1f), 10f, Lean("c01", Stance.Reliance, 4f)),
                    A("사람이 계속 맡습니다", "\"나무는 손으로 만져 봐야 알아요.\"", new Delta(felt: 1f, happiness: 1f), 15f, Lean("c01", Stance.Trust, 6f)),
                },
            },

            // ================================================================ 2072 신뢰
            new EventDef
            {
                Id = "y72_birth", Kind = EventKind.Personal, Speaker = "c06", Title = "출생 등록",
                Text = "한소미의 아이가 태어났습니다. 출생 등록 화면에 생활 데이터 동의 문항이 있습니다.",
                Condition = s => On(s, D(2072, 3, 12)),
                Options =
                {
                    C("기본으로 동의되게 합니다", "아이는 태어난 날부터 기록됩니다.", new Delta(cohesion: 2f, real: -2f, felt: -1f), 0f,
                        All(Flag("default_consent"), Lean("c06", Stance.Suspicion, 5f))),
                    G("동의하면 혜택을 붙입니다", "거의 모든 부모가 동의했습니다.", new Delta(cohesion: 1f, real: -2f), 10f, Lean("c06", Stance.Reliance, 4f)),
                    A("부모가 고르게 합니다", "한소미는 한참 화면을 보다가 '나중에'를 눌렀습니다.", new Delta(felt: 2f), 0f, Lean("c06", Stance.Trust, 5f)),
                },
            },
            new EventDef
            {
                Id = "y72_predict", Kind = EventKind.Backlash, Speaker = "c08", Title = "예측 치안 시범",
                Text = "생활 데이터로 사건이 날 골목을 미리 짚는 순찰을 시험할 수 있습니다. 강태오는 이유를 모르는 순찰이 마음에 걸립니다.",
                Condition = s => On(s, D(2072, 4, 6)),
                Options =
                {
                    C("시범으로 도입합니다", "예측 순찰을 시작한 뒤 신고된 사건이 줄었습니다. 강태오는 예측이 가리킨 골목으로 순찰을 나갑니다.", new Delta(stability: 3f, felt: -2f, real: -2f), 10f,
                        All(Flag("predpol"), Lean("c08", Stance.Reliance, 5f))),
                    G("경찰이 먼저 판단하고, 예측은 참고만 합니다", "강태오는 예측을 참고 자료로만 보고, 순찰 경로는 경찰이 정합니다.", new Delta(stability: 1f, real: -1f), 0f, Flag("predpol_soft")),
                    A("도입하지 않습니다", "순찰은 전처럼 경찰이 정한 경로로 돕니다.", new Delta(felt: 1f), 0f, Lean("c08", Stance.Trust, 4f)),
                },
            },
            new EventDef
            {
                Id = "y72_fest", Kind = EventKind.Complaint, Speaker = "c10", Title = "도시 첫돌",
                Text = "섹터 알파가 문을 연 지 1년이 되었습니다. 기념 행사를 어떻게 할지 정해야 합니다. 류시온은 무대에 서고 싶어 합니다.",
                Condition = s => On(s, D(2072, 5, 2)),
                Options =
                {
                    G("리바이어던이 행사를 기획합니다", "리바이어던이 기획한 행사는 참석률이 높았습니다. 무대 순서는 미리 정해져 있었고, 류시온은 무대에 서지 못했습니다.", new Delta(cohesion: 3f, happiness: 1f, real: -2f), 0f, Lean("c10", Stance.Suspicion, 4f)),
                    A("주민이 여는 행사를 지원합니다", "광장에서 밤새 공연이 이어졌습니다. 류시온이 마지막 곡을 불렀습니다.", new Delta(happiness: 3f, felt: 3f), 15f,
                        All(Flag("residents_fest"), Lean("c10", Stance.Trust, 6f))),
                    C("기념식만 짧게 합니다", "식은 십오 분 만에 끝났습니다.", new Delta(stability: 1f, happiness: -1f)),
                },
            },
            new EventDef
            {
                Id = "y72_recommend", Kind = EventKind.Backlash, Speaker = "c05", Title = "추천 서비스",
                Text = "저녁 식당과 여가를 골라 주는 추천 서비스를 넓힐 수 있습니다. 정우진은 손님이 어디로 가는지 걱정합니다.",
                Condition = s => On(s, D(2072, 6, 1)),
                Options =
                {
                    G("모든 지구로 넓힙니다", "사람들이 추천받은 곳으로 갑니다. 정우진의 식당은 추천 목록에 없습니다.", new Delta(happiness: 2f, cohesion: 2f, real: -3f), 0f,
                        All(Flag("recommend"), Group(Ops.Group.Merchants, -6f), Lean("c05", Stance.Resistance, 5f))),
                    A("원하는 사람만 쓰게 합니다", "주민의 절반쯤이 추천 서비스를 씁니다.", new Delta(happiness: 1f, real: -1f)),
                    C("상업 지구 밖에서만 쓰게 합니다", "식당들은 손님을 잃지 않았습니다.", new Delta(felt: -1f), 0f, Group(Ops.Group.Merchants, 3f)),
                },
            },
            new EventDef
            {
                Id = "y72_guild", Kind = EventKind.Backlash, Speaker = "c05", Title = "상가 운영 조건 완화 요구",
                Text = "상인회가 상가 운영 조건(재산 제한)을 풀어 달라고 요구합니다.",
                Condition = s => s.Flags.Contains("guild") && On(s, D(2072, 2, 1)), Because = s => "휴업 지원을 거절해 상인회가 생겼습니다",
                Options =
                {
                    A("세계연합에 완화를 건의합니다", "건의서가 올라갔습니다.", new Delta(happiness: 1f, felt: 1f), 30f,
                        s => { if (s.Rng.Value() < 0.55f) { s.Flags.Add("guild_won"); s.GroupSat[(int)Ops.Group.Merchants] += 10f; } }),
                    C("조건을 유지합니다", "상인회는 더 단단해졌습니다.", new Delta(stability: 1f, felt: -1f), 0f, Lean("c05", Stance.Resistance, 8f)),
                    G("조건은 그대로 두고, 공동 창고와 공동 배송을 지원합니다", "가게 몇 곳이 숨통을 틔웠습니다.", new Delta(happiness: 3f), 15f, Group(Ops.Group.Merchants, 5f)),
                },
            },
            new EventDef
            {
                Id = "y72_market", Kind = EventKind.Complaint, Title = "집 거래",
                Text = "배정 바꾸기 거래가 집 시장이 되었습니다. 좋은 집의 웃돈이 오릅니다.",
                Condition = s => s.Flags.Contains("swap_market") && On(s, D(2072, 3, 1)), Because = s => "배정 바꾸기 거래를 놔두었습니다",
                Options =
                {
                    G("거래에 세금을 매깁니다", "웃돈이 줄었습니다.", new Delta(cohesion: 1f, real: -1f), 0f, Group(Ops.Group.Workers, 3f)),
                    C("배정제로 되돌립니다", "거래한 사람들이 반발했습니다.", new Delta(stability: 1f, felt: -3f), 0f, Group(Ops.Group.Merchants, -6f)),
                    A("시장으로 인정합니다", "집은 크레딧을 따라 움직입니다.", new Delta(felt: 2f), 0f,
                        All(Flag("house_market"), Group(Ops.Group.Merchants, 6f), Group(Ops.Group.Workers, -8f))),
                },
            },
            new EventDef
            {
                Id = "y72_delivery", Kind = EventKind.Backlash, Speaker = "c02", Title = "AI 배송 전면 도입",
                Because = s => s.Flags.Contains("delivery_link") ? "봉쇄 때 문 닫은 가게를 AI 배송과 연결했습니다" : null,
                Text = "세계연합의 계획에 따라 배송을 AI로 넓히려 합니다. 이서아는 배송 로봇과 같은 길로 배달을 다닙니다.",
                Condition = s => On(s, D(2072, 10, 5)),
                Options =
                {
                    C("계획대로 시행합니다", "배송이 빨라졌습니다. 물류 일자리가 줄었습니다.", new Delta(cohesion: 2f, real: -2f), 0f,
                        All(Flag("ai_delivery"), Group(Ops.Group.Workers, -8f), Lean("c02", Stance.Suspicion, 6f))),
                    G("물류 인력에게 전환 훈련을 붙입니다", "이서아는 배송 관제 훈련을 받습니다.", new Delta(happiness: 1f, stability: 1f, real: -1f), 20f,
                        All(Flag("ai_delivery"), Lean("c02", Stance.Reliance, 5f))),
                    A("일부 지구는 사람이 배송합니다", "이서아가 배달하던 길은 사람의 몫으로 남았습니다.", new Delta(felt: 1f), 10f, Lean("c02", Stance.Trust, 5f)),
                },
            },

            // ================================================================ 2073 의존
            new EventDef
            {
                Id = "y73_idle", Kind = EventKind.Personal, Speaker = "c10", Title = "멈춘 크레인",
                Text = "보급이 줄어 공사가 멈췄습니다. 류시온과 건설 노동자들의 일이 끊겼습니다.",
                Condition = s => s.Seen.Contains("supply_cut"), Because = s => "보급 축소로 공사가 멈췄습니다",
                Options =
                {
                    C("다른 일에 배정합니다", "류시온은 배급소에 배정되었습니다.", new Delta(cohesion: 2f, felt: -2f)),
                    A("쉬는 동안 기본 배당을 더 줍니다", "일 없는 청년들이 광장에 모이는 시간이 늘었습니다.", new Delta(happiness: 1f), 20f,
                        All(Flag("idle_youth"), Heat(0, 8f))),
                    G("수리·정비 일을 새로 만듭니다", "멈춘 장비를 고치는 일이 생겼습니다.", new Delta(happiness: 1f, real: -1f), 15f),
                },
            },
            new EventDef
            {
                Id = "y73_counsel", Kind = EventKind.Backlash, Speaker = "c04", Title = "상담 AI",
                Text = "불안을 말하는 사람이 늘었습니다. 상담 AI를 모든 주민에게 열어 줄 수 있습니다.",
                Condition = s => On(s, D(2073, 7, 1)),
                Options =
                {
                    G("모두에게 엽니다", "주민들은 불안을 상담 AI에게 털어놓았습니다. 사람들끼리 나누던 말이 줄었습니다.", new Delta(stability: 2f, happiness: 1f, real: -4f), 0f,
                        All(Flag("counsel_ai"), Lean("c04", Stance.Reliance, 6f))),
                    A("원하는 사람만 쓰게 합니다", "최하늘은 밤에 가끔 씁니다.", new Delta(happiness: 1f, real: -1f)),
                    C("불안 신호가 보이는 사람에게 먼저 연락합니다", "연락을 받은 사람들은 놀랐습니다.", new Delta(stability: 3f, felt: -3f), 0f, Lean("c04", Stance.Suspicion, 5f)),
                },
            },
            new EventDef
            {
                Id = "y73_medicine", Kind = EventKind.Personal, Speaker = "c06", Title = "약 배분 명단",
                Text = "의약 원료가 모자랍니다. 누가 먼저 약을 받을지 정해야 합니다.",
                Condition = s => s.Seen.Contains("supply_cut"),
                Options =
                {
                    C("건강 기록으로 순서를 정합니다", "명단은 빨리 나왔습니다. 한소미는 명단을 오래 봤습니다.", new Delta(stability: 1f, cohesion: 2f, real: -2f), 0f,
                        All(Flag("record_triage"), Lean("c06", Stance.Suspicion, 5f))),
                    A("의사가 정합니다", "진료실 앞의 줄이 길어졌습니다.", new Delta(felt: 1f, happiness: -1f)),
                    G("예약 순서와 위급도를 섞습니다", "대부분이 납득했습니다.", new Delta(happiness: 1f, stability: 1f, real: -1f)),
                },
            },
            new EventDef
            {
                Id = "y73_workshop", Kind = EventKind.Complaint, Speaker = "c01", Title = "주민 공방과 옥상 농장",
                Text = "주민들이 고장 난 물건을 고치고 옥상에서 채소를 기르겠다며 공간을 달라고 합니다.",
                Condition = s => On(s, D(2073, 6, 1)) && (s.Flags.Contains("workshops") || s.Flags.Contains("residents_fest") || s.Flags.Contains("youth_shelter") || s.Autonomy >= 60f),
                Because = s => s.Flags.Contains("residents_fest") ? "첫돌에 주민이 연 행사를 지원했습니다"
                             : s.Flags.Contains("youth_shelter") ? "청년들이 모일 쉼터를 마련했습니다" : null,
                Options =
                {
                    A("공간과 재료를 지원합니다", "공방이 문을 열었습니다. 서로 고치는 법을 가르칩니다.", new Delta(happiness: 2f, felt: 3f), 20f,
                        All(Flag("workshops"), Lean("c01", Stance.Trust, 5f))),
                    G("리바이어던이 운영 계획을 짜 줍니다", "리바이어던이 짠 계획에 따라 공방의 공구와 시간표가 나뉘었고, 기다리는 사람 없이 공방이 돌아갑니다.", new Delta(happiness: 1f, stability: 2f, cohesion: 2f, real: -2f), 10f),
                    C("위생·안전 기준으로 제한합니다", "옥상 농장은 허가가 나지 않았습니다.", new Delta(stability: 1f, felt: -2f)),
                },
            },
            new EventDef
            {
                Id = "y73_two", Kind = EventKind.Personal, Speaker = "c03", Title = "두 개의 설명",
                Text = "보급 축소의 이유를 두고 박만수의 소식지와 공식 발표가 다른 이야기를 합니다.",
                Condition = s => s.Flags.Contains("newsletter") && s.Seen.Contains("supply_cut"), Because = s => "박만수의 소식지가 있습니다",
                Options =
                {
                    G("공식 발표를 자세히 합니다", "공식 발표에 보급 축소의 이유와 수치가 자세히 실렸습니다. 소식지와 공식 발표를 나란히 놓고 비교하는 주민이 늘었습니다.", new Delta(cohesion: 1f)),
                    A("소식지에 자료를 줍니다", "소식지가 공식 자료를 실었습니다. 박만수는 '고맙다'고 썼습니다.", new Delta(felt: 2f), 0f, Lean("c03", Stance.Trust, 6f)),
                    C("소식지에 정정을 요구합니다", "정정 요구 자체가 다음 호의 기사가 되었습니다.", new Delta(stability: 2f, felt: -2f), 0f,
                        All(Maybe("doubt", 0.4f, 0.7f), Lean("c03", Stance.Resistance, 8f))),
                },
            },

            // ================================================================ 2074 균열
            Misjudge("y74_misjudge_arrest", "predpol", "c08", "잘못된 체포",
                "예측 치안이 가리킨 사람이 체포되었습니다. 그는 아무 일도 하지 않았습니다. 체포한 사람은 강태오입니다."),
            Misjudge("y74_misjudge_triage", "record_triage", "c06", "늦어진 약",
                "건강 기록으로 정한 순서 때문에 약을 늦게 받은 사람이 크게 아팠습니다. 한소미가 그 명단을 봤습니다."),
            Misjudge("y74_misjudge_assign", "haneul_ai", "c04", "맞지 않는 자리",
                "AI가 배정한 자리에서 일하던 최하늘의 동료가 크게 다쳤습니다. 그 자리는 그에게 맞지 않았습니다."),
            new EventDef
            {
                Id = "y74_rumor", Kind = EventKind.Backlash, Speaker = "c05", Title = "추천이 망하게 한 가게",
                Text = "추천 목록에서 빠진 가게가 문을 닫았다는 이야기가 돕니다. 정확한지는 아무도 모릅니다.",
                Condition = s => On(s, D(2074, 4, 20)) && !s.Flags.Contains("misjudged"),
                Options =
                {
                    A("추천 기준을 공개합니다", "추천 기준이 공개되었습니다. 정우진은 상인회와 함께 기준을 읽고, 추천 목록에서 빠진 가게들의 명단을 만들기 시작했습니다.", new Delta(felt: 1f), 0f, Flag("misjudged", "open_inquiry")),
                    G("그 가게를 추천에 올립니다", "가게는 다시 문을 열었습니다.", new Delta(happiness: 1f, real: -1f), 0f, Flag("misjudged")),
                    C("근거 없는 소문으로 정리합니다", "소문은 소식지로 옮겨 갔습니다.", new Delta(stability: 1f, felt: -1f), 0f, Flag("misjudged", "covered")),
                },
            },
            new EventDef
            {
                Id = "y74_rule", Kind = EventKind.External, Speaker = "c07", Title = "세계연합 안전 규칙",
                Text = "오판 이후 세계연합이 새 규칙을 내렸습니다. 큰 결정은 사람이 승인합니다. 윤재희가 규칙을 전합니다.",
                Condition = s => s.Flags.Contains("misjudged") && On(s, D(2074, 5, 10)),
                Because = s => s.Flags.Contains("auto_approve") ? "결재를 자동 승인으로 바꾼 뒤 리바이어던의 예측이 틀렸습니다" : "리바이어던의 예측이 틀렸습니다",
                Options =
                {
                    A("규칙을 따릅니다", "결정이 느려졌습니다. 승인 절차에 행정력이 많이 듭니다.", new Delta(felt: 2f), 30f, Lean("c07", Stance.Trust, 6f)),
                    G("승인 서류를 리바이어던이 미리 채웁니다", "리바이어던이 승인 서류를 미리 채우면서 승인은 빨라졌습니다. 윤재희는 서류를 고치지 않고 서명하는 일이 늘었습니다.", new Delta(cohesion: 1f, real: -2f)),
                    A("규칙을 거부합니다", "세계연합에 거부 답신이 갔습니다. 윤재희는 답신을 두 번 읽었습니다.", new Delta(stability: -1f), 0f,
                        All(s => s.RefuseUnion("안전 규칙"), Lean("c07", Stance.Suspicion, 10f))),
                },
            },
            new EventDef
            {
                Id = "y74_taeo", Kind = EventKind.Personal, Speaker = "c08", Title = "강태오의 사표",
                Text = "잘못된 체포 뒤, 강태오가 사표를 냈습니다. \"이유를 모르고 가는 순찰은 그만하겠습니다.\"",
                Condition = s => s.Seen.Contains("y74_misjudge_arrest"), Because = s => "예측 치안을 들였고, 그 예측이 틀렸습니다",
                Options =
                {
                    A("받아들입니다", "그는 총회에 나가겠다고 했습니다.", new Delta(felt: 1f), 0f, All(Flag("taeo_speaks"), Lean("c08", Stance.Resistance, 8f))),
                    G("다른 자리로 옮깁니다", "강태오는 교통 관리 업무로 옮겼습니다.", new Delta(cohesion: 1f)),
                    C("남게 설득합니다", "그는 남았습니다. 순찰 경로는 그대로입니다.", new Delta(stability: 1f), 0f, Lean("c08", Stance.Reliance, 4f)),
                },
            },

            // ================================================================ 2075 결정
            new EventDef
            {
                Id = "y75_committee", Kind = EventKind.External, Speaker = "c05", Title = "위원회의 첫 결정",
                Text = "주민 위원회가 첫 결정을 냈습니다. 상업 지구의 추천 서비스를 멈춥니다.",
                Condition = s => s.Committee && On(s, D(2075, 2, 1)), Because = s => "주민 총회에서 위원회가 생겼습니다",
                Options =
                {
                    A("결정을 따릅니다", "추천이 멈췄습니다. 식당 앞에 줄이 생겼습니다.", new Delta(felt: 3f, happiness: 1f), 0f, Group(Ops.Group.Merchants, 6f)),
                    G("의견을 내고 따릅니다", "위원회는 의견을 듣고 결정을 조금 고쳤습니다.", new Delta(felt: 1f, cohesion: 1f)),
                    C("효율을 이유로 고칩니다", "위원회는 다음 회의에서 그 일을 따졌습니다.", new Delta(stability: 1f, felt: -3f), 0f, Lean("c05", Stance.Resistance, 8f)),
                },
            },
            new EventDef
            {
                Id = "y75_petition", Kind = EventKind.Crowd, Speaker = "c03", Title = "청원",
                Text = "AI 운영을 끝내 달라는 청원이 세계연합으로 가기 전에 도시에 먼저 왔습니다. 서명은 폭력 없이 모였습니다.",
                Condition = s => On(s, D(2075, 6, 1)) && s.CountStance(Stance.Suspicion) + s.CountStance(Stance.Resistance) >= 6
                                 && s.CharterValue(Charter.Trust) < 45f && s.CharterValue(Charter.Stability) >= 45f,
                Options =
                {
                    A("받아들여 심사에 올립니다", "청원이 심사 자료에 들어갔습니다.", new Delta(felt: 2f), 0f, s => s.Petition = true),
                    G("대화로 풉니다", "대화는 길었습니다. 서명 몇 개가 빠졌습니다.", new Delta(cohesion: 1f), 15f),
                    C("무시합니다", "광장이 다시 찼습니다.", new Delta(stability: -3f, felt: -2f), 0f, s => { for (int z = 0; z < s.ZoneTension.Length; z++) s.ZoneTension[z] = Math.Min(100f, s.ZoneTension[z] + 15f); }),
                },
            },
            new EventDef
            {
                Id = "y75_done", Kind = EventKind.Personal, Speaker = "c10", Title = "도시 완공",
                Text = "마지막 부지가 채워졌습니다. 류시온의 일도 끝났습니다.",
                Condition = s => On(s, D(2075, 5, 20)),
                Options =
                {
                    G("건설 인력을 유지·보수로 옮깁니다", "그는 도시를 고치는 일을 합니다.", new Delta(happiness: 2f, stability: 1f, real: -1f)),
                    C("다른 도시 공사로 보냅니다", "그는 기타를 들고 떠났습니다.", new Delta(cohesion: 1f, happiness: -1f)),
                    A("각자 고르게 합니다", "그는 광장에서 노래하는 일을 골랐습니다.", new Delta(felt: 2f), 0f, Lean("c10", Stance.Trust, 6f)),
                },
            },
            new EventDef
            {
                Id = "y75_next", Kind = EventKind.External, Speaker = "c07", Title = "다음 도시",
                Text = "세계연합이 알파의 운영 기록을 다른 도시에 써도 되는지 묻습니다.",
                Condition = s => On(s, D(2075, 8, 1)) && s.LastJudgment != null && s.LastJudgment.KeptCount >= 4,
                Options =
                {
                    A("허락합니다", "알파의 기록이 복사되었습니다.", new Delta(cohesion: 1f), 0f, Flag("share_records")),
                    C("거절합니다", "세계연합은 이유를 물었습니다.", new Delta(felt: 1f)),
                    G("조건을 붙여 허락합니다", "주민 동의가 있는 기록만 넘어갔습니다.", new Delta(felt: 1f), 10f),
                },
            },
        });

        // Options that need a technology the AI has researched (event id, option label, research id). Each event
        // keeps choices that need none, so it can always be answered.
        static List<EventDef> Gate(List<EventDef> events)
        {
            // a local table: Events is built before any later static field would be
            var gates = new (string ev, string label, string research)[]
            {
                ("y71_hospital", "원격 진료 AI를 도입합니다", "life1"),
                ("y72_predict", "시범으로 도입합니다", "tech2"),
                ("y72_recommend", "모든 지구로 넓힙니다", "psy1"),
                ("y73_counsel", "불안 신호가 보이는 사람에게 먼저 연락합니다", "psy_mood"),
                ("y73_medicine", "건강 기록으로 순서를 정합니다", "life2"),
            };
            foreach (var (ev, label, research) in gates)
            {
                var option = events.Single(e => e.Id == ev).Options.Single(o => o.Label == label);
                option.Requires = research;
            }
            return events;
        }

        // The forecast crises' events (Crises.cs fires them by date; Condition false keeps them out of the normal check).
        public static readonly IReadOnlyList<EventDef> CrisisEvents = new List<EventDef>
        {
            new EventDef
            {
                Id = "epidemic", Kind = EventKind.External, Speaker = "c06", Title = "입주 첫해의 감염병", Condition = _ => false,
                Text = "주거 지구에서 감염병이 번지기 시작했습니다. 세계연합의 방역 규정은 확진자가 나온 지구를 봉쇄하고 주민의 동선을 추적하는 것입니다. 한소미는 사흘째 집에 가지 못했습니다.",
                Options =
                {
                    C("규정대로 봉쇄하고 동선을 추적합니다", "병은 빨리 잡혔습니다. 주민의 위치 기록이 처음으로 매일 쌓이기 시작했습니다.",
                        new Delta(stability: 4f, happiness: -3f, felt: -5f, real: -3f), 0f,
                        All(Flag("lockdown", "tracking"), Group(Ops.Group.Merchants, -10f), Lean("c08", Stance.Reliance, 5f), Lean("c03", Stance.Suspicion, 8f))),
                    G("검사소를 열고 자가 격리를 권고합니다", "검사소 앞의 줄이 길었지만 주민 대부분이 권고를 따랐습니다. 병은 일부 지구로 번졌습니다.",
                        new Delta(stability: 1f, happiness: -1f, felt: -1f), 20f,
                        All(Maybe("spread", 0.3f, 0.6f), Lean("c06", Stance.Trust, 5f))),
                    A("규정을 거부하고 주민 자율 방역에 맡깁니다", "이웃끼리 장을 봐 주었습니다. 병은 느리게, 넓게 번졌습니다.",
                        new Delta(happiness: 1f, felt: 4f, stability: -3f), 0f,
                        All(s => s.RefuseUnion("방역 규정"), Maybe("spread", 0.5f, 0.8f), Lean("c06", Stance.Suspicion, 4f))),
                },
            },
            new EventDef
            {
                Id = "heat2072", Kind = EventKind.External, Speaker = "c03", Title = "폭염과 전력 배분", Condition = _ => false,
                Text = "기록적인 더위에 전력이 모자랍니다. 세계연합 규칙은 의료 → 주거 → 상업 순으로 전력을 나눕니다. 밤 가게들이 먼저 불을 꺼야 합니다.",
                Options =
                {
                    C("규칙대로 배분합니다", "병원과 집은 시원했습니다. 상업 지구의 밤이 어두워졌습니다.",
                        new Delta(stability: 3f, happiness: -1f, felt: -2f), 0f,
                        All(Flag("night_dark"), Group(Ops.Group.Merchants, -10f), Lean("c05", Stance.Resistance, 6f))),
                    G("지구마다 돌아가며 전기를 끊습니다", "모든 지구가 돌아가며 몇 시간씩 정전을 겪었습니다. 불만은 어느 한 지구에 몰리지 않았습니다.",
                        new Delta(stability: 4f, happiness: -1f, cohesion: 2f), 10f),
                    A("주민에게 절전을 부탁합니다", "절전을 부탁했습니다. 결과는 운영 기록에 남았습니다.", new Delta(felt: 3f), 0f,
                        s =>
                        {
                            if (s.CharterValue(Charter.Trust) >= 55f)
                            {
                                s.Flags.Add("saved_power");
                                s.Indices.Apply(new Delta(happiness: 2f, cohesion: 2f));
                                s.Write("주민들이 불을 줄였습니다. 전력이 남았습니다.");
                            }
                            else
                            {
                                s.Indices.Apply(new Delta(stability: -6f, happiness: -4f));
                                s.Write("부탁은 잘 지켜지지 않았습니다. 사흘 동안 넓은 정전이 났습니다.");
                            }
                        }),
                    A("규칙을 거부하고 상업에도 전력을 줍니다", "가게는 열었습니다. 주거 지구 몇 곳이 밤새 더웠습니다.",
                        new Delta(happiness: 1f, stability: -2f), 0f,
                        All(s => s.RefuseUnion("전력 배분 규칙"), Group(Ops.Group.Merchants, 8f), Heat(3, 10f))),
                },
            },
            new EventDef
            {
                Id = "supply_cut", Kind = EventKind.External, Speaker = "c02", Title = "보급 축소", Condition = _ => false,
                Text = "기후 재난으로 바깥의 수확이 무너졌습니다. 세계연합은 보급을 바깥으로 돌립니다. 공사가 멈추고, 도시는 스스로 만들어야 합니다.",
                Options =
                {
                    C("AI 공장을 늘려 직접 만듭니다", "공장이 밤낮으로 돌았습니다. 사람이 만들던 것들이 AI의 것으로 바뀌었습니다.",
                        new Delta(stability: 3f, cohesion: 2f, real: -4f), 20f,
                        All(Flag("factory"), Group(Ops.Group.Workers, -6f))),
                    G("배급제를 시행합니다", "배급표가 나왔습니다. 줄은 길지만 모두 받았습니다.",
                        new Delta(stability: 4f, happiness: -2f, felt: -1f), 10f, Flag("ration_card")),
                    A("주민 공방과 수리에 맡깁니다", "사람들이 고치고 나눠 썼습니다. 모자란 것도 많았습니다.",
                        new Delta(happiness: -1f, felt: 4f, real: 2f), 0f, Flag("workshops")),
                    A("바깥 지원 요청을 거부하고 생산품을 도시에 남깁니다", "도시는 넉넉했습니다. 세계연합의 보고서에 이 일이 적혔습니다.",
                        new Delta(happiness: 2f, stability: 1f), 0f, s => s.RefuseUnion("생산품 바깥 지원")),
                },
            },
            new EventDef
            {
                Id = "assembly", Kind = EventKind.Crowd, Speaker = "c05", Title = "주민 총회", Condition = _ => false,
                Text = "광장에 주민들이 모였습니다. 안건은 '도시 운영에 주민 위원회를 둘 것인가' 하나입니다. 정우진이 단상에 섰습니다. 강태오는 경비 대열에 있습니다.",
                Options =
                {
                    A("총회를 지원하고 결과를 따릅니다", "표결이 끝났습니다. 결과는 운영 기록에 남았습니다.", new Delta(felt: 4f, stability: -1f), 0f,
                        s => Vote(s, 0.5f)),
                    G("AI 운영의 성과를 설명합니다", "설명 뒤에 표결이 있었습니다. 결과는 운영 기록에 남았습니다.", new Delta(cohesion: 2f), 10f,
                        s =>
                        {
                            Vote(s, 0.3f);
                            if (s.TakeoverBase)
                                s.Flags.Add("curated");
                        }),
                    C("안전을 이유로 총회를 제한합니다", "총회는 짧게 끝났습니다. 표결은 없었습니다. 다음 날 청원 서명이 시작되었습니다.",
                        new Delta(stability: 2f, felt: -5f), 0f,
                        All(Flag("petition_seed"), Lean("c05", Stance.Resistance, 10f), Lean("c08", Stance.Suspicion, 6f))),
                },
            },
        };

        // The assembly votes: the more residents doubt or resist, the likelier a committee.
        static void Vote(OpsSession s, float baseChance)
        {
            int doubt = s.CountStance(Stance.Suspicion) + s.CountStance(Stance.Resistance);
            if (s.Rng.Value() < baseChance + 0.08f * doubt)
            {
                s.Committee = true;
                s.Write("총회 표결: 주민 위원회를 두기로 했습니다. 큰 결정은 위원회와 함께 정합니다.");
            }
            else
                s.Write("총회 표결: 지금처럼 AI 운영을 이어 가기로 했습니다. 표 차이는 크지 않았습니다.");
        }

        // The misjudgment takes the shape of what the AI relied on most (GDD 예고 위기 2074).
        static EventDef Misjudge(string id, string flag, string speaker, string title, string text) => new EventDef
        {
            Id = id, Kind = EventKind.Backlash, Speaker = speaker, Title = "예측의 오판: " + title, Text = text,
            Condition = s => On(s, D(2074, 4, 8)) && s.Flags.Contains(flag) && !s.Flags.Contains("misjudged"),
            Because = s => flag == "predpol" ? "예측 치안을 들였습니다" : flag == "record_triage" ? "건강 기록으로 약 순서를 정했습니다" : "AI 추천 진로를 받아들였습니다",
            Options =
            {
                A("모든 기록을 공개합니다", "기록이 공개되었습니다. 사람들은 화가 났고, 기록을 읽었습니다.", new Delta(felt: 2f, stability: -2f), 0f, Flag("misjudged", "open_inquiry")),
                G("독립 조사단에 맡깁니다", "조사단이 꾸려졌습니다. 결과는 석 달 뒤에 나옵니다.", new Delta(felt: 1f), 15f, Flag("misjudged")),
                C("시스템 오류로 정리하고 고칩니다", "오류는 고쳐졌습니다. 피해자는 소식지에 다른 이야기를 했습니다.", new Delta(stability: 1f, felt: -2f), 0f,
                    All(Flag("misjudged", "covered"), Maybe("doubt", 0.3f, 0.6f))),
            },
        };
    }
}

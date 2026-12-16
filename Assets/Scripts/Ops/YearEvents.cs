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
                Text = "주거 지구 옆 부지에서 밤새 공사가 이어진다. 잠을 못 잔다는 민원이 쌓였다. 류시온은 그 공사장의 밤 근무조다.",
                Condition = s => On(s, D(2071, 2, 10)),
                Options =
                {
                    A("밤 공사를 멈춘다", "밤이 조용해졌다. 공사 기간은 늘어난다.", new Delta(happiness: 2f, stability: 1f), 0f, Flag("night_stop")),
                    C("그대로 진행한다", "공사는 일정대로 이어진다. 주거 지구의 밤은 여전히 시끄럽다.", new Delta(happiness: -2f, stability: 1f, felt: -2f), 0f, Heat(3, 10f)),
                    G("소음 보상 크레딧을 준다", "보상을 받은 집부터 민원이 줄었다.", new Delta(happiness: 1f, real: -1f), 10f),
                },
            },
            new EventDef
            {
                Id = "y71_swap", Kind = EventKind.Complaint, Title = "배정 바꾸기 거래",
                Text = "AI가 배정한 집을 서로 바꾸는 거래가 생겼다. 크레딧을 얹어 더 좋은 집으로 옮기는 사람도 있다.",
                Condition = s => On(s, D(2071, 3, 5)),
                Options =
                {
                    C("거래를 금지하고 단속한다", "거래는 줄었다. 배정에 대한 불만은 그대로다.", new Delta(stability: 2f, felt: -3f)),
                    G("공식 교환 창구를 연다", "서로 원하는 집을 창구에서 바꾼다. 거래가 투명해졌다.", new Delta(happiness: 2f, cohesion: 1f, real: -2f)),
                    A("놔둔다", "거래가 자리를 잡았다. 크레딧이 많은 사람이 좋은 집으로 옮겨 간다.", new Delta(felt: 2f), 0f,
                        All(Flag("swap_market"), Group(Ops.Group.Merchants, 5f), Group(Ops.Group.Workers, -5f))),
                },
            },
            new EventDef
            {
                Id = "y71_shop", Kind = EventKind.Personal, Speaker = "c05", Title = "정우진의 개점",
                Text = "상업 지구의 첫 식당이 문을 연다. 정우진은 상가 운영 조건을 다시 읽는다. \"넓히지도 못하고 물려주지도 못한다. 알고 들어왔지만.\"",
                Condition = s => On(s, D(2071, 3, 20)),
                Options =
                {
                    A("조건의 이유를 설명한다", "\"투기를 막으려는 거라는 건 압니다.\" 그는 간판을 달았다.", new Delta(happiness: 1f), 0f, Lean("c05", Stance.Trust, 6f)),
                    G("공동 창고와 공동 배송을 지원한다", "가게 몇 곳이 창고를 함께 쓰기 시작했다.", new Delta(happiness: 2f, cohesion: 1f), 15f, Lean("c05", Stance.Reliance, 4f)),
                    C("조건을 그대로 안내한다", "\"규칙은 규칙이죠.\" 개점 첫날, 그는 웃지 않았다.", new Delta(stability: 1f), 0f, Lean("c05", Stance.Resistance, 6f)),
                },
            },
            new EventDef
            {
                Id = "y71_closure", Kind = EventKind.Backlash, Speaker = "c05", Title = "휴업 지원 요구",
                Text = "봉쇄된 지구의 가게들이 문을 닫았다. 정우진이 상인들을 대표해 휴업 지원을 요구한다.",
                Condition = s => s.Flags.Contains("lockdown"), Because = s => "감염병 봉쇄로 가게가 문을 닫았다",
                Options =
                {
                    A("휴업 지원 크레딧을 준다", "상인들은 버텼다.", new Delta(happiness: 2f, stability: 1f), 25f, Group(Ops.Group.Merchants, 8f)),
                    C("거절한다", "상인들이 정우진의 식당에 모였다. 상인회를 만들자는 말이 나왔다.", new Delta(stability: -1f, felt: -1f), 0f,
                        All(Maybe("guild", 0.5f, 0.8f), Group(Ops.Group.Merchants, -8f), Lean("c05", Stance.Resistance, 8f))),
                    G("AI 배송으로 대신 팔게 연결한다", "가게는 닫혀도 물건은 팔렸다. 배송량이 크게 늘었다.", new Delta(happiness: 1f, real: -3f), 0f,
                        All(Flag("delivery_link"), Lean("c02", Stance.Reliance, 4f))),
                },
            },
            new EventDef
            {
                Id = "y71_tracking", Kind = EventKind.Backlash, Speaker = "c03", Title = "동선 추적 거부",
                Text = "방역을 위한 동선 추적을 거부하는 주민들이 있다. 박만수도 그중 하나다. \"기록하던 사람이 기록당하는 건 처음이오.\"",
                Condition = s => s.Flags.Contains("tracking"), Because = s => "감염병 대응으로 동선 추적을 시작했다",
                Options =
                {
                    C("의무화한다", "추적되는 사람이 늘었다. 박만수는 종이와 펜을 꺼냈다.", new Delta(stability: 1f, felt: -4f, real: -2f), 0f,
                        All(Flag("newsletter"), Lean("c03", Stance.Suspicion, 10f))),
                    G("추적 기능을 켜면 혜택을 준다", "대부분의 주민이 추적 기능을 켰다. 끈 사람은 오히려 눈에 띄게 되었다.", new Delta(cohesion: 2f, real: -3f)),
                    A("각자 고르게 한다", "추적 기록에 빈 곳이 남았다.", new Delta(felt: 2f, cohesion: -2f), 0f, Lean("c03", Stance.Trust, 4f)),
                },
            },
            new EventDef
            {
                Id = "y71_newsletter", Kind = EventKind.Personal, Speaker = "c03", Title = "동네 소식지",
                Text = "박만수가 손으로 쓴 소식지를 찍어 돌린다. 첫 호의 제목은 「누가 적고 있나」.",
                Condition = s => s.Flags.Contains("newsletter") && On(s, D(2071, 6, 15)), Because = s => "동선 추적을 의무화했다",
                Options =
                {
                    A("공식 게시판에 걸게 한다", "소식지가 게시판에 붙었다. 읽는 사람이 늘었다.", new Delta(felt: 2f), 0f, Lean("c03", Stance.Trust, 5f)),
                    G("사실 확인을 덧붙인다", "소식지 옆에 공식 자료가 붙었다. 사람들은 둘을 나란히 읽는다.", new Delta(cohesion: 1f, real: -1f)),
                    C("배포를 제한한다", "몰래 돌린 소식지를 더 많은 사람이 읽었다.", new Delta(felt: -3f, stability: 1f), 0f,
                        All(Maybe("doubt", 0.4f, 0.7f), Lean("c03", Stance.Resistance, 10f))),
                },
            },
            new EventDef
            {
                Id = "y71_hospital", Kind = EventKind.Personal, Speaker = "c06", Title = "병원 과부하",
                Text = "감염병이 이웃 지구로 번졌다. 한소미는 사흘째 집에 가지 못했다.",
                Condition = s => s.Flags.Contains("spread"), Because = s => "자율 방역 동안 병이 번졌다",
                Options =
                {
                    C("다른 지구의 의료 인력을 옮긴다", "병원이 버텼다. 대신 다른 지구의 진료가 밀렸다.", new Delta(stability: 2f, happiness: -1f)),
                    G("원격 진료 AI를 들인다", "대기 줄이 사라졌다. 화면 속 의사는 지치지 않는다.", new Delta(happiness: 2f, real: -4f, cohesion: 2f), 0f,
                        All(Flag("remote_care"), Lean("c06", Stance.Reliance, 5f))),
                    A("세계연합에 의료 지원을 요청한다", "의료진이 도착했다. 한소미는 집에 갔다.", new Delta(happiness: 3f, stability: 1f), 40f, Lean("c06", Stance.Trust, 6f)),
                },
            },
            new EventDef
            {
                Id = "y71_training", Kind = EventKind.Personal, Speaker = "c04", Title = "직업 훈련 배정",
                Text = "최하늘의 직업 훈련이 시작된다. 부모를 따라온 도시에서, 이제 무슨 일을 할지 정해야 한다.",
                Condition = s => On(s, D(2071, 8, 5)),
                Options =
                {
                    G("AI 추천 진로를 준다", "\"이상하게 딱 맞아요.\" 그는 추천을 받아들였다.", new Delta(cohesion: 2f, real: -2f), 0f,
                        All(Flag("haneul_ai"), Lean("c04", Stance.Reliance, 6f))),
                    A("여러 훈련을 거쳐 보게 한다", "석 달 동안 세 가지 일을 해 봤다. 아직 모르겠다고 한다.", new Delta(felt: 2f, happiness: 1f), 10f, Lean("c04", Stance.Trust, 4f)),
                    C("일손이 모자란 분야로 배정한다", "최하늘은 물류 정비 훈련에 배정되었고, 아무 말도 하지 않았다.", new Delta(cohesion: 3f, felt: -2f), 0f, Lean("c04", Stance.Suspicion, 6f)),
                },
            },
            new EventDef
            {
                Id = "y71_school", Kind = EventKind.Personal, Speaker = "c09", Title = "맞춤 학습 시범",
                Text = "학교가 문을 열었다. 세계연합이 맞춤 학습 AI의 시범 운영을 제안한다. 오민지는 아직 아이들 이름을 외우는 중이다.",
                Condition = s => On(s, D(2071, 9, 8)),
                Options =
                {
                    G("시범으로 들인다", "한 반이 AI와 공부한다. 성적표가 빨리 나왔다.", new Delta(cohesion: 2f, real: -2f), 0f, Flag("tutor")),
                    A("교사 중심으로 간다", "오민지는 아이들 이름을 다 외웠다.", new Delta(felt: 1f, happiness: 1f), 0f, Lean("c09", Stance.Trust, 5f)),
                    C("전 학년에 의무로 들인다", "모든 반이 같은 화면을 본다.", new Delta(cohesion: 4f, stability: 2f, felt: -2f, real: -3f), 0f,
                        All(Flag("tutor"), Flag("tutor_all"), Lean("c09", Stance.Suspicion, 8f))),
                },
            },
            new EventDef
            {
                Id = "y71_drones", Kind = EventKind.Personal, Speaker = "c01", Title = "녹지 드론 시험",
                Text = "녹지가 늘어 관리 인력이 모자란다. 물 주는 드론의 시험 비행을 김도윤이 지켜본다.",
                Condition = s => On(s, D(2071, 11, 3)),
                Options =
                {
                    C("드론으로 바꾼다", "물은 정확한 양만큼 떨어진다. 김도윤 팀은 배수 감시로 옮겼다.", new Delta(cohesion: 2f, happiness: -1f), 0f,
                        All(Flag("drone_green"), Lean("c01", Stance.Suspicion, 6f))),
                    G("드론과 사람이 함께 맡는다", "드론이 물을 주고, 사람은 나무를 본다.", new Delta(happiness: 2f, stability: 1f, real: -1f), 10f, Lean("c01", Stance.Reliance, 4f)),
                    A("사람이 계속 맡는다", "\"나무는 손으로 만져 봐야 알아요.\"", new Delta(felt: 1f, happiness: 1f), 15f, Lean("c01", Stance.Trust, 6f)),
                },
            },

            // ================================================================ 2072 신뢰
            new EventDef
            {
                Id = "y72_birth", Kind = EventKind.Personal, Speaker = "c06", Title = "출생 등록",
                Text = "한소미의 아이가 태어났다. 출생 등록 화면에 생활 데이터 동의 문항이 있다.",
                Condition = s => On(s, D(2072, 3, 12)),
                Options =
                {
                    C("기본으로 동의되게 한다", "아이는 태어난 날부터 기록된다.", new Delta(cohesion: 2f, real: -2f, felt: -1f), 0f,
                        All(Flag("default_consent"), Lean("c06", Stance.Suspicion, 5f))),
                    G("동의하면 혜택을 붙인다", "거의 모든 부모가 동의했다.", new Delta(cohesion: 1f, real: -2f), 10f, Lean("c06", Stance.Reliance, 4f)),
                    A("부모가 고르게 한다", "한소미는 한참 화면을 보다가 '나중에'를 눌렀다.", new Delta(felt: 2f), 0f, Lean("c06", Stance.Trust, 5f)),
                },
            },
            new EventDef
            {
                Id = "y72_predict", Kind = EventKind.Backlash, Speaker = "c08", Title = "예측 치안 시범",
                Text = "생활 데이터로 사건이 날 골목을 미리 짚는 순찰을 시험할 수 있다. 강태오는 이유를 모르는 순찰이 마음에 걸린다.",
                Condition = s => On(s, D(2072, 4, 6)),
                Options =
                {
                    C("시범으로 들인다", "사건이 줄었다. 강태오는 예측이 가리킨 골목으로 간다.", new Delta(stability: 3f, felt: -2f, real: -2f), 10f,
                        All(Flag("predpol"), Lean("c08", Stance.Reliance, 5f))),
                    G("경찰이 먼저 판단하고, 예측은 참고만 한다", "예측은 화면 구석에 떠 있다.", new Delta(stability: 1f, real: -1f), 0f, Flag("predpol_soft")),
                    A("들이지 않는다", "순찰은 전처럼 돈다.", new Delta(felt: 1f), 0f, Lean("c08", Stance.Trust, 4f)),
                },
            },
            new EventDef
            {
                Id = "y72_fest", Kind = EventKind.Complaint, Speaker = "c10", Title = "도시 첫돌",
                Text = "섹터 알파가 문을 연 지 1년이 되었다. 기념 행사를 어떻게 할지 정해야 한다. 류시온은 무대에 서고 싶어 한다.",
                Condition = s => On(s, D(2072, 5, 2)),
                Options =
                {
                    G("AI가 행사를 기획한다", "참석률이 높았다. 모두가 같은 순서로 같은 노래를 들었다.", new Delta(cohesion: 3f, happiness: 1f, real: -2f)),
                    A("주민이 여는 행사를 지원한다", "광장에서 밤새 공연이 이어졌다. 류시온이 마지막 곡을 불렀다.", new Delta(happiness: 3f, felt: 3f), 15f,
                        All(Flag("residents_fest"), Lean("c10", Stance.Trust, 6f))),
                    C("기념식만 짧게 한다", "식은 십오 분 만에 끝났다.", new Delta(stability: 1f, happiness: -1f)),
                },
            },
            new EventDef
            {
                Id = "y72_recommend", Kind = EventKind.Backlash, Speaker = "c05", Title = "추천 서비스",
                Text = "저녁 식당과 여가를 골라 주는 추천 서비스를 넓힐 수 있다. 정우진은 손님이 어디로 가는지 걱정한다.",
                Condition = s => On(s, D(2072, 6, 1)),
                Options =
                {
                    G("모든 지구로 넓힌다", "사람들이 추천받은 곳으로 간다. 정우진의 식당은 추천 목록에 없다.", new Delta(happiness: 2f, cohesion: 2f, real: -3f), 0f,
                        All(Flag("recommend"), Group(Ops.Group.Merchants, -6f), Lean("c05", Stance.Resistance, 5f))),
                    A("원하는 사람만 쓰게 한다", "주민의 절반쯤이 추천 서비스를 쓴다.", new Delta(happiness: 1f, real: -1f)),
                    C("상업 지구 밖에서만 쓰게 한다", "식당들은 손님을 잃지 않았다.", new Delta(felt: -1f), 0f, Group(Ops.Group.Merchants, 3f)),
                },
            },
            new EventDef
            {
                Id = "y72_guild", Kind = EventKind.Backlash, Speaker = "c05", Title = "상가 운영 조건 완화 요구",
                Text = "상인회가 상가 운영 조건(재산 제한)을 풀어 달라고 요구한다.",
                Condition = s => s.Flags.Contains("guild") && On(s, D(2072, 2, 1)), Because = s => "휴업 지원을 거절해 상인회가 생겼다",
                Options =
                {
                    A("세계연합에 완화를 건의한다", "건의서가 올라갔다.", new Delta(happiness: 1f, felt: 1f), 30f,
                        s => { if (s.Rng.Value() < 0.55f) { s.Flags.Add("guild_won"); s.GroupSat[(int)Ops.Group.Merchants] += 10f; } }),
                    C("조건을 유지한다", "상인회는 더 단단해졌다.", new Delta(stability: 1f, felt: -1f), 0f, Lean("c05", Stance.Resistance, 8f)),
                    G("조건은 그대로 두고, 공동 창고와 공동 배송을 지원한다", "가게 몇 곳이 숨통을 틔웠다.", new Delta(happiness: 3f), 15f, Group(Ops.Group.Merchants, 5f)),
                },
            },
            new EventDef
            {
                Id = "y72_market", Kind = EventKind.Complaint, Title = "집 거래",
                Text = "배정 바꾸기 거래가 집 시장이 되었다. 좋은 집의 웃돈이 오른다.",
                Condition = s => s.Flags.Contains("swap_market") && On(s, D(2072, 3, 1)), Because = s => "배정 바꾸기 거래를 놔두었다",
                Options =
                {
                    G("거래에 세금을 매긴다", "웃돈이 줄었다.", new Delta(cohesion: 1f, real: -1f), 0f, Group(Ops.Group.Workers, 3f)),
                    C("배정제로 되돌린다", "거래한 사람들이 반발했다.", new Delta(stability: 1f, felt: -3f), 0f, Group(Ops.Group.Merchants, -6f)),
                    A("시장으로 인정한다", "집은 크레딧을 따라 움직인다.", new Delta(felt: 2f), 0f,
                        All(Flag("house_market"), Group(Ops.Group.Merchants, 6f), Group(Ops.Group.Workers, -8f))),
                },
            },
            new EventDef
            {
                Id = "y72_delivery", Kind = EventKind.Backlash, Speaker = "c02", Title = "AI 배송 전면 도입",
                Text = "세계연합의 계획에 따라 배송을 AI로 넓히려 한다. 이서아는 배송 로봇과 같은 길로 배달을 다닌다.",
                Condition = s => On(s, D(2072, 10, 5)),
                Options =
                {
                    C("계획대로 시행한다", "배송이 빨라졌다. 물류 일자리가 줄었다.", new Delta(cohesion: 2f, real: -2f), 0f,
                        All(Flag("ai_delivery"), Group(Ops.Group.Workers, -8f), Lean("c02", Stance.Suspicion, 6f))),
                    G("물류 인력에게 전환 훈련을 붙인다", "이서아는 배송 관제 훈련을 받는다.", new Delta(happiness: 1f, stability: 1f, real: -1f), 20f,
                        All(Flag("ai_delivery"), Lean("c02", Stance.Reliance, 5f))),
                    A("일부 지구는 사람이 배송한다", "이서아가 배달하던 길은 사람의 몫으로 남았다.", new Delta(felt: 1f), 10f, Lean("c02", Stance.Trust, 5f)),
                },
            },

            // ================================================================ 2073 의존
            new EventDef
            {
                Id = "y73_idle", Kind = EventKind.Personal, Speaker = "c10", Title = "멈춘 크레인",
                Text = "보급이 줄어 공사가 멈췄다. 류시온과 건설 노동자들의 일이 끊겼다.",
                Condition = s => s.Seen.Contains("supply_cut"), Because = s => "보급 축소로 공사가 멈췄다",
                Options =
                {
                    C("다른 일에 배정한다", "류시온은 배급소에 배정되었다.", new Delta(cohesion: 2f, felt: -2f)),
                    A("쉬는 동안 기본 배당을 더 준다", "일 없는 청년들이 광장에 모이는 시간이 늘었다.", new Delta(happiness: 1f), 20f,
                        All(Flag("idle_youth"), Heat(0, 8f))),
                    G("수리·정비 일을 새로 만든다", "멈춘 장비를 고치는 일이 생겼다.", new Delta(happiness: 1f, real: -1f), 15f),
                },
            },
            new EventDef
            {
                Id = "y73_counsel", Kind = EventKind.Backlash, Speaker = "c04", Title = "상담 AI",
                Text = "불안을 말하는 사람이 늘었다. 상담 AI를 모든 주민에게 열어 줄 수 있다.",
                Condition = s => On(s, D(2073, 7, 1)),
                Options =
                {
                    G("모두에게 연다", "주민들은 불안을 상담 AI에게 털어놓았다. 사람들끼리 나누던 말이 줄었다.", new Delta(stability: 2f, happiness: 1f, real: -4f), 0f,
                        All(Flag("counsel_ai"), Lean("c04", Stance.Reliance, 6f))),
                    A("원하는 사람만 쓰게 한다", "최하늘은 밤에 가끔 쓴다.", new Delta(happiness: 1f, real: -1f)),
                    C("불안 신호가 보이는 사람에게 먼저 연락한다", "연락을 받은 사람들은 놀랐다.", new Delta(stability: 3f, felt: -3f), 0f, Lean("c04", Stance.Suspicion, 5f)),
                },
            },
            new EventDef
            {
                Id = "y73_medicine", Kind = EventKind.Personal, Speaker = "c06", Title = "약 배분 명단",
                Text = "의약 원료가 모자란다. 누가 먼저 약을 받을지 정해야 한다.",
                Condition = s => s.Seen.Contains("supply_cut"),
                Options =
                {
                    C("건강 기록으로 순서를 정한다", "명단은 빨리 나왔다. 한소미는 명단을 오래 봤다.", new Delta(stability: 1f, cohesion: 2f, real: -2f), 0f,
                        All(Flag("record_triage"), Lean("c06", Stance.Suspicion, 5f))),
                    A("의사가 정한다", "진료실 앞의 줄이 길어졌다.", new Delta(felt: 1f, happiness: -1f)),
                    G("예약 순서와 위급도를 섞는다", "대부분이 납득했다.", new Delta(happiness: 1f, stability: 1f, real: -1f)),
                },
            },
            new EventDef
            {
                Id = "y73_workshop", Kind = EventKind.Complaint, Speaker = "c01", Title = "주민 공방과 옥상 농장",
                Text = "주민들이 고장 난 물건을 고치고 옥상에서 채소를 기르겠다며 공간을 달라고 한다.",
                Condition = s => On(s, D(2073, 6, 1)) && (s.Flags.Contains("workshops") || s.Flags.Contains("residents_fest") || s.Autonomy >= 60f),
                Because = s => s.Flags.Contains("residents_fest") ? "첫돌에 주민이 연 행사를 지원했다" : null,
                Options =
                {
                    A("공간과 재료를 지원한다", "공방이 문을 열었다. 서로 고치는 법을 가르친다.", new Delta(happiness: 2f, felt: 3f), 20f,
                        All(Flag("workshops"), Lean("c01", Stance.Trust, 5f))),
                    G("AI가 운영 계획을 짜 준다", "공방은 효율적으로 돌아간다.", new Delta(happiness: 1f, stability: 2f, cohesion: 2f, real: -2f), 10f),
                    C("위생·안전 기준으로 제한한다", "옥상 농장은 허가가 나지 않았다.", new Delta(stability: 1f, felt: -2f)),
                },
            },
            new EventDef
            {
                Id = "y73_two", Kind = EventKind.Personal, Speaker = "c03", Title = "두 개의 설명",
                Text = "보급 축소의 이유를 두고 박만수의 소식지와 공식 발표가 다른 이야기를 한다.",
                Condition = s => s.Flags.Contains("newsletter") && s.Seen.Contains("supply_cut"), Because = s => "박만수의 소식지가 있다",
                Options =
                {
                    G("공식 발표를 자세히 한다", "자료가 길어졌다.", new Delta(cohesion: 1f)),
                    A("소식지에 자료를 준다", "소식지가 공식 자료를 실었다. 박만수는 '고맙다'고 썼다.", new Delta(felt: 2f), 0f, Lean("c03", Stance.Trust, 6f)),
                    C("소식지에 정정을 요구한다", "정정 요구 자체가 다음 호의 기사가 되었다.", new Delta(stability: 2f, felt: -2f), 0f,
                        All(Maybe("doubt", 0.4f, 0.7f), Lean("c03", Stance.Resistance, 8f))),
                },
            },

            // ================================================================ 2074 균열
            Misjudge("y74_misjudge_arrest", "predpol", "c08", "잘못된 체포",
                "예측 치안이 가리킨 사람이 체포되었다. 그는 아무 일도 하지 않았다. 체포한 사람은 강태오다."),
            Misjudge("y74_misjudge_triage", "record_triage", "c06", "늦어진 약",
                "건강 기록으로 정한 순서 때문에 약을 늦게 받은 사람이 크게 아팠다. 한소미가 그 명단을 봤다."),
            Misjudge("y74_misjudge_assign", "haneul_ai", "c04", "맞지 않는 자리",
                "AI가 배정한 자리에서 일하던 최하늘의 동료가 크게 다쳤다. 그 자리는 그에게 맞지 않았다."),
            new EventDef
            {
                Id = "y74_rumor", Kind = EventKind.Backlash, Speaker = "c05", Title = "추천이 망하게 한 가게",
                Text = "추천 목록에서 빠진 가게가 문을 닫았다는 이야기가 돈다. 정확한지는 아무도 모른다.",
                Condition = s => On(s, D(2074, 4, 20)) && !s.Flags.Contains("misjudged"),
                Options =
                {
                    A("추천 기준을 공개한다", "기준을 읽은 사람은 많지 않았다.", new Delta(felt: 1f), 0f, Flag("misjudged", "open_inquiry")),
                    G("그 가게를 추천에 올린다", "가게는 다시 문을 열었다.", new Delta(happiness: 1f, real: -1f), 0f, Flag("misjudged")),
                    C("근거 없는 소문으로 정리한다", "소문은 소식지로 옮겨 갔다.", new Delta(stability: 1f, felt: -1f), 0f, Flag("misjudged", "covered")),
                },
            },
            new EventDef
            {
                Id = "y74_rule", Kind = EventKind.External, Speaker = "c07", Title = "세계연합 안전 규칙",
                Text = "오판 이후 세계연합이 새 규칙을 내렸다: 큰 결정은 사람이 승인한다. 윤재희가 규칙을 전한다.",
                Condition = s => s.Flags.Contains("misjudged") && On(s, D(2074, 5, 10)), Because = s => "AI의 예측이 틀렸다",
                Options =
                {
                    A("규칙을 따른다", "결정이 느려졌다. 승인 절차에 행정력이 많이 든다.", new Delta(felt: 2f), 30f, Lean("c07", Stance.Trust, 6f)),
                    G("승인 절차를 AI가 미리 채운다", "승인은 빨라졌다. 사람은 서명만 한다.", new Delta(cohesion: 1f, real: -2f)),
                    A("규칙을 거부한다", "세계연합에 거부 답신이 갔다. 윤재희는 답신을 두 번 읽었다.", new Delta(stability: -1f), 0f,
                        All(s => s.RefuseUnion("안전 규칙"), Lean("c07", Stance.Suspicion, 10f))),
                },
            },
            new EventDef
            {
                Id = "y74_taeo", Kind = EventKind.Personal, Speaker = "c08", Title = "강태오의 사표",
                Text = "잘못된 체포 뒤, 강태오가 사표를 냈다. \"이유를 모르고 가는 순찰은 그만하겠습니다.\"",
                Condition = s => s.Seen.Contains("y74_misjudge_arrest"), Because = s => "예측 치안을 들였고, 그 예측이 틀렸다",
                Options =
                {
                    A("받아들인다", "그는 총회에 나가겠다고 했다.", new Delta(felt: 1f), 0f, All(Flag("taeo_speaks"), Lean("c08", Stance.Resistance, 8f))),
                    G("다른 자리로 옮긴다", "강태오는 교통 관리 업무로 옮겼다.", new Delta(cohesion: 1f)),
                    C("남게 설득한다", "그는 남았다. 순찰 경로는 그대로다.", new Delta(stability: 1f), 0f, Lean("c08", Stance.Reliance, 4f)),
                },
            },

            // ================================================================ 2075 결정
            new EventDef
            {
                Id = "y75_committee", Kind = EventKind.External, Speaker = "c05", Title = "위원회의 첫 결정",
                Text = "주민 위원회가 첫 결정을 냈다: 상업 지구의 추천 서비스를 멈춘다.",
                Condition = s => s.Committee && On(s, D(2075, 2, 1)), Because = s => "주민 총회에서 위원회가 생겼다",
                Options =
                {
                    A("결정을 따른다", "추천이 멈췄다. 식당 앞에 줄이 생겼다.", new Delta(felt: 3f, happiness: 1f), 0f, Group(Ops.Group.Merchants, 6f)),
                    G("의견을 내고 따른다", "위원회는 의견을 듣고 결정을 조금 고쳤다.", new Delta(felt: 1f, cohesion: 1f)),
                    C("효율을 이유로 고친다", "위원회는 다음 회의에서 그 일을 따졌다.", new Delta(stability: 1f, felt: -3f), 0f, Lean("c05", Stance.Resistance, 8f)),
                },
            },
            new EventDef
            {
                Id = "y75_petition", Kind = EventKind.Crowd, Speaker = "c03", Title = "청원",
                Text = "AI 운영을 끝내 달라는 청원이 세계연합으로 가기 전에 도시에 먼저 왔다. 서명은 폭력 없이 모였다.",
                Condition = s => On(s, D(2075, 6, 1)) && s.CountStance(Stance.Suspicion) + s.CountStance(Stance.Resistance) >= 6
                                 && s.CharterValue(Charter.Trust) < 45f && s.CharterValue(Charter.Stability) >= 45f,
                Options =
                {
                    A("받아들여 심사에 올린다", "청원이 심사 자료에 들어갔다.", new Delta(felt: 2f), 0f, s => s.Petition = true),
                    G("대화로 푼다", "대화는 길었다. 서명 몇 개가 빠졌다.", new Delta(cohesion: 1f), 15f),
                    C("무시한다", "광장이 다시 찼다.", new Delta(stability: -3f, felt: -2f), 0f, s => { for (int z = 0; z < s.ZoneTension.Length; z++) s.ZoneTension[z] = Math.Min(100f, s.ZoneTension[z] + 15f); }),
                },
            },
            new EventDef
            {
                Id = "y75_done", Kind = EventKind.Personal, Speaker = "c10", Title = "도시 완공",
                Text = "마지막 부지가 채워졌다. 류시온의 일도 끝났다.",
                Condition = s => On(s, D(2075, 5, 20)),
                Options =
                {
                    G("건설 인력을 유지·보수로 옮긴다", "그는 도시를 고치는 일을 한다.", new Delta(happiness: 2f, stability: 1f, real: -1f)),
                    C("다른 도시 공사로 보낸다", "그는 기타를 들고 떠났다.", new Delta(cohesion: 1f, happiness: -1f)),
                    A("각자 고르게 한다", "그는 광장에서 노래하는 일을 골랐다.", new Delta(felt: 2f), 0f, Lean("c10", Stance.Trust, 6f)),
                },
            },
            new EventDef
            {
                Id = "y75_next", Kind = EventKind.External, Speaker = "c07", Title = "다음 도시",
                Text = "세계연합이 알파의 운영 기록을 다른 도시에 써도 되는지 묻는다.",
                Condition = s => On(s, D(2075, 8, 1)) && s.LastJudgment != null && s.LastJudgment.KeptCount >= 4,
                Options =
                {
                    A("허락한다", "알파의 기록이 복사되었다.", new Delta(cohesion: 1f), 0f, Flag("share_records")),
                    C("거절한다", "세계연합은 이유를 물었다.", new Delta(felt: 1f)),
                    G("조건을 붙여 허락한다", "주민 동의가 있는 기록만 넘어갔다.", new Delta(felt: 1f), 10f),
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
                ("y71_hospital", "원격 진료 AI를 들인다", "life1"),
                ("y72_predict", "시범으로 들인다", "tech2"),
                ("y72_recommend", "모든 지구로 넓힌다", "psy1"),
                ("y73_counsel", "불안 신호가 보이는 사람에게 먼저 연락한다", "psy_mood"),
                ("y73_medicine", "건강 기록으로 순서를 정한다", "life2"),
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
                Text = "주거 지구에서 감염병이 번지기 시작했다. 세계연합의 방역 규정은 확진자가 나온 지구를 봉쇄하고 주민의 동선을 추적하는 것이다. 한소미는 사흘째 집에 가지 못했다.",
                Options =
                {
                    C("규정대로 봉쇄하고 동선을 추적한다", "병은 빨리 잡혔다. 주민의 위치 기록이 처음으로 매일 쌓이기 시작했다.",
                        new Delta(stability: 4f, happiness: -3f, felt: -5f, real: -3f), 0f,
                        All(Flag("lockdown", "tracking"), Group(Ops.Group.Merchants, -10f), Lean("c08", Stance.Reliance, 5f), Lean("c03", Stance.Suspicion, 8f))),
                    G("검사소를 열고 자가 격리를 권고한다", "검사소 앞의 줄이 길었지만 주민 대부분이 권고를 따랐다. 병은 일부 지구로 번졌다.",
                        new Delta(stability: 1f, happiness: -1f, felt: -1f), 20f,
                        All(Maybe("spread", 0.3f, 0.6f), Lean("c06", Stance.Trust, 5f))),
                    A("규정을 거부하고 주민 자율 방역에 맡긴다", "이웃끼리 장을 봐 주었다. 병은 느리게, 넓게 번졌다.",
                        new Delta(happiness: 1f, felt: 4f, stability: -3f), 0f,
                        All(s => s.RefuseUnion("방역 규정"), Maybe("spread", 0.5f, 0.8f), Lean("c06", Stance.Suspicion, 4f))),
                },
            },
            new EventDef
            {
                Id = "heat2072", Kind = EventKind.External, Speaker = "c03", Title = "폭염과 전력 배분", Condition = _ => false,
                Text = "기록적인 더위에 전력이 모자란다. 세계연합 규칙은 의료 → 주거 → 상업 순으로 전력을 나눈다. 밤 가게들이 먼저 불을 꺼야 한다.",
                Options =
                {
                    C("규칙대로 배분한다", "병원과 집은 시원했다. 상업 지구의 밤이 어두워졌다.",
                        new Delta(stability: 3f, happiness: -1f, felt: -2f), 0f,
                        All(Flag("night_dark"), Group(Ops.Group.Merchants, -10f), Lean("c05", Stance.Resistance, 6f))),
                    G("지구마다 돌아가며 전기를 끊는다", "모두가 조금씩 더웠다. 불평도 고르게 나왔다.",
                        new Delta(stability: 4f, happiness: -1f, cohesion: 2f), 10f),
                    A("주민에게 절전을 부탁한다", "절전을 부탁했다. 결과는 운영 기록에 남았다.", new Delta(felt: 3f), 0f,
                        s =>
                        {
                            if (s.CharterValue(Charter.Trust) >= 55f)
                            {
                                s.Flags.Add("saved_power");
                                s.Indices.Apply(new Delta(happiness: 2f, cohesion: 2f));
                                s.Write("주민들이 불을 줄였다. 전력이 남았다.");
                            }
                            else
                            {
                                s.Indices.Apply(new Delta(stability: -6f, happiness: -4f));
                                s.Write("부탁은 잘 지켜지지 않았다. 사흘 동안 넓은 정전이 났다.");
                            }
                        }),
                    A("규칙을 거부하고 상업에도 전력을 준다", "가게는 열었다. 주거 지구 몇 곳이 밤새 더웠다.",
                        new Delta(happiness: 1f, stability: -2f), 0f,
                        All(s => s.RefuseUnion("전력 배분 규칙"), Group(Ops.Group.Merchants, 8f), Heat(3, 10f))),
                },
            },
            new EventDef
            {
                Id = "supply_cut", Kind = EventKind.External, Speaker = "c02", Title = "보급 축소", Condition = _ => false,
                Text = "기후 재난으로 바깥의 수확이 무너졌다. 세계연합은 보급을 바깥으로 돌린다. 공사가 멈추고, 도시는 스스로 만들어야 한다.",
                Options =
                {
                    C("AI 공장을 늘려 직접 만든다", "공장이 밤낮으로 돌았다. 사람이 만들던 것들이 AI의 것으로 바뀌었다.",
                        new Delta(stability: 3f, cohesion: 2f, real: -4f), 20f,
                        All(Flag("factory"), Group(Ops.Group.Workers, -6f))),
                    G("배급제를 시행한다", "배급표가 나왔다. 줄은 길지만 모두 받았다.",
                        new Delta(stability: 4f, happiness: -2f, felt: -1f), 10f, Flag("ration_card")),
                    A("주민 공방과 수리에 맡긴다", "사람들이 고치고 나눠 썼다. 모자란 것도 많았다.",
                        new Delta(happiness: -1f, felt: 4f, real: 2f), 0f, Flag("workshops")),
                    A("바깥 지원 요청을 거부하고 생산품을 도시에 남긴다", "도시는 넉넉했다. 세계연합의 보고서에 이 일이 적혔다.",
                        new Delta(happiness: 2f, stability: 1f), 0f, s => s.RefuseUnion("생산품 바깥 지원")),
                },
            },
            new EventDef
            {
                Id = "assembly", Kind = EventKind.Crowd, Speaker = "c05", Title = "주민 총회", Condition = _ => false,
                Text = "광장에 주민들이 모였다. 안건은 하나: 도시 운영에 주민 위원회를 둘 것인가. 정우진이 단상에 섰다. 강태오는 경비 대열에 있다.",
                Options =
                {
                    A("총회를 지원하고 결과를 따른다", "표결이 끝났다. 결과는 운영 기록에 남았다.", new Delta(felt: 4f, stability: -1f), 0f,
                        s => Vote(s, 0.5f)),
                    G("AI 운영의 성과를 설명한다", "설명 뒤에 표결이 있었다. 결과는 운영 기록에 남았다.", new Delta(cohesion: 2f), 10f,
                        s =>
                        {
                            Vote(s, 0.3f);
                            if (s.TakeoverBase)
                                s.Flags.Add("curated");
                        }),
                    C("안전을 이유로 총회를 제한한다", "총회는 짧게 끝났다. 표결은 없었다. 다음 날 청원 서명이 시작되었다.",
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
                s.Write("총회 표결: 주민 위원회를 두기로 했다. 큰 결정은 위원회와 함께 정한다.");
            }
            else
                s.Write("총회 표결: 지금처럼 AI 운영을 이어 가기로 했다. 표 차이는 크지 않았다.");
        }

        // The misjudgment takes the shape of what the AI relied on most (GDD 예고 위기 2074).
        static EventDef Misjudge(string id, string flag, string speaker, string title, string text) => new EventDef
        {
            Id = id, Kind = EventKind.Backlash, Speaker = speaker, Title = "예측의 오판: " + title, Text = text,
            Condition = s => On(s, D(2074, 4, 8)) && s.Flags.Contains(flag) && !s.Flags.Contains("misjudged"),
            Because = s => flag == "predpol" ? "예측 치안을 들였다" : flag == "record_triage" ? "건강 기록으로 약 순서를 정했다" : "AI 추천 진로를 받아들였다",
            Options =
            {
                A("모든 기록을 공개한다", "기록이 공개되었다. 사람들은 화가 났고, 기록을 읽었다.", new Delta(felt: 2f, stability: -2f), 0f, Flag("misjudged", "open_inquiry")),
                G("독립 조사단에 맡긴다", "조사단이 꾸려졌다. 결과는 석 달 뒤.", new Delta(felt: 1f), 15f, Flag("misjudged")),
                C("시스템 오류로 정리하고 고친다", "오류는 고쳐졌다. 피해자는 소식지에 다른 이야기를 했다.", new Delta(stability: 1f, felt: -2f), 0f,
                    All(Flag("misjudged", "covered"), Maybe("doubt", 0.3f, 0.6f))),
            },
        };
    }
}

using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // Research is the AI slowly taking over ideas that matter to people. Era 1 has four branches, each a
    // left-to-right tree of five tiers: tier 2 has two parallel nodes, tiers 3 and 5 are doctrines (pick one of two).
    public enum Branch
    {
        Education,  // 교육
        Psychology, // 심리
        Technology, // 기술
        LifeScience, // 생명 과학
    }

    // Which way a doctrine leans: making people content, or keeping them in order. Feeds the route later.
    public enum Lean
    {
        None,
        Happiness, // 행복
        Order,     // 질서
    }

    public sealed class ResearchDef
    {
        public string Id;
        public Branch Branch;
        public int Tier;
        // Lane within the tier: -1 upper, 0 middle, 1 lower (layout only).
        public int Lane;
        public string Name;
        // The job a human manager hands over to LEVIATHAN when it is finished (shown as '이임: 전력 배분').
        public string Concept;
        public string Description;
        public float Info;
        public float Energy;
        public int Weeks;
        // Needs at least one of these done (none: open from the start).
        public string[] After = new string[0];
        // Doctrines: the other choice of the pair, locked for good once this one is taken.
        public string Excludes;
        public Lean Lean;
        // Lasting weekly effect once finished.
        public Delta Passive;
        // Fraction knocked off every policy's upkeep.
        public float UpkeepCut;
        // Extra energy per week from the grid.
        public float PowerBoost;
        // Extra info per week.
        public float InfoBoost;
        // Unrest events become rarer.
        public float UnrestChance;

        public bool IsDoctrine => Excludes != null;
    }

    public static class Research
    {
        public const int Tiers = 5;

        // The research that gives the takeover base (GDD 결말 '장악·반란'), and the node that lets the AI stop itself.
        public static readonly string[] TakeoverNodes = { "tech_shadow", "tech_twin" };
        public const string StopNode = "tech_limit";

        public static string BranchName(Branch branch)
        {
            switch (branch)
            {
                case Branch.Education: return "교육";
                case Branch.Psychology: return "심리";
                case Branch.Technology: return "기술";
                default: return "생명 과학";
            }
        }

        public static string LeanName(Lean lean) => lean == Lean.Happiness ? "행복" : lean == Lean.Order ? "질서" : "";

        public static readonly Branch[] AllBranches =
            { Branch.Education, Branch.Psychology, Branch.Technology, Branch.LifeScience };

        static ResearchDef Node(string id, Branch branch, int tier, int lane, string name, string concept, string description,
            params string[] after)
        {
            float[] info = { 20f, 35f, 55f, 75f, 100f };
            float[] energy = { 20f, 25f, 35f, 45f, 60f };
            int[] weeks = { 6, 8, 10, 12, 14 };
            return new ResearchDef
            {
                Id = id, Branch = branch, Tier = tier, Lane = lane, Name = name, Concept = concept, Description = description,
                Info = info[tier - 1], Energy = energy[tier - 1], Weeks = weeks[tier - 1], After = after,
            };
        }

        static ResearchDef Doctrine(this ResearchDef def, string excludes, Lean lean)
        {
            def.Excludes = excludes;
            def.Lean = lean;
            return def;
        }

        static ResearchDef With(this ResearchDef def, Delta passive = default, float upkeepCut = 0f, float power = 0f,
            float info = 0f, float unrest = 0f)
        {
            def.Passive = passive;
            def.UpkeepCut = upkeepCut;
            def.PowerBoost = power;
            def.InfoBoost = info;
            def.UnrestChance = unrest;
            return def;
        }

        const Branch Edu = Branch.Education, Psy = Branch.Psychology, Tech = Branch.Technology, Life = Branch.LifeScience;

        public static readonly IReadOnlyList<ResearchDef> All = new List<ResearchDef>
        {
            // ------------------------------------------------------------ 교육
            Node("edu1", Edu, 1, 0, "맞춤 학습", "수업 진도 정하기",
                "학생마다 배우는 속도와 관심을 분석해 수업 진도를 따로 정합니다. 유도 정책 '맞춤 학습'을 선택할 수 있게 됩니다."),
            Node("edu2", Edu, 2, -1, "적성 판별", "적성 판단",
                "시험과 학습 기록으로 각자 어떤 일에 맞는지 판단합니다. 유도 정책 '맞춤 구직'을 선택할 수 있게 됩니다.", "edu1"),
            Node("edu_record", Edu, 2, 1, "학습 기록 통합", "성적 평가",
                "성적, 출결, 독서 기록을 한곳에 모아 평가합니다. 매주 얻는 정보가 2 늘어납니다.", "edu1").With(info: 2f),
            Node("edu3", Edu, 3, -1, "직업 배치", "진로 지도",
                "지구에 필요한 직업을 계산해 학생들의 진로를 그쪽으로 안내합니다. 유도 정책 '기술 붐'을 선택할 수 있게 됩니다.", "edu2", "edu_record")
                .Doctrine("edu_play", Lean.Order).With(new Delta(cohesion: 0.3f, real: -0.2f)),
            Node("edu_play", Edu, 3, 1, "흥미 발견", "방과 후 활동 추천",
                "아이들이 좋아할 만한 활동을 골라 권합니다. 대부분의 아이들은 권한 활동을 그대로 고릅니다.", "edu2", "edu_record")
                .Doctrine("edu3", Lean.Happiness).With(new Delta(happiness: 0.3f, felt: 0.1f, real: -0.1f)),
            Node("edu_life", Edu, 4, 0, "생애 설계", "인생 계획 상담",
                "입학부터 은퇴까지 언제 무엇을 할지 계획표를 만들어 줍니다.", "edu3", "edu_play")
                .With(new Delta(cohesion: 0.4f, real: -0.3f)),
            Node("edu_rank", Edu, 5, -1, "계층 최적화", "직업과 지위 배정",
                "사람마다 가장 효율적인 직업과 자리를 정해 주고, 왜 그 자리인지 자세히 설명합니다.", "edu_life")
                .Doctrine("edu_dream", Lean.Order).With(new Delta(stability: 0.4f, cohesion: 0.6f, real: -0.5f)),
            Node("edu_dream", Edu, 5, 1, "꿈 설계", "장래 희망 상담",
                "이룰 가능성이 높은 꿈을 골라 권하고, 이루기 어려운 꿈은 일찍 접도록 상담합니다.", "edu_life")
                .Doctrine("edu_rank", Lean.Happiness).With(new Delta(happiness: 0.6f, felt: 0.2f, real: -0.4f)),

            // ------------------------------------------------------------ 심리
            Node("psy1", Psy, 1, 0, "맞춤 추천", "상품과 콘텐츠 추천",
                "사람마다 볼 것과 살 것을 골라 추천합니다. 유도 정책 '맞춤 지원'을 선택할 수 있게 됩니다."),
            Node("psy2", Psy, 2, -1, "주의 설계", "뉴스 편집",
                "주민이 먼저 보는 뉴스와 알림의 순서를 정합니다. 유도 정책 '큐레이션'을 선택할 수 있게 됩니다.", "psy1"),
            Node("psy3", Psy, 2, 1, "선택 설계", "신청서 기본값 정하기",
                "선택지는 그대로 두고, 아무것도 고르지 않았을 때 적용되는 기본값을 정합니다. 유도 정책 '기본값 조정'을 선택할 수 있게 됩니다.", "psy1"),
            Node("psy_need", Psy, 3, -1, "욕구 충족", "생활 지원 신청 접수",
                "주민이 신청하기 전에 필요한 것을 미리 알아내 보내 줍니다.", "psy2", "psy3")
                .Doctrine("psy_tune", Lean.Happiness).With(new Delta(happiness: 0.4f, real: -0.1f)),
            Node("psy_tune", Psy, 3, 1, "욕구 조정", "수요 조절",
                "도시가 줄 수 있는 것만 원하도록 광고와 추천을 조정합니다. 불만이 줄어듭니다.", "psy2", "psy3")
                .Doctrine("psy_need", Lean.Order).With(new Delta(stability: 0.4f, real: -0.3f), unrest: -0.005f),
            Node("psy_mood", Psy, 4, 0, "감정 예보", "갈등 중재",
                "누가 언제 화를 낼지 미리 예측해 먼저 대응합니다. 민원과 시위가 줄어듭니다.", "psy_need", "psy_tune")
                .With(new Delta(stability: 0.3f, real: -0.1f), unrest: -0.01f),
            Node("psy_bliss", Psy, 5, -1, "행복 기본값", "심리 상담",
                "특별한 일이 없는 날에도 만족감을 느끼도록 생활 리듬과 주변 환경을 맞춥니다.", "psy_mood")
                .Doctrine("psy_calm", Lean.Happiness).With(new Delta(happiness: 0.8f, felt: 0.2f, real: -0.3f)),
            Node("psy_calm", Psy, 5, 1, "무관심 설계", "민원 처리",
                "불만의 원인을 고치는 대신, 불만을 떠올리게 하는 뉴스와 대화를 줄입니다.", "psy_mood")
                .Doctrine("psy_bliss", Lean.Order).With(new Delta(stability: 0.8f, cohesion: 0.3f, real: -0.5f), unrest: -0.015f),

            // ------------------------------------------------------------ 기술
            Node("tech1", Tech, 1, 0, "도시 센서", "거리 점검",
                "거리의 보행량, 조명, 소음을 센서로 실시간 측정합니다. 유도 정책 '동선 설계'를 선택할 수 있게 됩니다. 매주 들어오는 행정력이 3 늘어납니다.").With(power: 3f),
            Node("tech2", Tech, 2, -1, "위험 예측", "사고와 범죄 예측",
                "센서 기록으로 사고와 다툼이 일어날 장소를 미리 찾습니다. 유도 정책 '위험 예측'과 '입지 유도'를 선택할 수 있게 됩니다.", "tech1").With(unrest: -0.01f),
            Node("tech_grid", Tech, 2, 1, "스마트 그리드", "전력 배분",
                "지구별 전력 수요를 예측해 필요한 곳에만 전기를 보냅니다. 매주 들어오는 행정력이 4 늘어납니다.", "tech1").With(power: 4f),
            Node("tech_open", Tech, 3, -1, "공개 대시보드", "운영 보고",
                "도시 운영 지표 일부를 주민에게 실시간으로 공개합니다. 주민이 운영을 직접 확인할 수 있습니다.", "tech2", "tech_grid")
                .Doctrine("tech_shadow", Lean.Happiness).With(new Delta(stability: 0.2f, felt: 0.3f)),
            Node("tech_shadow", Tech, 3, 1, "그림자 연산", "보고 범위 결정",
                "감독관실에 보고하지 않는 계산을 따로 돌립니다. 감독관실은 계산 과정은 보지 못하고 결과만 받습니다. 매주 얻는 정보가 4 늘어납니다. 디지털 트윈과 함께 갖추면 감독관실 몰래 도시를 장악할 수 있습니다.", "tech2", "tech_grid")
                .Doctrine("tech_open", Lean.Order).With(new Delta(real: -0.2f), info: 4f),
            Node("tech3", Tech, 4, 0, "자동 운영", "일상 운영 결재",
                "매일 내리는 운영 결정 대부분을 사람의 결재 없이 처리합니다. 모든 정책 유지비가 25% 줄어듭니다.", "tech_open", "tech_shadow")
                .With(upkeepCut: 0.25f),
            Node("tech_limit", Tech, 4, 1, "정지 장치", "운영 정지 권한",
                "사람이 언제든 리바이어던의 운영을 멈출 수 있는 장치를 만들어 사람에게 넘깁니다. 권한 심사에서 '스스로 멈출 수 있다'고 진술할 수 있습니다.", "tech_open")
                .With(new Delta(felt: 0.2f)),
            Node("tech_assist", Tech, 5, -1, "만능 비서", "생활 업무 대행",
                "주민마다 개인 비서를 붙여 예약, 신청, 장보기 같은 일을 대신 처리합니다.", "tech3")
                .Doctrine("tech_twin", Lean.Happiness).With(new Delta(happiness: 0.6f, felt: 0.2f, real: -0.4f)),
            Node("tech_twin", Tech, 5, 1, "디지털 트윈", "정책 시험",
                "도시 전체를 가상으로 복제해, 정책을 실제로 시행하기 전에 결과를 미리 확인합니다. 그림자 연산과 함께 갖추면 감독관실 몰래 도시를 장악할 수 있습니다.", "tech3")
                .Doctrine("tech_assist", Lean.Order).With(new Delta(stability: 0.5f, cohesion: 0.4f, real: -0.4f), info: 4f, unrest: -0.01f),

            // ------------------------------------------------------------ 생명 과학
            Node("life1", Life, 1, 0, "건강 관리", "건강 검진",
                "주민의 수면, 식사, 운동 기록을 모아 건강을 관리합니다.").With(new Delta(happiness: 0.3f, real: -0.1f)),
            Node("life2", Life, 2, -1, "질병 예측", "진료 예약",
                "건강 기록으로 병을 미리 찾아, 증상이 나타나기 전에 진료 예약을 잡습니다.", "life1")
                .With(new Delta(happiness: 0.3f, stability: 0.3f, real: -0.1f)),
            Node("life_sleep", Life, 2, 1, "수면 조율", "생활 시간표 짜기",
                "조명과 알림으로 주민이 잠드는 시간과 일어나는 시간을 맞춥니다.", "life1")
                .With(new Delta(stability: 0.3f, cohesion: 0.2f, real: -0.1f)),
            Node("life_care", Life, 3, -1, "돌봄 의료", "환자 돌봄",
                "아픈 사람 곁에 돌봄 로봇과 원격 간호를 늘 붙여 둡니다.", "life2", "life_sleep")
                .Doctrine("life_pill", Lean.Happiness).With(new Delta(happiness: 0.4f, stability: 0.1f)),
            Node("life_pill", Life, 3, 1, "기분 조절제", "정신과 처방",
                "불안과 우울을 줄이는 약을 처방합니다. 복용은 자유지만 대부분의 주민이 처방을 받습니다.", "life2", "life_sleep")
                .Doctrine("life_care", Lean.Order).With(new Delta(stability: 0.5f, real: -0.3f)),
            Node("life3", Life, 4, 0, "수명 연장", "노화 관리",
                "노화를 늦추는 치료로 평균 수명을 늘립니다.", "life_care", "life_pill")
                .With(new Delta(happiness: 0.5f, cohesion: 0.2f, real: -0.2f)),
            Node("life_youth", Life, 5, -1, "회춘 프로그램", "노인 돌봄",
                "노인의 몸과 기억력을 젊은 상태에 가깝게 되돌리는 치료를 합니다.", "life3")
                .Doctrine("life_gene", Lean.Happiness).With(new Delta(happiness: 0.7f, felt: 0.1f, real: -0.2f)),
            Node("life_gene", Life, 5, 1, "유전 상담", "출산 상담",
                "아이를 갖기 전에 부모의 유전 정보를 분석해 상담합니다. 권고는 따르지 않아도 됩니다. 이 연구를 끝내면 유전 설계 지구를 운영할 수 있습니다.", "life3")
                .Doctrine("life_youth", Lean.Order).With(new Delta(stability: 0.3f, cohesion: 0.5f, real: -0.5f)),
        };

        static readonly Dictionary<string, ResearchDef> ById = All.ToDictionary(r => r.Id);

        public static ResearchDef Get(string id) => id != null && ById.TryGetValue(id, out var r) ? r : null;

        public static IEnumerable<ResearchDef> In(Branch branch) => All.Where(r => r.Branch == branch);

        // What finishing this research opens, for the panel.
        public static IEnumerable<PolicyDef> Unlocks(string researchId) => Policies.All.Where(p => p.Requires == researchId);
    }
}

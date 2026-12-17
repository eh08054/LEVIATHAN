using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    public enum Field
    {
        Security,      // 치안
        Law,           // 법률
        Welfare,       // 복지
        Labor,         // 노동
        Education,     // 교육
        Media,         // 정보·미디어
        CityCare,      // 도시 관리
        Construction,  // 건설
        Science,       // 과학
    }

    // 통제: people see it (costs felt autonomy). 유도: they don't (costs only real autonomy).
    public enum PolicyKind
    {
        Control,
        Guide,
    }

    public sealed class PolicyDef
    {
        public string Id;
        public Field Field;
        public PolicyKind Kind;
        public string Name;
        public string Description;
        // Weekly effect at intensity 1; intensity multiplies it.
        public Delta Weekly;
        // Energy per week at intensity 1.
        public float Upkeep;
        // Research that unlocks it; null = available from the start.
        public string Requires;
        // Research speed bonus per intensity (science policies).
        public float ResearchSpeed;
        // Change in the daily chance of unrest events per intensity (negative = calmer).
        public float UnrestChance;
    }

    public static class Policies
    {
        public const int MaxIntensity = 3;

        public static string FieldName(Field field)
        {
            switch (field)
            {
                case Field.Security: return "치안";
                case Field.Law: return "법률";
                case Field.Welfare: return "복지";
                case Field.Labor: return "노동";
                case Field.Education: return "교육";
                case Field.Media: return "정보·미디어";
                case Field.CityCare: return "도시 관리";
                case Field.Construction: return "건설";
                default: return "과학";
            }
        }

        public static string KindName(PolicyKind kind) => kind == PolicyKind.Control ? "통제" : "유도";

        public static readonly Field[] AllFields =
        {
            Field.Security, Field.Law, Field.Welfare, Field.Labor, Field.Education,
            Field.Media, Field.CityCare, Field.Construction, Field.Science,
        };

        public static readonly IReadOnlyList<PolicyDef> All = new List<PolicyDef>
        {
            // ----- 통제 -----
            new PolicyDef
            {
                Id = "patrol", Field = Field.Security, Kind = PolicyKind.Control, Name = "순찰 강화",
                Description = "경찰 순찰과 감시 카메라를 늘립니다. 거리는 조용해지지만, 주민들은 자신이 감시받고 있다는 것을 알게 됩니다.",
                Weekly = new Delta(happiness: -0.2f, stability: 0.9f, felt: -0.5f, real: -0.2f), Upkeep = 3f,
                UnrestChance = -0.008f,
            },
            new PolicyDef
            {
                Id = "assembly", Field = Field.Law, Kind = PolicyKind.Control, Name = "집회 신고제",
                Description = "모든 집회를 사흘 전에 신고하게 합니다. 시위는 줄어들지만, 시위로 드러나지 못한 불만은 다른 방식으로 쌓입니다.",
                Weekly = new Delta(stability: 0.6f, felt: -0.4f, real: -0.2f), Upkeep = 2f, UnrestChance = -0.012f,
            },
            new PolicyDef
            {
                Id = "ration", Field = Field.Welfare, Kind = PolicyKind.Control, Name = "배급제",
                Description = "식료품과 생필품을 가구마다 정해진 양만큼 배급합니다. 굶는 사람은 없어지지만, 주민들이 원하는 물건을 고를 수 없게 됩니다.",
                Weekly = new Delta(happiness: 0.7f, stability: 0.2f, cohesion: 0.2f, felt: -0.3f, real: -0.2f), Upkeep = 4f,
            },
            new PolicyDef
            {
                Id = "jobs", Field = Field.Labor, Kind = PolicyKind.Control, Name = "일자리 배정",
                Description = "일자리를 찾는 주민에게 공공 일자리를 배정합니다. 배정된 일자리를 거절하면 지원이 끊깁니다.",
                Weekly = new Delta(happiness: 0.2f, cohesion: 0.7f, felt: -0.4f, real: -0.3f), Upkeep = 3f,
            },
            new PolicyDef
            {
                Id = "curriculum", Field = Field.Education, Kind = PolicyKind.Control, Name = "의무 교육",
                Description = "리바이어던이 도시 공통 교육 과정을 정하고, 모든 학교와 직업 훈련원이 그 과정에 따라 가르칩니다. 학생들이 배우는 내용은 고르게 되지만, 학교마다 다르게 가르칠 수는 없습니다.",
                Weekly = new Delta(stability: 0.2f, cohesion: 0.6f, felt: -0.4f, real: -0.3f), Upkeep = 3f,
            },
            new PolicyDef
            {
                Id = "press", Field = Field.Media, Kind = PolicyKind.Control, Name = "보도 지침",
                Description = "도시의 소식이 리바이어던의 공지를 거쳐서만 나가게 합니다. 기자들은 모두 같은 문장을 받아 적게 됩니다.",
                Weekly = new Delta(stability: 0.6f, cohesion: 0.3f, felt: -0.5f, real: -0.3f), Upkeep = 2f,
                UnrestChance = -0.006f,
            },
            new PolicyDef
            {
                Id = "hours", Field = Field.CityCare, Kind = PolicyKind.Control, Name = "영업 시간 규제",
                Description = "가게와 시설의 영업 시간을 도시의 일정에 맞춥니다. 밤 10시가 되면 거리의 불이 꺼집니다.",
                Weekly = new Delta(happiness: -0.2f, cohesion: 0.7f, felt: -0.4f, real: -0.2f), Upkeep = 2f,
            },
            new PolicyDef
            {
                Id = "redevelop", Field = Field.Construction, Kind = PolicyKind.Control, Name = "블록 재배치",
                Description = "도시 계획에 맞지 않는 블록을 지정해서 비우고 다시 짓습니다. 도시의 배치는 나아지지만, 그곳에 살던 주민과 가게는 다른 블록으로 옮겨야 합니다.",
                Weekly = new Delta(happiness: 0.2f, stability: -0.2f, cohesion: 0.6f, felt: -0.4f, real: -0.2f), Upkeep = 4f,
            },
            new PolicyDef
            {
                Id = "assign_research", Field = Field.Science, Kind = PolicyKind.Control, Name = "연구 지정",
                Description = "연구소의 연구 과제를 리바이어던이 정합니다. 연구는 빨라지지만, 연구자들은 정해 준 과제만 하게 됩니다.",
                Weekly = new Delta(felt: -0.2f, real: -0.2f), Upkeep = 3f, ResearchSpeed = 0.25f,
            },

            // ----- 유도 -----
            new PolicyDef
            {
                Id = "risk", Field = Field.Security, Kind = PolicyKind.Guide, Name = "위험 예측",
                Description = "사고와 갈등이 일어날 곳을 미리 계산해서, 주민들이 모르게 조명과 차량 배치, 순찰 경로를 옮깁니다.",
                Weekly = new Delta(stability: 0.8f, real: -0.4f), Upkeep = 2f, Requires = "tech2", UnrestChance = -0.01f,
            },
            new PolicyDef
            {
                Id = "defaults", Field = Field.Law, Kind = PolicyKind.Guide, Name = "기본값 조정",
                Description = "약관과 신청서, 앱의 기본 선택 항목을 바꿉니다. 대부분의 주민은 기본 선택을 바꾸지 않고 그대로 둡니다.",
                Weekly = new Delta(stability: 0.2f, cohesion: 0.7f, real: -0.6f), Upkeep = 1f, Requires = "psy3",
            },
            new PolicyDef
            {
                Id = "support", Field = Field.Welfare, Kind = PolicyKind.Guide, Name = "맞춤 지원",
                Description = "리바이어던이 도움이 필요해 보이는 주민을 찾아서, 주민이 신청하기 전에 필요한 지원을 먼저 추천합니다.",
                Weekly = new Delta(happiness: 0.8f, stability: 0.2f, real: -0.4f), Upkeep = 2f, Requires = "psy1",
            },
            new PolicyDef
            {
                Id = "jobmatch", Field = Field.Labor, Kind = PolicyKind.Guide, Name = "맞춤 구직",
                Description = "주민의 적성에 맞으면서 도시에도 필요한 일자리를 골라 알림으로 보냅니다. 알림을 받은 주민들은 대부분 자기에게 꼭 맞는 일을 스스로 찾았다고 생각합니다.",
                Weekly = new Delta(happiness: 0.3f, cohesion: 0.6f, real: -0.4f), Upkeep = 1f, Requires = "edu2",
            },
            new PolicyDef
            {
                Id = "learning", Field = Field.Education, Kind = PolicyKind.Guide, Name = "맞춤 학습",
                Description = "학생마다 다른 학습 경로를 추천합니다. 추천하는 경로는 모두 도시에 필요한 분야로 이어집니다.",
                Weekly = new Delta(happiness: 0.2f, cohesion: 0.6f, real: -0.4f), Upkeep = 1f, Requires = "edu1",
            },
            new PolicyDef
            {
                Id = "curation", Field = Field.Media, Kind = PolicyKind.Guide, Name = "큐레이션",
                Description = "피드와 추천 목록의 순서를 조정합니다. 어떤 글도 숨기지 않고, 글이 보이는 순서만 바꿉니다.",
                Weekly = new Delta(happiness: 0.3f, stability: 0.7f, real: -0.6f), Upkeep = 1f, Requires = "psy2",
                UnrestChance = -0.008f,
            },
            new PolicyDef
            {
                Id = "flow", Field = Field.CityCare, Kind = PolicyKind.Guide, Name = "동선 설계",
                Description = "조명과 벤치, 횡단보도의 위치를 옮겨서 사람들이 걷는 길을 바꿉니다. 주민들은 리바이어던이 정한 길로 걷고 있다는 것을 알아채지 못합니다.",
                Weekly = new Delta(happiness: 0.2f, cohesion: 0.6f, real: -0.4f), Upkeep = 1f, Requires = "tech1",
            },
            new PolicyDef
            {
                Id = "siting", Field = Field.Construction, Kind = PolicyKind.Guide, Name = "입지 유도",
                Description = "교통 연결과 상가 사용료 감면을 이용해서, 리바이어던이 원하는 곳에 사람과 가게가 모이게 합니다.",
                Weekly = new Delta(happiness: 0.3f, cohesion: 0.5f, real: -0.4f), Upkeep = 1f, Requires = "tech2",
            },
            new PolicyDef
            {
                Id = "boom", Field = Field.Science, Kind = PolicyKind.Guide, Name = "기술 붐",
                Description = "리바이어던이 고른 기술 분야를 앞으로 유망한 분야로 홍보합니다. 그 분야로 지원자와 투자가 몰리고, 연구가 빨라집니다.",
                Weekly = new Delta(happiness: 0.1f, real: -0.3f), Upkeep = 1f, Requires = "edu3", ResearchSpeed = 0.2f,
            },
        };

        static readonly Dictionary<string, PolicyDef> ById = All.ToDictionary(p => p.Id);

        public static PolicyDef Get(string id) => ById.TryGetValue(id, out var p) ? p : null;
    }
}

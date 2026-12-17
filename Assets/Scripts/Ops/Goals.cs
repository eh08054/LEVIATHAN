using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // Who asks. There is no AI above Leviathan (GDD 2026-12-08): every goal comes from the World Union.
    public enum GoalSource
    {
        City, // 세계연합
    }

    // The yearly judgment is the charter (OpsCharter.JudgeYear); goals are the quarterly directives only.
    public enum GoalKind
    {
        Directive, // 분기 지시: picked from an offer, due at the quarter's end
    }

    // Reach: done the moment it holds (checked weekly). Hold: judged once, at the deadline.
    public enum GoalCheck
    {
        Reach,
        Hold,
    }

    public struct GoalProgress
    {
        public float Value, Target;
        public bool Met;
        public string Text;

        public float Ratio => Target == 0f ? (Met ? 1f : 0f) : Math.Max(0f, Math.Min(1f, Value / Target));
    }

    public sealed class GoalDef
    {
        public string Id;
        public GoalSource Source;
        public GoalKind Kind;
        public GoalCheck Check = GoalCheck.Reach;
        public string Title;
        public string Text;          // the request, in the asker's voice
        public Func<OpsSession, ActiveGoal, GoalProgress> Progress;
        public Func<OpsSession, bool> Offerable = _ => true;
        public string RewardText;
        public Action<OpsSession> Reward;
        public string PenaltyText;
        public Action<OpsSession> Penalty;
    }

    // A goal in play, with what the session looked like when it began (for "raise X by n" goals).
    public sealed class ActiveGoal
    {
        public string Id;
        public int StartDay;
        public int DueDay;
        public Indices Start;
        public float StartPopulation;
        public float StartInfoEarned;
        public int StartCrowd;
        public int StartDone;
        public GoalDef Def => Goals.Get(Id);
    }

    public sealed class GoalResult
    {
        public string Id;
        public bool Success;
        public int Day;
        public string Note; // reward or penalty text as applied
        public GoalDef Def => Goals.Get(Id);
    }

    public static class Goals
    {
        public static string SourceName(GoalSource source) => "세계연합";

        public static readonly string[] ActNames = { "혼란", "신뢰", "의존", "균열", "결정" };

        public static readonly string[] ActQuestions =
        {
            "입주 첫해입니다. 서로 모르는 주민들이 한 도시에서 살기 시작했고, 도시의 규칙은 아직 자리 잡지 않았습니다.",
            "주민들이 리바이어던의 결정을 믿고 따를지가 정해지는 해입니다.",
            "세계연합이 보급을 줄이면서, 주민들이 리바이어던이 운영하는 시설과 배분에 기대어 살게 되는 해입니다.",
            "주민들이 리바이어던의 운영에 의문을 품기 시작하고, 총회를 열어 도시의 운영 방식을 표결하는 해입니다.",
            "시험 운영의 마지막 해입니다. 연말에 세계연합이 권한 갱신 심사를 열어, 리바이어던에게 이 도시를 계속 맡길지 정합니다.",
        };

        static GoalProgress AtLeast(float value, float target, string unit = "") =>
            new GoalProgress { Value = value, Target = target, Met = value >= target, Text = $"{value:0}{unit} / {target:0}{unit}" };

        static GoalProgress AtMost(float value, float limit, string unit = "") =>
            new GoalProgress { Value = Math.Max(0f, limit - value + 1f), Target = limit + 1f, Met = value <= limit, Text = $"{value:0}{unit} (최대 {limit:0}{unit})" };

        static float Sat(OpsSession s, Group g) => s.GroupSat[(int)g];

        public static readonly IReadOnlyList<GoalDef> All = new List<GoalDef>
        {
            // ------------------------------------------------------------ city directives
            new GoalDef
            {
                Id = "c_shops", Source = GoalSource.City, Kind = GoalKind.Directive, Title = "상가 민심",
                Text = "상인회의 항의가 세계연합 감독관실까지 올라왔습니다. 이번 분기가 끝나기 전에 상인층의 만족도를 55까지 올리십시오.",
                Progress = (s, g) => AtLeast(Sat(s, Group.Merchants), 55f),
                Offerable = s => Sat(s, Group.Merchants) < 50f,
                RewardText = "행정력 +35 · 상인층 만족도 +5",
                Reward = s =>
                {
                    s.Energy = Math.Min(s.EnergyCap, s.Energy + 35f);
                    s.GroupSat[(int)Group.Merchants] = Math.Min(100f, s.GroupSat[(int)Group.Merchants] + 5f);
                },
                PenaltyText = "예산 삭감: 행정력 -15",
                Penalty = s => s.Energy = Math.Max(0f, s.Energy - 15f),
            },
            new GoalDef
            {
                Id = "c_youth", Source = GoalSource.City, Kind = GoalKind.Directive, Title = "청년 일자리",
                Text = "일자리를 구하지 못한 청년이 늘었다는 보고가 들어왔습니다. 이번 분기가 끝나기 전에 청년층의 만족도를 55까지 올리십시오.",
                Progress = (s, g) => AtLeast(Sat(s, Group.Youth), 55f),
                Offerable = s => Sat(s, Group.Youth) < 50f,
                RewardText = "정보 +15",
                Reward = s => s.Info += 15f,
                PenaltyText = "예산 삭감: 행정력 -15",
                Penalty = s => s.Energy = Math.Max(0f, s.Energy - 15f),
            },
            new GoalDef
            {
                Id = "c_elderly", Source = GoalSource.City, Kind = GoalKind.Directive, Title = "노인 돌봄",
                Text = "노인 돌봄에 관한 민원이 쌓였습니다. 이번 분기가 끝나기 전에 노인층의 만족도를 55까지 올리십시오.",
                Progress = (s, g) => AtLeast(Sat(s, Group.Elderly), 55f),
                Offerable = s => Sat(s, Group.Elderly) < 50f,
                RewardText = "행정력 +25 · 사회 안정 +3",
                Reward = s =>
                {
                    s.Energy = Math.Min(s.EnergyCap, s.Energy + 25f);
                    s.Indices[Index.Stability] += 3f;
                },
                PenaltyText = "예산 삭감: 행정력 -15",
                Penalty = s => s.Energy = Math.Max(0f, s.Energy - 15f),
            },
            new GoalDef
            {
                Id = "c_quiet", Source = GoalSource.City, Kind = GoalKind.Directive, Check = GoalCheck.Hold, Title = "조용한 도시",
                Text = "시민들은 불만이 있을 경우 때때로 시위, 파업, 폭동 등의 집단 행동을 합니다. 이번 분기가 끝날 때까지 집단 행동이 2번 이상 일어나지 않도록 저지하십시오.",
                Progress = (s, g) => AtMost(s.EventCounts[(int)EventKind.Crowd] - g.StartCrowd, 1f, "번"),
                RewardText = "행정력 +40",
                Reward = s => s.Energy = Math.Min(s.EnergyCap, s.Energy + 40f),
                PenaltyText = "예산 삭감: 행정력 -25",
                Penalty = s => s.Energy = Math.Max(0f, s.Energy - 25f),
            },
            new GoalDef
            {
                Id = "c_power", Source = GoalSource.City, Kind = GoalKind.Directive, Title = "운영 효율",
                Text = "운영에 드는 행정력보다 들어오는 행정력이 더 많아지게 하십시오. 매주 들어오는 행정력에서 유지비를 뺀 값이 6 이상이어야 합니다.",
                Progress = (s, g) => AtLeast(s.PowerPerWeek - s.UpkeepPerWeek, 6f, "/주"),
                Offerable = s => s.PowerPerWeek - s.UpkeepPerWeek < 4f,
                RewardText = "행정력 +50 · 행정력 상한 +50",
                Reward = s =>
                {
                    s.Perks.Add("grid" + s.Perks.Count(p => p.StartsWith("grid")));
                    s.Energy = Math.Min(s.EnergyCap, s.Energy + 50f);
                },
                PenaltyText = "예산 삭감: 행정력 -15",
                Penalty = s => s.Energy = Math.Max(0f, s.Energy - 15f),
            },
            new GoalDef
            {
                Id = "c_pop", Source = GoalSource.City, Kind = GoalKind.Directive, Check = GoalCheck.Hold, Title = "인구 유지",
                Text = "도시를 떠나겠다는 신청이 늘었다는 보고가 들어왔습니다. 이번 분기 말의 인구가 지금보다 줄어서는 안 됩니다.",
                Progress = (s, g) => AtLeast(s.ManagedPopulation, g.StartPopulation, "명"),
                RewardText = "주민 만족도 +3 · 정보 +10",
                Reward = s =>
                {
                    s.Indices[Index.Happiness] += 3f;
                    s.Info += 10f;
                },
                PenaltyText = "예산 삭감: 행정력 -15",
                Penalty = s => s.Energy = Math.Max(0f, s.Energy - 15f),
            },
            new GoalDef
            {
                Id = "c_order", Source = GoalSource.City, Kind = GoalKind.Directive, Title = "치안 회복",
                Text = "밤거리가 불안하다는 여론이 있습니다. 이번 분기가 끝나기 전에 사회 안정을 지금보다 8 올리십시오.",
                Progress = (s, g) => AtLeast(s.Indices[Index.Stability] - g.Start[Index.Stability], 8f),
                Offerable = s => s.Indices[Index.Stability] < 85f,
                RewardText = "행정력 +30",
                Reward = s => s.Energy = Math.Min(s.EnergyCap, s.Energy + 30f),
                PenaltyText = "예산 삭감: 행정력 -15",
                Penalty = s => s.Energy = Math.Max(0f, s.Energy - 15f),
            },
        };

        static readonly Dictionary<string, GoalDef> ById = All.ToDictionary(g => g.Id);

        public static GoalDef Get(string id) => id != null && ById.TryGetValue(id, out var g) ? g : null;
    }
}

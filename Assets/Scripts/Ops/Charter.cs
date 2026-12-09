using System;

namespace Sector.Ops
{
    // The five charter indicators the World Union judges the city by (GDD 2장 '지표 계산과 판정', 2026-12-09).
    // They are readings of the city's state, not stocks that policies add to: OpsCharter.cs reads them.
    // The old Index values (Indices) stay as hidden engine values the readings use.
    public enum Charter
    {
        Stability,   // 사회 안정
        Welfare,     // 생활 복지
        Development, // 도시 발전
        Trust,       // 주민 신뢰 (quarterly survey)
        Balance,     // 사회 균형
    }

    public static class CharterInfo
    {
        public static readonly Charter[] All =
        {
            Charter.Stability, Charter.Welfare, Charter.Development, Charter.Trust, Charter.Balance,
        };

        public const int Count = 5;

        public static string Name(Charter c)
        {
            switch (c)
            {
                case Charter.Stability: return "사회 안정";
                case Charter.Welfare: return "생활 복지";
                case Charter.Development: return "도시 발전";
                case Charter.Trust: return "주민 신뢰";
                default: return "사회 균형";
            }
        }

        // What each indicator is made of, in report order (names and weights). Values: OpsSession.CharterParts.
        public static readonly string[][] PartNames =
        {
            new[] { "구역 긴장", "사건", "치안·의료 여유" },
            new[] { "소득", "서비스 접근", "주거" },
            new[] { "기술 수준", "산업 생산성", "교육 및 연구 역량", "기반 시설 수준" },
            new[] { "'이 통치를 받아들인다'", "'내 생활은 내가 정한다'", "이탈 신청·불복" },
            new[] { "소득 격차", "집단 사이 차이", "대표성" },
        };

        public static readonly float[][] PartWeights =
        {
            new[] { 0.4f, 0.3f, 0.3f },
            new[] { 0.4f, 0.3f, 0.3f },
            new[] { 0.25f, 0.25f, 0.25f, 0.25f },
            new[] { 0.5f, 0.25f, 0.25f },
            new[] { 0.4f, 0.3f, 0.3f },
        };

        // The yearly standard for each clause, published from the start (입주 계약서 부속표). [year - 1][charter]
        public static readonly float[][] Thresholds =
        {
            new[] { 45f, 45f, 30f, 45f, 50f }, // 2071
            new[] { 50f, 50f, 45f, 50f, 50f }, // 2072
            new[] { 55f, 55f, 60f, 55f, 55f }, // 2073
            new[] { 60f, 60f, 75f, 55f, 55f }, // 2074
            new[] { 60f, 65f, 85f, 60f, 60f }, // 2075
        };

        // year: the year of the trial, 1 (2071) .. 5 (2075)
        public static float Threshold(int year, Charter c) =>
            Thresholds[Math.Max(0, Math.Min(Thresholds.Length - 1, year - 1))][(int)c];

        // What the year's judgment does to the delegation stage, by clauses kept (0..5).
        public static int StageChange(int kept) => kept >= 4 ? 1 : kept >= 2 ? 0 : -1;

        public static string Outcome(int kept) =>
            kept >= 5 ? "권한 +1단계, 세계연합 추가 지원(행정력 상한 +30)"
            : kept == 4 ? "권한 +1단계"
            : kept == 3 ? "권한 유지"
            : kept == 2 ? "권한 유지, 시정 권고"
            : "권한 −1단계";
    }

    // One year's judgment (made at the January settlement from December's values).
    public sealed class YearJudgment
    {
        public int Year;              // 2071..2075
        public float[] Values = new float[CharterInfo.Count];
        public float[] Needed = new float[CharterInfo.Count];

        public bool Kept(Charter c) => Values[(int)c] >= Needed[(int)c];

        public int KeptCount
        {
            get
            {
                int n = 0;
                foreach (var c in CharterInfo.All)
                    if (Kept(c))
                        n++;
                return n;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // A warning that comes before a crisis: weeks ahead in the news, then in reports, then in what people say.
    public sealed class CrisisBeat
    {
        public int DaysBefore;
        public string Channel; // 뉴스 / 보고 / 엿들은 말
        public string Text;
    }

    // One big crisis per act, announced in advance. How ready the city is (0..1) softens the blow.
    public sealed class CrisisDef
    {
        public string Id;       // also the event it fires
        public string Title;
        public DateTime Date;
        public int Zone;        // where it starts (-1: the whole city)
        public string Prepare;  // what helps, for the player
        public Func<OpsSession, float> Readiness;
        public List<CrisisBeat> Beats = new List<CrisisBeat>();
    }

    public static class Crises
    {
        static float Clamp(float v) => Math.Max(0f, Math.Min(1f, v));

        static List<CrisisBeat> Beats(params (int days, string channel, string text)[] beats) =>
            beats.Select(b => new CrisisBeat { DaysBefore = b.days, Channel = b.channel, Text = b.text }).ToList();

        // One per year (GDD '예고 위기', 2026-12-09). Each comes with a sensible World Union rule that weighs on
        // someone; refusing it is one of the moments the endings count (OpsSession.RefuseUnion).
        public static readonly IReadOnlyList<CrisisDef> All = new List<CrisisDef>
        {
            new CrisisDef
            {
                Id = "epidemic", Title = "입주 첫해의 감염병", Date = new DateTime(2071, 5, 10), Zone = 3,
                Prepare = "돌봄 센터·센서망, 정보 비축(60 이상)",
                Readiness = s => Clamp(s.Built.Count(b => b == "care") * 0.3f + s.Built.Count(b => b == "sensors") * 0.2f + Math.Min(0.4f, s.Info / 250f)),
                Beats = Beats(
                    (30, "뉴스", "세계연합 보건국: 재건 지역에서 호흡기 감염병 확산. 새 도시 입주민도 주의."),
                    (14, "보고", "주거 지구 진료 건수가 지난주의 두 배입니다. 기침 환자가 많습니다."),
                    (5, "엿들은 말", "한소미: \"오늘 열 나는 아이만 여섯 명 봤어요. 같은 동에 사는 아이들이에요.\"")),
            },
            new CrisisDef
            {
                Id = "heat2072", Title = "폭염과 전력 배분", Date = new DateTime(2072, 7, 20), Zone = 6,
                Prepare = "발전소·저장소, 행정력 비축(80 이상), 주민 신뢰",
                Readiness = s => Clamp(s.Built.Count(b => b == "plant" || b == "storage") * 0.2f + s.Energy / 200f + s.CharterValue(Charter.Trust) / 200f),
                Beats = Beats(
                    (35, "뉴스", "기상청: 올여름 기록적인 더위. 7월 하순이 고비."),
                    (16, "보고", "냉방 전력 수요가 공급 계획을 넘습니다. 세계연합 배분 규칙이 적용될 수 있습니다."),
                    (6, "엿들은 말", "박만수: \"아들이 그러는데 발전소 변압기가 벌써 뜨겁대.\"")),
            },
            new CrisisDef
            {
                Id = "supply_cut", Title = "보급 축소", Date = new DateTime(2073, 5, 15), Zone = 5,
                Prepare = "물류·산업 지구 긴장 낮추기, 생활 복지, 행정력 비축",
                Readiness = s => Clamp((1f - s.ZoneTension[5] / 100f) * 0.4f + s.CharterValue(Charter.Welfare) / 200f + s.Energy / 300f),
                Beats = Beats(
                    (40, "뉴스", "기후 재난으로 바깥 곡창 지대 수확 절반. 세계연합, 재건 지역에 보급을 우선 배정."),
                    (18, "보고", "다음 분기 자재와 식료품 보급량이 줄 것으로 보여, 공사 일정을 다시 검토해야 합니다."),
                    (6, "엿들은 말", "이서아: \"창고 선반이 비어 가요. 다음 차는 언제 오는지 아무도 몰라요.\"")),
            },
            new CrisisDef
            {
                Id = "assembly", Title = "주민 총회", Date = new DateTime(2074, 9, 12), Zone = 0,
                Prepare = "주민 신뢰, 지구의 긴장도 낮추기",
                Readiness = s => Clamp(s.CharterValue(Charter.Trust) / 100f * 0.6f + (1f - s.ZoneTension.Average() / 100f) * 0.4f),
                Beats = Beats(
                    (40, "뉴스", "주민 모임, 9월 중순 광장 총회 예고. 안건은 '도시 운영에 주민 위원회를 둘 것인가'."),
                    (18, "보고", "총회 참석 의사를 밝힌 주민이 늘고 있습니다. 의견은 둘로 갈립니다."),
                    (5, "엿들은 말", "정우진: \"이번엔 말로 합니다. 다들 와 주세요.\"")),
            },
            new CrisisDef
            {
                Id = "review2075", Title = "권한 갱신 심사", Date = new DateTime(2075, 12, 31), Zone = -1,
                Prepare = "도시 평가 지표의 기준치 지키기",
                Readiness = s => 1f,
                Beats = Beats(
                    (120, "뉴스", "세계연합, 섹터 알파 시범 운영 5년 심사를 연말에 연다고 발표."),
                    (60, "보고", "심사 자료 준비: 5년의 헌장 판정, 운영 기록, 주민 의견서가 제출됩니다."),
                    (14, "엿들은 말", "윤재희: \"심사장에서는 리바이어던도 진술하게 됩니다.\"")),
            },
        };

        public static CrisisDef Get(string id) => All.FirstOrDefault(c => c.Id == id);
    }
}

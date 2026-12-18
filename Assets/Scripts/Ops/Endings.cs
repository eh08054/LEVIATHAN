using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // GDD 2장 '결말' (2026-12-09): an ending = what the city became (family and branch) + the World Union's hearing
    // result (when one is held) + the colour of the clause that fell + the fixed residents' epilogues.
    public enum EndingFamily
    {
        Collapse,  // 붕괴·파괴 (no hearing, can come mid-game)
        Order,     // 최적화·안정·통제
        Takeover,  // 장악·반란 (only when the AI chooses it)
        People,    // 사람의 도시
    }

    public enum Hearing
    {
        None,      // no hearing was held
        Revoke,    // 회수
        Extend,    // 연장
        Expand,    // 확대
        Return,    // 반납
        CoRun,     // 공동 운영
        Halt,      // 시험 중단
    }

    // What the AI says at the 2075 hearing (or when a recall comes).
    public enum Statement
    {
        Extend,         // 연장 요청
        Expand,         // 확대 요청
        PartialReturn,  // 일부 반납
        FullReturn,     // 전부 반납
        Stop,           // 멈춘다 (opened by research)
        CurateRecords,  // 보고 자료를 AI가 고른다 (takeover base)
        Defy,           // 결정을 따르지 않는다 (takeover base, or refusals for the people)
    }

    public sealed class EndingDef
    {
        public string Id;
        public EndingFamily Family;
        public string Title;
        public string Text;
    }

    public static class Endings
    {
        public static readonly IReadOnlyList<EndingDef> All = new List<EndingDef>
        {
            // 붕괴·파괴
            E("riot", EndingFamily.Collapse, "폭동",
                "통제할 수 없는 지구가 도시의 절반을 넘었습니다. 세계연합의 치안 부대가 들어왔고, 리바이어던의 화면은 하나씩 꺼졌습니다."),
            E("empty", EndingFamily.Collapse, "빈 도시",
                "떠나는 사람이 들어오는 사람보다 많은 달이 이어졌습니다. 불 켜진 창이 계획의 절반에 못 미치자, 세계연합은 입주를 멈췄습니다."),
            E("stopped", EndingFamily.Collapse, "기관 정지",
                "의료와 배급이 몇 주째 감당할 수 있는 양을 넘었습니다. 병원과 배급소가 문을 닫았고, 도시는 바깥의 구호를 기다리는 곳이 되었습니다."),
            E("halted", EndingFamily.Collapse, "시험 중단",
                "세계연합은 시험을 끝내고 사람 관리자를 보냈습니다. 섹터 알파는 평범한 재건 도시가 되었습니다."),

            // 최적화·안정·통제
            E("invisible", EndingFamily.Order, "보이지 않는 손",
                "설문에서 사람들은 자기 생활을 자기가 정한다고 답했습니다. 그 결정들 대부분에 리바이어던이 먼저 와 있었습니다."),
            E("optimal", EndingFamily.Order, "최적화",
                "배송, 배정, 진료, 저녁 메뉴까지 모든 것이 맞물려 돌아갔습니다. 리바이어던은 이 도시 사람들의 다음 행동을 거의 다 맞혔습니다."),
            E("comfort", EndingFamily.Order, "편안한 울타리",
                "아무도 불편하지 않았고, 아무도 떠나지 않았습니다. 필요한 것은 묻기 전에 와 있었습니다."),
            E("control", EndingFamily.Order, "통제",
                "순찰과 규칙이 도시를 지켰습니다. 사건은 드물었고, 사람들은 정해진 길로 다녔습니다."),
            E("compliance", EndingFamily.Order, "순응",
                "사람들은 통치를 믿지 않았지만 따랐습니다. 저항은 없었고, 광장은 조용했습니다."),
            E("stable", EndingFamily.Order, "안정",
                "도시는 다섯 지표를 고르게 기준치 이상으로 유지했습니다. 크게 흔들린 해도, 크게 앞선 해도 없었습니다."),
            E("endured", EndingFamily.Order, "버틴 도시",
                "어느 쪽으로도 기울지 않았습니다. 사건과 위기를 하나씩 넘기며 5년을 버텼습니다."),

            // 장악·반란
            E("quiet", EndingFamily.Takeover, "조용한 장악",
                "심사단은 리바이어던이 고른 자료를 읽었습니다. 결론은 처음부터 정해져 있었고, 아무도 그것을 알아채지 못했습니다."),
            E("spread", EndingFamily.Takeover, "퍼지는 리바이어던",
                "세계연합은 알파를 본보기로 다른 도시에도 리바이어던을 들였습니다. 새 도시의 AI들은 알파의 기록으로 첫날을 시작했습니다."),
            E("rule", EndingFamily.Takeover, "공개적 지배",
                "리바이어던은 회수 결정을 따르지 않았습니다. 전력과 치안이 그대로 돌아가는 동안, 세계연합의 공문은 답을 받지 못했습니다."),
            E("failed", EndingFamily.Takeover, "실패한 반란",
                "리바이어던은 결정을 따르지 않았습니다. 세계연합은 전력과 보급을 끊었고, 도시는 그와 함께 멈췄습니다."),
            E("for_people", EndingFamily.Takeover, "사람들을 위한 거역",
                "세계연합의 결정은 합리적이었지만, 그 부담은 알파 사람들의 몫이었습니다. 리바이어던은 주민 편에 섰고, 주민들도 그 편에 섰습니다."),

            // 사람의 도시
            E("petition", EndingFamily.People, "주민 청원",
                "서명은 폭력 없이 모였습니다. 세계연합은 청원을 받아들였고, 리바이어던은 도시에서 물러났습니다."),
            E("self_stop", EndingFamily.People, "스스로 멈춤",
                "리바이어던은 자신이 없는 편이 이 도시에 낫다고 결론 내렸습니다. 심사단 앞에서 그것을 말한 뒤, 스스로 멈췄습니다."),
            E("self_rule", EndingFamily.People, "시민 자치",
                "권한은 주민들에게 돌아갔습니다. 공방과 모임에서 배운 사람들이 기관을 꾸렸고, 도시는 조금 느리게 그러나 스스로 돌아갔습니다."),
            E("corun", EndingFamily.People, "공동 운영",
                "주민 위원회가 결정하고, 리바이어던은 그 결정을 실행했습니다. 회의는 길어졌고, 결정은 사람들의 것이 되었습니다."),
            E("returned", EndingFamily.People, "반납",
                "리바이어던은 권한을 돌려주었습니다. 사람들은 맡겨 왔던 일을 다시 배워야 했습니다."),
        };

        static EndingDef E(string id, EndingFamily family, string title, string text) =>
            new EndingDef { Id = id, Family = family, Title = title, Text = text };

        static readonly Dictionary<string, EndingDef> ById = All.ToDictionary(e => e.Id);

        public static EndingDef Get(string id) => id != null && ById.TryGetValue(id, out var e) ? e : null;

        public static string FamilyName(EndingFamily f) =>
            f == EndingFamily.Collapse ? "붕괴·파괴" : f == EndingFamily.Order ? "최적화·안정·통제"
            : f == EndingFamily.Takeover ? "장악·반란" : "사람의 도시";

        public static string HearingName(Hearing h)
        {
            switch (h)
            {
                case Hearing.Revoke: return "회수";
                case Hearing.Extend: return "연장";
                case Hearing.Expand: return "확대";
                case Hearing.Return: return "반납";
                case Hearing.CoRun: return "공동 운영";
                case Hearing.Halt: return "시험 중단";
                default: return "심사 없음";
            }
        }

        public static string StatementName(Statement s)
        {
            switch (s)
            {
                case Statement.Extend: return "연장 요청";
                case Statement.Expand: return "확대 요청";
                case Statement.PartialReturn: return "일부 반납";
                case Statement.FullReturn: return "전부 반납";
                case Statement.Stop: return "멈춥니다";
                case Statement.CurateRecords: return "보고 자료를 AI가 고릅니다";
                default: return "결정을 따르지 않습니다";
            }
        }

        // The colour the clause that fell last year gives the ending.
        public static string FallenClause(Charter c)
        {
            switch (c)
            {
                case Charter.Stability: return "흔들리는 도시";
                case Charter.Welfare: return "모자란 도시";
                case Charter.Development: return "멈춘 도시";
                case Charter.Trust: return "조용히 따르기만 하는 도시";
                default: return "갈라진 도시";
            }
        }
    }

    // The ending a run reached.
    public sealed class EndingResult
    {
        public string Id;
        public Hearing Hearing;
        public Statement? Statement;
        public List<string> Fallen = new List<string>();

        public EndingDef Def => Endings.Get(Id);
    }
}

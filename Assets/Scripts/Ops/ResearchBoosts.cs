using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // Research boosts (2026-12-09, after Civilization VI's eurekas): each research names something the city can do
    // that speeds it up. Once the condition holds, the research needs OpsTuning.ResearchBoost less of its work, once
    // (at the start if it already holds, otherwise the moment it comes true while the research runs).
    public sealed class ResearchBoost
    {
        public string Text;                                // what to do, in plain words
        public Func<OpsSession, float> Have;              // current count or value
        public float Need;
        public bool Percent;                               // a reading to reach (shown as 'have / need' without units)
    }

    public static class ResearchBoosts
    {
        static ResearchBoost FacilitiesIn(int zone, int n) => new ResearchBoost
        {
            Text = $"{Society.Zones[zone].Name}에 시설 {n}곳 짓기",
            Have = s => s.BuiltZone.Count(z => z == zone), Need = n,
        };

        static ResearchBoost Facility(string id, int n) => new ResearchBoost
        {
            Text = $"{Facilities.Get(id).Name} {n}곳 짓기",
            Have = s => s.Built.Count(b => b == id), Need = n,
        };

        static ResearchBoost PolicyOn(string id) => new ResearchBoost
        {
            Text = $"정책 '{Policies.Get(id).Name}' 시행하기",
            Have = s => s.Active.ContainsKey(id) ? 1f : 0f, Need = 1,
        };

        static ResearchBoost PoliciesOn(int n) => new ResearchBoost
        {
            Text = $"정책 {n}개를 동시에 시행하기",
            Have = s => s.Active.Count, Need = n,
        };

        static ResearchBoost Anomalies(int n) => new ResearchBoost
        {
            Text = $"이상 징후에 {n}번 대응하기",
            Have = s => s.AnomaliesAnswered, Need = n,
        };

        static ResearchBoost Analyses(int n) => new ResearchBoost
        {
            Text = $"정보 분석을 {n}번 실행하기",
            Have = s => s.Analyses, Need = n,
        };

        static ResearchBoost Events(EventKind kind, string name, int n) => new ResearchBoost
        {
            Text = $"{name}에 {n}번 답하기",
            Have = s => s.EventCounts[(int)kind], Need = n,
        };

        static ResearchBoost Reading(Charter c, int value) => new ResearchBoost
        {
            Text = $"{CharterInfo.Name(c)}{EulReul(CharterInfo.Name(c))} {value} 이상으로 올리기",
            Have = s => s.CharterValue(c), Need = value, Percent = true,
        };

        static ResearchBoost InfoTotal(int n) => new ResearchBoost
        {
            Text = $"정보를 모두 {n} 모으기",
            Have = s => s.InfoEarned, Need = n,
        };

        // 을/를 after a Korean word
        static string EulReul(string word)
        {
            char last = word[word.Length - 1];
            return last >= '가' && last <= '힣' && (last - 0xAC00) % 28 != 0 ? "을" : "를";
        }

        static Dictionary<string, ResearchBoost> table;

        // Built on first use: Society, Facilities and Policies are other static classes.
        static Dictionary<string, ResearchBoost> Table => table ??= new Dictionary<string, ResearchBoost>
        {
            ["edu1"] = FacilitiesIn(4, 1),
            ["edu2"] = PolicyOn("learning"),
            ["edu_record"] = Facility("learning_center", 1),
            ["edu3"] = PolicyOn("jobmatch"),
            ["edu_play"] = Facility("park", 2),
            ["edu_life"] = FacilitiesIn(4, 2),
            ["edu_rank"] = PolicyOn("jobs"),
            ["edu_dream"] = Facility("counsel", 2),

            ["psy1"] = Anomalies(3),
            ["psy2"] = PolicyOn("press"),
            ["psy3"] = FacilitiesIn(1, 1),
            ["psy_need"] = Events(EventKind.Complaint, "민원", 5),
            ["psy_tune"] = PolicyOn("support"),
            ["psy_mood"] = Anomalies(10),
            ["psy_bliss"] = Facility("park", 3),
            ["psy_calm"] = Events(EventKind.Crowd, "집단 사건", 3),

            ["tech1"] = Analyses(1),
            ["tech2"] = Anomalies(5),
            ["tech_grid"] = Facility("plant", 1),
            ["tech_open"] = Analyses(3),
            ["tech_shadow"] = Facility("sensors", 2),
            ["tech3"] = PoliciesOn(6),
            ["tech_limit"] = Reading(Charter.Trust, 60),
            ["tech_assist"] = Reading(Charter.Welfare, 70),
            ["tech_twin"] = FacilitiesIn(7, 2),

            ["life1"] = FacilitiesIn(8, 1),
            ["life2"] = Facility("care", 1),
            ["life_sleep"] = PolicyOn("hours"),
            ["life_care"] = Facility("care", 2),
            ["life_pill"] = Facility("counsel", 1),
            ["life3"] = FacilitiesIn(8, 3),
            ["life_youth"] = Reading(Charter.Stability, 70),
            ["life_gene"] = InfoTotal(300),
        };

        public static ResearchBoost For(string id) => id != null && Table.TryGetValue(id, out var b) ? b : null;

        public static IEnumerable<string> Ids => Table.Keys;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // Research boosts (ResearchBoosts.cs): counters the conditions read, and the one-time cut of a research's work.
    public partial class OpsSession
    {
        public int Analyses;            // analyses bought (OpsSociety.Analyze)
        public int AnomaliesAnswered;   // anomalies answered (OpsTension.Respond)
        // Research whose boost has been used (or met before it started).
        public readonly HashSet<string> Boosted = new HashSet<string>();

        public bool BoostMet(string id)
        {
            var b = ResearchBoosts.For(id);
            return b != null && b.Have(this) >= b.Need;
        }

        // The research's whole work in days at speed 1, after the boost if it was used.
        public float ResearchWork(string id)
        {
            var def = Research.Get(id);
            return def == null ? 1f : def.Weeks * 7f;
        }

        // Called when a research starts and every day while it runs.
        void CheckBoost()
        {
            if (CurrentResearch == null || Boosted.Contains(CurrentResearch) || !BoostMet(CurrentResearch))
                return;
            Boosted.Add(CurrentResearch);
            float cut = ResearchWork(CurrentResearch) * OpsTuning.ResearchBoost;
            ResearchLeft = Math.Max(0.01f, ResearchLeft - cut);
            Write($"연구 기간 단축: {Research.Get(CurrentResearch).Name}. 조건: {ResearchBoosts.For(CurrentResearch).Text}. 남은 연구 기간이 {OpsTuning.ResearchBoost * 100f:0}% 줄었습니다.");
        }

        internal string SaveBoost() => $"{Analyses},{AnomaliesAnswered};{string.Join(",", Boosted)}";

        internal void LoadBoost(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            var parts = text.Split(';');
            var c = parts[0].Split(',');
            if (c.Length >= 2)
            {
                int.TryParse(c[0], out Analyses);
                int.TryParse(c[1], out AnomaliesAnswered);
            }
            if (parts.Length > 1)
                foreach (var id in parts[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    Boosted.Add(id);
        }
    }
}

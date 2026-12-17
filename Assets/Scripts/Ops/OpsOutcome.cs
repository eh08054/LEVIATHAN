using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // How an event answer turned out against its forecast (shown after the choice, not saved).
    public sealed class EventOutcome
    {
        public string Event, Label;
        public ResponseTag Tag;
        public Delta Low, High, Actual;
        // > 0: people took it better than the middle of the forecast, < 0: worse (public indices)
        public float Surprise;
        public Group? Who;   // the group the event belongs to, if any
    }

    // GDD '선택의 원칙' (2026-11-30): "AI는 언제나 최적해를 계산한다. 다만 최적해가 하나가 아니다." Every answer is
    // forecast as a range and lands somewhere in it; each option is tagged with the criteria it is best under.
    public sealed partial class OpsSession
    {
        public EventOutcome LastOutcome;

        // The forecast range of an answer, per index (crisis readiness included).
        public (Delta low, Delta high) EventRange(EventOption option)
        {
            var (lo, hi) = OpsTuning.EventSpread(option.Tag);
            var a = CrisisScaled(option.Effect * (OpsTuning.EventScale * lo));
            var b = CrisisScaled(option.Effect * (OpsTuning.EventScale * hi));
            var low = new Delta(); var high = new Delta();
            foreach (var index in IndexNames.All)
            {
                low[index] = Math.Min(a[index], b[index]);
                high[index] = Math.Max(a[index], b[index]);
            }
            return (low, high);
        }

        // One roll per index within the spread.
        Delta RollEffect(EventOption option)
        {
            var (lo, hi) = OpsTuning.EventSpread(option.Tag);
            var d = option.Effect * OpsTuning.EventScale;
            foreach (var index in IndexNames.All)
                d[index] *= lo + (hi - lo) * Rng.Value();
            return CrisisScaled(d);
        }

        static float PublicSum(Delta d) => d.Happiness + d.Stability + d.Cohesion + d.AutonomyFelt;

        EventOutcome MakeOutcome(EventDef def, EventOption option, Delta low, Delta high, Delta actual)
        {
            float mid = (PublicSum(low) + PublicSum(high)) / 2f, span = Math.Max(0.01f, Math.Abs(PublicSum(high) - PublicSum(low)) / 2f);
            return new EventOutcome
            {
                Event = def.Title, Label = option.Label, Tag = option.Tag, Low = low, High = high, Actual = actual,
                Surprise = (PublicSum(actual) - mid) / span,
                Who = Society.EventGroups.TryGetValue(def.Id, out var g) ? g : (Group?)null,
            };
        }

        // The criteria each option of an event is best under (ties share it; a criterion all options share says nothing).
        // There is no AI above Leviathan (GDD 2026-12-08): the World Union scores the public values, the residents'
        // side keeps autonomy up.
        public static readonly string[] Criteria = { "세계연합 평가", "단기 사회 안정", "자율성(실질) 유지", "결과 확실성", "행정력 절약" };

        // `charter`: each option's range as charter indicators (EventCharterRange), when the caller has played them
        // forward. The World Union's score, the stability and the certainty are then read from the indicators the
        // player sees; without it, from the hidden index values.
        public List<string>[] OptimalFor(EventDef def, IList<(float[] low, float[] high)> charter = null)
        {
            var options = def.Options;
            var ranges = options.Select(EventRange).ToList();
            Delta Mid(int i) => (ranges[i].low + ranges[i].high) * 0.5f;
            float CharterMid(int i, int c) => (charter[i].low[c] + charter[i].high[c]) * 0.5f;
            bool useCharter = charter != null && charter.Count == options.Count;
            var scores = new Func<int, float>[]
            {
                i => useCharter ? Enumerable.Range(0, CharterInfo.Count).Sum(c => CharterMid(i, c)) : PublicSum(Mid(i)),
                i => useCharter ? CharterMid(i, (int)Charter.Stability) : Mid(i).Stability,
                i => Mid(i).AutonomyFelt + Mid(i).AutonomyReal,
                i => useCharter ? -Enumerable.Range(0, CharterInfo.Count).Sum(c => charter[i].high[c] - charter[i].low[c])
                                : -IndexNames.All.Sum(x => ranges[i].high[x] - ranges[i].low[x]),
                i => -options[i].Energy,
            };
            var result = options.Select(_ => new List<string>()).ToArray();
            for (int c = 0; c < scores.Length; c++)
            {
                var values = Enumerable.Range(0, options.Count).Select(scores[c]).ToList();
                float best = values.Max();
                var winners = Enumerable.Range(0, options.Count).Where(i => values[i] >= best - 0.01f).ToList();
                if (winners.Count == options.Count)
                    continue;
                foreach (var i in winners)
                    result[i].Add(Criteria[c]);
            }
            return result;
        }
    }
}

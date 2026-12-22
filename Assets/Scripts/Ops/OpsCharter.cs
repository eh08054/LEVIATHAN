using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // The charter indicators read from the city (Charter.cs), the yearly clause-by-clause judgment,
    // the emergency audit, and the administrative power (행정력) the city's cooperation gives.
    public sealed partial class OpsSession
    {
        // Latest readings (Trust changes only with the quarterly survey) and what each is made of.
        public readonly float[] CharterNow = new float[CharterInfo.Count];
        public readonly float[][] CharterParts = CharterInfo.PartNames.Select(p => new float[p.Length]).ToArray();
        // The year's best reading of each indicator: administrative power is earned only above it.
        public readonly float[] YearHigh = new float[CharterInfo.Count];
        // The readings and their parts at the start of this month, for the settlement report's changes.
        readonly float[] monthCharter = new float[CharterInfo.Count];
        readonly float[][] monthParts = CharterInfo.PartNames.Select(p => new float[p.Length]).ToArray();
        public readonly List<YearJudgment> Judgments = new List<YearJudgment>();
        // Months in a row with stability under OpsTuning.EmergencyStability, judged years in a row with two clauses or fewer.
        public int LowStabilityMonths, WeakYears;
        // Days crowd incidents happened (for the stability reading), last 28 days.
        readonly List<int> incidentDays = new List<int>();

        public float CharterValue(Charter c) => CharterNow[(int)c];

        // The readings week by week (the last 26 weeks, oldest first), for the report's trend graph.
        public readonly List<float[]> CharterHistory = new List<float[]>();

        // Off-charter readings the AI alone sees.
        public float Autonomy => Indices[Index.AutonomyReal];

        public YearJudgment LastJudgment => Judgments.Count > 0 ? Judgments[Judgments.Count - 1] : null;

        public float ThisYearThreshold(Charter c) => CharterInfo.Threshold(Year, c);

        public int ClausesKeptNow => CharterInfo.All.Count(c => CharterValue(c) >= ThisYearThreshold(c));

        void StartCharter()
        {
            ReadCharter(survey: true);
            for (int i = 0; i < CharterInfo.Count; i++)
                YearHigh[i] = CharterNow[i];
            MarkMonthCharter();
        }

        void MarkMonthCharter()
        {
            CharterNow.CopyTo(monthCharter, 0);
            for (int i = 0; i < CharterParts.Length; i++)
                CharterParts[i].CopyTo(monthParts[i], 0);
        }

        static float[][] CopyParts(float[][] parts) => parts.Select(p => (float[])p.Clone()).ToArray();

        static float Clamp(float v) => Math.Max(0f, Math.Min(100f, v));

        float PopulationWeightedTension()
        {
            float pop = 0f, sum = 0f;
            for (int z = 0; z < Zones; z++)
            {
                if (!ZoneOpen(z))
                    continue;
                pop += ZonePop[z];
                sum += ZonePop[z] * ZoneTension[z];
            }
            return pop > 0f ? sum / pop : 0f;
        }

        int CountBuilt(params string[] ids) => Built.Count(ids.Contains);

        // Reads every indicator from the city's state. The survey (Trust) is taken only when `survey` is set.
        public void ReadCharter(bool survey)
        {
            incidentDays.RemoveAll(d => d < Day - 28);
            int lost = Enumerable.Range(0, Zones).Count(ZoneLost);

            // 사회 안정: district tension, incidents, police and medical slack (the hidden order value).
            var st = CharterParts[(int)Charter.Stability];
            st[0] = Clamp(100f - PopulationWeightedTension());
            st[1] = Clamp(100f - incidentDays.Count * 15f - lost * 25f);
            // police and medical slack never sit full: a growing city keeps them stretched
            st[2] = Clamp(Indices[Index.Stability] * 0.85f);

            // 생활 복지: income (group satisfaction), services (care facilities and how people feel), housing.
            var we = CharterParts[(int)Charter.Welfare];
            we[0] = Clamp(PopulationSatisfaction);
            we[1] = Clamp(Indices[Index.Happiness] * 0.6f + 18f + 8f * CountBuilt("park", "counsel", "learning_center", "care"));
            float crowd = 0f;
            int open = 0;
            for (int z = 0; z < Zones; z++)
            {
                if (!ZoneOpen(z))
                    continue;
                open++;
                crowd += Math.Max(0f, ZonePop[z] / Math.Max(1f, Capacity(z)) - 1f);
            }
            we[2] = Clamp(75f - (open > 0 ? crowd / open : 0f) * 150f);

            // 도시 발전: technology, productivity, education and research, infrastructure.
            var de = CharterParts[(int)Charter.Development];
            int researchTotal = Research.All.Count;
            de[0] = Clamp(40f + 60f * Done.Count / Math.Max(1, researchTotal));
            float work = (ZoneSatisfaction(1) + ZoneSatisfaction(5) + ZoneSatisfaction(6)) / 3f;
            de[1] = Clamp(work * 0.55f + 6f * Math.Min(4, CountBuilt("plant", "storage", "drones", "sensors")));
            de[2] = Clamp(22f + 10f * Math.Min(4, CountBuilt("learning_center", "care")) + 2.5f * Done.Count);
            // infrastructure: how much of the planned city stands, plus the AI's own facilities
            de[3] = Clamp(15f + 50f * CityBuilt + 35f * Built.Count / Math.Max(1f, OpsTuning.PlannedFacilities) + DistrictBuildBonus());

            // 주민 신뢰: the World Union's quarterly survey.
            var tr = CharterParts[(int)Charter.Trust];
            if (survey)
            {
                int support = Residents.Cast.Count(r => Dominant(r.Id) == (int)Stance.Trust || Dominant(r.Id) == (int)Stance.Reliance);
                int against = Residents.Cast.Count(r => Dominant(r.Id) == (int)Stance.Resistance);
                // Seen control weighs on whether people accept the rule, however content they are.
                float control = Active.Where(p => Policies.Get(p.Key).Kind == PolicyKind.Control).Sum(p => p.Value.Intensity);
                tr[0] = Clamp(PopulationSatisfaction * 0.5f + support * 2.5f + 5f - control * OpsTuning.TrustPerControl);
                // whether people feel their say counts; the felt autonomy reading tops out below full
                tr[1] = Clamp(Indices[Index.AutonomyFelt] * 0.85f);
                tr[2] = Clamp(100f - against * 8f - incidentDays.Count * 5f - (100f - st[0]) * 0.5f);
            }

            // 사회 균형: gaps between groups and districts, and who holds the city's positions.
            var ba = CharterParts[(int)Charter.Balance];
            // Growth gathers income toward merchants and the skilled: the gap widens as the city develops.
            float growth = Math.Max(0f, CharterParts[(int)Charter.Development].Average() - 35f) * OpsTuning.GapPerGrowth;
            ba[0] = Clamp(100f - (GroupSat.Max() - GroupSat.Min()) * 2.2f - growth);
            var zoneSat = Enumerable.Range(0, Zones).Where(ZoneOpen).Select(ZoneSatisfaction).ToList();
            ba[1] = Clamp(100f - (zoneSat.Max() - zoneSat.Min()) * 2f);
            ba[2] = Clamp(30f + LowestGroupSatisfaction * 0.5f);

            foreach (var c in CharterInfo.All)
            {
                if (c == Charter.Trust && !survey)
                    continue;
                var parts = CharterParts[(int)c];
                var weights = CharterInfo.PartWeights[(int)c];
                float v = 0f;
                for (int i = 0; i < parts.Length; i++)
                    v += parts[i] * weights[i];
                CharterNow[(int)c] = v;
            }
        }

        // Finished buildings on the district screens count toward infrastructure.
        float DistrictBuildBonus() => Math.Min(20f, Plans.Values.Sum(p => p.Items.Count(i => !i.Def.Existing && IsDone(i))) * 1.5f);

        void NoteIncident() => incidentDays.Add(Day);

        // Weekly: readings follow the city; administrative power comes in.
        void CharterWeekly()
        {
            ReadCharter(survey: false);
            CharterHistory.Add((float[])CharterNow.Clone());
            if (CharterHistory.Count > 26)
                CharterHistory.RemoveAt(0);
        }

        // At each settlement: the survey at quarter ends, earnings above the year's best, the emergency audit,
        // and in January the judgment of the year that just ended.
        void CharterMonthly(MonthlyReport report, DateTime ended)
        {
            report.CharterBefore = (float[])monthCharter.Clone();
            report.PartsBefore = CopyParts(monthParts);
            ReadCharter(survey: ended.Month % 3 == 0);
            report.CharterAfter = (float[])CharterNow.Clone();
            report.PartsAfter = CopyParts(CharterParts);
            MarkMonthCharter();
            report.Survey = ended.Month % 3 == 0;

            // Administrative power: everything that went past this year's best so far.
            float earned = 0f;
            for (int i = 0; i < CharterInfo.Count; i++)
            {
                if (CharterNow[i] > YearHigh[i])
                {
                    earned += (CharterNow[i] - YearHigh[i]) * OpsTuning.AdminPerPoint;
                    YearHigh[i] = CharterNow[i];
                }
            }
            if (earned > 0f)
            {
                Energy = Math.Min(EnergyCap, Energy + earned);
                report.AdminEarned = earned;
            }

            // Emergency audit.
            if (CharterValue(Charter.Stability) < OpsTuning.EmergencyStability)
                LowStabilityMonths++;
            else
                LowStabilityMonths = 0;
            if (LowStabilityMonths >= OpsTuning.EmergencyMonths)
            {
                LowStabilityMonths = 0;
                Write("긴급 감사: 사회 안정 값이 두 달 연속 기준보다 낮았습니다. 세계연합이 권한을 한 단계 회수합니다.");
                report.Judgment = StageDown("권한 1단계에서 긴급 감사를 받았습니다. 사회 안정이 두 달 연속 " + OpsTuning.EmergencyStability.ToString("0") + " 아래였습니다.");
            }

            if (ended.Month == 12)
                report.Year = JudgeYear(ended.Year);
        }

        // The year's judgment from December's readings.
        YearJudgment JudgeYear(int year)
        {
            int index = year - OpsTuning.StartYear + 1;
            var j = new YearJudgment { Year = year };
            foreach (var c in CharterInfo.All)
            {
                j.Values[(int)c] = CharterValue(c);
                j.Needed[(int)c] = CharterInfo.Threshold(index, c);
            }
            Judgments.Add(j);
            int kept = j.KeptCount;
            Write($"{year}년 판정: 다섯 지표 중 {kept}개가 기준치 이상. {CharterInfo.Outcome(kept)}");

            WeakYears = kept <= 2 ? WeakYears + 1 : 0;
            if (kept >= 5)
                Perks.Add("charter" + year);
            int change = CharterInfo.StageChange(kept);
            if (WeakYears >= 2)
            {
                Recall("기준에 못 미친 해가 두 번 이어졌습니다. 세계연합이 운영 권한을 회수합니다.");
            }
            else if (change > 0 && Stage < OpsTuning.MaxStage)
                StageUp();
            else if (change < 0)
                StageDown("권한 1단계에서 연말 판정 결과 기준치 이상인 지표가 1개 이하였습니다.");

            // A new year's best starts from where the city is.
            for (int i = 0; i < CharterInfo.Count; i++)
                YearHigh[i] = CharterNow[i];
            return j;
        }

        // ---------------------------------------------------------------- forecasts in charter terms

        // The five charter readings `weeks` from now, and real autonomy (the reading only the AI sees) as a sixth,
        // with `change` landing on the hidden index values today (Forecast: a quiet copy, survey at the end).
        public float[] CharterAhead(Delta change, int weeks) => CharterAhead(s => s.Indices.Apply(change), weeks);

        // The same with any change made on the copy first (null: none).
        public float[] CharterAhead(Action<OpsSession> change, int weeks)
        {
            var snapshots = Forecast(change, weeks, out var charter);
            var all = new float[CharterInfo.Count + 1];
            Array.Copy(charter, all, CharterInfo.Count);
            all[CharterInfo.Count] = snapshots[snapshots.Count - 1][Index.AutonomyReal];
            return all;
        }

        // How much each charter indicator (and real autonomy, last) would differ `weeks` from now with `change` than without it.
        // `baseline` is CharterAhead(no change) for the same weeks, when the caller already has it.
        public float[] CharterImpact(Delta change, int weeks, float[] baseline = null) =>
            CharterImpact(s => s.Indices.Apply(change), weeks, baseline);

        public float[] CharterImpact(Action<OpsSession> change, int weeks, float[] baseline = null)
        {
            baseline = baseline ?? CharterAhead((Action<OpsSession>)null, weeks);
            var with = CharterAhead(change, weeks);
            return with.Select((v, i) => v - baseline[i]).ToArray();
        }

        // An event answer's forecast range as charter indicators: both ends of its index range, played forward.
        public (float[] low, float[] high) EventCharterRange(EventOption option, float[] baseline)
        {
            var (lo, hi) = EventRange(option);
            var a = CharterImpact(lo, OpsTuning.ImpactWeeks, baseline);
            var b = CharterImpact(hi, OpsTuning.ImpactWeeks, baseline);
            return (a.Zip(b, Math.Min).ToArray(), a.Zip(b, Math.Max).ToArray());
        }

        // What answering an anomaly would do to the charter indicators: its tension, group and index changes played
        // ahead (anomalies are not saved, so the copy gets the changes rather than the answer itself).
        public float[] ResponseImpact(Anomaly anomaly, AnomalyResponse r, float[] baseline = null)
        {
            int z = anomaly.Zone, g = (int)anomaly.Group;
            return CharterImpact(s =>
            {
                s.ZoneTension[z] = Math.Max(0f, Math.Min(100f, s.ZoneTension[z] + r.Tension));
                s.GroupSat[g] = Math.Max(0f, Math.Min(100f, s.GroupSat[g] + r.Group));
                s.Indices.Apply(r.Effect);
            }, OpsTuning.ImpactWeeks, baseline);
        }

        // ---------------------------------------------------------------- save

        void SaveCharter(Action<string, string> line)
        {
            line("charter", string.Join(",", CharterNow.Select(F)) + ";" + string.Join(",", YearHigh.Select(F))
                            + ";" + LowStabilityMonths.ToString(Inv) + "," + WeakYears.ToString(Inv)
                            + ";" + string.Join(",", incidentDays.Select(d => d.ToString(Inv))));
            line("charterparts", string.Join(";", CharterParts.Select(p => string.Join(",", p.Select(F)))));
            line("monthcharter", string.Join(",", monthCharter.Select(F)) + "|" + string.Join(";", monthParts.Select(p => string.Join(",", p.Select(F)))));
            line("charterhist", string.Join(";", CharterHistory.Select(w => string.Join(",", w.Select(F)))));
            line("judgments", string.Join(";", Judgments.Select(j =>
                j.Year.ToString(Inv) + ":" + string.Join(",", j.Values.Select(F)) + ":" + string.Join(",", j.Needed.Select(F)))));
        }

        void LoadCharter(Func<string, string> get)
        {
            var parts = get("charter").Split(';');
            if (parts.Length < 4)
            {
                StartCharter();
                return;
            }
            Floats(parts[0]).CopyTo(CharterNow, 0);
            Floats(parts[1]).CopyTo(YearHigh, 0);
            var flags = parts[2].Split(',');
            LowStabilityMonths = int.Parse(flags[0], Inv);
            WeakYears = int.Parse(flags[1], Inv);
            incidentDays.Clear();
            incidentDays.AddRange(List(parts[3]).Select(v => int.Parse(v, Inv)));
            var cp = get("charterparts").Split(';');
            for (int i = 0; i < Math.Min(cp.Length, CharterParts.Length); i++)
            {
                var values = Floats(cp[i]);
                if (values.Length == CharterParts[i].Length)
                    values.CopyTo(CharterParts[i], 0);
            }
            // the month's starting readings (saves before 2026-12-16 have none: start from now)
            MarkMonthCharter();
            var mc = get("monthcharter").Split('|');
            if (mc.Length == 2)
            {
                var values = Floats(mc[0]);
                if (values.Length == CharterInfo.Count)
                    values.CopyTo(monthCharter, 0);
                var mp = mc[1].Split(';');
                for (int i = 0; i < Math.Min(mp.Length, monthParts.Length); i++)
                {
                    var v = Floats(mp[i]);
                    if (v.Length == monthParts[i].Length)
                        v.CopyTo(monthParts[i], 0);
                }
            }
            CharterHistory.Clear();
            foreach (var week in get("charterhist").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var values = Floats(week);
                if (values.Length == CharterInfo.Count)
                    CharterHistory.Add(values);
            }
            Judgments.Clear();
            foreach (var entry in get("judgments").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = entry.Split(':');
                Judgments.Add(new YearJudgment { Year = int.Parse(p[0], Inv), Values = Floats(p[1]), Needed = Floats(p[2]) });
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops.Settle
{
    public enum LotState { Closed, Open, Building, Built }

    public sealed class SettleLot
    {
        public int Index;
        public string Key;         // the model's district letter
        public Kind Kind;
        public float Distance;     // from the AI centre (grid units, roughened): nearer lots open first
        public LotState State;
        public Mode Mode;
        public float Progress;     // weeks of work done while building
        public bool Started;       // a crew has reached it (a lot waits while every crew is busy)
    }

    // This week's figures, read from the city (Read()).
    public sealed class SettleNow
    {
        public int Population, Homes, TempHomes, Homeless;
        public float PowerMade, PowerUsed, PowerRatio;
        public int Labour, Jobs, Employed, Idle;
        public float IdleShare, Staffing, HumanOutput;
        public float Goods, Care, Culture, AutoCulture;   // coverage, 1 = everyone served
        public float CareNeed = 1;                         // how much care each resident needs (more when purpose is low)
        public float MaterialIncome;
        public int Crews, Building, Waiting;
        public int AutoCount, FacilityCount;
        public float AutoShare;
        public float SatisfactionTarget, PurposeTarget;
        public List<(string part, float value)> SatisfactionParts = new List<(string, float)>();
        public List<(string part, float value)> PurposeParts = new List<(string, float)>();
    }

    // One playthrough of 입주 첫해: a turn is a week; the player builds and answers, then ends the week.
    public sealed class SettleSession
    {
        public int Week = 1;
        public float Materials = SettleContent.StartMaterials;
        public int Population = SettleContent.StartPopulation;
        public int Workers;                        // residents who can work (grows by each wave's share)
        public float Satisfaction = 62, Purpose = 64;
        public readonly List<SettleLot> Lots = new List<SettleLot>();
        public readonly HashSet<string> Rules = new HashSet<string>();
        public int RuleReadyWeek = 1;
        public EventDef PendingEvent;
        public readonly HashSet<string> Fired = new HashSet<string>();
        public bool Over, Passed;
        public string EndTitle, EndText;
        public readonly List<string> Log = new List<string>();
        public event Action<string> Logged;
        public event Action<SettleLot> Finished;
        public event Action<WaveDef> Arrived;

        // shifts set by answers and rules
        public int ExtraCrews, ShopDiscount, AutoDeals;
        public float IncomeShift, DeliveryCover, PurposeShift, SatisfactionShift;
        readonly List<(float sat, float purpose, int until)> temps = new List<(float, float, int)>();
        readonly List<(int homes, int until)> tempHomes = new List<(int, int)>();
        readonly List<(float cut, int until)> outputCuts = new List<(float, int)>();
        readonly List<(int people, int week)> delayed = new List<(int, int)>();
        int lowWeeks;
        public int Housed => Math.Min(Population, Now.Homes);
        public int PeakHomeless;

        public SettleNow Now { get; private set; }

        public SettleSession()
        {
            Workers = (int)(Population * SettleContent.WorkingShare);
            int rows = SettleContent.Rows, cols = SettleContent.Cols;
            float ar = 0, ac = 0; int an = 0;
            for (int i = 0; i < rows * cols; i++)
                if (SettleContent.KeyAt(i) == "A") { ar += i / cols; ac += i % cols; an++; }
            ar /= an; ac /= an;
            for (int i = 0; i < rows * cols; i++)
            {
                string key = SettleContent.KeyAt(i);
                int r = i / cols, c = i % cols;
                double h = Frac(Math.Sin(c * 12.9898 + r * 78.233) * 43758.5453);
                var lot = new SettleLot
                {
                    Index = i, Key = key, Kind = SettleContent.KindOf(key),
                    Distance = (float)(Math.Sqrt((r - ar) * (r - ar) + (c - ac) * (c - ac)) + (h - 0.5) * 1.2),
                    State = LotState.Closed,
                };
                if (lot.Kind == Kind.Centre) lot.State = LotState.Built;
                Lots.Add(lot);
            }
            foreach (var kv in SettleContent.StartBuilt)
            {
                int n = 0;
                foreach (var lot in Lots.Where(l => l.Kind == kv.Key).OrderBy(l => l.Distance))
                {
                    if (n >= kv.Value.built) break;
                    lot.State = LotState.Built;
                    lot.Mode = n < kv.Value.auto ? Mode.Auto : Mode.Human;
                    n++;
                }
            }
            OpenLots();
            Read();
            Say("2071년 1월 1일. 섹터 알파에는 주민 2,400명이 삽니다. 8주 뒤 첫 이주민 1,200명이 도착합니다.");
        }

        static double Frac(double v) => v - Math.Floor(v);

        public DateTime Date => SettleContent.Start.AddDays((Week - 1) * 7);
        public WaveDef NextWave => SettleContent.Waves.FirstOrDefault(w => w.Week >= Week);
        public int TotalComing => SettleContent.Waves.Where(w => w.Week >= Week).Sum(w => w.People) + delayed.Sum(d => d.people);
        public bool RuleReady => Week >= RuleReadyWeek && !Over;

        void Say(string line)
        {
            var text = $"{Date.Month}월 {Date.Day}일 · {line}";
            Log.Add(text);
            Logged?.Invoke(text);
        }

        // ------------------------------------------------------------------ the land

        // keep OpenAhead lots of each buildable kind planned past the built ones, nearest the centre first
        void OpenLots()
        {
            foreach (var def in SettleContent.Kinds)
            {
                int open = Lots.Count(l => l.Kind == def.Kind && l.State == LotState.Open);
                foreach (var lot in Lots.Where(l => l.Kind == def.Kind && l.State == LotState.Closed).OrderBy(l => l.Distance))
                {
                    if (open >= SettleContent.OpenAhead) break;
                    lot.State = LotState.Open;
                    open++;
                }
            }
        }

        public int OpenCount(Kind k) => Lots.Count(l => l.Kind == k && l.State == LotState.Open);
        public SettleLot NearestOpen(Kind k) => Lots.Where(l => l.Kind == k && l.State == LotState.Open).OrderBy(l => l.Distance).FirstOrDefault();
        public int Count(Kind k, LotState st) => Lots.Count(l => l.Kind == k && l.State == st);

        public int CostOf(Kind k, Mode m)
        {
            var def = SettleContent.Def(k);
            if (def == null) return 0;
            float cost = def.Cost;
            if (m == Mode.Auto && !Rules.Contains("autofirst") && AutoDeals <= 0) cost *= SettleContent.AutoCostFactor;
            if (k == Kind.Shop && m == Mode.Human) cost -= ShopDiscount;
            return (int)Math.Round(Math.Max(0, cost));
        }

        public bool CanBuild(SettleLot lot, Mode m, out string why)
        {
            why = null;
            var def = lot == null ? null : SettleContent.Def(lot.Kind);
            if (Over) why = "운영이 끝났습니다.";
            else if (PendingEvent != null) why = "먼저 사건에 답해야 합니다.";
            else if (def == null) why = "이 시험판에서는 지을 수 없는 지구입니다.";
            else if (lot.State != LotState.Open) why = lot.State == LotState.Closed ? "아직 계획에 없는 부지입니다." : "이미 쓰고 있는 부지입니다.";
            else if (m == Mode.Auto && !def.CanAuto) why = "AI가 운영할 수 없는 건물입니다.";
            else if (Materials < CostOf(lot.Kind, m)) why = $"자재가 {CostOf(lot.Kind, m) - (int)Materials} 모자랍니다.";
            return why == null;
        }

        public bool Build(SettleLot lot, Mode m)
        {
            if (!CanBuild(lot, m, out _)) return false;
            var def = SettleContent.Def(lot.Kind);
            Materials -= CostOf(lot.Kind, m);
            if (lot.Kind == Kind.Shop && m == Mode.Human) ShopDiscount = 0;
            if (m == Mode.Auto && !Rules.Contains("autofirst") && AutoDeals > 0) AutoDeals--;
            lot.State = LotState.Building;
            lot.Mode = def.CanAuto ? m : Mode.Human;
            lot.Progress = 0;
            OpenLots();
            Read();
            return true;
        }

        // hand a built facility to the AI (costs half its price) or back to people (free, needs workers)
        public int ConvertCost(SettleLot lot) => lot.Mode == Mode.Human ? (int)Math.Round(SettleContent.Def(lot.Kind).Cost * 0.5f) : 0;
        public bool CanConvert(SettleLot lot, out string why)
        {
            why = null;
            var def = lot == null ? null : SettleContent.Def(lot.Kind);
            if (Over || PendingEvent != null) why = "지금은 바꿀 수 없습니다.";
            else if (def == null || !def.CanAuto || lot.State != LotState.Built) why = "바꿀 수 있는 시설이 아닙니다.";
            else if (Materials < ConvertCost(lot)) why = $"자재가 {ConvertCost(lot) - (int)Materials} 모자랍니다.";
            return why == null;
        }
        public bool Convert(SettleLot lot)
        {
            if (!CanConvert(lot, out _)) return false;
            Materials -= ConvertCost(lot);
            lot.Mode = lot.Mode == Mode.Human ? Mode.Auto : Mode.Human;
            Read();
            return true;
        }

        // ------------------------------------------------------------------ rules and answers

        public bool CanEnact(RuleDef r, out string why)
        {
            why = null;
            if (Rules.Contains(r.Id)) why = "이미 시행 중입니다.";
            else if (r.Excludes != null && Rules.Contains(r.Excludes)) why = $"'{SettleContent.Rule(r.Excludes).Name}'과 함께 시행할 수 없습니다.";
            else if (!RuleReady) why = $"다음 원칙은 {RuleReadyWeek - Week}주 뒤에 정할 수 있습니다.";
            else if (PendingEvent != null) why = "먼저 사건에 답해야 합니다.";
            return why == null;
        }

        public bool Enact(string id)
        {
            var r = SettleContent.Rule(id);
            if (r == null || !CanEnact(r, out _)) return false;
            Rules.Add(id);
            SatisfactionShift += r.Satisfaction;
            PurposeShift += r.Purpose;
            RuleReadyWeek = Week + SettleContent.RuleCooldown;
            Say($"운영 원칙 '{r.Name}'을 시행합니다.");
            Read();
            return true;
        }

        public void AddTemp(float sat, float purpose, int weeks) => temps.Add((sat, purpose, Week + weeks));
        public void AddTempHomes(int homes, int weeks) => tempHomes.Add((homes, Week + weeks));
        public void AddOutputCut(float cut, int weeks) => outputCuts.Add((cut, Week + weeks));
        public void Delay(int people, int weeks) => delayed.Add((people, Week + weeks));

        public bool Allowed(ChoiceDef c) => c.Allowed == null || c.Allowed(this);

        public void Answer(int choice)
        {
            var ev = PendingEvent;
            if (ev == null || choice < 0 || choice >= ev.Choices.Length || !Allowed(ev.Choices[choice])) return;
            PendingEvent = null;
            ev.Choices[choice].Apply(this);
            Say($"{ev.Title}: {ev.Choices[choice].Text}.");
            Read();
        }

        // a wave found too few homes: its own event, built for the number of people left without one
        EventDef ShortageEvent(WaveDef w, int short_)
        {
            return new EventDef
            {
                Id = "short" + w.Week, Title = $"집이 {short_:N0}명분 모자랍니다", Who = "c06",
                Text = $"{w.Who} {w.People:N0}명이 도착했습니다. 그중 {short_:N0}명이 들어갈 집이 없습니다. 오늘 밤 이 사람들이 어디서 잘지 정해야 합니다.",
                Choices = new[]
                {
                    new ChoiceDef { Text = "기존 주민의 집에 나눠 삽니다", Effect = "6주 동안 집 문제를 덮지만 만족 -8", Apply = s => { s.AddTempHomes(short_, 6); s.AddTemp(-8, 0, 6); } },
                    new ChoiceDef { Text = "AI 센터 광장에 임시 막사를 세웁니다", Effect = $"자재 -30, 6주 동안 만족 -4", Allowed = s => s.Materials >= 30, Apply = s => { s.Materials -= 30; s.AddTempHomes(short_, 6); s.AddTemp(-4, 0, 6); } },
                    new ChoiceDef { Text = "집이 없는 사람은 4주 뒤에 들어오게 합니다", Effect = "바깥 수용소에서 기다립니다. 만족 -2(가족이 갈라집니다)", Apply = s => { s.Population -= short_; s.Workers -= (int)(short_ * s.WorkShare); s.Delay(short_, 4); s.AddTemp(-2, 0, 6); } },
                },
            };
        }

        public int HomesPerBlock => 400 + (Rules.Contains("shelter") ? SettleContent.ShelterExtra : 0);
        float WorkShare => Rules.Contains("select") ? SettleContent.SelectedWorkingShare : SettleContent.WorkingShare;

        // ------------------------------------------------------------------ reading the city

        public SettleNow Read()
        {
            var n = new SettleNow { Population = Population };
            float cut = outputCuts.Where(c => c.until > Week).Sum(c => c.cut);
            n.TempHomes = tempHomes.Where(t => t.until > Week).Sum(t => t.homes);
            n.Homes = Lots.Count(l => l.Kind == Kind.Home && l.State == LotState.Built) * HomesPerBlock + n.TempHomes;
            n.Homeless = Math.Max(0, Population - n.Homes);

            var built = Lots.Where(l => l.State == LotState.Built && SettleContent.Def(l.Kind) != null).ToList();
            n.Labour = Workers;
            foreach (var l in built)
            {
                var d = SettleContent.Def(l.Kind);
                n.PowerUsed += d.PowerUse + (l.Mode == Mode.Auto && l.Kind != Kind.Power ? SettleContent.AutoExtraPower : 0);
                if (l.Mode == Mode.Human) n.Jobs += d.Workers;
                if (d.CanAuto) { n.FacilityCount++; if (l.Mode == Mode.Auto) n.AutoCount++; }
            }
            n.Employed = Math.Min(n.Labour, n.Jobs);
            n.Idle = Math.Max(0, n.Labour - n.Jobs);
            n.IdleShare = n.Labour > 0 ? n.Idle / (float)n.Labour : 0;
            n.Staffing = n.Jobs > 0 ? Math.Min(1f, n.Labour / (float)n.Jobs) : 1f;
            n.AutoShare = n.FacilityCount > 0 ? n.AutoCount / (float)n.FacilityCount : 0;
            float rules = (Rules.Contains("overtime") ? SettleContent.OvertimeBoost : 0) - (Rules.Contains("commons") ? SettleContent.CommonsCut : 0);
            n.HumanOutput = n.Staffing * (0.7f + 0.3f * Purpose / 100f) * (1 + rules);

            // power first (plants run before anything else), then the rest scaled by how much of their power arrives
            foreach (var l in built.Where(l => l.Kind == Kind.Power))
                n.PowerMade += SettleContent.Def(l.Kind).MakesPower * (l.Mode == Mode.Auto ? 1f : n.HumanOutput) * (1 - cut);
            n.PowerRatio = n.PowerUsed > 0 ? Math.Min(1f, n.PowerMade / n.PowerUsed) : 1f;

            float pop = Math.Max(1, Population);
            n.MaterialIncome = SettleContent.UnionSupply + IncomeShift - (Rules.Contains("together") ? 4 : 0);
            foreach (var l in built)
            {
                var d = SettleContent.Def(l.Kind);
                float o = (l.Mode == Mode.Auto ? 1f : n.HumanOutput) * n.PowerRatio * (1 - cut);
                n.MaterialIncome += d.MakesMaterials * o;
                if (l.Kind == Kind.Shop) n.Goods += d.Covers * o / pop;
                if (l.Kind == Kind.Care) n.Care += d.Covers * o / pop;
                if (l.Kind == Kind.Culture) { if (l.Mode == Mode.Human) n.Culture += d.Covers * o / pop; else n.AutoCulture += d.Covers * o / pop; }
            }
            n.Goods += DeliveryCover;
            // a listless city needs more care: under purpose 50 each point adds 1% to the care people need
            n.CareNeed = 1 + Math.Max(0, 50 - Purpose) / 100f;
            n.Care /= n.CareNeed;

            n.Crews = SettleContent.BaseCrews + ExtraCrews + Population / SettleContent.PeoplePerCrew;
            int building = Lots.Count(l => l.State == LotState.Building);
            n.Building = Math.Min(building, n.Crews);
            n.Waiting = building - n.Building;

            // what the residents feel: the targets their satisfaction and purpose move toward each week
            void S(string part, float v) { if (Math.Abs(v) >= 0.5f) n.SatisfactionParts.Add((part, v)); }
            void P(string part, float v) { if (Math.Abs(v) >= 0.5f) n.PurposeParts.Add((part, v)); }
            S("기본", 72);
            S("집 없는 사람", -Math.Min(60, n.Homeless / pop * 150));
            S("전력 부족", -(1 - n.PowerRatio) * 80);
            S("진료·돌봄 부족", -(1 - Math.Min(1, n.Care)) * 22);
            S("생필품 부족", -(1 - Math.Min(1, n.Goods)) * 18);
            S("AI 맞춤 오락", Math.Min(1, n.AutoCulture) * 6);
            S("운영 원칙", SatisfactionShift);
            S("최근 일", temps.Where(t => t.until > Week).Sum(t => t.sat));
            P("기본", 74);
            P("일 없는 사람", -n.IdleShare * 90);
            P("AI가 맡은 시설", -n.AutoShare * 12);
            P("모일 곳 부족", -(1 - Math.Min(1, n.Culture)) * 14);
            P("운영 원칙과 결정", PurposeShift);
            P("최근 일", temps.Where(t => t.until > Week).Sum(t => t.purpose));
            n.SatisfactionTarget = Clamp(n.SatisfactionParts.Sum(p => p.value));
            n.PurposeTarget = Clamp(n.PurposeParts.Sum(p => p.value));
            Now = n;
            return n;
        }

        static float Clamp(float v) => Math.Max(0, Math.Min(100, v));

        // ------------------------------------------------------------------ the week

        public void EndWeek()
        {
            if (Over || PendingEvent != null) return;
            var n = Read();

            // construction: the nearest started lots first, one crew each
            int crews = n.Crews;
            float speed = Rules.Contains("together") && n.Idle >= 300 ? 1.5f : 1f;
            foreach (var lot in Lots.Where(l => l.State == LotState.Building).OrderByDescending(l => l.Started).ThenBy(l => l.Distance))
            {
                if (crews <= 0) break;
                crews--;
                lot.Started = true;
                lot.Progress += speed;
                var def = SettleContent.Def(lot.Kind);
                if (lot.Progress >= def.Weeks)
                {
                    lot.State = LotState.Built;
                    Say($"{def.Name} 완공" + (def.CanAuto ? (lot.Mode == Mode.Auto ? " (AI 운영)." : " (사람 운영).") : "."));
                    Finished?.Invoke(lot);
                }
            }
            OpenLots();

            Materials += n.MaterialIncome;
            Satisfaction += (n.SatisfactionTarget - Satisfaction) * 0.3f;
            Purpose += (n.PurposeTarget - Purpose) * 0.25f;
            Week++;

            // arrivals: a wave this week, and people who waited outside
            int back = delayed.Where(d => d.week <= Week).Sum(d => d.people);
            delayed.RemoveAll(d => d.week <= Week);
            if (back > 0) { Population += back; Workers += (int)(back * WorkShare); Say($"바깥에서 기다리던 {back:N0}명이 들어왔습니다."); }
            var wave = SettleContent.Waves.FirstOrDefault(w => w.Week == Week);
            if (wave != null)
            {
                Population += wave.People;
                Workers += (int)(wave.People * WorkShare);
                Say($"{wave.Who} {wave.People:N0}명이 도착했습니다.");
                Arrived?.Invoke(wave);
            }
            n = Read();
            PeakHomeless = Math.Max(PeakHomeless, n.Homeless);
            if (wave != null && n.Homeless > 0)
                PendingEvent = ShortageEvent(wave, n.Homeless);

            lowWeeks = Satisfaction < SettleContent.FailSatisfaction ? lowWeeks + 1 : 0;
            if (lowWeeks >= SettleContent.FailWeeks) { Finish(false); return; }
            if (Week > SettleContent.Weeks) { Finish(true); return; }

            if (PendingEvent == null)
                foreach (var ev in SettleContent.Events)
                    if (!Fired.Contains(ev.Id) && ev.When(this)) { Fired.Add(ev.Id); PendingEvent = ev; break; }
            if (PendingEvent != null) Say($"[사건] {PendingEvent.Title}");
            Voice(n);
        }

        // the week's biggest trouble, in a resident's words
        public string LastVoice, LastVoiceWho;
        void Voice(SettleNow n)
        {
            string trouble = n.Homeless > 0 ? "homeless" : n.PowerRatio < 0.95f ? "power" : n.IdleShare > 0.15f ? "idle"
                : n.Staffing < 0.85f ? "labour" : n.Care < 0.8f ? "care" : n.Goods < 0.8f ? "goods" : Purpose < 50 ? "purpose" : "fine";
            var lines = SettleContent.Voices.Where(v => v.trouble == trouble).ToArray();
            var pick = lines[Week % lines.Length];
            LastVoice = pick.line; LastVoiceWho = pick.who;
        }

        void Finish(bool reachedEnd)
        {
            Over = true;
            var n = Read();
            int automated = n.AutoCount;
            if (!reachedEnd)
            {
                Passed = false;
                EndTitle = "세계연합이 운영을 회수했습니다";
                EndText = $"주민 만족이 {SettleContent.FailWeeks}주 넘게 {SettleContent.FailSatisfaction}을 밑돌았습니다. 세계연합은 섹터 알파의 운영을 사람 위원회에 돌려주었습니다.";
            }
            else
            {
                Passed = n.Homeless == 0 && Satisfaction >= SettleContent.PassSatisfaction;
                EndTitle = Passed ? "섹터 알파는 2072년에도 LEVIATHAN이 운영합니다" : "세계연합은 다음 해를 망설입니다";
                string life = Passed ? "모든 주민이 집에 삽니다." : n.Homeless > 0 ? $"{n.Homeless:N0}명이 아직 집이 없습니다." : $"주민 만족이 {Satisfaction:0}에 머뭅니다.";
                string mood = Purpose >= 60 ? "저녁 광장에는 사람이 많습니다. 사람들은 내일 할 일을 이야기합니다."
                    : Purpose >= 40 ? "광장은 반쯤 찹니다. 일이 있는 사람과 없는 사람의 저녁이 다릅니다."
                    : "광장은 조용합니다. 사람들은 편하게 살지만, 내일 무엇을 할지 묻지 않습니다.";
                EndText = $"주민 {Population:N0}명. {life} 시설 {n.FacilityCount}곳 중 {automated}곳을 AI가 운영합니다. 일 없는 주민은 {n.Idle:N0}명입니다. {mood}";
            }
            Say(EndTitle + ".");
        }
    }
}

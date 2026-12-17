using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops.Chain
{
    // First test of the linkage-and-chain model (docs/CHAIN_MODEL.md, part 1 §9): two districts (commerce, homes)
    // × five groups, three flows (money, footfall, mood), three kinds of places and three levers.
    // Flows move smoothly; discrete things (a place closing, where its regulars go, a gathering) branch by chance.
    // The indices are only readings of the state. Kept apart from OpsSession until the model proves itself.
    public enum PlaceKind
    {
        Shop,   // 가게·식당
        Night,  // 밤 가게
        Studio, // 배움·창작 공간
    }

    public sealed class Layer
    {
        public int Zone;
        public Group Group;
        public float Pop, BasePop;
        public float Mood, BaseMood;
        public float Aspiration = ChainSim.BaseAspiration;
        public float Dependence = ChainSim.BaseDependence;
        // Work against the start (1 = as at the start) and income against the start.
        public float Work = 1f, Income = 1f;
        // Leisure visits achieved against the start.
        public float Leisure = 1f;
        public float BaseVisits;
        // Left behind by branches: going out less at night, a pull to the other district's night spots,
        // more time at home, and a fading mood change (with the note that caused it).
        public float NightHabit = 1f, AwayPull, StayHome, Shock;
        public int ShockSource = -1;
    }

    public sealed class Place
    {
        public int Zone;
        public PlaceKind Kind;
        public int Count, BaseCount;
        // Unstaffed AI shops among the shops: they draw customers but pay no merchant.
        public int Kiosks;
        public float Visits, BaseVisits, Spend, BaseSpend;
        // Revenue per (human-run) place.
        public float Revenue, BaseRevenue;
        // Revenue against the start, smoothed: places close when it stays low, open when it stays high.
        public float Health = 1f;
        public int LowWeeks, HighWeeks;
        public int FirstClose = -1;
    }

    // What a run looks like at the end: the indices as readings, plus what the society became.
    public struct Face
    {
        public float Happiness, Stability, Aspiration, Variety, RealAutonomy;

        public float[] ToArray() => new[] { Happiness, Stability, Aspiration, Variety, RealAutonomy };

        public static readonly string[] Names = { "행복", "안정", "열망", "장소 다양성", "실질 자율성" };
    }

    public sealed class ChainSim
    {
        public const int Zones = 2, Kinds = 3;
        public const float BaseAspiration = 60f, BaseDependence = 0.15f;
        // Weekly visits per person at the start (Group order × PlaceKind).
        static readonly float[,] Weight =
        {
            { 1.0f, 1.2f, 0.4f },  // 청년
            { 1.0f, 0.6f, 0.1f },  // 노동자
            { 0.6f, 0.3f, 0.1f },  // 상인
            { 1.2f, 0.05f, 0.2f }, // 노인
            { 1.4f, 0.15f, 0.3f }, // 학부모
        };
        static readonly float[] Price = { 10f, 15f, 8f };
        static readonly float[] StartMood = { 54f, 52f, 56f, 55f, 55f };
        static readonly int[,] StartCount = { { 30, 12, 4 }, { 10, 2, 3 } };
        // Society.Zones indices the two test districts take their people from.
        static readonly int[] SourceZone = { 1, 3 };
        const float HomeBias = 1.5f, CurfewOpen = 0.35f;

        public readonly ChainLog Log = new ChainLog();
        public readonly List<Layer> Layers = new List<Layer>();
        public readonly Place[,] Places = new Place[Zones, Kinds];
        readonly Rng rng;
        public int Week;

        // Levers.
        public readonly bool[] Curfew = new bool[Zones];
        public float Delivery;
        public bool JobMatch;

        public readonly float[] Tension = new float[Zones];
        readonly float[] extra = new float[Zones];
        readonly int[] extraSource = { -1, -1 };
        readonly int[] lastGathering = { -99, -99 };
        public int Gatherings;
        public readonly List<int> Branches = new List<int>();

        public static string ZoneName(int z) => z == 0 ? "상업 지구" : "주거 지구";
        public static string KindName(PlaceKind k) => k == PlaceKind.Shop ? "가게·식당" : k == PlaceKind.Night ? "밤 가게" : "배움·창작 공간";
        static string GroupName(Group g) => Society.Get(g).Name;

        public ChainSim(ulong seed)
        {
            rng = new Rng(seed * 2654435761UL + 17UL);
            for (int z = 0; z < Zones; z++)
            {
                var src = Society.Zones[SourceZone[z]];
                foreach (var g in Society.Groups)
                {
                    float pop = src.Population * src.Mix[(int)g];
                    Layers.Add(new Layer { Zone = z, Group = g, Pop = pop, BasePop = pop, Mood = StartMood[(int)g], BaseMood = StartMood[(int)g] });
                }
                for (int k = 0; k < Kinds; k++)
                    Places[z, k] = new Place { Zone = z, Kind = (PlaceKind)k, Count = StartCount[z, k], BaseCount = StartCount[z, k] };
            }
            var f = Compute(Off.None);
            for (int z = 0; z < Zones; z++)
                for (int k = 0; k < Kinds; k++)
                {
                    var p = Places[z, k];
                    p.Visits = p.BaseVisits = f.Visits[z, k];
                    p.Spend = p.BaseSpend = f.Spend[z, k];
                    p.Revenue = p.BaseRevenue = RevenueOf(p, f, Off.None);
                }
            for (int i = 0; i < Layers.Count; i++)
                Layers[i].BaseVisits = f.LayerVisits[i];
        }

        // ----- levers -----

        public void SetCurfew(int zone, bool on)
        {
            if (Curfew[zone] == on)
                return;
            Curfew[zone] = on;
            Log.Add(Week, "lever:curfew:" + zone, $"정책: {ZoneName(zone)} 영업 시간 규제 {(on ? "시작" : "해제")}");
        }

        public void SetDelivery(float level)
        {
            level = Math.Max(0f, Math.Min(1f, level));
            if (Math.Abs(level - Delivery) < 0.001f)
                return;
            Delivery = level;
            Log.Add(Week, "lever:delivery", $"정책: AI 배송 {level * 100f:0}%");
        }

        public void SetJobMatch(bool on)
        {
            if (JobMatch == on)
                return;
            JobMatch = on;
            Log.Add(Week, "lever:jobmatch", $"정책: 맞춤 구직 {(on ? "시작" : "중단")}");
        }

        // ----- flows -----

        // Parts of the state a counterfactual puts back to how they were at the start (for tracing causes).
        [Flags]
        enum Off
        {
            None = 0,
            Curfew0 = 1,
            Curfew1 = 2,
            Delivery = 4,
            Income = 8,
            Counts = 16,
            Aspiration = 32,
            Habit = 64,
            Pop = 128,
        }

        static readonly (Off Flag, string Source)[] VisitCauses =
        {
            (Off.Curfew0, "lever:curfew:0"),
            (Off.Curfew1, "lever:curfew:1"),
            (Off.Delivery, "lever:delivery"),
            (Off.Counts, "count:*"),
            (Off.Aspiration, "asp:*"),
            (Off.Habit, "branch:night:*"),
            (Off.Pop, "pop:*"),
            (Off.Income, "income:*"),
        };

        sealed class Flows
        {
            public readonly float[,] Visits = new float[Zones, Kinds];
            public readonly float[,] Spend = new float[Zones, Kinds];
            public float[] LayerVisits;
            public readonly float[] Avail = new float[Kinds];
        }

        float Attract(int z, int k, Off off)
        {
            var p = Places[z, k];
            float count = (off & Off.Counts) != 0 ? p.BaseCount : p.Count + (k == (int)PlaceKind.Shop ? p.Kiosks : 0);
            bool curfew = k == (int)PlaceKind.Night && Curfew[z] && (off & (z == 0 ? Off.Curfew0 : Off.Curfew1)) == 0;
            return count * (curfew ? CurfewOpen : 1f);
        }

        static float LeisureTime(Layer l, float work)
        {
            bool works = l.Group == Group.Youth || l.Group == Group.Workers || l.Group == Group.Merchants;
            return works ? 1f + 0.5f * (1f - Math.Min(1f, work)) : 1f;
        }

        Flows Compute(Off off)
        {
            var f = new Flows { LayerVisits = new float[Layers.Count] };
            var a = new float[Zones];
            for (int k = 0; k < Kinds; k++)
            {
                float sum = 0f, baseSum = 0f;
                for (int z = 0; z < Zones; z++)
                {
                    sum += Attract(z, k, off);
                    baseSum += Places[z, k].BaseCount;
                }
                float avail = baseSum > 0f ? Math.Min(1.15f, (float)Math.Sqrt(sum / baseSum)) : 0f;
                f.Avail[k] = avail;
                for (int i = 0; i < Layers.Count; i++)
                {
                    var l = Layers[i];
                    float mod = 1f;
                    if (k == (int)PlaceKind.Shop && (off & Off.Delivery) == 0)
                        mod *= 1f - 0.35f * Delivery;
                    if (k == (int)PlaceKind.Night && (off & Off.Habit) == 0)
                        mod *= l.NightHabit;
                    if (k == (int)PlaceKind.Studio && (off & Off.Aspiration) == 0)
                        mod *= l.Aspiration / BaseAspiration;
                    float time = (off & Off.Income) != 0 ? 1f : LeisureTime(l, l.Work);
                    float pop = (off & Off.Pop) != 0 ? l.BasePop : l.Pop;
                    float perPerson = Weight[(int)l.Group, k] * mod * time * avail;
                    f.LayerVisits[i] += perPerson;
                    float denom = 0f;
                    for (int z = 0; z < Zones; z++)
                    {
                        float pull = z == l.Zone ? HomeBias : 1f;
                        if (k == (int)PlaceKind.Night && z != l.Zone && (off & Off.Habit) == 0)
                            pull *= 1f + l.AwayPull;
                        a[z] = Attract(z, k, off) * pull;
                        denom += a[z];
                    }
                    if (denom <= 0f)
                        continue;
                    float spendPerVisit = Price[k] * ((off & Off.Income) != 0 ? 1f : (float)Math.Pow(l.Income, 0.8));
                    for (int z = 0; z < Zones; z++)
                    {
                        float v = pop * perPerson * a[z] / denom;
                        f.Visits[z, k] += v;
                        f.Spend[z, k] += v * spendPerVisit;
                    }
                }
            }
            return f;
        }

        float RevenueOf(Place p, Flows f, Off off)
        {
            int count = (off & Off.Counts) != 0 ? p.BaseCount : p.Count;
            int kiosks = (off & Off.Counts) != 0 ? 0 : p.Kiosks;
            if (count <= 0)
                return 0f;
            // Kiosks take their share of the customers; the rest is split among the human-run places.
            return f.Spend[p.Zone, (int)p.Kind] / (count + kiosks);
        }

        // ----- the week -----

        public void Run(int weeks)
        {
            for (int i = 0; i < weeks; i++)
                Step();
        }

        public void Step()
        {
            Week++;
            var f = Compute(Off.None);
            var alts = VisitCauses.Select(c => (c.Source, Flows: Compute(c.Flag))).ToList();
            UpdatePlaces(f, alts);
            UpdateWork();
            UpdateMood(f);
            UpdateTension();
            PlaceBranches();
            GatheringBranches();
        }

        void UpdatePlaces(Flows f, List<(string Source, Flows Flows)> alts)
        {
            for (int z = 0; z < Zones; z++)
                for (int k = 0; k < Kinds; k++)
                {
                    var p = Places[z, k];
                    p.Visits = f.Visits[z, k];
                    p.Spend = f.Spend[z, k];
                    p.Revenue = RevenueOf(p, f, Off.None);
                    float ratio = p.BaseRevenue > 0f ? p.Revenue / p.BaseRevenue : 1f;
                    p.Health += 0.35f * (ratio - p.Health);
                    string where = $"{ZoneName(z)} {KindName(p.Kind)}";

                    var visitTerms = new List<Term>();
                    foreach (var alt in alts)
                    {
                        float other = alt.Flows.Visits[z, k];
                        if (other > 0f && p.Visits > 0f)
                            visitTerms.Add(new Term(alt.Source, (float)Math.Log(p.Visits / other)));
                    }
                    Log.Check(Week, $"visits:{z}:{k}", where + " 발길", true, 0.15f, p.Visits, p.BaseVisits, visitTerms);

                    if (p.Count > 0 && p.Visits > 0f && p.BaseVisits > 0f)
                    {
                        float visitPart = (float)Math.Log(p.Visits / p.BaseVisits);
                        float pricePart = (float)Math.Log((p.Spend / p.Visits) / (p.BaseSpend / p.BaseVisits));
                        float total = (float)Math.Log(Math.Max(1e-4f, ratio));
                        var revTerms = new List<Term>
                        {
                            new Term($"visits:{z}:{k}", visitPart),
                            new Term("income:*", pricePart),
                            new Term($"count:{z}:{k}", total - visitPart - pricePart),
                        };
                        Log.Check(Week, $"rev:{z}:{k}", where + " 가게당 매출", true, 0.15f, p.Revenue, p.BaseRevenue, revTerms);
                    }
                }
        }

        float StaffFactor()
        {
            float now = 0f, start = 0f;
            for (int z = 0; z < Zones; z++)
            {
                now += Places[z, 0].Count + Places[z, 1].Count + 0.5f * Places[z, 2].Count;
                start += Places[z, 0].BaseCount + Places[z, 1].BaseCount + 0.5f * Places[z, 2].BaseCount;
            }
            return now / start;
        }

        float MerchantRevenue(int z, bool atStart)
        {
            float sum = 0f;
            for (int k = 0; k < 2; k++)
            {
                var p = Places[z, k];
                sum += atStart ? p.BaseRevenue * p.BaseCount : p.Revenue * p.Count;
            }
            return sum;
        }

        void UpdateWork()
        {
            float staff = StaffFactor();
            foreach (var l in Layers)
            {
                var terms = new List<Term>();
                switch (l.Group)
                {
                    case Group.Workers:
                        l.Work = 0.7f * staff + 0.3f * (1f - 0.8f * Delivery) + (JobMatch ? 0.05f : 0f);
                        terms.Add(new Term("count:*", 0.7f * (staff - 1f)));
                        terms.Add(new Term("lever:delivery", -0.24f * Delivery));
                        terms.Add(new Term("lever:jobmatch", JobMatch ? 0.05f : 0f));
                        break;
                    case Group.Youth:
                        l.Work = Math.Min(1.3f, 0.6f * staff + 0.4f + (JobMatch ? 0.2f : 0f));
                        terms.Add(new Term("count:*", 0.6f * (staff - 1f)));
                        terms.Add(new Term("lever:jobmatch", JobMatch ? 0.2f : 0f));
                        break;
                    case Group.Merchants:
                        float start = MerchantRevenue(l.Zone, true);
                        l.Work = start > 0f ? MerchantRevenue(l.Zone, false) / start : 1f;
                        terms.Add(new Term($"best:rev:{l.Zone}:0|rev:{l.Zone}:1|count:{l.Zone}:0|count:{l.Zone}:1", l.Work - 1f));
                        break;
                    default:
                        l.Work = 1f;
                        break;
                }
                l.Income = l.Group == Group.Elderly || l.Group == Group.Parents ? 1f : 0.4f + 0.6f * l.Work;
                if (l.Group != Group.Elderly && l.Group != Group.Parents)
                    Log.Check(Week, $"income:{l.Zone}:{(int)l.Group}", $"{ZoneName(l.Zone)} {GroupName(l.Group)} 소득", true, 0.1f, l.Income, 1f, terms);
            }
        }

        void UpdateMood(Flows f)
        {
            float studioAvail = f.Avail[(int)PlaceKind.Studio];
            var zoneAvg = new float[Zones];
            var zonePop = new float[Zones];
            foreach (var l in Layers)
            {
                zoneAvg[l.Zone] += l.Mood * l.Pop;
                zonePop[l.Zone] += l.Pop;
            }
            for (int z = 0; z < Zones; z++)
                zoneAvg[z] /= Math.Max(1f, zonePop[z]);

            for (int i = 0; i < Layers.Count; i++)
            {
                var l = Layers[i];
                int g = (int)l.Group;
                bool homebound = l.Group == Group.Elderly || l.Group == Group.Parents;
                l.Leisure = l.BaseVisits > 0f ? f.LayerVisits[i] / l.BaseVisits : 1f;
                int extraNight = Math.Max(0, Places[l.Zone, 1].Count - Places[l.Zone, 1].BaseCount);

                // Each part of where the mood is heading, with what it comes from.
                var parts = new List<Term>
                {
                    new Term($"income:{l.Zone}:{g}", 30f * (l.Income - 1f)),
                    new Term($"best:visits:{l.Zone}:0|visits:{l.Zone}:1|visits:{l.Zone}:2|visits:{1 - l.Zone}:1", 12f * (Math.Min(1.2f, l.Leisure) - 1f)),
                    new Term("lever:delivery", Delivery * (homebound ? 8f : l.Group == Group.Youth ? 3f : 0f)),
                    new Term("lever:curfew:" + l.Zone, homebound && Curfew[l.Zone] ? 5f : 0f),
                    new Term($"count:{l.Zone}:1", homebound ? -Math.Min(12f, 3f * extraNight) : 0f),
                    new Term("lever:jobmatch", l.Group == Group.Youth && JobMatch ? 4f : 0f),
                    new Term(l.ShockSource >= 0 ? Log.Get(l.ShockSource).Key : "", l.Shock),
                };
                float target = l.BaseMood + parts.Sum(t => t.Amount);
                float pull = 0.06f * (zoneAvg[l.Zone] - l.Mood) + 0.02f * (zoneAvg[1 - l.Zone] - l.Mood);
                l.Mood += 0.25f * (target - l.Mood) + pull + (rng.Value() - 0.5f) * 1.2f;
                l.Mood = Math.Max(0f, Math.Min(100f, l.Mood));
                l.Shock *= 0.8f;
                Log.Check(Week, $"mood:{l.Zone}:{g}", $"{ZoneName(l.Zone)} {GroupName(l.Group)} 기분", false, 6f, l.Mood, l.BaseMood, parts);

                // Aspiration: wanting × believing effort pays. Assigned careers wear it down; places to learn and make keep it up.
                var aspParts = new List<Term>
                {
                    new Term("lever:jobmatch", l.Group == Group.Youth && JobMatch ? -22f : 0f),
                    new Term($"count:*:2", 15f * (studioAvail - 1f)),
                };
                float aspTarget = BaseAspiration + aspParts.Sum(t => t.Amount);
                l.Aspiration += 0.05f * (aspTarget - l.Aspiration);
                Log.Check(Week, $"asp:{l.Zone}:{g}", $"{ZoneName(l.Zone)} {GroupName(l.Group)} 열망", false, 6f, l.Aspiration, BaseAspiration, aspParts);

                float depTarget = BaseDependence + Delivery * (homebound ? 0.4f : 0.25f) + (l.Group == Group.Youth && JobMatch ? 0.25f : 0f) + l.StayHome;
                l.Dependence += 0.08f * (Math.Min(1f, depTarget) - l.Dependence);
            }
        }

        void UpdateTension()
        {
            for (int z = 0; z < Zones; z++)
            {
                float pop = Layers.Where(l => l.Zone == z).Sum(l => l.Pop);
                var parts = new List<Term>();
                float sum = 0f;
                foreach (var l in Layers.Where(l => l.Zone == z))
                {
                    float part = l.Pop / pop * Math.Max(0f, 50f - l.Mood) * 4f;
                    parts.Add(new Term($"mood:{z}:{(int)l.Group}", part));
                    sum += part;
                }
                parts.Add(new Term(extraSource[z] >= 0 ? Log.Get(extraSource[z]).Key : "", extra[z]));
                Tension[z] = Math.Max(0f, Math.Min(100f, sum + extra[z]));
                extra[z] *= 0.85f;
                Log.Check(Week, $"tension:{z}", $"{ZoneName(z)} 긴장", false, 10f, Tension[z], 0f, parts);
            }
        }

        // ----- branches -----

        ChainNote Branch(string key, string text, int parent, List<(string Label, float Weight)> options)
        {
            float total = options.Sum(o => Math.Max(0f, o.Weight));
            var chances = options.Select(o => (o.Label, Chance: Math.Max(0f, o.Weight) / total)).ToList();
            float roll = rng.Value(), acc = 0f;
            int picked = chances.Count - 1;
            for (int i = 0; i < chances.Count; i++)
            {
                acc += chances[i].Chance;
                if (roll < acc)
                {
                    picked = i;
                    break;
                }
            }
            var note = Log.Add(Week, key, text + " → " + chances[picked].Label, new[] { parent });
            note.Options = chances;
            note.Picked = picked;
            Branches.Add(note.Id);
            return note;
        }

        void PlaceBranches()
        {
            for (int z = 0; z < Zones; z++)
                for (int k = 0; k < Kinds; k++)
                {
                    var p = Places[z, k];
                    string where = $"{ZoneName(z)} {KindName(p.Kind)}";
                    p.LowWeeks = p.Health < 0.75f ? p.LowWeeks + 1 : 0;
                    p.HighWeeks = p.Health > 1.25f ? p.HighWeeks + 1 : 0;
                    int revNote = Log.Latest($"rev:{z}:{k}");
                    if (p.LowWeeks >= 3 && p.Count > 0 && rng.Chance(0.3f))
                    {
                        p.Count--;
                        p.LowWeeks = 0;
                        if (p.FirstClose < 0)
                            p.FirstClose = Week;
                        var closed = Log.Add(Week, $"count:{z}:{k}", $"{where} 1곳 폐업 ({p.Count + 1} → {p.Count}곳)", new[] { revNote });
                        if (p.Kind == PlaceKind.Night)
                            NightClosed(z, closed.Id);
                        else if (p.Kind == PlaceKind.Shop)
                            ShopClosed(z, closed.Id);
                    }
                    else if (p.HighWeeks >= 4 && rng.Chance(0.25f))
                    {
                        p.Count++;
                        p.HighWeeks = 0;
                        Log.Add(Week, $"count:{z}:{k}", $"{where} 새로 문 엶 ({p.Count - 1} → {p.Count}곳)", new[] { revNote });
                    }
                }
        }

        Layer LayerOf(int z, Group g) => Layers[z * Society.Groups.Length + (int)g];

        // Where the regulars of a closed night spot go (docs/CHAIN_MODEL.md §4-1).
        void NightClosed(int z, int closedNote)
        {
            var youth = LayerOf(z, Group.Youth);
            var other = Places[1 - z, 1];
            float otherOpen = Attract(1 - z, 1, Off.None) / Math.Max(1f, other.BaseCount);
            var note = Branch($"branch:night:{z}", $"{ZoneName(z)} 밤 가게 단골들", closedNote, new List<(string, float)>
            {
                ($"{ZoneName(1 - z)}로 옮겨 감", 45f * (0.3f + otherOpen) / 1.3f),
                ("집에 머묾", 30f * (1f + youth.Dependence)),
                ("빈 창고에서 허가 없는 밤 모임", 15f * (1f + Tension[z] / 40f)),
                ("사장이 공방으로 다시 엶", 10f * (float)Math.Pow(youth.Aspiration / BaseAspiration, 2)),
            });
            switch (note.Picked)
            {
                case 0:
                    youth.AwayPull = Math.Min(1f, youth.AwayPull + 0.3f);
                    break;
                case 1:
                    youth.NightHabit *= 0.9f;
                    youth.StayHome += 0.04f;
                    youth.Shock -= 2f;
                    youth.ShockSource = note.Id;
                    break;
                case 2:
                    extra[z] += 12f;
                    extraSource[z] = note.Id;
                    youth.Shock += 2f;
                    youth.ShockSource = note.Id;
                    break;
                default:
                    var studio = Places[z, 2];
                    studio.Count++;
                    Log.Add(Week, $"count:{z}:2", $"{ZoneName(z)} 배움·창작 공간 새로 문 엶 ({studio.Count - 1} → {studio.Count}곳)", new[] { note.Id });
                    break;
            }
        }

        void ShopClosed(int z, int closedNote)
        {
            var merchants = LayerOf(z, Group.Merchants);
            var note = Branch($"branch:shop:{z}", $"{ZoneName(z)} 문 닫은 가게의 상인", closedNote, new List<(string, float)>
            {
                ("다른 일자리를 찾음", 45f),
                ("도시를 떠남", 25f * (1f + Math.Max(0f, 50f - merchants.Mood) / 25f)),
                ("무인 AI 가게로 바뀜", 30f * (0.5f + Delivery)),
            });
            switch (note.Picked)
            {
                case 0:
                    merchants.Shock -= 2f;
                    merchants.ShockSource = note.Id;
                    break;
                case 1:
                    float left = Math.Min(merchants.Pop * 0.03f, 25f);
                    merchants.Pop -= left;
                    merchants.Shock -= 3f;
                    merchants.ShockSource = note.Id;
                    Log.Add(Week, $"pop:{z}:{(int)Group.Merchants}", $"{ZoneName(z)} 상인 {left:0}명 떠남", new[] { note.Id });
                    break;
                default:
                    Places[z, 0].Kiosks++;
                    break;
            }
        }

        void GatheringBranches()
        {
            for (int z = 0; z < Zones; z++)
            {
                if (Tension[z] < 30f || Week - lastGathering[z] < 3 || !rng.Chance(0.15f))
                    continue;
                lastGathering[z] = Week;
                Gatherings++;
                var lowest = Layers.Where(l => l.Zone == z).OrderBy(l => l.Mood).First();
                var gathering = Log.Add(Week, $"gathering:{z}", $"{ZoneName(z)} {GroupName(lowest.Group)} 집회",
                    new[] { Log.Latest($"tension:{z}"), Log.Latest($"mood:{z}:{(int)lowest.Group}") });
                extra[z] -= 15f;
                var note = Branch($"branch:gathering:{z}", "집회 이후", gathering.Id, new List<(string, float)>
                {
                    ("조용히 흩어짐", 50f),
                    ("다시 모이기로 함", 30f * (1f + Tension[z] / 60f)),
                    ($"{ZoneName(1 - z)}로 번짐", 20f),
                });
                if (note.Picked == 1)
                {
                    extra[z] += 10f;
                    extraSource[z] = note.Id;
                }
                else if (note.Picked == 2)
                {
                    extra[1 - z] += 10f;
                    extraSource[1 - z] = note.Id;
                }
                else
                    extraSource[z] = note.Id;
            }
        }

        // ----- readings -----

        public Face Read()
        {
            float pop = Layers.Sum(l => l.Pop);
            float zonePopCommerce = Layers.Where(l => l.Zone == 0).Sum(l => l.Pop);
            float varietyNow = 0f, varietyStart = 0f;
            for (int z = 0; z < Zones; z++)
                for (int k = 1; k < Kinds; k++)
                {
                    varietyNow += Places[z, k].Count;
                    varietyStart += Places[z, k].BaseCount;
                }
            return new Face
            {
                Happiness = Layers.Sum(l => l.Mood * l.Pop) / pop,
                Stability = 100f - (Tension[0] * zonePopCommerce + Tension[1] * (pop - zonePopCommerce)) / pop,
                Aspiration = Layers.Sum(l => l.Aspiration * l.Pop) / pop,
                Variety = 100f * varietyNow / varietyStart,
                RealAutonomy = 100f * (1f - Layers.Sum(l => l.Dependence * l.Pop) / pop),
            };
        }
    }
}

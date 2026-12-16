namespace Sector.Ops
{
    // Every number the prototype is balanced with, in one place.
    public static class OpsTuning
    {
        // Era 1 runs 2071-01-01 .. 2075-12-31.
        public const int StartYear = 2071;
        public const int Years = 5;

        // Starting city: unhappy, unsettled, loosely fitted, very free.
        public static readonly Delta Start = new Delta(happiness: 35f, stability: 40f, cohesion: 25f, felt: 85f, real: 90f);

        // Each week every index drifts this fraction of the way back to its resting level.
        public static readonly Delta Rest = new Delta(happiness: 35f, stability: 40f, cohesion: 20f, felt: 85f, real: 90f);
        public static readonly Delta RestPull = new Delta(happiness: 0.05f, stability: 0f, cohesion: 0.03f, felt: 0.03f, real: 0.005f);

        // Weekly stability pressure: unhappiness wears it down.
        public const float GrumbleBase = 0.8f;
        public const float GrumbleHappinessPoint = 50f;
        public const float GrumblePerHappiness = 0.06f;

        // Energy.
        public const float StartEnergy = 100f;
        public const float StartEnergyCap = 150f;
        public const float BasePower = 8f;
        // Administrative power (행정력, GDD 2장, 2026-12-09): the cap grows with each delegation stage; it is earned
        // monthly for every point an indicator goes past its best this year, and for each answered anomaly.
        public const float CapPerStage = 15f;
        public const float AdminPerStage = 1f;
        public const float AdminPerPoint = 1.5f;
        public const float AdminPerResolved = 3f;

        // Charter readings: facilities counted as fully built infrastructure, and the emergency audit
        // (stability under EmergencyStability for EmergencyMonths settlements in a row costs a stage).
        public const float PlannedFacilities = 20f;
        public const float EmergencyStability = 20f;
        public const int EmergencyMonths = 2;
        // Survey acceptance lost per intensity level of seen control; income gap per point of development over 35.
        public const float TrustPerControl = 4f;
        public const float GapPerGrowth = 1.2f;

        // Info: weekly income at an average index of 100.
        public const float InfoPerWeek = 4f;
        public const float InfoFirstEvent = 6f;
        // Share of a research's work cut once its boost condition holds (ResearchBoosts).
        public const float ResearchBoost = 0.3f;
        public const float InfoRepeatEvent = 2f;
        public const float InfoFirstProfile = 4f;

        // Policy and facility effects shrink near the ends of the scale: gains slow above 60, losses below 40.
        public const float SoftEdge = 40f;

        // Event answers are this strong relative to the numbers written on them.
        public const float EventScale = 0.5f;
        // An answer's effect is played this many weeks ahead before it is shown as charter indicators (CharterImpact).
        public const int ImpactWeeks = 4;

        // Event answers land within a range (2026-11-30, GDD '선택의 원칙'): each index of the effect is multiplied by
        // its own roll in [lo, hi]. Control is predictable; guiding and accepting depend on how people take it.
        public static (float lo, float hi) EventSpread(ResponseTag tag) =>
            tag == ResponseTag.Control ? (0.8f, 1.2f) : tag == ResponseTag.Guide ? (0.4f, 1.5f) : (0.5f, 1.5f);

        // Unrest events: daily chance.
        public const float EventBase = 0.03f;
        public const float EventPerStability = 0.002f;   // per point under 60
        public const float EventPerHappiness = 0.0015f;  // per point under 60
        public const float EventMin = 0.01f;
        public const float EventMax = 0.2f;
        // Events cannot fire on consecutive days.
        public const int EventCooldownDays = 3;

        // Policy slots at the start; delegation adds more.
        public const int StartSlots = 3;
        public const int FacilitySlotsPerZone = 2;

        // Delegation: the visible index sum (all but real autonomy) needed to rise from each stage
        // (index = stage - 1), held for StreakMonths. It starts near 185.
        public static readonly float[] RiseAt = { 235f, 272f, 300f, 318f, 328f, 336f };
        public const int StreakMonths = 4;
        // Stability under this for FallMonths months in a row drops a stage.
        public const float FallStability = 25f;
        public const int FallMonths = 3;
        public const int MaxStage = 7;
        // Districts out of control at once that end the run in a riot.
        public const int RiotZones = 5;
        // Endings: delegation stage the takeover needs, refusals of the World Union's rules that let the AI defy for
        // the people, the population share under which the city is empty, welfare under which institutions stop.
        public const int TakeoverStage = 4;
        public const int RefusalsToDefy = 2;
        public const float EmptyShare = 0.5f;
        public const float StoppedWelfare = 20f;
        public const int StoppedMonths = 3;

        // Seen (control) policies wear off: effect -HabitPerWeek per week active, never below HabitFloor.
        public const float HabitPerWeek = 0.012f;
        public const float HabitFloor = 0.55f;

        // Groups: each week satisfaction moves toward happiness by GroupPull, and happiness toward the
        // population-weighted satisfaction by HappinessFromGroups. A group under GroupUnrestPoint stirs unrest.
        public const float GroupPull = 0.06f;
        public const float HappinessFromGroups = 0.04f;
        public const float GroupUnrestPoint = 35f;
        public const float GroupUnrestPerPoint = 0.0015f;
        // Facilities lift every group by this share of their weekly happiness effect.
        public const float FacilityGroupShare = 1f;
        // Weekly population change per point of zone satisfaction above 50.
        public const float PopulationGrowth = 0.0002f;

        // Base observed residents besides the fixed cast, per zone.
        public const int SamplesPerZone = 3;

        // District build grids (the district screen, trial): budget per person per week, people per construction
        // crew, weekly tension per building site, share of the cost a finished building returns when pulled down.
        public const float StartCredit = 120f;
        public const float TaxPerPerson = 0.0008f;
        public const float PeoplePerCrew = 2000f;
        public const float ConstructionNoise = 0.5f;
        public const float DemolishRefund = 0.3f;
    }
}

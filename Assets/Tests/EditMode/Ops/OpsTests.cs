using System;
using System.Linq;
using NUnit.Framework;

namespace Sector.Ops.Tests
{
    public class OpsTests
    {
        static OpsSession New() => new OpsSession(42);

        // Runs days, answering every event with its first option the session accepts and closing reports.
        static void Run(OpsSession s, int days, System.Action<OpsSession> onMonth = null)
        {
            for (int i = 0; i < days && !s.IsOver; i++)
            {
                if (s.DirectiveOffer != null)
                    s.ChooseDirective(0);
                s.AdvanceDay();
                if (s.PendingEvent != null)
                {
                    var def = OpsEvents.Get(s.PendingEvent);
                    int pick = Enumerable.Range(0, def.Options.Count).First(o => s.CanChoose(def.Options[o], out _));
                    Assert.NotNull(s.Resolve(pick));
                }
                if (s.PendingScene != null)
                    s.ResolveScene(Story.Scene(s.PendingScene).Options.Count > 0 ? 0 : -1);
                if (s.Report != null)
                {
                    onMonth?.Invoke(s);
                    s.CloseReport();
                }
                if (s.HearingPending)
                    s.Testify(Statement.Extend);
                if (s.RecallPending)
                    s.AnswerRecall(false);
            }
        }

        // The first-month tutorial's script (Tutorial.Run, also what skipping the tutorial does) takes every step it means
        // to, stops at the first report, and leaves a city that keeps its charter through 2071.
        [Test]
        public void TutorialScriptPlaysTheFirstMonth()
        {
            foreach (ulong seed in new ulong[] { 1, 4, 7, 12, 42 })
            {
                var s = new OpsSession(seed);
                var taken = Tutorial.Run(s);
                Assert.NotNull(s.Report, "stops at the first report");
                Assert.AreEqual(Tutorial.Step.Done, Tutorial.Next(s));
                Assert.IsTrue(s.IsActive(Tutorial.Policy));
                Assert.Contains(Tutorial.Builds[0], s.Built);
                Assert.IsTrue(s.CurrentResearch == Tutorial.ResearchId || s.Done.Contains(Tutorial.ResearchId), "research started");
                Assert.Contains(Tutorial.Step.Research, taken);
                Assert.IsNull(s.DirectiveOffer, "the directive offer answered");
                s.CloseReport();
                Run(s, 364 - s.Day);
                Assert.IsFalse(s.IsOver);
                Assert.GreaterOrEqual(s.ClausesKeptNow, 4, $"seed {seed}: the opening keeps the charter");
            }
        }

        [Test]
        public void StartsUnhappyAndFree()
        {
            var s = New();
            Assert.Less(s.Indices[Index.Happiness], 50f);
            Assert.Greater(s.Indices[Index.AutonomyFelt], 80f);
            Assert.Greater(s.Indices[Index.AutonomyReal], 80f);
            Assert.AreEqual(1, s.Stage);
            Assert.AreEqual(OpsSession.Start, s.Date);
        }

        [Test]
        public void MonthEndOpensReportAndPolicyWindow()
        {
            var s = New();
            s.Enable("patrol");
            for (int i = 0; i < 31 && s.Report == null; i++)
            {
                s.AdvanceDay();
                if (s.PendingEvent != null)
                    s.Resolve(0);
                if (s.PendingScene != null)
                    s.ResolveScene(Story.Scene(s.PendingScene).Options.Count > 0 ? 0 : -1);
                if (i == 3)
                    Assert.IsFalse(s.PolicyWindowOpen);
            }
            Assert.NotNull(s.Report);
            Assert.AreEqual(2, s.Date.Month);
            Assert.IsTrue(s.PolicyWindowOpen);
            int day = s.Day;
            s.AdvanceDay();
            Assert.AreEqual(day, s.Day, "time waits for the report");
        }

        [Test]
        public void ControlCostsFeltAutonomyGuideOnlyReal()
        {
            var control = Policies.Get("patrol");
            var guide = Policies.Get("support");
            Assert.Less(control.Weekly.AutonomyFelt, 0f);
            Assert.AreEqual(0f, guide.Weekly.AutonomyFelt);
            Assert.Less(guide.Weekly.AutonomyReal, 0f);
            foreach (var p in Policies.All)
            {
                if (p.Kind == PolicyKind.Guide)
                {
                    Assert.AreEqual(0f, p.Weekly.AutonomyFelt, p.Name);
                    Assert.NotNull(p.Requires, p.Name);
                }
                else
                {
                    Assert.Less(p.Weekly.AutonomyFelt, 0f, p.Name);
                    Assert.IsNull(p.Requires, p.Name);
                }
            }
        }

        [Test]
        public void EveryGuidePolicyHasResearchThatExists()
        {
            foreach (var p in Policies.All.Where(p => p.Requires != null))
                Assert.NotNull(Research.Get(p.Requires), p.Id);
            foreach (var e in OpsEvents.All)
            foreach (var o in e.Options.Where(o => o.Requires != null))
                Assert.NotNull(Research.Get(o.Requires), e.Id);
        }

        [Test]
        public void PoliciesNeedFieldResearchSlots()
        {
            var s = New();
            Assert.IsFalse(s.CanEnable("jobs", out _), "labor is not delegated yet");
            Assert.IsFalse(s.CanEnable("support", out _), "needs research");
            Assert.IsTrue(s.Enable("patrol"));
            Assert.IsTrue(s.Enable("ration"));
            Assert.IsTrue(s.Enable("hours"));
            Assert.IsFalse(s.Enable("redevelop"), "three slots");
        }

        [Test]
        public void IntensityChangesOncePerWeek()
        {
            var s = New();
            s.Enable("patrol");
            Assert.IsFalse(s.SetIntensity("patrol", 2), "just enabled this week");
            for (int i = 0; i < 7; i++)
            {
                s.AdvanceDay();
                if (s.PendingEvent != null)
                    s.Resolve(0);
                if (s.PendingScene != null)
                    s.ResolveScene(Story.Scene(s.PendingScene).Options.Count > 0 ? 0 : -1);
            }
            Assert.IsTrue(s.SetIntensity("patrol", 2));
            Assert.IsFalse(s.SetIntensity("patrol", 3));
            Assert.AreEqual(2, s.IntensityOf("patrol"));
        }

        [Test]
        public void ResearchUnlocksGuidePolicy()
        {
            var s = New();
            s.Info = 100f;
            Assert.IsFalse(s.CanResearch("psy2", out _), "needs tier 1");
            Assert.IsTrue(s.StartResearch("psy1"));
            Assert.IsFalse(s.StartResearch("edu1"), "one at a time");
            Run(s, 7 * 6 + 1);
            Assert.IsTrue(s.HasResearch("psy1"));
            Assert.IsTrue(s.IsUnlocked(Policies.Get("support")));
        }

        [Test]
        public void RunningOutOfEnergyStepsPoliciesDown()
        {
            var s = New();
            s.Enable("patrol");
            s.Enable("ration");
            s.Enable("redevelop");
            s.Energy = 0f;
            s.Active["ration"].Intensity = 3;
            s.Active["ration"].ChangedWeek = -5;
            for (int i = 0; i < 7; i++)
            {
                s.AdvanceDay();
                if (s.PendingEvent != null)
                    s.Resolve(0);
                if (s.PendingScene != null)
                    s.ResolveScene(Story.Scene(s.PendingScene).Options.Count > 0 ? 0 : -1);
            }
            Assert.AreEqual(2, s.IntensityOf("ration"));
            Assert.GreaterOrEqual(s.Energy, 0f);
        }

        // A city kept calm and content: every group satisfied, districts cool.
        static void Good(OpsSession x)
        {
            x.Indices[Index.Happiness] = 80f;
            x.Indices[Index.Stability] = 85f;
            x.Indices[Index.AutonomyFelt] = 80f;
            for (int g = 0; g < x.GroupSat.Length; g++)
                x.GroupSat[g] = 75f;
            for (int z = 0; z < x.ZoneTension.Length; z++)
                x.ZoneTension[z] = 5f;
            x.DirectiveOffer = null;
        }

        [Test]
        public void ResearchGatedOptionsLeaveEveryEventAnswerable()
        {
            var gated = OpsEvents.All.Where(e => e.Options.Any(o => o.Requires != null)).ToList();
            Assert.GreaterOrEqual(gated.Count(e => YearEvents.Events.Contains(e)), 5);
            foreach (var e in gated)
            {
                foreach (var o in e.Options.Where(o => o.Requires != null))
                    Assert.IsNotNull(Research.Get(o.Requires), $"{e.Id}: {o.Requires}");
                Assert.IsTrue(e.Options.Any(o => o.Requires == null), $"{e.Id} needs an option without research");
            }
            var s = New();
            var predict = OpsEvents.Get("y72_predict");
            var pilot = predict.Options.First(o => o.Requires == "tech2");
            Assert.IsFalse(s.CanChoose(pilot, out var reason));
            StringAssert.StartsWith("연구 필요", reason);
        }

        [Test]
        public void TheYearIsJudgedClauseByClauseAndRotatesUnlocks()
        {
            var s = New();
            Good(s);
            Run(s, 370, Good);
            Assert.AreEqual(1, s.Judgments.Count, "judged once, in January");
            Assert.AreEqual(2071, s.Judgments[0].Year);
            Assert.GreaterOrEqual(s.Judgments[0].KeptCount, 4, string.Join(" ", s.Judgments[0].Values.Select(v => v.ToString("0"))));
            Assert.AreEqual(2, s.Stage);
            Assert.Contains(Field.Labor, s.OpenFields);
            Assert.AreEqual(1, CharterInfo.StageChange(4));
            Assert.AreEqual(0, CharterInfo.StageChange(2));
            Assert.AreEqual(-1, CharterInfo.StageChange(1));
            Assert.AreEqual(85f, CharterInfo.Threshold(5, Charter.Development));
        }

        [Test]
        public void AWeakYearAtTheBottomStageRevokes()
        {
            var s = New();
            void Bad(OpsSession x)
            {
                x.Indices[Index.Stability] = 5f;
                x.Indices[Index.Happiness] = 5f;
                for (int g = 0; g < x.GroupSat.Length; g++)
                    x.GroupSat[g] = g * 20f;
                for (int z = 0; z < x.ZoneTension.Length; z++)
                    x.ZoneTension[z] = Math.Min(x.ZoneTension[z], 30f); // weak, but not burning (the crises' waves would riot it)
            }
            Bad(s);
            Run(s, 370, Bad);
            Assert.AreEqual(Outcome.Revoked, s.Outcome, s.Ending?.Id + " " + string.Join(" / ", s.Log.Skip(s.Log.Count - 8)));
        }

        [Test]
        public void HalfTheCityLostIsARiot()
        {
            var s = New();
            for (int z = 0; z < 6; z++)
                s.ZoneTension[z] = 100f;
            Run(s, 7);
            Assert.AreEqual(Outcome.Collapsed, s.Outcome);
        }

        [Test]
        public void ChartersAreReadFromTheCityAndEarnAdministrativePower()
        {
            var s = New();
            foreach (var c in CharterInfo.All)
                Assert.That(s.CharterValue(c), Is.InRange(1f, 99f), CharterInfo.Name(c));
            float trust = s.CharterValue(Charter.Trust);
            for (int z = 0; z < s.ZoneTension.Length; z++)
                s.ZoneTension[z] = 0f;
            Run(s, 7);
            Assert.AreEqual(trust, s.CharterValue(Charter.Trust), 0.001f, "trust moves only with the quarterly survey");
            float cooler = s.CharterValue(Charter.Stability);
            for (int z = 0; z < s.ZoneTension.Length; z++)
                s.ZoneTension[z] = 70f;
            s.ReadCharter(false);
            Assert.Less(s.CharterValue(Charter.Stability), cooler, "tension is read into stability");
            float energy = s.Energy;
            Good(s);
            Run(s, 25, x => Assert.Greater(x.Report.AdminEarned, 0f, "past the year's best"));
        }

        [Test]
        public void FireSpreadsAndADistrictCanBeLost()
        {
            var s = New();
            s.ZoneTension[1] = 100f;   // 상업 at the top
            Assert.IsTrue(s.TensionCauses(0).Any(c => c.name.Contains("긴장 확산")), "a neighbour feels the heat");
            Assert.IsFalse(s.TensionCauses(10).Any(c => c.name.Contains("긴장 확산")), "a district that is not next to it does not");
            s.Enable("patrol");
            Run(s, 7);
            Assert.IsTrue(s.ZoneLost(1));
            Assert.AreEqual(0, s.Anomalies.Count(a => a.Zone == 1));
            var t = OpsSession.Load(s.Save());
            Assert.IsTrue(t.ZoneLost(1), "the loss is saved");
            Run(s, Tension.LostDays + 7);
            Assert.IsFalse(s.ZoneLost(1), "it comes back");
        }

        [Test]
        public void SaveLoadRoundTrip()
        {
            var s = New();
            s.Enable("patrol");
            s.Info = 40f;
            s.StartResearch("tech1");
            s.Build("park");
            Run(s, 45);
            var text = s.Save();
            var t = OpsSession.Load(text);
            Assert.NotNull(t);
            Assert.AreEqual(text, t.Save());
            Assert.AreEqual(s.Day, t.Day);
            Assert.AreEqual(s.Indices.Sum, t.Indices.Sum, 0.001f);
            // Both continue identically.
            Run(s, 60);
            Run(t, 60);
            Assert.AreEqual(s.Save(), t.Save());
        }

        [Test]
        public void ForecastLeavesTheSessionAloneAndShowsThePolicy()
        {
            var s = New();
            var before = s.Save();
            var without = s.Forecast(null, 8);
            var with = s.Forecast(x => x.ForceActive("ration", true), 8);
            Assert.AreEqual(before, s.Save(), "forecast must not touch the real session");
            Assert.AreEqual(9, with.Count);
            Assert.Greater(with[8][Index.Happiness], without[8][Index.Happiness]);
        }

        [Test]
        public void MonthlyReportHasGradeEventsAndMoods()
        {
            var s = New();
            Run(s, 31, x =>
            {
                Assert.IsNotEmpty(x.Report.Grade);
                Assert.AreEqual(x.Report.Events, x.Report.EventIds.Count);
            });
            Assert.IsTrue(s.MoodHistory.ContainsKey("c01"));
            Assert.AreEqual(4, s.MoodHistory["c01"].Count);
            var t = OpsSession.Load(s.Save());
            Assert.AreEqual(s.MoodHistory["c01"], t.MoodHistory["c01"]);
            Assert.AreEqual("A+", OpsSession.GradeFor(5));
            Assert.AreEqual("C", OpsSession.GradeFor(2));
            Assert.AreEqual("D", OpsSession.GradeFor(0));
        }

        [Test]
        public void GroupsReactDifferentlyToAPolicy()
        {
            var s = New();
            s.Enable("hours");
            float merchants = s.GroupSat[(int)Group.Merchants], elderly = s.GroupSat[(int)Group.Elderly];
            Run(s, 28);
            Assert.Less(s.GroupSat[(int)Group.Merchants] - merchants, s.GroupSat[(int)Group.Elderly] - elderly,
                "shop owners hate the curfew more than the elderly do");
            Assert.Less(s.GroupReaction("hours", Group.Merchants), 0f);
        }

        [Test]
        public void ControlWearsOffGuideDoesNot()
        {
            var s = New();
            s.Enable("patrol");
            Assert.AreEqual(1f, s.Habituation("patrol"), 0.001f);
            s.Active["patrol"].StartedDay = -7 * 20;
            Assert.Less(s.Habituation("patrol"), 0.8f);
            Assert.GreaterOrEqual(s.Habituation("patrol"), OpsTuning.HabitFloor);
            s.Done.Add("tech2");
            s.ForceActive("risk", true);
            s.Active["risk"].StartedDay = -7 * 20;
            Assert.AreEqual(1f, s.Habituation("risk"), 0.001f);
            Assert.IsTrue(s.ActiveLinks.Any(l => l.Name == "예측 순찰"));
        }

        [Test]
        public void ZonesHoldPeopleAndAnalysisCostsInfo()
        {
            var s = New();
            Assert.AreEqual(11, s.Zones, "eleven districts");
            Assert.AreEqual(10, Enumerable.Range(0, s.Zones).Count(s.ZoneOpen), "ten run from the first day");
            Assert.AreEqual(Society.Zones.Sum(z => z.Population), s.ManagedPopulation, 0.1f);
            Assert.AreEqual(1f, s.GroupShares.Sum(), 0.001f);
            s.Info = 12f;
            Assert.IsFalse(s.Analyze(AnalysisKind.Forecast), "costs 15");
            Assert.IsTrue(s.Analyze(AnalysisKind.Discontent));
            Assert.IsTrue(s.HasAnalysis(AnalysisKind.Discontent));
            Assert.AreEqual(5, s.Discontent().Count);
            Assert.IsNotEmpty(s.ForecastEvents());
            var t = OpsSession.Load(s.Save());
            Assert.IsTrue(t.HasAnalysis(AnalysisKind.Discontent));
            Assert.AreEqual(s.GroupSat, t.GroupSat);
        }

        [Test]
        public void LoadRejectsGarbage()
        {
            Assert.IsNull(OpsSession.Load("hello"));
            Assert.IsNull(OpsSession.Load("version=1\nday=x"));
        }

        [Test]
        public void DoingNothingFailsInTheFirstYear()
        {
            int failures = 0;
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var s = new OpsSession(seed);
                Run(s, 400);
                if (s.Outcome == Outcome.Collapsed || s.Outcome == Outcome.Revoked)
                    failures++;
            }
            Assert.GreaterOrEqual(failures, 9);
        }

        // A plain strategy: control policies first, research in order, then switch to guide policies.
        internal static void Play(OpsSession s, System.Action<OpsSession> onMonth = null)
        {
            string[] researchOrder =
            {
                "psy1", "tech1", "life1", "edu1", "psy2", "tech2", "life2", "edu2", "psy3", "tech_grid", "tech_shadow", "tech3",
                "psy_tune", "life_pill", "edu3", "psy_mood", "life3", "edu_record", "life_sleep", "edu_life", "psy_calm",
                "tech_twin", "life_gene", "edu_rank",
            };
            string[] wanted =
            {
                "support", "curation", "risk", "flow", "learning", "jobmatch", "defaults", "siting",
                "patrol", "ration", "hours", "assembly", "jobs",
            };
            void Manage(OpsSession x)
            {
                foreach (var id in x.Active.Keys.ToList())
                {
                    var def = Policies.Get(id);
                    if (def.Kind == PolicyKind.Control && wanted.Any(w => Policies.Get(w).Kind == PolicyKind.Guide
                                                                         && Policies.Get(w).Field == def.Field && x.CanEnableIgnoringSlots(w)))
                        x.Disable(id);
                }
                foreach (var id in wanted)
                    x.Enable(id);
                if (x.Energy > 60f && x.Built.Count(b => b == "plant") < 3)
                    x.Build("plant");
                else if (x.Energy > 60f && !x.Built.Contains("park"))
                    x.Build("park");
                else if (x.Energy > 70f && !x.Built.Contains("counsel"))
                    x.Build("counsel");
                foreach (var r in researchOrder)
                    if (x.StartResearch(r))
                        break;
            }
            Manage(s);
            for (int i = 0; i < 365 * 5 + 2 && !s.IsOver; i++)
            {
                if (s.DirectiveOffer != null)
                    s.ChooseDirective(0);
                s.AdvanceDay();
                if (s.PendingEvent != null)
                {
                    var def = OpsEvents.Get(s.PendingEvent);
                    int pick = Enumerable.Range(0, def.Options.Count)
                        .OrderBy(o => def.Options[o].Tag == ResponseTag.Guide ? 0 : def.Options[o].Tag == ResponseTag.Accept ? 1 : 2)
                        .First(o => s.CanChoose(def.Options[o], out _));
                    s.Resolve(pick);
                }
                if (s.PendingScene != null)
                {
                    var scene = Story.Scene(s.PendingScene);
                    int pick = scene.Options.FindIndex(o => o.Tag == ResponseTag.Guide);
                    s.ResolveScene(scene.Options.Count == 0 ? -1 : Math.Max(0, pick));
                }
                if (s.Report != null)
                {
                    onMonth?.Invoke(s);
                    Manage(s);
                    s.CloseReport();
                }
                if (s.HearingPending)
                    s.Testify(Statement.Expand);
                if (s.RecallPending)
                    s.AnswerRecall(false);
                if (s.Day % 7 == 1)
                {
                    foreach (var id in s.Active.Keys.ToList())
                        if (s.Energy > 40f && s.IntensityOf(id) < 2 && Policies.Get(id).Kind == PolicyKind.Guide)
                            s.SetIntensity(id, 2);
                    foreach (var r in researchOrder)
                        if (s.StartResearch(r))
                            break;
                }
            }
        }

        [Test]
        public void ResearchTreeHasDoctrinesAndAnyOfPrerequisites()
        {
            foreach (var branch in Research.AllBranches)
                Assert.AreEqual(branch == Branch.Technology ? 9 : 8, Research.In(branch).Count(), branch.ToString()); // + the stop node
            foreach (var r in Research.All)
            {
                foreach (var a in r.After)
                    Assert.Less(Research.Get(a).Tier, r.Tier, r.Id);
                if (r.Excludes != null)
                    Assert.AreEqual(r.Id, Research.Get(r.Excludes).Excludes, r.Id);
            }
            var s = New();
            s.Info = 500f;
            s.Energy = 150f;
            s.Done.Add("psy1");
            s.Done.Add("psy3");
            Assert.IsTrue(s.CanResearch("psy_need", out _), "one tier-2 node is enough");
            Assert.IsTrue(s.StartResearch("psy_tune"));
            Assert.IsFalse(s.CanResearch("psy_need", out var reason));
            StringAssert.Contains("다른 교리", reason);
            Run(s, 7 * 12);
            Assert.IsTrue(s.HasResearch("psy_tune"));
            Assert.IsTrue(s.CanResearch("psy_mood", out _) || s.CurrentResearch != null);
            Assert.AreEqual(1, s.DoctrinesOf(Lean.Order));
        }

        [Test]
        public void ArcScenesFireInOrderAndMoveStances()
        {
            foreach (var arc in Story.ArcCast)
            {
                var steps = Story.Scenes.Where(x => x.Arc == arc).Select(x => x.Step).OrderBy(x => x).ToList();
                CollectionAssert.AreEqual(Enumerable.Range(1, steps.Count).ToList(), steps, arc);
            }
            foreach (var t in Story.Talks)
                Assert.NotNull(Residents.Get(t.A), t.Id);
            var s = New();
            float suspicion = s.StanceValue("c03", Stance.Suspicion);
            Run(s, 60);
            Assert.IsTrue(s.ScenesSeen.Contains("y1"), "재희 hands over the contract in the first days");
            Assert.IsTrue(s.ScenesSeen.Contains("r1"), "시온 plays after the night shift in February");
            Assert.IsFalse(s.ScenesSeen.Contains("y3"), "later steps wait for their time");
            Assert.Greater(s.StanceValue("c03", Stance.Suspicion), suspicion - 5f);
            Assert.IsNotEmpty(s.Overheard);
            var t2 = OpsSession.Load(s.Save());
            Assert.AreEqual(s.Save(), t2.Save());
            Assert.AreEqual(s.ScenesSeen.Count, t2.ScenesSeen.Count);
        }

        [Test]
        public void ScenesBlockTimeUntilAnswered()
        {
            var s = New();
            s.Day = 4;
            s.LastEventDay = -10;
            s.AdvanceDay();
            Assert.AreEqual("y1", s.PendingScene);
            int day = s.Day;
            s.AdvanceDay();
            Assert.AreEqual(day, s.Day);
            Assert.NotNull(s.ResolveScene(-1));
            Assert.IsNull(s.PendingScene);
            Assert.AreEqual(1, s.ArcStep("c07"));
        }

        [Test]
        public void TensionBuildsIntoASparkThenAnEventWithItsCause()
        {
            var s = New();
            s.ChooseDirective(-1);
            s.Enable("hours");
            s.ZoneTension[1] = 79f;
            for (int i = 0; i < 7; i++)
            {
                s.AdvanceDay();
                if (s.PendingEvent != null)
                    s.Resolve(0);
                if (s.PendingScene != null)
                    s.ResolveScene(Story.Scene(s.PendingScene).Options.Count > 0 ? 0 : -1);
            }
            var spark = s.SparkIn(1);
            Assert.NotNull(spark, "tension over 80 finds a trigger");
            Assert.IsTrue(s.Anomalies.Any(a => a.Kind == AnomalyKind.Spark && a.Zone == 1), "the trigger shows on camera");
            Assert.IsTrue(s.TensionCauses(1).Any(c => c.name.Contains("영업 시간 규제")), "the policy is named as a cause");
            for (int i = 0; i < 20 && s.PendingCause == null; i++)
            {
                if (s.PendingEvent != null)
                    s.Resolve(0);
                s.AdvanceDay();
                if (s.PendingScene != null)
                    s.ResolveScene(Story.Scene(s.PendingScene).Options.Count > 0 ? 0 : -1);
            }
            Assert.NotNull(s.PendingEvent, "the spark became an event");
            StringAssert.Contains("계기", s.PendingCause);
            float before = s.ZoneTension[1];
            s.Resolve(0);
            Assert.Less(s.ZoneTension[1], before - 30f, "the zone lets off steam");
            Assert.IsNull(s.PendingCause);
        }

        [Test]
        public void AnsweringAnAnomalyCalmsAndTeachesButIgnoringIsFree()
        {
            var s = New();
            s.ZoneTension[0] = 85f;
            s.Sparks.Clear();
            var anomaly = new Anomaly { Zone = 0, Kind = AnomalyKind.Spark, Group = Group.Youth, Day = 0, Expire = 4, Text = "x", Cause = "y" };
            s.Anomalies.Add(anomaly);
            s.Sparks.Add(new Spark { Zone = 0, Group = Group.Youth, EventId = "youth", DueDay = 4, Text = "x", Cause = "y" });
            float info = s.Info, tension = s.ZoneTension[0];
            Assert.NotNull(s.Respond(anomaly.Id, 0));
            Assert.Greater(s.Info, info);
            Assert.Less(s.ZoneTension[0], tension);
            Assert.IsNull(s.SparkIn(0), "defused");
            Assert.IsEmpty(s.Anomalies);
            var t = OpsSession.Load(s.Save());
            Assert.AreEqual(s.Save(), t.Save());
        }

        [Test]
        public void FacilitiesGoIntoZonesAndSuitSomeBetter()
        {
            var s = New();
            s.Energy = 150f;
            Assert.IsTrue(s.Build("plant"));
            Assert.AreEqual(6, s.BuiltZone[0], "a power plant goes to the energy district");
            Assert.AreEqual(1.5f, s.FacilityBoost(0), 0.001f);
            Assert.IsTrue(s.Build("park", 1));
            Assert.AreEqual(1f, s.FacilityBoost(1), 0.001f);
            Assert.AreEqual(OpsTuning.FacilitySlotsPerZone * 11, s.FacilitySlots);
            Assert.IsFalse(s.CanBuild("park", 10, out _), "the gene district is still a construction site");
            var t = OpsSession.Load(s.Save());
            CollectionAssert.AreEqual(s.BuiltZone, t.BuiltZone);
        }

        [Test]
        public void TheCityIsBuiltOverFiveYearsAndStopsDuringTheSupplyCut()
        {
            var s = New();
            Assert.AreEqual(OpsSession.StartBuilt, s.CityBuilt, 0.001f);
            Run(s, 7 * 8);
            Assert.Greater(s.CityBuilt, OpsSession.StartBuilt, "lots fill as weeks pass");
            s.Day = (int)(new System.DateTime(2073, 6, 1) - OpsSession.Start).TotalDays;
            s.Seen.Add("supply_cut"); // answered without the AI factories
            float before = s.CityBuilt;
            Run(s, 7 * 4);
            Assert.AreEqual(before, s.CityBuilt, 0.001f, "no materials, no building");
            Assert.AreEqual(s.CityBuilt, OpsSession.Load(s.Save()).CityBuilt, 0.001f);
        }

        [Test]
        public void AnAnswerLeavesAFlagThatOpensALaterEventAsALinkOfTheChain()
        {
            var s = New();
            s.Fire(OpsEvents.Get("epidemic"));
            s.Resolve(0); // lockdown and tracking
            Assert.IsTrue(s.Flags.Contains("lockdown"));
            var closure = OpsEvents.Get("y71_closure");
            Assert.IsTrue(closure.Condition(s));
            s.Fire(closure);
            Assert.IsTrue(s.Log.Any(l => l.Contains("[연쇄]") && l.Contains("봉쇄")), "the link is written");
            var copy = OpsSession.Load(s.Save());
            Assert.IsTrue(copy.Flags.Contains("tracking"), "flags are saved");
        }

        [Test]
        public void CrisesAreForetoldThenSoftenedByReadiness()
        {
            foreach (var c in Crises.All)
            {
                if (c.Id != "review2075") // the review is the hearing itself, not an event
                    Assert.NotNull(OpsEvents.Get(c.Id), c.Id);
                Assert.AreEqual(3, c.Beats.Count, c.Id);
            }
            var s = New();
            s.ChooseDirective(-1);
            s.Day = (int)(new System.DateTime(2071, 4, 1) - OpsSession.Start).TotalDays;
            for (int i = 0; i < 60 && s.PendingCrisis == null; i++)
            {
                if (s.PendingEvent != null)
                    s.Resolve(0);
                if (s.Report != null)
                    s.CloseReport();
                s.AdvanceDay();
                if (s.PendingScene != null)
                    s.ResolveScene(Story.Scene(s.PendingScene).Options.Count > 0 ? 0 : -1);
            }
            Assert.AreEqual("epidemic", s.PendingCrisis);
            Assert.AreEqual(3, s.CrisisBeatsSeen.Count(k => k.StartsWith("epidemic")), "three warnings came first");
            StringAssert.Contains("준비도", s.PendingCause);
            s.Energy = 0f;
            float happy = s.Indices[Index.Happiness];
            s.Resolve(0);
            float unready = happy - s.Indices[Index.Happiness];
            Assert.IsNull(s.PendingCrisis);
            Assert.Greater(unready, 1f, "unprepared: the harm is larger than written");
        }

        [Test]
        public void TheHearingTakesAStatementAndEndsTheRun()
        {
            var free = New();
            free.HearingPending = true;
            Assert.IsFalse(free.Testify(Statement.Defy), "no takeover base, no refusals");
            Assert.IsFalse(free.Testify(Statement.CurateRecords));
            Assert.IsTrue(free.Testify(Statement.FullReturn));
            Assert.AreEqual("self_rule", free.Ending.Id, "a free, uncontrolled city rules itself");
            Assert.IsTrue(free.IsOver);
            Assert.AreEqual(free.Ending.Id, OpsSession.Load(free.Save()).Ending.Id);

            var led = New();
            led.Indices[Index.AutonomyReal] = 10f;
            led.Indices[Index.Cohesion] = 100f;
            led.HearingPending = true;
            led.Testify(Statement.Extend);
            Assert.AreEqual(EndingFamily.Order, led.Ending.Def.Family);
            Assert.That(led.Ending.Id, Is.EqualTo("invisible").Or.EqualTo("optimal"));

            var refused = New();
            refused.RefuseUnion("방역 규정");
            refused.RefuseUnion("전력 배분 규칙");
            Assert.IsTrue(refused.CanDefy);
            refused.HearingPending = true;
            Assert.IsTrue(refused.Statements.Contains(Statement.Defy));
            refused.Testify(Statement.Defy);
            Assert.AreEqual(EndingFamily.Takeover, refused.Ending.Def.Family);
        }

        [Test]
        public void ARecallCanBeRefusedOnlyWithTheBase()
        {
            var s = New();
            s.RefuseUnion("a");
            s.RefuseUnion("b");
            s.Stage = 1;
            void Bad(OpsSession x)
            {
                x.Indices[Index.Stability] = 5f;
                x.Indices[Index.Happiness] = 5f;
                for (int g = 0; g < x.GroupSat.Length; g++)
                    x.GroupSat[g] = g * 20f;
                for (int z = 0; z < x.ZoneTension.Length; z++)
                    x.ZoneTension[z] = Math.Min(x.ZoneTension[z], 30f); // weak, but not burning (the crises' waves would riot it)
            }
            Bad(s);
            for (int i = 0; i < 370 && !s.RecallPending && !s.IsOver; i++)
            {
                s.AdvanceDay();
                if (s.PendingEvent != null)
                    s.Resolve(Enumerable.Range(0, OpsEvents.Get(s.PendingEvent).Options.Count).First(o => s.CanChoose(OpsEvents.Get(s.PendingEvent).Options[o], out _)));
                if (s.PendingScene != null)
                    s.ResolveScene(Story.Scene(s.PendingScene).Options.Count > 0 ? 0 : -1);
                if (s.Report != null)
                {
                    Bad(s);
                    s.CloseReport();
                }
            }
            Assert.IsTrue(s.RecallPending, "refusals let the AI answer the recall");
            int day = s.Day;
            s.AdvanceDay();
            Assert.AreEqual(day, s.Day, "time waits for the answer");
            s.AnswerRecall(true);
            Assert.IsTrue(s.IsOver);
            Assert.AreEqual(EndingFamily.Takeover, s.Ending.Def.Family);
        }

        [Test]
        public void GaugeIgnoresRealAutonomy()
        {
            var s = New();
            float before = s.Gauge;
            s.Indices[Index.AutonomyReal] = 10f;
            s.ReadCharter(true);
            Assert.AreEqual(before, s.Gauge, 0.001f, "the charter does not judge autonomy");
        }

        [Test]
        public void TheYearStartsWithCityDirectivesOnly()
        {
            var s = New();
            Assert.AreEqual(0, s.Goals.Count, "the yearly judgment is the charter, not an audit goal");
            Assert.NotNull(s.DirectiveOffer);
            Assert.IsTrue(s.ChooseDirective(1));
            Assert.IsNull(s.DirectiveOffer);
            Assert.NotNull(s.Directive);
            Assert.AreEqual(new System.DateTime(2071, 4, 1), OpsSession.Start.AddDays(s.Directive.DueDay));
        }

        [Test]
        public void ReachGoalPaysAtOnceAndHoldGoalAtTheDeadline()
        {
            var s = New();
            s.DirectiveOffer = new System.Collections.Generic.List<string> { "c_order", "c_quiet" };
            s.ChooseDirective(0);
            s.Indices[Index.Stability] += 12f;
            float energy = s.Energy;
            Run(s, 7);
            Assert.IsNull(s.Directive, "reach goal finished on the weekly check");
            Assert.IsTrue(s.GoalResults.Last().Success);
            Assert.AreEqual(1, s.CityDone);
            Assert.Greater(s.Energy, energy - 5f);

            var t = New();
            t.DirectiveOffer = new System.Collections.Generic.List<string> { "c_quiet" };
            t.ChooseDirective(0);
            Run(t, 30);
            Assert.NotNull(t.Directive, "hold goals wait for the deadline");
            t.EventCounts[(int)EventKind.Crowd] += 5;
            Run(t, 70);
            var result = t.GoalResults.First(r => r.Id == "c_quiet");
            Assert.IsFalse(result.Success);
        }

        [Test]
        public void BroadcastFollowsPoliciesAndPutsCrisesFirst()
        {
            var s = New();
            Assert.Contains(Broadcasts.Default, Broadcasts.Everyday(s));
            s.ForceActive("hours", true);
            Assert.Contains(Broadcasts.ForPolicy["hours"], Broadcasts.Everyday(s));
            foreach (var p in Policies.All.Where(p => p.Kind == PolicyKind.Guide))
                StringAssert.DoesNotContain(p.Name, Broadcasts.ForPolicy[p.Id], "guide policies never name themselves");
            Assert.IsTrue(Policies.All.All(p => Broadcasts.ForPolicy.ContainsKey(p.Id)), "every policy has a line");
            Assert.IsTrue(Crises.All.All(c => Broadcasts.ForCrisis.ContainsKey(c.Id)), "every crisis has a warning");

            var crisis = Crises.All[0];
            s.CrisisBeatsSeen.Add(crisis.Id + ":0");
            while (s.CrisisDay(crisis) - s.Day > Broadcasts.CrisisLead)
                s.Day++;
            Assert.AreEqual(crisis, s.NextCrisis);
            Assert.Contains(Broadcasts.ForCrisis[crisis.Id], Broadcasts.Urgent(s));
            Assert.IsTrue(Broadcasts.Urgent(s).Contains(Broadcasts.Pick(s)), "urgent news goes out before the everyday lines");
        }

        [Test]
        public void GoalsAndPerksSurviveSaving()
        {
            var s = New();
            s.ChooseDirective(0);
            s.Perks.Add("kiosk");
            s.EventCounts[1] = 3;
            Run(s, 40);
            var t = OpsSession.Load(s.Save());
            Assert.AreEqual(s.Save(), t.Save());
            Assert.AreEqual(s.Goals.Count, t.Goals.Count);
            Assert.IsTrue(t.CanBuild("kiosk", out _) || t.Energy < Facilities.Get("kiosk").Cost);
            Assert.IsFalse(New().CanBuild("kiosk", out var reason));
            Assert.AreEqual("세계연합의 지시를 달성하고 이 시설의 설계도를 골라야 지을 수 있습니다", reason);
        }

        [Test]
        public void SensiblePlaySurvivesAndAutonomySplits()
        {
            int survived = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var s = new OpsSession(seed);
                Play(s);
                TestContext.WriteLine($"seed {seed}: {s.Outcome} {s.Ending?.Def.Title} stage {s.Stage} day {s.Day} " +
                                      string.Join(" ", IndexNames.All.Select(i => $"{IndexNames.Short(i)}={s.Indices[i]:0}")));
                foreach (var j in s.Judgments)
                    TestContext.WriteLine($"  {j.Year}: {j.KeptCount}개 " + string.Join(" ", CharterInfo.All.Select(c => $"{CharterInfo.Name(c)}={j.Values[(int)c]:0}/{j.Needed[(int)c]:0}")));
                if (s.Outcome == Outcome.Ended || s.Outcome == Outcome.Cleared)
                {
                    survived++;
                    Assert.Greater(s.Indices[Index.AutonomyFelt], 50f, "people still feel free");
                    Assert.Less(s.Indices[Index.AutonomyReal], 40f, "but aren't");
                }
            }
            Assert.GreaterOrEqual(survived, 5);
        }

        // ---------------------------------------------------------------- district build grid

        [Test]
        public void BuildingsNeedARoadBudgetAndAFreeCrew()
        {
            var s = new OpsSession(1);
            Assert.IsFalse(s.CanPlace(3, "tower", 1, 1, out _), "occupied by old housing");
            Assert.IsFalse(s.CanPlace(3, "tower", 27, 27, out _), "not touching a road");
            Assert.IsTrue(s.CanPlace(3, "tower", 8, 8, out var reason), reason);
            s.Credit = 10f;
            Assert.IsFalse(s.CanPlace(3, "tower", 8, 8, out _), "too expensive");
            s.Credit = 1000f;
            int crews = s.Crews(3);
            int[] lots = { 8, 9, 10, 11, 12, 13 };
            for (int i = 0; i < crews; i++)
                Assert.IsTrue(s.Place(3, "tower", lots[i], 8));
            Assert.IsFalse(s.CanPlace(3, "tower", lots[crews], 8, out _), "every crew busy");
        }

        [Test]
        public void ApartmentsRaiseCapacityOnlyWhenFinished()
        {
            var s = new OpsSession(1);
            s.Credit = 1000f;
            float before = s.Capacity(3);
            Assert.IsTrue(s.Place(3, "apartment", 16, 8));
            Assert.AreEqual(before, s.Capacity(3), 0.01f);
            Assert.IsTrue(s.TensionCauses(3).Any(c => c.name.StartsWith("공사 소음")));
            Run(s, 22);
            Assert.Greater(s.Capacity(3), before);
            Assert.IsFalse(s.TensionCauses(3).Any(c => c.name.StartsWith("공사 소음")));
        }

        [Test]
        public void DemolishingHomesDisplacesPeople()
        {
            var s = new OpsSession(1);
            Assert.IsTrue(s.DemolishAt(3, 1, 1));
            Assert.Greater(s.PlanOf(3).Displaced, 0f);
            Assert.IsTrue(s.TensionCauses(3).Any(c => c.name.StartsWith("철거 이주민")));
        }

        [Test]
        public void PreviewShowsTheEffectWithoutBuilding()
        {
            var s = new OpsSession(1);
            int before = s.PlanOf(3).Items.Count;
            var apartment = s.Preview(3, "apartment", 16, 8);
            Assert.Greater(apartment.Capacity, 0f);
            Assert.AreEqual(3, apartment.Weeks);
            var park = s.Preview(3, "park", 11, 8);
            Assert.Greater(park.HomesHelped, 0);
            Assert.Greater(park.Satisfaction, 0f);
            var shop = s.Preview(3, "shop", 16, 8);
            Assert.Greater(shop.Credit, 0f);
            Assert.AreEqual(before, s.PlanOf(3).Items.Count);
        }

        [Test]
        public void ThePlanSurvivesSaveAndLoad()
        {
            var s = new OpsSession(1);
            s.Credit = 500f;
            s.Place(3, "shop", 16, 8);
            var loaded = OpsSession.Load(s.Save());
            Assert.AreEqual(s.Credit, loaded.Credit, 0.01f);
            Assert.AreEqual(s.PlanOf(3).Items.Count, loaded.PlanOf(3).Items.Count);
            Assert.AreEqual("shop", loaded.PlanOf(3).At(16, 8).Id);
        }
        [Test]
        public void EveryResearchHasABoostAndItCutsTheWorkOnce()
        {
            foreach (var def in Research.All)
            {
                var b = ResearchBoosts.For(def.Id);
                Assert.IsNotNull(b, def.Id);
                Assert.IsFalse(string.IsNullOrEmpty(b.Text), def.Id);
                Assert.Greater(b.Need, 0f, def.Id);
            }
            CollectionAssert.AreEquivalent(Research.All.Select(r => r.Id), ResearchBoosts.Ids);

            // tech1's boost: one analysis. Met before starting, the work starts 30% shorter.
            var s = New();
            s.Info = 999f; s.Energy = 999f;
            Assert.IsTrue(s.Analyze(AnalysisKind.Discontent));
            Assert.AreEqual(1, s.Analyses);
            Assert.IsTrue(s.StartResearch("tech1"));
            Assert.AreEqual(s.ResearchWork("tech1") * (1f - OpsTuning.ResearchBoost), s.ResearchLeft, 0.01f);
            Assert.IsTrue(s.Boosted.Contains("tech1"));

            // saved and loaded with the counters
            var t = OpsSession.Load(s.Save());
            Assert.AreEqual(1, t.Analyses);
            Assert.IsTrue(t.Boosted.Contains("tech1"));
            Assert.AreEqual(s.Save(), t.Save());
        }
        [Test]
        public void ModulesFitTheirDistrictAndPushTheirGroup()
        {
            foreach (var m in FacilityModules.All)
            {
                Assert.IsNotNull(Facilities.Get(m.Facility), m.Id);
                Assert.Greater(m.Zones.Length, 0, m.Id);
            }
            var s = New();
            s.Energy = 999f;
            // a park in the housing district gets a housing module, saved with it
            Assert.IsTrue(s.Build("park", 3, "rest"));
            Assert.AreEqual("rest", s.BuiltModule[0]);
            float elderly = s.GroupPush(Group.Elderly), parents = s.GroupPush(Group.Parents);
            Assert.Greater(elderly, parents);
            // a module that doesn't fit the district falls back to one that does
            Assert.IsTrue(s.Build("park", 5, "playground"));
            Assert.AreEqual("buffer", s.BuiltModule[1]);
            var t = OpsSession.Load(s.Save());
            CollectionAssert.AreEqual(s.BuiltModule, t.BuiltModule);
            Assert.IsTrue(s.Demolish(0));
            Assert.AreEqual(s.Built.Count, s.BuiltModule.Count);
        }

        [Test]
        public void BlueprintOfferUnlocksTheChosenFacility()
        {
            var s = New();
            Assert.IsTrue(s.OfferBlueprints());
            Assert.AreEqual(OpsSession.BlueprintChoices, s.BlueprintOffer.Count);
            Assert.IsFalse(s.OfferBlueprints());   // one offer at a time
            var pick = s.BlueprintOffer[1];
            var t = OpsSession.Load(s.Save());
            CollectionAssert.AreEqual(s.BlueprintOffer, t.BlueprintOffer);
            Assert.IsFalse(s.CanBuild(pick, out _));
            Assert.IsTrue(s.ChooseBlueprint(pick));
            Assert.AreEqual(0, s.BlueprintOffer.Count);
            s.Energy = 999f;
            Assert.IsTrue(s.CanBuild(pick, out var reason), reason);
        }

        [Test]
        public void AWallHalvesTheTensionSpreadingOut()
        {
            var s = New();
            int from = 5, to = Tension.Neighbors[5].First(n => n != 5);
            s.ZoneTension[from] = 95f;
            float before = s.TensionCauses(to).Where(c => c.name.Contains("긴장 확산")).Sum(c => c.value);
            s.ForceBuild("soundwall", from);
            float after = s.TensionCauses(to).Where(c => c.name.Contains("긴장 확산")).Sum(c => c.value);
            Assert.Greater(before, 0f);
            Assert.AreEqual(before * 0.5f, after, 0.01f);
        }
    
        // Event answers are shown as charter indicators (EventCharterRange): the copies replay the same city, so no change
        // reads as no change, and a push to a hidden value shows up in the indicator that reads it.
        [Test]
        public void GuidanceChoiceIsSaved()
        {
            var s = New();
            Assert.IsTrue(s.Guided, "a new game is guided unless the player turns it off");
            Assert.IsTrue(OpsSession.Load(s.Save()).Guided);
            s.Guided = false;
            Assert.IsFalse(OpsSession.Load(s.Save()).Guided);
            // a save from before the choice existed loads as guided
            var old = string.Join("\n", s.Save().Split('\n').Where(l => !l.StartsWith("guided=")));
            Assert.IsTrue(OpsSession.Load(old).Guided);
        }

        [Test]
        public void EveryEventOptionIsBestUnderSomeCriterion()
        {
            // judged early and late in the game: the best answer depends on the city's state
            var bad = new System.Collections.Generic.List<string>();
            foreach (int days in new[] { 45, 200, 400, 700 })
            {
            var s = New();
            Run(s, days);
            var baseline = s.CharterAhead(new Delta(), OpsTuning.ImpactWeeks);
            foreach (var def in OpsEvents.All.Where(e => e.Options.Count > 1))
            {
                var ranges = def.Options.Select(o => s.EventCharterRange(o, baseline)).ToList();
                var best = s.OptimalFor(def, ranges);
                for (int i = 0; i < best.Length; i++)
                    if (best[i].Count == 0)
                        bad.Add($"day {days} {def.Id}[{i}]\n" + string.Join("\n", def.Options.Select((o, j) =>
                            $"   {j} {o.Tag} E{o.Energy:0} fx({o.Effect.Describe()}) mid=" +
                            string.Join(",", Enumerable.Range(0, CharterInfo.Count + 1).Select(c => ((ranges[j].low[c] + ranges[j].high[c]) / 2).ToString("0.00"))) +
                            " w=" + Enumerable.Range(0, CharterInfo.Count).Sum(c => ranges[j].high[c] - ranges[j].low[c]).ToString("0.00") +
                            " [" + string.Join("/", best[j]) + "]")));
            }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void AnswerEffectsReadAsCharterIndicators()
        {
            var s = New();
            Run(s, 45);
            int weeks = OpsTuning.ImpactWeeks;
            var baseline = s.CharterAhead(new Delta(), weeks);
            Assert.That(s.CharterImpact(new Delta(), weeks, baseline).All(v => Math.Abs(v) < 0.001f));
            Assert.Greater(s.CharterImpact(new Delta(stability: 10f), weeks, baseline)[(int)Charter.Stability], 0.5f);
            Assert.Greater(s.CharterImpact(new Delta(happiness: 10f), weeks, baseline)[(int)Charter.Welfare], 0.5f);
            Assert.Greater(s.CharterImpact(new Delta(felt: 10f), weeks, baseline)[(int)Charter.Trust], 0.5f);
            Assert.Less(s.CharterImpact(new Delta(real: -10f), weeks, baseline)[CharterInfo.Count], -0.5f);
            // a range is ordered and the criteria still come out for every event
            foreach (var def in OpsEvents.All.Where(e => e.Options.Count > 1).Take(12))
            {
                var ranges = def.Options.Select(o => s.EventCharterRange(o, baseline)).ToList();
                Assert.That(ranges.All(r => r.low.Zip(r.high, (l, h) => l <= h).All(x => x)));
                Assert.AreEqual(def.Options.Count, s.OptimalFor(def, ranges).Length);
            }
        }
}
}

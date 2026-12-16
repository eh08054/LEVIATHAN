using System;
using System.Linq;
using NUnit.Framework;
using Sector.Ops.Settle;

namespace Sector.Ops.Tests
{
    // 입주 첫해 (trial): balance guards. Doing nothing must fail; a player who prepares for each wave must pass, whether
    // they lean on the AI or on people, and the two ways must leave the city in different moods.
    public class SettleTests
    {
        enum Style { Auto, Human, Mixed }

        // a simple planner: homes ahead of the next wave, then power, care, goods, a place to gather, materials
        static SettleSession Play(Style style, Action<SettleSession, int> week = null)
        {
            var s = new SettleSession();
            for (int guard = 0; guard < 200 && !s.Over; guard++)
            {
                if (s.PendingEvent != null)
                {
                    var ev = s.PendingEvent;
                    int pick = style == Style.Auto ? ev.Choices.Length - 1 : 0;
                    if (ev.Id.StartsWith("short")) pick = s.Allowed(ev.Choices[1]) ? 1 : 0;
                    if (!s.Allowed(ev.Choices[pick])) pick = Array.FindIndex(ev.Choices, c => s.Allowed(c));
                    s.Answer(pick);
                    continue;
                }
                if (s.RuleReady)
                {
                    var want = style == Style.Auto ? new[] { "autofirst", "overtime" } : style == Style.Human ? new[] { "together", "commons" } : new[] { "commons" };
                    foreach (var id in want) if (s.Enact(id)) break;
                }
                Plan(s, style);
                week?.Invoke(s, s.Week);
                s.EndWeek();
            }
            return s;
        }

        static void Plan(SettleSession s, Style style)
        {
            for (int tries = 0; tries < 6; tries++)
            {
                var n = s.Read();
                var wave = s.NextWave;
                int soon = wave != null && wave.Week - s.Week <= 7 ? wave.People : 0;
                int homesComing = s.Count(Kind.Home, LotState.Building) * s.HomesPerBlock;
                float powerComing = s.Lots.Where(l => l.Kind == Kind.Power && l.State == LotState.Building).Count() * 16f;
                float pop = Math.Max(1, n.Population + soon);
                Kind? need = null;
                if (n.Homes - n.TempHomes + homesComing < n.Population + soon) need = Kind.Home;
                else if (n.PowerMade + powerComing < n.PowerUsed + 6) need = Kind.Power;
                else if (n.MaterialIncome < 40 && s.Count(Kind.Supply, LotState.Building) == 0) need = Kind.Supply;
                else if (n.Care * n.Population / pop < 0.95f && s.Count(Kind.Care, LotState.Building) == 0) need = Kind.Care;
                else if (n.Goods * n.Population / pop < 0.95f && s.Count(Kind.Shop, LotState.Building) == 0) need = Kind.Shop;
                else if (style != Style.Auto && n.Culture * n.Population / pop < 0.9f && s.Count(Kind.Culture, LotState.Building) == 0) need = Kind.Culture;
                else if (style == Style.Auto && n.AutoCulture * n.Population / pop < 0.9f && s.Count(Kind.Culture, LotState.Building) == 0) need = Kind.Culture;
                if (need == null) return;
                var lot = s.NearestOpen(need.Value);
                var mode = need == Kind.Home ? Mode.Human : style == Style.Auto ? Mode.Auto : style == Style.Human ? (n.Staffing < 0.85f ? Mode.Auto : Mode.Human) : n.Staffing < 0.97f ? Mode.Auto : Mode.Human;
                if (lot == null || !s.Build(lot, mode)) return;
            }
        }

        [Test]
        public void DoingNothingFails()
        {
            var s = new SettleSession();
            for (int i = 0; i < 200 && !s.Over; i++)
            {
                if (s.PendingEvent != null) { s.Answer(Array.FindIndex(s.PendingEvent.Choices, c => s.Allowed(c))); continue; }
                s.EndWeek();
            }
            Assert.IsTrue(s.Over);
            Assert.IsFalse(s.Passed, s.EndText);
        }

        [Test]
        public void PreparingForEachWavePassesEitherWay()
        {
            foreach (var style in new[] { Style.Auto, Style.Human, Style.Mixed })
            {
                var s = Play(style);
                Assert.IsTrue(s.Over && s.Passed, $"{style}: {s.EndTitle} {s.EndText} 만족 {s.Satisfaction:0} 의욕 {s.Purpose:0}");
            }
        }

        [Test]
        public void LeaningOnTheAiCostsPurpose()
        {
            var auto = Play(Style.Auto);
            var human = Play(Style.Human);
            Assert.Less(auto.Purpose + 15, human.Purpose, $"AI {auto.Purpose:0} / 사람 {human.Purpose:0}");
            Assert.Greater(auto.Read().Idle, human.Read().Idle);
        }

        [Test]
        public void LotsFollowTheModelPlan()
        {
            var s = new SettleSession();
            Assert.AreEqual(216, s.Lots.Count);
            Assert.AreEqual("H", s.Lots[0].Key);
            Assert.AreEqual("S", s.Lots[17].Key);
            Assert.AreEqual(7, s.Count(Kind.Home, LotState.Built));
            Assert.AreEqual(SettleContent.OpenAhead, s.OpenCount(Kind.Home));
        }

        // not a guard: prints a week-by-week trace for tuning (dotnet test --logger "console;verbosity=detailed")
        [Test]
        public void Trace()
        {
            foreach (var style in new[] { Style.Auto, Style.Human, Style.Mixed })
            {
                TestContext.WriteLine($"== {style}");
                var s = Play(style, (x, w) =>
                {
                    if (w % 4 != 1) return;
                    var n = x.Read();
                    TestContext.WriteLine($"w{w,2} pop {n.Population,5} homes {n.Homes,5} mat {x.Materials,4:0}(+{n.MaterialIncome:0}) pow {n.PowerMade:0}/{n.PowerUsed:0} jobs {n.Jobs}/{n.Labour} idle {n.IdleShare:P0} care {n.Care:0.00} goods {n.Goods:0.00} cult {n.Culture:0.00} sat {x.Satisfaction:0}->{n.SatisfactionTarget:0} pur {x.Purpose:0}->{n.PurposeTarget:0} build {n.Building}+{n.Waiting}/{n.Crews}");
                });
                TestContext.WriteLine($"-> {s.EndTitle} | {s.EndText} | 만족 {s.Satisfaction:0} 의욕 {s.Purpose:0} peakHomeless {s.PeakHomeless}");
            }
        }
    }
}

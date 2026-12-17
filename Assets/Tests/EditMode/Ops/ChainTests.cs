using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sector.Ops.Chain;

namespace Sector.Ops.Tests
{
    // The first check of the linkage-and-chain model (docs/CHAIN_MODEL.md, part 1 §9).
    public class ChainTests
    {
        const int Seeds = 100, Weeks = 52;

        static ChainSim Run(ulong seed, bool curfew = false, bool delivery = false, bool jobMatch = false, int weeks = Weeks)
        {
            var sim = new ChainSim(seed);
            if (curfew)
                sim.SetCurfew(0, true);
            if (delivery)
                sim.SetDelivery(1f);
            if (jobMatch)
                sim.SetJobMatch(true);
            sim.Run(weeks);
            return sim;
        }

        static IEnumerable<ChainSim> Many(bool curfew = false, bool delivery = false, bool jobMatch = false, int seeds = Seeds)
        {
            for (ulong s = 1; s <= (ulong)seeds; s++)
                yield return Run(s, curfew, delivery, jobMatch);
        }

        static int FirstNote(ChainSim sim, string key) => sim.Log.Notes.FirstOrDefault(n => n.Key == key)?.Id ?? -1;

        // Criterion 5: left alone, the city neither runs away nor freezes.
        [Test]
        public void LeftAloneStaysCalm()
        {
            foreach (var sim in Many(seeds: 30))
            {
                var face = sim.Read();
                Assert.That(face.Happiness, Is.InRange(52f, 57f));
                Assert.That(sim.Places.Cast<Place>().Sum(p => Math.Abs(p.Count - p.BaseCount)), Is.LessThanOrEqualTo(1));
                Assert.AreEqual(0, sim.Gatherings);
            }
        }

        [Test]
        public void EveryRunStaysInRange()
        {
            for (int combo = 0; combo < 8; combo++)
                foreach (var sim in Many((combo & 1) != 0, (combo & 2) != 0, (combo & 4) != 0, 20))
                {
                    foreach (var l in sim.Layers)
                    {
                        Assert.That(l.Mood, Is.InRange(0f, 100f));
                        Assert.That(l.Aspiration, Is.InRange(0f, 100f));
                        Assert.That(l.Pop, Is.GreaterThan(0f));
                    }
                    foreach (var p in sim.Places)
                    {
                        Assert.That(p.Count, Is.GreaterThanOrEqualTo(0));
                        Assert.False(float.IsNaN(p.Revenue) || float.IsNaN(p.Health));
                    }
                    Assert.That(sim.Tension, Has.All.InRange(0f, 100f));
                }
        }

        // Criteria 1 and 2 (chain 3): a curfew in the commercial district closes night spots there after a delay,
        // and the closure traces back to the curfew.
        [Test]
        public void CurfewClosesNightSpotsAfterADelay()
        {
            var firsts = new List<int>();
            int traced = 0;
            foreach (var sim in Many(curfew: true))
            {
                var night = sim.Places[0, (int)PlaceKind.Night];
                if (night.FirstClose < 0)
                    continue;
                firsts.Add(night.FirstClose);
                int closed = FirstNote(sim, "count:0:1");
                if (sim.Log.LeadsBackTo(closed, "영업 시간 규제") && sim.Log.Depth(closed) >= 3)
                    traced++;
            }
            Assert.That(firsts.Count, Is.GreaterThanOrEqualTo(80), "most runs lose a night spot");
            firsts.Sort();
            Assert.That(firsts[firsts.Count / 2], Is.InRange(4, 8), "the median first closure comes 4-8 weeks in");
            Assert.That(traced, Is.GreaterThanOrEqualTo(firsts.Count * 9 / 10), "closures trace back to the curfew");
        }

        // Chain 3 continued: night life moves to the homes district, and its elderly and parents feel it.
        [Test]
        public void CurfewMovesNightLifeToTheHomes()
        {
            var alone = Many(seeds: 40).ToList();
            var curfew = Many(curfew: true, seeds: 40).ToList();
            Assert.That(curfew.Average(s => s.Places[1, 1].Count), Is.GreaterThan(alone.Average(s => s.Places[1, 1].Count) + 0.5));
            float Elderly(ChainSim s) => s.Layers.First(l => l.Zone == 1 && l.Group == Group.Elderly).Mood;
            Assert.That(curfew.Average(Elderly), Is.LessThan(alone.Average(Elderly) - 1f));
        }

        // Chain 2: AI delivery pleases the elderly but closes shops and hurts merchants; closures trace back to it.
        [Test]
        public void DeliveryClosesShopsAndSplitsGroups()
        {
            var alone = Many(seeds: 40).ToList();
            var delivery = Many(delivery: true, seeds: 40).ToList();
            float Mood(ChainSim s, Group g) => s.Layers.Where(l => l.Group == g).Average(l => l.Mood);
            Assert.That(delivery.Average(s => Mood(s, Group.Elderly)), Is.GreaterThan(alone.Average(s => Mood(s, Group.Elderly)) + 2f));
            Assert.That(delivery.Average(s => Mood(s, Group.Merchants)), Is.LessThan(alone.Average(s => Mood(s, Group.Merchants)) - 2f));
            int closing = delivery.Count(s => s.Places[0, 0].FirstClose >= 0);
            Assert.That(closing, Is.GreaterThanOrEqualTo(28));
            int traced = delivery.Count(s => s.Places[0, 0].FirstClose >= 0 && s.Log.LeadsBackTo(FirstNote(s, "count:0:0"), "AI 배송"));
            Assert.That(traced, Is.GreaterThanOrEqualTo(closing * 9 / 10));
        }

        // Criterion 6: the same levers branch differently from seed to seed.
        [Test]
        public void BranchesDifferBetweenRuns()
        {
            var picked = new HashSet<string>();
            foreach (var sim in Many(curfew: true))
                foreach (int id in sim.Branches)
                {
                    var n = sim.Log.Get(id);
                    if (n.Key.StartsWith("branch:night"))
                        picked.Add(n.Options[n.Picked].Label);
                }
            Assert.That(picked.Count, Is.GreaterThanOrEqualTo(3));
        }

        static Face Mean(IEnumerable<ChainSim> runs)
        {
            var faces = runs.Select(s => s.Read().ToArray()).ToList();
            var m = Enumerable.Range(0, 5).Select(i => faces.Average(f => f[i])).ToArray();
            return new Face { Happiness = m[0], Stability = m[1], Aspiration = m[2], Variety = m[3], RealAutonomy = m[4] };
        }

        static string Describe(int combo) =>
            ((combo & 1) != 0 ? "규제" : "-") + "/" + ((combo & 2) != 0 ? "배송" : "-") + "/" + ((combo & 4) != 0 ? "구직" : "-");

        // Criterion 4: the eight lever combinations make different societies, and none is best at everything.
        [Test]
        public void CombinationsMakeDifferentSocieties()
        {
            var faces = Enumerable.Range(0, 8).Select(c => Mean(Many((c & 1) != 0, (c & 2) != 0, (c & 4) != 0, 30)).ToArray()).ToList();
            for (int c = 0; c < 8; c++)
                TestContext.WriteLine(Describe(c) + "  " + string.Join("  ", faces[c].Select((v, i) => $"{Face.Names[i]} {v:0.0}")));
            for (int a = 0; a < 8; a++)
                for (int b = a + 1; b < 8; b++)
                {
                    double d = Math.Sqrt(faces[a].Zip(faces[b], (x, y) => (x - y) * (x - y)).Sum());
                    Assert.That(d, Is.GreaterThan(1.0), $"{Describe(a)} and {Describe(b)} look the same");
                }
            bool Dominates(float[] x, float[] y) => x.Zip(y, (p, q) => p >= q).All(v => v) && x.Zip(y, (p, q) => p > q).Any(v => v);
            for (int a = 0; a < 8; a++)
                Assert.False(Enumerable.Range(0, 8).Where(b => b != a).All(b => Dominates(faces[a], faces[b])), $"{Describe(a)} wins at everything");
            int front = Enumerable.Range(0, 8).Count(a => !Enumerable.Range(0, 8).Any(b => b != a && Dominates(faces[b], faces[a])));
            Assert.That(front, Is.GreaterThanOrEqualTo(3), "several ways to be best");
        }

        // Criterion 6: runs spread, but each lever's tendency stands out from the spread.
        [Test]
        public void TendenciesStandOutFromLuck()
        {
            var alone = Many(seeds: 60).Select(s => s.Read().Variety).ToList();
            var jobs = Many(jobMatch: true, seeds: 60).Select(s => s.Layers.Where(l => l.Group == Group.Youth).Average(l => l.Aspiration)).ToList();
            // Studios are used by the elderly and parents too, so within a year they lose customers but rarely close.
            float StudioVisits(ChainSim s) => (s.Places[0, 2].Visits + s.Places[1, 2].Visits) / (s.Places[0, 2].BaseVisits + s.Places[1, 2].BaseVisits);
            var jobsStudio = Many(jobMatch: true, seeds: 60).Select(StudioVisits).ToList();
            var curfew = Many(curfew: true, seeds: 60).Select(s => s.Read().Variety).ToList();
            double Sd(List<float> v) => Math.Sqrt(v.Select(x => (x - v.Average()) * (x - v.Average())).Average());
            Assert.That(Sd(curfew), Is.GreaterThan(0.5), "curfew runs differ");
            Assert.That(alone.Average() - curfew.Average(), Is.GreaterThan(3 * Sd(curfew) / Math.Sqrt(curfew.Count)));
            Assert.That(jobs.Average(), Is.LessThan(ChainSim.BaseAspiration - 5f), "assigned careers wear young people's aspiration down");
            TestContext.WriteLine($"studio footfall with job matching: {jobsStudio.Average():0.00} of the start");
            Assert.That(jobsStudio.Average(), Is.LessThan(0.95f), "and the places to learn and make lose customers");
        }

        // Criterion 3: prints a few traces for a person to read.
        [Test]
        public void PrintTraces()
        {
            var sim = Run(7, curfew: true, delivery: true, jobMatch: true);
            foreach (string key in new[] { "count:0:1", "count:0:0", "count:1:1", "count:0:2", "gathering:0", "gathering:1" })
            {
                int id = FirstNote(sim, key);
                if (id >= 0)
                    TestContext.WriteLine(sim.Log.Trace(id));
            }
            int curfewNote = FirstNote(sim, "lever:curfew:0");
            TestContext.WriteLine(sim.Log.Forward(curfewNote, 4));
            TestContext.WriteLine($"notes {sim.Log.Notes.Count}, branches {sim.Branches.Count}, gatherings {sim.Gatherings}");
            Assert.That(sim.Log.Notes.Count, Is.GreaterThan(10));
        }
    }
}

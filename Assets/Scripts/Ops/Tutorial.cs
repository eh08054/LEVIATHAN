using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // The first month of a first game, played as a fixed tutorial (2026-12-17). The script is the best opening found by
    // simulation (24 seeds, the sum of the five charter readings over their 2071 thresholds at the year's end): take the
    // 조용한 도시 directive, run 배급제, build a park, answer anomalies for information until 도시 센서 research can
    // start, build a care centre once 행정력 allows, and let the month run, answering events by the World Union
    // criterion (as the event window's chips show it) and scenes by guiding. Every seed keeps all five readings.
    // The UI walks the player through exactly these steps (OpsTutorial.cs); skipping the tutorial calls Run, which
    // takes the same steps at once, so a skipped tutorial leaves the same city as a finished one.
    public static class Tutorial
    {
        public const string Directive = "c_quiet";
        public const string Policy = "ration";
        public static readonly string[] Builds = { "park", "care" };
        public const string ResearchId = "tech1";

        public enum Step
        {
            Directive,  // take the World Union's directive
            Policy,     // switch on the policy
            Build,      // build the next of Builds (NextBuild)
            Research,   // start the research
            Anomaly,    // answer an anomaly for information (the research needs it)
            Event,      // answer the waiting event
            Scene,      // answer the waiting scene
            Run,        // let time run
            Done,       // the first monthly report has arrived
        }

        public static Step Next(OpsSession s)
        {
            if (s.Report != null || s.IsOver)
                return Step.Done;
            if (s.PendingEvent != null)
                return Step.Event;
            if (s.PendingScene != null)
                return Step.Scene;
            if (s.DirectiveOffer != null)
                return Step.Directive;
            if (!s.IsActive(Policy) && s.CanEnable(Policy, out _))
                return Step.Policy;
            if (NextBuild(s) != null)
                return Step.Build;
            if (!ResearchStarted(s))
            {
                if (s.CanResearch(ResearchId, out _))
                    return Step.Research;
                if (NextAnomaly(s) != null)
                    return Step.Anomaly;
            }
            return Step.Run;
        }

        public static bool ResearchStarted(OpsSession s) => s.CurrentResearch != null || s.Done.Count > 0;

        // The next facility of the script still to build (null when all stand or the next one can't be paid yet).
        // Only the first is built at once: the rest wait until the research has started, since building them first
        // leaves too little 행정력 for the research in some months.
        public static string NextBuild(OpsSession s)
        {
            var id = PendingBuild(s);
            int at = id == null ? -1 : Array.IndexOf(Builds, id);
            return id != null && (at == 0 || ResearchStarted(s)) && s.CanBuild(id, out _) ? id : null;
        }

        // the next facility of the script not built yet, whether or not it can be built now
        public static string PendingBuild(OpsSession s)
        {
            for (int i = 0; i < Builds.Length; i++)
                if (s.Built.Count(b => b == Builds[i]) < Builds.Take(i + 1).Count(b => b == Builds[i]))
                    return Builds[i];
            return null;
        }

        public static int BuildZone(OpsSession s, string id) => s.BestZone(id);

        public static int DirectiveIndex(OpsSession s)
        {
            int at = s.DirectiveOffer?.IndexOf(Directive) ?? -1;
            return at >= 0 ? at : 0;
        }

        // The criteria each option is best under, judged on the charter readings ahead exactly as the event window
        // shows them (its '… 기준 최선' chips).
        public static List<string>[] Criteria(OpsSession s, EventDef def)
        {
            var baseline = s.CharterAhead(new Delta(), OpsTuning.ImpactWeeks);
            return s.OptimalFor(def, def.Options.Select(o => s.EventCharterRange(o, baseline)).ToList());
        }

        public static bool BestForUnion(List<string> criteria) => criteria.Any(c => c.Contains("세계연합"));

        // the event option that is best under the World Union's evaluation, else a guiding one, else the first allowed
        public static int EventOption(OpsSession s, EventDef def) => EventOption(s, def, Criteria(s, def));

        public static int EventOption(OpsSession s, EventDef def, List<string>[] best)
        {
            for (int o = 0; o < def.Options.Count; o++)
                if (BestForUnion(best[o]) && s.CanChoose(def.Options[o], out _))
                    return o;
            var allowed = Enumerable.Range(0, def.Options.Count).Where(o => s.CanChoose(def.Options[o], out _)).ToList();
            if (allowed.Count == 0)
                return 0;
            return allowed.OrderBy(o => def.Options[o].Tag == ResponseTag.Guide ? 0 : 1).First();
        }

        // a scene is answered by guiding (or its first option; -1 when it only has to be seen)
        public static int SceneOption(SceneDef scene)
        {
            if (scene == null || scene.Options.Count == 0)
                return -1;
            return System.Math.Max(0, scene.Options.FindIndex(o => o.Tag == ResponseTag.Guide));
        }

        // The anomaly to answer now, while the research still lacks information: the first with a fitting response in
        // the order the observation page lists them (most serious, then soonest to pass).
        public static Anomaly NextAnomaly(OpsSession s) =>
            s.Info >= Research.Get(ResearchId).Info ? null
            : s.Anomalies.OrderByDescending(a => a.Kind).ThenBy(a => a.Expire).FirstOrDefault(a => AnomalyResponse(s, a) >= 0);

        // The response that teaches the AI the most, among those that leave enough 행정력 for the research (answers
        // that cost 행정력 would otherwise keep the research waiting all month).
        public static int AnomalyResponse(OpsSession s, Anomaly a)
        {
            var rs = Tension.ResponsesFor(a.Kind);
            float keep = Research.Get(ResearchId).Energy;
            int pick = -1;
            for (int i = 0; i < rs.Count; i++)
                if (s.CanRespond(a, rs[i], out _) && (rs[i].Energy <= 0f || s.Energy - rs[i].Energy >= keep)
                    && (pick < 0 || rs[i].Info > rs[pick].Info))
                    pick = i;
            return pick;
        }

        // Plays the script until the first monthly report (left open, as the tutorial leaves it). Returns the steps taken.
        public static List<Step> Run(OpsSession s)
        {
            var taken = new List<Step>();
            for (int guard = 0; guard < 2000; guard++)
            {
                var step = Next(s);
                if (step == Step.Done)
                    break;
                taken.Add(step);
                Take(s, step);
            }
            return taken;
        }

        // takes one step of the script as the player would
        public static void Take(OpsSession s, Step step)
        {
            switch (step)
            {
                case Step.Directive: s.ChooseDirective(DirectiveIndex(s)); break;
                case Step.Policy: s.Enable(Policy); break;
                case Step.Build:
                    var id = NextBuild(s);
                    s.Build(id, BuildZone(s, id));
                    break;
                case Step.Research: s.StartResearch(ResearchId); break;
                case Step.Anomaly:
                    var a = NextAnomaly(s);
                    s.Respond(a.Id, AnomalyResponse(s, a));
                    break;
                case Step.Event: s.Resolve(EventOption(s, OpsEvents.Get(s.PendingEvent))); break;
                case Step.Scene: s.ResolveScene(SceneOption(Story.Scene(s.PendingScene))); break;
                case Step.Run: s.AdvanceDay(); break;
            }
        }
    }
}

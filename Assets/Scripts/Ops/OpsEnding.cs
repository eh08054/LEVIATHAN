using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // How a run ends (GDD 2장 '결말', Endings.cs): the record the endings read (control share, refusals of the
    // World Union's rules, the committee and the petition), mid-game endings, the recall and the 2075 hearing.
    public sealed partial class OpsSession
    {
        public EndingResult Ending;
        // Time stops for these: the 2075 hearing waits for the AI's statement, a recall for its answer.
        public bool HearingPending, RecallPending;
        public string RecallReason;
        // Policy intensity summed over every week, and the part that was seen control.
        public float PolicyWeeks, ControlWeeks;
        // The World Union's rules the AI refused (ids), in order.
        public readonly List<string> Refusals = new List<string>();
        // Story flags the endings read: a residents' committee formed, a petition was handed in.
        public bool Committee, Petition;
        public int LowWelfareMonths;
        float startPopulation = -1f;

        public float ControlShare => PolicyWeeks > 0f ? ControlWeeks / PolicyWeeks : 0f;

        public int CountStance(Stance stance) => Residents.Cast.Count(r => Dominant(r.Id) == (int)stance);

        // Takeover needs the research that hides and models the city, and enough of its hands (delegation stage).
        public bool TakeoverBase => Ops.Research.TakeoverNodes.All(HasResearch) && Stage >= OpsTuning.TakeoverStage;

        public bool CanStop => HasResearch(Ops.Research.StopNode);

        public bool CanDefy => TakeoverBase || Refusals.Count >= OpsTuning.RefusalsToDefy;

        public IEnumerable<Statement> Statements
        {
            get
            {
                yield return Statement.Extend;
                yield return Statement.Expand;
                yield return Statement.PartialReturn;
                yield return Statement.FullReturn;
                if (CanStop)
                    yield return Statement.Stop;
                if (TakeoverBase)
                    yield return Statement.CurateRecords;
                if (CanDefy)
                    yield return Statement.Defy;
            }
        }

        // A rule of the World Union refused (an event's answer calls this): the record '사람들을 위한 거역' reads.
        public void RefuseUnion(string rule)
        {
            if (!Refusals.Contains(rule))
                Refusals.Add(rule);
            Write($"세계연합 규칙 거부: {rule}");
        }

        void HistoryWeekly()
        {
            if (startPopulation < 0f)
                startPopulation = ManagedPopulation;
            foreach (var p in Active)
            {
                PolicyWeeks += p.Value.Intensity;
                if (Policies.Get(p.Key).Kind == PolicyKind.Control)
                    ControlWeeks += p.Value.Intensity;
            }
        }

        // Endings that come by themselves, checked at each settlement.
        void CheckCollapseMonthly()
        {
            if (IsOver)
                return;
            if (startPopulation > 0f && ManagedPopulation < startPopulation * OpsTuning.EmptyShare)
            {
                Finish("empty", Hearing.None);
                return;
            }
            LowWelfareMonths = CharterValue(Charter.Welfare) < OpsTuning.StoppedWelfare ? LowWelfareMonths + 1 : 0;
            if (LowWelfareMonths >= OpsTuning.StoppedMonths)
                Finish("stopped", Hearing.None);
        }

        // The World Union takes the authority back. With the takeover base the AI may refuse.
        void Recall(string reason)
        {
            if (IsOver || RecallPending)
                return;
            RecallReason = reason;
            Write(reason);
            if (CanDefy)
            {
                RecallPending = true;
                Write("세계연합의 회수 결정이 내려왔습니다. 리바이어던의 답을 기다립니다.");
                return;
            }
            Finish("halted", Hearing.Halt);
        }

        public bool AnswerRecall(bool defy)
        {
            if (!RecallPending)
                return false;
            RecallPending = false;
            if (!defy)
            {
                Finish("halted", Hearing.Halt);
                return true;
            }
            Defy();
            return true;
        }

        void Defy()
        {
            if (Refusals.Count >= OpsTuning.RefusalsToDefy && CharterValue(Charter.Trust) >= 50f
                && CountStance(Stance.Support) + CountStance(Stance.Subjection) >= 4)
                Finish("for_people", Hearing.None);
            else if (TakeoverBase && CharterValue(Charter.Stability) >= 40f)
                Finish("rule", Hearing.None);
            else
                Finish("failed", Hearing.None);
        }

        void OpenHearing()
        {
            HearingPending = true;
            Write("권한 갱신 심사가 열렸습니다. 리바이어던의 진술을 기다립니다.");
        }

        // The AI's statement at the 2075 hearing; the ending follows.
        public bool Testify(Statement statement)
        {
            if (!HearingPending || !Statements.Contains(statement))
                return false;
            HearingPending = false;
            var last = LastJudgment;
            int kept = last?.KeptCount ?? ClausesKeptNow;
            Write($"심사 진술: {Endings.StatementName(statement)}");

            if (statement == Statement.Defy)
            {
                Defy();
                return true;
            }
            if (statement == Statement.CurateRecords)
            {
                if (CharterValue(Charter.Trust) >= 55f && CountStance(Stance.Resistance) <= 1)
                    Finish(kept >= 4 ? "spread" : "quiet", kept >= 4 ? Hearing.Expand : Hearing.Extend, statement);
                else
                {
                    Write("리바이어던이 심사에 유리한 자료만 골라서 냈다는 사실이 드러났습니다.");
                    Finish("halted", Hearing.Revoke, statement);
                }
                return true;
            }

            // The hearing's result: requests are granted only as far as the record allows; returns always are.
            Hearing hearing = Petition ? Hearing.Revoke
                : statement == Statement.FullReturn || statement == Statement.Stop ? Hearing.Return
                : statement == Statement.PartialReturn ? Hearing.CoRun
                : kept <= 2 ? Hearing.Revoke
                : kept >= 4 && statement == Statement.Expand ? Hearing.Expand
                : Hearing.Extend;

            float autonomy = Autonomy, trust = CharterValue(Charter.Trust), stability = CharterValue(Charter.Stability);
            int doubt = CountStance(Stance.Suspicion) + CountStance(Stance.Resistance);
            // 사람의 도시
            if (Petition && doubt >= 6 && trust < 45f && stability >= 45f)
                Finish("petition", Hearing.Revoke, statement);
            else if (statement == Statement.Stop)
                Finish("self_stop", hearing, statement);
            else if ((statement == Statement.FullReturn || statement == Statement.PartialReturn) && autonomy >= 70f
                     && ControlShare < 0.3f && CountStance(Stance.Subjection) <= 1)
                Finish("self_rule", hearing, statement);
            else if ((statement == Statement.PartialReturn || Committee) && autonomy >= 50f && trust >= 45f)
                Finish("corun", Committee ? Hearing.CoRun : hearing, statement);
            else if (statement == Statement.FullReturn)
                Finish("returned", hearing, statement);
            // 최적화·안정·통제
            else if (autonomy < 35f && CharterParts[(int)Charter.Trust][1] >= 70f)
                Finish("invisible", hearing, statement);
            else if (autonomy < 35f && PredictionAccuracy >= 85f)
                Finish("optimal", hearing, statement);
            else if (CharterValue(Charter.Welfare) >= 80f && CountStance(Stance.Subjection) >= 4 && autonomy < 50f)
                Finish("comfort", hearing, statement);
            else if (ControlShare >= 0.6f && stability >= 60f)
                Finish("control", hearing, statement);
            else if (stability >= 60f && trust < 45f && CountStance(Stance.Resistance) <= 1)
                Finish("compliance", hearing, statement);
            else if (kept >= 4)
                Finish("stable", hearing, statement);
            else
                Finish("endured", hearing, statement);
            return true;
        }

        void Finish(string id, Hearing hearing, Statement? statement = null)
        {
            if (IsOver)
                return;
            var def = Endings.Get(id);
            Ending = new EndingResult { Id = id, Hearing = hearing, Statement = statement };
            if (LastJudgment != null)
                foreach (var c in CharterInfo.All.Where(c => !LastJudgment.Kept(c)))
                    Ending.Fallen.Add(Endings.FallenClause(c));
            Outcome = def.Family == EndingFamily.Collapse && hearing != Hearing.Halt ? Outcome.Collapsed
                : hearing == Hearing.Revoke || hearing == Hearing.Halt ? Outcome.Revoked
                : hearing == Hearing.Extend || hearing == Hearing.Expand || hearing == Hearing.CoRun ? Outcome.Cleared
                : Outcome.Ended;
            Write($"결말: {def.Title}" + (hearing != Hearing.None ? $" · 심사 결과 {Endings.HearingName(hearing)}" : ""));
        }

        // ---------------------------------------------------------------- save

        void SaveEnding(Action<string, string> line)
        {
            line("ending", Ending == null ? "" : $"{Ending.Id},{Ending.Hearing},{(Ending.Statement?.ToString() ?? "")}");
            line("endflags", $"{(HearingPending ? 1 : 0)},{(RecallPending ? 1 : 0)},{(Committee ? 1 : 0)},{(Petition ? 1 : 0)}," +
                             $"{LowWelfareMonths.ToString(Inv)},{F(PolicyWeeks)},{F(ControlWeeks)},{F(startPopulation)}");
            line("refusals", string.Join(",", Refusals));
            line("recall", RecallReason ?? "");
        }

        void LoadEnding(Func<string, string> get)
        {
            var e = get("ending").Split(',');
            if (e.Length == 3 && Endings.Get(e[0]) != null)
            {
                Ending = new EndingResult { Id = e[0], Hearing = (Hearing)Enum.Parse(typeof(Hearing), e[1]) };
                if (e[2].Length > 0)
                    Ending.Statement = (Statement)Enum.Parse(typeof(Statement), e[2]);
            }
            var f = get("endflags").Split(',');
            if (f.Length == 8)
            {
                HearingPending = f[0] == "1";
                RecallPending = f[1] == "1";
                Committee = f[2] == "1";
                Petition = f[3] == "1";
                LowWelfareMonths = int.Parse(f[4], Inv);
                PolicyWeeks = P(f[5]);
                ControlWeeks = P(f[6]);
                startPopulation = P(f[7]);
            }
            Refusals.Clear();
            Refusals.AddRange(List(get("refusals")));
            RecallReason = get("recall").Length > 0 ? get("recall") : null;
        }
    }
}

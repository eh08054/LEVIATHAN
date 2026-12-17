using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Sector.Ops.Chain
{
    // One thing that happened in the city, and what led to it (docs/CHAIN_MODEL.md, 'tracing').
    public sealed class ChainNote
    {
        public int Id;
        public int Week;
        // What the note is about: a lever, a watched quantity, a place count, a branch.
        public string Key;
        public string Text;
        public readonly List<int> Parents = new List<int>();
        public readonly List<int> Children = new List<int>();
        // A branch: the ways it could have gone, their chances, and the one taken.
        public List<(string Label, float Chance)> Options;
        public int Picked = -1;
    }

    // One part of a computed value and where it came from (a lever or another quantity's key).
    public struct Term
    {
        public string Source;
        public float Amount;

        public Term(string source, float amount)
        {
            Source = source;
            Amount = amount;
        }
    }

    // A quantity that writes a note each time it moves another step away from (or back toward) where it started.
    public sealed class Watch
    {
        public string Key, Label;
        public bool Ratio;
        public float Step;
        public int Band;
    }

    public sealed class ChainLog
    {
        public readonly List<ChainNote> Notes = new List<ChainNote>();
        readonly Dictionary<string, int> latest = new Dictionary<string, int>();
        readonly Dictionary<string, Watch> watches = new Dictionary<string, Watch>();

        public ChainNote Get(int id) => Notes[id];

        public ChainNote Add(int week, string key, string text, IEnumerable<int> parents = null)
        {
            var note = new ChainNote { Id = Notes.Count, Week = week, Key = key, Text = text };
            if (parents != null)
                foreach (int p in parents.Distinct())
                    if (p >= 0 && p < Notes.Count)
                    {
                        note.Parents.Add(p);
                        Notes[p].Children.Add(note.Id);
                    }
            Notes.Add(note);
            latest[key] = note.Id;
            return note;
        }

        public int Latest(string key) => latest.TryGetValue(key, out int id) ? id : -1;

        public int BandOf(string key) => watches.TryGetValue(key, out var w) ? w.Band : 0;

        // Finds a note for a source: an exact key, a pattern with one '*' (the newest match),
        // or "best:a|b|c" (the watched key that has moved furthest).
        public int Resolve(string source)
        {
            if (string.IsNullOrEmpty(source))
                return -1;
            if (source.StartsWith("best:", StringComparison.Ordinal))
            {
                string bestKey = null;
                int bestBand = 0;
                foreach (string key in source.Substring(5).Split('|'))
                {
                    int band = Math.Abs(BandOf(key));
                    if (band > bestBand && Latest(key) >= 0)
                    {
                        bestBand = band;
                        bestKey = key;
                    }
                }
                return bestKey == null ? -1 : Latest(bestKey);
            }
            int star = source.IndexOf('*');
            if (star < 0)
                return Latest(source);
            string head = source.Substring(0, star), tail = source.Substring(star + 1);
            int found = -1;
            foreach (var pair in latest)
                if (pair.Key.StartsWith(head, StringComparison.Ordinal) && pair.Key.EndsWith(tail, StringComparison.Ordinal) && pair.Value > found)
                    found = pair.Value;
            return found;
        }

        // Writes a note when the value crosses into another band; its parents are the biggest terms pushing the same way.
        public ChainNote Check(int week, string key, string label, bool ratio, float step, float value, float baseline, IList<Term> terms)
        {
            if (!watches.TryGetValue(key, out var w))
                watches[key] = w = new Watch { Key = key, Label = label, Ratio = ratio, Step = step };
            float dev = ratio ? (baseline > 0f ? value / baseline - 1f : 0f) : value - baseline;
            int band = (int)(dev / step);
            if (band == w.Band)
                return null;
            int dir = Math.Sign(band - w.Band);
            bool back = Math.Abs(band) < Math.Abs(w.Band);
            w.Band = band;
            string text = ratio
                ? $"{label} {dev * 100f:+0;-0}%"
                : $"{label} {value:0} ({dev:+0;-0})";
            if (back)
                text += " · 되돌아오는 중";
            var parents = new List<int>();
            if (terms != null && terms.Count > 0)
            {
                float top = terms.Max(t => Math.Abs(t.Amount));
                foreach (var t in terms.Where(t => Math.Sign(t.Amount) == dir && Math.Abs(t.Amount) >= top * 0.2f)
                                       .OrderByDescending(t => Math.Abs(t.Amount)).Take(2))
                {
                    int id = Resolve(t.Source);
                    if (id >= 0)
                        parents.Add(id);
                }
            }
            return Add(week, key, text, parents);
        }

        static string Line(ChainNote n)
        {
            var sb = new StringBuilder();
            sb.Append(n.Text).Append(" (").Append(n.Week).Append("주)");
            if (n.Options != null)
            {
                sb.Append("  [가지: ");
                for (int i = 0; i < n.Options.Count; i++)
                {
                    if (i > 0)
                        sb.Append(" · ");
                    var o = n.Options[i];
                    string item = $"{o.Label} {o.Chance * 100f:0}%";
                    sb.Append(i == n.Picked ? "▶" + item : item);
                }
                sb.Append("]");
            }
            return sb.ToString();
        }

        // What led to a note, followed back through its parents.
        public string Trace(int id, int depth = 5)
        {
            var sb = new StringBuilder();
            sb.Append(Line(Notes[id])).Append('\n');
            Back(sb, id, 1, depth, new HashSet<int> { id });
            return sb.ToString();
        }

        void Back(StringBuilder sb, int id, int level, int depth, HashSet<int> seen)
        {
            if (level > depth)
                return;
            foreach (int p in Notes[id].Parents)
            {
                sb.Append(new string(' ', level * 2)).Append("← ").Append(Line(Notes[p])).Append('\n');
                if (seen.Add(p))
                    Back(sb, p, level + 1, depth, seen);
            }
        }

        // What a note led to.
        public string Forward(int id, int depth = 3)
        {
            var sb = new StringBuilder();
            sb.Append(Line(Notes[id])).Append('\n');
            Ahead(sb, id, 1, depth, new HashSet<int> { id });
            return sb.ToString();
        }

        void Ahead(StringBuilder sb, int id, int level, int depth, HashSet<int> seen)
        {
            if (level > depth)
                return;
            foreach (int c in Notes[id].Children)
            {
                sb.Append(new string(' ', level * 2)).Append("→ ").Append(Line(Notes[c])).Append('\n');
                if (seen.Add(c))
                    Ahead(sb, c, level + 1, depth, seen);
            }
        }

        // How many steps back a note's history goes.
        public int Depth(int id) => Notes[id].Parents.Count == 0 ? 0 : 1 + Notes[id].Parents.Max(Depth);

        // Whether any note behind this one has text containing the given words.
        public bool LeadsBackTo(int id, string words, int depth = 6)
        {
            if (Notes[id].Text.Contains(words))
                return true;
            return depth > 0 && Notes[id].Parents.Any(p => LeadsBackTo(p, words, depth - 1));
        }
    }
}

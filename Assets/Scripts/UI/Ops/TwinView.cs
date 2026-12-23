using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

namespace Sector.UI
{
    // The observation system's city view: a digital twin drawn in code. Districts are outlines, people are moving
    // points (one per few hundred residents), tense districts glow and anomalies pulse. Quiet by default: names and
    // numbers appear only for the district under the pointer. Clicking a district asks to zoom into its camera.
    public class TwinView : VisualElement
    {
        sealed class Dot
        {
            public int Zone;
            public Vector2 Pos, Target;
            public float Speed;
        }

        readonly Vector2[][] shapes;          // 0..100 grid
        readonly Func<int, int> stageOf;      // tension stage per district
        readonly Func<int, int> anomaliesOf;  // anomalies per district
        readonly Func<int, bool> openOf;
        readonly Func<int, int> peopleOf;     // dots per district
        readonly Func<int, string> labelOf;
        readonly List<Dot> dots = new List<Dot>();
        readonly Label hover;
        readonly List<Label> names = new List<Label>();
        int hoverZone = -1;
        float time;

        public event Action<int> ZoneClicked;

        // The palette: the glowing screen by default; Paper (the control-room trial, OpsRoom.cs) draws it as a printed map on the
        // map table: graph-paper grid in blue ink, districts in black ink, people as pencil dots, tension in red and brown ink,
        // the district under the pointer in LEVIATHAN's teal film. The paper itself is the .twin--paper background (RoomSkin.uss).
        sealed class Palette
        {
            public Color Grid, Line, Warn, Bad, Hover, Closed, Dot;
        }

        static readonly Palette Screen = new Palette
        {
            Grid = new Color(0.47f, 0.75f, 0.96f, 0.06f), Line = new Color(0.21f, 0.79f, 0.91f, 0.55f),
            Warn = new Color32(242, 182, 93, 255), Bad = new Color32(241, 109, 121, 255),
            Hover = new Color(0.6f, 0.95f, 1f, 1f), Closed = new Color(0.6f, 0.62f, 0.68f, 0.3f), Dot = new Color(0.55f, 0.85f, 1f),
        };

        static readonly Palette Ink = new Palette
        {
            Grid = new Color32(43, 74, 120, 34), Line = new Color32(28, 31, 36, 255),
            Warn = new Color32(160, 96, 26, 255), Bad = new Color32(179, 38, 30, 255),
            Hover = new Color32(44, 138, 149, 255), Closed = new Color32(87, 85, 73, 110), Dot = new Color32(60, 62, 66, 255),
        };

        Palette pal = Screen;
        Color Line => pal.Line;
        Color Warn => pal.Warn;
        Color Bad => pal.Bad;

        // printed-map look for the control-room trial
        public bool Paper
        {
            get => pal == Ink;
            set
            {
                pal = value ? Ink : Screen;
                EnableInClassList("twin--paper", value);
                MarkDirtyRepaint();
            }
        }

        // The route map (control room's 동선 지도, OpsRoomPages.cs): a pencil route between two districts' centres, LEVIATHAN's
        // forecast as a dashed teal line on to a third with a ring there, and red stickers (residents sharing the complaint).
        public int RouteFrom = -1, RouteTo = -1, Predict = -1;
        public Func<int, int> StickersOf;

        public Vector2 CentreOf(int zone) => Center(zone);

        // where a district's centre lands on screen (pixels), flat or isometric
        public Vector2 ScreenOf(int zone) => Map(Center(zone));

        // The isometric printed plan (the control room's 동선 지도, after Tools/Mockups/05_observe/room_watch_map.html): the grid's ground turned
        // 45° and halved in height, districts as inked plots (red hatching from 위험, brown at 주의), small boxes standing on them
        // as buildings (front, side and roof in three paper tones, taller in 관리), names lifted on tags. No people dots.
        // The ground and buildings draw on a static child that repaints only when the size, the hovered district or a stage
        // changes; stickers, routes and rings on a second child every step.
        bool iso;
        VisualElement isoGround, isoTop;
        public Func<int, float> TensionOf;
        public bool Iso
        {
            get => iso;
            set
            {
                iso = value;
                if (value && isoGround == null)
                {
                    isoGround = new VisualElement { pickingMode = PickingMode.Ignore };
                    isoGround.style.position = Position.Absolute;
                    isoGround.style.left = 0; isoGround.style.top = 0; isoGround.style.right = 0; isoGround.style.bottom = 0;
                    isoGround.generateVisualContent += DrawIsoGround;
                    isoTop = new VisualElement { pickingMode = PickingMode.Ignore };
                    isoTop.style.position = Position.Absolute;
                    isoTop.style.left = 0; isoTop.style.top = 0; isoTop.style.right = 0; isoTop.style.bottom = 0;
                    isoTop.generateVisualContent += DrawIsoTop;
                    Insert(0, isoGround);
                    Insert(1, isoTop);
                    RegisterCallback<GeometryChangedEvent>(_ => { boxes = null; isoGround.MarkDirtyRepaint(); PlaceNames(); });
                }
                PlaceNames();
                MarkDirtyRepaint();
            }
        }

        public TwinView(Vector2[][] shapes, Func<int, int> stageOf, Func<int, int> anomaliesOf, Func<int, bool> openOf,
            Func<int, int> peopleOf, Func<int, string> labelOf)
        {
            this.shapes = shapes;
            this.stageOf = stageOf;
            this.anomaliesOf = anomaliesOf;
            this.openOf = openOf;
            this.peopleOf = peopleOf;
            this.labelOf = labelOf;
            AddToClassList("twin");
            generateVisualContent += Draw;
            hover = new Label { pickingMode = PickingMode.Ignore };
            hover.AddToClassList("twin-hover");
            hover.style.display = DisplayStyle.None;
            Add(hover);
            RegisterCallback<PointerMoveEvent>(e =>
            {
                int z = ZoneAt(e.localPosition);
                hoverZone = z;
                if (z < 0)
                {
                    hover.style.display = DisplayStyle.None;
                    return;
                }
                hover.text = labelOf(z);
                hover.style.display = DisplayStyle.Flex;
                hover.style.left = e.localPosition.x + 14f;
                hover.style.top = e.localPosition.y + 10f;
            });
            RegisterCallback<PointerLeaveEvent>(_ =>
            {
                hoverZone = -1;
                hover.style.display = DisplayStyle.None;
            });
            RegisterCallback<ClickEvent>(e =>
            {
                int z = ZoneAt(e.localPosition);
                if (z >= 0 && openOf(z))
                    ZoneClicked?.Invoke(z);
            });
            // Small, dim district names so the map reads at a glance without shouting.
            for (int z = 0; z < shapes.Length; z++)
            {
                var name = new Label(labelOf(z).Split(' ')[0]) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("twin-name");
                name.style.left = Length.Percent(shapes[z].Min(v => v.x) + 1.5f);
                name.style.top = Length.Percent(shapes[z].Min(v => v.y) + 1.5f);
                names.Add(name);
                Add(name);
            }
            hover.BringToFront();
            Populate();
            schedule.Execute(() => Step(0.05f)).Every(50);
        }

        Vector2 At(Vector2 v) => new Vector2(contentRect.width * v.x / 100f, contentRect.height * v.y / 100f);

        // the isometric frame: X = ox + (u - w)·ax, Y = oy + (u + w)·ay - lift, u and w the grid's x and y in 0..1, fitted to the
        // rect from the shapes' own spread (room above for the tallest boxes and the name tags)
        float ox, oy, ax, ay, isoFor = -1f;
        void Frame()
        {
            var r = contentRect;
            if (r.width <= 0f) { ax = ay = 1f; return; }
            if (Mathf.Approximately(isoFor, r.width * 10000f + r.height)) return;
            isoFor = r.width * 10000f + r.height;
            float dmin = float.MaxValue, dmax = float.MinValue, smin = float.MaxValue, smax = float.MinValue;
            foreach (var sh in shapes)
                foreach (var v in sh)
                {
                    float u = v.x / 100f, w = v.y / 100f;
                    dmin = Mathf.Min(dmin, u - w); dmax = Mathf.Max(dmax, u - w);
                    smin = Mathf.Min(smin, u + w); smax = Mathf.Max(smax, u + w);
                }
            const float top = 70f, pad = 16f;
            ax = Mathf.Min((r.width - pad * 2f) / Mathf.Max(0.01f, dmax - dmin), (r.height - top - pad) / Mathf.Max(0.01f, smax - smin) * 2f);
            ay = ax * 0.5f;
            ox = r.width / 2f - (dmin + dmax) / 2f * ax;
            oy = top + (r.height - top - pad) / 2f - (smin + smax) / 2f * ay;
        }

        Vector2 IsoAt(Vector2 v, float lift = 0f)
        {
            Frame();
            float u = v.x / 100f, w = v.y / 100f;
            return new Vector2(ox + (u - w) * ax, oy + (u + w) * ay - lift);
        }

        Vector2 Map(Vector2 v) => iso ? IsoAt(v) : At(v);

        void PlaceNames()
        {
            for (int z = 0; z < names.Count; z++)
            {
                var n = names[z];
                if (!iso)
                {
                    n.style.left = Length.Percent(shapes[z].Min(v => v.x) + 1.5f);
                    n.style.top = Length.Percent(shapes[z].Min(v => v.y) + 1.5f);
                    continue;
                }
                n.EnableInClassList("twin-name--tag", true);
                var c = IsoAt(Center(z), ax * 0.13f);
                string word = labelOf(z).Split(' ')[0];
                if (TensionOf != null && openOf(z))
                {
                    float t = TensionOf(z);
                    string hex = t >= 60f ? "C0392B" : t >= 40f ? "B9771A" : "2F6B3A";
                    word += $" <color=#{hex}>{t:0}</color>";
                }
                n.text = word;
                n.style.left = c.x; n.style.top = c.y;
                n.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
            }
        }

        int ZoneAt(Vector2 local)
        {
            var r = contentRect;
            if (r.width <= 0f)
                return -1;
            var p = new Vector2(local.x / r.width * 100f, local.y / r.height * 100f);
            if (iso)
            {
                Frame();
                float a = (local.x - ox) / ax, b = (local.y - oy) / ay;
                p = new Vector2((a + b) / 2f * 100f, (b - a) / 2f * 100f);
            }
            for (int z = 0; z < shapes.Length; z++)
                if (Inside(shapes[z], p))
                    return z;
            return -1;
        }

        static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        Vector2 RandomIn(int zone)
        {
            var s = shapes[zone];
            float x0 = s.Min(v => v.x), x1 = s.Max(v => v.x), y0 = s.Min(v => v.y), y1 = s.Max(v => v.y);
            for (int i = 0; i < 12; i++)
            {
                var p = new Vector2(Random.Range(x0 + 2f, x1 - 2f), Random.Range(y0 + 2f, y1 - 2f));
                if (Inside(s, p))
                    return p;
            }
            return new Vector2(s.Average(v => v.x), s.Average(v => v.y));
        }

        void Populate()
        {
            dots.Clear();
            for (int z = 0; z < shapes.Length; z++)
            {
                if (!openOf(z))
                    continue;
                int n = peopleOf(z);
                for (int i = 0; i < n; i++)
                {
                    var p = RandomIn(z);
                    dots.Add(new Dot { Zone = z, Pos = p, Target = RandomIn(z), Speed = Random.Range(1.5f, 4f) });
                }
            }
        }

        int stageSig = -1;
        void Step(float dt)
        {
            time += dt;
            if (iso)
            {
                int sig = hoverZone + 1;
                for (int z = 0; z < shapes.Length; z++) sig = sig * 7 + (openOf(z) ? stageOf(z) + 1 : 0);
                if (sig != stageSig) { stageSig = sig; isoGround.MarkDirtyRepaint(); PlaceNames(); }
                isoTop.MarkDirtyRepaint();
                return;
            }
            foreach (var d in dots)
            {
                // In tense districts people drift together toward one spot (a gathering forming).
                var target = stageOf(d.Zone) >= 3 ? Center(d.Zone) + (d.Target - Center(d.Zone)) * 0.25f : d.Target;
                var to = target - d.Pos;
                if (to.magnitude < 0.6f)
                    d.Target = RandomIn(d.Zone);
                else
                    d.Pos += to.normalized * Mathf.Min(d.Speed * dt, to.magnitude);
            }
            MarkDirtyRepaint();
        }

        Vector2 Center(int zone) => new Vector2(shapes[zone].Average(v => v.x), shapes[zone].Average(v => v.y));

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 0f || iso)
                return;
            var p = ctx.painter2D;
            // grid
            p.strokeColor = pal.Grid;
            p.lineWidth = 1f;
            for (int i = 1; i < 20; i++)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(r.width * i / 20f, 0f));
                p.LineTo(new Vector2(r.width * i / 20f, r.height));
                p.Stroke();
                p.BeginPath();
                p.MoveTo(new Vector2(0f, r.height * i / 20f));
                p.LineTo(new Vector2(r.width, r.height * i / 20f));
                p.Stroke();
            }
            for (int z = 0; z < shapes.Length; z++)
            {
                bool open = openOf(z);
                int stage = open ? stageOf(z) : 0;
                var glow = stage >= 3 ? Bad : stage == 2 ? Warn : Line;
                p.BeginPath();
                p.MoveTo(At(shapes[z][0]));
                for (int i = 1; i < shapes[z].Length; i++)
                    p.LineTo(At(shapes[z][i]));
                p.ClosePath();
                float pulse = 0.5f + 0.5f * Mathf.Sin(time * 2.5f + z);
                // on paper a tense district is washed in its ink, the hovered one in the teal film; calm ones stay paper
                float wash = !open ? 0f : stage >= 2 ? (Paper ? 0.10f + 0.05f * pulse : 0.08f + 0.06f * pulse) : 0f;
                var fill = Paper && open && z == hoverZone ? pal.Hover : glow;
                if (Paper && open && z == hoverZone) wash = 0.16f;
                p.fillColor = new Color(fill.r, fill.g, fill.b, wash);
                p.Fill();
                p.strokeColor = !open ? pal.Closed
                    : z == hoverZone ? pal.Hover : new Color(glow.r, glow.g, glow.b, stage >= 2 ? 0.8f : Paper ? 0.7f : 0.35f);
                p.lineWidth = z == hoverZone ? 2.4f : Paper ? 1.4f : 1.2f;
                p.Stroke();
            }
            foreach (var d in dots)
            {
                int stage = stageOf(d.Zone);
                var c = stage >= 3 ? Bad : stage == 2 ? Warn : pal.Dot;
                p.fillColor = new Color(c.r, c.g, c.b, Paper ? 0.75f : 0.85f);
                p.BeginPath();
                p.Arc(At(d.Pos), 1.6f, 0f, 360f);
                p.Fill();
            }
            for (int z = 0; z < shapes.Length; z++)
            {
                int n = openOf(z) ? anomaliesOf(z) : 0;
                if (n == 0)
                    continue;
                var c = At(Center(z));
                float k = (time * 0.8f + z * 0.3f) % 1f;
                var col = stageOf(z) >= 4 ? Bad : Warn;
                p.strokeColor = new Color(col.r, col.g, col.b, 0.9f * (1f - k));
                p.lineWidth = 2f;
                p.BeginPath();
                p.Arc(c, 6f + k * 22f, 0f, 360f);
                p.Stroke();
                p.fillColor = col;
                p.BeginPath();
                p.Arc(c, 4f, 0f, 360f);
                p.Fill();
            }
            DrawRoute(p);
        }

        void DrawRoute(Painter2D p)
        {
            if (StickersOf != null)
            {
                var state = Random.state;
                for (int z = 0; z < shapes.Length; z++)
                {
                    int n = openOf(z) ? StickersOf(z) : 0;
                    Random.InitState(7 + z * 31);   // stickers stay where they were stuck
                    for (int i = 0; i < n; i++)
                    {
                        var at = Map(RandomIn(z));
                        p.fillColor = new Color32(214, 55, 46, 255);
                        p.BeginPath(); p.Arc(at, 4.5f, 0f, 360f); p.Fill();
                        p.strokeColor = new Color32(122, 23, 18, 255); p.lineWidth = 1f;
                        p.BeginPath(); p.Arc(at, 4.5f, 0f, 360f); p.Stroke();
                    }
                }
                Random.state = state;
            }
            if (RouteFrom >= 0 && RouteTo >= 0)
            {
                Vector2 a = Map(Center(RouteFrom)), b = Map(Center(RouteTo));
                var mid = Map(new Vector2(Center(RouteTo).x, Center(RouteFrom).y));   // streets run square: along, then across
                p.strokeColor = new Color32(58, 58, 58, 190); p.lineWidth = 2.4f; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
                p.BeginPath(); p.MoveTo(a); p.LineTo(mid); p.LineTo(b); p.Stroke();
                p.strokeColor = new Color32(58, 58, 58, 110); p.lineWidth = 1.2f;
                p.BeginPath(); p.MoveTo(a + new Vector2(2, 2)); p.LineTo(mid + new Vector2(2, 2)); p.LineTo(b + new Vector2(2, 2)); p.Stroke();
                p.fillColor = Color.white; p.BeginPath(); p.Arc(b, 8f, 0f, 360f); p.Fill();
                p.strokeColor = new Color32(179, 38, 30, 255); p.lineWidth = 3f; p.BeginPath(); p.Arc(b, 8f, 0f, 360f); p.Stroke();
            }
            if (Predict >= 0)
            {
                var film = new Color32(44, 138, 149, 255);
                var b = Map(Center(Predict));
                if (RouteTo >= 0 && RouteTo != Predict)
                {
                    var a = Map(Center(RouteTo));
                    var mid = Map(new Vector2(Center(RouteTo).x, Center(Predict).y));
                    DashTo(p, a, mid, film); DashTo(p, mid, b, film);
                }
                float k = time * 0.6f % 1f;
                p.fillColor = new Color(film.r / 255f, film.g / 255f, film.b / 255f, 0.12f);
                Ellipse(p, b, new Vector2(64f, 34f)); p.Fill();
                p.strokeColor = film; p.lineWidth = 2f;
                Ellipse(p, b, new Vector2(64f, 34f)); p.Stroke();
                p.strokeColor = new Color(film.r / 255f, film.g / 255f, film.b / 255f, 1f - k); p.lineWidth = 1.5f;
                Ellipse(p, b, new Vector2(30f + 34f * k, 16f + 18f * k)); p.Stroke();
            }
        }

        // buildings: (corner in grid units, footprint, height in px), built once per size, back to front
        struct Box { public Vector2 At; public float W, D, H; public int Zone; }
        List<Box> boxes;

        void BuildBoxes()
        {
            boxes = new List<Box>();
            var state = Random.state;
            for (int z = 0; z < shapes.Length; z++)
            {
                Random.InitState(101 + z * 17);
                var s = shapes[z];
                float x0 = s.Min(v => v.x), x1 = s.Max(v => v.x), y0 = s.Min(v => v.y), y1 = s.Max(v => v.y);
                const float step = 5.6f, size = 2.7f;
                for (float x = x0 + 1f; x < x1 - size; x += step)
                    for (float y = y0 + 1f; y < y1 - size; y += step)
                    {
                        var c = new Vector2(x, y);
                        float h = (0.018f + Random.value * (z == 2 ? 0.11f : 0.05f)) * ax;
                        if (!Inside(s, c) || !Inside(s, c + new Vector2(size, 0)) || !Inside(s, c + new Vector2(0, size)) || !Inside(s, c + new Vector2(size, size)))
                            continue;
                        if (Random.value < 0.3f) continue;   // a yard or a square here and there
                        boxes.Add(new Box { At = c, W = size, D = size, H = h, Zone = z });
                    }
            }
            Random.state = state;
            boxes.Sort((a, b) => (a.At.x + a.At.y).CompareTo(b.At.x + b.At.y));
        }

        static readonly Color32 Front = new Color32(212, 203, 178, 255), Side = new Color32(191, 181, 153, 255), Roof = new Color32(243, 237, 223, 255);

        void Quad(Painter2D p, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color fill, Color line, float width)
        {
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.LineTo(c); p.LineTo(d); p.ClosePath();
            p.fillColor = fill; p.Fill();
            p.strokeColor = line; p.lineWidth = width; p.Stroke();
        }

        void DrawIsoGround(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 0f || !iso) return;
            Frame();
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;
            // the plan's grid: lines along both ground axes
            p.strokeColor = pal.Grid; p.lineWidth = 1f;
            for (int i = -4; i <= 24; i++)
            {
                float k = i * 5f;
                p.BeginPath(); p.MoveTo(IsoAt(new Vector2(k, -20f))); p.LineTo(IsoAt(new Vector2(k, 120f))); p.Stroke();
                p.BeginPath(); p.MoveTo(IsoAt(new Vector2(-20f, k))); p.LineTo(IsoAt(new Vector2(120f, k))); p.Stroke();
            }
            for (int z = 0; z < shapes.Length; z++)
            {
                bool open = openOf(z);
                int stage = open ? stageOf(z) : 0;
                var poly = shapes[z].Select(v => IsoAt(v)).ToArray();
                p.BeginPath(); p.MoveTo(poly[0]);
                for (int i = 1; i < poly.Length; i++) p.LineTo(poly[i]);
                p.ClosePath();
                bool hov = open && z == hoverZone;
                p.fillColor = hov ? new Color(pal.Hover.r, pal.Hover.g, pal.Hover.b, 0.18f) : new Color(1f, 1f, 1f, open ? 0.25f : 0.08f);
                p.Fill();
                if (stage >= 3) Hatch(p, poly, 35f, 7f, new Color32(192, 57, 43, 128), 1.6f);
                else if (stage == 2) Hatch(p, poly, -35f, 9f, new Color32(185, 119, 26, 102), 1.4f);
                p.BeginPath(); p.MoveTo(poly[0]);
                for (int i = 1; i < poly.Length; i++) p.LineTo(poly[i]);
                p.ClosePath();
                p.strokeColor = !open ? pal.Closed : hov ? pal.Hover : pal.Line;
                p.lineWidth = hov ? 2.6f : 1.6f;
                p.Stroke();
            }
            if (boxes == null) BuildBoxes();
            var ink = new Color32(28, 31, 36, 255);
            foreach (var b in boxes)
            {
                bool open = openOf(b.Zone);
                float a = open ? 1f : 0.35f;
                Color line = new Color(ink.r / 255f, ink.g / 255f, ink.b / 255f, a);
                Color F(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, a);
                Vector2 x0 = b.At, xw = b.At + new Vector2(b.W, 0), xd = b.At + new Vector2(0, b.D), xwd = b.At + new Vector2(b.W, b.D);
                float h = open ? b.H : b.H * 0.4f;
                Quad(p, IsoAt(xd), IsoAt(xwd), IsoAt(xwd, h), IsoAt(xd, h), F(Front), line, 0.8f);
                Quad(p, IsoAt(xw), IsoAt(xwd), IsoAt(xwd, h), IsoAt(xw, h), F(Side), line, 0.8f);
                Quad(p, IsoAt(x0, h), IsoAt(xw, h), IsoAt(xwd, h), IsoAt(xd, h), F(Roof), line, 0.8f);
            }
        }

        void DrawIsoTop(MeshGenerationContext ctx)
        {
            if (!iso || contentRect.width <= 0f) return;
            var p = ctx.painter2D;
            for (int z = 0; z < shapes.Length; z++)
            {
                int n = openOf(z) ? anomaliesOf(z) : 0;
                if (n == 0) continue;
                var c = IsoAt(Center(z));
                float k = (time * 0.8f + z * 0.3f) % 1f;
                var col = stageOf(z) >= 4 ? Bad : Warn;
                p.strokeColor = new Color(col.r, col.g, col.b, 0.9f * (1f - k));
                p.lineWidth = 2f;
                Ellipse(p, c, new Vector2(8f + k * 30f, 4f + k * 15f)); p.Stroke();
            }
            DrawRoute(p);
        }

        // diagonal ink lines clipped to a polygon (USS and Painter2D have no pattern fill)
        static void Hatch(Painter2D p, Vector2[] poly, float angle, float gap, Color color, float width)
        {
            float rad = angle * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            var n = new Vector2(-d.y, d.x);
            float lo = poly.Min(v => Vector2.Dot(v, n)), hi = poly.Max(v => Vector2.Dot(v, n));
            p.strokeColor = color; p.lineWidth = width; p.lineCap = LineCap.Butt;
            var hits = new List<float>();
            for (float k = Mathf.Ceil(lo / gap) * gap; k < hi; k += gap)
            {
                hits.Clear();
                for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                {
                    float da = Vector2.Dot(poly[j], n) - k, db = Vector2.Dot(poly[i], n) - k;
                    if ((da > 0f) == (db > 0f)) continue;
                    var q = Vector2.Lerp(poly[j], poly[i], da / (da - db));
                    hits.Add(Vector2.Dot(q, d));
                }
                hits.Sort();
                for (int i = 0; i + 1 < hits.Count; i += 2)
                {
                    p.BeginPath(); p.MoveTo(n * k + d * hits[i]); p.LineTo(n * k + d * hits[i + 1]); p.Stroke();
                }
            }
        }

        static void Ellipse(Painter2D p, Vector2 c, Vector2 r)
        {
            p.BeginPath();
            for (int i = 0; i <= 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2f;
                var v = c + new Vector2(Mathf.Cos(a) * r.x, Mathf.Sin(a) * r.y);
                if (i == 0) p.MoveTo(v); else p.LineTo(v);
            }
            p.ClosePath();
        }

        static void DashTo(Painter2D p, Vector2 a, Vector2 b, Color color)
        {
            p.strokeColor = color; p.lineWidth = 3f; p.lineCap = LineCap.Butt;
            float len = (b - a).magnitude;
            if (len < 1f) return;
            var dir = (b - a) / len;
            for (float s = 0; s < len; s += 15f)
            {
                p.BeginPath(); p.MoveTo(a + dir * s); p.LineTo(a + dir * Mathf.Min(len, s + 8f)); p.Stroke();
            }
        }
    }
}

// Trial (2026-11-27): the main screen's 3D city model, ported from Tools/Art/proto/city.html (same plan and the same
// random sequence, so the layout matches the browser model and the look target Tools/Art/painted/model/model_target.png).
// Builds the city at start (combined meshes per material), then runs the camera (grab-drag pan, right-drag turn,
// wheel zoom that tilts to look down), time of day (sun, sky, fog, window lights) and the moving things (pods,
// maglev trains, drones, cranes, the AI centre's ring). Scene: Assets/Scenes/ModelCity.unity (LEVIATHAN/ModelCity/Build Scene).
// JS units are 0.1 m; JS (x, y, z-up) maps to Unity (x, z, y).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Sector.ModelCity
{
    public class ModelCity : MonoBehaviour
    {
        public Light sun;
        public Camera cam;
        [Range(0, 24)] public float hour = 16;
        public float speed = 0;   // game hours per real second / 20 (1 = one hour in 20 s)
        // The unfinished city (trial, 2026-12-07, GDD '미완성 도시'): how much of the city stands. Changing it in play mode
        // (the inspector slider) rebuilds the city once the value has rested for a moment (Rebuild).
        // Lots fill outward from the AI centre: built, then under construction (a concrete frame rising inside its
        // hologram, a crane), then opened but empty (the AI's plan as a cyan hologram), then not yet opened (a dormant deck panel).
        [Range(0, 1)] public float growth = 1f;

        const float S = 0.1f;
        static readonly string[] Base = { "HHHMMHHHS", "HHCCMHHRR", "EECAACCRR", "ELCAACUUH", "LLKUUDDHH", "LKKUUDDHH" };
        const int Cell = 170, St = 26, Av = 60;
        public static readonly string[] Keys = { "H", "M", "S", "C", "R", "E", "A", "L", "U", "K", "Dd" };
        static readonly Dictionary<string, Color32> Tint = new Dictionary<string, Color32>
        {
            ["H"] = new Color32(236, 238, 244, 255), ["M"] = new Color32(246, 230, 230, 255), ["S"] = new Color32(226, 212, 186, 255),
            ["C"] = new Color32(214, 232, 252, 255), ["R"] = new Color32(222, 244, 234, 255), ["E"] = new Color32(214, 226, 244, 255),
            ["A"] = new Color32(232, 250, 255, 255), ["L"] = new Color32(224, 224, 232, 255), ["U"] = new Color32(232, 244, 240, 255),
            ["K"] = new Color32(226, 228, 244, 255), ["Dd"] = new Color32(246, 240, 228, 255),
        };

        string[] plan; int rows, cols; int[] xs, ys; float cw, ch;
        readonly Dictionary<string, (float tension, float pop, float lit)> state = new Dictionary<string, (float, float, float)>();
        public static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["H"] = "주거", ["M"] = "의료·생명", ["S"] = "공사 부지", ["C"] = "상업", ["R"] = "연구·개발", ["E"] = "에너지·발전",
            ["A"] = "관리 (AI 센터)", ["L"] = "물류·산업", ["U"] = "문화·여가", ["K"] = "치안·보안", ["Dd"] = "교육",
        };
        // made-up district numbers for the trial (the game will feed the real ones)
        public IReadOnlyDictionary<string, (float tension, float pop, float lit)> State => state;
        public ModelHud hud;
        public string layer = "none";   // none | tension | pop
        // the game (2026-11-30): the district under the pointer and the one whose card is open light up; a map layer
        // may tint the ground (colour, strength); without one, districts burn with their tension (번지는 불)
        [System.NonSerialized] public string hovered, selected;
        public System.Func<string, Color?> groundTint;
        public System.Func<string, bool> lost;
        public float Dist => dist;
        // 입주 첫해 (trial, 2026-12-16, OpsSettle.cs): the trial decides every lot's state (0 built, 1 planned,
        // 2 rising, 3 closed; -1 = by growth) and how far a rising one stands (0..1); the corner lots of no district
        // stay closed while it does. RebuildNow redraws after a change. A click on the ground goes to onLotClick
        // instead of the HUD, hoveredLot follows the pointer, lotMark lights a lot's edge, pointerBlocked keeps
        // clicks on the game's panels away from the camera.
        public System.Func<int, int> lotOverride;
        public System.Func<int, float> lotRise;
        public System.Action<int> onLotClick;
        public System.Func<int, Color?> lotMark;
        public System.Func<Vector2, bool> pointerBlocked;
        [System.NonSerialized] public int hoveredLot = -1;
        public int LotCount => lots.Count;
        public Vector3 LotCentre(int i) { var l = lots[i]; return P((l.x0 + l.x1) / 2, (l.y0 + l.y1) / 2, 0); }
        public int LotAt(Vector3 g)
        {
            float x = g.x / S, y = g.z / S;
            for (int i = 0; i < lots.Count; i++) { var l = lots[i]; if (x >= l.x0 - St / 2f && x <= l.x1 + St / 2f && y >= l.y0 - St / 2f && y <= l.y1 + St / 2f) return i; }
            return -1;
        }
        public void FlyToLot(int i, float d = 260) { var c = LotCentre(i); goal = new Vector3(c.x, c.z, d); }
        public void RebuildNow() { if (built != null) Rebuild(); }
        (float tension, float pop, float lit) Live(string k) => hud != null ? hud.D(k) : state[k];
        float PopScale { get { float m = 1; foreach (var k in Keys) m = Mathf.Max(m, Live(k).pop); return m; } }
        public Camera Cam => cam;
        public static Color TensionColor(float t) => t >= 75 ? new Color32(238, 90, 90, 255) : t >= 50 ? new Color32(245, 160, 70, 255) : t >= 30 ? new Color32(230, 210, 90, 255) : new Color32(53, 201, 232, 255);
        readonly Dictionary<string, Vector3> centres = new Dictionary<string, Vector3>();
        public Vector3 CentreOf(string k) => centres[k];
        public string DistrictAt(Vector3 g)
        {
            float x = g.x / S, y = g.z / S;
            foreach (var l in lots) if (x >= l.x0 - St / 2f && x <= l.x1 + St / 2f && y >= l.y0 - St / 2f && y <= l.y1 + St / 2f) return l.k;
            return null;
        }
        public void FlyTo(string k, float d = 300) { var c = centres[k]; goal = new Vector3(c.x, c.z, d); }
        // The title screen and the intro (OpsIntro.cs) drive the camera: locked ignores the player's input, spin turns
        // the city slowly (radians per second), Dive starts far out and eases slowly back home.
        [System.NonSerialized] public bool locked; [System.NonSerialized] public float spin;
        public void Dive(float from = DMax) { dist = from; tilt = 0; GoHome(); }
        public void GoHome() { goal = new Vector3(cw * S / 2, ch * S * 0.42f, Home); tiltGoal = 0; }
        public Rect PlanRect => new Rect(0, 0, cw * S, ch * S);
        public Vector2 Target => target;
        public IEnumerable<(Rect r, string k)> LotRects() { foreach (var l in lots) yield return (new Rect(l.x0 * S, l.y0 * S, (l.x1 - l.x0) * S, (l.y1 - l.y0) * S), l.k); }
        int seed = 7;
        float Rand() { seed = (int)((seed * 16807L) % 2147483647L); return seed / 2147483647f; }
        int Gap(int i) => i % 3 == 0 ? Av : St;

        // ------------------------------------------------------------------ meshes
        class Buf { public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>(); }
        readonly Dictionary<string, Buf> bufs = new Dictionary<string, Buf>();
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        Buf B(string key) { if (!bufs.TryGetValue(key, out var b)) bufs[key] = b = new Buf(); return b; }
        static Vector3 P(float x, float y, float z) => new Vector3(x * S, z * S, y * S);

        static void Quad(Buf b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
        {
            int i = b.v.Count;
            b.v.Add(p0); b.v.Add(p1); b.v.Add(p2); b.v.Add(p3);
            for (int k = 0; k < 4; k++) b.n.Add(normal);
            b.uv.Add(u0); b.uv.Add(u1); b.uv.Add(u2); b.uv.Add(u3);
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) >= 0) { b.t.Add(i); b.t.Add(i + 1); b.t.Add(i + 2); b.t.Add(i); b.t.Add(i + 2); b.t.Add(i + 3); }
            else { b.t.Add(i); b.t.Add(i + 2); b.t.Add(i + 1); b.t.Add(i); b.t.Add(i + 3); b.t.Add(i + 2); }
        }
        // a wall from a to b (JS plan coords) between heights z0..z1; windows tile one per 7 x 5.5 units
        // facade textures: how many plan units one texture spans (bays x bay size); see Tools/Art/model_textures.py
        Vector2 Span(Buf b)
        {
            foreach (var kv in bufs) if (kv.Value == b) { var k = kv.Key; if (k.StartsWith("face_")) return HomeKind(k.Substring(5)) ? homeSpan : glassSpan; if (k == "glass") return glassSpan; break; }
            return new Vector2(7 * 64, 5.5f * 64);
        }
        static bool HomeKind(string k) => k == "H" || k == "Dd" || k == "M";
        Vector2 glassSpan = new Vector2(7 * 64, 5.5f * 64), homeSpan = new Vector2(7 * 64, 5.5f * 64);
        void Wall(Buf b, float ax, float ay, float bx, float by, float z0, float z1, float uOff, Vector3 outward)
        {
            float len = Mathf.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            var sp = Span(b);
            float u0 = uOff, u1 = uOff + len / sp.x, v0 = z0 / sp.y, v1 = z1 / sp.y;
            Quad(b, P(ax, ay, z0), P(bx, by, z0), P(bx, by, z1), P(ax, ay, z1), outward, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
        }
        void Top(Buf b, float x0, float y0, float x1, float y1, float z)
        {
            const float r = 140;   // one roof texture per 90 plan units, mirrored when tiling
            Quad(b, P(x0, y0, z), P(x1, y0, z), P(x1, y1, z), P(x0, y1, z), Vector3.up, new Vector2(x0 / r, y0 / r), new Vector2(x1 / r, y0 / r), new Vector2(x1 / r, y1 / r), new Vector2(x0 / r, y1 / r));
        }
        void Box(string side, string top, float x0, float y0, float x1, float y1, float z0, float h, bool bottom = false)
        {
            var s = B(side); float z1 = z0 + h, uo = Mathf.Floor(Rand2() * 8) / 8f;
            Wall(s, x0, y0, x1, y0, z0, z1, uo, Vector3.back);
            Wall(s, x1, y0, x1, y1, z0, z1, uo + 0.3f, Vector3.right);
            Wall(s, x1, y1, x0, y1, z0, z1, uo + 0.6f, Vector3.forward);
            Wall(s, x0, y1, x0, y0, z0, z1, uo + 0.8f, Vector3.left);
            Top(B(top), x0, y0, x1, y1, z1);
        }
        void Prism(string side, string top, float cx, float cy, float rad, float z0, float h, int sides)
        {
            var s = B(side); float z1 = z0 + h, uo = Mathf.Floor(Rand2() * 64) / 64f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides, am = (a0 + a1) / 2;
                Wall(s, cx + Mathf.Cos(a0) * rad, cy + Mathf.Sin(a0) * rad, cx + Mathf.Cos(a1) * rad, cy + Mathf.Sin(a1) * rad, z0, z1, uo + i * 0.02f, new Vector3(Mathf.Cos(am), 0, Mathf.Sin(am)));
            }
            if (top != null) Disc(top, cx, cy, rad, z1, sides);
        }
        void Disc(string key, float cx, float cy, float rad, float z, int sides, float inner = 0)
        {
            var b = B(key);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 o0 = P(cx + Mathf.Cos(a0) * rad, cy + Mathf.Sin(a0) * rad, z), o1 = P(cx + Mathf.Cos(a1) * rad, cy + Mathf.Sin(a1) * rad, z);
                Vector3 i0 = P(cx + Mathf.Cos(a0) * inner, cy + Mathf.Sin(a0) * inner, z), i1 = P(cx + Mathf.Cos(a1) * inner, cy + Mathf.Sin(a1) * inner, z);
                Quad(b, i0, o0, o1, i1, Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
        }
        // a second, independent random stream for looks only (window offsets), so the layout stream stays the JS one
        int seed2 = 99;
        float Rand2() { seed2 = (int)((seed2 * 48271L) % 2147483647L); return seed2 / 2147483647f; }

        // ------------------------------------------------------------------ the city
        readonly List<(float x0, float y0, float x1, float y1, string k)> lots = new List<(float, float, float, float, string)>();
        readonly List<(float x, float y, float h, float ph, Transform jib, Renderer lamp)> cranes = new List<(float, float, float, float, Transform, Renderer)>();
        readonly List<float> roadsX = new List<float>(), roadsY = new List<float>();
        Vector2[] loop; float loopLen; float ax, ay;
        Transform ringA, ringB;

        string Face(string k) => "face_" + k;
        string Roof(string k) => "roof_" + k;
        void Item() => Rand();   // the JS item() draws one number for its window seed
        void Tower(string k, float x, float y, float w, float l, float h)
        {
            float ph = 10 + Rand() * 8, inset = Mathf.Min(w, l) * 0.18f;
            Box(Face(k), Roof(k), x, y, x + w, y + l, 0, ph);
            Box(Face(k), Roof(k), x + inset, y + inset, x + w - inset, y + l - inset, ph, h - ph);
            if (Rand() < 0.6f) { float i2 = inset * 1.6f; Box(Face(k), Roof(k), x + i2, y + i2, x + w - i2, y + l - i2, h, 6); Box("glow", "glow", x + i2 - 0.3f, y + i2 - 0.3f, x + w - i2 + 0.3f, y + l - i2 + 0.3f, h + 2.5f, 0.8f); }
            Item();
        }
        void Slab(string k, float x, float y, float w, float l, float h) { Rand(); Box(Face(k), Roof(k), x, y, x + w, y + l, 0, h); Item(); }
        void Rect(string mat, float x0, float y0, float x1, float y1, float z = 1.6f, float h = 0.4f) => Box(mat, mat, x0, y0, x1, y1, z, h);
        void Ring(string mat, float cx, float cy, float rad, float z, float width) => Disc(mat, cx, cy, rad + width / 2, z, 32, rad - width / 2);

        // ------------------------------------------------------------------ the building kit (2026-11-30)
        // Buildings come from the Blender kit (Tools/Blender/city_kit.py → Resources/ModelCity/Kit/kit_<name>.fbx, look:
        // Tools/Art/painted/style_board/c2_v4.png and its sheets). Each placement is copied into the combined meshes per
        // material, windows per district (win_home_<k>, win_glass_<k>) so a district's lights and burn stay its own; the
        // window UVs (world units in the kit) are shifted by a random number of cells per building so no two match.
        class Kit
        {
            public Vector3[] v, n; public Vector2[] uv;
            public readonly List<(string mat, int[] tri)> subs = new List<(string, int[])>();
            public readonly List<(string name, Vector3 pos, Mesh mesh, string[] mats)> children = new List<(string, Vector3, Mesh, string[])>();
            public Vector3 centre; public Vector2 size;
        }
        readonly Dictionary<string, Kit> kits = new Dictionary<string, Kit>();
        readonly List<Transform> aiRings = new List<Transform>();
        static string MatName(Material m) => m == null ? "shell" : m.name.Replace(" (Instance)", "");
        Kit LoadKit(string name)
        {
            if (kits.TryGetValue(name, out var kit)) return kit;
            var go = Resources.Load<GameObject>("ModelCity/Kit/kit_" + name);
            if (go == null) { Debug.LogWarning("ModelCity: kit missing " + name); return kits[name] = null; }
            kit = new Kit();
            var mesh = go.GetComponent<MeshFilter>().sharedMesh; var mats = go.GetComponent<MeshRenderer>().sharedMaterials;
            kit.v = mesh.vertices; kit.n = mesh.normals; kit.uv = mesh.uv;
            for (int i = 0; i < mesh.subMeshCount; i++) kit.subs.Add((MatName(i < mats.Length ? mats[i] : null), mesh.GetTriangles(i)));
            var b = mesh.bounds;
            foreach (Transform c in go.transform)
            {
                var cm = c.GetComponent<MeshFilter>()?.sharedMesh; if (cm == null) continue;
                var names = new List<string>(); foreach (var m in c.GetComponent<MeshRenderer>().sharedMaterials) names.Add(MatName(m));
                kit.children.Add((c.name, c.localPosition, cm, names.ToArray()));
                b.Encapsulate(new Bounds(c.localPosition + cm.bounds.center, cm.bounds.size));
            }
            kit.centre = new Vector3(b.center.x, 0, b.center.z); kit.size = new Vector2(b.size.x, b.size.z);
            return kits[name] = kit;
        }
        const float WinHome = 0.62f, WinGlass = 1.0f, Storey = 0.55f;
        string KitKey(string mat, string k) => mat == "home" ? "win_home_" + k : mat == "glass" ? "win_glass_" + k : mat;
        // a kit building centred (by its footprint) on plan point (x, y), turned by rot degrees (0 = its front to the camera)
        // How the next Put draws (the unfinished city): built, the plan as a hologram, a frame rising to putRise of the
        // building's height inside its hologram, or nothing (the random draws still happen, so every lot keeps its plan).
        const int Built = 0, Planned = 1, Rising = 2, Closed = 3;
        int putMode = Built; float putRise = 1f;
        void Put(string name, string k, float x, float y, float rot)
        {
            var kit = LoadKit(name); if (kit == null) return;
            if (putMode == Closed) { Rand2(); Rand2(); foreach (var ch in kit.children) if (ch.name == "crane_jib") Rand2(); return; }
            var q = Quaternion.Euler(0, rot + 180, 0);   // the FBX arrives turned half round (Blender -y front → Unity +z)
            float lim = (Cell - 12) * S, sz = Mathf.Max(kit.size.x, kit.size.y), sc = k == "A" || sz <= lim ? 1 : lim / sz;
            var pos = P(x, y, 1.5f) - q * (kit.centre * sc);
            var remap = new int[kit.v.Length];
            float du = Mathf.Floor(Rand2() * 64), dv = Mathf.Floor(Rand2() * 64);
            if (putMode != Built)
            {
                PutAs(kit, "holo", pos, q, sc, 1f);
                if (putMode == Rising) PutAs(kit, "frame", pos, q, sc, putRise);
                foreach (var (cname, cpos, cmesh, cmats) in kit.children)
                {
                    var go = new GameObject(name + "_" + cname + "_plan"); go.transform.SetParent(built, false);
                    go.transform.SetPositionAndRotation(pos + q * (cpos * sc), q); go.transform.localScale = Vector3.one * sc;
                    go.AddComponent<MeshFilter>().sharedMesh = cmesh;
                    var mr = go.AddComponent<MeshRenderer>(); mr.shadowCastingMode = ShadowCastingMode.Off;
                    var ms = new Material[cmats.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = Material("holo");
                    mr.sharedMaterials = ms;
                    if (cname == "crane_jib") Rand2();   // as the built one does
                }
                return;
            }
            foreach (var (mat, tri) in kit.subs)
            {
                var b = B(KitKey(mat, k));
                bool win = mat == "home" || mat == "glass";
                var shift = win ? new Vector2(du * (mat == "home" ? WinHome : WinGlass), dv * Storey) : Vector2.zero;
                for (int i = 0; i < remap.Length; i++) remap[i] = -1;
                foreach (int vi in tri)
                {
                    if (remap[vi] < 0)
                    {
                        remap[vi] = b.v.Count;
                        b.v.Add(pos + q * (kit.v[vi] * sc)); b.n.Add(q * kit.n[vi]); b.uv.Add(kit.uv[vi] + shift);
                    }
                    b.t.Add(remap[vi]);
                }
            }
            foreach (var (cname, cpos, cmesh, cmats) in kit.children)
            {
                var go = new GameObject(name + "_" + cname); go.transform.SetParent(built, false);
                go.transform.SetPositionAndRotation(pos + q * (cpos * sc), q); go.transform.localScale = Vector3.one * sc;
                go.AddComponent<MeshFilter>().sharedMesh = cmesh;
                var mr = go.AddComponent<MeshRenderer>(); var ms = new Material[cmats.Length];
                for (int i = 0; i < ms.Length; i++) ms[i] = Material(KitKey(cmats[i], k));
                mr.sharedMaterials = ms;
                if (cname.StartsWith("ring")) aiRings.Add(go.transform);
                if (cname == "crane_jib") cranes.Add((x, y, 0, Rand2() * 6, go.transform, null));
            }
        }

        // a kit in one material; rise < 1 flattens everything above that share of its height (a frame still going up)
        void PutAs(Kit kit, string mat, Vector3 pos, Quaternion q, float sc, float rise)
        {
            var b = B(mat);
            float top = 0; foreach (var v in kit.v) top = Mathf.Max(top, v.y);
            float cap = top * rise;
            var remap = new int[kit.v.Length];
            foreach (var (_, tri) in kit.subs)
            {
                for (int i = 0; i < remap.Length; i++) remap[i] = -1;
                foreach (int vi in tri)
                {
                    if (remap[vi] < 0)
                    {
                        var v = kit.v[vi]; v.y = Mathf.Min(v.y, cap);
                        remap[vi] = b.v.Count;
                        b.v.Add(pos + q * (v * sc)); b.n.Add(q * kit.n[vi]); b.uv.Add(Vector2.zero);
                    }
                    b.t.Add(remap[vi]);
                }
            }
        }

        // which state a lot is in for the unfinished city: by distance from the AI centre, roughened per lot
        float farR = 1;
        readonly List<int> lotStates = new List<int>();   // per lot (same order as lots)
        int LotState(float cx, float cy, out float rise)
        {
            float h = Mathf.Repeat(Mathf.Sin(cx * 12.9898f + cy * 78.233f) * 43758.5453f, 1f);
            rise = 0.2f + 0.6f * Mathf.Repeat(h * 7.31f, 1f);
            if (growth >= 0.999f) return Built;
            float d = Vector2.Distance(new Vector2(cx, cy), new Vector2(ax, ay)) / farR + (h - 0.5f) * 0.16f;
            return d < growth ? Built : d < growth + 0.07f ? Rising : d < growth + 0.3f ? Planned : Closed;
        }
        // a lot's edge as four thin strips (draws no random numbers, so lots keep the same plan in every state)
        void Outline(string mat, float x0, float y0, float x1, float y1, float z, float w)
        {
            int s = seed2;
            Box(mat, mat, x0, y0, x1, y0 + w, z, 0.3f); Box(mat, mat, x0, y1 - w, x1, y1, z, 0.3f);
            Box(mat, mat, x0, y0, x0 + w, y1, z, 0.3f); Box(mat, mat, x1 - w, y0, x1, y1, z, 0.3f);
            seed2 = s;
        }
        // land not opened yet: a dormant deck panel of the World Union's ground, the lot's own shape but lower and
        // darker, cut into four by faint cyan seams with small marks at its corners (lit up when the land opens);
        // draws one random number like the lot box it stands in for
        void Wild(float x0, float y0, float x1, float y1)
        {
            Box("deck", "deck", x0, y0, x1, y1, 0, 0.7f);
            int s = seed2;
            float mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
            Outline("gridline", x0 + 3, y0 + 3, x1 - 3, y1 - 3, 0.7f, 0.8f);
            Box("gridline", "gridline", mx - 0.4f, y0 + 3, mx + 0.4f, y1 - 3, 0.7f, 0.2f);
            Box("gridline", "gridline", x0 + 3, my - 0.4f, x1 - 3, my + 0.4f, 0.7f, 0.2f);
            foreach (var (cx, cy) in new[] { (x0 + 9, y0 + 9), (x1 - 9, y0 + 9), (x0 + 9, y1 - 9), (x1 - 9, y1 - 9) })
                Box("deckmark", "deckmark", cx - 2.5f, cy - 2.5f, cx + 2.5f, cy + 2.5f, 0.7f, 0.3f);
            seed2 = s;
        }
        // a lot being built: a slab, and a tower crane over the frame
        void Works(float x0, float y0, float x1, float y1, float rise)
        {
            int s = seed2; WorksDraw(x0, y0, x1, y1, rise); seed2 = s;
        }
        void WorksDraw(float x0, float y0, float x1, float y1, float rise)
        {
            Rect("concrete", x0 + 8, y0 + 8, x1 - 8, y1 - 8, 1.6f, 0.6f);
            float cx = x0 + 22, cy = y0 + 22, h = 120 + rise * 220;
            Box("crane", "crane", cx - 2, cy - 2, cx + 2, cy + 2, 1.5f, h);
            Box("crane", "crane", cx - 25, cy - 1.5f, cx + 110, cy + 1.5f, h, 3);
            Box("concrete", "concrete", cx - 25, cy - 4, cx - 12, cy + 4, h - 6, 6);
            Box("red", "red", cx + 108, cy - 1, cx + 110, cy + 1, h + 3, 1.5f);
        }

        // what stands on a lot: t is how central it is (1 at the AI centre, 0 at the edge); half the lots hold the
        // district's landmark, the rest its fillers
        void Fill(string k, float cx, float cy, float t, int r, int c)
        {
            float R90() => Mathf.Floor(Rand2() * 4) * 90;
            bool alt = (r + c) % 2 == 0;
            float u = Cell / 220f;
            void At(string n, float dx, float dy, float rot) => Put(n, k, cx + dx * u, cy + dy * u, rot);
            string Tower() { float v = Rand2() * 0.6f + t * 0.7f; return v > 1.0f ? "res_a50" : v > 0.8f ? "res_b40" : v > 0.6f ? "res_a" : v > 0.4f ? "res_b" : v > 0.25f ? "res_a28" : "res_b20"; }
            switch (k)
            {
                case "H":
                {
                    float v = Rand2();
                    if (v < 0.5f) foreach (var (a, b) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) At(Tower(), a * 55, b * 55, R90());
                    else if (v < 0.75f && t > 0.4f) { At("res_c", 0, 40, 0); At("res_low", -55, -60, 0); At("res_low", 55, -60, 0); }
                    else { At(Tower(), -55, 50, R90()); At(Tower(), 55, 50, R90()); At("res_low", -50, -60, 0); At("res_low", 50, -60, 180); }
                    break;
                }
                case "C":
                    At(alt ? "com_crystal" : "com_sign", -40, 40, R90());
                    At(Rand2() < 0.5f ? "off_mid" : "off_low", 50, -50, alt ? 0 : 90);
                    break;
                case "M": if (alt) At("medical", 0, 0, 0); else { At("off_mid", -40, 30, 0); At("res_low", 50, -50, 90); } break;
                case "E": At(alt ? "energy" : "solar_field", 0, 0, alt ? 0 : R90()); break;
                case "R": if (alt) At("sci_lab", 0, 0, 0); else { At("off_mid", -45, 35, 90); At("off_low", 45, -50, 0); } break;
                case "L": At("logistics", 0, 0, alt ? 0 : 180); break;
                case "K": if (alt) At("security", 0, 0, 0); else { At("off_mid", 0, 30, 0); At("off_low", 0, -60, 0); } break;
                case "U": if (alt) At("culture", 0, 0, 0); else { if (putMode == Built) Disc("plaza", cx - 30 * u, cy + 20 * u, 70 * u, 1.7f, 32); At("off_low", 40, -50, 0); } break;
                case "Dd": At("edu_school", 0, (alt ? 20 : -20), alt ? 0 : 180); if (!alt) At("off_low", 0, 60, 0); break;
                case "S": if (alt) At("site", 0, 0, R90()); else if (putMode == Built) Rect("dirt", cx - 90 * u, cy - 90 * u, cx + 90 * u, cy + 90 * u); else Rand2(); break;
            }
        }

        void Build()
        {
            built = new GameObject("city").transform; built.SetParent(transform, false);
            plan = new string[Base.Length * 2];
            for (int i = 0; i < Base.Length; i++) { var r = ""; foreach (var c in Base[i]) r += c.ToString() + c; plan[i * 2] = plan[i * 2 + 1] = r; }
            rows = plan.Length; cols = plan[0].Length;
            xs = new int[cols]; ys = new int[rows];
            { int x = Av; for (int c = 0; c < cols; c++) { xs[c] = x; x += Cell + Gap(c + 1); } }
            { int y = Av; for (int r = 0; r < rows; r++) { ys[r] = y; y += Cell + Gap(r + 1); } }
            cw = xs[cols - 1] + Cell + Av; ch = ys[rows - 1] + Cell + Av;
            foreach (var k in Keys)
            {
                float t = Mathf.Round(Rand() * 85), pop = k == "H" ? 58000 : Mathf.Round(1500 + Rand() * 9000), lit = 0.4f + Rand() * 0.5f;
                state[k] = (t, pop, lit);
            }
            for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++)
            {
                string k = plan[r][c] == 'D' ? "Dd" : plan[r][c].ToString();
                float x0 = xs[c], y0 = ys[rows - 1 - r], x1 = x0 + Cell, y1 = y0 + Cell;
                lots.Add((x0, y0, x1, y1, k));
            }
            // the AI centre: the middle of its lots, a round plaza, the spire, four halls facing it
            float ax0 = 1e9f, ax1 = -1e9f, ay0 = 1e9f, ay1 = -1e9f;
            foreach (var l in lots) if (l.k == "A") { ax0 = Mathf.Min(ax0, l.x0); ax1 = Mathf.Max(ax1, l.x1); ay0 = Mathf.Min(ay0, l.y0); ay1 = Mathf.Max(ay1, l.y1); }
            ax = (ax0 + ax1) / 2; ay = (ay0 + ay1) / 2;
            float reach = Mathf.Max(ax1 - ax0, ay1 - ay0) / 2;
            Disc("plaza", ax, ay, reach * 0.95f, 1.8f, 64);
            Put("ai_centre", "A", ax, ay, 0);
            Put("gov_hall", "A", ax, ay - reach * 0.62f, 0); Put("gov_hall", "A", ax, ay + reach * 0.62f, 180);
            Put("gov_hall", "A", ax - reach * 0.62f, ay, 90); Put("gov_hall", "A", ax + reach * 0.62f, ay, 270);
            foreach (var (a, b) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) Put("off_mid", "A", ax + a * reach * 0.68f, ay + b * reach * 0.68f, 0);
            float far = Mathf.Sqrt(cw * cw + ch * ch) / 2;
            farR = far;
            for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++)
            {
                var l = lots[r * cols + c];
                float cx = (l.x0 + l.x1) / 2, cy = (l.y0 + l.y1) / 2;
                int idx = r * cols + c, ov = lotOverride != null && l.k != "A" ? lotOverride(idx) : -1;
                int st = l.k == "A" ? Built : ov >= 0 ? ov : LotState(cx, cy, out putRise);
                if (ov == Rising) putRise = Mathf.Clamp(lotRise != null ? lotRise(idx) : 0.3f, 0.05f, 1f);
                lotStates.Add(st);
                if (st == Closed) Wild(l.x0, l.y0, l.x1, l.y1);
                else
                {
                    Box("lotside", "lot_" + l.k, l.x0, l.y0, l.x1, l.y1, 0, 1.5f);
                    if (st == Planned) Outline("holoedge", l.x0 + 4, l.y0 + 4, l.x1 - 4, l.y1 - 4, 1.6f, 1.2f);
                }
                if (l.k == "A") continue;
                putMode = st;
                Fill(l.k, cx, cy, 1 - Mathf.Clamp01(Vector2.Distance(new Vector2(cx, cy), new Vector2(ax, ay)) / far), r, c);
                putMode = Built;
                if (st == Rising) Works(l.x0, l.y0, l.x1, l.y1, putRise);
            }
            // a district's tag and fly-to point: its own block nearest its average (commerce rings the AI centre)
            foreach (var k in Keys)
            {
                if (k == "A") { centres[k] = P(ax, ay, 0); continue; }
                float mx = 0, my = 0; int n = 0;
                foreach (var l in lots) if (l.k == k) { mx += (l.x0 + l.x1) / 2; my += (l.y0 + l.y1) / 2; n++; }
                mx /= n; my /= n; float bd = 1e18f; Vector3 best = default;
                foreach (var l in lots) if (l.k == k) { float cx = (l.x0 + l.x1) / 2, cy = (l.y0 + l.y1) / 2, d = (cx - mx) * (cx - mx) + (cy - my) * (cy - my); if (d < bd) { bd = d; best = P(cx, cy, 0); } }
                centres[k] = best;
            }

            // maglev loop (raised over the podiums) and roads
            loop = new[] { new Vector2(xs[3] - Av / 2f, ys[3] - Av / 2f), new Vector2(xs[15] - Av / 2f, ys[3] - Av / 2f), new Vector2(xs[15] - Av / 2f, ys[9] - Av / 2f), new Vector2(xs[3] - Av / 2f, ys[9] - Av / 2f) };
            loopLen = 2 * ((loop[1].x - loop[0].x) + (loop[2].y - loop[1].y));
            for (int i = 0; i < 4; i++)
            {
                var a = loop[i]; var b = loop[(i + 1) % 4];
                Box("beam", "beam", Mathf.Min(a.x, b.x) - 5, Mathf.Min(a.y, b.y) - 5, Mathf.Max(a.x, b.x) + 5, Mathf.Max(a.y, b.y) + 5, LoopZ - 6, 6);
                Box("glow", "glow", Mathf.Min(a.x, b.x) - 0.6f, Mathf.Min(a.y, b.y) - 0.6f, Mathf.Max(a.x, b.x) + 0.6f, Mathf.Max(a.y, b.y) + 0.6f, LoopZ, 0.8f);
            }
            for (float s = 0; s < loopLen; s += 160) { var p = OnLoop(s); Box("beam", "beam", p.x - 3, p.y - 3, p.x + 3, p.y + 3, 0, LoopZ - 6); }
            roadsX.Add(Av / 2f); roadsY.Add(Av / 2f);
            for (int c = 0; c < cols; c++) roadsX.Add(xs[c] + Cell + Gap(c + 1) / 2f);
            for (int r = 0; r < rows; r++) roadsY.Add(ys[r] + Cell + Gap(r + 1) / 2f);
            for (int i = 0; i < roadsY.Count; i += 3) for (float x = 0; x < cw; x += 90) Box("lamp", "lamp", x - 1, roadsY[i] - 1, x + 1, roadsY[i] + 1, 0, 4);

            Platform();

            foreach (var kv in bufs)
            {
                var b = kv.Value;
                var mesh = new Mesh { name = kv.Key, indexFormat = IndexFormat.UInt32 }; made.Add(mesh);
                mesh.SetVertices(b.v); mesh.SetNormals(b.n); mesh.SetUVs(0, b.uv); mesh.SetTriangles(b.t, 0); mesh.RecalculateBounds();
                var go = new GameObject(kv.Key);
                go.transform.SetParent(built, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Material(kv.Key);
                if (kv.Key == "glow" || kv.Key == "holo" || kv.Key == "holoedge" || kv.Key == "gridline" || kv.Key == "deckmark" || kv.Key == "deck" || kv.Key.StartsWith("outside") || kv.Key == "road" || kv.Key == "sign" || kv.Key == "shop") mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            bufs.Clear();
        }
        const float LoopZ = 70;

        // The city stands on the World Union's built ground (the deck): level with the streets and with no wall around
        // it, so the city can grow outward. Inside the hexagon (hexR) are the city's lots: the district grid and, in
        // the corners beyond it, buildings of no district. Around it a ragged ring of dormant deck panels (land the
        // city may open later) fades into the fog over bare dark ground.
        float hexR; Vector2 hexC;
        public bool OnPlatform(Vector2 planPt) => HexInside(planPt - hexC, hexR);
        static bool HexInside(Vector2 d, float r) => Mathf.Abs(d.y) <= r * 0.866f && Mathf.Abs(d.x) + Mathf.Abs(d.y) * 0.577f <= r;
        static float HexRadius(Vector2 d) => Mathf.Max(Mathf.Abs(d.y) / 0.866f, Mathf.Abs(d.x) + Mathf.Abs(d.y) * 0.577f);
        void Platform()
        {
            hexC = new Vector2(cw / 2, ch / 2);
            hexR = Mathf.Max(cw / 2 + ch / 2 * 0.577f, ch * 0.577f) + 120;
            const int Ring = 4;   // dormant panels reach this many lots past the city's edge
            float step = Cell + St, x0 = hexC.x - hexR - Ring * step, y0 = hexC.y - hexR - Ring * step;
            float x1 = hexC.x + hexR + Ring * step, y1 = hexC.y + hexR + Ring * step;
            for (float x = x0; x < x1; x += step)
                for (float y = y0; y < y1; y += step)
                {
                    var cpt = new Vector2(x + Cell / 2, y + Cell / 2);
                    if (cpt.x > -Cell / 2 && cpt.x < cw + Cell / 2 && cpt.y > -Cell / 2 && cpt.y < ch + Cell / 2) continue;
                    float hr = HexRadius(cpt - hexC);
                    if (hr > hexR - Cell * 0.75f)
                    {
                        // beyond the city: a dormant panel, thinning out towards the ring's ragged edge
                        float h = Mathf.Repeat(Mathf.Sin(cpt.x * 12.9898f + cpt.y * 78.233f) * 43758.5453f, 1f);
                        if (hr < hexR - Cell * 0.75f + Ring * step * (0.55f + 0.45f * h)) { int s = seed2; Wild(x, y, x + Cell, y + Cell); seed2 = s; }
                        continue;
                    }
                    int st = LotState(cpt.x, cpt.y, out putRise);
                    if (lotOverride != null) st = Closed;
                    if (st == Closed) Wild(x, y, x + Cell, y + Cell);
                    else
                    {
                        Box("lotside", "lot", x, y, x + Cell, y + Cell, 0, 1.5f);
                        if (st == Planned) Outline("holoedge", x + 4, y + 4, x + Cell - 4, y + Cell - 4, 1.6f, 1.2f);
                    }
                    putMode = st;
                    float v = Rand2();
                    if (v < 0.3f) Put("off_low", "X", cpt.x, cpt.y, Mathf.Floor(Rand2() * 4) * 90);
                    else if (v < 0.55f) { Put("res_low", "X", cpt.x - 50, cpt.y + 40, 0); Put("res_a28", "X", cpt.x + 50, cpt.y - 40, 0); }
                    else if (v < 0.75f) Put("off_mid", "X", cpt.x, cpt.y, 0);
                    else if (v < 0.88f) Put("solar_field", "X", cpt.x, cpt.y, 0);
                    else if (st == Built) Disc("plaza", cpt.x, cpt.y, 80, 1.7f, 32);
                    putMode = Built;
                    if (st == Rising) Works(x, y, x + Cell, y + Cell, putRise);
                }
            // the deck's streets, level everywhere, and the bare ground past the panels
            { int s = seed2; Rect("road", x0 - step, y0 - step, x1 + step, y1 + step, -0.4f, 0.4f); Rect("outside", -20000, -20000, 20000 + cw, 20000 + ch, -1.2f, 0.4f); seed2 = s; }
        }

        void Dome(float cx, float cy, float rad, float z)
        {
            Prism("dome", null, cx, cy, rad, z, 3, 20);
            const int steps = 5;
            for (int i = 0; i < steps; i++)
            {
                float a0 = i * Mathf.PI / 2 / steps, a1 = (i + 1) * Mathf.PI / 2 / steps;
                float r0 = rad * Mathf.Cos(a0), r1 = rad * Mathf.Cos(a1), z0 = z + 3 + rad * 0.6f * Mathf.Sin(a0), z1 = z + 3 + rad * 0.6f * Mathf.Sin(a1);
                var b = B("dome");
                for (int s = 0; s < 20; s++)
                {
                    float b0 = s * Mathf.PI * 2 / 20, b1 = (s + 1) * Mathf.PI * 2 / 20, bm = (b0 + b1) / 2, am = (a0 + a1) / 2;
                    var nrm = new Vector3(Mathf.Cos(bm) * Mathf.Cos(am), Mathf.Sin(am), Mathf.Sin(bm) * Mathf.Cos(am));
                    Quad(b, P(cx + Mathf.Cos(b0) * r0, cy + Mathf.Sin(b0) * r0, z0), P(cx + Mathf.Cos(b1) * r0, cy + Mathf.Sin(b1) * r0, z0),
                        P(cx + Mathf.Cos(b1) * r1, cy + Mathf.Sin(b1) * r1, z1), P(cx + Mathf.Cos(b0) * r1, cy + Mathf.Sin(b0) * r1, z1), nrm,
                        Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
            }
        }
        void Frame(float x0, float y0, float x1, float y1, float h)
        {
            foreach (var (x, y) in new[] { (x0, y0), (x1, y0), (x0, y1), (x1, y1) }) Box("crane", "crane", x - 1, y - 1, x + 1, y + 1, 0, h);
            for (float z = 8; z <= h; z += 8)
            {
                Box("crane", "crane", x0, y0 - 0.6f, x1, y0 + 0.6f, z, 1); Box("crane", "crane", x0, y1 - 0.6f, x1, y1 + 0.6f, z, 1);
                Box("crane", "crane", x0 - 0.6f, y0, x0 + 0.6f, y1, z, 1); Box("crane", "crane", x1 - 0.6f, y0, x1 + 0.6f, y1, z, 1);
            }
        }
        // the low city outside the sector: plain blocks fading into the haze
        void Outskirts()
        {
            int s3 = 4242; float R() { s3 = (int)((s3 * 48271L) % 2147483647L); return s3 / 2147483647f; }
            for (float x = -2600; x < cw + 2600; x += 70) for (float y = -1200; y < ch + 4200; y += 70)
            {
                if (x > -260 && x < cw + 200 && y > -260 && y < ch + 200) continue;
                if (R() < 0.7f) continue;
                float w = 16 + R() * 30, l = 16 + R() * 30, h = 5 + R() * R() * 30;
                Box("outface", "outroof", x, y, x + w, y + l, 0, h);
            }
        }
        string Mat(float[] col) { var key = $"col_{col[0]}_{col[1]}_{col[2]}"; if (!colours.ContainsKey(key)) colours[key] = new Color(col[0] / 255f, col[1] / 255f, col[2] / 255f); return key; }
        readonly Dictionary<string, Color> colours = new Dictionary<string, Color>();

        Transform RingObject(float rad, float z, float width)
        {
            var b = new Buf(); Disc2(b, ax, ay, rad, z, width);
            var mesh = new Mesh(); made.Add(mesh); mesh.SetVertices(b.v); mesh.SetNormals(b.n); mesh.SetUVs(0, b.uv); mesh.SetTriangles(b.t, 0); mesh.RecalculateBounds();
            var go = new GameObject("ring"); go.transform.SetParent(built, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Material("glow"); mr.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }
        void Disc2(Buf b, float cx, float cy, float rad, float z, float width)
        {
            // a band standing up (a short cylinder wall) so the ring reads from the side as well as above
            for (int i = 0; i < 64; i++)
            {
                float a0 = i * Mathf.PI * 2 / 64, a1 = (i + 1) * Mathf.PI * 2 / 64, am = (a0 + a1) / 2;
                var nrm = new Vector3(Mathf.Cos(am), 0, Mathf.Sin(am));
                var p0 = P(cx + Mathf.Cos(a0) * rad, cy + Mathf.Sin(a0) * rad, z - width / 2); var p1 = P(cx + Mathf.Cos(a1) * rad, cy + Mathf.Sin(a1) * rad, z - width / 2);
                var p2 = P(cx + Mathf.Cos(a1) * rad, cy + Mathf.Sin(a1) * rad, z + width / 2); var p3 = P(cx + Mathf.Cos(a0) * rad, cy + Mathf.Sin(a0) * rad, z + width / 2);
                Quad(b, p0, p1, p2, p3, nrm, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                Quad(b, p0, p3, p2, p1, -nrm, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
        }
        Vector2 OnLoop(float s)
        {
            s = ((s % loopLen) + loopLen) % loopLen;
            for (int i = 0; i < 4; i++) { var a = loop[i]; var b = loop[(i + 1) % 4]; float len = Vector2.Distance(a, b); if (s <= len) return Vector2.Lerp(a, b, s / len); s -= len; }
            return loop[0];
        }

        // ------------------------------------------------------------------ materials
        Shader lit, unlit; Texture2D winTex, winEmit, glassTex, glassLit, homeTex, homeLit, roofTex;
        readonly List<Material> facades = new List<Material>();
        Material Material(string key)
        {
            if (mats.TryGetValue(key, out var m)) return m;
            if (key.StartsWith("win_"))
            {
                bool home = key.StartsWith("win_home_");
                m = new Material(lit) { name = key };
                m.SetTexture("_BaseMap", home ? winHome : winGlass); m.SetColor("_BaseColor", Color.white);
                float cw0 = home ? WinHome : WinGlass;
                m.SetTextureScale("_BaseMap", new Vector2(1 / (64 * cw0), 1 / (64 * Storey)));
                m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 1); m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                m.SetFloat("_Metallic", 0.25f);
                m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", home ? winHomeLit : winGlassLit); m.SetColor("_EmissionColor", Color.black);
                m.enableInstancing = true; facades.Add(m);
                return mats[key] = m;
            }
            if (key == "sign" || key == "shop")
            {
                m = new Material(lit) { name = key };
                m.SetColor("_BaseColor", key == "sign" ? new Color(0.7f, 0.85f, 0.95f) : new Color(0.45f, 0.5f, 0.58f)); m.SetFloat("_Smoothness", 0.7f);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", key == "sign" ? new Color(1.1f, 1.6f, 2.0f) : new Color(1.6f, 1.25f, 0.85f));
                return mats[key] = m;
            }
            if (key.StartsWith("face_") || key == "outface" || key == "glass")
            {
                string k = key.StartsWith("face_") ? key.Substring(5) : key == "glass" ? "A" : null;
                Color tint = k != null ? (Color)Tint[k] : new Color(0.62f, 0.66f, 0.72f);
                bool painted = k != null && glassTex != null, home = k != null && HomeKind(k) && key != "glass";
                m = new Material(lit);
                m.SetTexture("_BaseMap", painted ? (home ? homeTex : glassTex) : winTex);
                m.SetColor("_BaseColor", painted ? Color.Lerp(Color.white, tint, 0.45f) : tint); m.SetFloat("_Smoothness", key == "glass" || (painted && !home) ? 0.6f : 0.3f);
                m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", painted ? (home ? homeLit : glassLit) : winEmit); m.SetColor("_EmissionColor", Color.black);
                m.name = key; facades.Add(m);
            }
            else if (key == "holo")
            {
                // the AI's plan for a lot: faint additive cyan, both sides, no depth write (overlaps brighten the edges)
                m = new Material(unlit) { name = key };
                m.SetColor("_BaseColor", new Color(0.025f, 0.11f, 0.15f, 1f));
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_Cull", 0); m.SetFloat("_ZWrite", 0);
                m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.One);
                m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                return mats[key] = m;
            }
            else if (key == "holoedge" || key == "gridline" || key == "deckmark")
            {
                m = new Material(unlit) { name = key };
                m.SetColor("_BaseColor", key == "holoedge" ? new Color(0.4f, 1.5f, 1.9f) : key == "deckmark" ? new Color(0.2f, 0.7f, 0.85f) : new Color(0.09f, 0.26f, 0.33f));
            }
            else if (key == "glow" || key == "glowsoft" || key == "red" || key == "lamp")
            {
                m = new Material(unlit);
                m.SetColor("_BaseColor", key == "red" ? new Color(4f, 0.4f, 0.4f) : key == "lamp" ? new Color(1.6f, 2.6f, 3f) : key == "glowsoft" ? new Color(0.25f, 0.9f, 1.1f) : new Color(0.5f, 1.9f, 2.4f));
                if (key == "glowsoft") { m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
                    m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.One); m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); }
            }
            else
            {
                Color c; float sm = 0.15f;
                if (key.StartsWith("lot_")) c = new Color32(92, 100, 112, 255);
                else if (key.StartsWith("roof_")) { var t = (Color)Tint[key.Substring(5)]; c = roofTex != null ? Color.Lerp(Color.white, t, 0.4f) : t * 1.02f; }
                else if (key.StartsWith("col_")) c = colours[key];
                else switch (key)
                {
                    case "lot": c = new Color32(92, 100, 112, 255); break;
                    case "lotside": c = new Color32(150, 156, 166, 255); break;
                    case "road": c = new Color32(48, 55, 68, 255); sm = 0.35f; break;
                    case "outside": c = new Color32(30, 35, 46, 255); break;
                    case "outroof": c = new Color32(150, 156, 164, 255); break;
                    case "court": c = new Color32(200, 214, 206, 255); break;
                    case "plaza": c = new Color32(150, 156, 166, 255); break;
                    case "pool": c = new Color32(140, 196, 226, 255); sm = 0.9f; break;
                    case "water": c = new Color32(90, 170, 220, 255); sm = 0.95f; break;
                    case "solar": c = new Color32(40, 66, 130, 255); sm = 0.85f; break;
                    case "tank": c = new Color32(226, 232, 240, 255); sm = 0.5f; break;
                    case "tanktop": c = new Color32(240, 244, 248, 255); break;
                    case "dome": c = new Color32(246, 248, 250, 255); sm = 0.6f; break;
                    case "panel": c = new Color32(240, 240, 236, 255); break;
                    case "grass": c = new Color32(100, 160, 100, 255); break;
                    case "track": c = new Color32(190, 92, 78, 255); break;
                    case "dirt": c = new Color32(190, 168, 130, 255); break;
                    case "deck": c = new Color32(66, 74, 90, 255); sm = 0.25f; break;
                    case "beam": c = new Color32(232, 236, 240, 255); sm = 0.4f; break;
                    case "crane": c = new Color32(242, 168, 40, 255); break;
                    case "shell": c = new Color32(204, 204, 214, 255); sm = 0.35f; break;
                    case "edge": c = new Color32(196, 198, 208, 255); sm = 0.3f; break;
                    case "ramp": c = new Color32(64, 72, 86, 255); sm = 0.3f; break;
                    case "dark": c = new Color32(82, 90, 102, 255); sm = 0.3f; break;
                    case "rail": c = new Color32(26, 36, 52, 255); sm = 0.9f; break;
                    case "cont": c = new Color32(184, 84, 40, 255); sm = 0.3f; break;
                    case "concrete": c = new Color32(132, 135, 140, 255); sm = 0.1f; break;
                    case "frame": c = new Color32(168, 172, 178, 255); sm = 0.1f; break;
                    case "pod": c = new Color32(250, 252, 255, 255); break;
                    default: c = Color.magenta; break;
                }
                m = new Material(lit); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", sm);
                if (key.StartsWith("roof_") && roofTex != null) m.SetTexture("_BaseMap", roofTex);
            }
            m.enableInstancing = true;
            return mats[key] = m;
        }
        // the GPT textures (Tools/Art/model_look.py, model_textures.py); without them the procedural windows stay
        void LoadPainted()
        {
            glassTex = Resources.Load<Texture2D>("ModelCity/facade_glass"); glassLit = Resources.Load<Texture2D>("ModelCity/facade_glass_lit");
            homeTex = Resources.Load<Texture2D>("ModelCity/facade_home"); homeLit = Resources.Load<Texture2D>("ModelCity/facade_home_lit");
            roofTex = Resources.Load<Texture2D>("ModelCity/roof");
            if (roofTex != null) roofTex.wrapMode = TextureWrapMode.Mirror;
            var bays = Resources.Load<TextAsset>("ModelCity/bays");
            if (bays == null) return;
            foreach (var line in bays.text.Split('\n'))
            {
                var f = line.Trim().Split(' '); if (f.Length < 3) continue;
                // a bay is one storey (5.5 plan units) tall; its width follows the picture's bay shape (texture is square)
                int nx = int.Parse(f[1]), ny = int.Parse(f[2]); float bayH = 5.5f, span = bayH * ny;
                var v = new Vector2(span, span);   // square texture: the same span both ways keeps the bays' shape
                if (f[0] == "facade_glass") glassSpan = v; else if (f[0] == "facade_home") homeSpan = v;
            }
        }
        void MakeWindowTextures()
        {
            // 64 x 64 windows of 8 x 8 pixels: a pale frame, blue-grey glass; the emission map lights about half of them
            const int n = 64, px = 8;
            winTex = new Texture2D(n * px, n * px, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "windows" };
            winEmit = new Texture2D(n * px, n * px, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "windows_lit" };
            var a = new Color32[n * px * n * px]; var e = new Color32[a.Length];
            int s4 = 1234; float R() { s4 = (int)((s4 * 48271L) % 2147483647L); return s4 / 2147483647f; }
            for (int cy = 0; cy < n; cy++) for (int cx = 0; cx < n; cx++)
            {
                float g = 0.96f + R() * 0.08f; bool on = R() < 0.55f; float warm = R();
                var glass = new Color(0.52f * g, 0.67f * g, 0.82f * g);
                var light = Color.Lerp(new Color(1f, 0.78f, 0.45f), new Color(0.85f, 0.92f, 1f), warm < 0.8f ? 0 : 1) * (0.6f + R() * 0.4f);
                for (int y = 0; y < px; y++) for (int x = 0; x < px; x++)
                {
                    bool frame = y < 2 || x < 1;
                    int i = (cy * px + y) * n * px + cx * px + x;
                    a[i] = frame ? new Color(0.97f, 0.97f, 0.98f) : Color.Lerp(glass, Color.white, y / (float)px * 0.25f);
                    e[i] = !frame && on ? light : Color.black;
                }
            }
            winTex.SetPixels32(a); winTex.Apply(true); winEmit.SetPixels32(e); winEmit.Apply(true);
        }

        // the kit's windows (2026-11-30): 64 x 64 cells of 16 px, white frame on the left and bottom, blue glass (glossy,
        // smoothness in alpha); the emission map lights a share of the cells, mostly warm, some cool, each its own brightness
        Texture2D winHome, winHomeLit, winGlass, winGlassLit;
        void MakeKitWindows()
        {
            (winHome, winHomeLit) = Windows(2, 3, 0.26f, new Color(0.16f, 0.24f, 0.36f), new Color(0.82f, 0.85f, 0.88f), 4321);
            (winGlass, winGlassLit) = Windows(1, 1, 0.2f, new Color(0.14f, 0.24f, 0.38f), new Color(0.7f, 0.76f, 0.82f), 8765);
        }
        static (Texture2D, Texture2D) Windows(int frameX, int frameY, float lit, Color glass, Color frame, int seed)
        {
            const int n = 64, px = 16;
            var a = new Color32[n * px * n * px]; var e = new Color32[a.Length];
            int s4 = seed; float R() { s4 = (int)((s4 * 48271L) % 2147483647L); return s4 / 2147483647f; }
            for (int cy = 0; cy < n; cy++) for (int cx = 0; cx < n; cx++)
            {
                float g = 0.92f + R() * 0.16f; bool on = R() < lit; float r2 = R();
                var light = (R() < 0.75f ? new Color(1f, 0.78f, 0.5f) : new Color(0.75f, 0.88f, 1f)) * (0.3f + 0.7f * r2);
                for (int y = 0; y < px; y++) for (int x = 0; x < px; x++)
                {
                    bool fr = x < frameX || y < frameY;
                    int i = (cy * px + y) * n * px + cx * px + x;
                    var gc = Color.Lerp(glass * g, glass * 1.5f, y / (float)px * 0.35f);
                    a[i] = fr ? new Color(frame.r, frame.g, frame.b, 0.3f) : new Color(gc.r, gc.g, gc.b, 0.88f);
                    e[i] = !fr && on ? light : Color.black;
                }
            }
            var t = new Texture2D(n * px, n * px, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = "kit_windows" };
            var l = new Texture2D(n * px, n * px, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = "kit_windows_lit" };
            t.SetPixels32(a); t.Apply(true); l.SetPixels32(e); l.Apply(true);
            return (t, l);
        }

        // ------------------------------------------------------------------ camera
        const float Home = 470, DMin = 90, DMax = 820;
        Vector2 target; float dist = Home, yaw; Vector3? goal;
        // Alt + drag: a tilt added to the zoom's own pitch (degrees), eased back to 0 by GoHome
        float tilt; float? tiltGoal; bool tilting;
        bool grabbing; float moved; Vector3 grab; float shadowWas; UniversalRenderPipelineAsset urp;

        float Pitch() { float t = Mathf.Clamp01((DMax - dist) / (DMax - DMin)); return Mathf.Clamp(32 + 54 * t * t + tilt, 18, 89) * Mathf.Deg2Rad; }
        void Place()
        {
            float p = Pitch();
            var f = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(p), -Mathf.Sin(p), Mathf.Cos(yaw) * Mathf.Cos(p));
            cam.transform.SetPositionAndRotation(new Vector3(target.x, 0, target.y) - f * dist, Quaternion.LookRotation(f, Vector3.up));
        }
        public bool GroundAt(Vector2 screen, out Vector3 hit)
        {
            var ray = cam.ScreenPointToRay(screen); hit = default;
            if (ray.direction.y >= -1e-4f) return false;
            hit = ray.origin + ray.direction * (-ray.origin.y / ray.direction.y); return true;
        }
        void UpdateCamera()
        {
            if (locked)
            {
                hovered = null;
                yaw += spin * Time.deltaTime;
                if (goal is Vector3 g0) { float k = 1 - Mathf.Pow(0.4f, Time.deltaTime); target = Vector2.Lerp(target, new Vector2(g0.x, g0.y), k); dist = Mathf.Lerp(dist, g0.z, k); }
                Place();
                return;
            }
            var m = Mouse.current; if (m == null) return;
            var mp = m.position.ReadValue();
            bool overUi = (hud != null && hud.Over(mp)) || (pointerBlocked != null && pointerBlocked(mp));
            var keys = Keyboard.current;
            bool alt = keys != null && (keys.leftAltKey.isPressed || keys.rightAltKey.isPressed);
            if (m.leftButton.wasPressedThisFrame) { tilting = alt && !overUi; grabbing = !tilting && !overUi && GroundAt(mp, out grab); moved = 0; if (grabbing || tilting) { goal = null; tiltGoal = null; } }
            if (!m.leftButton.isPressed) tilting = false;
            if (tilting)
            {
                // pull down: the far side comes toward you and the view turns to look from above; sideways turns the city
                var dlt = m.delta.ReadValue();
                float basePitch = Pitch() * Mathf.Rad2Deg - tilt;
                tilt = Mathf.Clamp(tilt - dlt.y * 0.25f, 18 - basePitch, 89 - basePitch);
                yaw += dlt.x * 0.005f; Place();
            }
            if (grabbing) moved += m.delta.ReadValue().magnitude;
            if (m.leftButton.wasReleasedThisFrame && grabbing && moved < 5 && GroundAt(mp, out var hitP))
            {
                if (onLotClick != null) onLotClick(LotAt(hitP));
                else if (hud != null) hud.Pick(DistrictAt(hitP));
            }
            hoveredLot = !overUi && !grabbing && GroundAt(mp, out var underLot) ? LotAt(underLot) : -1;
            hovered = onLotClick == null && !overUi && !grabbing && GroundAt(mp, out var under) ? DistrictAt(under) : null;
            if (!m.leftButton.isPressed) grabbing = false;
            if (grabbing && GroundAt(mp, out var now)) { target += new Vector2(grab.x - now.x, grab.z - now.z); Place(); }
            if (m.rightButton.isPressed && !overUi) { yaw += m.delta.ReadValue().x * 0.005f; goal = null; Place(); }
            float wheel = m.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f && !overUi)
            {
                goal = null;
                bool had = GroundAt(mp, out var before);
                dist = Mathf.Clamp(dist * (wheel < 0 ? 1.12f : 0.89f), DMin, DMax); Place();
                if (had && GroundAt(mp, out var after)) target += new Vector2(before.x - after.x, before.z - after.z);
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame && onLotClick == null) { GoHome(); if (hud != null) hud.Pick(null); }
                if (kb.digit1Key.wasPressedThisFrame) hour = 10; if (kb.digit2Key.wasPressedThisFrame) hour = 16.5f;
                if (kb.digit3Key.wasPressedThisFrame) hour = 19; if (kb.digit4Key.wasPressedThisFrame) hour = 22;
                if (kb.tKey.wasPressedThisFrame) speed = speed > 0 ? 0 : 1;
            }
            if (tiltGoal is float tg) { tilt = Mathf.Lerp(tilt, tg, 0.08f); if (Mathf.Abs(tilt - tg) < 0.1f) { tilt = tg; tiltGoal = null; } }
            if (goal is Vector3 gl)
            {
                target = Vector2.Lerp(target, new Vector2(gl.x, gl.y), 0.08f); dist = Mathf.Lerp(dist, gl.z, 0.08f);
                // done only when both have arrived: a flight at the same height would otherwise stop after one frame
                if (Mathf.Abs(dist - gl.z) < 0.1f && (target - new Vector2(gl.x, gl.y)).sqrMagnitude < 0.25f) goal = null;
            }
            target.x = Mathf.Clamp(target.x, -30, cw * S + 30); target.y = Mathf.Clamp(target.y, -30, ch * S + 30);
            Place();
        }

        // ------------------------------------------------------------------ time of day
        Material sky;
        float Night() => hour < 5 || hour >= 20 ? 1 : hour < 7 ? (7 - hour) / 2 : hour >= 17 ? (hour - 17) / 3 : 0;
        void UpdateLight()
        {
            float n = Night(), t = Mathf.Clamp01((hour - 6) / 12f), up = Mathf.Sin(Mathf.PI * t);
            bool day = hour > 6 && hour < 18;
            // morning sun on the right, evening sun on the left, noon behind the viewer
            var pos = day ? new Vector3(Mathf.Cos(Mathf.PI * t), Mathf.Max(0.06f, up) * 0.9f, -Mathf.Sin(Mathf.PI * t) * 0.7f) : new Vector3(-0.3f, 0.8f, 0.4f);
            sun.transform.rotation = Quaternion.LookRotation(-pos.normalized);
            sun.intensity = day ? Mathf.Lerp(1.5f, 2.2f, Mathf.Clamp01(up * 1.6f)) * (1 - n * 0.8f) : 0.45f;
            sun.color = day ? Color.Lerp(new Color(1f, 0.78f, 0.56f), new Color(1f, 0.95f, 0.88f), Mathf.Clamp01((up - 0.3f) * 2.2f)) : new Color(0.55f, 0.65f, 1f);
            var haze = Color.Lerp(new Color(0.66f, 0.73f, 0.82f), new Color(0.086f, 0.133f, 0.25f), n);
            if (day && up < 0.5f) haze = Color.Lerp(haze, new Color(0.86f, 0.72f, 0.62f), (0.5f - up) * 0.8f * (1 - n));
            RenderSettings.fogColor = haze;
            RenderSettings.fogStartDistance = dist * 1.05f; RenderSettings.fogEndDistance = dist * 2.1f;   // clear over the city, thick beyond it
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.40f, 0.46f, 0.58f), new Color(0.22f, 0.27f, 0.40f), n);   // dusk keeps the white city readable (c2_v4)
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.36f, 0.37f, 0.40f), new Color(0.17f, 0.20f, 0.30f), n);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.32f, 0.33f, 0.36f), new Color(0.07f, 0.08f, 0.12f), n);
            if (sky != null) { sky.SetFloat("_Exposure", Mathf.Lerp(1.25f, 0.12f, n)); sky.SetFloat("_AtmosphereThickness", day && up < 0.4f ? 1.6f : 1f); }
            cam.backgroundColor = haze;
            // each district's ground: a map layer's tint, else its tension burning through (번지는 불); hover and the open card brighten it
            float now = Time.time;
            Color ground = new Color32(92, 100, 112, 255);
            foreach (var k in Keys) if (mats.TryGetValue("lot_" + k, out var lm))
            {
                var c = ground;
                var tint = groundTint?.Invoke(k);
                if (tint is Color tc) c = Color.Lerp(ground, new Color(tc.r, tc.g, tc.b), tc.a);
                else if (layer == "tension") c = Color.Lerp(ground, TensionColor(Live(k).tension), 0.6f);
                else if (layer == "pop") c = Color.Lerp(ground, new Color(1f, 0.85f, 0.55f), Mathf.Clamp01(Live(k).pop / PopScale) * 0.8f);
                else c = Color.Lerp(ground, Burn(k, now), BurnAmount(k, now));
                if (k == selected) c = Color.Lerp(c, new Color(0.75f, 0.95f, 1f), 0.45f);
                else if (k == hovered) c = Color.Lerp(c, new Color(0.75f, 0.95f, 1f), 0.28f);
                lm.SetColor("_BaseColor", c);
            }
            foreach (var f in facades)
            {
                string k = f.name.StartsWith("win_home_") ? f.name.Substring(9) : f.name.StartsWith("win_glass_") ? f.name.Substring(10) : f.name.StartsWith("face_") ? f.name.Substring(5) : f.name == "glass" ? "A" : null;
                if (k == "X") k = null;
                float litK = k != null ? Live(k).lit : 0.55f;   // buildings of no district: an average city
                var warm = (f.name.StartsWith("win_") ? Color.white * 1.6f : new Color(1f, 0.85f, 0.62f)) * (Mathf.Max(n, hour > 15.5f && hour < 20 ? 0.12f : 0) * litK * 2.4f);
                // a burning district's windows glow red, day or night, pulsing; hover and the card lift the lights a little
                float b = k != null && groundTint == null ? BurnAmount(k, now) : 0f;
                var e = Color.Lerp(warm, new Color(1f, 0.22f, 0.12f) * 1.6f, Mathf.Clamp01((b - 0.25f) * 2.5f));   // only the hot ones
                if (k != null && (k == hovered || k == selected)) e += new Color(0.25f, 0.45f, 0.55f) * (k == selected ? 0.5f : 0.3f);
                f.SetColor("_EmissionColor", e);
            }
            UpdateGlows(now);
            DrawLotMarks(now);
        }

        // the trial's lot marks: the same fading walls as a district's glow, one lot at a time, in its own colour
        Mesh markMesh; Material markMat; MaterialPropertyBlock markProps;
        void DrawLotMarks(float t)
        {
            if (lotMark == null || unlit == null) return;
            if (markMesh == null)
            {
                markMesh = new Mesh { name = "lot_mark" };
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                var c = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1) };
                for (int i = 0; i < 4; i++)
                {
                    var a = c[i]; var b = c[(i + 1) % 4]; int n = v.Count;
                    v.Add(a); v.Add(b); v.Add(b + Vector3.up); v.Add(a + Vector3.up);
                    uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                    tri.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                }
                markMesh.SetVertices(v); markMesh.SetUVs(0, uv); markMesh.SetTriangles(tri, 0); markMesh.RecalculateBounds();
                var fade = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "mark_fade" };
                for (int y = 0; y < 64; y++) fade.SetPixel(0, y, new Color(1, 1, 1, Mathf.Pow(1f - y / 63f, 1.6f)));
                fade.Apply();
                markMat = new Material(unlit) { name = "lot_mark" };
                markMat.SetFloat("_Surface", 1); markMat.SetFloat("_Blend", 2); markMat.SetFloat("_Cull", 0); markMat.SetFloat("_ZWrite", 0);
                markMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); markMat.SetFloat("_DstBlend", (float)BlendMode.One);
                markMat.SetOverrideTag("RenderType", "Transparent"); markMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                markMat.renderQueue = (int)RenderQueue.Transparent; markMat.SetTexture("_BaseMap", fade);
                markProps = new MaterialPropertyBlock();
            }
            for (int i = 0; i < lots.Count; i++)
            {
                var col = lotMark(i);
                if (col is not Color mc || mc.a <= 0.01f) continue;
                var l = lots[i];
                markProps.SetColor("_BaseColor", mc);
                var rp = new RenderParams(markMat) { matProps = markProps, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
                var m = Matrix4x4.TRS(new Vector3(l.x0 * S, 0.2f, l.y0 * S), Quaternion.identity, new Vector3((l.x1 - l.x0) * S, 12f, (l.y1 - l.y0) * S));
                Graphics.RenderMesh(rp, markMesh, 0, m);
            }
        }

        // A glow standing on each district's lots (2026-11-30): walls along every lot's edge, bright at the ground and
        // fading upward (additive, unlit), coloured by what the district needs to say: burning red with its tension,
        // dark red flicker when out of control, cyan under the pointer or with its card open. Like the painting's glow,
        // a region lights up rather than each building.
        readonly Dictionary<string, Material> glows = new Dictionary<string, Material>();
        void MakeGlows()
        {
            var fade = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "glow_fade" };
            for (int y = 0; y < 64; y++) { float a = Mathf.Pow(1f - y / 63f, 1.8f); fade.SetPixel(0, y, new Color(1, 1, 1, a)); }
            fade.Apply();
            foreach (var k in Keys)
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                const float H = 16f;
                for (int li = 0; li < lots.Count; li++)
                {
                    var l = lots[li];
                    if (l.k != k || (li < lotStates.Count && lotStates[li] != Built && lotStates[li] != Rising)) continue;
                    float x0 = l.x0 * S, x1 = l.x1 * S, z0 = l.y0 * S, z1 = l.y1 * S;
                    var c = new[] { new Vector3(x0, 0.2f, z0), new Vector3(x1, 0.2f, z0), new Vector3(x1, 0.2f, z1), new Vector3(x0, 0.2f, z1) };
                    for (int i = 0; i < 4; i++)
                    {
                        var a = c[i]; var b = c[(i + 1) % 4]; int n = v.Count;
                        v.Add(a); v.Add(b); v.Add(b + Vector3.up * H); v.Add(a + Vector3.up * H);
                        uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                        tri.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                    }
                }
                if (v.Count == 0) continue;
                var mesh = new Mesh { name = "glow_" + k }; made.Add(mesh); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
                var m = new Material(unlit) { name = "glow_" + k };
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_Cull", 0); m.SetFloat("_ZWrite", 0);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
                m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent; m.SetTexture("_BaseMap", fade); m.SetColor("_BaseColor", Color.clear);
                var go = new GameObject("glow_" + k); go.transform.SetParent(built, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                glows[k] = m;
            }
        }
        void UpdateGlows(float t)
        {
            foreach (var kv in glows)
            {
                string k = kv.Key;
                Color c = Color.clear;
                if (groundTint == null)
                {
                    float b = BurnAmount(k, t);
                    if (b > 0.01f) { var bc = Burn(k, t); c = new Color(bc.r, bc.g, bc.b, Mathf.Clamp01(b * 1.3f)); }
                }
                if (k == selected) c = new Color(0.45f, 0.9f, 1f, 0.95f);
                else if (k == hovered) c = Color.Lerp(c, new Color(0.45f, 0.9f, 1f, 0.75f), 0.8f);
                kv.Value.SetColor("_BaseColor", c);
            }
        }

        // 번지는 불: from 수군거림 (40) a district's ground warms toward its stage colour and pulses, faster the hotter;
        // out of control it flickers dark red
        Color Burn(string k, float t) => lost != null && lost(k) ? new Color(0.55f, 0.06f, 0.05f) : TensionColor(Live(k).tension);
        float BurnAmount(string k, float t)
        {
            if (lost != null && lost(k)) return 0.75f + 0.2f * Mathf.Sin(t * 9f) * Mathf.Sin(t * 3.3f);
            float heat = Mathf.Clamp01((Live(k).tension - 40f) / 60f);
            if (heat <= 0) return 0;
            return heat * 0.6f * (0.7f + 0.3f * Mathf.Sin(t * (1.5f + heat * 4f)));
        }

        // ------------------------------------------------------------------ moving things (instanced)
        Mesh cube; readonly List<Matrix4x4> podsWarm = new List<Matrix4x4>(), podsCool = new List<Matrix4x4>(), drones = new List<Matrix4x4>(), cars = new List<Matrix4x4>();
        Material podWarm, podCool, carMat;
        void UpdateMovers()
        {
            float time = Time.time * 1000;
            podsWarm.Clear(); podsCool.Clear(); drones.Clear(); cars.Clear();
            for (int i = 0; i < roadsY.Count; i++)
            {
                float y = roadsY[i]; bool wide = i % 3 == 0; int count = wide ? 9 : 4;
                for (int k = 0; k < count; k++)
                {
                    float x = Mod(time * (wide ? 0.07f : 0.05f) * (k % 2 == 1 ? 1 : -1) + k * cw / count + i * 97, cw);
                    (k % 2 == 1 ? podsWarm : podsCool).Add(Matrix4x4.TRS(P(x, y + (k % 2 == 1 ? 4 : -4), 1.5f), Quaternion.identity, new Vector3(0.45f, 0.18f, 0.22f)));
                }
            }
            for (int i = 0; i < roadsX.Count; i++)
            {
                float x = roadsX[i]; bool wide = i % 3 == 0; int count = wide ? 7 : 3;
                for (int k = 0; k < count; k++)
                {
                    float y = Mod(time * (wide ? 0.06f : 0.04f) * (k % 2 == 1 ? 1 : -1) + k * ch / count + i * 61, ch);
                    (k % 2 == 1 ? podsWarm : podsCool).Add(Matrix4x4.TRS(P(x + (k % 2 == 1 ? 4 : -4), y, 1.5f), Quaternion.identity, new Vector3(0.22f, 0.18f, 0.45f)));
                }
            }
            var lanes = new[] { (new Vector2(0, ch * 0.3f), new Vector2(cw, ch * 0.45f)), (new Vector2(cw * 0.2f, 0), new Vector2(cw * 0.5f, ch)), (new Vector2(cw, ch * 0.8f), new Vector2(0, ch * 0.65f)) };
            foreach (var (a, b) in lanes)
                for (int i = 0; i < 10; i++) { float t = Mod(time * 0.00004f + i / 10f, 1); var p = Vector2.Lerp(a, b, t); drones.Add(Matrix4x4.TRS(P(p.x, p.y, 420), Quaternion.identity, Vector3.one * 0.5f)); }
            foreach (var o in new[] { 0f, 0.5f })
            {
                float s = time * 0.12f + o * loopLen;
                for (int i = 0; i < 3; i++)
                {
                    var a = OnLoop(s - i * 30); var b = OnLoop(s - i * 30 - 26); var mid = (a + b) / 2; var d = b - a;
                    if (d.sqrMagnitude < 1) continue;
                    cars.Add(Matrix4x4.TRS(P(mid.x, mid.y, LoopZ + 4), Quaternion.LookRotation(new Vector3(d.x, 0, d.y)), new Vector3(1.0f, 0.75f, 3.4f)));
                }
            }
            var rp = new RenderParams(podWarm) { shadowCastingMode = ShadowCastingMode.Off };
            if (podsWarm.Count > 0) Graphics.RenderMeshInstanced(rp, cube, 0, podsWarm);
            rp.material = podCool; if (podsCool.Count > 0) Graphics.RenderMeshInstanced(rp, cube, 0, podsCool);
            if (drones.Count > 0) Graphics.RenderMeshInstanced(rp, cube, 0, drones);
            var rc = new RenderParams(carMat) { shadowCastingMode = ShadowCastingMode.On };
            if (cars.Count > 0) Graphics.RenderMeshInstanced(rc, cube, 0, cars);

            float tt = Time.time;
            foreach (var cr in cranes)
            {
                if (cr.jib == null) continue;
                cr.jib.rotation = Quaternion.Euler(0, -(cr.ph + tt * 0.15f) * Mathf.Rad2Deg, 0);
                if (cr.lamp != null) cr.lamp.enabled = Mathf.Sin(tt * 4) > 0;
            }
            for (int i = 0; i < aiRings.Count; i++) aiRings[i].Rotate(0, Time.deltaTime * (i % 2 == 0 ? 6 : -4), 0);
        }
        static float Mod(float a, float m) => ((a % m) + m) % m;

        // ------------------------------------------------------------------ life cycle
        void Start()
        {
            lit = Shader.Find("Universal Render Pipeline/Lit"); unlit = Shader.Find("Universal Render Pipeline/Unlit");
            MakeWindowTextures();
            MakeKitWindows();
            LoadPainted();
            Build();
            MakeGlows();
            builtGrowth = growthSeen = growth;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); cube = go.GetComponent<MeshFilter>().sharedMesh; Destroy(go);
            podWarm = new Material(unlit) { enableInstancing = true }; podWarm.SetColor("_BaseColor", new Color(3f, 2.4f, 1.6f));
            podCool = new Material(unlit) { enableInstancing = true }; podCool.SetColor("_BaseColor", new Color(1.2f, 3f, 3.6f));
            carMat = Material("pod");
            target = new Vector2(cw * S / 2, ch * S * 0.42f);
            // the lens sits low (as in the browser model): the city settles in the lower part, the sky above holds data
            cam.usePhysicalProperties = true; cam.gateFit = Camera.GateFitMode.Vertical; cam.fieldOfView = 32.8f; cam.lensShift = new Vector2(0, 0.18f);
            cam.farClipPlane = 9000; cam.nearClipPlane = 1;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.ambientMode = AmbientMode.Trilight;
            sky = new Material(Shader.Find("Skybox/Procedural")); sky.SetFloat("_SunDisk", 0); RenderSettings.skybox = sky; RenderSettings.sun = sun;
            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) { shadowWas = urp.shadowDistance; urp.shadowDistance = 1400; }
            Place();
        }
        // the model wants long shadows; the setting lives in the shared URP asset, so it is put back when the model hides
        void OnEnable() { if (urp != null) { shadowWas = urp.shadowDistance; urp.shadowDistance = 1400; } }
        void OnDisable() { if (urp != null) urp.shadowDistance = shadowWas; }
        // everything Build and MakeGlows make lives under `built`, so the city can be made again (growth changed)
        Transform built; readonly List<Mesh> made = new List<Mesh>();
        float builtGrowth = -1, growthSeen = -1, growthAt;
        void Rebuild()
        {
            if (built != null) Destroy(built.gameObject);
            foreach (var m in made) Destroy(m);
            made.Clear();
            foreach (var m in glows.Values) Destroy(m);
            glows.Clear();
            lots.Clear(); cranes.Clear(); roadsX.Clear(); roadsY.Clear(); aiRings.Clear(); lotStates.Clear(); centres.Clear(); state.Clear(); bufs.Clear();
            seed = 7; seed2 = 99; putMode = Built; putRise = 1;
            Build();
            MakeGlows();
            builtGrowth = growth;
        }
        void WatchGrowth()
        {
            if (growth != growthSeen) { growthSeen = growth; growthAt = Time.realtimeSinceStartup; }
            if (growth != builtGrowth && Time.realtimeSinceStartup - growthAt > 0.25f) Rebuild();
        }
        void Update()
        {
            WatchGrowth();
            if (speed > 0) hour = Mod(hour + Time.deltaTime * speed / 20f, 24);
            UpdateCamera();
            UpdateLight();
            UpdateMovers();
        }
    }
}

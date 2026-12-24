using System.Collections.Generic;
using System.Linq;
using Sector.ModelCity;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;
using Index = Sector.Ops.Index;

namespace Sector.UI
{
    // The main view is the 3D city model (2026-11-30, the user's choice: the painting was too still). The model lives in
    // SampleScene as an inactive root "ModelCity" (LEVIATHAN/ModelCity/Add To Game Scene); the game turns it on at
    // start (SetModelMode(true) from BuildMainHud) and it fills the whole screen under the main HUD v2. Of the model's
    // own HUD only the district tags stay (ModelHud.minimal). Hover lights a district and shows the map tip, a click
    // opens the game's district card, the map layers tint the districts' ground, and without a layer the districts
    // burn with their tension (번지는 불). The painting path (SetModelMode(false)) is kept but no longer offered.
    public partial class OpsScreen : IModelData
    {
        ModelCity.ModelCity modelCity;
        ModelHud modelHud;
        bool modelMode;
        Camera gameCamera;
        CameraClearFlags gameClear; Color gameBg; int gameMask;
        VisualElement vignetteEl;
        readonly List<Button> viewTabs = new List<Button>();

        // model district key → game zone (Society.Zones order)
        static readonly Dictionary<string, int> ModelZone = new Dictionary<string, int>
        {
            ["U"] = 0, ["C"] = 1, ["A"] = 2, ["H"] = 3, ["Dd"] = 4, ["L"] = 5, ["E"] = 6, ["R"] = 7, ["M"] = 8, ["K"] = 9, ["S"] = 10,
        };

        void BuildViewSwitch(VisualElement top)
        {
            var tabs = Add(top, "view-switch");
            foreach (var (label, model) in new[] { ("도시 이미지", false), ("입체 모형", true) })
            {
                var b = MakeButton(tabs, label, () => SetModelMode(model), "view-tab");
                viewTabs.Add(b);
            }
            viewTabs[0].AddToClassList("view-tab--on");
        }

        void SetModelMode(bool on)
        {
            if (on && modelCity == null)
            {
                modelCity = FindAnyObjectByType<ModelCity.ModelCity>(FindObjectsInactive.Include);
                if (modelCity == null)
                {
                    Toast("이 장면에는 입체 모형이 없습니다.");
                    return;
                }
                modelHud = modelCity.GetComponentInChildren<ModelHud>(true);
            }
            if (on == modelMode)
                return;
            modelMode = on;
            // no sound here: the game turns the model on by itself at every start (the view switch is no longer offered)
            for (int i = 0; i < viewTabs.Count; i++)
                viewTabs[i].EnableInClassList("view-tab--on", (i == 1) == on);
            if (modelCity != null)
            {
                if (modelHud != null)
                {
                    modelHud.data = this;
                    modelHud.embedded = true;
                    modelHud.minimal = true;
                    modelHud.onPick = PickModelDistrict;
                }
                modelCity.lost = k => ModelZone.TryGetValue(k, out var z) && session != null && session.ZoneLost(z);
                // dusk: the dark HUD reads over it and burning districts' windows show (a game day is too short for a cycle)
                modelCity.hour = 19.5f;
                modelCity.speed = 0f;
                // the game's camera now only paints the dark console around the monitor; the model's camera draws the
                // city inside the monitor (the MainCamera tag moves with it, so Camera.main is the city on screen)
                if (on && gameCamera == null) { gameCamera = Camera.main; gameClear = gameCamera.clearFlags; gameBg = gameCamera.backgroundColor; gameMask = gameCamera.cullingMask; }
                if (gameCamera != null)
                {
                    gameCamera.clearFlags = on ? CameraClearFlags.SolidColor : gameClear;
                    gameCamera.backgroundColor = on ? new Color(0.02f, 0.04f, 0.08f) : gameBg;
                    gameCamera.cullingMask = on ? 0 : gameMask;
                    gameCamera.tag = on ? "Untagged" : "MainCamera";
                }
                modelCity.gameObject.SetActive(on);
                if (modelCity.cam != null) { modelCity.cam.tag = on ? "MainCamera" : "Untagged"; if (on) modelCity.cam.rect = new Rect(0, 0, 1, 1); }
            }
            // (the trial's monitor frame is gone: the model fills the screen under the HUD as the painting did)
            if (on)
                BuildModelMini();
            vignetteEl ??= root.Q(className: "vignette");
            cityView.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            if (vignetteEl != null)
                vignetteEl.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            // empty screen areas pass the pointer down to the model's HUD and camera
            root.pickingMode = on ? PickingMode.Ignore : PickingMode.Position;
            // the root's own fill (.ops background, var(--bg)) would hide the 3D view and the HUD under it
            root.EnableInClassList("ops--model", on);
            ApplyViewMode();
        }

        // Every frame in model mode: the full screen, the hovered and selected districts, the map layer's tint, the tip.
        void TickModelView()
        {
            if (!modelMode || modelCity == null || modelCity.cam == null || mainHud == null)
                return;
            modelCity.cam.rect = RoomCameraRect();   // the hologram table's hole in the control room (OpsRoomMain.cs), else the whole screen
            if (modelHud != null) modelHud.frame = null;
            bool overview = currentPage == Page.Overview && !overlayOpen;
            modelCity.selected = currentPage == Page.Facility ? KeyOf(buildZone)
                : selectedZone >= 0 ? KeyOf(selectedZone) : null;
            // the unfinished city: how much of the plan stands (OpsGrowth.cs), in 2% steps so the model rebuilds rarely
            float built = Mathf.Round(session.CityBuilt * 50f) / 50f;
            if (Mathf.Abs(modelCity.growth - built) > 0.001f)
                modelCity.growth = built;
            modelCity.groundTint = mapLayer == MapLayer.Map ? null : (System.Func<string, Color?>)LayerTint;
            int hover = overview && modelCity.hovered != null && ModelZone.TryGetValue(modelCity.hovered, out var hz) ? hz : -1;
            hoverZone = hover;
            if (hover >= 0 && UnityEngine.InputSystem.Mouse.current != null && root.panel != null)
            {
                var mp = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
                var panel = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(mp.x, Screen.height - mp.y));
                ShowMapTip(hover, panel);
            }
            else if (mapTip != null)
                mapTip.style.display = DisplayStyle.None;
            if ((miniTick -= Time.unscaledDeltaTime) <= 0f) { miniTick = 0.1f; modelMini?.MarkDirtyRepaint(); }
        }

        static string KeyOf(int zone) => ModelZone.FirstOrDefault(p => p.Value == zone).Key;

        // a map layer's colour on a district's ground (the painting's wash, made stronger for a lit 3D ground)
        Color? LayerTint(string k)
        {
            if (!ModelZone.TryGetValue(k, out var z) || !session.ZoneOpen(z))
                return null;
            var c = LayerColor(z);
            return new Color(c.r, c.g, c.b, Mathf.Clamp01(LayerAlpha(z) * 2.6f));
        }

        // A click on the model: a district opens the game's card, empty ground closes it.
        void PickModelDistrict(string k)
        {
            if (currentPage != Page.Overview || overlayOpen)
                return;
            if (k == null || !ModelZone.TryGetValue(k, out var z))
            {
                CloseZoneCard();
                return;
            }
            sfx.Play(Cue.Select);
            OpenZoneCard(z);
        }

        // The HUD's round minimap in model mode: the districts' lots coloured by tension, the camera's footprint on top.
        VisualElement modelMini;
        float miniTick;
        void BuildModelMini()
        {
            var mini = mainHud?.Q("mini");
            if (mini == null || modelMini != null)
                return;
            mini.style.backgroundImage = StyleKeyword.None;
            modelMini = new VisualElement { pickingMode = PickingMode.Ignore };
            modelMini.style.position = Position.Absolute;
            modelMini.style.left = 0; modelMini.style.top = 0; modelMini.style.right = 0; modelMini.style.bottom = 0;
            modelMini.generateVisualContent += DrawModelMini;
            mini.Add(modelMini);
        }

        void DrawModelMini(MeshGenerationContext ctx)
        {
            if (modelCity == null || modelCity.Cam == null || session == null)
                return;
            var r = modelMini.contentRect;
            var pr = modelCity.PlanRect;
            if (r.width <= 0 || pr.width <= 0)
                return;
            float s = Mathf.Min(r.width / pr.width, r.height / pr.height) * 0.92f, ox = (r.width - pr.width * s) / 2, oy = (r.height - pr.height * s) / 2;
            Vector2 M(float x, float y) => new Vector2(ox + x * s, oy + (pr.height - y) * s);
            var p = ctx.painter2D;
            foreach (var (lr, k) in modelCity.LotRects())
            {
                if (!ModelZone.TryGetValue(k, out var z))
                    continue;
                var c = session.ZoneLost(z) ? new Color(0.6f, 0.08f, 0.06f) : ModelCity.ModelCity.TensionColor(session.ZoneTension[z]);
                if (Palette.Room && !session.ZoneLost(z))
                {
                    float t = session.ZoneTension[z];
                    c = t >= 75 ? Palette.Red : t >= 50 ? Palette.Amber : t >= 30 ? Palette.Brass : Palette.Film;
                }
                c.a = z == selectedZone ? 1f : 0.75f;
                var a = M(lr.xMin, lr.yMax);
                p.fillColor = c;
                p.BeginPath(); p.MoveTo(a); p.LineTo(a + new Vector2(lr.width * s, 0)); p.LineTo(a + new Vector2(lr.width * s, lr.height * s)); p.LineTo(a + new Vector2(0, lr.height * s)); p.ClosePath(); p.Fill();
            }
            var pts = new List<Vector2>();
            var px = modelCity.Cam.pixelRect;
            foreach (var sp in new[] { new Vector2(px.xMin, px.yMin + px.height * 0.62f), new Vector2(px.xMax, px.yMin + px.height * 0.62f), new Vector2(px.xMax, px.yMin), new Vector2(px.xMin, px.yMin) })
                if (modelCity.GroundAt(sp, out var g)) pts.Add(M(Mathf.Clamp(g.x, -40, pr.width + 40), Mathf.Clamp(g.z, -40, pr.height + 40)));
            if (pts.Count == 4)
            {
                p.strokeColor = Color.white; p.lineWidth = 2;
                p.BeginPath(); p.MoveTo(pts[0]); for (int i = 1; i < 4; i++) p.LineTo(pts[i]); p.ClosePath(); p.Stroke();
            }
        }

        // Called from GoTo as well: the model's HUD shows only on the overview.
        void ApplyViewMode()
        {
            bool overview = currentPage == Page.Overview;
            overviewPage.style.display = overview && !modelMode ? DisplayStyle.Flex : DisplayStyle.None;
            modelHud?.SetShown(modelMode && overview);
            // pages sit in the middle of the screen: the side gauges and cards make room
            mainHud?.EnableInClassList("mh--page", !overview);
            mainHud?.EnableInClassList("mh--roommain", roomTrial && overview);
            RefreshMainHudControls();
            if (mhCrisis != null && session != null)
                RefreshMainHud();
        }

        // ------------------------------------------------------------------ data for the model HUD
        (string name, float v, float d)[] IModelData.Indices()
        {
            var before = session.History.Count > 7 ? session.History[session.History.Count - 8] : null;
            return IndexNames.All.Select(i =>
            {
                string n = i == Index.AutonomyFelt ? "자율성 (체감)" : i == Index.AutonomyReal ? "자율성 (실질)" : IndexNames.Name(i).Replace(" 지수", "");
                float v = session.Indices[i];
                return (n, v, before != null ? v - before[i] : 0f);
            }).ToArray();
        }

        List<(string k, Color c, string a, string b)> IModelData.Alerts()
        {
            // the tensest districts, anomalies on camera, then the next forecast crisis
            var list = new List<(string, Color, string, string)>();
            foreach (var (k, z) in ModelZone.OrderByDescending(p => session.ZoneTension[p.Value]))
            {
                if (list.Count >= 3 || !session.ZoneOpen(z))
                    continue;
                int stage = session.TensionStage(z);
                if (stage < 1)
                    continue;
                int anomalies = session.Anomalies.Count(a => a.Zone == z);
                list.Add((k, ModelCity.ModelCity.TensionColor(session.ZoneTension[z]), $"{Society.Zones[z].Name} · {Tension.StageNames[stage]}",
                    $"긴장도 {session.ZoneTension[z]:0}" + (anomalies > 0 ? $" · 이상 징후 {anomalies}" : "")));
            }
            return list;
        }

        (float tension, float pop, float lit) IModelData.District(string k)
        {
            int z = ModelZone[k];
            if (!session.ZoneOpen(z))
                return (0f, 0f, 0.1f);
            if (session.ZoneLost(z))
                return (100f, session.ZonePop[z], 0.04f);   // out of control: the lights go out
            return (session.ZoneTension[z], session.ZonePop[z], Mathf.Clamp01(0.35f + session.ZonePop[z] / 12000f));
        }

        string IModelData.DateText() => $"{session.Date:yyyy.MM.dd}";

        string IModelData.Note(string k)
        {
            if (session == null || !ModelZone.TryGetValue(k, out var z) || !session.ZoneOpen(z))
                return null;
            // only the district's current state; what the states mean is in the help window (OpsHelp)
            if (session.ZoneLost(z))
                return "통제 불능";
            return Tension.StageNames[session.TensionStage(z)];
        }

        bool IModelData.Lost(string k) => session != null && ModelZone.TryGetValue(k, out var z) && session.ZoneLost(z);

        void IModelData.OpenCamera(string k)
        {
            int z = ModelZone[k];
            sim.ShowZone(z);
            watchCamera = true;
            subPage[Page.Watch] = 0;
            GoTo(Page.Watch);
        }
    }
}

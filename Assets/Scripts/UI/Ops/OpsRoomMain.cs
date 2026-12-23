using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;
using Index = Sector.Ops.Index;

namespace Sector.UI
{
    // The control room's main screen (trial, 2026-12-22; mock-up Tools/Art/proto/room/main.html). With roomTrial the overview
    // becomes the room: the 3D city stands on a hologram table in the middle (the model camera's rect is fitted to the hole in
    // UiKit4/room_main, drawn by `python Tools/Art/room_ui.py main`), a long window and the broadcast strip above it, the clock box
    // and the five charter readings as needle dials on the left wall, '지금 할 일' on a clipboard with LEVIATHAN's film and the
    // printed slips on the right, cream hard keys on the desk. The film numbers what needs attention (tense districts, readings
    // under this year's line) and the same numbers sit on the hologram and the dials. The HUD's own elements are reused and
    // moved by RoomSkin.uss (.mh--room, and .mh--roommain while the overview shows); pages keep the usual top bar.
    public partial class OpsScreen
    {
        // the hole in room_main.png at 1920 x 1080 (keep in step with HOLE in room_ui.py)
        static readonly Rect RoomHole = new Rect(960 - 545, 545 - 290, 1090, 580);

        VisualElement rmmScan, rmmFilm, rmmDials;
        Label rmmDay, rmmTime, rmmPlateSub, rmmAuto;
        readonly List<(Charter clause, NeedleDial dial, Label value, Label state, VisualElement row, Label mark)> rmmRows =
            new List<(Charter, NeedleDial, Label, Label, VisualElement, Label)>();
        readonly List<(Label mark, int zone)> rmmMarks = new List<(Label, int)>();
        [NonSerialized] string rmmFilmKey;

        void BuildRoomMain()
        {
            if (!roomTrial || mainHud == null)
                return;
            rmmRows.Clear(); rmmMarks.Clear(); rmmFilmKey = null;
            mainHud.AddToClassList("mh--room");

            // behind the HUD: scanlines over the model (hidden outside the hole by the room), the room, the table's ring
            rmmScan = Add(mainHud, "rmm-scan");
            var back = Add(mainHud, "rmm-back");
            var over = Add(mainHud, "rmm-over");
            foreach (var e in new[] { rmmScan, back, over }) e.pickingMode = PickingMode.Ignore;
            rmmScan.SendToBack(); back.PlaceInFront(rmmScan); over.PlaceInFront(back);
            // the cursor's light over the room (the room picture has no vignette of its own any more)
            var light = Add(mainHud, "rm-light rmm-light");
            light.PlaceInFront(over);
            RoomLights(mainHud);
            rmmScan.style.left = RoomHole.x; rmmScan.style.top = RoomHole.y;
            rmmScan.style.width = RoomHole.width; rmmScan.style.height = RoomHole.height;

            // the plate on the wall
            var plate = Add(mainHud, "rm-plate rmm-plate");
            plate.pickingMode = PickingMode.Ignore;
            Text(plate, "리바이어던", "rm-l rm-badge rm-badge--brass");
            rmmPlateSub = Text(plate, "", "rm-l rm-plate-sub");
            plate.PlaceInFront(over);

            // the clock box: the date small, the time large (the HUD's date line steps aside here)
            var clock = mainHud.Q("clock");
            rmmDay = Text(clock, "", "rm-l rmm-day");
            rmmTime = Text(clock, "", "rm-l rmm-time num");
            rmmDay.SendToBack(); rmmTime.PlaceInFront(rmmDay);
            // the broadcast strip under the window
            var ticker = Add(mainHud, "rmm-ticker");
            Text(ticker, "리바이어던 방송", "rm-l rmm-ticker-k");
            if (mhBroadcast != null) ticker.Add(mhBroadcast);
            ticker.PlaceInFront(over);

            // left wall: the needle dials and real autonomy
            rmmDials = Add(mainHud, "rmm-dials");
            foreach (var (clause, _) in CharterDials)
            {
                var c = clause;
                var row = Add(rmmDials, "rmm-dial");
                var dial = new NeedleDial(); dial.AddToClassList("rmm-needle"); row.Add(dial);
                var words = Add(row, "rmm-dial-w");
                Text(words, CharterInfo.Name(clause), "rm-l rmm-dial-n");
                var value = Text(words, "", "rm-l rmm-dial-v num");
                var state = Text(words, "", "rm-l rmm-dial-st");
                var mark = Text(row, "", "rm-l rm-mk rm-mk--bad rmm-dial-mk");
                row.RegisterCallback<ClickEvent>(_ => GoTo(Page.Report));
                rmmRows.Add((c, dial, value, state, row, mark));
            }
            var auto = Add(rmmDials, "rmm-auto");
            Text(auto, "자율성(실질) · 리바이어던 자신의 값", "rm-l rmm-auto-k");
            rmmAuto = Text(auto, "", "rm-l rmm-auto-v num");
            auto.tooltip = "자율성(실질)은 헌장의 지표가 아닙니다. 주민이 실제로 스스로 정하는 몫이며, 리바이어던이 맡는 일이 늘수록 내려갑니다.";

            // right: the clipboard, the film, the slips
            var col = Add(mainHud, "rmm-col");
            col.pickingMode = PickingMode.Ignore;
            var todo = mainHud.Q("todo");
            if (todo != null) col.Add(todo);
            Add(col, "rmm-clip").pickingMode = PickingMode.Ignore;
            rmmFilm = Film(col, "", "rmm-film");
            rmmFilm.pickingMode = PickingMode.Ignore;
            if (feedBox != null) col.Add(feedBox);

            // number marks on the hologram, placed every frame
            for (int i = 0; i < 3; i++)
            {
                var mk = Text(mainHud, "", "rm-l rm-mk rm-mk--bad rmm-holo-mk");
                mk.pickingMode = PickingMode.Ignore;
                mk.PlaceInFront(over);
                mk.style.display = DisplayStyle.None;
                rmmMarks.Add((mk, -1));
            }
            ZeroRoom(mainHud);
            ZeroLabels(mainHud);
        }

        void RefreshRoomMain()
        {
            if (!roomTrial || rmmDials == null || session == null)
                return;
            int kept = session.ClausesKeptNow;
            rmmPlateSub.text = $"섹터 알파 관제실 · {session.Date.Year}년 · 권한 {session.Stage}단계 · 헌장 지표 {kept}/{CharterInfo.Count} 충족";
            float real = session.Indices[Index.AutonomyReal];
            rmmAuto.text = $"{real:0}";

            // the film: tense districts first, then readings under this year's line; three rows at most
            var rows = new List<(string what, string value, bool bad, int zone, Charter? clause)>();
            foreach (var z in Enumerable.Range(0, Society.Zones.Count).Where(session.ZoneOpen)
                         .Where(z => session.TensionStage(z) >= 2).OrderByDescending(z => session.ZoneTension[z]).Take(2))
                rows.Add(($"{Society.Zones[z].Name}", $"긴장도 {session.ZoneTension[z]:0} · {Tension.StageNames[session.TensionStage(z)]}", session.TensionStage(z) >= 3, z, null));
            foreach (var (clause, _) in CharterDials)
            {
                float v = session.CharterValue(clause), need = session.ThisYearThreshold(clause);
                if (v < need && rows.Count < 3)
                    rows.Add((CharterInfo.Name(clause), $"{v:0} · 기준 {need:0}까지 {need - v:0}", true, -1, clause));
            }
            rows = rows.Take(3).ToList();

            foreach (var (clause, dial, value, state, row, mark) in rmmRows)
            {
                float v = session.CharterValue(clause), need = session.ThisYearThreshold(clause);
                bool ok = v >= need;
                dial.Set(v / 100f, need / 100f, ok);
                value.text = $"{v:0}<size=15>  기준 {need:0}</size>";
                state.text = ok ? "기준 충족" : "기준 미달";
                row.EnableInClassList("rmm-dial--low", !ok);
                int n = rows.FindIndex(r => r.clause == clause);
                mark.text = n >= 0 ? (n + 1).ToString() : "";
                mark.style.display = n >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
                row.tooltip = $"{CharterInfo.Name(clause)}: 현재 {v:0} · 올해 기준치 {need:0} · {(ok ? "기준치 이상" : "기준치 미만")}";
            }

            for (int i = 0; i < rmmMarks.Count; i++)
            {
                int zone = i < rows.Count ? rows[i].zone : -1;
                rmmMarks[i] = (rmmMarks[i].mark, zone);
                rmmMarks[i].mark.text = (i + 1).ToString();
                rmmMarks[i].mark.EnableInClassList("rm-mk--bad", i < rows.Count && rows[i].bad);
            }

            string key = string.Join("|", rows.Select(r => r.what + r.value));
            if (key == rmmFilmKey)
                return;
            rmmFilmKey = key;
            rmmFilm.Query(className: "rm-film-row").ForEach(e => e.RemoveFromHierarchy());
            rmmFilm.Query(className: "rmm-film-calm").ForEach(e => e.RemoveFromHierarchy());
            if (rows.Count == 0)
                Text(rmmFilm, "주의할 지구도, 기준에 못 미친 지표도 없습니다.", "rm-l rm-film-val rmm-film-calm");
            for (int i = 0; i < rows.Count; i++)
                FilmRow(rmmFilm, i + 1, rows[i].what, rows[i].value, rows[i].bad);
            ZeroRoom(rmmFilm);
        }

        // every frame: the clock box and the numbers on the hologram
        void TickRoomMain()
        {
            if (!roomTrial || rmmDay == null || session == null)
                return;
            var d = session.Date;
            string[] days = { "일요일", "월요일", "화요일", "수요일", "목요일", "금요일", "토요일" };
            rmmDay.text = $"{d.Year}년 {d.Month}월 {d.Day}일 · {days[(int)d.DayOfWeek]}";
            rmmTime.text = ClockText();
            var film = rmmFilm?.Q(className: "rm-film-head");
            if (film != null && film.childCount > 1 && film[1] is Label t) t.text = rmmTime.text;

            bool show = currentPage == Page.Overview && modelMode && modelCity != null && modelCity.cam != null && root.panel != null;
            foreach (var (mark, zone) in rmmMarks)
            {
                if (!show || zone < 0) { mark.style.display = DisplayStyle.None; continue; }
                var key = KeyOf(zone);
                if (key == null) { mark.style.display = DisplayStyle.None; continue; }
                var world = modelCity.CentreOf(key) + Vector3.up * 30f;
                var vp = modelCity.cam.WorldToViewportPoint(world);
                if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) { mark.style.display = DisplayStyle.None; continue; }
                var at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, modelCity.cam);
                mark.style.display = DisplayStyle.Flex;
                mark.style.left = at.x - 11f; mark.style.top = at.y - 11f;
            }
        }

        // the model camera's rect: the table's hole on the room's overview, else the whole screen
        Rect RoomCameraRect()
        {
            if (!roomTrial || rmmScan == null || currentPage != Page.Overview)
                return new Rect(0, 0, 1, 1);
            var r = rmmScan.worldBound; var all = root.worldBound;
            if (float.IsNaN(r.width) || r.width <= 0f || all.width <= 0f)
                return new Rect(0, 0, 1, 1);
            return new Rect((r.x - all.x) / all.width, 1f - (r.yMax - all.y) / all.height, r.width / all.width, r.height / all.height);
        }
    }

    // A charter reading as a needle on a half dial: the track green above this year's line and red below it, a tick at the line,
    // the needle at the value (main.html's dials).
    public class NeedleDial : VisualElement
    {
        float value, line; bool ok = true;
        public NeedleDial() { pickingMode = PickingMode.Ignore; generateVisualContent += Draw; }
        public void Set(float v, float threshold, bool met) { value = Mathf.Clamp01(v); line = Mathf.Clamp01(threshold); ok = met; MarkDirtyRepaint(); }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 0f) return;
            var p = ctx.painter2D;
            var c = new Vector2(r.width / 2f, r.height - 6f);
            float rad = Mathf.Min(r.width / 2f - 6f, r.height - 10f);
            // angles in Painter2D degrees: 180 (left) to 360 (right) across the top
            float A(float t) => 180f + 180f * t;
            p.lineWidth = 7f; p.lineCap = LineCap.Butt;
            p.strokeColor = new Color32(58, 51, 40, 255);
            p.BeginPath(); p.Arc(c, rad, A(0f), A(1f)); p.Stroke();
            p.strokeColor = new Color(240 / 255f, 122 / 255f, 94 / 255f, 0.4f);
            p.BeginPath(); p.Arc(c, rad, A(0f), A(line)); p.Stroke();
            p.strokeColor = new Color(143 / 255f, 217 / 255f, 168 / 255f, 0.45f);
            p.BeginPath(); p.Arc(c, rad, A(line), A(1f)); p.Stroke();
            Vector2 Dir(float t) { float a = A(t) * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
            p.strokeColor = new Color32(241, 232, 210, 255); p.lineWidth = 2f;
            p.BeginPath(); p.MoveTo(c + Dir(line) * (rad - 6f)); p.LineTo(c + Dir(line) * (rad + 6f)); p.Stroke();
            p.strokeColor = ok ? new Color32(255, 196, 107, 255) : new Color32(240, 122, 94, 255);
            p.lineWidth = 2.5f; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(c); p.LineTo(c + Dir(value) * (rad - 2f)); p.Stroke();
            p.fillColor = new Color32(201, 168, 106, 255);
            p.BeginPath(); p.Arc(c, 4f, 0f, 360f); p.Fill();
        }
    }
}

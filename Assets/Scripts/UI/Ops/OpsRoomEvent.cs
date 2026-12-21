using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // Control-room event window (trial, 2026-12-21; mock-up Tools/Art/proto/room/event.html, docs/Dialog.md). The room goes dark
    // under a red alarm light; the event arrives as a teleprinter report (원인 · 계기 · 지구 · 주동 from PendingCause, the speaker's
    // photo); LEVIATHAN's reading sheet (film) is taped beside it, its numbered rows matching small number marks on the paper
    // (one sheet per screen, a warning is a red row); the answers are hard keys, each with its four-week charter forecast on film
    // and its "… 기준 최선" chips. Layout Resources/UI/RoomEvent.uxml, styles Resources/UI/Room.uss (rm-*), textures
    // Resources/UiKit4 (python Tools/Art/room_ui.py). The answer buttons keep the tutorial's names (tut-event-<i>) and call
    // Choose like the old window; the result window is still the old one. Switch: roomEventTrial on OpsScreen.
    public partial class OpsScreen
    {
        [SerializeField] bool roomEventTrial = true;

        bool ShowRoomEvent(EventDef def)
        {
            var tree = Resources.Load<VisualTreeAsset>("UI/RoomEvent");
            var sheet = Resources.Load<StyleSheet>("UI/Room");
            if (tree == null || sheet == null)
                return false;
            if (!root.styleSheets.Contains(sheet))
                root.styleSheets.Add(sheet);

            overlay.Clear();
            overlay.style.display = DisplayStyle.Flex;
            overlayOpen = true;
            tree.CloneTree(overlay);
            var room = overlay.Q("room-event");
            // the clone's template container must fill the overlay too, or the room's absolute fill collapses
            var holder = room.parent;
            if (holder != overlay)
            {
                holder.style.position = Position.Absolute;
                holder.style.left = holder.style.top = holder.style.right = holder.style.bottom = 0;
            }

            var speaker = Residents.Get(def.Speaker);
            int zone = session.PendingZone;
            bool urgent = def.Kind == EventKind.Crowd || zone >= 0;
            room.Q<Label>("badge").text = urgent ? "긴급 사건" : "사건 보고";

            // the clock on the teleprinter's header
            var d = session.Date;
            float h = Mathf.Clamp01(dayClock / DaySeconds) * 24f;
            room.Q<Label>("kind").text = $"{(urgent ? "긴급 · " : "")}{OpsEvents.KindName(def.Kind)}";
            room.Q<Label>("tx").text = $"TX {d.Year}-{d.Month:00}-{d.Day:00} {(int)h:00}:{(int)(h % 1 * 60):00}";
            room.Q<Label>("film-time").text = $"{(int)h:00}:{(int)(h % 1 * 60):00}";
            room.Q<Label>("title").text = def.Title;
            room.Q<Label>("text").text = def.Text;

            // left: the camera on the place, and how to read the forecasts
            var art = PixelArt.Load(EventArt(def.Kind));
            if (art != null)
                room.Q("feed").style.backgroundImage = new StyleBackground(art);
            room.Q<Label>("cam").text = zone >= 0 ? $"● CAM · {Society.Zones[zone].Name} · LIVE" : $"● {OpsEvents.KindName(def.Kind)} · 기록 영상";
            var caption = room.Q<Label>("feed-caption");
            caption.text = zone >= 0 ? $"{Society.Zones[zone].Name}의 긴장도가 {session.ZoneTension[zone]:0}에 이르렀고, 오늘 사람들이 모였습니다." : "";
            caption.style.display = caption.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            room.Q<Label>("hint-title").text = $"예측은 {OpsTuning.ImpactWeeks}주 뒤의 헌장 지표입니다";
            room.Q<Label>("hint").text = "같은 대응도 결과가 범위 안에서 달라집니다. 통제는 범위가 좁고, 유도와 수용은 넓습니다. 고른 뒤에는 예측과 실제 결과를 나란히 보여 줍니다.";

            // LEVIATHAN's reading sheet: the district, its neighbours, the speaker's stance over the last weeks
            var rows = room.Q("film-rows");
            int mark = 0, zoneMark = 0, photoMark = 0;
            if (zone >= 0)
            {
                float t = session.ZoneTension[zone];
                int stage = session.TensionStage(zone);
                zoneMark = ++mark;
                FilmRow(rows, zoneMark, $"{Society.Zones[zone].Name} 긴장도", $"{t:0} · {Tension.StageNames[Math.Min(stage, Tension.StageNames.Length - 1)]}", stage >= 3);
                var near = Tension.Neighbors[zone].Where(session.ZoneOpen).OrderByDescending(z => session.ZoneTension[z]).Take(2).ToList();
                if (near.Count > 0)
                    FilmRow(rows, ++mark, "긴장이 번질 수 있는 이웃 지구",
                        string.Join(" · ", near.Select(z => $"{Society.Zones[z].Name.Replace(" 지구", "")} {session.ZoneTension[z]:0}")), t >= Tension.SpreadFrom);
            }
            if (speaker != null)
            {
                photoMark = ++mark;
                FilmRow(rows, photoMark, $"{speaker.Name}의 입장", StanceTrail(speaker.Id), session.Dominant(speaker.Id) == (int)Stance.Resistance);
            }
            if (mark == 0)
                FilmRow(rows, ++mark, "판독", $"이 사건의 대응은 {OpsTuning.ImpactWeeks}주 뒤 헌장 지표로 판독합니다", false);

            // the report's facts: PendingCause is "지구: … · 원인: … · 계기: … · 주동자: …" (or a forecast crisis's line)
            var facts = room.Q("facts");
            var pairs = CauseRows(session.PendingCause);
            if (pairs.Count == 0 && speaker != null)
                pairs.Add(("관련", $"{speaker.Name} · {speaker.Job}"));
            if (pairs.Count > 0)
            {
                var sec = Add(facts, "rm-sec");
                Text(sec, "경위", "rm-l rm-sec-label");
                Add(sec, "rm-sec-line");
                foreach (var (key, value) in pairs)
                {
                    var row = Add(facts, "rm-row");
                    Text(row, key, "rm-l rm-row-key");
                    Text(row, value, "rm-l rm-row-val");
                    if (key == "지구" && zoneMark > 0)
                        Text(row, zoneMark.ToString(), "rm-l rm-mk" + (session.TensionStage(zone) >= 3 ? " rm-mk--bad" : ""));
                }
            }

            var photo = room.Q("photo");
            if (speaker != null)
            {
                var face = PixelArt.Load($"Cast/{speaker.Id}_neutral");
                if (face != null)
                    room.Q("face").style.backgroundImage = new StyleBackground(face);
                room.Q<Label>("face-cap").text = speaker.Name;
                if (photoMark > 0)
                    Text(photo, photoMark.ToString(), "rm-l rm-mk rm-mk--photo");
            }
            else
                photo.style.display = DisplayStyle.None;

            // the answers: forecast ranges as charter readings, as the old window computes them
            eventBaseline = session.CharterAhead(new Delta(), OpsTuning.ImpactWeeks);
            eventCharter = def.Options.Select(o => session.EventCharterRange(o, eventBaseline)).ToList();
            var best = session.OptimalFor(def, eventCharter);
            var options = room.Q("options");
            for (int i = 0; i < def.Options.Count; i++)
            {
                int at = i;
                var option = def.Options[i];
                var key = new Button(() => Choose(at)) { name = "tut-event-" + i };   // the tutorial points at it
                key.AddToClassList("rm-key");
                Add(key, "rm-key-sel").pickingMode = PickingMode.Ignore;
                Text(key, OpsEvents.TagName(option.Tag), "rm-l rm-tag rm-tag--" + option.Tag.ToString().ToLowerInvariant());
                Text(key, option.Label, "rm-l rm-key-label");
                var (low, high) = eventCharter[i];
                var fc = Add(key, "rm-fc");
                var head = Add(fc, "rm-film-head");
                Text(head, $"LEVIATHAN · {OpsTuning.ImpactWeeks}주 뒤", "rm-l rm-film-k");
                int shown = 0;
                for (int k = 0; k < low.Length; k++)
                {
                    // shown to one decimal: a reading that rounds to zero at both ends is left out, equal ends show once
                    float lo = (float)Math.Round(low[k], 1), hi = (float)Math.Round(high[k], 1);
                    if (lo == 0f && hi == 0f)
                        continue;
                    var r = Add(fc, "rm-fc-row");
                    Text(r, ImpactName(k), "rm-l rm-fc-name");
                    float mid = (lo + hi) / 2f;
                    bool good = ImpactBetterUp(k) ? mid > 0 : mid < 0;
                    Text(r, lo == hi ? Signed0(lo) : $"{Signed0(lo)} ~ {Signed0(hi)}",
                        "rm-l rm-fc-val " + (good ? "rm-fc-val--good" : "rm-fc-val--bad"));
                    shown++;
                }
                if (shown == 0)
                    Text(fc, "모든 지표의 변화가 1 미만입니다", "rm-l rm-fc-none");
                var chips = Add(key, "rm-chips");
                foreach (var criterion in best[i])
                    Text(chips, criterion + " 기준 최선", "rm-l rm-chip");
                bool can = session.CanChoose(option, out var reason);
                Text(key, can ? (option.Energy > 0f ? $"행정력 {option.Energy:0} · 지금 {session.Energy:0}" : "행정력 들지 않음") : reason,
                    "rm-l rm-foot" + (can ? "" : " rm-foot--reason"));
                key.SetEnabled(can);
                options.Add(key);
            }

            // the alarm light breathes while the window is open (scheduled items stop with the element)
            var alarm = room.Q(className: "rm-alarm");
            alarm.schedule.Execute(() => alarm.ToggleInClassList("rm-alarm--dim")).Every(1200);
            return true;
        }

        static string Signed0(float v) => v == 0f ? "0" : Signed(v);

        void FilmRow(VisualElement parent, int number, string what, string value, bool bad)
        {
            var row = Add(parent, "rm-film-row" + (bad ? " rm-film-row--bad" : ""));
            Text(row, number.ToString(), "rm-l rm-mk" + (bad ? " rm-mk--bad" : ""));
            var body = Add(row, "rm-film-body");
            Text(body, what, "rm-l rm-film-what");
            Text(body, value, "rm-l rm-film-val");
        }

        // "관망 → 의심 → 저항": the resident's dominant stance over the last three changes, or the stance now
        string StanceTrail(string id)
        {
            var changes = session.StanceLog.Where(c => c.Id == id).ToList();
            if (changes.Count == 0)
                return OpsSession.StanceLabel(session.Dominant(id));
            var last = changes.Skip(Math.Max(0, changes.Count - 2)).ToList();
            var steps = new List<string> { OpsSession.StanceLabel(last[0].From) };
            steps.AddRange(last.Select(c => OpsSession.StanceLabel(c.To)));
            return string.Join(" → ", steps);
        }

        static List<(string key, string value)> CauseRows(string cause)
        {
            var list = new List<(string, string)>();
            if (string.IsNullOrEmpty(cause))
                return list;
            foreach (var part in cause.Split(new[] { " · " }, StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = part.IndexOf(": ", StringComparison.Ordinal);
                if (colon > 0)
                {
                    var key = part.Substring(0, colon);
                    list.Add((key == "주동자" ? "주동" : key, part.Substring(colon + 2)));
                }
                else if (list.Count > 0)
                    list[list.Count - 1] = (list[list.Count - 1].Item1, list[list.Count - 1].Item2 + " · " + part);
                else
                    list.Add(("구분", part));
            }
            return list;
        }
    }
}

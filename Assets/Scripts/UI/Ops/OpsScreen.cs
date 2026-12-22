using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;
using Index = Sector.Ops.Index;
using Random = UnityEngine.Random;

namespace Sector.UI
{
    // The operations game (era 1, 2071 pilot district). A top bar and a left menu stay on screen; each menu item is a
    // full page (OpsPages.cs), the city overview being the first (OpsHud.cs). Time runs in real time with pause and
    // speed and keeps running across pages; events (modal) and the monthly settlement stop it.
    [RequireComponent(typeof(UIDocument))]
    public partial class OpsScreen : MonoBehaviour
    {
        // Real seconds per in-game day at 1x.
        const float DaySeconds = 8f;
        static readonly int[] Speeds = { 1, 2, 4 };
        // A visible fixed resident speaks about this often (seconds).
        const float ChatterSeconds = 7f;

        [SerializeField] StyleSheet styleSheet;
        // 0 picks a new seed each run.
        [SerializeField] int seed;
        [Tooltip("오프닝 기록 보관소 그림: 켜면 반실사(archive_semi_<i>), 끄면 실사(archive_<i>). 플레이 중에 바꿔도 다음 자막부터 바뀝니다.")]
        [SerializeField] bool introArchiveSemi = true;

        OpsSession session;
        Sfx sfx;
        VisualElement root;
        VisualElement overlay;
        bool overlayOpen;
        bool paused = true;
        int speed = 1;
        float dayClock;
        float chatter = ChatterSeconds;
        bool endShown;


        void OnEnable()
        {
            sfx = GetComponent<Sfx>();
            if (sfx == null)
                sfx = gameObject.AddComponent<Sfx>();
            // In the editor an asset refresh during play (saving the dynamic font assets, a USS edit) rebuilds the
            // document and calls OnEnable again with the game still running: rebuild the UI and carry on where it was.
            bool reload = session != null;
            var wasCinema = cinema;
            float wasT = cineT;
            bool wasPaused = paused, wasReplay = introReplay;
            modelMode = false;   // the new UI starts on the painting; SetModelMode(true) must switch it again
            viewTabs.Clear();
            vignetteEl = null;
            // the new document has no modal or tour: a flag left from the old one would block every window
            overlayOpen = false;
            tour = null;
            tutLayer = null;   // a running tutorial builds its layer again on the next frame (TickTutorial)
            root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            if (styleSheet != null)
                root.styleSheets.Add(styleSheet);
            root.AddToClassList("ops");
            Build();
            BuildCinema();

            if (reload)
            {
                cinema = cine != null ? wasCinema : Cinema.None;
                Begin(session);
                if (settle != null)
                {
                    // the trial was running: put its screen back over the new document
                    if (mainHud != null) mainHud.style.display = DisplayStyle.None;
                    BuildSettleUi();
                    RefreshSettle();
                    return;
                }
                if (cinema == Cinema.Title)
                    ShowTitle();
                else if (cinema == Cinema.Intro)
                {
                    PlayIntro(wasReplay);
                    cineT = wasT;
                }
                else
                    paused = wasPaused;
                return;
            }

            // the game opens on the title screen (OpsIntro.cs); a new game plays the opening from there
            int latest = OpsSaveStore.Latest();
            var saved = latest != 0 ? OpsSaveStore.Load(latest) : null;
            OpsSaveStore.Current = saved != null ? latest : Math.Max(1, OpsSaveStore.FirstEmpty());
            if (cine != null)
                cinema = Cinema.Title;
            if (saved != null)
            {
                shownAct = saved.Year;
                Begin(saved);
            }
            else
                Begin(new OpsSession(seed == 0 ? 0UL : (ulong)seed));
            if (cine != null)
                ShowTitle();
            else if (saved == null)
                ShowIntro();
        }

        void Begin(OpsSession next)
        {
            if (session != null)
            {
                session.Logged -= OnLogged;
                session.GoalFinished -= OnGoalFinished;
                session.TalkOverheard -= OnTalkOverheard;
                session.AnomalySpotted -= OnAnomalySpotted;
                session.CrisisWarned -= OnCrisisWarned;
                session.Completed -= OnBuildingDone;
                session.ZoneLostEvent -= OnZoneLost;
            }
            session = next;
            session.Logged += OnLogged;
            session.GoalFinished += OnGoalFinished;
            session.TalkOverheard += OnTalkOverheard;
            session.AnomalySpotted += OnAnomalySpotted;
            session.CrisisWarned += OnCrisisWarned;
            session.Completed += OnBuildingDone;
            session.ZoneLostEvent += OnZoneLost;
            endShown = false;
            paused = true;
            dayClock = 0f;
            logList.Clear();
            foreach (var line in session.Log.Skip(Math.Max(0, session.Log.Count - 40)))
                AddLogLine(line);
            lastReport = null;
            shownReport = null;
            Refresh();
            GoTo(Page.Overview);
            if (cinema != Cinema.None)
                return;   // the title or the opening is up; Update shows what waits once it closes
            if (session.PendingEvent != null)
                ShowEvent();
            else if (session.Report != null)
                ShowReport();
            else if (session.IsOver)
                ShowEnd();
            else if (session.HearingPending)
                ShowHearing();
            else if (session.RecallPending)
                ShowRecall();
        }


        // ------------------------------------------------------------------ time

        void Update()
        {
            if (session == null)
                return;
            if (settle != null)
            {
                TickSettle();   // the trial (OpsSettle.cs) owns the screen; the game waits behind it
                return;
            }
            sim.SetTime(dayClock / DaySeconds);
            TickDistrictKeys();
            TickMainHud();
            TickModelView();
            if (cinema != Cinema.None)
            {
                TickCinema();
                return;
            }
            TickTutorial();
            if (session.IsOver)
            {
                if (!endShown && !overlayOpen)
                    ShowEnd();
                return;
            }
            if (!overlayOpen)
                TickWatch(Time.deltaTime);
            // Something still waits for an answer: show it again.
            if (!overlayOpen && session.PendingEvent != null)
                ShowEvent();
            else if (!overlayOpen && session.PendingScene != null)
                ShowScene();
            else if (!overlayOpen && session.Report != null && shownReport != session.Report)
                ShowReport();
            else if (!overlayOpen && session.Report == null && session.HearingPending)
                ShowHearing();
            else if (!overlayOpen && session.Report == null && session.RecallPending)
                ShowRecall();
            ShowGoalScreens();
            if (paused || overlayOpen)
                return;
            // Time stands still while the monthly report waits; its sound and save happened once when it arrived.
            if (session.Report != null)
                return;

            chatter -= Time.deltaTime;
            if (chatter <= 0f)
            {
                chatter = ChatterSeconds + Random.Range(-2f, 3f);
                Chatter();
            }

            dayClock += Time.deltaTime * speed;
            while (dayClock >= DaySeconds)
            {
                dayClock -= DaySeconds;
                session.AdvanceDay();
                OnDayPassed();
                Refresh();
                if (DistrictOpen)
                    RefreshDistrict();
                if (session.Day % 7 == 0)
                    RefreshPage();
                if (session.PendingEvent != null)
                {
                    sfx.Play(Cue.Alert);
                    var fired = OpsEvents.Get(session.PendingEvent);
                    if (fired != null)
                        RippleForEvent(fired);
                    ShowEvent();
                    break;
                }
                if (session.PendingScene != null)
                {
                    sfx.Play(Cue.Alert);
                    ShowScene();
                    break;
                }
                if (session.Report != null)
                {
                    RippleAll(Palette.Cyan);
                    OpsSaveStore.Save(session);
                    sfx.Play(Cue.Settle);
                    Stamp("월간 결산", $"{session.Report.Month:yyyy년 M월}", session.Report.Grade);
                    ShowReport();
                    break;
                }
                if (session.IsOver)
                    break;
            }
        }

        void TogglePause()
        {
            if (session.IsOver)
                return;
            paused = !paused;
            if (!paused)
                FinishSettlement();
            sfx.Play(Cue.Click);
            RefreshTime();
        }

        void SetSpeed(int s)
        {
            speed = s;
            paused = false;
            FinishSettlement();
            sfx.Play(Cue.Click);
            RefreshTime();
        }

        // Starting time while the monthly report still waits (e.g. after adjusting policies from the report)
        // closes the report: the settlement is done and the month begins.
        void FinishSettlement()
        {
            if (session.Report == null)
                return;
            session.CloseReport();
            Toast("결산을 마치고 운영을 재개합니다.");
            Refresh();
            RefreshPage();
        }

        void RefreshTime()
        {
            pauseButton.text = paused ? "▶" : "||";
            pauseButton.EnableInClassList("ops-time-button--on", paused);
            for (int i = 0; i < Speeds.Length; i++)
                speedButtons[i].EnableInClassList("ops-time-button--on", !paused && speed == Speeds[i]);
            RefreshMainHudControls();
        }

        void Chatter()
        {
            var visible = sim.VisibleCast.ToList();
            for (int tries = 0; tries < visible.Count; tries++)
            {
                var id = visible[Random.Range(0, visible.Count)];
                var line = session.Line(Residents.Get(id));
                if (line != null && sim.Say(id, line))
                    return;
            }
        }


        // ------------------------------------------------------------------ overlays

        VisualElement OpenOverlay(string title, string extraClass = null, bool closable = true, Action onClose = null)
        {
            overlay.Clear();
            overlay.style.display = DisplayStyle.Flex;
            overlayOpen = true;
            var panel = Add(overlay, "ops-modal");
            if (extraClass != null)
                panel.AddToClassList(extraClass);

            var head = Add(panel, "ops-modal-head");
            Text(head, title, "ops-modal-title");
            if (closable)
                MakeButton(head, "닫기", () =>
                {
                    CloseOverlay();
                    onClose?.Invoke();
                }, "ops-small");
            var body = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            body.AddToClassList("ops-modal-body");
            panel.Add(body);
            return body.contentContainer;
        }

        void CloseOverlay()
        {
            overlay.Clear();
            overlay.style.display = DisplayStyle.None;
            overlayOpen = false;
            if (fileOpen)   // the control room's observation file held time (OpsRoomPages.cs)
            {
                fileOpen = false;
                paused = fileWasPaused;
                RefreshTime();
            }
            Refresh();
        }

        void Toast(string text)
        {
            toast.text = text;
            toast.style.display = DisplayStyle.Flex;
            toast.schedule.Execute(() => toast.style.display = DisplayStyle.None).StartingIn(2600);
        }

        // ----- events

        void ShowEvent()
        {
            var def = OpsEvents.Get(session.PendingEvent);
            if (def == null)
                return;
            if (roomTrial && ShowRoomEvent(def))   // the control-room trial (OpsRoomEvent.cs)
                return;
            var body = OpenOverlay($"{OpsEvents.KindName(def.Kind)} · {def.Title}", "ops-modal--event", closable: false);
            var art = PixelArt.Load(EventArt(def.Kind));
            if (art != null)
                Add(body, "event-art").style.backgroundImage = new StyleBackground(art);
            // Where it came from: the spark's cause and trigger, or the forecast crisis and how ready the city was.
            if (!string.IsNullOrEmpty(session.PendingCause))
                Text(body, session.PendingCause, "event-cause");
            var row = Add(body, "ops-profile");
            var speaker = Residents.Get(def.Speaker);
            if (speaker != null)
            {
                var portrait = new CastPortrait(speaker.Id, tall: true) { Expression = MoodFace(speaker) };
                portrait.AddToClassList("ops-profile-face");
                row.Add(portrait);
            }
            else
            {
                var emblem = new AiEmblem();
                emblem.AddToClassList("ops-profile-face");
                row.Add(emblem);
            }
            var text = Add(row, "ops-profile-text");
            if (speaker != null)
                Text(text, $"{speaker.Name} · {speaker.Job}", "ops-note");
            Text(text, def.Text, "ops-para");
            var options = Add(body, "ops-options");
            // every option is best under some criterion (GDD '선택의 원칙'); its effect is a forecast range, shown as the
            // charter indicators ImpactWeeks ahead (the hidden index values are what the answer moves)
            eventBaseline = session.CharterAhead(new Delta(), OpsTuning.ImpactWeeks);
            eventCharter = def.Options.Select(o => session.EventCharterRange(o, eventBaseline)).ToList();
            var best = session.OptimalFor(def, eventCharter);
            for (int i = 0; i < def.Options.Count; i++)
            {
                int at = i;
                var option = def.Options[i];
                var button = new Button(() => Choose(at)) { name = "tut-event-" + i };   // the tutorial points at it
                button.AddToClassList("ops-option");
                button.AddToClassList("ops-option--" + option.Tag.ToString().ToLowerInvariant());
                var head = Add(button, "ops-option-head");
                Text(head, $"[{OpsEvents.TagName(option.Tag)}]", "ops-tag");
                Text(head, option.Label, "ops-option-label");
                var chips = Add(button, "ops-best");
                foreach (var criterion in best[i])
                    Text(chips, criterion + " 기준 최선", "ops-best-chip");
                var (low, high) = eventCharter[i];
                var foot = ImpactFoot(ImpactRangeText(low, high));
                if (option.Energy > 0f)
                    foot += $" · 행정력 {option.Energy:0}";
                bool can = session.CanChoose(option, out var reason);
                Text(button, can ? foot : reason, can ? "ops-card-foot" : "ops-reason");
                button.SetEnabled(can);
                options.Add(button);
            }
        }

        void Choose(int option)
        {
            var title = OpsEvents.Get(session.PendingEvent)?.Title ?? "";
            // the city before the answer, to read what the answer actually did as charter indicators
            var before = OpsSession.Load(session.Save());
            var range = eventCharter != null && option < eventCharter.Count ? eventCharter[option] : ((float[])null, (float[])null);
            int zone = session.PendingZone;
            float zoneBefore = zone >= 0 ? session.ZoneTension[zone] : 0f;
            var result = session.Resolve(option);
            if (result == null)
            {
                sfx.Play(Cue.Deny);
                return;
            }
            sfx.Play(Cue.Choose);
            if (roomTrial)
            {
                var last = session.LastOutcome;
                var actual = last != null && before != null && range.Item1 != null ? before.CharterImpact(last.Actual, OpsTuning.ImpactWeeks, eventBaseline) : null;
                if (ShowRoomOutcome(title, result, last, range.Item1, range.Item2, actual, zoneBefore, zone))
                {
                    Refresh();
                    return;
                }
            }
            var body = OpenOverlay(title, "ops-modal--narrow", closable: false);
            Text(body, result, "ops-para");
            var outcome = session.LastOutcome;
            if (outcome != null && before != null && range.Item1 != null)
                ShowOutcome(body, outcome, range.Item1, range.Item2, before.CharterImpact(outcome.Actual, OpsTuning.ImpactWeeks, eventBaseline));
            var row = Add(body, "ops-row");
            MakeButton(row, "확인", () =>
            {
                CloseOverlay();
                if (session.IsOver)
                    ShowEnd();
            }, "ops-primary").name = "tut-ok";
            Refresh();
        }


        // The open event's charter forecast: the city played ahead without an answer, and each option's range.
        [NonSerialized] float[] eventBaseline;
        [NonSerialized] List<(float[] low, float[] high)> eventCharter;

        // What an answer's forecast lists: the five charter indicators, then real autonomy (the reading only the AI sees).
        static string ImpactName(int i) => i < CharterInfo.Count ? CharterInfo.Name((Charter)i) : "자율성(실질)";
        static bool ImpactBetterUp(int i) => i < CharterInfo.Count || HigherIsBetter(Index.AutonomyReal);

        // "사회 안정 +0.4~+0.9, 생활 복지 -0.2~-0.1": each indicator the answer moves, as its forecast range
        static string ImpactRangeText(float[] low, float[] high)
        {
            var parts = new List<string>();
            for (int i = 0; i < low.Length; i++)
            {
                if (Math.Abs(low[i]) < 0.05f && Math.Abs(high[i]) < 0.05f)
                    continue;
                parts.Add(high[i] - low[i] < 0.05f ? $"{ImpactName(i)} {Signed(low[i])}" : $"{ImpactName(i)} {Signed(low[i])}~{Signed(high[i])}");
            }
            return string.Join(", ", parts);
        }

        static string ImpactText(float[] d) => ImpactRangeText(d, d);

        static string ImpactFoot(string text) => text.Length > 0
            ? $"{OpsTuning.ImpactWeeks}주 뒤 예상 · {text}"
            : $"{OpsTuning.ImpactWeeks}주 뒤 예상 · 모든 지표의 변화가 1 미만";

        // Forecast against what happened, indicator by indicator, and what the model learns from the gap.
        void ShowOutcome(VisualElement body, EventOutcome outcome, float[] low, float[] high, float[] actualFx)
        {
            var box = Add(body, "outcome");
            Text(box, $"예측과 실제 · {OpsTuning.ImpactWeeks}주 뒤 지표", "outcome-title");
            for (int i = 0; i < low.Length; i++)
            {
                float a = low[i], b = high[i], v = actualFx[i];
                if (Math.Abs(a) < 0.05f && Math.Abs(b) < 0.05f && Math.Abs(v) < 0.05f)
                    continue;
                var row = Add(box, "outcome-row");
                Text(row, ImpactName(i), "outcome-name");
                Text(row, $"예측 {Signed(a)} ~ {Signed(b)}", "outcome-range num");
                var actual = Text(row, $"실제 {Signed(v)}", "outcome-actual num");
                // where it landed in the range, coloured by whether that end is the better one for this indicator
                float t = b - a > 0.001f ? (v - a) / (b - a) : 0.5f;
                bool better = ImpactBetterUp(i) ? t > 0.6f : t < 0.4f;
                bool worse = ImpactBetterUp(i) ? t < 0.4f : t > 0.6f;
                if (better) actual.AddToClassList("tone-good");
                if (worse) actual.AddToClassList("tone--warn");
            }
            string who = outcome.Who != null ? Society.Get(outcome.Who.Value).Name + " 집단" : "주민";
            string note = outcome.Surprise > 0.35f ? $"{who}의 반응이 예측보다 좋았습니다. 주민이 받아들이는 정도를 낮게 예측했으므로 예측 모델을 고칩니다."
                : outcome.Surprise < -0.35f ? $"{who}의 반응이 예측보다 나빴습니다. 주민의 반발을 낮게 예측했으므로 예측 모델을 고칩니다."
                : "결과가 예측 범위 가운데에 들어왔습니다. 예측 모델을 그대로 둡니다.";
            Text(box, note, "outcome-note");
        }

        // ----- end: OpsEndUi.cs

        // ----- save / reset

        void ManualSave()
        {
            Toast(OpsSaveStore.Save(session) ? $"칸 {OpsSaveStore.Current}에 저장했습니다." : "저장하지 못했습니다.");
            sfx.Play(Cue.Click);
        }

        void ConfirmReset()
        {
            bool wasPaused = paused;
            paused = true;
            var body = OpenOverlay("초기화", "ops-modal--narrow", onClose: () => paused = wasPaused);
            Text(body, $"칸 {OpsSaveStore.Current}에 저장된 지금의 운영을 지우고, 같은 칸에서 2071년 1월 1일부터 새로 시작합니다. 되돌릴 수 없습니다.", "ops-para");
            var row = Add(body, "ops-row");
            MakeButton(row, "취소", () =>
            {
                paused = wasPaused;
                CloseOverlay();
            }, "ops-small");
            MakeButton(row, "처음부터 다시", Reset, "ops-primary");
        }

        void Reset()
        {
            StopTutorial();
            CloseOverlay();
            shownAct = 0;
            Begin(new OpsSession(seed == 0 ? 0UL : (ulong)seed));
            OpsSaveStore.Save(session);
            AskGuidance(false);
        }

        // ------------------------------------------------------------------ helpers

        static VisualElement Add(VisualElement parent, string classes)
        {
            var element = new VisualElement();
            foreach (var c in classes.Split(' '))
                element.AddToClassList(c);
            parent?.Add(element);
            return element;
        }

        static Label Text(VisualElement parent, string text, string classes)
        {
            var label = new Label(text);
            foreach (var c in classes.Split(' '))
                label.AddToClassList(c);
            parent?.Add(label);
            return label;
        }

        Button MakeButton(VisualElement parent, string text, Action onClick, string classes)
        {
            var button = new Button(onClick) { text = text };
            foreach (var c in classes.Split(' '))
                button.AddToClassList(c);
            parent?.Add(button);
            return button;
        }
    }
}

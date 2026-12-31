using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The title screen and the opening (2026-12-09, after Tools/Mockups/03_title/hud2_opening.html). The game opens on the title
    // over the slowly turning city model. A new game plays the opening: LEVIATHAN boots, opens its eye, reads the
    // World Union's records (the war on a map of trade routes, the assembly's vote), scans the city (the model dives in
    // from the sky, district locks), recognises the arriving residents and takes the overseer's call, whose answer
    // leads to the briefing or straight into the game. One clock (cineT) drives everything; layout Intro.uxml, styles
    // Intro.uss. Time in the game stands still meanwhile.
    public partial class OpsScreen
    {
        enum Cinema { None, Title, Intro }

        [NonSerialized] Cinema cinema;
        [NonSerialized] float cineT;
        [NonSerialized] float cineSubDone = -1f;
        [NonSerialized] float typedFrom = -1f;   // the subtitle being typed and how many of its characters made a sound
        [NonSerialized] int typedCount, typedLetters;   // the start time of the subtitle a click finished typing
        [NonSerialized] bool introReplay, introWasPaused, introDived, introRang;
        [NonSerialized] int introWho = -1, archiveShown = -1;
        VisualElement cine, cineTitle, cineIntro, cineDark, cineFlash, cineMap, cineVote, cineSweep, cineLocks, cineSub, cineAnswer, cineRinging, cineRingDot, cineStrip;
        Label cineSubWho, cineSubLine, cineMode, cineClock, cineYear, cineYearCap, cineBuilt, cinePop;
        readonly List<(VisualElement el, float at, Cue? cue)> cineCues = new List<(VisualElement, float, Cue?)>();
        readonly HashSet<VisualElement> cineFired = new HashSet<VisualElement>();
        readonly List<(VisualElement el, int zone, float at)> cineLocksList = new List<(VisualElement, int, float)>();

        // the war archive (seven lines) runs to RecoverAt, the recovery record to VoteAt, the vote to HobbesAt, Hobbes
        // to CityAt; each subtitle lasts about 1.6 s + 0.075 s a character (2026-12-10, the longer story)
        const float RecoverAt = 81.8f, VoteAt = RecoverAt + 38.9f, HobbesAt = VoteAt + 27.6f, CityAt = HobbesAt + 19.9f,
            GateAt = CityAt + 15.7f, CallAt = GateAt + 24.5f;
        const float LastLineAt = CallAt + 19.5f;   // the overseer's last line; a skip during the call jumps here
        const float BootDoneAt = 5f, EyeAt = 6f;   // '준비 완료' shows, the eye opens
        const float MapAt = 30.2f;   // the map's own clock: trade routes break in the third line, strikes from the fifth

        static readonly (string name, float from, float to)[] CineScenes =
        {
            ("s-boot", 0f, 6.5f), ("s-eye", 6f, 9.4f), ("s-archive", 9.4f, RecoverAt), ("s-recover", RecoverAt, VoteAt),
            ("s-vote", VoteAt, HobbesAt), ("s-hobbes", HobbesAt, CityAt),
            ("s-city", CityAt, GateAt), ("s-gate", GateAt, CallAt), ("s-call", CallAt, 1e9f),
        };

        // sounds in the opening (2026-12-24, the user's call): text makes them (the boot log lines, the subtitles typed one
        // character at a time, see TypeTick) and the vote's stamp; the screen's own effects are silent
        static readonly (string name, float at, Cue? cue)[] CineCueTimes =
        {
            ("boot0", .2f, Cue.Type), ("boot1", .6f, Cue.Type), ("boot2", 1f, Cue.Type), ("boot3", 1.5f, Cue.Type),
            ("boot4", 2.2f, Cue.Type), ("boot-bar", 2.3f, null), ("boot5", 5f, null),
            ("ring0", 6f, null), ("ring1", 6.2f, null), ("ring2", 6.4f, null), ("eye-orb", 6.3f, null), ("eye-name", 6.9f, null),
            ("feed0", 10.6f, null), ("feed1", 21.5f, null), ("feed2", 31.8f, null), ("feed3", 42.5f, null),
            ("feed4", 50.7f, null), ("feed5", 61.6f, null), ("feed6", 69.6f, null),
            ("rec0", RecoverAt + 10f, null), ("rec1", RecoverAt + 10.4f, null), ("rec2", RecoverAt + 22.2f, null),
            ("rec3", RecoverAt + 22.6f, null), ("rec4", RecoverAt + 29.2f, null),
            ("stamp", VoteAt + 20.3f, Cue.Settle), ("hob-quote", HobbesAt + 4.2f, null), ("hob-en", HobbesAt + 5.6f, null),
            ("built-box", CityAt + 7.7f, null),
            ("feedwin", CallAt + 2.4f, null), ("att0", CallAt + 17.1f, null), ("att1", CallAt + 17.4f, null),
        };

        // from, to, who speaks ("" for narration), line. The war follows the user's chain (2026-12-10): production collapses, food and
        // energy become strategic, trade breaks, the world splits in two camps, fights over routes, a world war. The
        // recovery shows why an AI that uses power is still worth it; then the new society, the vote and Hobbes.
        // The first seven lines are the archive (ArchiveYears follows them). The numbers are set dressing.
        static readonly (float from, float to, string who, string line)[] CineSubs =
        {
            (10f, 20.5f, "", "2050년대 초, 기후 변화로 인해 식량과 에너지의 생산 기반이 무너지기 시작했습니다. 곡창 지대에서는 가뭄과 홍수로 인해 해마다 수확량이 줄었고, 발전소는 냉각수와 연료가 모자라 가동을 멈추는 날이 늘었습니다."),
            (20.9f, 30.8f, "", "식량과 에너지는 더 이상 시장에서 자유롭게 사고파는 상품이 아니었습니다. 그러자 각 국가들은 식량과 에너지를 비축하고 수출을 통제했으며, 이들을 다른 국가를 압박하는 수단으로 사용하기 시작했습니다."),
            (31.2f, 41.5f, "", "2059년 3월, 곡물을 수출하던 국가 열한 곳이 곡물 수출을 중단했습니다. 연료와 광물을 수출하던 국가들도 이에 맞서 수출을 막았고, 수십 년 동안 유지되던 국제 무역 질서는 불과 몇 달 만에 무너졌습니다."),
            (41.9f, 49.7f, "", "세계는 자원을 가진 나라들과 갖지 못한 나라들의 두 진영으로 갈라졌습니다. 어느 진영에도 속하지 않고 중립을 지킬 수 있는 나라는 거의 없었습니다."),
            (50.1f, 60.6f, "", "2059년 8월, 연료를 실어 나르는 해상 수송로를 두고 두 진영 사이에 첫 교전이 벌어졌습니다. 그 뒤로 분쟁은 걷잡을 수 없이 커져 항구와 해협, 송유관 근방에서도 자원을 쟁취하기 위한 전쟁이 시작되었습니다."),
            (61f, 68.6f, "", "양쪽 진영의 동맹국들이 차례로 참전하면서, 지역 분쟁은 세계대전으로 확대되었습니다. 2063년에는 전쟁에 참여한 나라가 31개국에 이르렀습니다."),
            (69f, RecoverAt, "", "전쟁은 10년 가까이 이어졌고, 두 진영은 2069년 4월이 되어서야 휴전 협정을 맺었습니다. 세계인들은 이러한 전쟁이 다시는 일어나지 않기를 원했습니다. 그리하여 그들은 기존의 UN을 대체할 더욱 강력한 연합체를 만들고자 하였고, 그 결과로 세계연합이 탄생했습니다."),
            (RecoverAt + 0.4f, RecoverAt + 9.6f, "", "휴전 이후에도 자원은 여전히 모자랐습니다. 세계연합은 전쟁으로 무너진 도시들의 식량 배급과 전력망 운영, 복구 공사 일정 관리를 빠르고 적확하게 진행하고자 이를 AI에게 맡겼습니다."),
            (RecoverAt + 10f, RecoverAt + 21.8f, "", "AI는 자원이 남는 곳과 모자란 곳을 실시간으로 파악해서 연결했고, 식량과 전력 등의 배급을 최적화하여 낭비되던 자원을 줄였습니다. 그로 인해 AI가 관리를 담당한 지역에서는 같은 양의 자원으로 더 많은 사람들에게 혜택을 제공할 수 있었습니다."),
            (RecoverAt + 22.2f, RecoverAt + 28.8f, "", "전쟁이 끝난 이듬해인 2070년, AI가 가동에 쓴 에너지의 열 배에 달하는 에너지를 절약했다는 사실이 확인되었습니다."),
            (RecoverAt + 29.2f, VoteAt, "", "휴전 협정서 작성과 양 진영에 대한 감시에서도 AI는 뛰어난 성능을 보였습니다. AI는 별다른 편향 없이 이성적인 관점에서 행동했고, 이는 사태를 중립적으로 해결하는 데 큰 도움이 되었습니다."),
            (VoteAt + 0.4f, VoteAt + 4f, "", "전쟁이 끝난 뒤, 인류는 새로운 사회를 꿈꾸었습니다."),
            (VoteAt + 4.4f, VoteAt + 9.4f, "", "서로에 대한 불신과 불평등, 갈등에서 벗어나 모두가 더 나은 삶을 누리는 사회였습니다."),
            (VoteAt + 9.8f, VoteAt + 19.9f, "", "세계연합은 그 가능성을 인간이 아닌 AI에게서 찾았습니다. 방대한 지식과 연산 능력을 갖추고 사적인 욕망에 얽매이지 않는 존재라면, 인류가 오랫동안 풀지 못한 문제에 새로운 답을 내놓을 수 있으리라 기대했습니다."),
            (VoteAt + 20.3f, HobbesAt, "", "그 일환으로 세계연합은 작은 도시 하나의 운영을 AI에게 맡겨 보기로 하였습니다. 그렇게, 한 도시의 통치권이 AI에게 위임되었습니다."),
            (HobbesAt + 0.4f, HobbesAt + 3.8f, "", "토머스 홉스는 『리바이어던』에 이렇게 썼습니다."),
            (HobbesAt + 14.6f, CityAt, "", "만인의 만인에 대한 투쟁 상태를 막기 위한 존재, 리바이어던. 새로운 통치자의 탄생이었습니다."),
            (CityAt + 1.4f, CityAt + 7.3f, "", "이 도시의 이름은 섹터 알파입니다. 세계연합은 AI의 가능성을 검증하고자 이 도시를 세웠습니다."),
            (CityAt + 7.7f, GateAt, "", "하지만 계획한 부지 가운데 지금까지 건물이 들어선 부지는 {built}뿐입니다. 나머지 부지에서는 주민들이 입주해서 사는 동안에도 2075년까지 공사가 계속됩니다."),
            (GateAt + 1.4f, GateAt + 8.8f, "", "이 도시에 입주하는 주민은 약 {pop}입니다. 세계연합은 도시를 짓고 운영할 기술자와 노동자, 그리고 그 가족들을 골라서 초청했습니다."),
            (GateAt + 9.2f, GateAt + 17.4f, "", "그들은 도시의 일원으로서 도시 발전을 위해 노력합니다. 그러나 정책과 도시 운영이 만족스럽지 않을 경우, 때때로 다양한 방식으로 자신들의 의견을 표출합니다."),
            (GateAt + 17.8f, CallAt, "", "당신은 이 도시의 운영 주체인 AI로서 이들을 만족시키기 위해 노력해야 합니다. 당신만의 방법으로 그들을 만족시키십시오."),
            (CallAt + 2.6f, CallAt + 9.2f, "윤재희", "리바이어던, 들립니까? 세계연합에서 파견한 감독관 윤재희입니다. 오늘부터 5년 동안 이 도시의 운영을 당신에게 맡깁니다."),
            (CallAt + 9.6f, CallAt + 19.1f, "윤재희", "세계연합은 해마다 연말에 운영 헌장의 기준표에 따라 그해의 운영 결과를 평가하고, 그 결과에 따라 당신의 권한을 늘리거나 줄입니다. 운영 계약서와 2071년 기준표를 지금 보내 드리겠습니다."),
            (LastLineAt, 1e9f, "윤재희", "첫 입주 주민들은 오늘 오전 9시에 도착합니다."),
        };

        // 24,000 → "2만 4천 명": the way a person reads the number aloud
        static string KoreanCount(float people)
        {
            int k = Mathf.RoundToInt(people / 1000f), man = k / 10, cheon = k % 10;
            if (man == 0) return $"{cheon}천 명";
            return cheon == 0 ? $"{man}만 명" : $"{man}만 {cheon}천 명";
        }

        static readonly (float at, string mode)[] CineModes =
            { (0f, "부팅"), (6f, "가동"), (9.4f, "기록 열람"), (CityAt, "도시 스캔"), (GateAt, "입주민 인식"), (CallAt, "통신") };

        // the archive's big year and its caption, per archive line: the year rolls from..to while the line runs
        static readonly (int from, int to, string cap)[] ArchiveYears =
        {
            (2052, 2055, "생산 기반 붕괴"), (2055, 2058, "식량과 에너지의 무기화"), (2059, 2059, "무역 질서 붕괴"),
            (2059, 2059, "두 진영으로 분열"), (2059, 2060, "지역 분쟁"), (2060, 2068, "세계대전"), (2069, 2069, "휴전과 세계연합 창설"),
        };

        // the recovery record's rows: before, after, the bar's full scale, unit, and the subtitle it moves with
        static readonly (float a, float b, float full, string unit, int line)[] RecoverRows =
        {
            (31f, 9f, 40f, "%", 8), (14f, 3f, 24f, "시간", 8), (0f, 38f, 410f, " TWh", 9), (0f, 410f, 410f, " TWh", 9), (0f, 96f, 100f, "%", 10),
        };

        // the districts the scan locks on: administration (the AI centre), housing, commerce, energy, education
        static readonly int[] CineLockZones = { 2, 3, 1, 6, 4 };

        static IEnumerable<ResidentDef> Arrivals => Residents.Cast.Where(r => r.Id != "c07");

        // ------------------------------------------------------------------ build

        void BuildCinema()
        {
            var tree = Resources.Load<VisualTreeAsset>("UI/Intro");
            if (tree == null)
                return;
            tree.CloneTree(root);
            cine = root.Q("cinema");
            cineTitle = cine.Q("title");
            cineIntro = cine.Q("intro");
            cineDark = cine.Q("dark");
            cineFlash = cine.Q("flash");
            cineMap = cine.Q("map");
            cineVote = cine.Q("vote");
            cineSweep = cine.Q("sweep");
            cineLocks = cine.Q("locks");
            cineSub = cine.Q(className: "ci-sub");
            cineAnswer = cine.Q("answer");
            cineRinging = cine.Q("ringing");
            cineRingDot = cine.Q("ring-dot");
            cineStrip = cine.Q("strip");
            cineSubWho = cine.Q<Label>("sub-who");
            cineSubLine = cine.Q<Label>("sub-line");
            cineMode = cine.Q<Label>("mode");
            cineClock = cine.Q<Label>("clock");
            cineYear = cine.Q<Label>("year");
            cineYearCap = cine.Q<Label>("year-cap");
            cineBuilt = cine.Q<Label>("built");
            cinePop = cine.Q<Label>("pop");
            cineMap.generateVisualContent += DrawArchiveMap;
            // the archive's pictures, one per line (Resources/Art/Intro/archive_<i>, or archive_semi_<i> with
            // introArchiveSemi; Tools/Art/archive.py); without them the trade map stays
            if (PixelArt.Load("Intro/archive_0") != null || PixelArt.Load("Intro/archive_semi_0") != null)
            {
                cine.Q<Label>("archive-head").text = "기록 보관소 · 세계연합 기록 2050-2069";
                cineMap.style.display = DisplayStyle.None;
            }
            SetPicture(cine.Q("call-pic"), "Cast/c07_neutral_tall");

            if (roomTrial) BuildRoomTitle();   // the control room before the shift (OpsRoomScreens.cs)
            if (roomTrial) BuildRoomIntro();   // the opening in the room (OpsRoomIntro.cs)
            WireTitleSlots();   // continue, new game, load, the slot list and the guidance choice (OpsTitleSlots.cs)
            cine.Q<Button>("quit").clicked += () =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            };
            cine.Q<Button>("skip").clicked += SkipIntro;
            cineIntro.RegisterCallback<PointerDownEvent>(e =>
            {
                for (var el = e.target as VisualElement; el != null; el = el.parent)
                    if (el is Button) return;
                if (e.button == 0) HurryIntro();
            });
            cine.Q<Button>("answer-go").clicked += () =>
            {
                sfx.Play(Cue.Assign);
                EndCinema();
                if (!introReplay) AskGuidance(true);
            };
            cine.style.display = DisplayStyle.None;
        }

        static void SetPicture(VisualElement el, string path)
        {
            var tex = PixelArt.Load(path);
            if (el != null && tex != null)
                el.style.backgroundImage = new StyleBackground(tex);
        }

        // ------------------------------------------------------------------ title

        void ShowTitle()
        {
            cinema = Cinema.Title;
            paused = true;
            cine.style.display = DisplayStyle.Flex;
            cine.BringToFront();
            cineTitle.RemoveFromClassList("ci-title--off");
            cineIntro.RemoveFromClassList("ci-intro--on");
            CloseTitlePanels();
            UpdateContinue();
            RefreshRoomTitle();
            SetCinemaWorld(true);
            if (modelCity != null)
            {
                modelCity.spin = 0.035f;
                modelCity.GoHome();
            }
        }

        // hides the game's HUD and hands the model's camera to the title and the opening (or gives them back)
        void SetCinemaWorld(bool on)
        {
            if (mainHud != null)
                mainHud.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            if (modelHud != null)
                modelHud.hidden = on;
            if (modelCity != null)
            {
                modelCity.locked = on;
                if (!on) modelCity.spin = 0f;
            }
        }

        // ------------------------------------------------------------------ the opening

        void PlayIntro(bool replay)
        {
            introReplay = replay;
            introWasPaused = paused;
            paused = true;
            cinema = Cinema.Intro;
            cineT = 0f;
            cineSubDone = -1f;
            introDived = introRang = false;
            introWho = archiveShown = -1;
            cineFired.Clear();
            ResetRoomIntro();
            cine.Query(className: "ci-card").ForEach(c => c.RemoveFromClassList("ci-card--gone"));
            feedFoldUntil = 0f;
            cine.style.display = DisplayStyle.Flex;
            cine.BringToFront();
            cineTitle.AddToClassList("ci-title--off");
            cineIntro.AddToClassList("ci-intro--on");
            cineAnswer.RemoveFromClassList("ci-answer--on");
            cineRinging.RemoveFromClassList("ci-ringing--off");
            cine.Q<Button>("answer-go").text = replay ? "돌아가기" : "운영을 시작합니다";
            SetCinemaWorld(true);
            if (modelCity != null) modelCity.spin = 0f;

            cineCues.Clear();
            foreach (var (name, at, cue) in CineCueTimes)
            {
                var el = cine.Q(name);
                if (el == null) continue;
                el.RemoveFromClassList("ci-cue--on");
                cineCues.Add((el, at, cue));
            }

            cineStrip.Clear();
            foreach (var r in Arrivals)
            {
                var face = Add(cineStrip, "ci-strip-face");
                SetPicture(face, $"Cast/{r.Id}_neutral");
            }

            cineLocks.Clear();
            cineLocksList.Clear();
            for (int i = 0; i < CineLockZones.Length; i++)
            {
                int z = CineLockZones[i];
                var box = Add(cineLocks, "ci-lock");
                var lab = Add(box, "ci-lock-lab");
                Text(lab, Society.Zones[z].Name, "ci-lock-name");
                Text(lab, z == 2 ? "가동" : $"{session.ZonePop[z]:N0}명", "ci-lock-val num");
                cineLocksList.Add((box, z, CityAt + 3.2f + i * 0.6f));
            }
        }

        // a typewriter tick for every third character of a subtitle (2026-12-24, the user's call; spaces don't count);
        // a line finished at once by a click ticks once
        void TypeTick(float from, string line, int n)
        {
            if (from != typedFrom) { typedFrom = from; typedCount = 0; typedLetters = 0; }
            if (n <= typedCount) return;
            if (n - typedCount > 3) { typedCount = n; sfx.Play(Cue.Type, 0.5f); return; }
            for (; typedCount < n; typedCount++)
                if (!char.IsWhiteSpace(line[typedCount]) && typedLetters++ % 3 == 0)
                    sfx.Play(Cue.Type, 0.5f);
        }

        void SkipIntro()
        {
            if (cinema != Cinema.Intro)
                return;
            sfx.Play(Cue.Click);
            if (cineT < CallAt)
                cineT = CallAt;
            else
                cineT = Mathf.Max(cineT, LastLineAt);
        }

        // a click: the boot log fills at once (a second click opens the eye); a subtitle being typed shows whole
        void HurryIntro()
        {
            if (cinema != Cinema.Intro)
                return;
            if (cineT < BootDoneAt)
            {
                cineT = BootDoneAt;
                return;
            }
            if (cineT < EyeAt)
            {
                cineT = EyeAt;
                return;
            }
            // a line still being typed shows whole; a whole line (or a pause between lines) moves on to the next line
            var sub = CineSubs.FirstOrDefault(s => cineT >= s.from && cineT < s.to);
            if (sub.line != null && sub.from != cineSubDone && (cineT - sub.from) * 34f < SubText(sub.line).Length)
            {
                cineSubDone = sub.from;
                return;
            }
            var next = CineSubs.FirstOrDefault(s => s.from > cineT);
            if (next.line != null)
                cineT = next.from;
        }

        string SubText(string line) =>
            line.Replace("{built}", $"{session.CityBuilt * 100f:0}%").Replace("{pop}", KoreanCount(session.ManagedPopulation));

        void EndCinema()
        {
            cinema = Cinema.None;
            cine.style.display = DisplayStyle.None;
            SetCinemaWorld(false);
            if (modelCity != null)
                modelCity.GoHome();
            paused = introReplay ? introWasPaused : true;
            introReplay = false;
            Refresh();
        }

        // ------------------------------------------------------------------ per frame

        // The archive's timeline on the right keeps at most FeedMax cards: when a new one fades in, the top one fades
        // out and folds away (USS .ci-card--gone). On a short or wide screen (the panel scales by width and height) a
        // long subtitle could still reach the newest card; then the top card folds too. One fold at a time, after the
        // last one has finished.
        const int FeedMax = 5;
        [NonSerialized] float feedFoldUntil;

        void TickFeed()
        {
            if (cineT < feedFoldUntil)
                return;
            var shown = cine.Q(className: "ci-feed").Children()
                .Where(c => c.ClassListContains("ci-cue--on") && !c.ClassListContains("ci-card--gone")).ToList();
            if (shown.Count < 2)
                return;
            bool crowded = shown.Count > FeedMax;
            if (!crowded && !string.IsNullOrEmpty(cineSubLine.text))
            {
                float subTop = cineSubLine.worldBound.yMin - (cineSubWho.resolvedStyle.display == DisplayStyle.Flex ? cineSubWho.worldBound.height : 0f);
                crowded = shown[shown.Count - 1].worldBound.yMax > subTop - 24f;
            }
            if (!crowded)
                return;
            shown[0].AddToClassList("ci-card--gone");
            feedFoldUntil = cineT + 0.85f;
        }

        static float Clamp01(float v) => Mathf.Clamp01(v);
        static float EaseOut(float v) => 1f - Mathf.Pow(1f - Mathf.Clamp01(v), 3f);

        void TickCinema()
        {
            if (cinema == Cinema.Title || cine == null)
                return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            cineT += dt;
            float t = cineT;
            if (Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame && t < CallAt))
                SkipIntro();

            foreach (var (name, from, to) in CineScenes)
                cine.Q(name).EnableInClassList("ci-scene--on", t >= from && t < to);
            foreach (var (el, at, cue) in cineCues)
                if (t >= at && cineFired.Add(el))
                {
                    el.AddToClassList("ci-cue--on");
                    if (cue.HasValue && t - at < 0.5f) sfx.Play(cue.Value);
                }

            // the dark curtain lifts for the city scan and half-lifts for the call over the city
            bool city = t >= CityAt + 0.5f && t < GateAt, call = t >= CallAt;
            cineDark.EnableInClassList("ci-dark--clear", city);
            cineDark.EnableInClassList("ci-dark--dim", call);
            cineFlash.style.opacity = t >= 6.1f && t < 6.8f ? 0.85f * (1f - (t - 6.1f) / 0.7f) : 0f;

            cineMode.text = "· " + CineModes.Last(m => t >= m.at).mode;
            int secs = Mathf.FloorToInt(t * 9f);
            cineClock.text = $"2071.01.01 {secs / 3600:00}:{secs / 60 % 60:00}:{secs % 60:00}";

            // subtitles, typed
            var sub = CineSubs.FirstOrDefault(s => t >= s.from && t < s.to);
            if (sub.line != null)
            {
                string line = SubText(sub.line);
                int n = sub.from == cineSubDone ? line.Length : Mathf.Clamp(Mathf.FloorToInt((t - sub.from) * 34f), 0, line.Length);
                cineSubWho.text = sub.who;
                // narration has no speaker: the name line folds away
                cineSubWho.style.display = string.IsNullOrEmpty(sub.who) ? DisplayStyle.None : DisplayStyle.Flex;
                cineSubLine.text = line.Substring(0, n) + (n < line.Length ? "▌" : "");
                TypeTick(sub.from, line, n);
                if (sub.from >= LastLineAt && n >= line.Length && !cineAnswer.ClassListContains("ci-answer--on"))
                    cineAnswer.AddToClassList("ci-answer--on");
            }
            else { cineSubWho.text = ""; cineSubLine.text = ""; }
            cineSub.EnableInClassList("ci-sub--band", city);

            // boot
            cine.Q("boot-fill").style.width = Length.Percent(100f * Clamp01((t - 2.4f) / 2.6f));

            // archive: the year rolls with the lines and the map redraws
            if (t >= 9.4f && t < RecoverAt + 0.5f)
            {
                int li = 0;
                for (int i = 1; i < ArchiveYears.Length; i++)
                    if (t >= CineSubs[i].from) li = i;
                var (y0, y1, cap) = ArchiveYears[li];
                var s = CineSubs[li];
                int yr = y0 + Mathf.FloorToInt((y1 - y0 + 0.999f) * Clamp01((t - s.from) / (s.to - s.from)));
                yr = Mathf.Min(yr, y1);
                cineYear.text = yr.ToString();
                cineYearCap.text = cap;
                cineYear.style.color = yr < 2069 ? new Color(1f, 0.54f, 0.48f) : new Color(0.92f, 0.95f, 1f);
                cineMap.MarkDirtyRepaint();
                TickFeed();
                if (li != archiveShown)
                {
                    archiveShown = li;
                    var pic = cine.Q("archive-pic");
                    var tex = PixelArt.Load($"Intro/{(introArchiveSemi ? "archive_semi" : "archive")}_{li}");
                    pic.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground((Texture2D)null);
                    pic.RemoveFromClassList("ci-archive-pic--on");
                    pic.schedule.Execute(() => pic.AddToClassList("ci-archive-pic--on")).StartingIn(30);
                }
            }

            // the recovery record: losses shrink and the power saved outgrows the power used, line by line
            if (t >= RecoverAt && t < VoteAt + 0.5f)
                for (int i = 0; i < RecoverRows.Length; i++)
                {
                    var (a, b, full, unit, line) = RecoverRows[i];
                    float k = EaseOut((t - CineSubs[line].from - 0.6f) / 4f);
                    float val = Mathf.Lerp(a, b, k);
                    cine.Q($"rec-fill{i}").style.width = Length.Percent(100f * val / full);
                    cine.Q<Label>($"rec-n{i}").text = $"{Mathf.RoundToInt(val):N0}{unit}";
                }

            // the vote: the tally races while the hope is told, the stamp shakes the frame
            float v = EaseOut((t - VoteAt - 10.4f) / 8f);
            foreach (var (k, n) in new[] { ("yes", 118), ("no", 41), ("abs", 23) })
            {
                cine.Q($"fill-{k}").style.width = Length.Percent(n / 182f * 100f * v);
                cine.Q<Label>($"n-{k}").text = Mathf.RoundToInt(n * v).ToString();
            }
            cineVote.style.translate = t >= VoteAt + 20.3f && t < VoteAt + 20.7f
                ? new Translate(UnityEngine.Random.Range(-8f, 8f), UnityEngine.Random.Range(-6f, 6f))
                : new Translate(0, 0);

            // the city: the model dives in from the sky, a scan sweeps it twice, the districts lock on
            if (t >= CityAt && !introDived && modelCity != null)
            {
                introDived = true;
                if (t < CityAt + 8f) modelCity.Dive(); else modelCity.GoHome();
            }
            float sw = t - (CityAt + 2f);
            cineSweep.style.top = sw >= 0f && sw < 4.8f ? Mathf.Lerp(-200f, 1080f, sw % 2.4f / 2.4f) : -200f;
            foreach (var (box, z, at) in cineLocksList)
            {
                bool on = t >= at && t < GateAt && PlaceLock(box, z);
                box.EnableInClassList("ci-lock--on", on);
            }
            cineBuilt.text = $"{Mathf.RoundToInt(session.CityBuilt * 100f * EaseOut((t - (CityAt + 7.7f)) / 2f))}%";

            // the residents: one after another
            const float FacesAt = GateAt + 0.6f;
            var arrivals = Arrivals.ToList();
            // the faces spread over the scene, leaving the last few seconds on the last one
            float faceStep = Mathf.Max(1.05f, (CallAt - FacesAt - 4f) / arrivals.Count);
            int who = Mathf.Min(Mathf.FloorToInt((t - FacesAt) / faceStep), arrivals.Count - 1);
            if (t >= FacesAt && t < CallAt && who != introWho)
            {
                introWho = who;
                var r = arrivals[who];
                SetPicture(cine.Q("who-pic"), $"Cast/{r.Id}_neutral_tall");
                cine.Q<Label>("who-name").text = r.Name;
                cine.Q<Label>("who-job").text = r.Job;
                cine.Q<Label>("who-age").text = $"{r.Age}세";
                cine.Q<Label>("who-home").text = Society.Zones[Society.HomeOf(r.Id)].Name;
                int k = 0;
                foreach (var face in cineStrip.Children())
                    face.EnableInClassList("ci-strip-face--seen", k++ <= who);
            }
            cinePop.text = $"{Mathf.RoundToInt(session.ManagedPopulation * EaseOut((t - FacesAt) / 9.6f)):N0}";

            // the call: it rings, then the feed opens
            if (call && !introRang) introRang = true;
            float ring = (t - CallAt) % 0.8f / 0.8f;
            cineRingDot.style.scale = new Scale(Vector2.one * (1f + 0.35f * ring));
            cineRingDot.style.opacity = 1f - ring * 0.7f;
            cineRinging.EnableInClassList("ci-ringing--off", t >= CallAt + 2.2f);
            TickRoomIntro(t);
        }

        // puts a district lock on its place in the model; false while it is off screen or the model is missing
        bool PlaceLock(VisualElement box, int zone)
        {
            if (modelCity == null || modelCity.Cam == null || box.panel == null)
                return false;
            string key = KeyOf(zone);
            if (string.IsNullOrEmpty(key))
                return false;
            Vector3 sp;
            try { sp = modelCity.Cam.WorldToScreenPoint(modelCity.CentreOf(key)); }
            catch (KeyNotFoundException) { return false; }
            if (sp.z <= 0f)
                return false;
            var p = RuntimePanelUtils.ScreenToPanel(box.panel, new Vector2(sp.x, Screen.height - sp.y));
            box.style.left = p.x;
            box.style.top = p.y;
            var size = box.panel.visualTree.layout.size;
            return p.x > 120f && p.x < size.x - 120f && p.y > 120f && p.y < size.y - 120f;
        }

        // ------------------------------------------------------------------ the map of trade routes

        static readonly Vector2[] MapHubs = { new Vector2(230, 200), new Vector2(600, 180), new Vector2(880, 220), new Vector2(320, 420), new Vector2(640, 360), new Vector2(970, 450), new Vector2(150, 260) };
        static readonly (int a, int b, float cut)[] MapRoutes = { (0, 1, 1.2f), (1, 2, 1.6f), (3, 4, 2f), (4, 5, 2.4f), (0, 3, 2.8f), (2, 5, 3.1f), (6, 1, 3.4f), (1, 4, 3.8f) };
        static readonly (Vector2 at, float from)[] MapBlasts = { (new Vector2(420, 260), 20.3f), (new Vector2(700, 280), 21.9f), (new Vector2(300, 330), 30.9f), (new Vector2(900, 340), 32.4f), (new Vector2(560, 420), 33.9f) };
        static List<Vector2> mapDots;

        static List<Vector2> MapDots()
        {
            if (mapDots != null)
                return mapDots;
            mapDots = new List<Vector2>();
            var land = new[] { new Vector4(250, 210, 170, 120), new Vector4(330, 420, 90, 120), new Vector4(600, 190, 160, 90), new Vector4(620, 360, 110, 130), new Vector4(860, 230, 190, 120), new Vector4(960, 450, 80, 60) };
            var rng = new System.Random(7);
            for (int x = 20; x < 1170; x += 14)
                for (int y = 20; y < 590; y += 14)
                {
                    float cut = 1f - (float)rng.NextDouble() * 0.25f;
                    if (land.Any(l => Mathf.Pow((x - l.x) / l.z, 2) + Mathf.Pow((y - l.y) / l.w, 2) < cut))
                        mapDots.Add(new Vector2(x, y));
                }
            return mapDots;
        }

        static Vector2 Quad(Vector2 a, Vector2 c, Vector2 b, float u) => (1 - u) * (1 - u) * a + 2 * (1 - u) * u * c + u * u * b;

        void DrawArchiveMap(MeshGenerationContext ctx)
        {
            var r = cineMap.contentRect;
            if (r.width < 10f)
                return;
            float s = Mathf.Min(r.width / 1180f, r.height / 604f);
            var off = new Vector2((r.width - 1180f * s) / 2f, (r.height - 604f * s) / 2f);
            Vector2 P(Vector2 p) => off + p * s;
            float t = cineT - MapAt;
            var p2 = ctx.painter2D;

            p2.fillColor = new Color(0.55f, 0.75f, 0.94f, 0.35f);
            p2.BeginPath();
            foreach (var d in MapDots())
            {
                var c = P(d);
                p2.MoveTo(c + new Vector2(2.2f * s, 0));
                p2.Arc(c, 2.2f * s, 0f, 360f);
                p2.ClosePath();
            }
            p2.Fill();

            // routes: cyan dashes flowing until their cut time, then red flickering dashes
            foreach (var (a, b, cut) in MapRoutes)
            {
                Vector2 A = MapHubs[a], B = MapHubs[b], C = new Vector2((A.x + B.x) / 2f, Mathf.Min(A.y, B.y) - 80f);
                bool dead = t >= cut;
                if (dead && Mathf.FloorToInt(t * 8f) % 2 == 0)
                    p2.strokeColor = new Color(1f, 0.35f, 0.35f, 0.5f);
                else
                    p2.strokeColor = dead ? new Color(1f, 0.35f, 0.35f) : new Color(0.21f, 0.79f, 0.91f);
                p2.lineWidth = 2.5f * s;
                float dash = dead ? 0.06f : 0.025f, gap = dead ? 0.035f : 0.03f, shift = dead ? 0f : t * 0.06f % (dash + gap);
                p2.BeginPath();
                for (float u = -dash + shift; u < 1f; u += dash + gap)
                {
                    float u0 = Mathf.Max(0f, u), u1 = Mathf.Min(1f, u + dash);
                    if (u1 <= u0) continue;
                    p2.MoveTo(P(Quad(A, C, B, u0)));
                    for (float w = u0 + 0.01f; w < u1; w += 0.01f)
                        p2.LineTo(P(Quad(A, C, B, w)));
                    p2.LineTo(P(Quad(A, C, B, u1)));
                }
                p2.Stroke();
            }

            // strikes: red rings growing and fading, again and again
            foreach (var (at, from) in MapBlasts)
            {
                if (t < from) continue;
                float k = (t - from) % 1.6f / 1.6f;
                p2.fillColor = new Color(1f, 0.35f, 0.35f, 0.75f * (1f - k));
                p2.BeginPath();
                p2.Arc(P(at), (6f + 40f * k) * s, 0f, 360f);
                p2.Fill();
            }

            p2.fillColor = new Color(0.92f, 0.95f, 1f);
            foreach (var h in MapHubs)
            {
                p2.BeginPath();
                p2.Arc(P(h), 6f * s, 0f, 360f);
                p2.Fill();
            }
        }
    }
}

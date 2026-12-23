using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The opening in the control room (2026-12-22, mock-up Tools/Mockups/03_title/room_opening.html): the same clock, lines,
    // cues and sounds as OpsIntro.cs, but each scene is a thing in the empty room on the morning of the first arrivals:
    // the teleprinter printing the boot log and the table's ring lighting up, the archive's prints pinned on cork with
    // index cards on a string, the recovery record on graph paper, the stamped tally sheet, Hobbes's book open at
    // chapter 17, the city on the hologram table (the 3D model), the residents' entry permits, the intercom and the
    // overseer on the monitor. Subtitles run on the teleprinter strip along the desk (Intro.uxml's .ci-sub restyled);
    // LEVIATHAN's readings are film. With roomTrial the cinema gets .ci--roomop, which hides the old scenes and lens.
    // Styles rmo-* in Room.uss; textures arch_<i>, graph, eye_ring from `python Tools/Art/room_ui.py intro`.
    public partial class OpsScreen
    {
        VisualElement ro, roBack, roEye, roEyeName, roFilmAt, roPrints, roCards, roStamp, roBuiltDigits, roPopDigits, roVotePaper, roPhoneLamp;
        Label roRec, roPlateSub, roYear, roYearCap, roPhoneState;
        readonly VisualElement[] roScene = new VisualElement[8];
        readonly List<(VisualElement el, float at)> roCues = new List<(VisualElement, float)>();
        readonly List<VisualElement> roIndex = new List<VisualElement>();
        readonly VisualElement[] roRecB = new VisualElement[5], roTally = new VisualElement[3];
        readonly Label[] roRecN = new Label[5], roTallyN = new Label[3];
        [NonSerialized] int roShown = -1, roArchive = -1, roWho = -1, roFilmKey = -1;
        [NonSerialized] string roBuiltText, roPopText;

        static readonly (string mode, string sub)[] RoomIntroPlates =
        {
            ("부팅", "섹터 알파 관제실 · 첫 입주일 새벽"), ("기록 열람", "세계연합 기록 보관소 · 2050-2069"),
            ("기록 열람", "세계연합 복구 기록 · 2069-2070"), ("기록 열람", "세계연합 총회 기록 · 2069"),
            ("기록 열람", "토머스 홉스, 『리바이어던』(1651) 제17장"), ("도시 스캔", "섹터 알파 · 첫 가동"),
            ("입주민 인식", "세계연합이 골라 초청한 주민"), ("통신", "세계연합 감독관실 연결"),
        };

        // the archive: one print per line (Resources/UiKit4/arch_<i>, the archive pictures in black and white), the index
        // cards on the string, and LEVIATHAN's two readings per line. The numbers are set dressing, like the lines'.
        static readonly string[] ArchiveCaps =
        {
            "2052 · 가뭄이 든 곡창 지대, 멈춘 발전소", "2056 · 봉쇄된 곡물 창고와 연료 탱크", "2059.03 · 곡물 수출 중단, 멈춘 항구",
            "2059 · 결렬된 자원 협상", "2059.08 · 연료 수송로의 첫 교전", "2063 · 세계대전", "2069.04 · 휴전 협정 서명",
        };
        static readonly (string date, string text)[] ArchiveCards =
        {
            ("2050년대", "가뭄과 홍수로 곡물 수확량 감소"), ("2056", "식량·연료 수출 통제 시작"), ("2059.03", "곡물 수출국 11곳이 수출 중단"),
            ("2059", "자원 보유국과 수입국, 두 진영으로"), ("2059.08", "연료 해상 수송로에서 첫 교전"), ("2063", "참전국 31개국"),
            ("2069.04", "휴전 협정, 세계연합 창설"),
        };
        static readonly (string what, string value)[][] ArchiveFilm =
        {
            new[] { ("곡물 수확량, 2050년과 비교", "2055년 · 38% 줄어듦"), ("발전소가 멈춘 날", "한 해 평균 41일") },
            new[] { ("수출을 통제한 나라", "2058년까지 46곳"), ("곡물 국제 가격, 2050년과 비교", "4.2배") },
            new[] { ("2059년 3월 곡물 수출을 멈춘 나라", "11곳"), ("그해 끊긴 정기 해상 무역로", "64% · 몇 달 만에") },
            new[] { ("자원 보유국 진영", "38개국"), ("자원 수입국 진영", "71개국") },
            new[] { ("첫 교전이 벌어진 곳", "연료 해상 수송로"), ("봉쇄된 해협과 송유관", "9곳") },
            new[] { ("2063년 전쟁에 참여한 나라", "31개국"), ("전쟁이 이어진 기간", "약 10년") },
            new[] { ("휴전 협정 서명", "2069년 4월"), ("세계연합 창설 회원국", "182개국") },
        };

        int RoomSceneAt(float t) =>
            t < 9.4f ? 0 : t < RecoverAt ? 1 : t < VoteAt ? 2 : t < HobbesAt ? 3 : t < CityAt ? 4 : t < GateAt ? 5 : t < CallAt ? 6 : 7;

        static VisualElement At(VisualElement e, float left, float top, float width = -1f, float height = -1f, float rotate = 0f)
        {
            e.style.position = Position.Absolute;
            e.style.left = left;
            e.style.top = top;
            if (width >= 0f) e.style.width = width;
            if (height >= 0f) e.style.height = height;
            if (rotate != 0f) e.style.rotate = new Rotate(Angle.Degrees(rotate));
            return e;
        }

        void RoCue(VisualElement el, float at)
        {
            el.AddToClassList("rmo-cue");
            roCues.Add((el, at));
        }

        // ------------------------------------------------------------------ build

        void BuildRoomIntro()
        {
            if (cineIntro == null || RoomSheet() == null)
                return;
            cine.AddToClassList("ci--roomop");
            ro = new VisualElement { pickingMode = PickingMode.Ignore };
            ro.AddToClassList("rmo");
            cineIntro.Insert(1, ro);
            roBack = Add(ro, "rmo-back");
            for (int i = 0; i < roScene.Length; i++)
                roScene[i] = Add(ro, "rmo-scene");
            Add(ro, "rmo-desk");

            BuildRoomBoot(roScene[0]);
            BuildRoomArchive(roScene[1]);
            BuildRoomRecover(roScene[2]);
            BuildRoomVote(roScene[3]);
            BuildRoomHobbes(roScene[4]);
            BuildRoomCity(roScene[5]);
            BuildRoomGate(roScene[6]);
            BuildRoomCall(roScene[7]);

            roFilmAt = Add(ro, "rmo-film-at");
            Add(ro, "rm-vignette");
            var plate = Add(ro, "rm-plate");
            Text(plate, "리바이어던", "rm-l rm-badge rm-badge--brass");
            roPlateSub = Text(plate, "", "rm-l rm-plate-sub rmo-plate-sub");
            roRec = Text(ro, "", "rm-l rmo-rec");

            // the subtitle becomes the teleprinter strip: sprocket holes on both edges
            Add(cineSub, "rm-holes rm-holes--l").pickingMode = PickingMode.Ignore;
            Add(cineSub, "rm-holes rm-holes--r").pickingMode = PickingMode.Ignore;
            cine.Q<Button>("answer-go")?.AddToClassList("rmo-go");
            ro.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
            ZeroRoom(ro);
        }

        void BuildRoomBoot(VisualElement s)
        {
            At(Add(s, "rm-lamp"), 560, -200, 800, 700).style.opacity = 0.7f;
            var tp = At(Add(s, "rmo-tp"), 760, 60, 400, 120);
            Text(tp, "TELEPRINTER · 세계연합 감독국 회선", "rmo-tp-k");
            Add(tp, "rmo-tp-led");
            var roll = At(Add(s, "rmo-roll"), 790, 170, 340);
            var lines = new[]
            {
                ("SYS  전원 인가 · 섹터 알파 운영 센터", "", .2f), ("SYS  연산 코어 4,096기 응답", "", .6f),
                ("SYS  도시 센서망 연결 · 카메라 18,240대", "", 1f), ("SYS  위임 계약 확인 · 위임자: 세계연합", " rmo-roll--gold", 1.5f),
                ("SYS  기록 보관소 연결 · 2050-2071", "", 2.2f), ("SYS  준비 완료", " rmo-roll--ok", BootDoneAt),
            };
            foreach (var (text, cls, at) in lines)
                RoCue(Text(roll, text, "rmo-roll-line" + cls), at);
            roEye = At(Add(s, "rmo-eye"), 580, 594, 760, 240);
            RoCue(roEye, EyeAt);
            roEyeName = Text(roEye, "LEVIATHAN", "rmo-eye-name");
            RoCue(roEyeName, EyeAt + 0.9f);
        }

        void BuildRoomArchive(VisualElement s)
        {
            At(Add(s, "rm-lamp"), 300, -100, 1300, 900);
            At(Add(s, "rmo-cork"), 300, 90, 1320, 560);
            roPrints = At(Add(s, "rmo-prints"), 0, 0, 1920, 1080);
            var yr = At(Add(s, "rmo-yr"), 360, 420, -1, -1, -2);
            roYear = Text(yr, "2052", "rmo-yr-big");
            roYearCap = Text(yr, "", "rmo-yr-cap");
            At(Add(s, "rmo-string"), 330, 676, 1260, 2);
            for (int i = 0; i < ArchiveCards.Length; i++)
            {
                var c = At(Add(s, "rmo-ic"), 340 + i * 180, 668, 168);
                Add(c, "rmo-ic-clip");
                Text(c, ArchiveCards[i].date, "rmo-ic-date");
                Text(c, ArchiveCards[i].text, "rmo-ic-text");
                roIndex.Add(c);
            }
        }

        void BuildRoomRecover(VisualElement s)
        {
            At(Add(s, "rm-lamp"), 200, -100, 1200, 900);
            var g = At(Add(s, "rmo-graph"), 330, 110, 900, 600, -0.5f);
            At(Add(g, "rm-tape"), 40, -12, -1, -1, -4);
            At(Add(g, "rm-tape"), 808, -12, -1, -1, 3);
            var org = Add(g, "rmo-org");
            Text(org, "세계연합 복구 기록 · AI가 맡은 지역", "rmo-org-t");
            Text(org, "2069 → 2070", "rmo-org-t");
            Text(g, "AI에게 맡긴 뒤 달라진 수치", "rmo-graph-h");
            string[] names =
            {
                "배급 과정에서 버려진 식량의 비율", "가구당 하루 평균 정전 시간", "AI를 가동하는 데 쓴 전력",
                "AI가 전력 배분을 조정해서 아낀 전력", "AI의 휴전 감시 판정을 두 진영이 모두 받아들인 비율",
            };
            float[] at = { RecoverAt + 10f, RecoverAt + 10.4f, RecoverAt + 22.2f, RecoverAt + 22.6f, RecoverAt + 29.2f };
            for (int i = 0; i < names.Length; i++)
            {
                var (a, _, full, _, _) = RecoverRows[i];
                var row = Add(g, "rmo-gr");
                var name = Add(row, "rmo-gr-name");
                Text(name, names[i], "rmo-gr-t");
                if (i == 0 || i == 3) Text(name, i == 0 ? "2" : "1", "rm-l rm-mk");
                var bars = Add(row, "rmo-gr-bars");
                if (a > 0f) Add(bars, "rmo-gr-a").style.width = Length.Percent(100f * a / full);
                roRecB[i] = Add(bars, "rmo-gr-b" + (i == 2 ? " rmo-gr-b--red" : ""));
                roRecN[i] = Text(row, "", "rmo-gr-n");
                RoCue(row, at[i]);
            }
            Text(g, "회색 막대: 2069년 · 색 막대: 2070년", "rmo-graph-note");
            var hand = At(Text(s, "쓴 전력의 열 배를 아꼈다", "rm-hand rmo-hand-red"), 860, 600, -1, -1, -3);
            RoCue(hand, RecoverAt + 24f);
        }

        void BuildRoomVote(VisualElement s)
        {
            At(Add(s, "rm-lamp"), 400, -100, 1100, 1000);
            var wrap = At(Add(s, "rmo-tally"), 440, 70, 1040, 800, 0.4f);
            roVotePaper = wrap;
            Add(wrap, "rm-shadow");
            var p = Add(wrap, "rm-paper rmo-tally-paper");
            Org(p, "세계연합 총회 · 의안 2069-114 · 회원국 표결");
            Text(p, "시험 도시 하나를 건설하고,\n그 운영을 AI에게 맡깁니다", "rmo-q");
            Text(p, "운영 기간: 5년 · 평가 방식: 해마다 운영 헌장의 기준표에 따라 평가\n권한을 부여하고 회수하는 기관: 세계연합", "rmo-qs");
            Sec(p, "표결 결과 · 회원국 182");
            string[] names = { "찬성", "반대", "기권" };
            for (int i = 0; i < 3; i++)
            {
                var row = Add(p, "rmo-tr");
                Text(row, names[i], "rmo-tr-k");
                var track = Add(row, "rmo-tr-track");
                roTally[i] = Add(track, "rmo-tr-fill");
                roTallyN[i] = Text(row, "0", "rmo-tr-n");
                if (i == 0) Text(row, "1", "rm-l rm-mk");
            }
            roStamp = At(Add(p, "rmo-stamp"), 690, 470, 200, 200, -12);
            Text(roStamp, "가결", "rmo-stamp-b");
            Text(roStamp, "2069.11.20", "rmo-stamp-s");
            RoCue(roStamp, VoteAt + 20.3f);
        }

        void BuildRoomHobbes(VisualElement s)
        {
            At(Add(s, "rm-lamp"), 300, -100, 1300, 1000);
            var book = At(Add(s, "rmo-book"), 380, 80, 1160, 790);
            var l = Add(book, "rmo-page rmo-page--l");
            Text(l, "LEVIATHAN", "rmo-b-t1");
            Text(l, "or the Matter, Forme and Power\nof a Common-Wealth\nEcclesiasticall and Civil", "rmo-b-t2");
            Text(l, "BY THOMAS HOBBES\nOF MALMESBURY", "rmo-b-t3");
            Text(l, "LONDON · 1651", "rmo-b-t3 rmo-b-t3--low");
            Add(book, "rmo-spine");
            var r = Add(book, "rmo-page");
            Text(r, "CHAP. XVII · Of the Causes, Generation, and Definition of a COMMON-WEALTH", "rmo-b-ch");
            var en = Text(r, "… <mark=#C0392B30>This is the Generation of that great LEVIATHAN</mark>, or rather (to speake more reverently) of that <mark=#C0392B30>Mortall God</mark>, to which wee owe under the Immortall God, our peace and defence.", "rmo-b-en");
            RoCue(en, HobbesAt + 5.6f);
            var ko = Text(r, "“이것이 바로 저 위대한 리바이어던의 탄생이다. 좀 더 경건하게 말하자면, 불멸의 신 아래에서 우리에게 평화와 방위를 보장해 주는 지상의 신(Mortal God)의 탄생이다.”", "rmo-b-ko");
            RoCue(ko, HobbesAt + 4.2f);
            var hand = Text(r, "이 이름을 붙인 사람은 이 구절을 알고 있었다", "rmo-b-hand");
            RoCue(hand, HobbesAt + 14.6f);
        }

        void BuildRoomCity(VisualElement s)
        {
            var c = At(Add(s, "rmo-counter"), 60, 300, 300);
            roBuiltDigits = Add(c, "rmo-digits");
            Text(c, "계획한 부지 가운데\n건물이 들어선 부지의 비율", "rmo-counter-t");
            RoCue(c, CityAt + 7.7f);
        }

        void BuildRoomGate(VisualElement s)
        {
            At(Add(s, "rm-lamp"), 400, 0, 1100, 1000);
            roCards = At(Add(s, "rmo-cards"), 520, 170, 880, 640);
            var c = At(Add(s, "rmo-counter"), 60, 240, 300);
            roPopDigits = Add(c, "rmo-digits");
            Text(c, "입주할 주민의 수\n(기술자, 노동자와 그 가족)", "rmo-counter-t");
        }

        void BuildRoomCall(VisualElement s)
        {
            At(Add(s, "rm-lamp"), 300, 100, 1100, 900);
            var mon = At(Add(s, "rmo-mon"), 700, 90, 560, 420);
            var ph = Add(mon, "rmo-mon-ph");
            ph.style.backgroundImage = PixelArt.Load("Cast/c07_neutral_tall");
            Add(mon, "rm-scan");
            Text(mon, "● LIVE · 감독관실", "rmo-mon-live");
            var tag = Add(mon, "rmo-mon-tag");
            Text(tag, "윤재희", "rmo-mon-who");
            Text(tag, "세계연합 파견 감독관", "rmo-mon-role");
            RoCue(mon, CallAt + 2.4f);
            var phone = At(Add(s, "rmo-phone"), 330, 600, 300, 220);
            roPhoneLamp = Add(phone, "rmo-phone-lamp");
            var lbl = Add(phone, "rmo-phone-lbl");
            Text(lbl, "INTERCOM · 감독관실", "rmo-phone-k");
            roPhoneState = Text(lbl, "연결 요청", "rmo-phone-v");
            Add(phone, "rmo-phone-grill");
            var e0 = Envelope(s, 1400, 540, 4, "운영 계약서", "섹터 알파 시험 운영 · 2071-2075");
            var e1 = Envelope(s, 1040, 640, -5, "2071년 기준표", "운영 헌장 · 다섯 지표의 기준치");
            RoCue(e0, CallAt + 17.1f);
            RoCue(e1, CallAt + 17.4f);
        }

        VisualElement Envelope(VisualElement s, float x, float y, float rot, string title, string sub)
        {
            var env = At(Add(s, "rmo-env"), x, y, 330, 200, rot);
            Add(env, "rmo-env-flap");
            var seal = Add(env, "rmo-env-seal");
            Text(seal, "세계\n연합", "rmo-env-seal-t");
            Text(env, title, "rmo-env-t");
            Text(env, sub, "rmo-env-s");
            return env;
        }

        // ------------------------------------------------------------------ per frame

        void ResetRoomIntro()
        {
            if (ro == null)
                return;
            roShown = roArchive = roWho = roFilmKey = -1;
            roBuiltText = roPopText = null;
            foreach (var (el, _) in roCues)
                el.RemoveFromClassList("rmo-cue--on");
        }

        void TickRoomIntro(float t)
        {
            if (ro == null)
                return;
            int scene = RoomSceneAt(t);
            if (scene != roShown)
            {
                roShown = scene;
                for (int i = 0; i < roScene.Length; i++)
                    roScene[i].EnableInClassList("rmo-scene--on", i == scene);
                var (mode, sub) = RoomIntroPlates[scene];
                roPlateSub.text = $"<color=#FFC46B><b>{mode}</b></color> · {sub}";
            }
            // the room goes dark around the hologram table while the city is scanned
            roBack.EnableInClassList("rmo-back--clear", scene == 5 && t >= CityAt + 0.5f);
            foreach (var (el, at) in roCues)
                el.EnableInClassList("rmo-cue--on", t >= at);
            int secs = Mathf.FloorToInt(t * 9f);
            roRec.text = $"2071.01.01 {secs / 3600:00}:{secs / 60 % 60:00}";

            if (scene == 1)
            {
                int li = 0;
                for (int i = 1; i < ArchiveYears.Length; i++)
                    if (t >= CineSubs[i].from) li = i;
                roYear.text = cineYear.text;
                roYearCap.text = cineYearCap.text;
                if (li != roArchive)
                {
                    roArchive = li;
                    RoomPrints(li);
                    for (int i = 0; i < roIndex.Count; i++)
                    {
                        roIndex[i].EnableInClassList("rmo-ic--now", i == li);
                        roIndex[i].EnableInClassList("rmo-ic--dim", i > li);
                    }
                    sfx.Play(Cue.Select);
                }
            }
            if (scene == 2)
                for (int i = 0; i < RecoverRows.Length; i++)
                {
                    var (a, b, full, unit, line) = RecoverRows[i];
                    float k = EaseOut((t - CineSubs[line].from - 0.6f) / 4f);
                    float val = Mathf.Lerp(a, b, k);
                    roRecB[i].style.width = Length.Percent(100f * val / full);
                    roRecN[i].text = a > 0f ? $"{a:0}{unit.Trim()} → {Mathf.RoundToInt(val):N0}{unit}" : $"{Mathf.RoundToInt(val):N0}{unit}";
                }
            if (scene == 3)
            {
                float v = EaseOut((t - VoteAt - 10.4f) / 8f);
                int[] n = { 118, 41, 23 };
                for (int i = 0; i < 3; i++)
                {
                    roTally[i].style.width = Length.Percent(n[i] / 182f * 100f * v);
                    roTallyN[i].text = Mathf.RoundToInt(n[i] * v).ToString();
                }
                roVotePaper.style.translate = t >= VoteAt + 20.3f && t < VoteAt + 20.7f
                    ? new Translate(UnityEngine.Random.Range(-8f, 8f), UnityEngine.Random.Range(-6f, 6f)) : new Translate(0, 0);
            }
            if (scene == 5 && cineBuilt.text != roBuiltText)
                Digits(roBuiltDigits, roBuiltText = cineBuilt.text);
            if (scene == 6)
            {
                if (cinePop.text != roPopText)
                    Digits(roPopDigits, roPopText = cinePop.text);
                var arrivals = Arrivals.ToList();
                float faceStep = Mathf.Max(1.05f, (CallAt - GateAt - 0.6f - 4f) / arrivals.Count);
                int who = Mathf.Clamp(Mathf.FloorToInt((t - GateAt - 0.6f) / faceStep), 0, arrivals.Count - 1);
                if (who != roWho)
                {
                    roWho = who;
                    RoomPermits(arrivals, who);
                }
            }
            if (scene == 7)
            {
                bool ringing = t < CallAt + 2.2f;
                roPhoneLamp.EnableInClassList("rmo-phone-lamp--ok", !ringing);
                roPhoneLamp.style.opacity = ringing && (t - CallAt) % 0.8f > 0.4f ? 0.25f : 1f;
                roPhoneState.text = ringing ? "연결 요청" : "연결됨";
            }

            int key = scene == 1 ? 10 + roArchive : scene == 6 ? 60 + roWho : scene;
            if (key != roFilmKey)
            {
                roFilmKey = key;
                RoomIntroFilm(scene);
            }
        }

        // the last three archive lines' prints, the newest large on the right
        void RoomPrints(int li)
        {
            roPrints.Clear();
            var slots = new[] { (340f, 130f, 300f, 210f, -3f), (690f, 150f, 300f, 210f, 2f), (1040f, 120f, 460f, 320f, -1.5f) };
            for (int j = 0; j < 3; j++)
            {
                int line = li - 2 + j;
                if (line < 0) continue;
                var (x, y, w, h, r) = slots[j];
                if (j > 0 && line > 0)   // red thread from the print before
                {
                    var thread = At(Add(roPrints, "rmo-thread"), j == 1 ? 640 : 990, j == 1 ? 190 : 200, 60, 2, j == 1 ? 12 : -8);
                    thread.style.transformOrigin = new TransformOrigin(0f, 0f);
                }
                var print = At(Add(roPrints, "rmo-print"), x, y, w, h, r);
                var ph = Add(print, "rmo-print-ph");
                ph.style.backgroundImage = Kit4("arch_" + line);
                Text(print, ArchiveCaps[line], "rm-l rmo-print-cap");
                At(Add(roPrints, "rmo-pin"), x + w / 2f - 14f, y - 10f, 28, 28);
                if (j == 2)
                {
                    print.AddToClassList("rmo-print--new");
                    At(Text(print, "1", "rm-l rm-mk"), w - 32f, h - 30f);
                }
            }
            roPrints.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
        }

        // three entry permits: the two residents before behind, the one being recognised in front, stamped
        void RoomPermits(List<ResidentDef> arrivals, int who)
        {
            roCards.Clear();
            var back = new[] { (40f, 40f, -7f), (250f, 20f, 5f) };
            for (int j = 0; j < 2; j++)
            {
                int k = who - 2 + j;
                if (k < 0) continue;
                var (x, y, r) = back[j];
                Permit(arrivals[k], x, y, r, false).style.opacity = 0.88f;
            }
            Permit(arrivals[who], 140, 150, -1.5f, true);
            var stamp = At(Text(roCards, "입주 승인", "rm-l rmo-ok-stamp"), 510, 395, -1, -1, -10);
            stamp.schedule.Execute(() => stamp.AddToClassList("rmo-ok-stamp--on")).StartingIn(420);
            roCards.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
        }

        VisualElement Permit(ResidentDef r, float x, float y, float rot, bool front)
        {
            var card = At(Add(roCards, "rmo-idc"), x, y, 560, 340, rot);
            var ph = Add(card, "rmo-idc-ph");
            ph.style.backgroundImage = Kit4("face_" + r.Id);
            var f = Add(card, "rmo-idc-f");
            var org = Add(f, "rmo-org");
            Text(org, "세계연합 입주 허가증", "rm-l rmo-org-t");
            Text(org, "#C-" + r.Id.Substring(1), "rm-l rmo-org-t");
            Text(f, r.Name, "rm-l rmo-idc-name");
            if (front)
            {
                IdRow(f, "직업", r.Job);
                IdRow(f, "나이", r.Age.ToString());
                IdRow(f, "배정 지구", Society.Zones[Society.HomeOf(r.Id)].Name);
                IdRow(f, "입주일", "2071.01.01");
                Text(card, "SECTOR α · RESIDENT", "rm-l rmo-idc-stripe");
            }
            return card;
        }

        static void IdRow(VisualElement f, string k, string v)
        {
            var row = Add(f, "rmo-idc-row");
            Text(row, k, "rm-l rmo-idc-k");
            Text(row, v, "rm-l rmo-idc-v");
        }

        static void Digits(VisualElement box, string text)
        {
            box.Clear();
            foreach (char ch in text.Replace(",", ""))
                Text(box, ch.ToString(), "rm-l rmo-digit" + (char.IsDigit(ch) ? "" : " rmo-digit--unit"));
        }

        void RoomIntroFilm(int scene)
        {
            roFilmAt.Clear();
            (float x, float y, float w) place;
            var rows = new List<(string what, string value)>();
            switch (scene)
            {
                case 1:
                    place = (1530f, 470f, 330f);
                    rows.AddRange(ArchiveFilm[Mathf.Clamp(roArchive, 0, ArchiveFilm.Length - 1)]);
                    break;
                case 2:
                    place = (1290f, 160f, 380f);
                    rows.Add(("아낀 전력 ÷ 쓴 전력", "410 ÷ 38 = 10.8배"));
                    rows.Add(("버려진 식량", "31% → 9% · 22%p 줄어듦"));
                    break;
                case 3:
                    place = (1520f, 300f, 340f);
                    rows.Add(("찬성 비율", "118 ÷ 182 = 65%"));
                    rows.Add(("가결에 필요한 표", "출석 182의 과반 92표"));
                    break;
                case 5:
                {
                    place = (1530f, 300f, 330f);
                    int open = Enumerable.Range(0, Society.Zones.Count).Count(session.ZoneOpen);
                    rows.Add(("운영할 지구", $"{open}곳" + (open < Society.Zones.Count ? $" · {Society.Zones.Count - open}곳은 아직 닫힘" : "")));
                    rows.Add(("남은 공사", $"2075년 5월까지 · {100f - session.CityBuilt * 100f:0}%"));
                    break;
                }
                case 6:
                {
                    place = (1500f, 240f, 350f);
                    var r = Arrivals.ElementAtOrDefault(Math.Max(0, roWho));
                    rows.Add(($"{r?.Name} · 안면 인식 일치율", "98.7%"));
                    rows.Add(("오늘 도착하는 주민", "첫 버스 09:00 · 1,240명"));
                    break;
                }
                case 7:
                    place = (60f, 160f, 360f);
                    rows.Add(("통신 상대", "윤재희 · 감독관 · 신원 확인"));
                    rows.Add(("첨부 문서", "2건 · 계약서, 기준표"));
                    break;
                default:
                    return;
            }
            At(roFilmAt, place.x, place.y, place.w);
            var film = Film(roFilmAt, RoomIntroPlates[scene].mode, "rmo-film");
            for (int i = 0; i < rows.Count; i++)
                FilmRow(film, i + 1, rows[i].what, rows[i].value, false);
            ZeroRoom(roFilmAt);
            roFilmAt.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
        }
    }
}

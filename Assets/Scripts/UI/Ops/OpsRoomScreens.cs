using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;
using Index = Sector.Ops.Index;

namespace Sector.UI
{
    // The control room's other screens (trial, 2026-12-22; mock-ups Tools/Art/proto/room/title.html, briefing.html, help.html,
    // scene.html, year_judgment.html, report_people.html):
    //  - title: the room before the shift (the hologram table over the turning model, cream keys on the console, the save slots
    //    in a drawer, the overseer's handover note, LEVIATHAN's film on the saved city); the old buttons are restyled (.ci--room);
    //  - briefing: the overseer's folder, two pages and four index tabs;
    //  - help: the operating manual, a ring binder with nine index tabs (the topic's text on the left, the city now on the right);
    //  - resident scene: the office camera, the transcript typed line by line, the answers as hard keys, then the record;
    //  - year judgment: the World Union's letter over the January report (table, count, stamp, the brass stage dial);
    //  - the report's 시민 반응 tab: group survey sheets, residents whose stance changed, words heard in the street.
    // Same rules as the other room screens: one reading sheet per screen, numbered rows matched by number marks.
    // Styles Room.uss (rmt-*, rmb-*, rmh-*, rms-*, rmj-*, rmq-*). Keep the tut-* names (tut-next, tut-scene-<i>, tut-ok).
    public partial class OpsScreen
    {
        // ================================================================== title

        VisualElement rmtNote, rmtDrawer, rmtFilm;

        void BuildRoomTitle()
        {
            if (cine == null || cineTitle == null)
                return;
            RoomSheet();
            cine.AddToClassList("ci--room");
            var back = new VisualElement { pickingMode = PickingMode.Ignore };
            back.AddToClassList("rmt-back");
            cineTitle.Insert(0, back);
            var over = new VisualElement { pickingMode = PickingMode.Ignore };
            over.AddToClassList("rmt-over");
            cineTitle.Insert(1, over);
            Text(cineTitle, "세계연합 · 섹터 알파 관제실", "rm-l rmt-plate").pickingMode = PickingMode.Ignore;
            Text(cineTitle, "도시 운영 AI 시험 · 2071 – 2075", "rm-l rmt-sub").pickingMode = PickingMode.Ignore;
            var menu = cine.Q("menu");
            if (menu != null)
                Text(menu, "CONSOLE · 근무 시작", "rm-l rmt-led").pickingMode = PickingMode.Ignore;
            rmtNote = Add(cineTitle, "rmt-note");
            rmtNote.pickingMode = PickingMode.Ignore;
            rmtDrawer = Add(cineTitle, "rmt-drawer");
            rmtFilm = Add(cineTitle, "rmt-film-at");
            rmtFilm.pickingMode = PickingMode.Ignore;
            // the slot panels open over the drawer
            cine.Q("slots")?.BringToFront();
            cine.Q("intro-pick")?.BringToFront();
        }

        void RefreshRoomTitle()
        {
            if (rmtNote == null)
                return;
            int latest = OpsSaveStore.Latest();
            var saved = latest != 0 ? OpsSaveStore.Load(latest) : null;
            int hot = saved == null ? -1 : Enumerable.Range(0, Society.Zones.Count).Where(saved.ZoneOpen)
                .OrderByDescending(z => saved.ZoneTension[z]).DefaultIfEmpty(-1).First();

            // the overseer's handover note
            rmtNote.Clear();
            var paper = Paper(rmtNote, "rmt-note-paper");
            Org(paper, "교대 인계 · 감독관실");
            Text(paper, saved != null ? $"{saved.Date:yyyy.MM.dd}" : $"{OpsSession.Start:yyyy.MM.dd}", "rm-l rm-code");
            Text(paper, "다음 근무자에게", "rm-l rmt-note-h");
            if (saved == null)
                Text(paper, "섹터 알파의 첫 입주가 곧 시작됩니다. 콘솔의 '새 운영 시작'을 누르십시오.", "rm-l rmt-note-p");
            else if (saved.IsOver)
                Text(paper, "지난 운영은 끝났습니다. 서랍에서 다른 기록을 고르거나 새 운영을 시작하십시오.", "rm-l rmt-note-p");
            else
            {
                Text(paper, $"{saved.Date.Month}월 {saved.Date.Day}일까지 운영했습니다. 지금 기준치 이상인 헌장 지표는 다섯 개 가운데 {saved.ClausesKeptNow}개입니다.", "rm-l rmt-note-p");
                if (hot >= 0 && saved.TensionStage(hot) >= 2)
                    Text(paper, $"{Society.Zones[hot].Name}의 긴장도가 {saved.ZoneTension[hot]:0}이고 {Tension.StageNames[saved.TensionStage(hot)]} 단계입니다. 이 지구부터 살펴보십시오.", "rm-l rmt-note-p");
                else
                    Text(paper, "주의 단계 이상인 지구는 없습니다.", "rm-l rmt-note-p");
            }
            Text(paper, "— 윤재희", "rm-l rmt-sign");
            Add(paper.parent, "rm-clip").pickingMode = PickingMode.Ignore;

            // the drawer of save slots: a click on a filled card loads it
            rmtDrawer.Clear();
            var head = Add(rmtDrawer, "rmt-drawer-head");
            Text(head, "운영 기록 서랍", "rm-l rmt-drawer-k");
            Text(head, $"칸 {OpsSaveStore.SlotCount}개", "rm-l rmt-drawer-k");
            for (int slot = 1; slot <= OpsSaveStore.SlotCount; slot++)
            {
                int n = slot;
                var s = n == latest ? saved : OpsSaveStore.Load(n);
                bool exists = OpsSaveStore.Exists(n);
                var card = Add(rmtDrawer, "rmt-slot");
                Text(card, n.ToString(), "rm-l rmt-slot-n");
                if (s != null)
                {
                    card.EnableInClassList("rmt-slot--last", n == latest);
                    Text(card, SlotSummary(s), "rm-l rmt-slot-main");
                    var at = OpsSaveStore.SavedAt(n);
                    Text(card, (n == latest ? "마지막 저장 · " : "") + (at != null ? $"{at.Value:M월 d일}" : "") +
                               (s.IsOver ? "" : $" · 기준 충족 {s.ClausesKeptNow}/{CharterInfo.Count}"), "rm-l rmt-slot-sub");
                    card.RegisterCallback<ClickEvent>(_ => LoadSlot(n));
                }
                else
                {
                    card.AddToClassList("rmt-slot--empty");
                    Text(card, exists ? "읽을 수 없는 기록" : "빈 칸", "rm-l rmt-slot-main");
                }
            }

            // LEVIATHAN's film on the saved city
            rmtFilm.Clear();
            var film = Film(rmtFilm, "대기 중");
            if (saved == null)
                FilmRow(film, 1, "이어서 운영할 기록", "저장된 운영이 없습니다", false);
            else
            {
                FilmRow(film, 1, "이어서 운영할 기록", $"{saved.Date:yyyy년 M월 d일} · 지구 {saved.Zones}곳 · 인구 {Population(saved.ManagedPopulation)}", false);
                var tense = Enumerable.Range(0, Society.Zones.Count).Where(saved.ZoneOpen).Where(z => saved.TensionStage(z) >= 2)
                    .OrderByDescending(z => saved.ZoneTension[z]).Take(2).ToList();
                FilmRow(film, 2, "긴장이 높은 지구", tense.Count == 0 ? "주의 단계 이상인 지구가 없습니다"
                    : string.Join(" · ", tense.Select(z => $"{Society.Zones[z].Name} {saved.ZoneTension[z]:0} {Tension.StageNames[saved.TensionStage(z)]}")),
                    tense.Any(z => saved.TensionStage(z) >= 3));
            }
            ZeroRoom(rmtNote);
            ZeroRoom(rmtDrawer);
            ZeroRoom(rmtFilm);
        }

        // ================================================================== briefing: the overseer's folder

        static readonly string[] BriefTitles = { "배경", "목표", "지금 도시", "운영 방법" };

        bool RoomBriefing(int page)
        {
            var content = OpenRoom("부임 브리핑", "세계연합 감독관실 · 섹터 알파");
            if (content == null)
                return false;
            var folder = Add(content, "rmb-folder");
            folder.pickingMode = PickingMode.Ignore;
            var left = Paper(folder, "rmb-page rmb-page--l");
            var right = Paper(folder, "rmb-page rmb-page--r");
            Add(left.parent, "rm-clip rmb-clip").pickingMode = PickingMode.Ignore;

            var tabs = Add(content, "rmb-tabs");
            for (int i = 0; i < BriefingPages; i++)
            {
                int at = i;
                var b = new Button(() => { sfx.Play(Cue.Click); ShowBriefing(at); }) { text = $"{i + 1}  {BriefTitles[i]}" };
                b.AddToClassList("rmb-tab");
                b.EnableInClassList("rmb-tab--on", i == page);
                tabs.Add(b);
            }

            Org(left, $"세계연합 · 도시 운영 AI 시험 · {page + 1} / {BriefingPages}");
            var film = Film(Add(folder, "rmb-film"), $"{session.Date:yyyy.MM.dd}");
            int year = Math.Max(2071, Math.Min(2075, session.Date.Year));
            switch (page)
            {
                case 0:
                {
                    Text(left, "섹터 알파와 리바이어던", "rm-l rm-h1");
                    foreach (var p in BriefBackgroundText())
                        Text(left, p, "rm-l rm-para rmb-para");
                    Sec(left, "이 서류철에 든 것");
                    foreach (var (k, v) in new[] { ("1쪽 배경", "도시와 리바이어던이 맡은 일"), ("2쪽 목표", "연말 판정 기준과 실패 조건"),
                                                  ("3쪽 지금 도시", "부임한 날의 지표와 지구"), ("4쪽 운영 방법", "화면에서 무엇을 누르는지") })
                        Wide(Row(left, k, v));
                    Org(right, "섹터 알파 · 시험 운영 개요");
                    Text(right, "도시는 이렇게 시작합니다", "rm-l rm-h1");
                    Wide(Row(right, "도시 규모", $"{session.Zones}개 지구 · 인구 {Population(session.ManagedPopulation)}"));
                    Wide(Row(right, "맡은 정책 분야", string.Join(" · ", session.OpenFields.Select(Policies.FieldName))));
                    Wide(Row(right, "시험 운영 기간", $"{OpsSession.Start:yyyy.MM} ~ {OpsSession.End.AddDays(-1):yyyy.MM} ({OpsTuning.Years}년)"));
                    var print = Add(right, "rm-print rmb-print");
                    var ph = Add(print, "rm-print-ph");
                    ph.style.backgroundImage = Kit4("still_admin");
                    Text(print, $"관리 지구 · {OpsSession.Start:yyyy년 M월}", "rm-l rmb-print-cap");
                    Tilt(print, -1.5f);
                    FilmRow(film, 1, "운영할 지구", $"{session.Zones}곳 · 인구 {Population(session.ManagedPopulation)}", false);
                    FilmRow(film, 2, "남은 운영 기간", $"{(OpsSession.End - session.Date).Days / 7}주", false);
                    break;
                }
                case 1:
                {
                    Text(left, "무엇을 지켜야 하는가", "rm-l rm-h1");
                    Text(left, BriefGoalLead, "rm-l rm-para rmb-para");
                    Sec(left, "연말 판정");
                    foreach (var (k, v, bad) in new[] { ("5개 충족", "권한 한 단계 상승, 행정력 상한 +30", false), ("4개 충족", "권한 한 단계 상승", false),
                                                      ("3개 충족", "권한 유지", false), ("2개 충족", "세계연합의 경고", true), ("1개 이하", "권한 한 단계 하락", true) })
                    {
                        var row = Row(left, k, v);
                        row[0].style.width = 110;
                        if (bad) row[0].AddToClassList("rmb-bad");
                    }
                    Sec(left, "운영이 끝나는 경우");
                    Text(Add(left, "rmb-end"), BriefEndRules, "rm-l rmb-end-text");

                    Org(right, $"공개 기준표 · 헌장 지표 · {year}년 열 강조");
                    Text(right, "해마다 높아지는 기준", "rm-l rm-h1");
                    float d1 = CharterInfo.Threshold(1, Charter.Development), d5 = CharterInfo.Threshold(5, Charter.Development);
                    Text(right, $"기준은 해마다 높아집니다. 도시 발전의 기준은 2071년 {d1:0}에서 2075년 {d5:0}까지 오르므로, 도시를 계속 지어 나가야 합니다.", "rm-l rm-para rmb-para");
                    var marks = ThresholdTable(right, year);
                    Text(right, "주민 신뢰는 분기 말 설문에서만 바뀝니다. 다른 지표는 매주 도시 상태에서 다시 읽습니다.", "rm-l rm-lead");
                    // the film: the reading with the least room above its line, the one furthest under it, what a judgment now would say
                    int n = 0;
                    var near = CharterInfo.All.Where(c => session.CharterValue(c) >= session.ThisYearThreshold(c))
                        .OrderBy(c => session.CharterValue(c) - session.ThisYearThreshold(c)).Take(1).ToList();
                    foreach (var c in near)
                    {
                        FilmRow(film, ++n, $"{CharterInfo.Name(c)} · 지금 값", $"{session.CharterValue(c):0} · 기준 {session.ThisYearThreshold(c):0}보다 {session.CharterValue(c) - session.ThisYearThreshold(c):0} 높음, 여유가 가장 적음", false);
                        Mark(marks[(int)c], n, false);
                    }
                    var under = CharterInfo.All.Where(c => session.CharterValue(c) < session.ThisYearThreshold(c))
                        .OrderByDescending(c => session.ThisYearThreshold(c) - session.CharterValue(c)).Take(1).ToList();
                    foreach (var c in under)
                    {
                        FilmRow(film, ++n, $"{CharterInfo.Name(c)} · 지금 값", $"{session.CharterValue(c):0} · 기준 {session.ThisYearThreshold(c):0}보다 {session.ThisYearThreshold(c) - session.CharterValue(c):0} 낮음", true);
                        Mark(marks[(int)c], n, true);
                    }
                    int kept = session.ClausesKeptNow;
                    FilmRow(film, ++n, "기준치 이상인 지표", $"{kept} / {CharterInfo.Count} · 지금 판정하면 {CharterInfo.Outcome(kept)}", kept <= 2);
                    Hand(left, "두 해 연속은 안 됩니다", 330, 770, InkRed);
                    break;
                }
                case 2:
                {
                    Text(left, "지금 도시", "rm-l rm-h1");
                    Text(left, BriefNowLead, "rm-l rm-para rmb-para");
                    Sec(left, "헌장 지표 · 지금");
                    int n = 0;
                    foreach (var c in CharterInfo.All)
                    {
                        float v = session.CharterValue(c), need = session.ThisYearThreshold(c);
                        var row = Row(left, CharterInfo.Name(c), $"현재 {v:0} · 올해 기준치 {need:0}", v >= need ? "" : "rm-bad");
                        Text(row, v >= need ? "충족" : "미달", "rm-l " + (v >= need ? "rm-ok" : "rm-no"));
                        if (v < need)
                        {
                            Mark(row, ++n, true);
                            FilmRow(film, n, CharterInfo.Name(c), $"{v:0} · 기준 {need:0}까지 {need - v:0}", true);
                        }
                    }
                    Sec(left, "자율성(실질)");
                    Text(left, BriefAutonomy, "rm-l rm-lead");

                    Org(right, "지구 긴장도 · 높은 순서");
                    Text(right, "긴장이 쌓이는 곳", "rm-l rm-h1");
                    foreach (var z in Enumerable.Range(0, Society.Zones.Count).Where(session.ZoneOpen).OrderByDescending(z => session.ZoneTension[z]).Take(6))
                    {
                        int st = session.TensionStage(z);
                        var row = Row(right, Society.Zones[z].Name, $"{session.ZoneTension[z]:0} · {Tension.StageNames[st]}", st >= 3 ? "rm-bad" : "");
                        row[0].style.width = 150;
                    }
                    Text(right, $"긴장도가 {Tension.SpreadFrom:0}을 넘은 지구는 이웃 지구의 긴장도도 올립니다.", "rm-l rm-lead");
                    if (n == 0)
                        FilmRow(film, ++n, "헌장 지표", "다섯 지표가 모두 올해 기준치 이상입니다", false);
                    FilmRow(film, ++n, "자율성(실질)", $"{session.Autonomy:0} · 리바이어던만 보는 값", false);
                    break;
                }
                default:
                {
                    var items = BriefHowItems();
                    Text(left, "운영 방법", "rm-l rm-h1");
                    Org(right, "운영 방법 · 이어서");
                    Text(right, "자원과 시간", "rm-l rm-h1");
                    for (int i = 0; i < items.Count; i++)
                    {
                        var item = Add(i < 3 ? left : right, "rmb-item");
                        Text(item, items[i].title, "rm-l rmb-item-t");
                        Text(item, items[i].text, "rm-l rmb-item-d");
                    }
                    FilmRow(film, 1, "동시에 시행할 수 있는 정책", $"{session.Slots}개", false);
                    FilmRow(film, 2, "행정력 · 정보", $"{session.Energy:0} / {session.EnergyCap:0} · 정보 {session.Info:0}", false);
                    break;
                }
            }
            Text(left, $"— {page * 2 + 1} —", "rm-l rmb-num");
            Text(right, $"— {page * 2 + 2} —", "rm-l rmb-num");

            var keys = Add(content, "rmb-keys rm-btnrow");
            void Key(string text, Action act, bool press)
            {
                var b = new Button(() => { sfx.Play(Cue.Click); act(); }) { text = text };
                b.AddToClassList(press ? "rm-press" : "rm-btn");
                keys.Add(b);
            }
            if (page > 0)
                Key("‹ 이전 쪽", () => ShowBriefing(page - 1), false);
            if (page < BriefingPages - 1)
            {
                Key(tutorAhead ? "브리핑 건너뛰기" : "건너뛰기", FinishBriefing, false);
                Key("다음 쪽 ›", () => ShowBriefing(page + 1), true);
            }
            else if (tutorAhead)
                Key("튜토리얼 시작", FinishBriefing, true);
            else
            {
                Key("바로 시작", FinishBriefing, false);
                Key("화면 안내 보기", () => { CloseOverlay(); StartTour(); }, true);
            }
            return true;
        }

        static void Wide(VisualElement row) => row[0].style.width = 150;

        // the public table of lines, the year's column marked; returns each reading's row (for number marks)
        static VisualElement[] ThresholdTable(VisualElement parent, int year)
        {
            var head = Add(parent, "rmb-th rmb-th--head");
            Text(head, "지표", "rm-l rmb-th-name");
            for (int y = 2071; y <= 2075; y++)
                Text(head, y.ToString(), "rm-l rmb-th-n" + (y == year ? " rmb-th-n--now" : ""));
            var rows = new VisualElement[CharterInfo.Count];
            foreach (var c in CharterInfo.All)
            {
                var row = Add(parent, "rmb-th");
                Text(row, CharterInfo.Name(c), "rm-l rmb-th-name");
                for (int y = 2071; y <= 2075; y++)
                    Text(row, $"{CharterInfo.Threshold(y - 2070, c):0}", "rm-l rmb-th-n rm-num" + (y == year ? " rmb-th-n--now" : ""));
                rows[(int)c] = row;
            }
            return rows;
        }

        // ================================================================== help: the operating manual

        static readonly Color[] HelpTabColors =
        {
            new Color32(230, 208, 158, 255), new Color32(216, 201, 154, 255), new Color32(232, 167, 154, 255), new Color32(185, 207, 168, 255),
            new Color32(168, 196, 207, 255), new Color32(200, 184, 160, 255), new Color32(217, 168, 176, 255), new Color32(184, 176, 208, 255),
            new Color32(207, 207, 184, 255),
        };

        bool RoomHelp()
        {
            var content = OpenRoom("운영 지침서", "리바이어던 운영 규칙 · 아홉 장");
            if (content == null)
                return false;
            int t = helpTopic;
            var binder = Add(content, "rmh-binder");
            binder.pickingMode = PickingMode.Ignore;
            var left = Paper(binder, "rmh-page rmh-page--l");
            var right = Paper(binder, "rmh-page rmh-page--r");
            foreach (var y in new[] { 70f, 380f, 690f })
                Add(binder, "rmh-ring").style.top = y;

            var tabs = Add(content, "rmh-tabs");
            for (int i = 0; i < HelpTopics.Length; i++)
            {
                int at = i;
                var b = new Button(() => { sfx.Play(Cue.Click); helpTopic = at; RoomHelp(); }) { text = $"{i + 1}  {HelpTopics[i]}" };
                b.AddToClassList("rmh-tab");
                b.EnableInClassList("rmh-tab--on", i == t);
                b.style.backgroundColor = HelpTabColors[i];
                tabs.Add(b);
            }

            // left: the chapter's text, as the old window wrote it
            Org(left, $"제{t + 1}장 · {HelpTopics[t]}");
            Text(left, HelpTopics[t], "rm-l rm-h1");
            var scroll = new ScrollView();
            scroll.AddToClassList("rmh-scroll");
            left.Add(scroll);
            HelpBody(scroll.contentContainer, t);
            scroll.contentContainer.Query<Label>().ForEach(l =>
            {
                l.AddToClassList("rm-l");
                if (l.style.color.keyword == StyleKeyword.Undefined)
                {
                    var c = l.style.color.value;
                    if (c == Good) l.style.color = InkGreen;
                    else if (c == Caution) l.style.color = InkBrown;
                }
            });

            // right: the city now, read against this chapter
            Org(right, $"제{t + 1}장 · 지금 도시");
            Text(right, "지금 도시에서는", "rm-l rm-h1");
            if (t == 1)
                ThresholdTable(right, Math.Max(2071, Math.Min(2075, session.Date.Year)));
            if (t == 2)
                StageRuler(right);
            var film = Film(Add(right, "rmh-film"), $"{session.Date:yyyy.MM.dd}", "rm-film--block");
            var rows = HelpNow(t);
            for (int i = 0; i < rows.Count; i++)
                FilmRow(film, i + 1, rows[i].what, rows[i].value, rows[i].bad);
            var stamp = Text(right, "감독관 확인", "rm-l rm-stamp");
            stamp.pickingMode = PickingMode.Ignore;

            var keys = Add(content, "rmh-keys rm-btnrow");
            void Key(string text, Action act, bool press)
            {
                var b = new Button(() => { sfx.Play(Cue.Click); act(); }) { text = text };
                b.AddToClassList(press ? "rm-press" : "rm-btn");
                keys.Add(b);
            }
            Key("브리핑 다시 보기", () => { CloseOverlay(); ShowIntro(); }, false);
            Key("화면 안내 다시 보기", () => { CloseOverlay(); StartTour(); }, false);
            Key("닫기", CloseOverlay, true);
            return true;
        }

        // the tension scale as a printed ruler: five stages, the spread / spark / lost lines, the hottest district marked 1
        void StageRuler(VisualElement parent)
        {
            var ruler = Add(parent, "rmh-ruler");
            foreach (var (at, text) in new[] { (Tension.SpreadFrom, $"이웃으로 번짐 {Tension.SpreadFrom:0}"), (Tension.SparkAt, $"집단 행동 조짐 {Tension.SparkAt:0}"), (Tension.LostAt, $"통제 불능 {Tension.LostAt:0}") })
            {
                var ev = Text(ruler, text, "rm-l rmh-ev" + (at == Tension.SparkAt ? " rmh-ev--2" : ""));
                ev.style.left = Length.Percent(at);
                ev.style.translate = new Translate(Length.Percent(at >= 100f ? -100f : -50f), 0);
                var tick = Add(ruler, "rmh-ev-tick");
                tick.style.left = Length.Percent(at);
            }
            var bar = Add(ruler, "rmh-bar");
            for (int i = 0; i < Tension.StageNames.Length; i++)
            {
                Text(bar, Tension.StageNames[i], "rm-l rmh-seg rmh-seg--" + i);
            }
            for (int v = 0; v <= 100; v += 20)
            {
                var n = Text(ruler, v.ToString(), "rm-l rmh-tk rm-num");
                n.style.left = Length.Percent(v);
                n.style.translate = new Translate(Length.Percent(v == 100 ? -100f : v == 0 ? 0f : -50f), 0);
            }
            int hot = Enumerable.Range(0, Society.Zones.Count).Where(session.ZoneOpen).OrderByDescending(z => session.ZoneTension[z]).DefaultIfEmpty(-1).First();
            if (hot >= 0)
            {
                var mk = Mark(ruler, 1, session.TensionStage(hot) >= 3);
                mk.AddToClassList("rmh-ruler-mk");
                mk.style.left = Length.Percent(Mathf.Clamp(session.ZoneTension[hot], 0f, 100f));
            }
        }

        List<(string what, string value, bool bad)> HelpNow(int topic)
        {
            var rows = new List<(string, string, bool)>();
            var open = Enumerable.Range(0, Society.Zones.Count).Where(session.ZoneOpen).ToList();
            switch (topic)
            {
                case 0:
                    rows.Add(("오늘", $"{session.Date:yyyy년 M월 d일} · 권한 {session.Stage}단계", false));
                    rows.Add(("기준치 이상인 헌장 지표", $"{session.ClausesKeptNow} / {CharterInfo.Count}", session.ClausesKeptNow <= 2));
                    rows.Add(("시험 운영이 끝나는 날", $"{OpsSession.End.AddDays(-1):yyyy년 M월 d일}", false));
                    break;
                case 1:
                    rows.Add(("기준치 이상인 헌장 지표", $"{session.ClausesKeptNow} / {CharterInfo.Count} · 지금 판정하면 {CharterInfo.Outcome(session.ClausesKeptNow)}", session.ClausesKeptNow <= 2));
                    foreach (var c in CharterInfo.All.Where(c => session.CharterValue(c) < session.ThisYearThreshold(c)).Take(2))
                        rows.Add((CharterInfo.Name(c), $"{session.CharterValue(c):0} · 기준 {session.ThisYearThreshold(c):0}까지 {session.ThisYearThreshold(c) - session.CharterValue(c):0}", true));
                    break;
                case 2:
                {
                    int hot = open.OrderByDescending(z => session.ZoneTension[z]).DefaultIfEmpty(-1).First();
                    if (hot < 0) break;
                    float th = session.ZoneTension[hot];
                    rows.Add(($"가장 높은 지구 · {Society.Zones[hot].Name}", $"{th:0} · {Tension.StageNames[session.TensionStage(hot)]}", session.TensionStage(hot) >= 3));
                    var over = open.Where(z => session.ZoneTension[z] > Tension.SpreadFrom).ToList();
                    rows.Add(($"{Tension.SpreadFrom:0}을 넘어 이웃으로 번지는 지구", over.Count == 0 ? "없습니다" : string.Join(" · ", over.Select(z => Society.Zones[z].Name)), over.Count > 0));
                    rows.Add(($"집단 행동 조짐({Tension.SparkAt:0})까지", th >= Tension.SparkAt ? "이미 넘었습니다" : $"가장 높은 지구에서 {Tension.SparkAt - th:0} 남음", th >= Tension.SparkAt));
                    break;
                }
                case 3:
                    rows.Add(("시행 중인 정책", $"{session.Active.Count} / {session.Slots}", false));
                    rows.Add(("정책을 켜고 끄기", session.PolicyWindowOpen ? "지금 바꿀 수 있습니다" : "다음 결산 직후에 바꿀 수 있습니다", false));
                    break;
                case 4:
                {
                    var cur = Research.Get(session.CurrentResearch);
                    rows.Add(("진행 중인 연구", cur == null ? "없습니다 · 연구 화면에서 고르십시오" : cur.Name, cur == null));
                    rows.Add(("마친 연구", $"{session.Done.Count}개", false));
                    break;
                }
                case 5:
                    rows.Add(("지은 시설", $"{session.Built.Count}곳", false));
                    rows.Add(("지구마다 지을 수 있는 자리", $"{session.ZoneSlots}곳", false));
                    break;
                case 6:
                {
                    var c = session.NextCrisis;
                    if (c == null)
                        rows.Add(("다음 예고된 위기", "아직 조짐이 없습니다", false));
                    else
                    {
                        float ready = c.Readiness(session);
                        rows.Add(("다음 예고된 위기", $"{c.Title} · {c.Date:M월 d일} · 준비도 {ready * 100f:0}%", ready < 0.5f));
                        rows.Add(("대비에 도움이 되는 것", c.Prepare, false));
                    }
                    break;
                }
                case 7:
                    foreach (var g in session.Goals.Take(2))
                        rows.Add((Goals.Get(g.Id).Title, session.ProgressOf(g).Text, false));
                    if (rows.Count == 0)
                        rows.Add(("받은 지시", "지금 받은 세계연합 지시가 없습니다", false));
                    break;
                default:
                    rows.Add(("행정력", $"{session.Energy:0} / {session.EnergyCap:0}", session.Energy < 20f));
                    rows.Add(("정보", $"{session.Info:0}", false));
                    rows.Add(("다음 결산", $"{new DateTime(session.Date.Year, session.Date.Month, 1).AddMonths(1):M월 d일}", false));
                    break;
            }
            if (rows.Count == 0)
                rows.Add(("판독", "이 장에 맞는 판독값이 없습니다", false));
            return rows;
        }

        // ================================================================== resident scene: the camera and the transcript

        bool RoomScene(SceneDef def)
        {
            var a = Residents.Get(def.A);
            var b = Residents.Get(def.B);
            if (a == null || b == null)
                return false;
            var content = OpenRoom("주민 장면", $"{a.Name}의 이야기 · {def.Step}장");
            if (content == null)
                return false;

            // the office camera: both speakers in black and white
            var cam = Add(content, "rms-cam");
            foreach (var (r, side) in new[] { (a, "l"), (b, "r") })
            {
                var f = Add(cam, "rms-cam-face rms-cam-face--" + side);
                var tex = Kit4("face_" + r.Id) ?? PixelArt.Load($"Cast/{r.Id}_neutral");   // the black-and-white print
                if (tex != null) f.style.backgroundImage = tex;
            }
            Add(cam, "rm-scan").pickingMode = PickingMode.Ignore;
            Text(cam, "● REC · 관찰 카메라", "rm-l rms-rec");
            Text(cam, $"{Society.Zones[Society.HomeOf(a.Id)].Name} · {session.Date:yyyy.MM.dd} {ClockText()}", "rm-l rms-loc");

            // the transcript, typed line by line; a click on it shows the next line
            var tr = Paper(content, "rms-tr");
            Org(tr, "녹취록 · 관찰 기록");
            Text(tr, def.Title, "rm-l rm-h1");
            Text(tr, $"{a.Name}의 이야기 · {def.Step}장 · {a.Name}, {b.Name}", "rm-l rm-lead");
            var lines = new ScrollView();
            lines.AddToClassList("rms-lines");
            tr.Add(lines);
            var waiting = Hand(tr, "", 400, 590, InkRed);
            waiting.AddToClassList("rms-wait");

            // the two photos pinned beside it, the film under them
            int n = 0;
            foreach (var r in new[] { a, b })
            {
                var ph = Add(content, "rms-photo rms-photo--" + (r == a ? "a" : "b"));
                var img = Add(ph, "rms-photo-img");
                var face = Kit4("face_" + r.Id) ?? PixelArt.Load($"Cast/{r.Id}_neutral");
                if (face != null) img.style.backgroundImage = face;
                Text(ph, $"{r.Name} · {r.Job}", "rm-l rms-photo-cap");
                Pin(ph, 80, 2);
                Mark(ph, ++n, session.Dominant(r.Id) == (int)Stance.Resistance).AddToClassList("rm-mk--photo");
            }
            var film = Film(content, ClockText(), "rms-film");
            FilmRow(film, 1, $"{a.Name}의 입장", StanceTrail(a.Id), session.Dominant(a.Id) == (int)Stance.Resistance);
            FilmRow(film, 2, $"{b.Name}의 입장", StanceTrail(b.Id), session.Dominant(b.Id) == (int)Stance.Resistance);

            var foot = Add(content, "rms-answers");
            int at = 0;
            Label current = null;
            IVisualElementScheduledItem typing = null;
            string full = "";
            void ShowAnswers()
            {
                foot.Clear();
                waiting.text = def.Options.Count > 0 ? "대답 기다리는 중" : "";
                if (def.Options.Count == 0)
                {
                    Text(foot, def.Note ?? "", "rm-l rms-note");
                    var row = Add(foot, "rm-btnrow");
                    var end = new Button(() => ChooseScene(-1)) { text = "기록 종료", name = "tut-scene--1" };   // the tutorial points at it
                    end.AddToClassList("rm-press");
                    row.Add(end);
                    return;
                }
                var baseline = session.CharterAhead(new Delta(), OpsTuning.ImpactWeeks);
                float real = session.Indices[Index.AutonomyReal];
                bool warned = false;
                for (int i = 0; i < def.Options.Count; i++)
                {
                    int pick = i;
                    var option = def.Options[i];
                    var key = new Button(() => ChooseScene(pick)) { name = "tut-scene-" + i };
                    key.AddToClassList("rms-key");
                    Text(key, OpsEvents.TagName(option.Tag), "rm-l rm-tag rm-tag--" + option.Tag.ToString().ToLowerInvariant());
                    Text(key, option.Label, "rm-l rms-key-label");
                    var fx = session.CharterImpact(option.Effect * OpsTuning.EventScale, OpsTuning.ImpactWeeks, baseline);
                    string text = ImpactText(fx);
                    Text(key, text.Length > 0 ? text : "모든 지표의 변화가 1 미만", "rm-l rms-key-fx");
                    float auto = fx[fx.Length - 1];
                    if (!warned && auto <= -0.5f)
                    {
                        warned = true;
                        FilmRow(film, 3, $"[{OpsEvents.TagName(option.Tag)}] {option.Label}", $"자율성(실질) {real:0} → {real + auto:0}", true);
                        Mark(key, 3, true);
                    }
                    foot.Add(key);
                }
                Text(foot, $"효과는 {OpsTuning.ImpactWeeks}주 뒤 헌장 지표로 예측한 값입니다.", "rm-l rms-note");
                ZeroRoom(film);
            }
            void Next()
            {
                if (typing != null && current != null && current.text != full)
                {
                    typing.Pause();
                    current.text = full;
                    return;
                }
                if (at >= def.Lines.Count)
                    return;
                var line = def.Lines[at++];
                var row = Add(lines.contentContainer, "rms-line");
                Text(row, (line.Who == 0 ? a : b).Name, "rm-l rms-line-who");
                current = Text(row, "", "rm-l rms-line-text");
                full = line.Text;
                int shown = 0;
                typing?.Pause();
                var label = current;
                typing = label.schedule.Execute(() =>
                {
                    shown = Math.Min(full.Length, shown + 2);
                    label.text = full.Substring(0, shown);
                }).Every(24).Until(() => shown >= full.Length);
                lines.schedule.Execute(() => lines.scrollOffset = new Vector2(0f, float.MaxValue)).StartingIn(30);
                sfx?.Play(Cue.Select, 0.5f);
                if (at >= def.Lines.Count)
                    ShowAnswers();
            }
            tr.RegisterCallback<ClickEvent>(_ => Next());
            var nextRow = Add(foot, "rm-btnrow rms-next");
            Text(nextRow, "녹취록을 누르면 다음 줄로 넘어갑니다", "rm-l rms-note");
            var next = new Button(Next) { text = "다음 줄 ▶", name = "tut-next" };
            next.AddToClassList("rm-press");
            nextRow.Add(next);
            Next();
            return true;
        }

        bool RoomSceneResult(SceneDef def, string result, Dictionary<string, int> before)
        {
            var content = OpenRoom("장면 기록", def.Title);
            if (content == null)
                return false;
            var res = Add(content, "rm-res");
            var paper = Paper(res, "rm-res-paper");
            Org(paper, "세계연합 감독국 · 섹터 알파 관제실 · 관찰 기록");
            Text(paper, $"{session.Date:yyyy-MM-dd} {ClockText()}", "rm-l rm-code");
            Text(paper, def.Title, "rm-l rm-h1");
            Text(paper, result, "rm-l rm-para");
            Sec(paper, "입장 변화");
            var film = Film(Add(res, "rm-res-side"), ClockText(), "rm-film--block");
            int n = 0;
            foreach (var pair in before ?? new Dictionary<string, int>())
            {
                var r = Residents.Get(pair.Key);
                if (r == null) continue;
                int now = session.Dominant(pair.Key);
                bool changed = now != pair.Value;
                var row = Row(paper, r.Name, changed ? $"{OpsSession.StanceLabel(pair.Value)} → {OpsSession.StanceLabel(now)}" : $"{OpsSession.StanceLabel(now)} · 그대로",
                    changed && now == (int)Stance.Resistance ? "rm-bad" : "");
                bool bad = now == (int)Stance.Resistance;
                Mark(row, ++n, bad);
                FilmRow(film, n, $"{r.Name}의 입장", StanceTrail(pair.Key), bad);
            }
            var foot = Add(paper, "rm-btnrow");
            foot.style.marginTop = 22;
            var ok = new Button(() =>
            {
                CloseOverlay();
                if (session.IsOver)
                    ShowEnd();
            }) { text = "확인", name = "tut-ok" };
            ok.AddToClassList("rm-press");
            foot.Add(ok);
            var stamp = Text(paper, "기록 완료", "rm-l rm-stamp");
            stamp.style.right = 200;
            stamp.style.bottom = 30;
            return true;
        }

        // ================================================================== the year's judgment: the World Union's letter

        void ShowRoomJudgment(MonthlyReport r)
        {
            var j = r?.Year;
            if (j == null)
                return;
            var content = OpenRoom("연말 판정", $"{j.Year + 1}년 1월 1일 · 세계연합 기송관 도착");
            if (content == null)
                return;
            Add(content, "rmj-tube").pickingMode = PickingMode.Ignore;
            Add(content, "rmj-can").pickingMode = PickingMode.Ignore;

            int kept = j.KeptCount, change = CharterInfo.StageChange(kept);
            int stageBefore = Mathf.Clamp(session.Stage - change, 1, OpsTuning.MaxStage);
            var letter = Paper(content, "rmj-letter");
            Text(letter, "WORLD UNION · 도시 운영 AI 시험 위원회", "rm-l rmj-wu");
            Text(letter, $"{j.Year}년 운영 판정서", "rm-l rmj-h");
            Text(letter, $"WU-SA-{j.Year}-J · 섹터 알파 · 수신: 리바이어던, 감독관 윤재희", "rm-l rmj-no");
            Text(letter, $"위원회는 {j.Year}년 12월 말의 헌장 지표를 공개 기준표와 비교하였습니다. 기준치 이상인 지표의 수에 따라 운영 권한을 아래와 같이 정합니다.", "rm-l rm-para");

            var head = Add(letter, "rmj-tr rmj-tr--head");
            foreach (var (text, cls) in new[] { ("헌장 지표", "rmj-c-name"), ("12월 말", "rmj-c-n"), ($"{j.Year} 기준", "rmj-c-n"), ("판정", "rmj-c-ok"), ("12월에 가장 크게 움직인 요소", "rmj-c-why") })
                Text(head, text, "rm-l " + cls);
            int worst = -1; float worstGap = 0f;
            foreach (var c in CharterInfo.All)
            {
                int k = (int)c;
                bool ok = j.Kept(c);
                if (!ok && j.Needed[k] - j.Values[k] > worstGap) { worstGap = j.Needed[k] - j.Values[k]; worst = k; }
                var row = Add(letter, "rmj-tr" + (ok ? "" : " rmj-tr--miss"));
                Text(row, CharterInfo.Name(c), "rm-l rmj-c-name");
                Text(row, $"{j.Values[k]:0}", "rm-l rmj-c-n rm-num");
                Text(row, $"{j.Needed[k]:0}", "rm-l rmj-c-n rm-num");
                var cell = Add(row, "rmj-c-ok");
                Text(cell, ok ? "충족" : "미달", "rm-l " + (ok ? "rm-ok" : "rm-no"));
                Text(row, TopPart(r, k, r.CharterAfter[k] - r.CharterBefore[k]) ?? "-", "rm-l rmj-c-why");
            }

            string verdict = session.IsOver ? "세계연합이 운영 권한을 회수합니다."
                : change > 0 && session.Stage > stageBefore ? $"운영 권한을 {stageBefore}단계에서 {session.Stage}단계로 올립니다."
                : change < 0 ? $"운영 권한을 {stageBefore}단계에서 {session.Stage}단계로 내립니다."
                : kept <= 2 ? "세계연합이 경고합니다. 다음 해에도 2개 이하이면 권한을 회수합니다."
                : $"운영 권한을 {session.Stage}단계로 유지합니다.";
            var sum = Add(letter, "rmj-sum");
            Text(sum, $"{kept} / {CharterInfo.Count}", "rm-l rmj-sum-n rm-num");
            Text(sum, $"다섯 지표 가운데 {kept}개가 기준치 이상입니다.\n{verdict}", "rm-l rmj-sum-t");
            if (worst >= 0)
                Hand(sum, $"{CharterInfo.Name((Charter)worst)} {worstGap:0} 부족", 600, 44, InkRed);
            if (j.Year < 2075)
                Text(letter, $"{j.Year + 1}년 기준표는 " + string.Join(", ", CharterInfo.All.Select(c => $"{CharterInfo.Name(c)} {CharterInfo.Threshold(j.Year + 1 - 2070, c):0}")) +
                             $"입니다. 다음 판정은 {j.Year + 2}년 1월 1일입니다.", "rm-l rm-para");
            var sign = Text(letter, $"위원장 대행 · 세계연합 도시 운영 AI 시험 위원회\n{j.Year + 1}년 1월 1일, 제네바", "rm-l rmj-sign");
            sign.pickingMode = PickingMode.Ignore;
            var stamp = Add(letter, "rmj-stamp");
            stamp.pickingMode = PickingMode.Ignore;
            Text(stamp, "권한", "rm-l rmj-stamp-t");
            Text(stamp, session.Stage.ToString(), "rm-l rmj-stamp-n");
            Text(stamp, session.IsOver ? "회수" : change > 0 ? "단계 승인" : change < 0 ? "단계 하향" : kept <= 2 ? "단계 · 경고" : "단계 유지", "rm-l rmj-stamp-t");
            Tilt(stamp, -12f);

            // right: the brass dial of the stage, LEVIATHAN's film, the keys
            var side = Add(content, "rmj-side");
            var dial = new StageDial(stageBefore, session.Stage, OpsTuning.MaxStage);
            dial.AddToClassList("rmj-dial");
            side.Add(dial);
            Text(side, stageBefore == session.Stage ? $"운영 권한 · {session.Stage}단계" : $"운영 권한 · {stageBefore} → {session.Stage}단계", "rm-l rmj-dial-cap");
            var film = Film(side, $"{j.Year + 1}.01.01", "rm-film--block");
            int n = 0;
            foreach (var c in CharterInfo.All.Where(c => !j.Kept(c)).Take(2))
                FilmRow(film, ++n, "미달한 지표", $"{CharterInfo.Name(c)} {j.Values[(int)c]:0} · 기준보다 {j.Needed[(int)c] - j.Values[(int)c]:0} 낮음", true);
            if (j.Year < 2075)
            {
                var gap = CharterInfo.All.Select(c => (c, need: CharterInfo.Threshold(j.Year + 1 - 2070, c), now: session.CharterValue(c)))
                    .OrderByDescending(x => x.need - x.now).First();
                if (gap.need > gap.now)
                    FilmRow(film, ++n, $"{j.Year + 1}년 기준과 지금 값", $"{CharterInfo.Name(gap.c)} {gap.now:0} → 기준 {gap.need:0} · {gap.need - gap.now:0} 부족", false);
            }
            if (!string.IsNullOrEmpty(r.Unlock))
                FilmRow(film, ++n, "새 권한으로 열리는 것", r.Unlock, false);
            if (n == 0)
                FilmRow(film, ++n, "판독", "다섯 지표가 모두 기준치 이상이었습니다", false);
            var keys = Add(side, "rmj-keys");
            var close = new Button(() =>
            {
                sfx.Play(Cue.Click);
                CloseOverlay();
                if (session.IsOver)
                    ShowEnd();
            }) { text = "판정 확인" };
            close.AddToClassList("rm-press");
            keys.Add(close);
            var table = new Button(() => { sfx.Play(Cue.Click); CloseOverlay(); ShowHelp(1); }) { text = "올해 기준표 보기" };
            table.AddToClassList("rm-btn");
            keys.Add(table);
            sfx.Play(Cue.Assign);
        }

        // ================================================================== the report's 시민 반응 tab

        void RoomReportPeople(VisualElement body, MonthlyReport r, bool pending)
        {
            RoomSheet();
            var q = Add(body, "rmq");
            int start = (r.Month - OpsSession.Start).Days, end = (r.Month.AddMonths(1) - OpsSession.Start).Days;
            int count = Math.Min(r.GroupsAfter.Length, r.GroupsBefore.Length);
            var deltas = Enumerable.Range(0, count).Select(g => r.GroupsAfter[g] - r.GroupsBefore[g]).ToList();
            int fall = count == 0 ? -1 : Enumerable.Range(0, count).OrderBy(g => deltas[g]).First();
            int rise = count == 0 ? -1 : Enumerable.Range(0, count).OrderByDescending(g => deltas[g]).First();
            var low = Enumerable.Range(0, count).Where(g => r.GroupsAfter[g] < 40f).ToList();

            // the film's rows first, so the sheets can carry the same numbers
            var film = new List<(string what, string value, bool bad)>();
            int fallMark = 0, riseMark = 0, peopleMark = 0, lowMark = 0;
            if (fall >= 0 && deltas[fall] < -0.5f)
            {
                film.Add(("가장 크게 떨어진 집단", $"{Society.GroupDefs[fall].Name} {r.GroupsAfter[fall]:0} · 지난달보다 {-deltas[fall]:0} 낮음 · 원인 {GroupCause(fall, deltas[fall])}", true));
                fallMark = film.Count;
            }
            if (rise >= 0 && deltas[rise] > 0.5f)
            {
                film.Add(("가장 크게 오른 집단", $"{Society.GroupDefs[rise].Name} {r.GroupsAfter[rise]:0} · 지난달보다 {deltas[rise]:0} 높음", false));
                riseMark = film.Count;
            }
            var changes = session.StanceLog.Where(c => c.Day >= start && c.Day < end).GroupBy(c => c.Id).Select(g => g.Last()).ToList();
            film.Add(("입장이 바뀐 주민", changes.Count == 0 ? "이번 달에는 없습니다"
                : $"{changes.Count}명 · " + string.Join(", ", changes.GroupBy(c => c.To).Select(g => $"{OpsSession.StanceLabel(g.Key)} {g.Count()}")), changes.Any(c => c.To == (int)Stance.Resistance)));
            peopleMark = film.Count;
            if (low.Count > 0)
            {
                film.Add(("만족도 40 아래인 집단", string.Join(" · ", low.Select(g => Society.GroupDefs[g].Name)) + " · 많이 사는 지구의 긴장도가 오릅니다", true));
                lowMark = film.Count;
            }

            // five survey sheets
            var groups = Add(q, "rmq-groups");
            float[] tilt = { -1f, 1.2f, -0.6f, 0.8f, -1.2f };
            for (int g = 0; g < count; g++)
            {
                float after = r.GroupsAfter[g], d = deltas[g];
                var p = Paper(groups, "rmq-grp");
                Tilt(p.parent, tilt[g % tilt.Length]);
                p.EnableInClassList("rmq-grp--bad", after < 40f);
                Org(p, $"집단 설문 · {g + 1} / {count}");
                var name = Add(p, "rmq-name-row");
                Text(name, Society.GroupDefs[g].Name, "rm-l rmq-name");
                if (g == fall && fallMark > 0) Mark(name, fallMark, true);
                else if (g == rise && riseMark > 0) Mark(name, riseMark, false);
                if (lowMark > 0 && g == low[0] && g != fall) Mark(name, lowMark, true);
                var big = Add(p, "rmq-big-row");
                Text(big, $"{after:0}", "rm-l rmq-big rm-num");
                Text(big, Math.Abs(d) < 0.5f ? "변화 없음" : $"{(d > 0 ? "▲" : "▼")} {Math.Abs(d):0}", "rm-l rmq-d " + (Math.Abs(d) < 0.5f ? "" : d > 0 ? "rm-good" : "rm-bad"));
                var bar = Add(p, "rmq-bar");
                Add(bar, "rmq-bar-fill").style.width = Length.Percent(Mathf.Clamp(after, 0f, 100f));
                Add(bar, "rmq-bar-line").style.left = Length.Percent(40f);
                int home = Enumerable.Range(0, Society.Zones.Count).Where(session.ZoneOpen)
                    .OrderByDescending(z => (Society.Zones[z].Mix != null && g < Society.Zones[z].Mix.Length ? Society.Zones[z].Mix[g] : 0f) * session.ZonePop[z]).DefaultIfEmpty(-1).First();
                Wide2(Row(p, "많이 사는 곳", home >= 0 ? Society.Zones[home].Name : "-"));
                Wide2(Row(p, "가장 큰 원인", GroupCause(g, d)));
            }

            var low2 = Add(q, "rmq-low");
            // residents whose stance changed this month, as pinned photos with a tag
            var people = Add(low2, "rmq-people");
            var ph = Add(people, "rmq-h-row");
            Text(ph, "입장이 바뀐 주민", "rm-l rmq-h");
            Mark(ph, peopleMark, changes.Any(c => c.To == (int)Stance.Resistance));
            var photos = Add(people, "rmq-photos");
            if (changes.Count == 0)
                Text(Paper(photos, "rmq-none"), "이번 달에는 입장이 바뀐 주민이 없습니다.", "rm-l rm-lead");
            int pi = 0;
            foreach (var c in changes.Take(3))
            {
                var res = Residents.Get(c.Id);
                if (res == null) continue;
                var card = Add(photos, "rmq-who");
                Tilt(card, pi % 2 == 0 ? -2.5f : 2f);
                var img = Add(card, "rmq-who-img");
                var face = Kit4("face_" + res.Id);
                if (face != null) img.style.backgroundImage = face;
                Text(card, res.Name, "rm-l rmq-who-name");
                Text(card, $"{Society.Zones[Society.HomeOf(res.Id)].Name} · {OpsSession.StanceLabel(c.From)} → {OpsSession.StanceLabel(c.To)}", "rm-l rmq-who-sub");
                var tag = Text(card, OpsSession.StanceLabel(c.To), "rm-l rmq-who-tag");
                tag.style.backgroundColor = StanceInk(c.To);
                Pin(card, 86, 2);
                card.RegisterCallback<ClickEvent>(_ => ShowResident(res.Id));
                card.tooltip = c.Reason;
                pi++;
            }

            // words heard in the street this month
            var talk = Add(low2, "rmq-talk");
            Text(talk, "거리에서 들은 말", "rm-l rmq-h");
            var slips = Add(talk, "rmq-slips");
            var heard = session.Overheard.Where(o => o.Day >= start && o.Day < end).Reverse().Take(4).ToList();
            if (heard.Count == 0)
                Text(Paper(slips, "rmq-slip"), "이번 달에는 엿들은 말이 없습니다.", "rm-l rm-lead");
            int si = 0;
            foreach (var o in heard)
            {
                var def = Story.TalkOf(o.Id);
                if (def == null || def.Lines.Count == 0) continue;
                var line = def.Lines[0];
                var who = Residents.Get(line.Who == 0 ? def.A : def.B);
                var slip = Paper(slips, "rmq-slip");
                Tilt(slip.parent, si % 2 == 0 ? -1.2f : 1f);
                Text(slip, $"\"{line.Text}\"", "rm-l rmq-quote");
                Text(slip, $"{who?.Name} · {(who != null ? Society.Zones[Society.HomeOf(who.Id)].Name : "")} · {OpsSession.Start.AddDays(o.Day):M월 d일}", "rm-l rmq-quote-who");
                si++;
            }

            // LEVIATHAN's film and the keys
            var side = Add(low2, "rmq-side");
            var f = Film(side, $"{r.Month:yyyy-MM} 말일", "rm-film--block");
            for (int i = 0; i < film.Count; i++)
                FilmRow(f, i + 1, film[i].what, film[i].value, film[i].bad);
            var keys = Add(side, "rm-btnrow rmq-keys");
            var sum = new Button(() => { sfx.Play(Cue.Click); subPage[Page.Report] = 0; RenderPage(); }) { text = "요약으로" };
            sum.AddToClassList("rm-btn");
            keys.Add(sum);
            var file = new Button(() => { sfx.Play(Cue.Click); GoTo(Page.Citizens); }) { text = "주민 파일 열기" };
            file.AddToClassList("rm-btn");
            keys.Add(file);
            if (pending)
            {
                var next = new Button(ResumeFromReport) { text = "결산 확인" };
                next.AddToClassList("rm-press");
                keys.Add(next);
            }
            ZeroRoom(q);
        }

        static void Wide2(VisualElement row) => row[0].style.width = 110;

        // the policy in force that pushes this group hardest in the direction it moved (Society.Reactions), else a plain word
        string GroupCause(int g, float change)
        {
            var best = session.Active.Keys
                .Select(id => (id, w: Society.Reactions.TryGetValue(id, out var v) && g < v.Length ? v[g] : 0f))
                .Where(x => Math.Abs(x.w) > 0.05f && (Math.Abs(change) < 0.5f || Math.Sign(x.w) == Math.Sign(change)))
                .OrderByDescending(x => Math.Abs(x.w)).FirstOrDefault();
            if (best.id == null)
                return session.Active.Count == 0 ? "도시 분위기 · 정책 없음" : "도시 분위기";
            var def = Policies.Get(best.id);
            return def == null ? best.id : $"{def.Name}{(best.w > 0 ? " (반김)" : " (싫어함)")}";
        }
    }

    // The brass stage dial on the judgment letter: the stages around an arc, the old stage dim, the needle on the new one.
    public class StageDial : VisualElement
    {
        readonly int from, to, max;

        public StageDial(int from, int to, int max)
        {
            this.from = from; this.to = to; this.max = Math.Max(2, max);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            for (int s = 1; s <= this.max; s++)
            {
                var l = new Label(s.ToString());
                l.AddToClassList("rm-l");
                l.AddToClassList("rmj-dial-n");
                if (s == to) l.AddToClassList("rmj-dial-n--on");
                float a = Angle(s) * Mathf.Deg2Rad;
                l.style.left = 150f + Mathf.Sin(a) * 104f - 20f;
                l.style.top = 150f - Mathf.Cos(a) * 104f - 18f;
                Add(l);
            }
        }

        float Angle(int stage) => -120f + 240f * (stage - 1) / (max - 1);

        void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var c = new Vector2(150f, 150f);
            p.fillColor = new Color32(46, 41, 34, 255);
            p.BeginPath(); p.Arc(c, 146f, 0f, 360f); p.Fill();
            p.strokeColor = new Color32(201, 168, 106, 255); p.lineWidth = 8f;
            p.BeginPath(); p.Arc(c, 138f, 0f, 360f); p.Stroke();
            p.strokeColor = new Color32(110, 84, 40, 255); p.lineWidth = 2f;
            p.BeginPath(); p.Arc(c, 130f, 0f, 360f); p.Stroke();
            Vector2 Dir(float deg) { float a = deg * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); }
            // the old stage's position, a faint needle
            if (from != to)
            {
                p.strokeColor = new Color(0.88f, 0.29f, 0.23f, 0.3f); p.lineWidth = 3f; p.lineCap = LineCap.Round;
                p.BeginPath(); p.MoveTo(c); p.LineTo(c + Dir(Angle(from)) * 80f); p.Stroke();
            }
            p.strokeColor = new Color32(224, 74, 58, 255); p.lineWidth = 4f; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(c); p.LineTo(c + Dir(Angle(to)) * 86f); p.Stroke();
            p.fillColor = new Color32(201, 168, 106, 255);
            p.BeginPath(); p.Arc(c, 14f, 0f, 360f); p.Fill();
        }
    }
}

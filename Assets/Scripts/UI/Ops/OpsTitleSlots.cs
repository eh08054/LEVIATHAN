using System;
using Sector.Ops;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The title's save slots and the new-game choice (2026-12-16). 이어서 운영 opens the slot saved most recently;
    // 새 운영 시작 picks a slot (an occupied one asks first) and then asks whether to play with the guidance (opening,
    // briefing, tour, first-month steps) or without (OpsSession.Guided); 불러오기 lists the slots to load or delete.
    // The running game saves into OpsSaveStore.Current: at each settlement, from the menu, when going back to the
    // title and when the application quits. Panels and rows are styled in Intro.uss (ci-panel, ci-slot, ci-choice).
    public partial class OpsScreen
    {
        enum SlotMode { New, Load }

        [NonSerialized] SlotMode slotMode;
        [NonSerialized] int introSlot;
        [NonSerialized] Action confirmAction;
        [NonSerialized] bool inGame;   // a game was started or loaded from the title: quitting saves it

        void WireTitleSlots()
        {
            cine.Q<Button>("continue").clicked += () =>
            {
                int slot = OpsSaveStore.Latest();
                if (slot != 0) LoadSlot(slot);
            };
            cine.Q<Button>("new").clicked += () => { sfx.Play(Cue.Click); OpenSlots(SlotMode.New); };
            cine.Q<Button>("load").clicked += () => { sfx.Play(Cue.Click); OpenSlots(SlotMode.Load); };
            cine.Q<Button>("settings-open").clicked += () => { sfx.Play(Cue.Click); CloseTitlePanels(); ShowSettings(); };   // OpsSettings.cs
            cine.Q<Button>("slots-back").clicked += () => { sfx.Play(Cue.Click); CloseTitlePanels(); };
            cine.Q<Button>("intro-back").clicked += () => { sfx.Play(Cue.Click); OpenSlots(SlotMode.New); };
            cine.Q<Button>("confirm-no").clicked += () => { sfx.Play(Cue.Click); HideConfirm(); };
            cine.Q<Button>("confirm-yes").clicked += () =>
            {
                sfx.Play(Cue.Click);
                var act = confirmAction;
                HideConfirm();
                act?.Invoke();
            };
            cine.Q<Button>("watch-intro").clicked += () => { sfx.Play(Cue.Assign); StartNewGame(introSlot, true); };
            cine.Q<Button>("skip-intro").clicked += () => { sfx.Play(Cue.Assign); StartNewGame(introSlot, false); };
        }

        // "2072년 3월 4일 · 권한 2단계", or the end of the game
        static string SlotSummary(OpsSession s)
        {
            if (s.IsOver) return "운영이 끝난 기록";
            var d = s.Date;
            return $"{d.Year}년 {d.Month}월 {d.Day}일 · 권한 {s.Stage}단계";
        }

        void UpdateContinue()
        {
            int latest = OpsSaveStore.Latest();
            var cont = cine.Q<Button>("continue");
            var saved = latest != 0 ? OpsSaveStore.Load(latest) : null;
            cont.style.display = saved != null ? DisplayStyle.Flex : DisplayStyle.None;
            cine.Q<Button>("load").style.display = latest != 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (saved != null)
                cine.Q<Label>("continue-note").text = $"칸 {latest} · {SlotSummary(saved)}";
        }

        void CloseTitlePanels()
        {
            if (cine == null) return;
            cine.Q("slots").RemoveFromClassList("ci-panel--on");
            cine.Q("intro-pick").RemoveFromClassList("ci-panel--on");
            HideConfirm();
        }

        void HideConfirm()
        {
            confirmAction = null;
            cine.Q("confirm").RemoveFromClassList("ci-confirm--on");
        }

        void AskConfirm(string text, string yes, Action act)
        {
            confirmAction = act;
            cine.Q<Label>("confirm-text").text = text;
            cine.Q<Button>("confirm-yes").text = yes;
            cine.Q("confirm").AddToClassList("ci-confirm--on");
        }

        void OpenSlots(SlotMode mode)
        {
            slotMode = mode;
            cine.Q("intro-pick").RemoveFromClassList("ci-panel--on");
            cine.Q("slots").AddToClassList("ci-panel--on");
            cine.Q<Label>("slots-title").text = mode == SlotMode.New ? "새 운영을 저장할 칸" : "불러오기";
            cine.Q<Label>("slots-note").text = mode == SlotMode.New
                ? "새 운영은 고른 칸에 저장됩니다. 월간 결산 때와 시작 화면으로 돌아갈 때, 게임을 끌 때 자동으로 저장되고, 메뉴의 '저장'을 눌러 언제든 저장할 수 있습니다."
                : "불러올 운영 기록을 고르십시오.";
            RenderSlots();
        }

        void RenderSlots()
        {
            HideConfirm();
            var list = cine.Q("slots-list");
            list.Clear();
            for (int slot = 1; slot <= OpsSaveStore.SlotCount; slot++)
            {
                int n = slot;
                var saved = OpsSaveStore.Load(n);
                bool exists = OpsSaveStore.Exists(n);
                var row = new VisualElement();
                row.AddToClassList("ci-slot");
                list.Add(row);
                var num = new Label($"칸 {n}");
                num.AddToClassList("ci-slot-num");
                row.Add(num);
                var body = new VisualElement();
                body.AddToClassList("ci-slot-body");
                row.Add(body);
                var main = new Label(saved != null ? SlotSummary(saved) : exists ? "읽을 수 없는 기록" : "비어 있음");
                main.AddToClassList("ci-slot-main");
                body.Add(main);
                if (exists)
                {
                    var at = OpsSaveStore.SavedAt(n).Value;
                    var sub = new Label($"저장한 시각: {at:M월 d일 HH:mm}" + (saved != null && !saved.Guided ? " · 안내 없이 시작" : ""));
                    sub.AddToClassList("ci-slot-sub");
                    body.Add(sub);
                }
                else
                    row.AddToClassList("ci-slot--empty");

                if (slotMode == SlotMode.New)
                {
                    OnSlotClick(row, () =>
                    {
                        sfx.Play(Cue.Click);
                        if (exists)
                            AskConfirm($"칸 {n}에 저장된 운영을 지우고 이 칸에서 새로 시작합니다. 지운 기록은 되돌릴 수 없습니다.", "지우고 이 칸에서 시작", () => OpenIntroPick(n));
                        else
                            OpenIntroPick(n);
                    });
                }
                else
                {
                    if (saved == null)
                        row.AddToClassList("ci-slot--off");
                    else
                        OnSlotClick(row, () => LoadSlot(n));
                    if (exists)
                    {
                        var del = new Button { text = "지우기" };
                        del.AddToClassList("ci-slot-del");
                        del.clicked += () =>
                        {
                            sfx.Play(Cue.Click);
                            AskConfirm($"칸 {n}의 운영 기록을 지웁니다. 지운 기록은 되돌릴 수 없습니다.", "지우기", () =>
                            {
                                OpsSaveStore.Delete(n);
                                UpdateContinue();
                                if (OpsSaveStore.Latest() == 0)
                                    CloseTitlePanels();
                                else
                                    RenderSlots();
                            });
                        };
                        row.Add(del);
                    }
                }
            }
        }

        // a click on a slot row, unless it landed on the row's 지우기 button
        static void OnSlotClick(VisualElement row, Action act) => row.RegisterCallback<ClickEvent>(e =>
        {
            for (var el = e.target as VisualElement; el != null && el != row; el = el.parent)
                if (el.ClassListContains("ci-slot-del")) return;
            act();
        });

        void OpenIntroPick(int slot)
        {
            introSlot = slot;
            cine.Q("slots").RemoveFromClassList("ci-panel--on");
            cine.Q("intro-pick").AddToClassList("ci-panel--on");
            cine.Q<Label>("intro-slot").text = $"이 운영은 칸 {slot}에 저장됩니다.";
        }

        // a new game: the opening if asked for, then the guidance choice (AskGuidance) over the city
        void StartNewGame(int slot, bool watchIntro)
        {
            CloseTitlePanels();
            OpsSaveStore.Current = slot;
            shownAct = 0;
            Begin(new OpsSession(seed == 0 ? 0UL : (ulong)seed));
            OpsSaveStore.Save(session);
            inGame = true;
            if (watchIntro)
                PlayIntro(false);
            else
            {
                EndCinema();
                AskGuidance(false);
            }
        }

        // After the opening (or without it). The first game ever plays its first month as the tutorial (OpsTutorial.cs),
        // after the briefing. Once a tutorial was finished, a new game may run it again or skip it: skipping plays the
        // same script at once and opens on the first monthly report.
        void AskGuidance(bool watched)
        {
            paused = true;
            if (!OpsSaveStore.TutorialDone)
            {
                session.Guided = true;
                OpsSaveStore.Save(session);
                BeginTutorial(watched);
                return;
            }
            var body = OpenOverlay("첫 달을 어떻게 시작할까요?", "ops-modal--narrow", closable: false);
            Text(body, $"이 운영은 칸 {OpsSaveStore.Current}에 저장됩니다.", "ops-note");
            void Choice(string title, string desc, bool tutorial)
            {
                var b = MakeButton(body, "", () =>
                {
                    sfx.Play(Cue.Assign);
                    session.Guided = tutorial;
                    OpsSaveStore.Save(session);
                    CloseOverlay();
                    if (tutorial)
                        BeginTutorial(watched);
                    else
                        SkipTutorial();
                }, "gp-choice");
                Text(b, title, "gp-choice-title");
                Text(b, desc, "gp-choice-desc");
            }
            Choice("튜토리얼 진행", (watched ? "운영 계약서 브리핑을" : "도시의 배경과 운영 계약서 브리핑을") + " 읽은 다음, 첫 달을 튜토리얼로 운영합니다. 튜토리얼은 정책, 시설, 연구, 사건 대응을 가장 좋은 방법으로 한 단계씩 안내합니다.", true);
            Choice("튜토리얼 건너뛰기", "튜토리얼과 똑같은 방법으로 첫 달을 운영한 상태에서, 첫 월간 결산 보고서부터 시작합니다. 브리핑과 도움말은 오른쪽 위 메뉴에서 언제든 다시 볼 수 있습니다.", false);
        }

        void LoadSlot(int slot)
        {
            var saved = OpsSaveStore.Load(slot);
            if (saved == null)
            {
                Toast($"칸 {slot}의 기록을 읽지 못했습니다.");
                return;
            }
            sfx.Play(Cue.Assign);
            CloseTitlePanels();
            OpsSaveStore.Current = slot;
            shownAct = saved.Year;
            Begin(saved);
            inGame = true;
            EndCinema();
            Toast($"칸 {slot}의 운영 기록을 불러왔습니다.");
            ResumeTutorialIfDue();
        }

        // the menu's 시작 화면으로: save the game into its slot and show the title
        void BackToTitle()
        {
            if (cine == null)
                return;
            StopTutorial();
            if (overlayOpen)
                CloseOverlay();
            if (currentPage != Page.Overview)
                GoTo(Page.Overview);
            OpsSaveStore.Save(session);
            inGame = false;
            ShowTitle();
        }

        void OnApplicationQuit()
        {
            if (inGame && session != null)
                OpsSaveStore.Save(session);
        }
    }
}

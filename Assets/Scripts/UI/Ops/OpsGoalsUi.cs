using System;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;
using Index = Sector.Ops.Index;

namespace Sector.UI
{
    // Goals on screen: the act card at each year's start, the quarterly directive choice, the goal tracker on the
    // overview's guide card and banners when a goal is met or missed.
    public partial class OpsScreen
    {
        // The act card shown so far (0 = none yet). A loaded game starts at its current year.
        [NonSerialized] int shownAct;

        // Called from Update when nothing else waits: the act card first, then the directive offer.
        // A new game opens on the city with no modal: the opening already set the scene of 2071, so the first act
        // has no card, and the first month's directive is a step of '지금 할 일' (FirstSteps) the player opens.
        void ShowGoalScreens()
        {
            if (overlayOpen || session.PendingEvent != null || session.PendingScene != null || session.Report != null || session.IsOver)
                return;
            if (shownAct < session.Year && session.Year == 1)
                shownAct = 1;
            if (shownAct < session.Year)
                ShowAct();
            else if (session.DirectiveOffer != null && !FirstDirectiveWaits)
                ShowDirectives();
            else if (session.BlueprintOffer.Count > 0)
                ShowBlueprints();
        }

        // the first offer waits for the player in the first month (with the main HUD's '지금 할 일')
        bool FirstDirectiveWaits => mainHud != null && session.Day < 31;

        void OpenDirectives()
        {
            if (!overlayOpen && session.DirectiveOffer != null)
                ShowDirectives();
        }

        static string SourceClass(GoalSource source) => "src--city";

        static string Quarter(DateTime date) => $"{date.Year}년 {(date.Month - 1) / 3 + 1}분기";

        string DueText(ActiveGoal goal)
        {
            var due = OpsSession.Start.AddDays(goal.DueDay);
            int days = goal.DueDay - session.Day;
            return $"{due.AddDays(-1):yyyy.MM.dd}까지 · D-{Math.Max(0, days)}";
        }

        // ------------------------------------------------------------------ act card

        void ShowAct()
        {
            shownAct = session.Year;
            paused = true;
            RefreshTime();
            int year = session.Year;
            sfx?.Play(Cue.Settle);
            if (roomTrial && ShowRoomAct())   // the desk calendar and the overseer's memo (OpsRoomScreens2.cs)
                return;
            var body = OpenOverlay($"{year}막 · {session.ActName}", "ops-modal--narrow act-modal", closable: false);
            var hero = Add(body, "act-hero");
            Text(hero, $"{OpsTuning.StartYear + year - 1}", "act-year num");
            var heroText = Add(hero, "act-hero-text");
            Text(heroText, $"ACT {year} / {OpsTuning.Years}", "act-kicker");
            Text(heroText, session.ActName, "act-name");
            Text(heroText, Goals.ActQuestions[year - 1], "act-question");

            var row = Add(body, "ops-row");
            Add(row, "spacer");
            MakeButton(row, "운영 시작", CloseOverlay, "ops-primary");
        }

        void Reward(VisualElement parent, string name, string text, string tone)
        {
            if (string.IsNullOrEmpty(text))
                return;
            var row = Add(parent, "goal-reward");
            Text(row, name, "goal-reward-name " + tone);
            Text(row, text, "goal-reward-text");
        }

        void GoalBar(VisualElement parent, ActiveGoal goal)
        {
            var p = session.ProgressOf(goal);
            var row = Add(parent, "goal-progress");
            var bar = Add(row, "mini-bar mini-bar--wide");
            var fill = Add(bar, "mini-fill");
            fill.style.width = Length.Percent(p.Ratio * 100f);
            if (p.Met)
                fill.AddToClassList("mini-fill--good");
            Text(row, p.Text, "goal-progress-text num" + (p.Met ? " tone-good" : ""));
        }

        // ------------------------------------------------------------------ directive choice

        void ShowDirectives()
        {
            paused = true;
            RefreshTime();
            if (roomTrial && ShowRoomDirectives())   // the control-room trial (OpsRoom.cs)
                return;
            var body = OpenOverlay($"{Quarter(session.Date)} · 지시 선택", "ops-modal--wide directive-modal", closable: false);
            var intro = Add(body, "directive-intro");
            Text(intro, "이번 분기에 받을 세계연합의 지시를 하나 고릅니다. 지시를 달성하면 보상을 받고, 달성하지 못하면 세계연합이 행정력을 깎습니다. " +
                        "지시를 받지 않아도 됩니다.", "ops-para ops-para--dim");
            MakeButton(intro, "이번 분기는 받지 않습니다", () =>
            {
                session.ChooseDirective(-1);
                CloseOverlay();
            }, "ops-small");
            var row = Add(body, "directive-row");
            var offer = session.DirectiveOffer.ToList();
            for (int i = 0; i < offer.Count; i++)
            {
                int at = i;
                var def = Goals.Get(offer[i]);
                var card = Add(row, "goal-card directive-card " + SourceClass(def.Source));
                var head = Add(card, "goal-card-head");
                Text(head, Goals.SourceName(def.Source), "goal-src");
                Text(head, def.Check == GoalCheck.Hold ? "기한에 판정" : "달성하면 바로 완료", "goal-check");
                Text(card, def.Title, "goal-card-title");
                Text(card, $"“{def.Text}”", "goal-quote");
                var preview = new ActiveGoal
                {
                    Id = def.Id, StartDay = session.Day, Start = session.Indices.Copy(), StartPopulation = session.ManagedPopulation,
                    StartInfoEarned = session.InfoEarned, StartCrowd = session.EventCounts[(int)EventKind.Crowd],
                    StartDone = session.Done.Count,
                };
                GoalBar(card, preview);
                Reward(card, "보상", def.RewardText, "tone-good");
                Reward(card, "실패 시", def.PenaltyText, "tone--bad");
                Add(card, "spacer");
                MakeButton(card, "이 지시를 받습니다", () =>
                {
                    session.ChooseDirective(at);
                    sfx?.Play(Cue.Assign);
                    CloseOverlay();
                    Banner(BannerKind.City, "지시 수락", def.Title, def.RewardText);
                }, "ops-primary directive-accept").name = "tut-directive-" + def.Id;   // the tutorial points at it
            }
        }

        // ------------------------------------------------------------------ tracker on the guide card

        void RenderGoalTracker(VisualElement parent)
        {
            void Item(ActiveGoal goal, string label)
            {
                var def = goal.Def;
                var item = Add(parent, "tracker " + SourceClass(def.Source));
                item.tooltip = "눌러서 목표 다시 보기";
                item.RegisterCallback<ClickEvent>(_ =>
                {
                    sfx?.Play(Cue.Select);
                    ShowGoal(goal);
                });
                var head = Add(item, "tracker-head");
                Text(head, label, "goal-src");
                Text(head, def.Title, "tracker-title");
                Text(head, $"D-{Math.Max(0, goal.DueDay - session.Day)}", "tracker-due num");
                Text(head, "›", "tracker-more");
                GoalBar(item, goal);
            }
            if (session.Directive != null)
                Item(session.Directive, Goals.SourceName(session.Directive.Def.Source));
            else if (session.DirectiveOffer == null && !session.IsOver)
                Text(parent, "이번 분기에 받은 지시가 없습니다. 다음 분기가 시작되면 새 지시를 고를 수 있습니다.", "ops-note");
            RenderCrisisTracker(parent);
        }

        static string GoalLabel(GoalDef def) => $"{Goals.SourceName(def.Source)} 지시";

        // The full goal card: who asks, the request, progress now, the rule, reward, penalty and deadline.
        VisualElement GoalCard(VisualElement parent, ActiveGoal goal)
        {
            var def = goal.Def;
            var card = Add(parent, "goal-card " + SourceClass(def.Source));
            var head = Add(card, "goal-card-head");
            Text(head, GoalLabel(def), "goal-src");
            Text(head, def.Check == GoalCheck.Hold ? "기한에 판정" : "달성하면 바로 완료", "goal-check");
            Text(card, def.Title, "goal-card-title");
            Text(card, $"“{def.Text}”", "goal-quote");
            GoalBar(card, goal);
            Text(card, def.Check == GoalCheck.Hold
                ? "기한이 되는 날에 조건을 만족하고 있어야 달성됩니다."
                : "조건은 매주 확인하며, 조건을 만족하면 그 주에 바로 달성됩니다.", "goal-rule");
            Reward(card, "보상", def.RewardText, "tone-good");
            Reward(card, "실패 시", def.PenaltyText, "tone--bad");
            Text(card, $"받은 날 {OpsSession.Start.AddDays(goal.StartDay):yyyy.MM.dd} · {DueText(goal)}", "goal-due");
            return card;
        }

        // Reread a goal in play (from the tracker or the log's goal tab).
        void ShowGoal(ActiveGoal goal)
        {
            var def = goal.Def;
            if (def == null || overlayOpen)
                return;
            bool wasPaused = paused;
            paused = true;
            RefreshTime();
            if (roomTrial && ShowRoomGoal(goal, wasPaused))   // the directive sheet out of the binder (OpsRoomScreens2.cs)
                return;
            var body = OpenOverlay($"{GoalLabel(def)} · {def.Title}", "ops-modal--narrow", onClose: () =>
            {
                paused = wasPaused;
                RefreshTime();
            });
            GoalCard(body, goal);
            var row = Add(body, "ops-row");
            MakeButton(row, "목표 기록 전체 보기", () =>
            {
                CloseOverlay();
                paused = wasPaused;
                subPage[Page.Log] = 1;
                GoTo(Page.Log);
            }, "ops-small");
            Add(row, "spacer");
            MakeButton(row, "확인", () =>
            {
                CloseOverlay();
                paused = wasPaused;
                RefreshTime();
            }, "ops-primary");
        }

        // The log page's goal tab: goals in play (click to reread) and every goal finished so far.
        void RenderGoalLog(VisualElement main)
        {
            var scroll = Scroll(main, "page-scroll glass");
            var list = scroll.contentContainer;
            Text(list, "진행 중인 목표", "section-title");
            var current = session.Goals.ToList();
            if (current.Count == 0)
                Text(list, "진행 중인 목표가 없습니다.", "ops-note");
            foreach (var goal in current)
                GoalCard(list, goal);

            Text(list, $"지난 목표 · {session.CityDone}건 달성", "section-title");
            if (session.GoalResults.Count == 0)
                Text(list, "아직 끝난 목표가 없습니다.", "ops-note");
            foreach (var result in Enumerable.Reverse(session.GoalResults))
            {
                var def = result.Def;
                if (def == null)
                    continue;
                var row = Add(list, "goal-log " + SourceClass(def.Source));
                Text(row, $"{OpsSession.Start.AddDays(result.Day):yyyy.MM.dd}", "goal-log-date num");
                Text(row, GoalLabel(def), "goal-src");
                var text = Add(row, "goal-log-text");
                Text(text, def.Title, "goal-log-title");
                Text(text, result.Note ?? (result.Success ? def.RewardText : def.PenaltyText), "goal-log-note");
                Text(row, result.Success ? "달성" : "실패", "state-tag " + (result.Success ? "state-tag--good" : "state-tag--bad"));
            }
        }

        // ------------------------------------------------------------------ results

        void OnGoalFinished(GoalResult result)
        {
            var def = result.Def;
            if (result.Success)
            {
                sfx?.Play(Cue.Success);
                Banner(BannerKind.City, "목표 달성", def.Title, result.Note);
            }
            else
            {
                sfx?.Play(Cue.Fail);
                Banner(BannerKind.Bad, "목표 실패", def.Title, result.Note);
            }
        }
    }
}

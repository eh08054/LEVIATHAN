using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // '지금 할 일' (2026-11-30): the main HUD v2's answer to "what do I do now?". A panel on the right (MainHud.uxml
    // 'todo', styles .mh-todo in MainHud.uss) shows one next step large, with what to press, and the command
    // (or ▶) it needs pulses. The first month walks the first steps (the directive, policy, research, time, an event, the
    // settlement); after that it lists what waits (report, empty policy slots, idle research, anomalies, a
    // district gathering) and the goals in play (this act's audit, this quarter's directive). Read from the session only.
    public partial class OpsScreen
    {
        sealed class Todo
        {
            public string Title, Hint;
            public bool Done, Blocked, Time;   // Time: the step needs the clock (▶ pulses)
            public Page? Cmd;                 // the command that does it (its dock button pulses)
            public Action Go;                 // what clicking the step does
        }

        VisualElement todoBox;
        [NonSerialized] string todoKey;
        [NonSerialized] Todo todoNext;
        float todoPulse;

        List<Todo> FirstSteps()
        {
            bool window = session.PolicyWindowOpen;
            return new List<Todo>
            {
                new Todo { Title = "세계연합의 지시를 고릅니다", Done = session.DirectiveOffer == null, Go = OpenDirectives,
                    Hint = "세계연합이 이번 분기에 내린 지시 세 가지 가운데 하나를 고릅니다. 지시를 달성하면 지시마다 정해진 보상과 함께 새 시설의 설계도를 고를 기회를 얻고, 달성하지 못하면 세계연합이 행정력을 깎습니다. 지시를 받지 않아도 됩니다." },
                new Todo { Title = "첫 정책을 시행합니다", Cmd = Page.Policy, Done = session.Active.Count > 0, Blocked = !window,
                    Hint = window ? "화면 아래의 '정책'을 누르고 분야를 고른 다음, 통제 정책이나 유도 정책 카드에서 '시행'을 누릅니다. 정책은 월간 결산 직후, 시간을 다시 흐르게 하기 전까지만 켜고 끌 수 있습니다."
                                  : "정책은 월간 결산 직후, 시간을 다시 흐르게 하기 전까지만 켜고 끌 수 있습니다. 다음 달 1일에 결산이 끝나면 다시 바꿀 수 있습니다." },
                new Todo { Title = "연구 과제를 시작합니다", Cmd = Page.Research, Done = session.CurrentResearch != null || session.Done.Count > 0,
                    Hint = "화면 아래의 '연구'를 누르고 과제를 고른 다음 '연구 시작'을 누릅니다. 연구를 시작할 때 정보와 행정력이 듭니다. 연구가 끝나면 리바이어던이 맡는 업무가 늘어나고, 일부 연구는 새 정책을 선택할 수 있게 해 줍니다." },
                new Todo { Title = "▶를 눌러 시간을 흐르게 합니다", Time = true, Done = session.Day > 0,
                    Hint = "화면 위쪽의 ▶를 누릅니다. 게임 속 하루는 실제 시간으로 8초이고, 2×나 4×를 누르면 시간이 두 배나 네 배로 빠르게 흐릅니다. 사건이 일어나면 시간이 저절로 멈춥니다." },
                new Todo { Title = "주민 사건에 대응합니다", Time = paused, Done = session.Seen.Count > 0,
                    Hint = "시간이 흐르면 곧 주민 사건이 일어납니다. 사건 창이 뜨면 대응 방법 하나를 고릅니다. 대응마다 지표가 바뀔 범위가 표시되고, [통제] 대응은 그 범위가 좁으며 [유도]와 [수용] 대응은 범위가 넓습니다." },
                new Todo { Title = "첫 월간 결산을 확인합니다", Time = paused && session.Report == null, Done = session.Day >= 31,
                    Cmd = session.Report != null ? Page.Report : (Page?)null,
                    Hint = "다음 달 1일에 월간 결산 보고서가 나옵니다. 보고서에서 헌장 지표 다섯 개가 얼마나, 왜 바뀌었는지와 각 지표가 올해 기준을 넘고 있는지 확인합니다." },
            };
        }

        // what waits for the player once the first steps are behind them, most pressing first
        List<Todo> Waiting()
        {
            var list = new List<Todo>();
            // without the guidance the first month's directive still waits here rather than as a modal (FirstDirectiveWaits)
            if (session.DirectiveOffer != null && FirstDirectiveWaits)
                list.Add(new Todo { Title = "세계연합의 지시를 고릅니다", Go = OpenDirectives,
                    Hint = "세계연합이 이번 분기에 내린 지시 세 가지 가운데 하나를 고릅니다. 지시를 받지 않아도 됩니다." });
            if (session.Report != null)
                list.Add(new Todo { Title = "월간 결산 보고서가 나왔습니다", Cmd = Page.Report, Hint = "보고서를 읽고 '다음 달로'를 누르면 시간이 다시 흐릅니다." });
            int free = session.Slots - session.Active.Count;
            if (session.PolicyWindowOpen && free > 0)
                list.Add(new Todo { Title = $"정책 슬롯 {free}개가 비어 있습니다", Cmd = Page.Policy,
                    Hint = "지금은 월간 결산 직후라 정책을 켜고 끌 수 있습니다. 시간이 다시 흐르면 다음 결산까지 정책을 바꿀 수 없습니다." });
            if (session.CurrentResearch == null && Research.All.Any(r => session.CanResearch(r.Id, out _)))
                list.Add(new Todo { Title = "진행 중인 연구가 없습니다", Cmd = Page.Research, Hint = $"지금 쓸 수 있는 정보: {session.Info:0}. 다음 연구 과제를 고릅니다." });
            if (session.Anomalies.Count > 0)
                list.Add(new Todo { Title = $"대응하지 않은 이상 징후 {session.Anomalies.Count}건", Cmd = Page.Watch,
                    Hint = "'관찰' 화면에서 이상 징후에 대응하면 그 지구의 긴장 수치가 내려가고 정보를 얻습니다." });
            // 번지는 불: a district out of control can't be answered, but its neighbours can be cooled
            foreach (var z in Enumerable.Range(0, Society.Zones.Count).Where(session.ZoneLost))
            {
                int lost = z;
                list.Add(new Todo { Title = $"{Society.Zones[lost].Name} 통제 불능 (남은 기간 {(session.LostDaysLeft(lost) + 6) / 7}주)",
                    Hint = "통제 불능인 지구에는 아무 조치도 할 수 없고, 이 지구는 매주 이웃 지구의 긴장 수치를 올립니다. 이웃 지구의 긴장 수치를 낮춰서 이웃 지구까지 통제 불능이 되지 않게 합니다.",
                    Go = () => { GoTo(Page.Overview); CenterOn(lost); } });
            }
            var hot = Enumerable.Range(0, Society.Zones.Count).Where(z => session.ZoneOpen(z) && !session.ZoneLost(z)).OrderByDescending(z => session.ZoneTension[z]).FirstOrDefault();
            if (session.TensionStage(hot) >= 3)
            {
                int zone = hot;
                list.Add(new Todo { Title = $"{Society.Zones[zone].Name}의 긴장 상태: {Tension.StageNames[session.TensionStage(zone)]}",
                    Hint = $"긴장 수치: {session.ZoneTension[zone]:0}. 눌러서 이 지구의 긴장 수치를 올리는 원인을 확인하고, 원인이 된 집단의 불만을 낮추거나 원인이 된 정책을 바꿉니다.",
                    Go = () => { GoTo(Page.Overview); CenterOn(zone); OpenZoneCard(zone); } });
            }
            if (list.Count == 0 && paused && !session.IsOver)
                list.Add(new Todo { Title = "시간을 흐르게 합니다", Time = true, Hint = "지금 처리할 일이 없습니다. ▶를 눌러 시간을 흐르게 하고 다음 소식을 기다립니다." });
            return list;
        }

        void BuildTodo()
        {
            todoBox = mainHud.Q("todo");
            todoBox.AddToClassList("mh-todo--empty");   // until the first refresh fills it (a class, not an inline style, so .mh--page can still hide it)
        }

        void RefreshTodo()
        {
            if (todoBox == null || session == null)
                return;
            var first = FirstSteps();
            int done = first.Count(s => s.Done);
            bool learning = session.Guided && done < first.Count && session.Day < 62 && !session.IsOver;
            var items = learning ? first : Waiting();
            todoNext = items.FirstOrDefault(s => !s.Done && !s.Blocked);
            var goals = new[] { session.Directive }.Where(g => g?.Def != null).ToList();

            string key = (learning ? "L" : "W") + string.Join("|", items.Select(s => s.Title + s.Done + s.Blocked + s.Hint))
                         + string.Join("|", goals.Select(g => g.Id + session.ProgressOf(g).Text + (g.DueDay - session.Day)));
            if (key == todoKey)
                return;
            todoKey = key;
            todoBox.Clear();
            todoBox.EnableInClassList("mh-todo--empty", items.Count == 0 && goals.Count == 0);

            var head = Add(todoBox, "mh-todo-head");
            Text(head, learning ? "지금 할 일 · 처음 한 달" : "지금 할 일", "mh-todo-title");
            if (learning)
                Text(head, $"{done}/{first.Count}", "mh-todo-count num");

            // the next step, large: what to do and where; clicking it takes the player there
            if (todoNext != null)
            {
                var next = Add(todoBox, "mh-todo-next");
                var step = todoNext;
                next.RegisterCallback<ClickEvent>(_ => RunTodo(step));
                var top = Add(next, "mh-todo-next-top");
                Text(top, "▶", "mh-todo-arrow");
                Text(top, step.Title, "mh-todo-next-title");
                Text(next, step.Hint, "mh-todo-hint");
                if (step.Cmd != null || step.Go != null || step.Time)
                    Text(next, step.Cmd != null ? $"눌러서 '{PageLabel(step.Cmd.Value)}' 화면 열기 ›" : step.Time ? "눌러서 시간을 흐르게 하기 ›" : step.Go == OpenDirectives ? "눌러서 지시 보기 ›" : "눌러서 이 지구 보기 ›", "mh-todo-go");
            }

            // the rest: done steps ticked, a blocked one says why
            foreach (var s in items.Where(s => s != todoNext).Take(learning ? 5 : 3))
            {
                var row = Add(todoBox, "mh-todo-item");
                row.EnableInClassList("mh-todo-item--done", s.Done);
                var item = s;
                if (!s.Done)
                    row.RegisterCallback<ClickEvent>(_ => RunTodo(item));
                Text(row, s.Done ? "●" : "○", "mh-todo-mark");
                var label = Text(row, s.Title, "mh-todo-text");
                if (s.Blocked && !s.Done)
                    label.tooltip = s.Hint;
            }

            if (goals.Count > 0)
            {
                Text(todoBox, "목표", "mh-todo-sub");
                foreach (var g in goals)
                {
                    var p = session.ProgressOf(g);
                    var row = Add(todoBox, "mh-todo-goal");
                    var goal = g;
                    row.RegisterCallback<ClickEvent>(_ => { sfx.Play(Cue.Select); ShowGoal(goal); });
                    var line = Add(row, "mh-todo-goal-top");
                    Text(line, Goals.SourceName(g.Def.Source), "mh-todo-goal-src");
                    Text(line, g.Def.Title, "mh-todo-goal-title");
                    Text(line, $"D-{Math.Max(0, g.DueDay - session.Day)}", "mh-todo-goal-due num");
                    var bar = Add(row, "mh-todo-bar");
                    var fill = Add(bar, "mh-todo-fill");
                    fill.style.width = Length.Percent(p.Ratio * 100f);
                    fill.EnableInClassList("mh-todo-fill--met", p.Met);
                    Text(row, p.Text, "mh-todo-goal-text");
                }
            }
            ZeroLabels(todoBox);
        }

        string PageLabel(Page page) => Commands.FirstOrDefault(c => c.page == page).label ?? page.ToString();

        void RunTodo(Todo step)
        {
            sfx.Play(Cue.Select);
            if (step.Go != null)
                step.Go();
            else if (step.Cmd != null)
                GoTo(step.Cmd.Value);
            else if (step.Time && paused && !overlayOpen)
                TogglePause();
        }

        // the command (or ▶) the next step needs pulses, about twice a second
        void TickTodo()
        {
            if (todoBox == null)
                return;
            todoPulse += Time.unscaledDeltaTime;
            bool on = (int)(todoPulse / 0.55f) % 2 == 0 && !overlayOpen && todoNext != null;
            foreach (var pair in mhCommands)
                pair.Value.button.EnableInClassList("mh-cmd--hint", on && todoNext.Cmd == pair.Key && currentPage != pair.Key);
            mhPause.EnableInClassList("mh-round--hint", on && todoNext.Time && paused);
        }
    }
}

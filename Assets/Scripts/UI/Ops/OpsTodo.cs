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
    // (or ▶) it needs pulses. The first month walks the first steps (policy, research, time, an event, the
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
                new Todo { Title = "첫 정책을 시행한다", Cmd = Page.Policy, Done = session.Active.Count > 0, Blocked = !window,
                    Hint = window ? "아래 '정책'을 눌러 분야를 고르고, 통제나 유도 카드의 '시행'을 누른다. 지금은 결산 직후라 정책을 바꿀 수 있다."
                                  : "정책은 결산 직후에만 켜고 끌 수 있다. 다음 달 1일 결산 뒤에 다시 열린다." },
                new Todo { Title = "연구 과제를 시작한다", Cmd = Page.Research, Done = session.CurrentResearch != null || session.Done.Count > 0,
                    Hint = "아래 '연구'를 눌러 과제를 고르고 '연구 시작'을 누른다. 정보를 쓰며, 끝나면 유도 정책이 열린다." },
                new Todo { Title = "▶로 시간을 흐르게 한다", Time = true, Done = session.Day > 0,
                    Hint = "위쪽 ▶를 누른다. 하루는 8초, 1×·2×·4×로 빠르게 할 수 있다. 사건이 나면 시간이 저절로 멈춘다." },
                new Todo { Title = "주민 사건에 대응한다", Time = paused, Done = session.Seen.Count > 0,
                    Hint = "시간이 흐르면 곧 주민 사건이 터진다. 창이 뜨면 대응을 고른다. [통제]·[유도]·[수용] 표시가 지표를 어느 쪽으로 움직일지 알려 준다." },
                new Todo { Title = "첫 월간 결산을 확인한다", Time = paused && session.Report == null, Done = session.Day >= 31,
                    Cmd = session.Report != null ? Page.Report : (Page?)null,
                    Hint = "다음 달 1일에 결산 보고서가 나온다. 헌장 지표가 어떻게, 왜 변했는지와 올해 기준을 지키고 있는지 확인한다." },
            };
        }

        // what waits for the player once the first steps are behind them, most pressing first
        List<Todo> Waiting()
        {
            var list = new List<Todo>();
            if (session.Report != null)
                list.Add(new Todo { Title = "결산 보고서가 나왔다", Cmd = Page.Report, Hint = "읽고 '다음 달로'를 누르면 시간이 다시 흐른다." });
            int free = session.Slots - session.Active.Count;
            if (session.PolicyWindowOpen && free > 0)
                list.Add(new Todo { Title = $"정책 슬롯 {free}개가 비어 있다", Cmd = Page.Policy,
                    Hint = "결산 직후라 정책을 켜고 끌 수 있다. 시간이 흐르면 다음 결산까지 잠긴다." });
            if (session.CurrentResearch == null && Research.All.Any(r => session.CanResearch(r.Id, out _)))
                list.Add(new Todo { Title = "연구가 쉬고 있다", Cmd = Page.Research, Hint = $"정보 {session.Info:0}. 다음 과제를 고른다." });
            if (session.Anomalies.Count > 0)
                list.Add(new Todo { Title = $"이상 징후 {session.Anomalies.Count}건", Cmd = Page.Watch,
                    Hint = "관찰에서 대응하면 그 구역의 긴장이 내려가고 정보를 얻는다." });
            // 번지는 불: a district out of control can't be answered, but its neighbours can be cooled
            foreach (var z in Enumerable.Range(0, Society.Zones.Count).Where(session.ZoneLost))
            {
                int lost = z;
                list.Add(new Todo { Title = $"{Society.Zones[lost].Name} 통제 불능 · {(session.LostDaysLeft(lost) + 6) / 7}주",
                    Hint = "이 구역은 손쓸 수 없다. 이웃 구역으로 번지기 전에 이웃의 긴장을 낮춘다.",
                    Go = () => { GoTo(Page.Overview); CenterOn(lost); } });
            }
            var hot = Enumerable.Range(0, Society.Zones.Count).Where(z => session.ZoneOpen(z) && !session.ZoneLost(z)).OrderByDescending(z => session.ZoneTension[z]).FirstOrDefault();
            if (session.TensionStage(hot) >= 3)
            {
                int zone = hot;
                list.Add(new Todo { Title = $"{Society.Zones[zone].Name}: {Tension.StageNames[session.TensionStage(zone)]}",
                    Hint = $"긴장 {session.ZoneTension[zone]:0}. 눌러서 구역의 원인을 보고, 원인이 된 집단·정책을 다룬다.",
                    Go = () => { GoTo(Page.Overview); CenterOn(zone); OpenZoneCard(zone); } });
            }
            if (list.Count == 0 && paused && !session.IsOver)
                list.Add(new Todo { Title = "시간을 흐르게 한다", Time = true, Hint = "할 일을 마쳤다. ▶로 시간을 흐르게 하고 다음 소식을 기다린다." });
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
            bool learning = done < first.Count && session.Day < 62 && !session.IsOver;
            var items = learning ? first : Waiting();
            todoNext = items.FirstOrDefault(s => !s.Done && !s.Blocked);
            var goals = new[] { session.Audit, session.Directive }.Where(g => g?.Def != null).ToList();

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
                    Text(next, step.Cmd != null ? $"눌러서 '{PageLabel(step.Cmd.Value)}' 열기 ›" : step.Time ? "눌러서 시간 흐르게 하기 ›" : "눌러서 보기 ›", "mh-todo-go");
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
                    Text(line, g.Def.Kind == GoalKind.Audit ? $"{session.Year}막 감사" : Goals.SourceName(g.Def.Source), "mh-todo-goal-src");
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

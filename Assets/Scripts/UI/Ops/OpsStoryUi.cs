using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The residents' story on screen: arc scenes (two portraits facing each other, lines typed out one at a time,
    // then the AI's answer), overheard talk as speech bubbles, and the citizen page's stance and story tabs.
    public partial class OpsScreen
    {
        static readonly Color[] StanceColors =
        {
            new Color32(241, 109, 121, 255), // 저항
            new Color32(242, 182, 93, 255),  // 의심
            new Color32(150, 162, 180, 255), // 관망
            new Color32(53, 201, 232, 255),  // 지지
            new Color32(167, 139, 250, 255), // 예속
        };

        // One resident's dependence on LEVIATHAN (의존도, 0-100) as a bar with the band lines at 20/40/60/80 and the
        // five stances named under it, the current one in bold. The classes are the page's own row, name, bar and value.
        void DependenceBar(VisualElement parent, string id, Color fillColor, string rowCls, string nameCls, string barCls, string fillCls, string valueCls, string labelCls, Color tickColor)
        {
            float v = session.DependenceOf(id);
            var row = Add(parent, rowCls);
            Text(row, "의존도", nameCls);
            var bar = Add(row, barCls);
            var fill = Add(bar, fillCls);
            fill.style.width = Length.Percent(v);
            fill.style.backgroundColor = fillColor;
            for (int b = 1; b < 5; b++)
            {
                var tick = new VisualElement { pickingMode = PickingMode.Ignore };
                tick.style.position = Position.Absolute;
                tick.style.left = Length.Percent(b * Story.BandWidth);
                tick.style.top = 0; tick.style.bottom = 0; tick.style.width = 1;
                tick.style.backgroundColor = tickColor;
                bar.Add(tick);
            }
            Text(row, $"{v:0}", valueCls);
            // the band names line up under the bar: blank cells in the name and value columns
            var under = Add(parent, rowCls);
            under.style.minHeight = 0; under.style.height = StyleKeyword.Auto;
            under.style.marginTop = 0; under.style.paddingTop = 0;
            Text(under, "", nameCls);
            var strip = new VisualElement();
            under.Add(strip);
            strip.style.flexGrow = 1; strip.style.flexDirection = FlexDirection.Row;
            Text(under, "", valueCls);
            int now = session.Dominant(id);
            for (int b = 0; b < 5; b++)
            {
                var l = Text(strip, Story.StanceName((Stance)b), labelCls);
                l.style.flexGrow = 1; l.style.flexBasis = 0; l.style.fontSize = 14;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.marginLeft = 0; l.style.marginRight = 0;
                l.style.opacity = b == now ? 1f : 0.45f;
                if (b == now) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            }
        }

        // Plain words for where the value sits: "의존도 46 · 40~60 구간이라 관망입니다".
        string DependenceNote(string id)
        {
            int b = session.Dominant(id);
            return $"의존도 {session.DependenceOf(id):0} · {b * Story.BandWidth:0}~{(b + 1) * Story.BandWidth:0} 구간이라 {OpsSession.StanceLabel(b)}입니다";
        }

        const string DependenceHelp = "의존도는 이 사람이 리바이어던에게 얼마나 기대는지를 0~100으로 나타냅니다. 낮은 쪽부터 저항, 의심, 관망, 지지, 예속의 다섯 구간으로 나누고, 의존도가 들어 있는 구간이 이 사람의 입장입니다. " +
            "의존도는 매주 바뀝니다. 기분이 좋을 때, 이 사람이 지지하는 정책을 시행할 때, 유도 정책이 많고 리바이어던의 권한이 넓을수록 오르고, 이 사람이 반대하는 정책과 통제 정책을 시행할 때, 숨은 통제를 눈치챌 때 내려갑니다. 사건과 주민 장면에서 고른 대응도 의존도를 바꿉니다.";

        // ------------------------------------------------------------------ arc scene

        void ShowScene()
        {
            var def = Story.Scene(session.PendingScene);
            if (def == null)
                return;
            if (roomTrial && RoomScene(def))   // the overseer's camera and the transcript (OpsRoomScreens.cs)
                return;
            var body = OpenOverlay($"관찰 기록 · {def.Title}", "ops-modal--event scene-modal", closable: false);
            var a = Residents.Get(def.A);
            var b = Residents.Get(def.B);
            Text(body, $"{a?.Name}의 이야기 · {def.Step}장", "scene-kicker");

            var stage = Add(body, "scene-stage");
            VisualElement Face(ResidentDef r, string side)
            {
                var holder = Add(stage, "scene-face scene-face--" + side);
                var portrait = new CastPortrait(r.Id, tall: true) { Expression = MoodFace(r) };
                portrait.AddToClassList("scene-portrait");
                holder.Add(portrait);
                Text(holder, $"{r.Name} · {r.Job}", "scene-name");
                Text(holder, OpsSession.StanceLabel(session.Dominant(r.Id)), "scene-stance");
                return holder;
            }
            var left = Face(a, "left");
            var talk = Add(stage, "scene-talk");
            var right = Face(b, "right");
            var transcript = new ScrollView();
            transcript.AddToClassList("scene-transcript");
            talk.Add(transcript);
            var foot = Add(body, "scene-foot");

            int at = 0;
            Label current = null;
            IVisualElementScheduledItem typing = null;
            string full = "";
            void Finish()
            {
                typing?.Pause();
                if (current != null)
                    current.text = full;
            }
            void ShowAnswers()
            {
                foot.Clear();
                if (def.Options.Count == 0)
                {
                    Text(foot, def.Note ?? "", "scene-note");
                    var row = Add(foot, "ops-row");
                    Add(row, "spacer");
                    MakeButton(row, "기록 종료", () => ChooseScene(-1), "ops-primary").name = "tut-scene--1";   // the tutorial points at it
                    return;
                }
                Text(foot, "AI의 대응", "section-title");
                var options = Add(foot, "ops-options");
                // each answer's effect as the charter indicators ImpactWeeks ahead
                var baseline = session.CharterAhead(new Delta(), OpsTuning.ImpactWeeks);
                for (int i = 0; i < def.Options.Count; i++)
                {
                    int pick = i;
                    var option = def.Options[i];
                    var button = new Button(() => ChooseScene(pick)) { name = "tut-scene-" + i };
                    button.AddToClassList("ops-option");
                    button.AddToClassList("ops-option--" + option.Tag.ToString().ToLowerInvariant());
                    var head = Add(button, "ops-option-head");
                    Text(head, $"[{OpsEvents.TagName(option.Tag)}]", "ops-tag");
                    Text(head, option.Label, "ops-option-label");
                    var fx = session.CharterImpact(option.Effect * OpsTuning.EventScale, OpsTuning.ImpactWeeks, baseline);
                    Text(button, ImpactFoot(ImpactText(fx)), "ops-card-foot");
                    options.Add(button);
                }
            }
            void Next()
            {
                if (typing != null && current != null && current.text != full)
                {
                    Finish();
                    return;
                }
                if (at >= def.Lines.Count)
                    return;
                var line = def.Lines[at++];
                bool fromA = line.Who == 0;
                left.EnableInClassList("scene-face--speaking", fromA);
                right.EnableInClassList("scene-face--speaking", !fromA);
                var bubble = Add(transcript.contentContainer, "scene-line scene-line--" + (fromA ? "left" : "right"));
                Text(bubble, (fromA ? a : b)?.Name, "scene-line-name");
                current = Text(bubble, "", "scene-line-text");
                full = line.Text;
                int shown = 0;
                typing?.Pause();
                typing = current.schedule.Execute(() =>
                {
                    shown = Math.Min(full.Length, shown + 2);
                    current.text = full.Substring(0, shown);
                }).Every(24).Until(() => shown >= full.Length);
                transcript.schedule.Execute(() => transcript.scrollOffset = new Vector2(0f, float.MaxValue)).StartingIn(30);
                sfx?.Play(Cue.Select, 0.5f);
                if (at >= def.Lines.Count)
                    ShowAnswers();
            }
            talk.RegisterCallback<ClickEvent>(_ => Next());
            var nextRow = Add(foot, "ops-row");
            Text(nextRow, "대화를 누르면 다음 줄로 넘어갑니다", "ops-note");
            Add(nextRow, "spacer");
            MakeButton(nextRow, "다음 ▶", Next, "ops-primary").name = "tut-next";
            Next();
        }

        void ChooseScene(int option)
        {
            var def = Story.Scene(session.PendingScene);
            var before = def == null ? null : new[] { def.A, def.B }.ToDictionary(id => id, id => session.Dominant(id));
            var result = session.ResolveScene(option);
            if (result == null)
            {
                sfx.Play(Cue.Deny);
                return;
            }
            sfx.Play(Cue.Choose);
            if (roomTrial && RoomSceneResult(def, result, before))
            {
                Refresh();
                return;
            }
            var body = OpenOverlay(def.Title, "ops-modal--narrow", closable: false);
            Text(body, result, "ops-para");
            foreach (var pair in before)
            {
                int now = session.Dominant(pair.Key);
                var r = Residents.Get(pair.Key);
                Text(body, now != pair.Value
                    ? $"{r.Name}: {OpsSession.StanceLabel(pair.Value)} → {OpsSession.StanceLabel(now)}"
                    : $"{r.Name}: {OpsSession.StanceLabel(now)}", "scene-result-stance" + (now != pair.Value ? " scene-result-stance--changed" : ""));
            }
            var row = Add(body, "ops-row");
            Add(row, "spacer");
            MakeButton(row, "확인", () =>
            {
                CloseOverlay();
                if (session.IsOver)
                    ShowEnd();
            }, "ops-primary").name = "tut-ok";
            Refresh();
        }

        // A finished scene, read again from the citizen page.
        void ShowTranscript(SceneDef def)
        {
            if (overlayOpen)
                return;
            bool wasPaused = paused;
            paused = true;
            var body = OpenOverlay($"관찰 기록 · {def.Title}", "ops-modal--narrow", onClose: () => paused = wasPaused);
            var a = Residents.Get(def.A);
            var b = Residents.Get(def.B);
            foreach (var line in def.Lines)
            {
                bool fromA = line.Who == 0;
                var bubble = Add(body, "scene-line scene-line--" + (fromA ? "left" : "right"));
                Text(bubble, (fromA ? a : b)?.Name, "scene-line-name");
                Text(bubble, line.Text, "scene-line-text");
            }
            if (!string.IsNullOrEmpty(def.Note))
                Text(body, def.Note, "scene-note");
        }

        // ------------------------------------------------------------------ overheard talk

        void OnTalkOverheard(TalkDef talk)
        {
            var visible = sim.VisibleCast.ToList();
            bool onCamera = currentPage == Page.Watch && visible.Contains(talk.A) && visible.Contains(talk.B);
            if (onCamera)
            {
                for (int i = 0; i < talk.Lines.Count; i++)
                {
                    var line = talk.Lines[i];
                    sim.schedule.Execute(() => sim.Say(line.Who == 0 ? talk.A : talk.B, line.Text)).StartingIn(i * 2600);
                }
                return;
            }
            var a = Residents.Get(talk.A);
            var b = Residents.Get(talk.B);
            Banner(BannerKind.Info, "엿들은 대화", $"{a?.Name} · {b?.Name}", $"“{talk.Lines[0].Text}”", 3.2f);
        }

        // ------------------------------------------------------------------ citizen page: stance and story

        [NonSerialized] int citizenTab;

        void CitizenTabs(VisualElement info, ResidentDef def)
        {
            var row = Add(info, "ctabs");
            string[] names = { "프로필", "입장과 관계", "이야기" };
            for (int i = 0; i < names.Length; i++)
            {
                int at = i;
                var tab = MakeButton(row, names[i], () =>
                {
                    citizenTab = at;
                    sfx.Play(Cue.Tab);
                    RenderPage();
                }, "ctab");
                tab.EnableInClassList("ctab--on", citizenTab == i);
            }
        }

        void StanceBars(VisualElement parent, string id) =>
            DependenceBar(parent, id, StanceColors[session.Dominant(id)], "stance-row", "stance-name", "mini-bar mini-bar--wide", "mini-fill", "stance-value num", "stance-name", new Color(1f, 1f, 1f, 0.35f));

        void RenderCitizenStance(VisualElement content, ResidentDef def)
        {
            int dominant = session.Dominant(def.Id);
            var head = Add(content, "stance-head");
            Text(head, "지금의 입장", "section-title");
            var tag = Text(head, OpsSession.StanceLabel(dominant), "stance-tag");
            tag.style.backgroundColor = StanceColors[dominant];
            StanceBars(content, def.Id);
            Text(content, DependenceHelp, "ops-note");

            Text(content, "관계", "section-title");
            foreach (var rel in Story.RelationsOf(def.Id))
            {
                var other = Residents.Get(rel.A == def.Id ? rel.B : rel.A);
                var row = Add(content, "relation-row");
                var face = new CastPortrait(other.Id) { Expression = MoodFace(other) };
                face.AddToClassList("relation-face");
                row.Add(face);
                var text = Add(row, "relation-text");
                var name = Add(text, "relation-name-row");
                Text(name, other.Name, "relation-name");
                Text(name, OpsSession.StanceLabel(session.Dominant(other.Id)), "relation-stance");
                Text(text, rel.Text, "relation-desc");
                var otherId = other.Id;
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    featured = otherId;
                    sfx.Play(Cue.Select);
                    RenderPage();
                    RefreshResident();
                });
            }

            Text(content, "입장 변화 기록", "section-title");
            var changes = session.StanceLog.Where(c => c.Id == def.Id).Reverse().Take(12).ToList();
            if (changes.Count == 0)
                Text(content, "아직 입장이 바뀐 적이 없습니다.", "ops-note");
            foreach (var c in changes)
            {
                var row = Add(content, "stance-log");
                Text(row, $"{OpsSession.Start.AddDays(c.Day):yyyy.MM.dd}", "goal-log-date num");
                Text(row, $"{OpsSession.StanceLabel(c.From)} → {OpsSession.StanceLabel(c.To)}", "stance-log-change");
                Text(row, c.Reason, "stance-log-reason");
            }
        }

        void RenderCitizenStory(VisualElement content, ResidentDef def)
        {
            var arc = Story.Scenes.Where(s => s.Arc == def.Id).OrderBy(s => s.Step).ToList();
            Text(content, $"{def.Name}의 이야기 · 주제 '{def.Theme}'", "section-title");
            if (arc.Count == 0)
                Text(content, "이 사람의 이야기는 아직 기록되지 않았습니다.", "ops-note");
            else
            {
                var steps = Add(content, "arc-steps");
                foreach (var scene in arc)
                {
                    bool seen = session.ScenesSeen.Contains(scene.Id);
                    var step = Add(steps, "arc-step" + (seen ? " arc-step--seen" : ""));
                    Text(step, $"{scene.Step}장", "arc-step-no");
                    Text(step, seen ? scene.Title : "아직 일어나지 않았습니다", "arc-step-title");
                    if (seen)
                    {
                        var s = scene;
                        step.RegisterCallback<ClickEvent>(_ =>
                        {
                            sfx.Play(Cue.Select);
                            ShowTranscript(s);
                        });
                        step.tooltip = "눌러서 다시 보기";
                    }
                }
            }

            Text(content, "엿들은 대화", "section-title");
            var talks = session.Overheard.AsEnumerable().Reverse()
                .Select(o => (o.Day, talk: Story.TalkOf(o.Id)))
                .Where(x => x.talk != null && (x.talk.A == def.Id || x.talk.B == def.Id)).Take(6).ToList();
            if (talks.Count == 0)
                Text(content, "아직 이 사람의 대화를 엿듣지 못했습니다.", "ops-note");
            foreach (var (day, talk) in talks)
            {
                var box = Add(content, "overheard");
                var other = Residents.Get(talk.A == def.Id ? talk.B : talk.A);
                Text(box, $"{OpsSession.Start.AddDays(day):yyyy.MM.dd} · {other?.Name}{Josa.Gwa(other?.Name)}", "overheard-head");
                foreach (var line in talk.Lines)
                    Text(box, $"{Residents.Get(line.Who == 0 ? talk.A : talk.B)?.Name}: {line.Text}", "overheard-line");
            }
        }
    }
}

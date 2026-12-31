using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The first month of the first game, as a forced tutorial (2026-12-17). Tutorial.Next (Sector.Ops) says which step
    // of the script comes now; this file finds the one button that takes it on the current screen (dock command,
    // field, card, option… named 'tut-*' where they are built), shades everything else (the shades also stop clicks)
    // and says why in a card beside it. Time runs only in the script's Run step; anything the script doesn't know
    // (another modal) is let through. It ends when the first monthly report arrives, and the profile then remembers
    // that the tutorial was done (OpsSaveStore.TutorialDone): later games may skip it, which plays the same script
    // at once (SkipTutorial), so both start the second month from the same city.
    public partial class OpsScreen
    {
        // the briefing shown now leads into the tutorial
        [NonSerialized] bool tutorAhead;
        [NonSerialized] bool tutorOn;
        VisualElement tutLayer, tutFrame, tutCard, tutChecks, tutActRow;
        readonly VisualElement[] tutShades = new VisualElement[4];
        Label tutTitle, tutText;
        Button tutAct;
        [NonSerialized] Action tutActDo;
        [NonSerialized] VisualElement tutTarget;
        [NonSerialized] string tutKey;
        // the scripted option of the waiting event (OptimalFor plays the city ahead, so it is worked out once)
        [NonSerialized] string tutEventId;
        [NonSerialized] int tutEventPick;
        [NonSerialized] bool tutEventBest, tutEventBlocked;

        void BeginTutorial(bool watched)
        {
            tutorAhead = true;
            ShowBriefing(watched ? 1 : 0);
        }

        void StartTutorial()
        {
            tutorAhead = false;
            if (mainHud == null || session == null)
                return;
            tutorOn = true;
            GoTo(Page.Overview);
            paused = true;
            RefreshTime();
            BuildTutorial();
            if (modelCity != null)
                modelCity.pointerBlocked = _ => true;   // the city ignores the pointer: only the lit button answers
            sfx?.Play(Cue.Reveal, 0.6f);
        }

        void BuildTutorial()
        {
            tutLayer?.RemoveFromHierarchy();
            tutLayer = Add(root, "tour tut");
            tutLayer.pickingMode = PickingMode.Ignore;
            tutLayer.style.display = DisplayStyle.Flex;
            for (int i = 0; i < 4; i++)
                tutShades[i] = Add(tutLayer, "tour-shade tut-shade");
            tutFrame = Add(tutLayer, "tour-frame tut-frame");
            tutFrame.pickingMode = PickingMode.Ignore;
            tutCard = Add(tutLayer, "tour-card tut-card");
            Text(tutCard, "튜토리얼 · 첫 달 운영", "tut-kicker");
            tutChecks = Add(tutCard, "tut-checks");
            tutTitle = Text(tutCard, "", "tour-title");
            tutText = Text(tutCard, "", "tour-text");
            tutActRow = Add(tutCard, "ops-row");
            MakeButton(tutActRow, "시작 화면으로", () => { StopTutorial(); BackToTitle(); }, "ops-small tour-skip");
            Add(tutActRow, "spacer");
            tutAct = MakeButton(tutActRow, "", () => tutActDo?.Invoke(), "ops-primary");
            tutKey = null;
            tutTarget = null;
            if (roomTrial)
                BuildRoomTutorial();
        }

        void StopTutorial()
        {
            tutorOn = false;
            tutorAhead = false;
            tutLayer?.RemoveFromHierarchy();
            tutLayer = null;
            if (modelCity != null)
                modelCity.pointerBlocked = null;
            if (todoBox != null)
                todoBox.style.display = StyleKeyword.Null;
        }

        // the first monthly report: the tutorial is done
        void FinishTutorial()
        {
            StopTutorial();
            OpsSaveStore.TutorialDone = true;
            var pending = Tutorial.PendingBuild(session);
            Banner(BannerKind.Leviathan, "튜토리얼 완료", "첫 달 운영을 마쳤습니다",
                "다음 달부터는 직접 운영합니다. " + (pending != null ? $"행정력이 모이면 {Facilities.Get(pending).Name}{Eul(Facilities.Get(pending).Name)} 지으십시오. " : "") +
                "무엇을 해야 할지 모르겠으면 화면 오른쪽의 '지금 할 일'을 보십시오.", 7f);
        }

        // Later games may skip the tutorial: the same script plays the first month at once, quietly on a copy (no
        // banners for every log line), and the game opens on the first monthly report.
        void SkipTutorial()
        {
            var copy = OpsSession.Load(session.Save());
            Tutorial.Run(copy);
            Begin(copy);
            OpsSaveStore.Save(session);
            sfx.Play(Cue.Settle);
            Toast("튜토리얼과 같은 방식으로 첫 달을 운영했습니다. 첫 월간 결산 보고서를 확인하십시오.");
        }

        // a game loaded in its first month before the tutorial was ever finished goes on with it
        void ResumeTutorialIfDue()
        {
            if (!OpsSaveStore.TutorialDone && session.Report == null && session.Day < 31 && Tutorial.Next(session) != Tutorial.Step.Done)
                StartTutorial();
        }

        // ------------------------------------------------------------------ per frame

        void TickTutorial()
        {
            if (!tutorOn)
                return;
            if (tutLayer == null || tutLayer.panel == null)
                BuildTutorial();   // the document was rebuilt (an asset refresh in play mode)
            var step = Tutorial.Next(session);
            if (step == Tutorial.Step.Done)
            {
                FinishTutorial();
                return;
            }
            // time runs only when the script says so
            if (step != Tutorial.Step.Run && !paused)
            {
                paused = true;
                RefreshTime();
            }
            if (todoBox != null)
                todoBox.style.display = DisplayStyle.None;   // the card says what to do; '지금 할 일' would say it twice

            var (target, title, text, act, actDo) = TutorialSpot(step);
            if (target == null && title == null)
            {
                tutLayer.style.display = DisplayStyle.None;   // something the script doesn't know: let it through
                return;
            }
            tutLayer.style.display = DisplayStyle.Flex;
            if (root.IndexOf(tutLayer) != root.childCount - 1)
                tutLayer.BringToFront();

            bool waiting = step == Tutorial.Step.Run && !paused;
            string key = title + "|" + text + "|" + act;
            if (key != tutKey)
            {
                tutKey = key;
                tutTitle.text = title;
                tutText.text = text;
                tutActDo = actDo;
                tutAct.text = act ?? "";
                tutAct.style.display = act != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (roomTrial)
                    RoomTutorialText(text, waiting);
                RenderTutorialChecks();
            }
            if (target != tutTarget)
            {
                tutTarget = target;
                // a button inside a scrolled list or window is scrolled into view
                for (var e = target?.parent; e != null; e = e.parent)
                    if (e is ScrollView scroll)
                    {
                        scroll.ScrollTo(target);
                        break;
                    }
            }
            tutLayer.EnableInClassList("tut--wait", waiting);
            tutLayer.EnableInClassList("tut--modal", overlayOpen);
            var spot = target == null ? (Rect?)null : BoxOf(new[] { target });
            PlaceSpot(spot, tutShades, tutFrame, tutCard);
            if (roomTrial)
                PlaceRoomSpot(spot, waiting);
        }

        void RenderTutorialChecks()
        {
            var items = new List<(string name, bool done)>
            {
                ("지시", session.DirectiveOffer == null),
                ("정책", session.IsActive(Tutorial.Policy)),
                ("시설", Tutorial.Builds.All(session.Built.Contains)),
                ("연구", Tutorial.ResearchStarted(session)),
                ("첫 결산", session.Report != null),
            };
            if (roomTrial)
            {
                RenderRoomChecks(items);
                return;
            }
            tutChecks.Clear();
            foreach (var (name, done) in items)
            {
                var c = Text(tutChecks, (done ? "● " : "○ ") + name, "tut-check");
                c.EnableInClassList("tut-check--done", done);
            }
        }

        // What to press now: the target (null = shade everything), the card's title and text, and an optional card
        // button. A null title means the screen shows something the script doesn't know.
        (VisualElement target, string title, string text, string act, Action actDo) TutorialSpot(Tutorial.Step step)
        {
            VisualElement Named(string name) => root.Q(name);
            (VisualElement, string, string, string, Action) Spot(VisualElement e, string title, string text) => (e, title, text, null, null);
            (VisualElement, string, string, string, Action) Dock(Page page, string title, string text) =>
                Spot(mhCommands.TryGetValue(page, out var c) ? c.button : null, title, text + $" 화면 아래의 '{PageLabel(page)}'{Eul(PageLabel(page))} 누르십시오.");

            // a result window from the last answer
            var ok = Named("tut-ok");
            if (overlayOpen && ok != null)
                return Spot(ok, "결과 확인", "고른 대응의 결과입니다. 내용을 읽은 다음 '확인'을 누르십시오.");

            switch (step)
            {
                case Tutorial.Step.Event:
                {
                    var def = OpsEvents.Get(session.PendingEvent);
                    var button = Named("tut-event-0") != null ? Named("tut-event-" + EventPick(def)) : null;
                    if (!overlayOpen || button == null)
                        return (null, null, null, null, null);
                    var option = def.Options[tutEventPick];
                    return Spot(button, "주민 사건",
                        "사건이 일어나면 시간이 멈추고, 리바이어던이 대응 방법을 고릅니다. 대응마다 4주 뒤 도시 평가 지표가 바뀔 범위가 표시되고, '… 기준 최선' 표시는 어떤 기준으로 보았을 때 가장 좋은 대응인지 알려 줍니다. " +
                        (tutEventBest ? "세계연합은 도시 평가 지표의 합으로 운영을 평가하므로, 이번에는 세계연합 평가 기준으로 가장 좋은 대응을 고릅니다. "
                         : (tutEventBlocked ? "세계연합 평가 기준으로 가장 좋은 대응은 지금 고를 수 없습니다. 그래서 "
                                            : "이번 사건은 어느 대응을 골라도 세계연합 평가 기준으로는 결과가 같아서, 그 기준의 '최선' 표시가 붙은 대응이 없습니다. 그래서 ") +
                           (option.Tag == ResponseTag.Guide ? "주민이 개입을 알아채지 못하는 [유도] 대응을 고릅니다. " : "고를 수 있는 대응 가운데 첫 번째를 고릅니다. ")) +
                        $"'{option.Label}'{Eul(option.Label)} 누르십시오.");
                }
                case Tutorial.Step.Scene:
                {
                    var scene = Story.Scene(session.PendingScene);
                    if (!overlayOpen || scene == null)
                        return (null, null, null, null, null);
                    int pick = Tutorial.SceneOption(scene);
                    var button = Named("tut-scene-" + pick);
                    if (button != null)
                        return Spot(button, "주민 이야기", pick < 0
                            ? "관찰 기록을 끝까지 읽었습니다. '기록 종료'를 누르십시오."
                            : $"대화를 들은 리바이어던이 어떻게 대응할지 고릅니다. 이번에는 주민이 눈치채지 못하게 방향을 바꾸는 [유도] 대응을 고릅니다. '{scene.Options[pick].Label}'{Eul(scene.Options[pick].Label)} 누르십시오.");
                    var next = Named("tut-next");
                    return next == null ? (null, null, null, null, null)
                        : Spot(next, "주민 이야기", "관찰 카메라가 주민 두 사람의 대화를 기록했습니다. 주민의 이야기는 해마다 이어지고, 리바이어던의 대응에 따라 주민의 입장이 바뀝니다. '다음 ▶'을 눌러 대화를 끝까지 읽으십시오.");
                }
                case Tutorial.Step.Directive:
                {
                    var def = Goals.Get(session.DirectiveOffer[Tutorial.DirectiveIndex(session)]);
                    var accept = Named("tut-directive-" + def.Id);
                    if (overlayOpen && accept != null)
                        return Spot(accept, "세계연합의 지시",
                            (def.Id == Tutorial.Directive
                                ? $"'{def.Title}' 지시는 이번 분기가 끝날 때까지 집단 행동이 두 번 이상 일어나지 않게 하는 지시입니다. 첫 달에 정책과 시설로 주민의 불만을 낮추면 지킬 수 있습니다. "
                                : $"이번 분기에는 '{def.Title}' 지시를 받습니다. 카드에 지시의 내용과 지금까지의 진행 정도가 나와 있습니다. ") +
                            $"달성하면 보상({def.RewardText})을 받고, 달성하지 못하면 벌칙({def.PenaltyText})을 받습니다. '이 지시를 받습니다'를 누르십시오.");
                    if (overlayOpen)
                        return (null, null, null, null, null);
                    return (null, "세계연합의 지시",
                        "2071년 1월 1일, 섹터 알파의 운영을 시작합니다. 이 튜토리얼은 첫 달을 가장 좋은 방법으로 운영하면서 게임의 흐름을 보여 줍니다. " +
                        "먼저 세계연합의 지시를 고릅니다. 세계연합은 분기마다 지시 세 가지를 내리고, 리바이어던은 그중 하나를 받을 수 있습니다.",
                        "지시 보기", OpenDirectives);
                }
                case Tutorial.Step.Policy:
                {
                    var def = Policies.Get(Tutorial.Policy);
                    string field = Policies.FieldName(def.Field);
                    if (overlayOpen)
                        return (null, null, null, null, null);
                    if (currentPage != Page.Policy)
                        return Dock(Page.Policy, $"첫 정책: {def.Name}", "다음은 정책입니다. 정책은 월간 결산 직후에만 켜고 끌 수 있으므로, 첫 달의 정책은 지금 정해야 합니다.");
                    if (selectedField != def.Field)
                        return Spot(Named("tut-field-" + def.Field), $"첫 정책: {def.Name}", $"{def.Name}{Eun(def.Name)} {field} 분야의 정책입니다. 왼쪽에서 '{field}'{Eul(field)} 누르십시오.");
                    return Spot(Named("tut-enable-" + def.Id), $"첫 정책: {def.Name}",
                        $"{def.Name}{Eun(def.Name)} 식료품과 생필품을 가구마다 정해진 양만큼 나눠 주는 [통제] 정책입니다. 입주 첫 달에는 주민의 생활이 아직 자리 잡지 않아서, 배급으로 생활 복지와 사회 안정이 오릅니다. " +
                        "다만 [통제] 정책은 주민이 알아채기 때문에, 석 달마다 하는 주민 설문에서 주민 신뢰를 낮춥니다. 또 시간이 지날수록 효과가 약해집니다. 연구를 마쳐 [유도] 정책을 선택할 수 있게 되면 그 정책으로 바꾸는 것이 좋습니다. '시행'을 누르십시오.");
                }
                case Tutorial.Step.Build:
                {
                    string id = Tutorial.NextBuild(session);
                    var def = Facilities.Get(id);
                    int zone = Tutorial.BuildZone(session, id);
                    string zname = Society.Zones[zone].Name;
                    string title = $"시설 건설: {def.Name}";
                    if (overlayOpen)
                        return (null, null, null, null, null);
                    if (currentPage != Page.Facility)
                        return Dock(Page.Facility, title, id == Tutorial.Builds[0]
                            ? "다음은 시설입니다. 시설은 행정력을 써서 짓고, 지은 다음에는 매주 효과를 냅니다."
                            : $"연구를 시작하고도 행정력이 {def.Cost:0} 이상 모였으므로, {def.Name}도 짓습니다.");
                    if (buildZone != zone)
                        return Spot(Named("tut-zone-" + zone), title, OpsSession.Suits(id, zone)
                            ? $"{def.Name}{Eun(def.Name)} {zname}에 잘 어울리는 시설이라서 이곳에 지으면 효과가 1.5배가 됩니다. 위쪽에서 '{zname.Replace(" 지구", "")}'{Eul(zname.Replace(" 지구", ""))} 누르십시오."
                            : $"{def.Name}{Eul(def.Name)} {zname}에 짓습니다. 위쪽에서 '{zname.Replace(" 지구", "")}'{Eul(zname.Replace(" 지구", ""))} 누르십시오.");
                    if (selectedFacility != id)
                        return Spot(Named("tut-fac-" + id), title, $"{(roomTrial ? "왼쪽" : "아래")} 시설 목록에서 '{def.Name}' 카드를 누르십시오. 카드의 숫자는 짓는 데 드는 행정력입니다.");
                    string why = id == "care"
                        ? "돌봄 센터는 노인과 아픈 사람을 돌보는 곳으로, 매주 생활 복지와 사회 안정을 올립니다. 올해 세계연합이 예보한 전염병에 대비하는 데에도 도움이 됩니다."
                        : id == "park"
                            ? $"공원은 주민이 쉬고 모이는 생활 시설입니다. 짓는 데 드는 행정력은 {def.Cost:0}, 매주 나가는 유지비는 {def.Upkeep:0}이고, 매주 생활 복지와 사회 안정을 올립니다."
                            : def.Description;
                    return Spot(Named("tut-build"), title, roomTrial ? $"{why} 오른쪽 착공 신청서의 '착공 승인'을 누르십시오." : $"{why} 오른쪽 아래의 '{zname}에 건설'을 누르십시오.");
                }
                case Tutorial.Step.Research:
                {
                    var def = Research.Get(Tutorial.ResearchId);
                    string branch = Research.BranchName(def.Branch);
                    int tab = Array.IndexOf(Research.AllBranches, def.Branch);
                    string title = $"연구 시작: {def.Name}";
                    if (overlayOpen)
                        return (null, null, null, null, null);
                    if (currentPage != Page.Research)
                        return Dock(Page.Research, title, $"연구에 필요한 정보와 행정력이 모였습니다(정보 {def.Info:0}, 행정력 {def.Energy:0}).");
                    if ((subPage.TryGetValue(Page.Research, out var t) ? t : 0) != tab)
                        return Spot(Named("tut-branch-" + def.Branch), title, $"{def.Name}{Eun(def.Name)} {branch} 분야의 첫 연구입니다. 위쪽에서 '{branch}'{Eul(branch)} 누르십시오.");
                    if (selectedResearch != def.Id)
                        return Spot(Named("tut-res-" + def.Id), title, $"'{def.Name}'{Eul(def.Name)} 누르십시오.");
                    return Spot(Named("tut-research"), title,
                        $"{def.Description} 행정력이 늘면 다음 달부터 정책과 시설을 더 많이 운영할 수 있습니다. 연구는 한 번에 하나씩만 진행합니다. '연구 시작'을 누르십시오.");
                }
                case Tutorial.Step.Anomaly:
                {
                    var a = Tutorial.NextAnomaly(session);
                    var need = Research.Get(Tutorial.ResearchId);
                    string title = "이상 징후 대응";
                    if (overlayOpen)
                    {
                        var respond = Named("tut-respond-" + Tutorial.AnomalyResponse(session, a));
                        if (respond == null)
                            return (null, null, null, null, null);
                        var r = Tension.ResponsesFor(a.Kind)[Tutorial.AnomalyResponse(session, a)];
                        // the control room's file: the key is pressed first, then 대응 승인 (OpsRoomPages.cs)
                        var approve = Named("tut-approve");
                        if (approve != null && roomPick == Tutorial.AnomalyResponse(session, a))
                            return Spot(approve, title, $"'{r.Label}'{Eul(r.Label)} 골랐습니다. '대응 승인'을 누르면 대응을 실행합니다.");
                        return Spot(respond, title, $"대응마다 내려가는 긴장도와 얻는 정보가 다릅니다. 지금은 연구에 쓸 정보가 필요하므로, 정보를 가장 많이 얻는 대응을 고릅니다. '{r.Label}'{Eul(r.Label)} 누르십시오.");
                    }
                    string lead = $"관찰 카메라에 이상 징후가 잡혔습니다. 이상 징후에 대응하면 그 지구의 긴장도가 내려가고 정보를 얻습니다. 연구를 시작하려면 정보가 {need.Info:0} 필요하고, 지금 정보는 {session.Info:0}입니다.";
                    if (currentPage != Page.Watch)
                        return Dock(Page.Watch, title, lead);
                    var card = Named("tut-anomaly-" + a.Id);
                    if ((subPage.TryGetValue(Page.Watch, out var w) ? w : 0) != 0 || card == null)
                    {
                        // the list was drawn before this anomaly appeared (or another tab is open): draw it again
                        subPage[Page.Watch] = 0;
                        RenderPage();
                        card = Named("tut-anomaly-" + a.Id);
                    }
                    return Spot(card, title, $"{(roomTrial ? "아래 출력 쪽지에서" : "오른쪽 목록에서")} 이 이상 징후를 누르십시오. {Society.Zones[a.Zone].Name}에서 포착된 {Tension.KindName(a.Kind)}입니다.");
                }
                default:   // Run
                {
                    var clock = mainHud.Q(className: "mh-clock");
                    int left = (OpsSession.Start.AddMonths(1) - session.Date).Days;
                    if (overlayOpen)
                        return (null, null, null, null, null);
                    if (!paused)
                        return Spot(clock, "시간 경과 중",
                            $"첫 월간 결산까지 {left}일 남았습니다. 사건이 일어나거나 다음에 할 일이 생기면 시간이 저절로 멈춥니다. 2×나 4×를 누르면 시간이 더 빨리 흐릅니다.");
                    var research = Research.Get(Tutorial.ResearchId);
                    var pending = Tutorial.PendingBuild(session);
                    string why = !Tutorial.ResearchStarted(session)
                        ? session.Info < research.Info
                            ? $"연구를 시작하려면 정보가 {research.Info:0} 필요한데, 지금 정보는 {session.Info:0}입니다. 시간이 흐르면 관찰 카메라에 이상 징후가 잡히고, 이상 징후에 대응하면 정보를 얻습니다. "
                            : $"연구를 시작하려면 행정력이 {research.Energy:0} 필요한데, 지금 행정력은 {session.Energy:0}입니다. 행정력은 매주 들어옵니다. "
                        : pending != null
                            ? $"행정력이 {Facilities.Get(pending).Cost:0} 이상 모이면 {Facilities.Get(pending).Name}도 짓습니다. 지금 행정력은 {session.Energy:0}입니다. "
                            : "첫 달에 할 준비를 모두 마쳤습니다. 이제 다음 달 1일의 월간 결산까지 시간을 흐르게 합니다. ";
                    return Spot(clock, "시간 진행", why + "게임 속 하루는 실제 시간 8초입니다. ▶를 누르십시오.");
                }
            }
        }

        int EventPick(EventDef def)
        {
            if (tutEventId != def.Id)
            {
                tutEventId = def.Id;
                var best = Tutorial.Criteria(session, def);
                tutEventPick = Tutorial.EventOption(session, def, best);
                tutEventBest = Tutorial.BestForUnion(best[tutEventPick]);
                // a World Union best exists but cannot be chosen now (else every option ties under that criterion)
                tutEventBlocked = !tutEventBest && Enumerable.Range(0, def.Options.Count).Any(o => Tutorial.BestForUnion(best[o]));
            }
            return tutEventPick;
        }

        static string Eul(string word) => Josa.Eul(word);
        static string Eun(string word) => Josa.Eun(word);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using SKind = Sector.Ops.Settle.Kind;
using SMode = Sector.Ops.Settle.Mode;
using SLot = Sector.Ops.Settle.SettleLot;
using SState = Sector.Ops.Settle.LotState;
using SContent = Sector.Ops.Settle.SettleContent;
using SSession = Sector.Ops.Settle.SettleSession;

namespace Sector.UI
{
    // 입주 첫해 (trial, 2026-12-16): one year of the new core loop, started from the title's 시험판 button. The World
    // Union sends settlers in waves (the goal card shows the next one and how ready the city is); the player builds on
    // the model's lots, picks whether people or the AI run each facility, sets rules and answers events, then ends the
    // week. Logic: Sector.Ops.Settle (SettleSession). Layout Resources/UI/Settle.uxml, styles Settle.uss (st-*). The
    // main game stays loaded behind it, paused, and Update hands every frame to TickSettle while the trial runs.
    public partial class OpsScreen
    {
        [NonSerialized] SSession settle;
        [NonSerialized] VisualElement stRoot, stModal, stModalBox, stCard, stKinds, stRes, stReady, stLog, stGoal;
        [NonSerialized] Label stDate, stWeek, stCrews, stGoalDd, stGoalTitle, stVoiceLine, stFlash, stRulesNote;
        [NonSerialized] VisualElement stVoiceFace;
        [NonSerialized] int stSelected = -1;
        [NonSerialized] SKind? stKind;
        [NonSerialized] bool stModalOn, stModelDirty;
        [NonSerialized] IVisualElementScheduledItem stFlashOff;

        static readonly Dictionary<SKind, Color> KindColors = new Dictionary<SKind, Color>
        {
            [SKind.Home] = new Color32(236, 240, 248, 255), [SKind.Power] = new Color32(242, 200, 80, 255), [SKind.Supply] = new Color32(170, 180, 196, 255),
            [SKind.Shop] = new Color32(92, 160, 255, 255), [SKind.Care] = new Color32(240, 130, 150, 255), [SKind.Culture] = new Color32(90, 210, 150, 255),
        };

        // ------------------------------------------------------------------ start and leave

        void StartSettle()
        {
            if (modelCity == null)
            {
                Toast("이 장면에는 입체 모형이 없어서 시험판을 열 수 없습니다.");
                return;
            }
            sfx.Play(Cue.Assign);
            CloseTitlePanels();
            cinema = Cinema.None;
            cine.style.display = DisplayStyle.None;
            paused = true;
            if (mainHud != null) mainHud.style.display = DisplayStyle.None;
            if (modelHud != null) modelHud.hidden = true;
            modelCity.locked = false;
            modelCity.spin = 0f;
            modelCity.hour = 18f;
            modelCity.GoHome();

            if (settle != null) UnhookSettle();
            settle = new SSession();
            settle.Logged += OnSettleLog;
            settle.Finished += OnSettleFinished;
            settle.Arrived += OnSettleArrived;
            BuildSettleUi();

            modelCity.lotOverride = i => i < settle.Lots.Count ? StateCode(settle.Lots[i]) : -1;
            modelCity.lotRise = i => Rise(settle.Lots[i]);
            modelCity.onLotClick = OnSettleLot;
            modelCity.lotMark = MarkOf;
            modelCity.pointerBlocked = OverSettleUi;
            modelCity.groundTint = k => new Color(0, 0, 0, 0);   // no tension burning through: the trial has its own marks
            modelCity.RebuildNow();

            stSelected = -1;
            stKind = null;
            RefreshSettle();
            ShowSettleOpening();
        }

        void UnhookSettle()
        {
            settle.Logged -= OnSettleLog;
            settle.Finished -= OnSettleFinished;
            settle.Arrived -= OnSettleArrived;
        }

        void EndSettle()
        {
            if (settle == null) return;
            UnhookSettle();
            settle = null;
            stRoot?.RemoveFromHierarchy();
            stRoot = null;
            if (modelCity != null)
            {
                modelCity.lotOverride = null;
                modelCity.lotRise = null;
                modelCity.onLotClick = null;
                modelCity.lotMark = null;
                modelCity.pointerBlocked = null;
                modelCity.groundTint = null;
                modelCity.RebuildNow();
            }
            ShowTitle();
        }

        // ------------------------------------------------------------------ the model

        static int StateCode(SLot lot)
        {
            switch (lot.State)
            {
                case SState.Built: return 0;
                case SState.Open: return 1;
                case SState.Building: return lot.Started ? 2 : 1;
                default: return 3;
            }
        }

        static float Rise(SLot lot)
        {
            var def = SContent.Def(lot.Kind);
            return def == null ? 1f : Mathf.Clamp(lot.Progress / def.Weeks, 0.08f, 1f);
        }

        Color? MarkOf(int i)
        {
            if (settle == null || i >= settle.Lots.Count) return null;
            var lot = settle.Lots[i];
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 4f);
            if (i == stSelected) return new Color(0.45f, 0.9f, 1f, 0.95f);
            if (stKind == lot.Kind && lot.State == SState.Open) return new Color(0.35f, 0.95f, 0.75f, 0.55f * pulse);
            if (lot.State == SState.Building) return new Color(1f, 0.65f, 0.25f, 0.35f);
            if (i == modelCity.hoveredLot && SContent.Def(lot.Kind) != null) return new Color(0.45f, 0.9f, 1f, 0.35f);
            return null;
        }

        bool OverSettleUi(Vector2 screen)
        {
            if (stRoot?.panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(stRoot.panel, new Vector2(screen.x, Screen.height - screen.y));
            var e = stRoot.panel.Pick(p);
            return e != null && e != root;
        }

        void OnSettleLot(int i)
        {
            if (settle == null || stModalOn) return;
            if (i < 0 || i >= settle.Lots.Count) { SelectLot(-1); return; }
            sfx.Play(Cue.Select);
            SelectLot(i);
        }

        void SelectLot(int i)
        {
            stSelected = i;
            if (i >= 0)
            {
                var k = settle.Lots[i].Kind;
                stKind = SContent.Def(k) != null ? k : (SKind?)null;
            }
            RenderSettleKinds();
            RenderSettleCard();
        }

        // ------------------------------------------------------------------ build the screen

        void BuildSettleUi()
        {
            stRoot?.RemoveFromHierarchy();
            var tree = Resources.Load<VisualTreeAsset>("UI/Settle");
            var tc = tree.Instantiate();
            stRoot = tc.Q("settle");
            stRoot.RemoveFromHierarchy();
            var sheet = Resources.Load<StyleSheet>("UI/Settle");
            if (sheet != null) stRoot.styleSheets.Add(sheet);
            root.Add(stRoot);
            stRoot.BringToFront();

            stDate = stRoot.Q<Label>("date");
            stWeek = stRoot.Q<Label>("week");
            stRes = stRoot.Q("res");
            stGoal = stRoot.Q("goal");
            stGoalDd = stRoot.Q<Label>("goal-dd");
            stGoalTitle = stRoot.Q<Label>("goal-title");
            stReady = stRoot.Q("ready");
            stCrews = stRoot.Q<Label>("crews");
            stKinds = stRoot.Q("kinds");
            stCard = stRoot.Q("card");
            stVoiceFace = stRoot.Q("voice-face");
            stVoiceLine = stRoot.Q<Label>("voice-line");
            stLog = stRoot.Q("log");
            stFlash = stRoot.Q<Label>("flash");
            stModal = stRoot.Q("modal");
            stModalBox = stRoot.Q("modal-box");
            stRulesNote = stRoot.Q<Label>("rules-note");
            stRoot.Q<Button>("next").clicked += SettleNextWeek;
            stRoot.Q<Button>("rules").clicked += () => { sfx.Play(Cue.Click); ShowSettleRules(); };
            stRoot.Q<Button>("to-title").clicked += () => { sfx.Play(Cue.Click); EndSettle(); };
            StZero(stRoot);
            // Space ends the week; a focused button must not also take it as a press
            stRoot.RegisterCallback<NavigationSubmitEvent>(e => e.StopPropagation(), TrickleDown.TrickleDown);
        }

        static void StZero(VisualElement e) => e.Query<Label>().ForEach(l => l.AddToClassList("st-l"));

        static Label StLabel(VisualElement parent, string text, string cls)
        {
            var l = new Label(text);
            l.AddToClassList("st-l");
            foreach (var c in cls.Split(' ')) l.AddToClassList(c);
            parent.Add(l);
            return l;
        }

        static VisualElement StBox(VisualElement parent, string cls)
        {
            var e = new VisualElement();
            foreach (var c in cls.Split(' ')) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }

        // ------------------------------------------------------------------ per frame and per week

        void TickSettle()
        {
            if (stModelDirty && modelCity != null) { stModelDirty = false; modelCity.RebuildNow(); }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (!stModalOn && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) SettleNextWeek();
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (stModalOn && settle.PendingEvent == null && !settle.Over) CloseSettleModal();
                else if (stSelected >= 0 || stKind != null) { stKind = null; SelectLot(-1); }
            }
        }

        void SettleNextWeek()
        {
            if (settle == null || stModalOn || settle.Over) return;
            if (settle.PendingEvent != null) { ShowSettleEvent(); return; }
            sfx.Play(Cue.EndCycle);
            settle.EndWeek();
            stModelDirty = true;
            RefreshSettle();
            if (settle.Over) ShowSettleEnd();
            else if (settle.PendingEvent != null) ShowSettleEvent();
        }

        void OnSettleLog(string line)
        {
            if (stLog == null) return;
            RenderSettleLog();
        }

        void OnSettleFinished(SLot lot) => Flash($"{SContent.Def(lot.Kind).Name} 완공");
        void OnSettleArrived(Sector.Ops.Settle.WaveDef w) { sfx.Play(Cue.Alert); Flash($"{w.People:N0}명이 도착했습니다"); }

        void Flash(string text)
        {
            if (stFlash == null) return;
            stFlash.text = text;
            stFlash.AddToClassList("st-flash--on");
            stFlashOff?.Pause();
            stFlashOff = stFlash.schedule.Execute(() => stFlash.RemoveFromClassList("st-flash--on")).StartingIn(1800);
        }

        void RefreshSettle()
        {
            if (settle == null || stRoot == null) return;
            var n = settle.Read();
            var d = settle.Date;
            stDate.text = $"{d.Year}년 {d.Month}월 {d.Day}일";
            stWeek.text = $"{Math.Min(settle.Week, SContent.Weeks)}주째 · 52주 중";

            // resources
            stRes.Clear();
            float spare = n.PowerMade - n.PowerUsed;
            Chip("자재", $"{settle.Materials:N0}", $"매주 +{n.MaterialIncome:0}", settle.Materials < 30 ? 1 : 0);
            Chip("전력 (생산 / 사용)", $"{n.PowerMade:0} / {n.PowerUsed:0}", spare >= 0 ? $"남는 전력 {spare:0}" : $"모자란 전력 {-spare:0}", n.PowerRatio < 0.97f ? 2 : spare < 3 ? 1 : 0);
            Chip("집 (주민 / 집)", $"{n.Population:N0} / {n.Homes:N0}",
                n.Homeless > 0 ? $"집 없는 주민 {n.Homeless:N0}명" : n.TempHomes > 0 ? $"임시 거처 {n.TempHomes:N0}명분 포함" : $"빈 집 {n.Homes - n.Population:N0}채", n.Homeless > 0 ? 2 : n.TempHomes > 0 ? 1 : 0);
            Chip("일자리 (일자리 / 일손)", $"{n.Jobs:N0} / {n.Labour:N0}",
                n.Idle > 0 ? $"일 없는 주민 {n.Idle:N0}명" : $"모자란 일손 {n.Jobs - n.Labour:N0}명", n.IdleShare > 0.15f || n.Staffing < 0.9f ? 1 : 0);
            Chip("공사단", $"{n.Building} / {n.Crews}", n.Waiting > 0 ? $"순서를 기다리는 공사 {n.Waiting}곳" : "공사 중 / 공사단 수", 0);

            // the residents' two values
            Meter("sat", settle.Satisfaction, n.SatisfactionTarget, n.SatisfactionParts, true);
            Meter("pur", settle.Purpose, n.PurposeTarget, n.PurposeParts, false);

            RenderSettleGoal(n);
            stCrews.text = $"공사단 {n.Crews}팀이 한 번에 한 곳씩 짓습니다. 지금 {n.Building}곳 공사 중" + (n.Waiting > 0 ? $", {n.Waiting}곳 대기." : ".");
            RenderSettleKinds();
            RenderSettleCard();
            RenderSettleLog();

            stVoiceLine.text = settle.LastVoice ?? "윤재희: 첫 입주까지 7주 남았어요. 집부터 봐 주세요. 그다음은 전력이고요.";
            SetPicture(stVoiceFace, $"Cast/{settle.LastVoiceWho ?? "c07"}_neutral");

            var rules = stRoot.Q<Button>("rules");
            bool ready = settle.RuleReady && settle.Rules.Count < SContent.Rules.Length;
            rules.EnableInClassList("st-btn--rules-ready", ready);
            stRulesNote.text = settle.Over ? "" : ready ? "지금 정할 수 있습니다" : settle.Rules.Count >= SContent.Rules.Length ? "모두 시행 중" : $"{settle.RuleReadyWeek - settle.Week}주 뒤";
        }

        void Chip(string name, string value, string sub, int level)
        {
            var c = StBox(stRes, "st-chip" + (level == 2 ? " st-chip--bad" : level == 1 ? " st-chip--warn" : ""));
            StLabel(c, name, "st-chip-name");
            StLabel(c, value, "st-chip-value num");
            StLabel(c, sub, "st-chip-sub");
        }

        void Meter(string id, float value, float target, List<(string part, float value)> parts, bool fail)
        {
            stRoot.Q<Label>(id + "-value").text = $"{value:0}";
            float delta = target - value;
            stRoot.Q<Label>(id + "-trend").text = Math.Abs(delta) < 1 ? "유지" : delta > 0 ? $"▲ {target:0}을 향해 오릅니다" : $"▼ {target:0}을 향해 내립니다";
            var fill = stRoot.Q(id + "-fill");
            fill.style.width = Length.Percent(Mathf.Clamp(value, 0, 100));
            fill.EnableInClassList("st-bar-fill--bad", value < 25);
            fill.EnableInClassList("st-bar-fill--warn", value >= 25 && value < 45);
            var worst = parts.Where(p => p.part != "기본").OrderBy(p => p.value).FirstOrDefault();
            string why = worst.part != null && worst.value < -0.5f ? $"가장 크게 깎는 것: {worst.part} {worst.value:0}" : "깎는 요인이 거의 없습니다.";
            if (fail && value < 35) why += $" · {SContent.FailSatisfaction:0} 아래로 {SContent.FailWeeks}주가 이어지면 운영권을 잃습니다.";
            stRoot.Q<Label>(id + "-why").text = why;
        }

        // the next wave and how ready the city will be when it lands (counting what is being built)
        void RenderSettleGoal(Sector.Ops.Settle.SettleNow n)
        {
            var wave = settle.NextWave;
            stReady.Clear();
            if (wave == null)
            {
                int left = SContent.Weeks + 1 - settle.Week;
                stGoalDd.text = $"{Math.Max(0, left)}주";
                stRoot.Q<Label>("goal-kicker").text = "세계연합의 판정까지";
                stGoalTitle.text = $"올해의 입주는 끝났습니다. 12월 말에 세계연합이 판정합니다. 모든 주민이 집에 살고, 만족이 {SContent.PassSatisfaction:0} 이상이어야 합니다.";
                stGoal.RemoveFromClassList("st-goal--soon");
            }
            else
            {
                int weeks = wave.Week - settle.Week;
                var at = SContent.Start.AddDays((wave.Week - 1) * 7);
                stGoalDd.text = weeks <= 0 ? "오늘" : $"{weeks}주";
                stRoot.Q<Label>("goal-kicker").text = $"다음 입주 · {at.Month}월 {at.Day}일";
                stGoalTitle.text = $"{wave.Who} {wave.People:N0}명이 도착합니다";
                stGoal.EnableInClassList("st-goal--soon", weeks <= 3);
            }

            int coming = wave?.People ?? 0;
            int pop = n.Population + coming;
            int homesBuilding = settle.Count(SKind.Home, SState.Building) * settle.HomesPerBlock;
            int homes = n.Homes - n.TempHomes + homesBuilding;
            Need("집", $"{homes:N0}채 / {pop:N0}명", homes >= pop ? 0 : homes + n.TempHomes >= pop ? 1 : 2, homes >= pop ? "충분" : $"{pop - homes:N0}명분 부족");

            float powerBuilding = 0, useBuilding = 0;
            int jobsBuilding = 0;
            float careAdd = 0, goodsAdd = 0;
            foreach (var l in settle.Lots.Where(l => l.State == SState.Building))
            {
                var def = SContent.Def(l.Kind);
                powerBuilding += def.MakesPower;
                useBuilding += def.PowerUse + (l.Mode == SMode.Auto && l.Kind != SKind.Power ? SContent.AutoExtraPower : 0);
                if (l.Mode == SMode.Human) jobsBuilding += def.Workers;
                if (l.Kind == SKind.Care) careAdd += def.Covers;
                if (l.Kind == SKind.Shop) goodsAdd += def.Covers;
            }
            float made = n.PowerMade + powerBuilding, used = n.PowerUsed + useBuilding;
            Need("전력", $"{made:0} / {used:0}", made >= used + 2 ? 0 : made >= used ? 1 : 2, made >= used ? $"남는 전력 {made - used:0}" : $"{used - made:0} 부족");

            int labour = n.Labour + (int)(coming * (settle.Rules.Contains("select") ? SContent.SelectedWorkingShare : SContent.WorkingShare));
            int jobs = n.Jobs + jobsBuilding;
            Need("일자리", $"{jobs:N0} / 일손 {labour:N0}", labour - jobs > labour * 0.15f || jobs > labour * 1.1f ? 1 : 0,
                jobs >= labour ? $"일손 {jobs - labour:N0}명 부족" : $"일 없는 주민 {labour - jobs:N0}명");

            float care = (n.Care * n.CareNeed * n.Population + careAdd * n.HumanOutput) / Math.Max(1, pop * n.CareNeed);
            float goods = (n.Goods * n.Population + goodsAdd * n.HumanOutput) / Math.Max(1, pop);
            Need("진료·돌봄", $"{Math.Min(care, 9.99f):P0}", care >= 0.95f ? 0 : care >= 0.75f ? 1 : 2, care >= 0.95f ? "충분" : "부족");
            Need("생필품", $"{Math.Min(goods, 9.99f):P0}", goods >= 0.95f ? 0 : goods >= 0.75f ? 1 : 2, goods >= 0.95f ? "충분" : "부족");
        }

        void Need(string name, string value, int level, string tag)
        {
            var b = StBox(stReady, "st-need");
            StLabel(b, name, "st-need-name");
            StLabel(b, value, "st-need-value num");
            StLabel(b, tag, "st-need-tag" + (level == 2 ? " st-need-tag--bad" : level == 1 ? " st-need-tag--warn" : ""));
        }

        void RenderSettleKinds()
        {
            if (stKinds == null || settle == null) return;
            stKinds.Clear();
            foreach (var def in SContent.Kinds)
            {
                var k = def.Kind;
                var b = new Button(() =>
                {
                    sfx.Play(Cue.Select);
                    stKind = k;
                    var lot = settle.NearestOpen(k);
                    if (lot != null) { modelCity.FlyToLot(lot.Index); SelectLot(lot.Index); }
                    else { stSelected = -1; RenderSettleKinds(); RenderSettleCard(); }
                });
                b.AddToClassList("st-kind");
                b.EnableInClassList("st-kind--on", stKind == k);
                stKinds.Add(b);
                var row = StBox(b, "st-kind-row");
                var left = StBox(row, "st-kind-row");
                var sw = StBox(left, "st-swatch");
                sw.style.backgroundColor = KindColors[k];
                StLabel(left, def.Name, "st-kind-name");
                string cost = def.CanAuto ? $"자재 {settle.CostOf(k, SMode.Human)} · AI {settle.CostOf(k, SMode.Auto)}" : $"자재 {settle.CostOf(k, SMode.Human)}";
                StLabel(row, cost, "st-kind-cost");
                StLabel(b, $"{def.Does}. 공사 {def.Weeks}주.", "st-kind-does");
                int built = settle.Count(k, SState.Built), building = settle.Count(k, SState.Building), open = settle.OpenCount(k);
                StLabel(b, $"지은 곳 {built} · 공사 중 {building} · 지을 수 있는 부지 {open}", "st-kind-lots");
            }
        }

        void RenderSettleCard()
        {
            if (stCard == null || settle == null) return;
            stCard.Clear();
            bool on = stSelected >= 0 && stSelected < settle.Lots.Count;
            stCard.EnableInClassList("st-card--on", on);
            if (!on) return;
            var lot = settle.Lots[stSelected];
            var def = SContent.Def(lot.Kind);
            var close = new Button(() => { stKind = null; SelectLot(-1); }) { text = "×" };
            close.AddToClassList("st-card-close");
            stCard.Add(close);
            string district = ModelCity.ModelCity.Names.TryGetValue(lot.Key, out var nm) ? nm : lot.Key;

            if (def == null)
            {
                StLabel(stCard, $"{district} 지구", "st-card-title");
                StLabel(stCard, lot.Kind == SKind.Centre ? "LEVIATHAN의 AI 센터가 있는 곳입니다." : "이 시험판에서는 다루지 않는 지구입니다. 지은 건물은 배경으로만 서 있습니다.", "st-card-text");
                return;
            }
            StLabel(stCard, def.Name, "st-card-title");
            StLabel(stCard, $"{district} 지구의 부지", "st-card-sub");

            switch (lot.State)
            {
                case SState.Closed:
                    StLabel(stCard, "아직 계획에 없는 땅입니다. 같은 지구의 가까운 부지에 건물을 지으면 다음 부지에도 지을 수 있습니다.", "st-card-text");
                    break;
                case SState.Open:
                    StLabel(stCard, $"지으면: {def.Does}." + (def.PowerUse > 0 ? $" 전력 {def.PowerUse}을 씁니다." : "") + $" 공사단 한 팀이 {def.Weeks}주 동안 짓습니다.", "st-card-text");
                    BuildOption(lot, SMode.Human, def.CanAuto ? "사람이 운영합니다" : "짓습니다", def.CanAuto ? def.HumanNote : null);
                    if (def.CanAuto) BuildOption(lot, SMode.Auto, "AI가 운영합니다", def.AutoNote);
                    break;
                case SState.Building:
                {
                    StLabel(stCard, (lot.Mode == SMode.Auto ? "AI가 운영할 시설. " : def.CanAuto ? "사람이 운영할 시설. " : "") +
                        (lot.Started ? $"공사 {lot.Progress:0.#} / {def.Weeks}주." : "모든 공사단이 다른 곳을 짓고 있어서 순서를 기다립니다."), "st-card-text");
                    var bar = StBox(stCard, "st-progress");
                    var fill = StBox(bar, "st-progress-fill");
                    fill.style.width = Length.Percent(Mathf.Clamp01(lot.Progress / def.Weeks) * 100f);
                    break;
                }
                case SState.Built:
                {
                    var n = settle.Now;
                    string how = !def.CanAuto ? "" : lot.Mode == SMode.Auto ? "AI가 운영합니다. 일손이 필요 없습니다. " : $"주민 {def.Workers}명이 일합니다. 지금 일손은 필요한 만큼의 {n.Staffing:P0}이고, 의욕 {settle.Purpose:0}에 따라 생산량이 {n.HumanOutput:P0}입니다. ";
                    StLabel(stCard, $"{def.Does}. {how}", "st-card-text");
                    if (def.CanAuto)
                    {
                        bool toAuto = lot.Mode == SMode.Human;
                        string label = toAuto ? "AI 운영으로 바꿉니다" : "사람 운영으로 되돌립니다";
                        string note = toAuto ? $"일하던 주민 {def.Workers}명이 일을 잃습니다." : $"주민 {def.Workers}명이 다시 일합니다. 일손이 모자라면 생산량이 줄어듭니다.";
                        var cost = settle.ConvertCost(lot);
                        Option(label, cost > 0 ? $"자재 {cost}" : "비용 없음", note, settle.CanConvert(lot, out var why) ? null : why, () =>
                        {
                            if (settle.Convert(lot)) { sfx.Play(Cue.Assign); RefreshSettle(); }
                        });
                    }
                    break;
                }
            }
        }

        void BuildOption(SLot lot, SMode mode, string label, string note)
        {
            bool ok = settle.CanBuild(lot, mode, out var why);
            Option(label, $"자재 {settle.CostOf(lot.Kind, mode)}", note, ok ? null : why, () =>
            {
                if (!settle.Build(lot, mode)) { sfx.Play(Cue.Deny); return; }
                sfx.Play(Cue.Assign);
                Flash($"{SContent.Def(lot.Kind).Name} 공사 시작");
                stModelDirty = true;
                // the next open lot of the same kind, so several can be ordered in a row
                var next = settle.NearestOpen(lot.Kind);
                stSelected = next != null ? next.Index : lot.Index;
                RefreshSettle();
            });
        }

        void Option(string label, string cost, string note, string why, Action act)
        {
            var b = new Button(act);
            b.AddToClassList("st-opt");
            b.SetEnabled(why == null);
            var row = StBox(b, "st-opt-row");
            StLabel(row, label, "st-opt-name");
            StLabel(row, cost, "st-opt-cost");
            if (!string.IsNullOrEmpty(note)) StLabel(b, note, "st-opt-note");
            if (why != null) StLabel(b, why, "st-opt-why");
            stCard.Add(b);
        }

        void RenderSettleLog()
        {
            stLog.Clear();
            var lines = settle.Log.Skip(Math.Max(0, settle.Log.Count - 7)).Reverse().ToList();
            for (int i = 0; i < lines.Count; i++)
                StLabel(stLog, lines[i], "st-log-line" + (i == 0 ? " st-log-line--new" : ""));
        }

        // ------------------------------------------------------------------ modals

        VisualElement OpenSettleModal()
        {
            stModalOn = true;
            stModalBox.Clear();
            stModal.AddToClassList("st-modal--on");
            return stModalBox;
        }

        void CloseSettleModal()
        {
            stModalOn = false;
            stModal.RemoveFromClassList("st-modal--on");
            RefreshSettle();
        }

        Button ModalButton(VisualElement parent, string text, Action act, bool main = false)
        {
            var b = new Button(act) { text = text };
            b.AddToClassList("st-btn");
            if (main) b.AddToClassList("st-btn--next");
            parent.Add(b);
            return b;
        }

        void ShowSettleOpening()
        {
            var box = OpenSettleModal();
            int total = SContent.Waves.Sum(w => w.People);
            StLabel(box, "시험판 · 입주 첫해", "st-modal-kicker");
            StLabel(box, $"올해 세계연합이 {total:N0}명을 보냅니다", "st-modal-title");
            var row = StBox(box, "st-modal-row");
            var face = StBox(row, "st-modal-face");
            SetPicture(face, "Cast/c07_neutral_tall");
            StLabel(row, $"윤재희 감독관: 섹터 알파에는 지금 {settle.Population:N0}명이 삽니다. 올해 네 번에 걸쳐 {total:N0}명이 더 옵니다. 도착하는 날까지 집과 전력, 일자리, 진료와 생필품을 갖춰 주세요. 12월 말에 모두가 집에 살고 있으면, 세계연합은 내년에도 이 도시를 LEVIATHAN에게 맡깁니다.", "st-modal-text");
            var list = StBox(box, "st-modal-list");
            StLabel(list, "· 지도의 부지나 왼쪽 목록을 눌러 건물을 짓습니다. 주거 동이 아닌 시설은 사람이 운영할지 AI가 운영할지 고릅니다. AI가 운영하면 일손이 필요 없지만, 그만큼 주민의 일자리가 사라집니다.", "st-modal-fact");
            StLabel(list, $"· 만족: 주민이 집·전력·돌봄·생필품이 갖춰졌다고 느끼는 정도. {SContent.FailSatisfaction:0} 아래로 {SContent.FailWeeks}주가 이어지면 세계연합이 운영권을 회수합니다.", "st-modal-fact");
            StLabel(list, "· 의욕: 주민이 자기 할 일과 역할이 있다고 느끼는 정도. 사람이 운영하는 시설의 생산량이 의욕을 따라 오르내리고, 의욕이 낮으면 진료가 더 필요해집니다.", "st-modal-fact");
            StLabel(list, "· 할 일을 마치면 '다음 주로'(Space)를 누릅니다. 한 해는 52주입니다.", "st-modal-fact");
            var btns = StBox(box, "st-modal-btns");
            ModalButton(btns, "운영을 시작합니다", () => { sfx.Play(Cue.Assign); CloseSettleModal(); }, true);
        }

        void ShowSettleEvent()
        {
            var ev = settle.PendingEvent;
            if (ev == null) return;
            sfx.Play(Cue.Alert);
            var box = OpenSettleModal();
            StLabel(box, "사건", "st-modal-kicker");
            StLabel(box, ev.Title, "st-modal-title");
            var row = StBox(box, "st-modal-row");
            if (ev.Who != null)
            {
                var face = StBox(row, "st-modal-face");
                SetPicture(face, $"Cast/{ev.Who}_neutral_tall");
            }
            StLabel(row, ev.Text, "st-modal-text");
            for (int i = 0; i < ev.Choices.Length; i++)
            {
                int pick = i;
                var c = ev.Choices[i];
                bool ok = settle.Allowed(c);
                var b = new Button(() =>
                {
                    sfx.Play(Cue.Choose);
                    settle.Answer(pick);
                    stModelDirty = true;
                    CloseSettleModal();
                });
                b.AddToClassList("st-opt");
                b.SetEnabled(ok);
                StLabel(b, c.Text, "st-opt-name");
                StLabel(b, c.Effect, "st-opt-note");
                if (!ok) StLabel(b, "자재가 모자라서 고를 수 없습니다.", "st-opt-why");
                box.Add(b);
            }
        }

        void ShowSettleRules()
        {
            var box = OpenSettleModal();
            StLabel(box, "운영 원칙", "st-modal-kicker");
            StLabel(box, "도시 전체에 걸리는 원칙을 정합니다", "st-modal-title");
            StLabel(box, $"한 번 시행한 원칙은 되돌릴 수 없습니다. 원칙 하나를 정하면 {SContent.RuleCooldown}주 뒤에 다음 원칙을 정할 수 있습니다.", "st-modal-fact");
            foreach (var r in SContent.Rules)
            {
                var rule = r;
                bool on = settle.Rules.Contains(r.Id);
                bool ok = settle.CanEnact(r, out var why);
                var b = new Button(() =>
                {
                    if (!settle.Enact(rule.Id)) { sfx.Play(Cue.Deny); return; }
                    sfx.Play(Cue.Settle);
                    CloseSettleModal();
                });
                b.AddToClassList("st-opt");
                b.AddToClassList("st-rule");
                b.EnableInClassList("st-rule--on", on);
                b.SetEnabled(ok);
                var row = StBox(b, "st-opt-row");
                StLabel(row, r.Name, "st-opt-name");
                StLabel(row, on ? "시행 중" : ok ? "시행" : "", "st-opt-cost");
                StLabel(b, r.Does, "st-opt-note");
                StLabel(b, "대가: " + r.Cost, "st-opt-note");
                if (!ok && !on) StLabel(b, why, "st-opt-why");
                box.Add(b);
            }
            var btns = StBox(box, "st-modal-btns");
            ModalButton(btns, "닫기", () => { sfx.Play(Cue.Click); CloseSettleModal(); });
        }

        void ShowSettleEnd()
        {
            sfx.Play(settle.Passed ? Cue.Success : Cue.Fail);
            var box = OpenSettleModal();
            var n = settle.Read();
            StLabel(box, settle.Passed ? "세계연합의 판정 · 통과" : "세계연합의 판정", "st-modal-kicker");
            StLabel(box, settle.EndTitle, "st-modal-title");
            StLabel(box, settle.EndText, "st-modal-text");
            var list = StBox(box, "st-modal-list");
            StLabel(list, $"· 주민 {n.Population:N0}명, 집 없이 지낸 사람이 가장 많았을 때 {settle.PeakHomeless:N0}명.", "st-modal-fact");
            StLabel(list, $"· 만족 {settle.Satisfaction:0}, 의욕 {settle.Purpose:0}.", "st-modal-fact");
            StLabel(list, $"· 시설 {n.FacilityCount}곳 중 AI가 운영하는 곳 {n.AutoCount}곳. 일 없는 주민 {n.Idle:N0}명.", "st-modal-fact");
            if (settle.Rules.Count > 0)
                StLabel(list, "· 시행한 원칙: " + string.Join(", ", settle.Rules.Select(id => SContent.Rule(id).Name)) + ".", "st-modal-fact");
            var btns = StBox(box, "st-modal-btns");
            ModalButton(btns, "시작 화면으로", () => { sfx.Play(Cue.Click); stModalOn = false; EndSettle(); });
            ModalButton(btns, "다시 하기", () => { stModalOn = false; StartSettle(); }, true);
        }
    }
}

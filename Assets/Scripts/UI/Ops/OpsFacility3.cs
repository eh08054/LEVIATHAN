using System;
using System.Collections.Generic;
using System.Linq;
using Sector.Ops;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The facility page, third version (2026-12-09, after Tools/Mockups/04_research/hud2_fac_research_v3.html): the city model
    // shows through the middle, flown to the chosen district and lit; a district plate on top, a row of build cards
    // with pictures at the bottom (Resources/Art/Facility/<id>, Blender kit renders for now), and a side panel for the
    // chosen facility with the modules this district offers (FacilityModules), the 12-week forecast and a resident who
    // lives there. Also the blueprint offer (OpsBlueprints.cs). Styles: Pages.uss (fa-*).
    public partial class OpsScreen
    {
        [NonSerialized] string selectedFacility;
        [NonSerialized] string selectedModule;

        static readonly (string name, Color tint)[] FacilityKinds =
        {
            ("복지", new Color32(61, 220, 151, 255)),
            ("안정", new Color32(76, 141, 255, 255)),
            ("발전", new Color32(255, 159, 61, 255)),
            ("정보", new Color32(180, 140, 255, 255)),
        };

        static int FacilityKind(FacilityDef def) =>
            def.Info > 0 || def.Samples > 0 || def.Id == "billboard" || def.Id == "adnet" ? 3
            : def.Power > 0 || def.Storage > 0 || def.ResearchSpeed > 0 ? 2
            : def.Weekly.Stability > def.Weekly.Happiness ? 1 : 0;

        void Facility3(VisualElement body, VisualElement tools)
        {
            Pill(tools, IconKind.Bolt, $"행정력 {session.Energy:0}");
            if (!session.ZoneOpen(buildZone)) buildZone = 3;
            int zone = buildZone;
            var zdef = Society.Zones[zone];
            var shown = Facilities.All.Where(f => f.Perk == null || session.Perks.Contains(f.Perk)).OrderBy(FacilityKind).ToList();
            if (!shown.Any(f => f.Id == selectedFacility))
                selectedFacility = (shown.FirstOrDefault(f => OpsSession.Suits(f.Id, zone)) ?? shown[0]).Id;
            var def = Facilities.Get(selectedFacility);
            var fits = FacilityModules.For(def.Id, zone).ToList();
            if (!fits.Any(m => m.Id == selectedModule))
                selectedModule = fits.FirstOrDefault()?.Id;

            var main = Add(body, "fa-main");

            // district plate and district chips
            var top = Add(main, "fa-top");
            var plate = Add(top, "fa-plate");
            Text(plate, $"DISTRICT {zone + 1:00} · 시설", "fa-kicker");
            Text(plate, zdef.Name, "fa-plate-name");
            var stats = Add(plate, "fa-plate-stats");
            void Stat(string label, string value, float? bar = null)
            {
                var s = Add(stats, "fa-stat");
                Text(s, label, "fa-stat-label");
                Text(s, value, "fa-stat-value num");
                if (bar.HasValue)
                {
                    var back = Add(s, "fa-stat-bar");
                    var fill = Add(back, "fa-stat-fill");
                    fill.style.width = Length.Percent(Mathf.Clamp(bar.Value, 0f, 100f));
                }
            }
            Stat("긴장", $"{session.ZoneTension[zone]:0}", session.ZoneTension[zone]);
            Stat("인구", $"{session.ZonePop[zone]:N0}");
            Stat("부지", $"{session.UsedSlots(zone)}/{session.ZoneSlots}");
            Text(plate, zdef.Trait, "fa-plate-trait");
            var built = Enumerable.Range(0, session.Built.Count).Where(i => session.BuiltZone[i] == zone).ToList();
            if (built.Count > 0)
            {
                var row = Add(plate, "fa-built-row");
                foreach (int i in built)
                {
                    int at = i;
                    var chip = Add(row, "fa-built");
                    var m = session.ModuleOf(i);
                    Text(chip, Facilities.Get(session.Built[i]).Name + (m != null ? $" · {m.Name}" : ""), "fa-built-name");
                    MakeButton(chip, "철거", () => { session.Demolish(at); sfx.Play(Cue.Click); Refresh(); RenderPage(); }, "fa-built-x");
                }
            }
            var chips = Add(top, "fa-zones");
            for (int z = 0; z < session.Zones; z++)
            {
                if (!session.ZoneOpen(z)) continue;
                int at = z;
                var b = MakeButton(chips, Society.Zones[z].Name.Replace(" 지구", ""), () =>
                {
                    buildZone = at; sfx.Play(Cue.Click); CenterOn(at); RenderPage();
                }, "fa-zone");
                b.EnableInClassList("fa-zone--on", z == zone);
                b.name = "tut-zone-" + z;
            }

            Add(main, "fa-gap").pickingMode = PickingMode.Ignore;

            // build cards
            var bar = Add(main, "fa-bar");
            foreach (var f in shown)
            {
                var fd = f;
                bool can = session.CanBuild(f.Id, zone, out var reason);
                var kind = FacilityKinds[FacilityKind(f)];
                var card = new Button(() => { selectedFacility = fd.Id; selectedModule = null; sfx.Play(Cue.Select); RenderPage(); });
                card.AddToClassList("fa-card");
                card.name = "tut-fac-" + f.Id;
                card.EnableInClassList("fa-card--sel", f.Id == selectedFacility);
                card.EnableInClassList("fa-card--off", !can);
                var stripe = Add(card, "fa-card-stripe"); stripe.style.backgroundColor = kind.tint;
                var art = Add(card, "fa-card-art");
                var glow = Add(art, "fa-card-glow"); glow.style.backgroundColor = new Color(kind.tint.r, kind.tint.g, kind.tint.b, 0.22f);
                Art(art, "Facility/" + f.Id, "fa-card-pic");
                var cost = Add(card, "fa-card-cost"); Text(cost, $"{f.Cost:0}", "fa-card-cost-text num");
                if (OpsSession.Suits(f.Id, zone)) Text(card, "어울리는 지구 · 효과 ×1.5", "fa-card-fit");
                Text(card, f.Name, "fa-card-name");
                var mod = FacilityModules.For(f.Id, zone).FirstOrDefault(m => f.Id == selectedFacility ? m.Id == selectedModule : true);
                Text(card, mod != null ? "+ " + mod.Name : kind.name + " 시설", "fa-card-mod");
                if (!can) Text(card, reason, "fa-card-reason");
                foreach (var child in card.Children()) child.pickingMode = PickingMode.Ignore;
                bar.Add(card);
            }

            Facility3Side(Add(body, "fa-side"), def, zone, fits);
        }

        [NonSerialized] string facSideKey;
        [NonSerialized] float facSideY;

        void Facility3Side(VisualElement side, FacilityDef def, int zone, List<FacilityModule> fits)
        {
            var kind = FacilityKinds[FacilityKind(def)];
            var head = Add(side, "fa-side-head"); head.style.borderTopColor = kind.tint;
            Text(head, $"{kind.name} 시설 · 행정력 {def.Cost:0}" + (def.Upkeep > 0 ? $" · 유지비 주당 {def.Upkeep:0}" : ""), "fa-kicker");
            Text(head, def.Name, "fa-side-title");
            // everything between the title and the build button scrolls, so a long module list never squeezes the cards
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("fa-side-scroll");
            side.Add(scroll);
            var info = scroll.contentContainer;
            // picking a module re-renders the page: keep the scroll while the same facility and district stay chosen
            string sideKey = def.Id + "@" + zone;
            if (sideKey != facSideKey) { facSideKey = sideKey; facSideY = 0f; }
            scroll.verticalScroller.valueChanged += v => facSideY = v;
            if (facSideY > 0f) scroll.schedule.Execute(() => scroll.scrollOffset = new Vector2(0f, facSideY));
            Text(info, def.Description, "fa-desc");
            if (OpsSession.Suits(def.Id, zone))
                Text(info, $"{Society.Zones[zone].Name}에 잘 어울리는 시설입니다. 효과가 1.5배가 됩니다.", "fa-note fa-note--good");

            if (fits.Count > 0)
            {
                Text(info, "이 지구에서 붙일 수 있는 모듈", "fa-h");
                var row = Add(info, "fa-mods");
                foreach (var m in fits)
                {
                    var mm = m;
                    var b = new Button(() => { selectedModule = mm.Id; sfx.Play(Cue.Select); RenderPage(); });
                    b.AddToClassList("fa-mod");
                    b.EnableInClassList("fa-mod--on", m.Id == selectedModule);
                    Text(b, m.Name, "fa-mod-name");
                    float push = m.Push * (OpsSession.Suits(def.Id, zone) ? 1.5f : 1f);
                    Text(b, $"{Society.Get(m.Group).Name}의 만족도: 매주 +{push:0.0#}", "fa-mod-fx");
                    Text(b, m.Text, "fa-mod-text");
                    foreach (var child in b.Children()) child.pickingMode = PickingMode.Ignore;
                    row.Add(b);
                }
                var elsewhere = FacilityModules.Of(def.Id).Where(m => !m.Zones.Contains(zone)).ToList();
                if (elsewhere.Count > 0)
                    Text(info, "다른 지구의 모듈: " + string.Join(", ", elsewhere.Select(m => $"{m.Name}({string.Join("·", m.Zones.Take(2).Select(z => Society.Zones[z].Name.Replace(" 지구", "")))})")), "fa-note");
            }

            Text(info, $"{FxWeeks}주 뒤 예상", "fa-h");
            var fx = Add(info, "pg2-effects");
            if (def.Power > 0) Pill(fx, IconKind.Bolt, $"행정력 +{def.Power:0}/주");
            if (def.Info > 0) Pill(fx, IconKind.Data, $"정보 +{def.Info:0}/주");
            string module = selectedModule;
            CharterPills(fx, CharterFx($"f:{def.Id}@{zone}#{module}", s => s.ForceBuild(def.Id, zone, module)));

            var who = Residents.Cast.FirstOrDefault(r => Society.HomeOf(r.Id) == zone);
            if (who != null)
            {
                var card = Add(info, "fa-who");
                Face(card, who.Id, "fa-who-face");
                var txt = Add(card, "fa-who-text");
                Text(txt, $"{who.Name} · {who.Job}", "fa-who-name");
                Text(txt, $"이 지구에 삽니다. 지금 입장: {OpsSession.StanceLabel(session.Dominant(who.Id))}", "fa-who-sub");
            }

            var foot = Add(side, "fa-foot");
            if (session.CanBuild(def.Id, zone, out var reason))
                MakeButton(foot, $"{Society.Zones[zone].Name}에 건설", () =>
                {
                    session.Build(def.Id, zone, selectedModule); sfx.Play(Cue.Assign);
                    var m = FacilityModules.Get(def.Id, selectedModule);
                    Banner(BannerKind.Info, "시설 건설", def.Name + (m != null ? $" · {m.Name}" : ""), Society.Zones[zone].Name, 2.6f);
                    Refresh(); RenderPage();
                }, "rs-go fa-go").name = "tut-build";
            else Text(foot, reason, "rs-foot-note rs-foot-note--warn");
        }

        // ------------------------------------------------------------------ blueprint offer

        void ShowBlueprints()
        {
            paused = true;
            RefreshTime();
            if (roomTrial && ShowRoomBlueprints())   // three drafting sheets (OpsRoomScreens2.cs)
                return;
            var body = OpenOverlay("새 시설 설계도", "ops-modal--wide bp-modal", closable: false);
            Text(body, "지시를 이룬 보상입니다. 설계도 하나를 고르면 이번 운영이 끝날 때까지 그 시설을 지을 수 있습니다. 고르지 않은 설계도는 다음 보상 때 다시 나올 수 있습니다.", "ops-para ops-para--dim");
            var row = Add(body, "bp-row");
            foreach (var id in session.BlueprintOffer.ToList())
            {
                var def = Facilities.Get(id);
                var kind = FacilityKinds[FacilityKind(def)];
                var card = Add(row, "bp-card");
                var stripe = Add(card, "fa-card-stripe"); stripe.style.backgroundColor = kind.tint;
                var art = Add(card, "bp-art");
                var glow = Add(art, "fa-card-glow"); glow.style.backgroundColor = new Color(kind.tint.r, kind.tint.g, kind.tint.b, 0.22f);
                Art(art, "Facility/" + id, "bp-pic");
                var tag = Text(card, kind.name, "bp-kind"); tag.style.backgroundColor = kind.tint;
                Text(card, def.Name, "bp-name");
                Text(card, def.Description, "bp-desc");
                var suits = Society.Zones.Where(z => z.Affinity.Contains(id)).Select(z => z.Name).ToList();
                if (suits.Count > 0) Text(card, "잘 어울리는 지구: " + string.Join(", ", suits), "bp-where");
                Text(card, $"건설비: 행정력 {def.Cost:0}" + (def.Upkeep > 0 ? $" · 유지비: 주당 {def.Upkeep:0}" : ""), "bp-where");
                Add(card, "spacer");
                MakeButton(card, "이 설계도를 받습니다", () =>
                {
                    session.ChooseBlueprint(id);
                    sfx?.Play(Cue.Assign);
                    CloseOverlay();
                    Banner(BannerKind.City, "설계도", def.Name, "이제 지을 수 있습니다", 2.6f);
                    if (currentPage == Page.Facility) RenderPage();
                }, "rs-go");
            }
        }
    }
}

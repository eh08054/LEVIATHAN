using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // Blueprints (2026-12-09, after Against the Storm): finishing a city directive offers up to three facilities that
    // are still locked (FacilityDef.Perk); the player takes one, which can then be built for the rest of the game.
    // The offer doesn't stop time; the UI shows it when nothing else waits.
    public partial class OpsSession
    {
        public const int BlueprintChoices = 3;
        public readonly List<string> BlueprintOffer = new List<string>();

        public IEnumerable<FacilityDef> LockedFacilities =>
            Facilities.All.Where(f => f.Perk != null && !Perks.Contains(f.Perk) && !BlueprintOffer.Contains(f.Id));

        // Returns false when nothing is left to offer (or an offer already waits).
        public bool OfferBlueprints()
        {
            if (BlueprintOffer.Count > 0)
                return false;
            var pool = LockedFacilities.Select(f => f.Id).ToList();
            while (pool.Count > 0 && BlueprintOffer.Count < BlueprintChoices)
            {
                int i = Rng.Range(0, pool.Count);
                BlueprintOffer.Add(pool[i]);
                pool.RemoveAt(i);
            }
            if (BlueprintOffer.Count > 0)
                Write($"설계도 제안: {string.Join(", ", BlueprintOffer.Select(id => Facilities.Get(id).Name))}");
            return BlueprintOffer.Count > 0;
        }

        public bool ChooseBlueprint(string id)
        {
            if (!BlueprintOffer.Contains(id))
                return false;
            var def = Facilities.Get(id);
            Perks.Add(def.Perk);
            BlueprintOffer.Clear();
            Write($"설계도 선택: {def.Name} — 이제 이 시설을 지을 수 있습니다.");
            return true;
        }

        // A built wall in the district halves the tension spreading out of it (FacilityDef.HalvesSpread).
        public bool WallIn(int zone)
        {
            for (int i = 0; i < Built.Count; i++)
                if (i < BuiltZone.Count && BuiltZone[i] == zone && Facilities.Get(Built[i]).HalvesSpread && FacilityBoost(i) > 0f)
                    return true;
            return false;
        }
    }
}

using System;

namespace Sector.Ops
{
    // The unfinished city (GDD '미완성 도시'): in 2071 about 30% of the planned lots stand; the rest fill over five
    // years, so the last lot is filled by spring 2075. Construction stops while the supply cut lasts, unless the city
    // makes its own materials (the AI factories). The 3D model draws this share (ModelCity.growth).
    public sealed partial class OpsSession
    {
        public const float StartBuilt = 0.3f;
        public float CityBuilt = StartBuilt;

        static readonly DateTime LastLotDate = new DateTime(2075, 5, 1);
        static readonly DateTime SupplyCut = new DateTime(2073, 5, 15), SupplyBack = new DateTime(2073, 9, 15);

        public bool ConstructionStopped => Date >= SupplyCut && Date < SupplyBack && !Flags.Contains("factory");

        void GrowthWeekly()
        {
            if (ConstructionStopped || CityBuilt >= 1f)
                return;
            // what is left, spread over the weeks left (the stop makes the rest go faster afterwards)
            double weeks = Math.Max(1.0, (LastLotDate - Date).TotalDays / 7.0);
            CityBuilt = Math.Min(1f, CityBuilt + (float)((1f - CityBuilt) / weeks));
        }

        void SaveGrowth(Action<string, string> line) => line("citybuilt", F(CityBuilt));

        void LoadGrowth(Func<string, string> get)
        {
            var v = get("citybuilt");
            CityBuilt = v.Length > 0 ? P(v) : StartBuilt;
        }
    }
}

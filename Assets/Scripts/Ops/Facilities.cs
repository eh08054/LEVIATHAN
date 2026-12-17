using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // What the AI builds itself with energy. (Construction policies move what people build.)
    public sealed class FacilityDef
    {
        public string Id;
        public string Name;
        public string Description;
        public float Cost;
        public float Upkeep;
        public float Power;      // energy per week
        public float Storage;    // extra energy cap
        public float Info;       // info per week
        public int Samples;      // extra observed residents
        public Delta Weekly;
        // Unlocked by a goal reward (OpsSession.Perks), or null when always available.
        public string Perk;
        // Tension spreading out of its district is halved (OpsSpread).
        public bool HalvesSpread;
        // Added to the research speed (each one).
        public float ResearchSpeed;
    }

    public static class Facilities
    {
        public static readonly IReadOnlyList<FacilityDef> All = new List<FacilityDef>
        {
            new FacilityDef
            {
                Id = "plant", Name = "발전소", Cost = 60f, Power = 6f,
                Description = "전기를 만들어서 매주 들어오는 행정력을 6 늘립니다.",
            },
            new FacilityDef
            {
                Id = "storage", Name = "저장소", Cost = 30f, Storage = 100f,
                Description = "모아 둘 수 있는 행정력의 상한을 100 늘립니다.",
            },
            new FacilityDef
            {
                Id = "sensors", Name = "센서망", Cost = 30f, Upkeep = 2f, Info = 3f, Samples = 2,
                Description = "거리의 보행량과 소음을 측정합니다. 매주 들어오는 정보가 3 늘고, 관찰 화면에서 볼 수 있는 주민이 2명 늘어납니다.",
            },
            new FacilityDef
            {
                Id = "park", Name = "공원", Cost = 30f, Upkeep = 1f, Weekly = new Delta(happiness: 0.3f, stability: 0.2f),
                Description = "주민이 쉬고 모이는 녹지입니다. 생활 복지와 사회 안정이 매주 조금씩 오릅니다.",
            },
            new FacilityDef
            {
                Id = "counsel", Name = "상담소", Cost = 40f, Upkeep = 2f, Weekly = new Delta(happiness: 0.2f, stability: 0.4f, felt: -0.1f),
                Description = "주민의 불만을 듣고 기록하는 곳입니다. 사회 안정이 오릅니다. 하지만 자기 불만이 기록된다는 것을 아는 주민들은 리바이어던을 덜 믿게 되어, 주민 신뢰가 조금 떨어집니다.",
            },
            new FacilityDef
            {
                Id = "learning_center", Name = "학습 센터", Cost = 35f, Upkeep = 1f,
                Weekly = new Delta(happiness: 0.2f, cohesion: 0.3f, real: -0.1f),
                Description = "학생들이 방과 후에 공부하는 곳입니다. 센터가 학생마다 배울 내용을 정해 주기 때문에 자율성(실질)이 조금 떨어집니다.",
            },
            new FacilityDef
            {
                Id = "care", Name = "돌봄 센터", Cost = 40f, Upkeep = 2f,
                Weekly = new Delta(happiness: 0.3f, stability: 0.2f),
                Description = "노인과 아픈 사람을 돌보는 곳입니다. 생활 복지와 사회 안정이 오릅니다.",
            },
            new FacilityDef
            {
                Id = "billboard", Name = "홍보 전광판", Cost = 35f, Upkeep = 1f, Perk = "billboard",
                Weekly = new Delta(happiness: 0.1f, cohesion: 0.3f, felt: 0.1f),
                Description = "지구의 소식과 추천을 보여 주는 화면입니다. 주민들이 같은 소식을 보게 되면서 생각이 서로 비슷해집니다.",
            },
            new FacilityDef
            {
                Id = "kiosk", Name = "AI 민원 창구", Cost = 45f, Upkeep = 2f, Info = 1f, Perk = "kiosk",
                Weekly = new Delta(stability: 0.5f, felt: 0.1f),
                Description = "민원을 24시간 받는 AI 창구입니다. 민원을 처리하는 기준은 리바이어던이 정합니다. 사회 안정이 오릅니다.",
            },
            new FacilityDef
            {
                Id = "drones", Name = "드론 관제소", Cost = 50f, Upkeep = 3f, Samples = 3, Info = 2f, Perk = "drones",
                Weekly = new Delta(stability: 0.4f, felt: -0.2f),
                Description = "드론이 거리를 위에서 내려다봅니다. 관찰 화면에서 볼 수 있는 주민이 3명, 매주 들어오는 정보가 2 늘어납니다. 드론의 감시를 느낀 주민들은 리바이어던을 덜 믿게 되어, 주민 신뢰가 떨어집니다.",
            },
            new FacilityDef
            {
                Id = "adnet", Name = "맞춤 광고망", Cost = 40f, Upkeep = 2f, Perk = "adnet",
                Weekly = new Delta(happiness: 0.3f, cohesion: 0.2f, real: -0.4f),
                Description = "주민마다 다른 광고를 보여 줍니다. 생활 복지가 오르지만, 주민들이 보는 상품의 폭이 좁아져서 자율성(실질)이 떨어집니다.",
            },
            new FacilityDef
            {
                Id = "soundwall", Name = "소음 차단벽", Cost = 35f, Upkeep = 1f, Perk = "soundwall", HalvesSpread = true,
                Weekly = new Delta(stability: 0.2f),
                Description = "공장과 발전소 둘레에 세우는 벽입니다. 이 지구의 긴장 수치가 이웃 지구로 퍼지는 양이 절반으로 줄어듭니다.",
            },
            new FacilityDef
            {
                Id = "colab", Name = "공동 연구동", Cost = 50f, Upkeep = 2f, Perk = "colab", ResearchSpeed = 0.15f,
                Weekly = new Delta(real: -0.1f),
                Description = "주민이 참여하는 실험을 여는 연구 시설입니다. 연구 속도가 15% 빨라지고, 실험에 참여한 주민들은 자율성(실질)이 조금 떨어집니다.",
            },
            new FacilityDef
            {
                Id = "clinic", Name = "야간 진료소", Cost = 40f, Upkeep = 2f, Perk = "clinic",
                Weekly = new Delta(happiness: 0.3f, stability: 0.1f),
                Description = "밤에도 문을 여는 진료소입니다. 생활 복지와 사회 안정이 오릅니다.",
            },
        };

        static readonly Dictionary<string, FacilityDef> ById = All.ToDictionary(f => f.Id);

        public static FacilityDef Get(string id) => ById.TryGetValue(id, out var f) ? f : null;
    }
}

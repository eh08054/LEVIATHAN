using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // Modules (2026-12-09, after SimCity's building modules): the same facility is fitted to its district with one
    // module, chosen when it is built. A module raises one group's satisfaction every week (times the facility's
    // FacilityBoost), so where a facility stands decides whom it serves. Facilities without modules here have none.
    public sealed class FacilityModule
    {
        public string Id;
        public string Facility;
        public string Name;
        public int[] Zones;      // districts where it can be fitted
        public Group Group;
        public float Push;       // weekly satisfaction for the group
        public string Text;      // what it is, in plain words
    }

    public static class FacilityModules
    {
        static FacilityModule M(string facility, string id, string name, Group group, string text, params int[] zones) =>
            new FacilityModule { Facility = facility, Id = id, Name = name, Group = group, Push = 0.3f, Text = text, Zones = zones };

        // zones: 0 문화·여가, 1 상업, 2 관리, 3 주거, 4 교육, 5 물류·산업, 6 에너지·발전, 7 연구·개발, 8 의료·생명, 9 치안·보안, 10 공사 부지
        public static readonly IReadOnlyList<FacilityModule> All = new List<FacilityModule>
        {
            M("park", "playground", "어린이 놀이터", Group.Parents, "아이들이 놀 수 있는 놀이 기구와 모래밭을 둡니다.", 3, 4, 0),
            M("park", "rest", "노인 쉼터", Group.Elderly, "그늘과 긴 의자, 작은 운동 기구를 둡니다.", 3, 8, 0),
            M("park", "buffer", "방음림", Group.Workers, "공장 소음을 막는 나무를 빽빽하게 심습니다.", 5, 6, 9),
            M("park", "roof", "옥상 정원", Group.Merchants, "상가 건물 옥상에 손님이 쉬어 가는 정원을 만듭니다.", 1, 2),
            M("park", "trail", "산책로", Group.Youth, "건물 사이를 잇는 산책로와 운동 코스를 만듭니다.", 7, 2, 9, 10),

            M("counsel", "career", "진로 상담실", Group.Youth, "청년의 일자리와 진로 고민을 듣습니다.", 4, 7, 0, 2),
            M("counsel", "labor", "노동 고충 창구", Group.Workers, "작업장의 위험과 임금 문제를 접수합니다.", 5, 6, 9),
            M("counsel", "shop", "상인 상담실", Group.Merchants, "상가 사용료와 영업 시간 문제를 듣습니다.", 1),
            M("counsel", "family", "육아 상담실", Group.Parents, "아이 돌봄과 학교 문제를 상담합니다.", 3, 4),
            M("counsel", "friend", "노인 말벗 방", Group.Elderly, "혼자 사는 노인이 찾아와 이야기를 나눕니다.", 3, 8),

            M("learning_center", "homework", "동네 공부방", Group.Parents, "아이들이 방과 후에 숙제를 하고 기다리는 곳입니다.", 3, 4),
            M("learning_center", "training", "직업 훈련실", Group.Workers, "기계 정비와 운전 같은 기술을 가르칩니다.", 5, 6, 9),
            M("learning_center", "code", "코딩 교실", Group.Youth, "청년에게 프로그래밍과 데이터 분석을 가르칩니다.", 4, 7, 2),
            M("learning_center", "digital", "노인 디지털 교실", Group.Elderly, "노인에게 기기 사용법과 민원 신청 방법을 가르칩니다.", 3, 8, 0),
            M("learning_center", "business", "상인 경영 교실", Group.Merchants, "장부 정리와 온라인 판매를 가르칩니다.", 1),

            M("care", "daycare", "낮 돌봄방", Group.Parents, "맞벌이 부모의 아이를 낮 동안 맡아 줍니다.", 3, 4),
            M("care", "nursing", "요양실", Group.Elderly, "거동이 불편한 노인을 돌봅니다.", 3, 8, 0),
            M("care", "injury", "산재 진료실", Group.Workers, "작업 중에 다친 사람을 바로 치료합니다.", 5, 6, 9),

            M("clinic", "night_elder", "노인 야간 진료", Group.Elderly, "밤에 아픈 노인을 진료합니다.", 3, 8),
            M("clinic", "night_shift", "야간 근무자 진료", Group.Workers, "밤 근무를 마친 노동자를 진료합니다.", 5, 6, 9),
        };

        public static IEnumerable<FacilityModule> For(string facility, int zone) =>
            All.Where(m => m.Facility == facility && m.Zones.Contains(zone));

        public static IEnumerable<FacilityModule> Of(string facility) => All.Where(m => m.Facility == facility);

        public static FacilityModule Get(string facility, string id) =>
            string.IsNullOrEmpty(id) ? null : All.FirstOrDefault(m => m.Facility == facility && m.Id == id);
    }
}

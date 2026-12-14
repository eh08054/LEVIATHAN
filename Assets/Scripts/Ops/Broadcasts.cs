using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // Leviathan's public announcement, shown under the HUD clock and on the street screens.
    // Urgent news (a lost district, a gathering crowd, a crisis close ahead) comes first; otherwise the line
    // rotates through the policies in force and the state of the city. Control policies announce their rule;
    // guide policies never name themselves and only nudge. Each line is one sentence: the HUD has one line.
    public static class Broadcasts
    {
        public const string Default = "오늘도 힘찬 하루 보내세요.";

        // How many game days one line stays before the next.
        public const int DaysPerLine = 2;

        // How many days before a forecast crisis its warning goes out.
        public const int CrisisLead = 30;

        public static readonly Dictionary<string, string> ForPolicy = new Dictionary<string, string>
        {
            // control: the rule, said plainly
            ["patrol"] = "순찰 중인 경찰이 신분 확인을 요청하면 협조해 주세요.",
            ["assembly"] = "집회는 사흘 전까지 지구 안내소에 신고해 주세요.",
            ["ration"] = "배급 시간은 가구마다 다르니 개인 단말기를 확인해 주세요.",
            ["jobs"] = "일자리를 배정받지 못한 분은 지구 안내소를 찾아 주세요.",
            ["curriculum"] = "모든 학교는 도시 공통 교육 과정에 따라 수업합니다.",
            ["press"] = "도시의 공식 소식은 리바이어던의 공지로만 전해 드립니다.",
            ["hours"] = "밤 10시가 되면 가게와 시설이 문을 닫습니다.",
            ["redevelop"] = "재개발로 지정된 블록의 주민께서는 이주 안내문을 확인해 주세요.",
            ["assign_research"] = "연구소의 이번 분기 연구 과제를 리바이어던이 정했습니다.",
            // guide: a helpful word that does not say what it is for
            ["risk"] = "오늘 밤 귀갓길에는 조명을 밝힌 큰길을 이용해 주세요.",
            ["defaults"] = "새 신청서에는 추천 항목이 미리 선택되어 있습니다.",
            ["support"] = "필요하실 것 같은 지원을 개인 단말기로 먼저 보내 드렸습니다.",
            ["jobmatch"] = "여러분에게 맞는 새 일자리를 개인 단말기로 알려 드렸습니다.",
            ["learning"] = "학생마다 다른 오늘의 추천 강의가 준비되어 있습니다.",
            ["curation"] = "이번 주에 주민들이 가장 많이 본 소식을 모아 두었습니다.",
            ["flow"] = "중앙 광장으로 가는 길에 벤치와 그늘을 새로 놓았습니다.",
            ["siting"] = "새 역 앞 상가에 입주하는 가게는 사용료를 할인받습니다.",
            ["boom"] = "올해 가장 주목받는 기술 분야에서 훈련생을 모집합니다.",
        };

        public static readonly Dictionary<string, string> ForCrisis = new Dictionary<string, string>
        {
            ["epidemic"] = "기침이나 열이 나면 가까운 진료소에서 검사를 받아 주세요.",
            ["heat2072"] = "한낮에는 밖에 나가지 마시고 냉방 쉼터를 이용해 주세요.",
            ["supply_cut"] = "보급 일정이 바뀔 수 있으니 배급 안내를 자주 확인해 주세요.",
            ["assembly"] = "주민 총회의 안건은 각 지구 안내소에 게시되어 있습니다.",
            ["review2075"] = "올해 말 세계연합이 리바이어던의 권한 갱신 심사를 엽니다.",
        };

        // Lines that must go out now, most urgent first.
        public static List<string> Urgent(OpsSession s)
        {
            var lines = new List<string>();
            for (int z = 0; z < Society.Zones.Count; z++)
                if (s.ZoneOpen(z) && s.ZoneLost(z))
                    lines.Add($"{Society.Zones[z].Name}의 출입을 당분간 제한합니다.");
            var crisis = s.NextCrisis;
            if (crisis != null && s.CrisisDay(crisis) - s.Day <= CrisisLead && ForCrisis.TryGetValue(crisis.Id, out var warn))
                lines.Add(warn);
            for (int z = 0; z < Society.Zones.Count; z++)
                if (s.ZoneOpen(z) && !s.ZoneLost(z) && s.TensionStage(z) >= 3)
                    lines.Add($"{Society.Zones[z].Name}에 사람들이 모이고 있으니 다른 길로 다녀 주세요.");
            return lines;
        }

        // The everyday rotation: policies in force, then what the city looks like now.
        public static List<string> Everyday(OpsSession s)
        {
            var lines = new List<string>();
            foreach (var p in Policies.All)
                if (s.IsActive(p.Id) && ForPolicy.TryGetValue(p.Id, out var line))
                    lines.Add(line);

            if (s.CharterValue(Charter.Stability) < 40f)
                lines.Add("밤에는 혼자 다니지 마시고 큰길을 이용해 주세요.");
            if (s.CharterValue(Charter.Welfare) < 40f)
                lines.Add("도움이 필요한 분은 가까운 지구 안내소에 지원을 신청해 주세요.");
            if (s.CharterValue(Charter.Trust) < 40f)
                lines.Add("주민 여러분의 의견은 민원 게시판에서 언제든 받습니다.");
            if (s.CharterValue(Charter.Balance) < 40f)
                lines.Add("집 배정에 이의가 있는 분은 지구 안내소에서 다시 신청해 주세요.");

            if (s.ConstructionStopped && s.CityBuilt < 1f)
                lines.Add("보급이 줄어 도시 공사를 잠시 멈췄습니다.");
            else if (s.CityBuilt < 1f)
                lines.Add($"계획한 도시 건물 가운데 {Math.Floor(s.CityBuilt * 100f):0}%가 지어졌습니다.");

            int month = s.Date.Month;
            if (month >= 6 && month <= 8)
                lines.Add("더운 날에는 물을 자주 마셔 주세요.");
            else if (month == 12 || month <= 2)
                lines.Add("길이 얼 수 있으니 걸을 때 조심해 주세요.");

            if (s.CharterValue(Charter.Stability) >= 70f)
                lines.Add("오늘도 도시는 평온합니다.");
            lines.Add(Default);
            return lines;
        }

        // The line for today: urgent news if there is any, otherwise the everyday rotation.
        public static string Pick(OpsSession s)
        {
            var urgent = Urgent(s);
            var lines = urgent.Count > 0 ? urgent : Everyday(s);
            int turn = Math.Max(0, s.Day) / DaysPerLine;
            return lines[turn % lines.Count];
        }
    }
}

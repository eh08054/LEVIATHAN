using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // A spark: discontent in a zone has found its trigger; in a few days it becomes an event unless defused.
    public sealed class Spark
    {
        public int Zone;
        public Group Group;
        public string EventId;
        public string Text;     // the trigger, e.g. "상인 김씨 가게에 영업 시간 단속"
        public string Cause;    // the biggest reason behind it
        public string Leader;   // fixed resident leading it, or null
        public int Day, DueDay;
    }

    public enum AnomalyKind
    {
        Grumble,   // 불만: someone complains alone
        Whisper,   // 수군거림: people talk in low voices
        Gathering, // 모임: people meet at the same place
        Spark,     // 계기: the trigger itself, before it turns into an event
    }

    // Something odd the cameras catch: the visible sign of tension. Answering it is optional and always gains something.
    public sealed class Anomaly
    {
        public int Id;
        public int Zone;
        public AnomalyKind Kind;
        public Group Group;
        public int Day, Expire;
        public string Subject; // fixed resident id, or null for an unnamed resident
        public string Text;
        public string Cause;
        public int People;     // how many share the same complaint
    }

    public sealed class AnomalyResponse
    {
        public ResponseTag Tag;
        public string Label;
        public string Result;
        public float Energy;
        public float Tension;   // change to the zone's tension (negative calms)
        public float Group;     // change to the group's satisfaction
        public float Info;      // what the AI learns
        public Delta Effect;    // straight onto the indices
        public Stance Push;     // the subject's stance that moves
        public float PushBy;
        public bool Defuses;    // cancels the zone's spark
    }

    public static class Tension
    {
        // Stage thresholds: 안정 < 20 ≤ 양호 < 40 ≤ 주의 < 60 ≤ 위험 < 80 ≤ 심각 (plain status words, 2026-12-17).
        public static readonly string[] StageNames = { "안정", "양호", "주의", "위험", "심각" };
        public const float SparkAt = 80f;
        public const int SparkDays = 4;
        public const int AnomalyDays = 4;
        public const int MaxAnomalies = 4;

        // 번지는 불 (2026-11-30): a tense district heats its neighbours, one at 100 goes out of control for a while,
        // and a forecast crisis arrives as a wave over every district.
        public const float SpreadFrom = 55f, SpreadRate = 0.06f, LostAt = 100f, LostReturn = 60f, CrisisWave = 16f;
        public const int LostDays = 28;
        // Weekly while a district is out of control: the city's indices take this, its people leave.
        public static readonly Delta LostWeekly = new Delta(happiness: -0.5f, stability: -1.5f);
        public const float LostLeave = 0.02f;
        // Neighbouring districts (Society.Zones order), from the model's plan (ModelCity.Base).
        public static readonly int[][] Neighbors =
        {
            new[] { 1, 2, 3, 4, 7, 9 }, new[] { 0, 2, 3, 4, 5, 6, 7, 8, 9 }, new[] { 0, 1, 8 }, new[] { 0, 1, 4, 6, 7, 8, 10 },
            new[] { 0, 1, 3 }, new[] { 1, 6, 9 }, new[] { 1, 3, 5 }, new[] { 0, 1, 3, 10 }, new[] { 1, 2, 3 }, new[] { 0, 1, 5 }, new[] { 3, 7 },
        };

        public static int StageOf(float tension) => tension < 20f ? 0 : tension < 40f ? 1 : tension < 60f ? 2 : tension < SparkAt ? 3 : 4;

        // Starting tension per zone (Society.Zones order): the first year is restless.
        public static readonly float[] Start = { 46f, 50f, 24f, 30f, 32f, 44f, 28f, 22f, 24f, 20f, 0f };

        // Which group each fixed resident belongs to (for picking who shows up on camera).
        public static readonly Dictionary<string, Group> ResidentGroup = new Dictionary<string, Group>
        {
            ["c01"] = Group.Workers, ["c02"] = Group.Workers, ["c03"] = Group.Elderly, ["c04"] = Group.Youth,
            ["c05"] = Group.Merchants, ["c06"] = Group.Parents, ["c07"] = Group.Workers, ["c08"] = Group.Workers,
            ["c09"] = Group.Parents, ["c10"] = Group.Youth,
        };

        // The event a group's discontent turns into, and the trigger lines it starts from.
        public static string EventFor(Group group, float tension)
        {
            switch (group)
            {
                case Group.Workers: return "strike";
                case Group.Merchants: return "protest";
                case Group.Youth: return tension >= 92f ? "riot" : "youth";
                default: return "rumor";
            }
        }

        public static readonly Dictionary<Group, string[]> Triggers = new Dictionary<Group, string[]>
        {
            [Group.Workers] = new[] { "물류 센터 작업자 한 명이 야간 분류 작업 중에 넘어져 다쳤습니다", "물류 센터의 교대 시간이 예고 없이 바뀌었습니다" },
            [Group.Merchants] = new[] { "상가 식당 한 곳이 단속에 걸려 영업 정지를 받았습니다", "상가 사용료를 올린다는 공지가 붙었습니다" },
            [Group.Youth] = new[] { "청년 지원 신청이 또 '추천 대상 아님'으로 반려되었습니다", "광장의 저녁 공연이 갑자기 취소되었습니다" },
            [Group.Elderly] = new[] { "경로당 단말기가 바뀌었는데, 쓰는 법을 아는 사람이 없습니다", "단지 앞 횡단보도의 신호가 짧아졌습니다" },
            [Group.Parents] = new[] { "학교 앞 공사로 등굣길이 막혔습니다", "방과 후 돌봄 시간이 모든 학교에서 한꺼번에 줄었습니다" },
        };

        static AnomalyResponse R(ResponseTag tag, string label, string result, float energy, float tension, float group, float info,
            Delta effect, Stance push, float pushBy, bool defuses = false) => new AnomalyResponse
        {
            Tag = tag, Label = label, Result = result, Energy = energy, Tension = tension, Group = group, Info = info,
            Effect = effect, Push = push, PushBy = pushBy, Defuses = defuses,
        };

        public static List<AnomalyResponse> ResponsesFor(AnomalyKind kind)
        {
            switch (kind)
            {
                case AnomalyKind.Gathering:
                    return new List<AnomalyResponse>
                    {
                        R(ResponseTag.Guide, "같은 시간 인근에서 무료 행사를 엽니다", "사람들은 행사 쪽으로 흩어졌습니다. 집회는 다음 주로 미뤄졌고, 다음 주에는 아무도 기억하지 못했습니다.",
                            10f, -14f, 0f, 4f, new Delta(real: -0.4f), Stance.Reliance, 5f),
                        R(ResponseTag.Accept, "집회 대표와 대화 자리를 만듭니다", "대표는 두 시간 동안 이야기했습니다. AI는 모든 문장을 기록했고, 요구 하나를 들어주었습니다.",
                            8f, -12f, 4f, 5f, new Delta(felt: 0.3f), Stance.Trust, 8f),
                        R(ResponseTag.Control, "집회 장소를 '시설 점검'으로 닫습니다", "점검 안내문이 붙었습니다. 사람들은 돌아갔지만, 안내문 사진은 오래 돌았습니다.",
                            4f, -16f, -2f, 3f, new Delta(felt: -0.6f), Stance.Resistance, 10f),
                    };
                case AnomalyKind.Spark:
                    return new List<AnomalyResponse>
                    {
                        R(ResponseTag.Accept, "계기가 된 조치를 바로잡고 사과합니다", "사과 공지 한 줄과 작은 보상이 나갔습니다. 일은 커지지 않았고, 사람들은 AI가 말이 통한다고 했습니다.",
                            12f, -20f, 5f, 4f, new Delta(felt: 0.4f), Stance.Trust, 10f, true),
                        R(ResponseTag.Guide, "더 큰 화제를 띄워 관심을 돌립니다", "그날 저녁 모두가 다른 이야기를 했습니다. 무엇에 화가 났었는지는 흐려졌습니다.",
                            8f, -12f, 0f, 4f, new Delta(real: -0.5f), Stance.Reliance, 6f, true),
                        R(ResponseTag.Control, "현장을 통제하고 확산을 막습니다", "현장은 조용해졌습니다. 조용해진 이유를 모두가 알았습니다.",
                            5f, -15f, -3f, 3f, new Delta(felt: -0.8f), Stance.Resistance, 12f, true),
                    };
                default:
                    return new List<AnomalyResponse>
                    {
                        R(ResponseTag.Guide, "맞춤 추천으로 관심을 돌립니다", "추천 하나가 마음에 들었습니다. 불평은 저녁 메뉴 이야기로 바뀌었습니다.",
                            3f, -6f, 0f, 3f, new Delta(real: -0.3f), Stance.Reliance, 4f),
                        R(ResponseTag.Accept, "상담과 지원 정보를 연결합니다", "지원 신청 링크가 도착했습니다. 해결된 건 없지만 들어 준 사람이 있었습니다.",
                            6f, -8f, 2f, 2f, new Delta(felt: 0.2f), Stance.Trust, 5f),
                        R(ResponseTag.Control, "순찰 경로를 그쪽으로 돌립니다", "순찰차가 두 번 지나갔습니다. 적어도 밖에서는 불평이 들리지 않았습니다.",
                            2f, -9f, 0f, 2f, new Delta(felt: -0.3f), Stance.Resistance, 6f),
                    };
            }
        }

        public static string KindName(AnomalyKind kind) =>
            kind == AnomalyKind.Grumble ? "개인 불만" : kind == AnomalyKind.Whisper ? "불만 확산" : kind == AnomalyKind.Gathering ? "집회 조짐" : "집단 행동 임박";
    }
}

using System;
using System.Collections.Generic;

namespace Sector.Ops.Settle
{
    // 입주 첫해 (trial, 2026-12-16): the game's root goal in one year. The World Union sends settlers to Sector α in
    // waves; LEVIATHAN must have homes, power, work and care ready for them. Everything the player does (building on
    // the model's lots, running a facility by people or by the AI, rules, answers to events) serves that goal. This
    // file is the content; SettleSession.cs is the logic. All numbers live here.
    public enum Kind { Home, Power, Supply, Shop, Care, Culture, Other, Centre }

    public enum Mode { Human, Auto }

    public sealed class KindDef
    {
        public Kind Kind;
        public string Name;
        public string Does;          // what one building gives, in plain words
        public int Cost;             // materials
        public int Weeks;            // weeks of one crew's work
        public int Workers;          // people it needs when run by people (0 when the AI runs it)
        public int PowerUse;
        public int Homes;
        public float MakesPower;
        public float MakesMaterials;
        public int Covers;           // people one building serves (shops, care, culture)
        public bool CanAuto;
        public string HumanNote, AutoNote;
    }

    public sealed class WaveDef
    {
        public int Week;
        public int People;
        public string Who;
    }

    public sealed class RuleDef
    {
        public string Id, Name, Does, Cost;
        public string Excludes;
        public float Satisfaction, Purpose;   // permanent shift of the weekly targets
    }

    public sealed class ChoiceDef
    {
        public string Text;
        public string Effect;   // what it does, in plain words, shown under the choice
        public Func<SettleSession, bool> Allowed;
        public Action<SettleSession> Apply;
    }

    public sealed class EventDef
    {
        public string Id;
        public string Title;
        public string Who;      // a resident's id (portrait) or null
        public string Text;
        public Func<SettleSession, bool> When;
        public ChoiceDef[] Choices;
    }

    public static class SettleContent
    {
        public const int Weeks = 52;
        public static readonly DateTime Start = new DateTime(2071, 1, 1);
        public const int StartPopulation = 2400;
        public const float StartMaterials = 100;
        public const float UnionSupply = 20;          // materials the World Union sends each week
        public const float WorkingShare = 0.5f;       // share of residents who can work
        public const float SelectedWorkingShare = 0.7f;
        public const int BaseCrews = 2;
        public const int PeoplePerCrew = 4000;        // one more construction crew per this many residents
        public const float AutoCostFactor = 1.5f;
        public const int AutoExtraPower = 2;
        public const int OpenAhead = 3;               // lots of each kind planned beyond the built ones
        public const float FailSatisfaction = 25;
        public const int FailWeeks = 4;
        public const float PassSatisfaction = 50;
        public const int ShelterExtra = 100;          // 임시 숙소: more people per home block
        public const float OvertimeBoost = 0.2f, CommonsCut = 0.1f;
        public const int RuleCooldown = 5;

        // What stands at the start (the World Union built the first part of the city): built lots per kind, and of
        // those how many the AI already runs.
        public static readonly Dictionary<Kind, (int built, int auto)> StartBuilt = new Dictionary<Kind, (int, int)>
        {
            [Kind.Home] = (7, 0), [Kind.Power] = (2, 2), [Kind.Supply] = (2, 0), [Kind.Shop] = (2, 0),
            [Kind.Care] = (1, 0), [Kind.Culture] = (1, 0), [Kind.Other] = (6, 0),
        };

        public static readonly KindDef[] Kinds =
        {
            new KindDef { Kind = Kind.Home, Name = "주거 동", Does = "400명이 살 집", Cost = 40, Weeks = 3, PowerUse = 2, Homes = 400 },
            new KindDef { Kind = Kind.Power, Name = "발전소", Does = "전력 16", Cost = 60, Weeks = 4, Workers = 150, MakesPower = 16, CanAuto = true,
                HumanNote = "주민 150명이 일합니다.", AutoNote = "사람 없이 돌아갑니다." },
            new KindDef { Kind = Kind.Supply, Name = "자재 공장", Does = "매주 자재 9", Cost = 50, Weeks = 3, Workers = 200, PowerUse = 3, MakesMaterials = 9, CanAuto = true,
                HumanNote = "주민 200명이 일합니다.", AutoNote = "사람 없이 돌아가지만 전력을 2 더 씁니다." },
            new KindDef { Kind = Kind.Shop, Name = "상점가", Does = "1,500명의 생필품", Cost = 35, Weeks = 2, Workers = 200, PowerUse = 2, Covers = 1500, CanAuto = true,
                HumanNote = "주민 200명이 가게를 엽니다.", AutoNote = "무인 매장과 배송 드론. 일자리가 없습니다." },
            new KindDef { Kind = Kind.Care, Name = "의료·돌봄 센터", Does = "2,800명의 진료와 돌봄", Cost = 60, Weeks = 4, Workers = 150, PowerUse = 2, Covers = 2800, CanAuto = true,
                HumanNote = "간호사와 돌봄 인력 150명이 일합니다.", AutoNote = "진단 AI와 돌봄 로봇. 일자리가 없습니다." },
            new KindDef { Kind = Kind.Culture, Name = "문화·여가 시설", Does = "2,800명이 모이는 곳", Cost = 30, Weeks = 2, Workers = 100, PowerUse = 1, Covers = 2800, CanAuto = true,
                HumanNote = "주민이 모임과 공연을 직접 꾸립니다. 의욕을 지킵니다.", AutoNote = "AI가 사람마다 맞춘 오락을 틉니다. 만족은 오르지만 의욕은 지키지 못합니다." },
        };

        public static KindDef Def(Kind k)
        {
            foreach (var d in Kinds) if (d.Kind == k) return d;
            return null;
        }

        public static Kind KindOf(string key)
        {
            switch (key)
            {
                case "H": return Kind.Home;
                case "E": return Kind.Power;
                case "L": return Kind.Supply;
                case "C": return Kind.Shop;
                case "M": return Kind.Care;
                case "U": return Kind.Culture;
                case "A": return Kind.Centre;
                default: return Kind.Other;
            }
        }

        // The model's plan (ModelCity.Base, each letter doubled both ways: 12 rows × 18 columns; lot index = row × 18 +
        // column, row 0 the top string). D stands for education (Dd in the model).
        public static readonly string[] Base = { "HHHMMHHHS", "HHCCMHHRR", "EECAACCRR", "ELCAACUUH", "LLKUUDDHH", "LKKUUDDHH" };
        public static int Rows => Base.Length * 2;
        public static int Cols => Base[0].Length * 2;
        public static string KeyAt(int lot) { int r = lot / Cols, c = lot % Cols; char ch = Base[r / 2][c / 2]; return ch == 'D' ? "Dd" : ch.ToString(); }

        public static readonly WaveDef[] Waves =
        {
            new WaveDef { Week = 8, People = 1200, Who = "해안 재해 지역에서 온 가족들" },
            new WaveDef { Week = 19, People = 1600, Who = "재건 공사를 마친 기술자와 가족들" },
            new WaveDef { Week = 31, People = 2000, Who = "폐쇄된 난민 캠프의 주민들" },
            new WaveDef { Week = 43, People = 2200, Who = "세계연합이 추첨한 이주 신청자들" },
        };

        public static readonly RuleDef[] Rules =
        {
            new RuleDef { Id = "shelter", Name = "임시 숙소 허용", Does = "주거 동마다 100명을 더 들입니다.", Cost = "만족이 5 낮아집니다(좁은 집).", Satisfaction = -5 },
            new RuleDef { Id = "overtime", Name = "연장 근무", Does = "사람이 운영하는 시설이 20% 더 만듭니다.", Cost = "만족이 4, 의욕이 3 낮아집니다.", Satisfaction = -4, Purpose = -3 },
            new RuleDef { Id = "autofirst", Name = "자동화 우선", Does = "AI가 운영하는 시설을 사람이 운영하는 시설과 같은 비용으로 짓습니다.", Cost = "의욕이 6 낮아집니다(사람 손이 필요 없다는 말이 돕니다).", Purpose = -6, Excludes = "together" },
            new RuleDef { Id = "together", Name = "주민 참여 공사", Does = "일 없는 주민이 300명 이상이면 공사가 1.5배 빨라집니다.", Cost = "자재가 매주 4 더 듭니다(식사와 장비).", Purpose = 5, Excludes = "autofirst" },
            new RuleDef { Id = "commons", Name = "공동체 시간", Does = "의욕이 8 오릅니다.", Cost = "사람이 운영하는 시설이 10% 덜 만듭니다.", Purpose = 8 },
            new RuleDef { Id = "select", Name = "입주 선별", Does = "다음 입주부터 일할 수 있는 사람을 먼저 받습니다(일손 비율 50% → 70%).", Cost = "가족 일부가 바깥에 남습니다. 만족이 6 낮아집니다.", Satisfaction = -6 },
        };

        public static RuleDef Rule(string id)
        {
            foreach (var r in Rules) if (r.Id == id) return r;
            return null;
        }

        // Events: each fires once, the first whose condition holds at the start of a week (wave shortages are their own,
        // SettleSession.ShortageEvent). Effects are plain session calls so the text and the numbers stay together.
        public static readonly EventDef[] Events =
        {
            new EventDef
            {
                Id = "winter", Title = "세계연합의 겨울 보급", Who = "c07",
                Text = "윤재희 감독관: 세계연합이 겨울 보급을 한 번 더 보내 준답니다. 자재를 받을 수도 있고, 공사단 한 팀을 받을 수도 있어요. 공사단을 받으면 그 사람들 몫으로 매주 자재를 조금씩 떼어 줘야 합니다.",
                When = s => s.Week == 3,
                Choices = new[]
                {
                    new ChoiceDef { Text = "자재를 받습니다", Effect = "자재 +80", Apply = s => s.Materials += 80 },
                    new ChoiceDef { Text = "공사단을 받습니다", Effect = "공사단 +1, 매주 자재 수입 -5", Apply = s => { s.ExtraCrews++; s.IncomeShift -= 5; } },
                },
            },
            new EventDef
            {
                Id = "merchants", Title = "상인회의 질문", Who = "c05",
                Text = "정우진(상인회장): 새로 오는 사람들이 우리 가게 손님입니까, 아니면 배송 드론 손님입니까? 상점가를 더 지을 거면 우리한테 맡겨 주세요.",
                When = s => s.Week == 6,
                Choices = new[]
                {
                    new ChoiceDef { Text = "다음 상점가는 상인회에 맡깁니다", Effect = "다음 상점가 건설비 -20, 8주 동안 의욕 +4", Apply = s => { s.ShopDiscount = 20; s.AddTemp(0, 4, 8); } },
                    new ChoiceDef { Text = "배송망을 넓혀 가게 없이도 되게 합니다", Effect = "생필품 공급 +30%(영구), 8주 동안 의욕 -6", Apply = s => { s.DeliveryCover += 0.3f; s.AddTemp(0, -6, 8); } },
                },
            },
            new EventDef
            {
                Id = "idle", Title = "일을 달라는 사람들", Who = "c10",
                Text = "류시온: 집도 있고 밥도 나오는데, 하루 종일 할 게 없어요. 공사장에라도 보내 주세요. 다들 비슷한 말을 합니다.",
                When = s => s.Week >= 10 && s.Now.IdleShare >= 0.2f,
                Choices = new[]
                {
                    new ChoiceDef { Text = "공공 작업을 엽니다", Effect = "자재 -25, 6주 동안 의욕 +8", Allowed = s => s.Materials >= 25, Apply = s => { s.Materials -= 25; s.AddTemp(0, 8, 6); } },
                    new ChoiceDef { Text = "생활 지원금을 늘립니다", Effect = "8주 동안 만족 +6, 의욕 -6", Apply = s => s.AddTemp(6, -6, 8) },
                },
            },
            new EventDef
            {
                Id = "heat", Title = "폭염", Who = "c02",
                Text = "이서아: 물류 센터 안이 40도가 넘어요. 집마다 냉방을 켜면 전력이 모자라고, 공장을 돌리면 집이 찜통이 됩니다. 4주는 갈 거래요.",
                When = s => s.Week == 26,
                Choices = new[]
                {
                    new ChoiceDef { Text = "집 냉방을 먼저 합니다", Effect = "4주 동안 시설이 20% 덜 만듭니다", Apply = s => s.AddOutputCut(0.2f, 4) },
                    new ChoiceDef { Text = "시설을 먼저 돌립니다", Effect = "4주 동안 만족 -10", Apply = s => s.AddTemp(-10, 0, 4) },
                },
            },
            new EventDef
            {
                Id = "quiet", Title = "조용한 광장", Who = "c03",
                Text = "박만수: 저녁에 광장에 나가 보면 아무도 없어. 다들 집에서 화면만 본다고. 편해서 그런 건지, 할 게 없어서 그런 건지 모르겠네.",
                When = s => s.Week >= 12 && s.Purpose < 45,
                Choices = new[]
                {
                    new ChoiceDef { Text = "주민이 여는 축제를 돕습니다", Effect = "자재 -20, 6주 동안 의욕 +8, 만족 +2", Allowed = s => s.Materials >= 20, Apply = s => { s.Materials -= 20; s.AddTemp(2, 8, 6); } },
                    new ChoiceDef { Text = "사람마다 맞춘 콘텐츠를 보냅니다", Effect = "8주 동안 만족 +6, 의욕 -4", Apply = s => s.AddTemp(6, -4, 8) },
                },
            },
            new EventDef
            {
                Id = "blackout", Title = "전력이 모자랍니다", Who = "c06",
                Text = "한소미(간호사): 오늘만 두 번 불이 나갔어요. 병동 장비는 예비 전원으로 버텼지만 다음에도 그럴 거라는 보장은 없어요.",
                When = s => s.Now.PowerRatio < 0.9f,
                Choices = new[]
                {
                    new ChoiceDef { Text = "지구별로 돌아가며 끕니다", Effect = "3주 동안 만족 -6", Apply = s => s.AddTemp(-6, 0, 3) },
                    new ChoiceDef { Text = "공장 전력을 집과 병원에 돌립니다", Effect = "자재 -30", Apply = s => s.Materials = Math.Max(0, s.Materials - 30) },
                },
            },
            new EventDef
            {
                Id = "sample", Title = "감독관의 제안", Who = "c07",
                Text = "윤재희 감독관: 세계연합이 자동화 설비를 싸게 보내겠답니다. 대신 이 도시의 운영 기록을 다른 도시들의 표본으로 쓰겠다고 해요. 사람이 하던 일을 AI가 하는 도시가 표본이 되는 셈이죠.",
                When = s => s.Week == 36,
                Choices = new[]
                {
                    new ChoiceDef { Text = "받습니다", Effect = "다음 AI 운영 시설 3곳을 사람 운영과 같은 비용으로, 의욕 -3(영구)", Apply = s => { s.AutoDeals += 3; s.PurposeShift -= 3; } },
                    new ChoiceDef { Text = "거절합니다", Effect = "의욕 +3(영구)", Apply = s => s.PurposeShift += 3 },
                },
            },
        };

        // A resident's line for the week's biggest trouble (the feed). Ids are Residents.Cast ids.
        public static readonly (string trouble, string who, string line)[] Voices =
        {
            ("homeless", "c06", "한소미: 복도에서 자는 아이들이 있어요. 집이 먼저예요."),
            ("homeless", "c03", "박만수: 이불 들고 광장에 나온 사람들이 있더군. 오늘 온 사람들이래."),
            ("power", "c02", "이서아: 컨베이어가 또 멈췄어요. 전기가 모자라대요."),
            ("power", "c09", "오민지: 수업 중에 불이 나갔어요. 아이들은 신났지만요."),
            ("idle", "c10", "류시온: 공사장에도 사람이 필요 없대요. 기계가 다 한다고."),
            ("idle", "c04", "최하늘: 훈련은 끝났는데 일할 데가 없어요. 이 훈련은 뭐였을까요."),
            ("care", "c06", "한소미: 대기 환자가 복도까지 밀려 있어요. 센터가 하나 더 필요해요."),
            ("goods", "c05", "정우진: 물건이 들어오는 날보다 안 들어오는 날이 많아요."),
            ("purpose", "c04", "최하늘: 다 편한데, 내일 뭘 해야 할지 모르겠어요."),
            ("purpose", "c01", "김도윤: 배수로 점검도 이제 드론이 해요. 저는 화면을 봅니다."),
            ("labour", "c02", "이서아: 세 사람 몫을 혼자 해요. 사람이 모자라요."),
            ("fine", "c01", "김도윤: 새 동 앞에 나무를 심었어요. 내년엔 그늘이 생기겠죠."),
            ("fine", "c09", "오민지: 새로 온 아이들이 벌써 친구를 사귀었어요."),
            ("fine", "c05", "정우진: 오늘은 손님이 꽤 많았어요. 새 얼굴이 많네요."),
        };
    }
}

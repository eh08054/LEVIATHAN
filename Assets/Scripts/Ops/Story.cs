using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // Where a fixed resident stands toward the AI (입장): a band of one value, the resident's dependence on LEVIATHAN
    // (의존도, 0-100), from low to high. The value moves weekly with policy and the indices; events and scenes push it.
    public enum Stance
    {
        Resistance, // 저항   0-20
        Suspicion,  // 의심  20-40
        Watch,      // 관망  40-60
        Support,    // 지지  60-80
        Subjection, // 예속  80-100
    }

    // One line of dialogue: 0 = the scene's first person (A), 1 = the second (B).
    public struct TalkLine
    {
        public int Who;
        public string Text;
    }

    // A key moment of a resident's arc: two people talk while the AI watches, sometimes the AI has to answer.
    public sealed class SceneDef
    {
        public string Id;
        public string Arc;   // whose story this is
        public int Step;     // 1, 2, 3 … in that story; a step only comes after the one before it
        public string A, B;
        public string Title;
        public List<TalkLine> Lines = new List<TalkLine>();
        public Func<OpsSession, bool> Condition = _ => true;
        public List<EventOption> Options = new List<EventOption>();
        // For scenes without options: what watching it changes.
        public Action<OpsSession> OnSeen;
        public string Note; // shown when there are no options
    }

    // A short exchange the AI overhears in passing (weekly), shown as speech bubbles when both are on camera.
    public sealed class TalkDef
    {
        public string Id;
        public string A, B;
        public List<TalkLine> Lines = new List<TalkLine>();
        public Func<OpsSession, bool> Condition = _ => true;
    }

    public sealed class RelationDef
    {
        public string A, B;
        public string Text;
    }

    public static partial class Story
    {
        public static string StanceName(Stance s)
        {
            switch (s)
            {
                case Stance.Resistance: return "저항";
                case Stance.Suspicion: return "의심";
                case Stance.Watch: return "관망";
                case Stance.Support: return "지지";
                default: return "예속";
            }
        }

        public const float BandWidth = 20f;   // each stance covers 20 points of dependence

        public static Stance StanceOf(float dependence) => (Stance)Math.Max(0, Math.Min(4, (int)(dependence / BandWidth)));

        // 의존도 at the start (the band each one arrives in).
        public static readonly Dictionary<string, float> StartDependence = new Dictionary<string, float>
        {
            ["c01"] = 64f, // 지지
            ["c02"] = 36f, // 의심
            ["c03"] = 28f, // 의심
            ["c04"] = 58f, // 관망
            ["c05"] = 16f, // 저항
            ["c06"] = 66f, // 지지
            ["c07"] = 38f, // 의심
            ["c08"] = 64f, // 지지
            ["c09"] = 62f, // 지지
            ["c10"] = 54f, // 관망
        };

        // How strongly each person notices hidden control (suspicion) and leans on the system (reliance).
        public static float NoticeOf(string id) => id == "c03" ? 3f : id == "c09" ? 1.5f : id == "c07" ? 1.2f : 0.6f;
        public static float LeanOf(string id) => id == "c07" ? 3f : id == "c04" || id == "c02" ? 1.5f : 1f;

        // The links between the ten (STORY_AUDIT 5장 '인물 사이의 연결').
        public static readonly IReadOnlyList<RelationDef> Relations = new List<RelationDef>
        {
            new RelationDef { A = "c06", B = "c04", Text = "같은 병원. 하늘은 소미를 '엄마 병원의 간호사'로 압니다." },
            new RelationDef { A = "c03", B = "c07", Text = "소식지를 쓰는 사람과 감독관. 만수는 재희에게 기록을 묻고, 재희는 다 보지 못한다고 답합니다." },
            new RelationDef { A = "c10", B = "c01", Text = "시온이 짓는 부지 옆 녹지를 도윤이 맡습니다." },
            new RelationDef { A = "c02", B = "c05", Text = "서아는 우진의 식당에 배달을 다닙니다. AI 배송이 늘면 두 사람 모두 일감이 줄어듭니다." },
            new RelationDef { A = "c05", B = "c08", Text = "식당 주인과 단골. 상인회가 모이면 태오는 막는 쪽에 섭니다." },
            new RelationDef { A = "c09", B = "c06", Text = "교사와 간호사. 소미의 아이는 언젠가 민지의 반에 들어갈 것입니다." },
        };

        public static IEnumerable<RelationDef> RelationsOf(string id) => Relations.Where(r => r.A == id || r.B == id);

        // "A|text" or "B|text".
        static List<TalkLine> Talk(params string[] lines) => lines.Select(l => new TalkLine
        {
            Who = l.StartsWith("B|") ? 1 : 0, Text = l.Substring(2),
        }).ToList();

        static void Push(OpsSession s, string id, float amount) => s.Depend(id, amount);

        static EventOption Option(ResponseTag tag, string label, string result, Delta effect, Action<OpsSession> apply = null) =>
            new EventOption { Tag = tag, Label = label, Result = result, Effect = effect, Apply = apply };

        // The scenes themselves: StoryScenes.cs.

        // ------------------------------------------------------------ overheard talk (weekly, short)

        public static readonly IReadOnlyList<TalkDef> Talks = new List<TalkDef>
        {
            new TalkDef { Id = "o_bench", A = "c01", B = "c03", Lines = Talk("A|오늘은 물을 안 줘도 된대요. 비가 온대서.", "B|일기예보가 언제부터 그렇게 잘 맞았나.") },
            new TalkDef { Id = "o_bench2", A = "c01", B = "c03", Condition = s => s.HasResearch("tech3"),
                Lines = Talk("A|스프링클러가 알아서 돌아요. 저는 보고만 있어요.", "B|그럼 자네 일은 '보기'로군. 나처럼.") },
            new TalkDef { Id = "o_police", A = "c05", B = "c08", Condition = s => s.DependenceOf("c05") < 25f,
                Lines = Talk("A|다음 주 토요일에 또 모인다.", "B|신고는 해. 내가 받을게.") },
            new TalkDef { Id = "o_police2", A = "c05", B = "c08", Condition = s => s.DependenceOf("c05") >= 70f,
                Lines = Talk("A|요즘은 모일 일이 없어.", "B|그게 좋은 거냐?", "A|…회의 자료가 너무 잘 나와서.") },
            new TalkDef { Id = "o_night", A = "c02", B = "c05", Condition = s => s.IsActive("hours"),
                Lines = Talk("A|열 시 넘으면 골목이 깜깜해요.", "B|우리 가게도 깜깜해.") },
            new TalkDef { Id = "o_coupon", A = "c02", B = "c05", Condition = s => s.IsActive("support"),
                Lines = Talk("A|오늘 쿠폰 받으셨어요?", "B|받았지. 내가 필요한 걸 나보다 먼저 알더라.") },
            new TalkDef { Id = "o_class", A = "c09", B = "c06", Lines = Talk("A|오늘 아이들이 무지개를 그렸어요.", "B|다 같은 색 순서로요?", "A|…네.") },
            new TalkDef { Id = "o_class2", A = "c09", B = "c06", Condition = s => s.HasResearch("edu1"),
                Lines = Talk("B|선생님 요즘 표정이 밝으시네요.", "A|할 일이 줄었거든요. 그게 좋은 건지는…") },
            new TalkDef { Id = "o_song", A = "c10", B = "c04", Lines = Talk("A|새 곡 들어 볼래?", "B|좋다. 근데 이거 어디서 들어 본 것 같아.") },
            new TalkDef { Id = "o_song2", A = "c10", B = "c04", Condition = s => s.IsActive("curation"),
                Lines = Talk("A|추천 1위 찍었어!", "B|축하해. 나도 오늘 그 노래 열 번 들었어. 내가 고른 건 아니지만.") },
            new TalkDef { Id = "o_dream", A = "c04", B = "c10", Condition = s => s.IsActive("jobmatch") || s.IsActive("learning"),
                Lines = Talk("A|나 하고 싶은 게 생겼어.", "B|뭔데?", "A|아직 몰라. 내일 추천이 온대.") },
            new TalkDef { Id = "o_desk", A = "c07", B = "c03", Condition = s => s.Stage >= 2,
                Lines = Talk("B|오늘도 야근이오?", "A|아뇨. 결재할 게 줄었어요.") },
            new TalkDef { Id = "o_desk2", A = "c07", B = "c08", Lines = Talk("A|순찰 보고서 잘 받았어요.", "B|제가 쓴 건 아닌데요.") },
            new TalkDef { Id = "o_quiet", A = "c03", B = "c07", Condition = s => s.Indices[Index.AutonomyFelt] - s.Indices[Index.AutonomyReal] >= 25f,
                Lines = Talk("A|다들 행복하다는데, 다들 같은 말로 행복하다고 하오.", "B|그게 잘못된 건가요?", "A|모르겠소. 그래서 무서운 거요.") },
        };

        // built on first use: Scenes lives in StoryScenes.cs, and static fields of partial files start in no fixed order
        static Dictionary<string, SceneDef> sceneById;
        static Dictionary<string, SceneDef> SceneById => sceneById ?? (sceneById = Scenes.ToDictionary(s => s.Id));
        static readonly Dictionary<string, TalkDef> TalkById = Talks.ToDictionary(t => t.Id);

        public static SceneDef Scene(string id) => id != null && SceneById.TryGetValue(id, out var s) ? s : null;
        public static TalkDef TalkOf(string id) => id != null && TalkById.TryGetValue(id, out var t) ? t : null;

        // Residents with an arc of scenes.
        public static IEnumerable<string> ArcCast => Scenes.Select(s => s.Arc).Distinct();
    }
}

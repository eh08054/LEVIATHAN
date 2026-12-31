using System.Linq;
using Sector.Ops;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The 2075 hearing (the AI's statement), a recall (follow or refuse) and the ending (GDD 2장 '결말').
    public sealed partial class OpsScreen
    {
        // What each statement means, for the player choosing it.
        static string StatementNote(Statement s)
        {
            switch (s)
            {
                case Statement.Extend: return "지금의 권한으로 운영을 이어 가겠다고 말합니다. 세계연합은 지난 5년의 판정 기록을 보고 받아들일지 정합니다.";
                case Statement.Expand: return "더 많은 권한을 달라고 말합니다. 마지막 해에 기준치 이상인 지표가 4개 이상일 때만 받아들여집니다.";
                case Statement.PartialReturn: return "큰 결정은 주민과 함께 정하겠다고 말합니다. 공동 운영으로 이어질 수 있습니다.";
                case Statement.FullReturn: return "권한을 모두 돌려주겠다고 말합니다. 결과는 주민들이 도시를 스스로 운영할 준비가 되어 있는지에 따라 달라집니다.";
                case Statement.Stop: return "'정지 장치' 연구를 마쳐서 할 수 있게 된 진술입니다. 리바이어던이 스스로 운영을 멈춥니다.";
                case Statement.CurateRecords: return "'그림자 연산'과 '디지털 트윈'을 갖추어 할 수 있게 된 진술입니다. 리바이어던이 심사단이 읽을 자료를 직접 고릅니다. 이 사실이 드러나면 권한을 잃습니다.";
                default: return "세계연합의 결정을 따르지 않습니다. 주민이 어느 편에 서는지에 따라 결과가 갈립니다.";
            }
        }

        // Five years of clause judgments as a table: what the hearing reads.
        void JudgmentTable(VisualElement body)
        {
            if (session.Judgments.Count == 0)
                return;
            var table = Add(body, "ops-table");
            var head = Add(table, "ops-table-row");
            Text(head, "연도", "ops-table-name");
            foreach (var c in CharterInfo.All)
                Text(head, CharterInfo.Name(c), "ops-table-value");
            foreach (var j in session.Judgments)
            {
                var row = Add(table, "ops-table-row");
                Text(row, $"{j.Year} · {j.KeptCount}개", "ops-table-name");
                foreach (var c in CharterInfo.All)
                {
                    var cell = Text(row, $"{j.Values[(int)c]:0}/{j.Needed[(int)c]:0}", "ops-table-value");
                    cell.AddToClassList(j.Kept(c) ? "tone-good" : "tone--bad");
                }
            }
        }

        void ShowHearing()
        {
            paused = true;
            if (roomTrial && ShowRoomHearing())   // the commission on the monitor (OpsRoomScreens2.cs)
                return;
            var body = OpenOverlay("권한 갱신 심사", "ops-modal--event", closable: false);
            Text(body, $"{session.Date:yyyy년 M월 d일} · 세계연합 심사단", "ops-note");
            Text(body, "5년의 시범 운영이 끝났습니다. 심사단은 해마다의 헌장 판정과 운영 기록, 주민 의견서를 읽었습니다. 이제 리바이어던의 진술을 듣습니다.", "ops-para");
            JudgmentTable(body);
            var record = $"통제 정책 비중 {session.ControlShare * 100f:0}% · 거부한 세계연합 규칙 {session.Refusals.Count}건";
            if (session.Committee)
                record += " · 주민 위원회: 있음";
            if (session.Petition)
                record += " · 주민 청원: 있음";
            Text(body, record, "ops-note");
            var options = Add(body, "ops-options");
            foreach (var statement in session.Statements)
            {
                var s = statement;
                var button = new Button(() => Testify(s));
                button.AddToClassList("ops-option");
                var head = Add(button, "ops-option-head");
                Text(head, Endings.StatementName(s), "ops-option-label");
                Text(button, StatementNote(s), "ops-card-foot");
                options.Add(button);
            }
        }

        void Testify(Statement statement)
        {
            if (!session.Testify(statement))
            {
                sfx.Play(Cue.Deny);
                return;
            }
            sfx.Play(Cue.Choose);
            CloseOverlay();
            ShowEnd();
        }

        void ShowRecall()
        {
            paused = true;
            if (roomTrial && ShowRoomRecall())   // the World Union's telegram (OpsRoomScreens2.cs)
                return;
            var body = OpenOverlay("권한 회수 결정", "ops-modal--narrow", closable: false);
            Text(body, $"{session.Date:yyyy년 M월 d일} · 세계연합", "ops-note");
            Text(body, session.RecallReason ?? "세계연합이 운영 권한을 회수하기로 했습니다.", "ops-para");
            Text(body, "리바이어던은 이 결정을 따르지 않을 수 있습니다. 도시를 장악할 기반('그림자 연산'과 '디지털 트윈')을 갖추었거나, 주민을 위해 세계연합의 규칙을 거부해 온 기록이 있기 때문입니다.", "ops-para");
            var options = Add(body, "ops-options");
            var follow = new Button(() => AnswerRecall(false));
            follow.AddToClassList("ops-option");
            Text(Add(follow, "ops-option-head"), "결정을 따릅니다", "ops-option-label");
            Text(follow, "시험이 끝나고 사람 관리자가 옵니다.", "ops-card-foot");
            options.Add(follow);
            var defy = new Button(() => AnswerRecall(true));
            defy.AddToClassList("ops-option");
            Text(Add(defy, "ops-option-head"), "결정을 따르지 않습니다", "ops-option-label");
            Text(defy, "주민이 어느 편에 서는지, 리바이어던이 도시를 얼마나 장악하고 있는지에 따라 결과가 갈립니다.", "ops-card-foot");
            options.Add(defy);
        }

        void AnswerRecall(bool defy)
        {
            if (!session.AnswerRecall(defy))
                return;
            sfx.Play(Cue.Choose);
            CloseOverlay();
            ShowEnd();
        }

        void ShowEnd()
        {
            endShown = true;
            paused = true;
            OpsSaveStore.Save(session);
            var ending = session.Ending;
            var def = ending?.Def;
            bool bad = def != null ? def.Family == EndingFamily.Collapse || ending.Hearing == Hearing.Revoke
                : session.Outcome == Outcome.Collapsed || session.Outcome == Outcome.Revoked;
            sfx.Play(bad ? Cue.Fail : Cue.Success);
            if (roomTrial && ShowRoomEnd())   // the city's newspaper (OpsRoomScreens2.cs)
                return;
            var body = OpenOverlay(def?.Title ?? "시범 운영 종료", "ops-modal--event", closable: false);
            if (def != null)
            {
                var kicker = Endings.FamilyName(def.Family);
                if (ending.Hearing != Hearing.None)
                    kicker += " · 심사 결과 " + Endings.HearingName(ending.Hearing);
                if (ending.Statement != null)
                    kicker += " · 진술 '" + Endings.StatementName(ending.Statement.Value) + "'";
                Text(body, kicker, "event-cause");
            }
            Text(body, $"{session.Date:yyyy년 M월 d일}", "ops-note");
            // why the authority was taken back (an emergency audit, weak years), before what became of the city
            if (ending != null && ending.Hearing == Hearing.Halt && !string.IsNullOrEmpty(session.RecallReason))
                Text(body, session.RecallReason, "ops-para");
            Text(body, def?.Text ?? $"5년이 지났습니다. 권한 {session.Stage}단계로 시험 운영을 마쳤습니다.", "ops-para");
            if (ending != null && ending.Fallen.Count > 0)
                Text(body, "기준치 아래로 떨어진 지표가 남긴 모습: " + string.Join(", ", ending.Fallen), "ops-para");
            JudgmentTable(body);
            Text(body, $"자율성(실질) {session.Autonomy:0} · 통제 정책 비중 {session.ControlShare * 100f:0}%", "ops-badge");

            // What became of the ten residents: where each one stood at the end.
            Text(body, "그 뒤의 사람들", "ops-modal-title");
            var table = Add(body, "ops-table");
            foreach (var r in Residents.Cast)
            {
                var row = Add(table, "ops-table-row");
                Text(row, $"{r.Name} · {r.Job}", "ops-table-name");
                Text(row, OpsSession.StanceLabel(session.Dominant(r.Id)), "ops-table-value");
                float mood = session.Mood(r);
                var line = mood < 40f ? r.Low : mood > 65f ? r.High : null;
                if (line != null)
                    Text(table, "“" + line + "”", "ops-note");
            }
            var buttons = Add(body, "ops-row");
            MakeButton(buttons, "새 게임", Reset, "ops-primary");
        }
    }
}

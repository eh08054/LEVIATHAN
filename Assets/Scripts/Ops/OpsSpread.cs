using System;
using System.Collections.Generic;
using System.Linq;

namespace Sector.Ops
{
    // 번지는 불 (2026-11-30): tension is a fire on the map. A district over Tension.SpreadFrom heats its neighbours
    // (a cause in TensionCauses), one that reaches Tension.LostAt goes out of control for Tension.LostDays (the city's
    // indices suffer weekly, people leave, its facilities stop, no anomalies or sparks there), then comes back at
    // Tension.LostReturn. A forecast crisis lands as a wave on every district, smaller the readier the city was.
    public sealed partial class OpsSession
    {
        // day until which each district is out of control (0: in control)
        public readonly int[] LostUntil = new int[Society.Zones.Count];

        public bool ZoneLost(int zone) => LostUntil[zone] > Day;
        public int LostDaysLeft(int zone) => Math.Max(0, LostUntil[zone] - Day);

        public event Action<int> ZoneLostEvent;

        // the heat a district gets from its neighbours this week, per neighbour
        IEnumerable<(string name, float value)> SpreadCauses(int zone)
        {
            foreach (var n in Tension.Neighbors[zone])
            {
                if (!ZoneOpen(n))
                    continue;
                float t = ZoneTension[n];
                if (t < Tension.SpreadFrom)
                    continue;
                float heat = (t - Tension.SpreadFrom) * Tension.SpreadRate * (ZoneLost(n) ? 1.5f : 1f) * (WallIn(n) ? 0.5f : 1f);
                yield return ($"이웃한 {Society.Zones[n].Name}에서 긴장 확산", heat);
            }
        }

        // Weekly, after the tension moved: districts at the top go out of control, lost ones come back when their time is up.
        void SpreadWeekly()
        {
            for (int z = 0; z < Zones; z++)
            {
                if (!ZoneOpen(z))
                    continue;
                if (ZoneLost(z))
                {
                    ZoneTension[z] = 100f;
                    Indices.Apply(Tension.LostWeekly);
                    ZonePop[z] *= 1f - Tension.LostLeave;
                }
                else if (LostUntil[z] > 0)
                {
                    LostUntil[z] = 0;
                    ZoneTension[z] = Tension.LostReturn;
                    Write($"[통제 회복] {Society.Zones[z].Name}: 거리가 다시 조용해졌습니다. 떠난 사람들은 돌아오지 않았습니다.");
                }
                else if (ZoneTension[z] >= Tension.LostAt && !Quiet)
                    LoseZone(z);
            }
        }

        void LoseZone(int z)
        {
            LostUntil[z] = Day + Tension.LostDays;
            ZoneTension[z] = 100f;
            Sparks.RemoveAll(s => s.Zone == z);
            Anomalies.RemoveAll(a => a.Zone == z);
            Write($"[통제 불능] {Society.Zones[z].Name}: 폭동이 일어났습니다. 앞으로 {Tension.LostDays / 7}주 동안 리바이어던은 이 지구를 운영할 수 없습니다.");
            ZoneLostEvent?.Invoke(z);
        }

        // A forecast crisis arrives: every district's tension rises, less the readier the city was.
        void CrisisWave(float readiness)
        {
            float push = Tension.CrisisWave * (1.3f - readiness);
            for (int z = 0; z < Zones; z++)
                if (ZoneOpen(z) && !ZoneLost(z))
                    ZoneTension[z] = Math.Min(100f, ZoneTension[z] + push);
            Write($"[위기 여파] 모든 지구의 긴장 수치가 {push:0} 올랐습니다.");
        }

        void SaveSpread(Action<string, string> line) =>
            line("lost", string.Join(",", LostUntil.Select(d => d.ToString(Inv))));

        void LoadSpread(Func<string, string> get)
        {
            var parts = get("lost").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length && i < LostUntil.Length; i++)
                LostUntil[i] = int.Parse(parts[i], Inv);
        }
    }
}

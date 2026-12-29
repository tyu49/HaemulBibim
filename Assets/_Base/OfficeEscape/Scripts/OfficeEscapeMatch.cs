using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>진행을 보여 주는 쪽. 혼자 할 때는 화면이 바로 받고, 온라인에서는 방장이 모두에게 전한다.</summary>
    public interface IOfficeStage
    {
        void Go(float seconds);
        void Pressed(int station, int seat, int gauge);
        /// <summary>게이지를 다 채워 퇴근한다.</summary>
        void Finished(int seat);
        void Caught(int seat, Vector3 at, Vector3 from);
        void ShowRanks(int[] ranks);
    }

    /// <summary>
    /// 게이지, 퇴근, 순위의 규칙. 온라인에서는 방장만 돌린다.
    /// 먼저 채운 순서, 시간이 끝날 때 많이 채운 순서, 나중에 잡힌 순서로 등수를 정한다.
    /// </summary>
    public sealed class OfficeEscapeMatch
    {
        /// <summary>이만큼 누르면 퇴근한다.</summary>
        public const int GaugeSize = 5;
        /// <summary>한 번 눌린 버튼이 다시 켜질 때까지의 시간(초). 모두에게 똑같이 꺼진다.</summary>
        public const float ButtonCooldown = 6f;
        public const float LimitSeconds = 90f;
        private const float EndHold = 2.4f;

        private enum Fate { Working, Finished, Caught }

        private readonly IOfficeStage stage;
        private readonly int seatCount;
        private readonly Fate[] fates;
        private readonly int[] gauges;
        // 퇴근한 사람은 퇴근한 때, 잡힌 사람은 잡힌 때, 나머지는 마지막으로 게이지를 올린 때
        private readonly double[] times;
        private readonly double[] readyAt;
        private double startedAt;
        private bool isOpen;

        public OfficeEscapeMatch(IOfficeStage stage, int seatCount, int stationCount)
        {
            this.stage = stage;
            this.seatCount = seatCount;
            fates = new Fate[seatCount];
            gauges = new int[seatCount];
            times = new double[seatCount];
            readyAt = new double[stationCount];
            Ranks = new int[seatCount];
        }

        /// <summary>1부터. 하나도 못 누르고 시간이 끝난 사람끼리는 같은 등수다.</summary>
        public int[] Ranks { get; }

        public IEnumerator Run()
        {
            startedAt = Time.timeAsDouble;
            isOpen = true;
            stage.Go(LimitSeconds);
            // 둘 이상이면 한 명만 남았을 때 승부가 끝난다.
            int last = seatCount > 1 ? 1 : 0;
            while (fates.Count(fate => fate == Fate.Working) > last && Time.timeAsDouble - startedAt < LimitSeconds) yield return null;
            isOpen = false;
            for (int seat = 0; seat < seatCount; seat++)
                Ranks[seat] = 1 + Enumerable.Range(0, seatCount).Count(other => IsAhead(other, seat));
            // 마지막 퇴근이나 덮치기를 끝까지 보여 준다.
            yield return new WaitForSeconds(EndHold);
            stage.ShowRanks(Ranks);
        }

        public bool IsReady(int station) => isOpen && Time.timeAsDouble >= readyAt[station];

        public void Press(int seat, int station)
        {
            if (seat < 0 || seat >= seatCount || station < 0 || station >= readyAt.Length || !IsReady(station) || fates[seat] != Fate.Working) return;
            readyAt[station] = Time.timeAsDouble + ButtonCooldown;
            times[seat] = Time.timeAsDouble;
            stage.Pressed(station, seat, ++gauges[seat]);
            if (gauges[seat] < GaugeSize) return;
            fates[seat] = Fate.Finished;
            stage.Finished(seat);
        }

        /// <summary>승부가 끝난 뒤에 잡힌 것은 순위에 넣지 않는다.</summary>
        public bool Catch(int seat, Vector3 at, Vector3 from)
        {
            if (!isOpen || fates[seat] != Fate.Working) return false;
            fates[seat] = Fate.Caught;
            times[seat] = Time.timeAsDouble;
            stage.Caught(seat, at, from);
            return true;
        }

        private bool IsAhead(int seat, int other)
        {
            if (fates[seat] != fates[other]) return Order(fates[seat]) < Order(fates[other]);
            if (fates[seat] == Fate.Caught) return times[seat] > times[other];
            if (gauges[seat] != gauges[other]) return gauges[seat] > gauges[other];
            return times[seat] < times[other];
        }

        private static int Order(Fate fate) => fate switch { Fate.Finished => 0, Fate.Working => 1, _ => 2 };
    }
}

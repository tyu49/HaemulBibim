using System;
using System.Collections;
using UnityEngine;

namespace HaemulBibim.ArmWrestle
{
    public enum TimingGrade { Weak, Good, Perfect }

    /// <summary>Shift를 누를 때마다 뜨는 타이밍 게이지의 규칙. 시드가 같으면 어느 컴퓨터에서나 같은 속도가 나온다.</summary>
    public static class ArmTiming
    {
        public const float GoodFrom = 30f, GoodTo = 70f, PerfectFrom = 47f, PerfectTo = 53f;
        /// <summary>바늘이 1초에 움직이는 거리(전체가 100)</summary>
        private const int SlowestSpeed = 70, FastestSpeed = 210;

        public static float Speed(int seed, int seat, int opening) =>
            new System.Random(unchecked(seed + seat * 7919 + opening * 104729)).Next(SlowestSpeed, FastestSpeed + 1);

        /// <summary>바늘의 위치. 0에서 시작해 0과 100 사이를 오간다.</summary>
        public static float Needle(float speed, float elapsed)
        {
            float way = Math.Max(0f, elapsed) * speed % 200f;
            return way <= 100f ? way : 200f - way;
        }

        public static TimingGrade Grade(float needle) =>
            needle is >= PerfectFrom and <= PerfectTo ? TimingGrade.Perfect :
            needle is >= GoodFrom and <= GoodTo ? TimingGrade.Good : TimingGrade.Weak;
    }

    /// <summary>진행을 보여 주는 쪽. 혼자 할 때는 화면이 바로 받고, 온라인에서는 모두에게 전한다.</summary>
    public interface IArmStage
    {
        void Ready(int set);
        void Count(int number);
        void Go();
        void SetLean(float lean, float secondsLeft);
        void Strike(int seat, TimingGrade grade);
        void Pin(int winner, int winsLeft, int winsRight);
        void Finish(int winner);
    }

    /// <summary>3판 2선승의 진행과 판정. 온라인에서는 방장만 돌린다. 자리 0이 왼쪽, 1이 오른쪽이다.</summary>
    public sealed class ArmWrestleMatch
    {
        public const int WinsNeeded = 2;

        // 팔이 완전히 넘어가는 거리가 1이다. 가장자리에서 우클릭하면 오히려 밀린다.
        private const float ClickPower = 0.022f;
        private const float WeakPower = -0.045f, GoodPower = 0.08f, PerfectPower = 0.17f;
        // 손으로 낼 수 있는 연타보다 빠른 입력은 버린다.
        private const float MaxClicksPerSecond = 16f, ClickBurst = 4f;
        // 비등하면 점점 힘이 세져서 결판이 나고, 그래도 안 끝나면 앞선 쪽이 이긴다.
        private const float EscalateAfter = 12f, EscalatePerSecond = 0.06f, SetSeconds = 40f;
        private const float SendInterval = 0.05f, TimingTolerance = 0.3f;

        private readonly IArmStage stage;
        private readonly int seed;
        private readonly int[] wins = new int[2];
        private readonly float[] clicks = new float[2];
        private readonly int[] lastOpening = { -1, -1 };
        private readonly double[] openedAt = { -1, -1 };
        private float lean, elapsed;
        private bool isLive;

        public ArmWrestleMatch(IArmStage stage, int seed)
        {
            this.stage = stage;
            this.seed = seed;
        }

        /// <summary>이긴 자리. 끝나기 전에는 -1</summary>
        public int Winner { get; private set; } = -1;

        public IEnumerator Run()
        {
            for (int set = 0; Winner < 0; set++)
            {
                lean = elapsed = 0f;
                clicks[0] = clicks[1] = ClickBurst;
                openedAt[0] = openedAt[1] = -1;
                stage.Ready(set);
                yield return new WaitForSeconds(set == 0 ? 0.5f : 0.9f);
                for (int number = 3; number > 0; number--)
                {
                    stage.Count(number);
                    yield return new WaitForSeconds(0.65f);
                }

                isLive = true;
                stage.Go();
                float nextSend = 0f;
                while (Mathf.Abs(lean) < 1f && (elapsed < SetSeconds || lean == 0f && elapsed < SetSeconds + 5f))
                {
                    yield return null;
                    elapsed += Time.deltaTime;
                    for (int i = 0; i < 2; i++) clicks[i] = Mathf.Min(ClickBurst, clicks[i] + MaxClicksPerSecond * Time.deltaTime);
                    if (elapsed < nextSend) continue;
                    nextSend = elapsed + SendInterval;
                    stage.SetLean(Mathf.Clamp(lean, -1f, 1f), Mathf.Max(0f, SetSeconds - elapsed));
                }
                isLive = false;

                int winner = lean > 0f ? 0 : lean < 0f ? 1 : UnityEngine.Random.Range(0, 2);
                wins[winner]++;
                stage.Pin(winner, wins[0], wins[1]);
                yield return new WaitForSeconds(2.2f);
                if (wins[winner] >= WinsNeeded) Winner = winner;
            }
            stage.Finish(Winner);
        }

        /// <summary>좌클릭 한 번</summary>
        public void Click(int seat)
        {
            if (!IsFighter(seat) || clicks[seat] < 1f) return;
            clicks[seat]--;
            Push(seat, ClickPower);
        }

        /// <summary>Shift를 눌러 opening번째 게이지를 띄웠다.</summary>
        public void Open(int seat, int opening)
        {
            if (!IsFighter(seat) || opening <= lastOpening[seat]) return;
            lastOpening[seat] = opening;
            openedAt[seat] = Time.timeAsDouble;
        }

        /// <summary>게이지를 띄우고 seconds초 뒤에 우클릭했다. 실제로 흐른 시간과 많이 다르면 실제 시간을 쓴다.</summary>
        public void Strike(int seat, float seconds)
        {
            if (!IsFighter(seat) || openedAt[seat] < 0) return;
            float measured = (float)(Time.timeAsDouble - openedAt[seat]);
            openedAt[seat] = -1;
            if (!(Mathf.Abs(seconds - measured) <= TimingTolerance)) seconds = measured;
            TimingGrade grade = ArmTiming.Grade(ArmTiming.Needle(ArmTiming.Speed(seed, seat, lastOpening[seat]), seconds));
            Push(seat, grade switch { TimingGrade.Perfect => PerfectPower, TimingGrade.Good => GoodPower, _ => WeakPower });
            stage.Strike(seat, grade);
        }

        private bool IsFighter(int seat) => isLive && seat is 0 or 1;

        private void Push(int seat, float power) =>
            lean += (seat == 0 ? power : -power) * (1f + Mathf.Max(0f, elapsed - EscalateAfter) * EscalatePerSecond);
    }
}

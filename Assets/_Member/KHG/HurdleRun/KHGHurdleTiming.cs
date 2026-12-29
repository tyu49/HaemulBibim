using System;

namespace KHG.HurdleRun
{
    public enum HurdleGrade { None, Perfect, Good, Miss }

    // Independent of frame rate, physics and Unity. Timing is measured in seconds.
    public sealed class KHGHurdleTiming
    {
        public const double PerfectWindow = .075;
        public const double GoodWindow = .18;
        public const double MissWindow = .24;
        readonly double[] targets;
        readonly HurdleGrade[] grades;
        public int Count => targets.Length;
        public int Next { get; private set; }
        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int Perfects { get; private set; }
        public int Goods { get; private set; }
        public int Misses { get; private set; }
        public int StrayPresses { get; private set; }
        public double EndTime => targets[Count - 1] + 1.5;
        public double Accuracy => (Perfects + Goods * .7) * 100 / Count;
        public double Target(int index) => targets[index];
        public HurdleGrade Grade(int index) => grades[index];

        public KHGHurdleTiming(int count = 12, double bpm = 100)
        {
            if (count < 1 || count > 100 || bpm < 40 || bpm > 240 || double.IsNaN(bpm)) throw new ArgumentOutOfRangeException();
            targets = new double[count];
            grades = new HurdleGrade[count];
            double beat = 60 / bpm;
            for (int i = 0; i < count; i++) targets[i] = 4 * beat + i * 4 * beat;
        }

        public int Advance(double time)
        {
            int missed = 0;
            while (Next < Count && time - targets[Next] > MissWindow)
            { Resolve(HurdleGrade.Miss); missed++; }
            return missed;
        }

        public HurdleGrade Press(double time)
        {
            Advance(time);
            if (Next >= Count || double.IsNaN(time)) return HurdleGrade.None;
            double error = Math.Abs(time - targets[Next]);
            if (error > MissWindow)
            {
                StrayPresses++;
                Combo = 0;
                Score = Math.Max(0, Score - 20);
                return HurdleGrade.Miss;
            }
            var grade = error <= PerfectWindow + 1e-9 ? HurdleGrade.Perfect :
                error <= GoodWindow + 1e-9 ? HurdleGrade.Good : HurdleGrade.Miss;
            Resolve(grade);
            return grade;
        }

        void Resolve(HurdleGrade grade)
        {
            grades[Next++] = grade;
            if (grade == HurdleGrade.Miss) { Misses++; Combo = 0; return; }
            Combo++;
            BestCombo = Math.Max(BestCombo, Combo);
            if (grade == HurdleGrade.Perfect) { Perfects++; Score += 100; }
            else { Goods++; Score += 70; }
        }
    }
}

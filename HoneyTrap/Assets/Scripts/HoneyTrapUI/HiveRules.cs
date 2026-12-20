using System;
namespace HoneyTrap
{
    public sealed class HiveRules
    {
        public const int Duration = 120, Honey = 10, Jelly = 20, Survival = 2, Clear = 300;
        public const int HungerLimit = 20;
        private double lastHoney;
        public double HungerLeft => Math.Max(0, HungerLimit - (Seconds - lastHoney));
        public bool Starved => HungerLeft <= 1e-8;
        public void EatHoney() => lastHoney = Seconds;
        public double Seconds { get; private set; }
        public double FastSeconds { get; private set; }
        public int Day => Math.Min(90, 1 + (int)(Seconds * 90 / Duration));
        public string Season => Finished ? "봄" : Seconds < Duration / 2.0 ? "가을" : "겨울";
        public bool Finished => Seconds >= Duration;
        public int Penalty => (int)Math.Floor(FastSeconds * 5 + 1e-8);
        public int TimePoints => (int)Math.Floor(Seconds + 1e-8) * Survival;
        public int Score(int honey, int jelly) => Math.Max(0, honey * Honey + jelly * Jelly + TimePoints - Penalty + (Finished ? Clear : 0));
        public void Tick(double dt, float speed, float threshold)
        {
            double used = Math.Min(Math.Max(0, dt), Duration - Seconds);
            if (speed > threshold) FastSeconds += used;
            Seconds += used;
        }
    }
}

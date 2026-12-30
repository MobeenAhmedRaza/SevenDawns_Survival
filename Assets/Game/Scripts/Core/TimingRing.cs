using System;

namespace SevenDawns
{
    /// <summary>
    /// The rules of the timing ring: a needle circles, and a tap counts as a hit while the needle
    /// is inside the target arc. Angles are in degrees.
    /// </summary>
    public class TimingRing
    {
        public readonly float Arc;          // width of the target
        public readonly int HitsNeeded, MissesAllowed;

        readonly float speedStep;
        readonly Random random;

        public float Angle { get; private set; }
        public float Target { get; private set; }
        public float Speed { get; private set; }   // degrees a second
        public int Hits { get; private set; }
        public int Misses { get; private set; }

        public bool Won => Hits >= HitsNeeded;
        public bool Lost => Misses > MissesAllowed;

        public TimingRing(int hitsNeeded, int missesAllowed, float speed, float speedStep, float arc, int seed)
        {
            HitsNeeded = Math.Max(1, hitsNeeded);
            MissesAllowed = Math.Max(0, missesAllowed);
            Speed = speed;
            this.speedStep = speedStep;
            Arc = arc;
            random = new Random(seed);
            MoveTarget();
        }

        public void Advance(float seconds)
        {
            if (!Won && !Lost) Angle = (Angle + Speed * seconds) % 360f;
        }

        /// <summary>How far the needle is from the middle of the target, 0 to 180.</summary>
        public float Offset
        {
            get
            {
                var gap = Math.Abs(Angle - Target) % 360f;
                return gap > 180f ? 360f - gap : gap;
            }
        }

        /// <summary>Returns true for a hit. Each hit speeds the needle up and moves the target.</summary>
        public bool Tap()
        {
            if (Won || Lost) return false;
            if (Offset > Arc / 2f)
            {
                Misses++;
                return false;
            }
            Hits++;
            Speed += speedStep;
            MoveTarget();
            return true;
        }

        // Somewhere ahead of the needle, far enough that the player has time to see it.
        void MoveTarget() => Target = (Angle + 120f + (float)random.NextDouble() * 180f) % 360f;
    }
}

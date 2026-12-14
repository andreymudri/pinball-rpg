using System;
using System.Collections.Generic;

namespace PinballRpg.Core
{
    /// The leader's recent path: a ring buffer of timed positions that follower balls replay with a delay.
    public sealed class Trail
    {
        readonly float[] times, xs, ys;
        int start, count;

        public Trail(int capacity = 256)
        {
            if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
            times = new float[capacity];
            xs = new float[capacity];
            ys = new float[capacity];
        }

        public int Count => count;

        public void Clear()
        {
            start = 0;
            count = 0;
        }

        /// Adds a sample. Samples must move forward in time; older or equal times are ignored.
        public void Record(float time, float x, float y)
        {
            if (count > 0 && time <= times[Index(count - 1)]) return;
            if (count == times.Length)
            {
                start = (start + 1) % times.Length;
                count--;
            }
            int i = Index(count);
            times[i] = time;
            xs[i] = x;
            ys[i] = y;
            count++;
        }

        /// Position at `time`, interpolated between samples. False if the trail doesn't reach back that far.
        public bool TrySample(float time, out float x, out float y)
        {
            x = y = 0f;
            if (count == 0 || time < times[Index(0)]) return false;
            int last = Index(count - 1);
            if (time >= times[last])
            {
                x = xs[last];
                y = ys[last];
                return true;
            }
            // Newest first: followers sample close to the end of the buffer.
            for (int k = count - 2; k >= 0; k--)
            {
                int a = Index(k), b = Index(k + 1);
                if (time < times[a]) continue;
                float span = times[b] - times[a];
                float f = span > 0f ? (time - times[a]) / span : 0f;
                x = xs[a] + (xs[b] - xs[a]) * f;
                y = ys[a] + (ys[b] - ys[a]) * f;
                return true;
            }
            return false;
        }

        /// Walks back along the path from its point at `time` until `distance` (px) of path is covered, and
        /// returns how many seconds back that is, at most `maxSeconds`. A streak lasting that long is
        /// `distance` long along the path, whatever the speed, curves or rebounds in it.
        public float SecondsBackFor(float time, float distance, float maxSeconds)
        {
            if (count == 0 || distance <= 0f || !TrySample(time, out float cx, out float cy)) return 0f;
            float covered = 0f, t = time;
            for (int k = count - 1; k >= 0; k--)
            {
                int i = Index(k);
                if (times[i] >= t) continue;
                float dx = xs[i] - cx, dy = ys[i] - cy;
                float seg = (float)Math.Sqrt(dx * dx + dy * dy);
                if (covered + seg >= distance)
                {
                    float f = seg > 0f ? (distance - covered) / seg : 0f;
                    return Math.Min(maxSeconds, time - (t - (t - times[i]) * f));
                }
                covered += seg;
                t = times[i];
                cx = xs[i];
                cy = ys[i];
                if (time - t >= maxSeconds) return maxSeconds;
            }
            return Math.Min(maxSeconds, time - t);
        }

        int Index(int k) => (start + k) % times.Length;
    }

    /// Two smaller "ghost" balls replay the leader's trail and can hit what the leader hit.
    public static class FollowerRules
    {
        public const int MaxFollowers = 2;
        /// Seconds behind the leader for follower 0 and follower 1.
        public const float FirstDelay = 0.12f;
        public const float DelayStep = 0.12f;
        /// A follower hit deals this fraction of its own hero's attack.
        public const float DamageFraction = 0.5f;
        /// Gauge added to the hitting ball's own hero, and to each other hero.
        public const float OwnGauge = 1f;
        public const float OtherGauge = 0.25f;
        /// The same follower can't hit the same enemy again within this many seconds.
        public const float RehitCooldown = 0.3f;
        /// Followers are drawn smaller than the leader.
        public const float VisualScale = 0.6f;
        /// Extra reach (px) so a follower passing the leader's contact point still registers.
        public const float HitSlackPx = 4f;

        /// Follower streak: lasts TrailSeconds, but never longer than TrailMaxPx at the current speed.
        public const float TrailSeconds = 0.12f;
        public const float TrailMaxPx = 150f;

        public static float TrailTime(float speedPx) =>
            speedPx <= TrailMaxPx / TrailSeconds ? TrailSeconds : TrailMaxPx / speedPx;

        public static float Delay(int follower) => FirstDelay + DelayStep * follower;

        /// Attack used for one ball's hit: the leader hits at full attack, followers at DamageFraction.
        public static float BallAttack(float heroAttack, bool isLeader, bool echo = false) =>
            isLeader || echo ? heroAttack : heroAttack * DamageFraction;

        /// Gauge added to party member `member` when the ball of party member `hitter` lands a hit.
        public static float GaugeFor(int member, int hitter) => member == hitter ? OwnGauge : OtherGauge;

        /// Where the ball's center is when it just touches the enemy: on the line from the enemy center
        /// toward the ball, at the sum of the radii. Box2D reports a contact slightly before touching
        /// (speculative contacts), so the ball's position in the callback can still be short of this.
        public static void TouchPoint(float bx, float by, float ex, float ey, float sumRadiiPx, out float x, out float y)
        {
            float dx = bx - ex, dy = by - ey;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-4f) { dx = 0f; dy = -1f; len = 1f; }
            x = ex + dx / len * sumRadiiPx;
            y = ey + dy / len * sumRadiiPx;
        }

        /// Follower hit test. `reachPx` is the leader's radius: a follower must reach where the leader did.
        public static bool Touches(float bx, float by, float reachPx, float ex, float ey, float enemyRadiusPx)
        {
            float dx = bx - ex, dy = by - ey, r = reachPx + enemyRadiusPx + HitSlackPx;
            return dx * dx + dy * dy <= r * r;
        }
    }

    /// The leader's hits, replayed by each follower when its delayed clock passes them. This is what
    /// guarantees follower hits: a trail sampled once per frame cuts the corner of a fast rebound.
    public sealed class HitReplay
    {
        /// One leader hit: the target and where the leader's center was at contact.
        public readonly struct Hit
        {
            public readonly int Target;
            public readonly float X, Y;
            public Hit(int target, float x, float y) { Target = target; X = x; Y = y; }
        }

        readonly List<float> times = new List<float>();
        readonly List<Hit> hits = new List<Hit>();
        readonly float[] cursor;

        public HitReplay(int followers)
        {
            cursor = new float[Math.Max(0, followers)];
            for (int i = 0; i < cursor.Length; i++) cursor[i] = float.NegativeInfinity;
        }

        public int Pending => times.Count;

        /// Records a leader hit on `target` at `time`, with the leader's center (x, y) at contact.
        public void Add(float time, int target, float x = 0f, float y = 0f)
        {
            times.Add(time);
            hits.Add(new Hit(target, x, y));
        }

        /// Forgets every recorded hit (the main ball drained or respawned).
        public void Clear()
        {
            times.Clear();
            hits.Clear();
        }

        /// Adds to `into` the hits follower `follower` reaches by `delayedTime` that it hasn't replayed yet.
        public void Due(int follower, float delayedTime, List<Hit> into)
        {
            if (follower < 0 || follower >= cursor.Length) return;
            float from = cursor[follower];
            for (int i = 0; i < times.Count; i++)
                if (times[i] > from && times[i] <= delayedTime) into.Add(hits[i]);
            if (delayedTime > from) cursor[follower] = delayedTime;
        }

        /// Drops hits recorded before `time` (every follower has already passed them).
        public void Prune(float time)
        {
            int n = 0;
            while (n < times.Count && times[n] < time) n++;
            if (n == 0) return;
            times.RemoveRange(0, n);
            hits.RemoveRange(0, n);
        }
    }

    /// Per (ball, target) cooldown, so a ghost passing through an enemy counts once.
    public sealed class HitGate
    {
        readonly Dictionary<long, float> last = new Dictionary<long, float>();
        readonly float cooldown;

        public HitGate(float cooldown) { this.cooldown = cooldown; }

        public bool TryHit(int ball, int target, float now)
        {
            long key = ((long)ball << 32) | (uint)target;
            if (last.TryGetValue(key, out var t) && now - t < cooldown) return false;
            last[key] = now;
            return true;
        }

        public void Clear() => last.Clear();
    }
}

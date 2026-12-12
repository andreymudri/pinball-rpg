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

        public static float Delay(int follower) => FirstDelay + DelayStep * follower;

        /// Attack used for one ball's hit: the leader hits at full attack, followers at DamageFraction.
        public static float BallAttack(float heroAttack, bool isLeader) =>
            isLeader ? heroAttack : heroAttack * DamageFraction;

        /// Gauge added to party member `member` when the ball of party member `hitter` lands a hit.
        public static float GaugeFor(int member, int hitter) => member == hitter ? OwnGauge : OtherGauge;

        /// Follower hit test. `reachPx` is the leader's radius: a follower must reach where the leader did.
        public static bool Touches(float bx, float by, float reachPx, float ex, float ey, float enemyRadiusPx)
        {
            float dx = bx - ex, dy = by - ey, r = reachPx + enemyRadiusPx + HitSlackPx;
            return dx * dx + dy * dy <= r * r;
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

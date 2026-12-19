using PinballRpg.Data;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Converts between field pixels (720x1280, y down: what every tuning value and
    /// layout uses) and Unity world units (1 unit = 100 px, y up).
    public static class PxSpace
    {
        public const float FieldWidth = 720f;
        public const float FieldHeight = 1280f;
        public const float Scale = 0.01f;

        public static Vector2 ToWorld(Vector2 px) => new Vector2(px.x * Scale, -px.y * Scale);
        public static Vector2 ToPx(Vector2 world) => new Vector2(world.x / Scale, -world.y / Scale);
        public static Vector2 VelToWorld(Vector2 pxPerSec) => new Vector2(pxPerSec.x * Scale, -pxPerSec.y * Scale);
        public static Vector2 VelToPx(Vector2 worldPerSec) => new Vector2(worldPerSec.x / Scale, -worldPerSec.y / Scale);
    }

    /// The table geometry, in field pixels.
    public static class FieldLayout
    {
        public static readonly Vector2 LeftPivot = new Vector2(180, 1020);
        public static readonly Vector2 RightPivot = new Vector2(540, 1020);
        public static readonly Vector2 BallSpawn = new Vector2(360, 200);
        public const float DrainY = 1150f;

        public static readonly (Vector2 a, Vector2 b)[] Walls =
        {
            (new Vector2(20, 120), new Vector2(20, 880)),
            (new Vector2(20, 880), new Vector2(185, 1003)),
            (new Vector2(700, 120), new Vector2(700, 880)),
            (new Vector2(700, 880), new Vector2(535, 1003)),
            (new Vector2(20, 120), new Vector2(120, 20)),
            (new Vector2(120, 20), new Vector2(600, 20)),
            (new Vector2(600, 20), new Vector2(700, 120)),
        };

        /// True when the ball is somewhere it can only reach by passing through a wall.
        public static bool IsOutside(Vector2 p) =>
            p.x < 0 || p.x > PxSpace.FieldWidth || p.y < 0 || (p.y > 1030 && (p.x < 140 || p.x > 580));

        public static GameObject BuildWalls(PhysicsTuning t)
        {
            var root = new GameObject("Walls");
            var mat = new PhysicsMaterial2D { bounciness = t.wallBounce, friction = 0.1f };
            foreach (var (a, b) in Walls)
            {
                var edge = root.AddComponent<EdgeCollider2D>();
                edge.points = new[] { PxSpace.ToWorld(a), PxSpace.ToWorld(b) };
                edge.edgeRadius = 0f;
                edge.sharedMaterial = mat;

                Vector2 wa = PxSpace.ToWorld(a), wb = PxSpace.ToWorld(b);
                var vis = SpriteFactory.Make("WallVis", SpriteFactory.Square, new Color(0.55f, 0.65f, 0.9f));
                vis.transform.SetParent(root.transform, false);
                vis.transform.position = (wa + wb) / 2f;
                vis.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(wb.y - wa.y, wb.x - wa.x) * Mathf.Rad2Deg);
                vis.transform.localScale = new Vector3(Vector2.Distance(wa, wb), 6 * PxSpace.Scale, 1);
            }
            return root;
        }
    }

    /// Where the camera looks so the playable field sits between the combat HUD's bands. Screen units
    /// are the HUD canvas units: 720 across, 720 / aspect tall. Field pixels map 1:1 to them on tall
    /// phones; shorter screens (16:9, tablets) shrink the field until it fits.
    public readonly struct FieldFraming
    {
        /// Canvas units the HUD keeps at the top (title, HP, effects) and bottom (power bar, skills).
        public const float HudTop = 130f, HudBottom = 215f;
        /// Field rows that must stay visible: from above the top wall to below the flipper tips.
        public const float SpanTop = 10f, SpanBottom = 1110f;

        /// Screen units per field pixel (at most 1).
        public readonly float Scale;
        /// The field pixel at the centre of the screen.
        public readonly Vector2 CenterPx;
        readonly float screenMid;

        FieldFraming(float scale, Vector2 centerPx, float screenMid)
        {
            Scale = scale;
            CenterPx = centerPx;
            this.screenMid = screenMid;
        }

        public static FieldFraming For(float aspect)
        {
            float height = PxSpace.FieldWidth / Mathf.Max(0.01f, aspect);
            float room = height - HudTop - HudBottom;
            float scale = Mathf.Clamp(room / (SpanBottom - SpanTop), 0.1f, 1f);
            float mid = HudTop + room / 2f;
            float fieldMid = (SpanTop + SpanBottom) / 2f;
            return new FieldFraming(scale, new Vector2(PxSpace.FieldWidth / 2f, fieldMid + (height / 2f - mid) / scale), mid);
        }

        /// Screen y (units, down from the top) of field row `yPx`.
        public float FieldToScreenY(float yPx) => screenMid + (yPx - (SpanTop + SpanBottom) / 2f) * Scale;

        public float OrthoSize(float aspect) => PxSpace.FieldWidth / Mathf.Max(0.01f, aspect) / Scale / 2f * PxSpace.Scale;

        public Vector3 CameraPosition => new Vector3(CenterPx.x * PxSpace.Scale, -CenterPx.y * PxSpace.Scale, -10f);
    }

    /// Placeholder art generated at runtime, so nothing depends on imported assets yet.
    public static class SpriteFactory
    {
        static Sprite circle, square;
        static Texture2D white;

        public static Texture2D White
        {
            get
            {
                if (white != null) return white;
                white = new Texture2D(4, 4);
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                white.SetPixels32(px);
                white.Apply();
                return white;
            }
        }

        /// 1x1 world unit square.
        public static Sprite Square => square != null ? square
            : square = Sprite.Create(White, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);

        /// Circle 1 world unit across.
        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                float r = n / 2f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d) * 255));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            }
        }

        public static GameObject Make(string name, Sprite sprite, Color color, int order = 0)
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return go;
        }
    }
}

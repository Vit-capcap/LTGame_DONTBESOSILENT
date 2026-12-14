using UnityEngine;

namespace PressurePump.Player
{
    internal readonly struct ExitGateSafety
    {
        internal const float StandOff = 2f;
        private readonly Vector3 floor, right, up, forward;
        private readonly float halfWidth, depth, height;

        internal ExitGateSafety(Vector3 floor, Vector3 forward, Vector3 up, float width, float depth, float height)
        {
            this.floor = floor;
            this.forward = forward.normalized;
            this.up = up.normalized;
            right = Vector3.Cross(this.up, this.forward).normalized;
            halfWidth = width * .5f;
            this.depth = depth;
            this.height = height;
        }

        private Vector3 Coordinates(Vector3 point)
        {
            var delta = point - floor;
            return new Vector3(Vector3.Dot(delta, right), Vector3.Dot(delta, up), Vector3.Dot(delta, forward));
        }

        internal bool ContainsInterior(Vector3 point)
        {
            if (halfWidth <= 0f) return false;
            var p = Coordinates(point);
            return Mathf.Abs(p.x) <= halfWidth && p.z >= 0f && p.z <= depth && p.y >= -.8f && p.y <= height;
        }

        internal bool BlocksMonster(Vector3 start, Vector3 end, float radius)
        {
            if (halfWidth <= 0f) return false;
            var a = Coordinates(start);
            var b = Coordinates(end);
            var delta = b - a;
            float side = halfWidth + radius;
            float front = -StandOff - radius;
            float back = depth + radius;
            bool inside = Mathf.Abs(a.x) <= side && a.z >= front && a.z <= back && a.y >= -1f && a.y <= height;
            // A monster restored inside the buffer can step out towards the approach.
            if (inside && b.z < a.z) return false;
            float first = 0f, last = 1f;
            return Clip(a.x, delta.x, -side, side, ref first, ref last) &&
                Clip(a.y, delta.y, -1f, height, ref first, ref last) &&
                Clip(a.z, delta.z, front, back, ref first, ref last);
        }

        private static bool Clip(float start, float delta, float min, float max, ref float first, ref float last)
        {
            if (Mathf.Abs(delta) < .0001f) return start >= min && start <= max;
            float a = (min - start) / delta, b = (max - start) / delta;
            first = Mathf.Max(first, Mathf.Min(a, b));
            last = Mathf.Min(last, Mathf.Max(a, b));
            return first <= last;
        }
    }
}

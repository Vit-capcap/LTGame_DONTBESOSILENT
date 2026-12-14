using System;
using UnityEngine;

namespace PressurePump.MapOne
{
    internal sealed class Map001PlatformPursuit
    {
        private enum Phase { Approach, Toe, Rise, StepOn, Search, StepOff, Drop, Return }

        private const float MaxRise = 2.2f;
        private const float MinRise = .12f;
        private const float EdgeClearance = .85f;
        private const float Inset = .55f;
        private const float ClimbSpeed = 2.7f;
        private static readonly Vector2[] Edges = { Vector2.left, Vector2.right, Vector2.down, Vector2.up };

        private Phase phase;
        private readonly BoxCollider surface;
        private readonly Vector3 entryLocal, outsideLocal;
        private readonly Vector3 lipLocal;
        private readonly Vector3 searchLocal;
        private readonly Func<Vector3, Vector3> ground;
        private float leaveAt;

        private Map001PlatformPursuit(BoxCollider surface, Vector3 entry, Vector3 outside, Vector3 lip,
            Vector3 source, Func<Vector3, Vector3> ground)
        {
            this.surface = surface;
            Transform frame = surface.transform;
            entryLocal = frame.InverseTransformPoint(entry);
            outsideLocal = frame.InverseTransformPoint(outside);
            lipLocal = frame.InverseTransformPoint(lip);
            searchLocal = frame.InverseTransformPoint(source);
            this.ground = ground;
        }

        internal bool Valid => surface != null && surface.enabled && surface.gameObject.activeInHierarchy;
        internal bool Approaching => phase == Phase.Approach;
        internal bool OnTop => phase == Phase.Search;
        internal Vector3 Entry => ground(surface.transform.TransformPoint(entryLocal));
        private Vector3 Toe => ground(surface.transform.TransformPoint(outsideLocal));

        internal static Map001PlatformPursuit Find(Vector3 from, Vector3 source, int layers,
            Func<Vector3, Vector3> ground, Func<Vector3, Vector3, bool> canTravel,
            Func<Vector3, Vector3, bool> clear, Func<Collider, bool> allowSurface)
        {
            BoxCollider box = null;
            RaycastHit topHit = default;
            float topDistance = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(source + Vector3.up * .32f, Vector3.down,
                .72f, layers, QueryTriggerInteraction.Ignore))
            {
                if (!(hit.collider is BoxCollider support) || hit.normal.y < .85f ||
                    Mathf.Abs(hit.point.y - source.y) > .28f || !allowSurface(support) ||
                    support.transform.up.y < .98f || hit.distance >= topDistance) continue;
                box = support;
                topHit = hit;
                topDistance = hit.distance;
            }
            if (box == null) return null;

            Transform frame = box.transform;
            Vector3 center = box.center;
            Vector3 half = box.size * .5f;
            Vector3 local = frame.InverseTransformPoint(topHit.point);
            Vector3 top = topHit.point + Vector3.up * .04f;
            Map001PlatformPursuit best = null;
            float bestScore = float.PositiveInfinity;
            foreach (Vector2 edge in Edges)
            {
                bool alongX = edge.x != 0f;
                Vector3 axis = alongX ? frame.right * edge.x : frame.forward * edge.y;
                float xWidth = frame.TransformVector(Vector3.right * box.size.x).magnitude;
                float zWidth = frame.TransformVector(Vector3.forward * box.size.z).magnitude;
                float narrow = Mathf.Min(xWidth, zWidth);
                if (narrow < .5f) continue;
                float inset = Mathf.Min(Inset, narrow / 3f);
                float padX = inset * box.size.x / xWidth;
                float padZ = inset * box.size.z / zWidth;
                Vector3 rimLocal = local;
                rimLocal.x = Mathf.Clamp(rimLocal.x, center.x - half.x + padX, center.x + half.x - padX);
                rimLocal.z = Mathf.Clamp(rimLocal.z, center.z - half.z + padZ, center.z + half.z - padZ);
                if (alongX) rimLocal.x = center.x + edge.x * half.x;
                else rimLocal.z = center.z + edge.y * half.z;
                Vector3 rim = frame.TransformPoint(rimLocal);
                Vector3 outside = rim + axis * EdgeClearance;
                Vector3 toe = ground(outside);
                float rise = top.y - toe.y;
                if (rise < MinRise || rise > MaxRise) continue;

                Vector3 lip = rim - axis * inset + Vector3.up * .04f;
                Vector3 highOutside = new Vector3(outside.x, lip.y, outside.z);
                if (!clear(toe, highOutside) || !clear(highOutside, lip) || !clear(lip, top))
                    continue;

                // The ground planner reserves a circle around each rectangular block.
                // Join that route outside the circle, then use the real colliders up to the edge.
                float extra = 1.5f * Mathf.Sqrt(xWidth * xWidth + zWidth * zWidth) + 1f;
                for (float offset = 0f; offset <= extra; offset += .5f)
                {
                    Vector3 candidate = outside + axis * offset;
                    Vector3 entry = ground(candidate);
                    if (Vector3.ProjectOnPlane(entry - candidate, Vector3.up).sqrMagnitude > .04f)
                        break;
                    if (!canTravel(entry, entry) || !clear(entry, toe)) continue;

                    bool direct = canTravel(from, entry);
                    float score = (entry - from).sqrMagnitude + (direct ? 0f : 64f);
                    if (score < bestScore)
                    {
                        best = new Map001PlatformPursuit(box, entry, outside, lip, top, ground);
                        bestScore = score;
                    }
                    break;
                }
            }
            return best;
        }

        internal void StartClimbing() => phase = Phase.Toe;

        internal bool IsOnSurface(Vector3 position)
        {
            return surface.Raycast(new Ray(position + Vector3.up * .32f, Vector3.down), out var hit, .72f) &&
                Mathf.Abs(hit.point.y - position.y) <= .28f;
        }

        internal bool Advance(Transform actor, float now, float walkingSpeed, Vector3? target,
            Func<Vector3, Vector3, bool> clear, out bool moving)
        {
            Vector3 current = actor.position;
            Vector3 highOutside = surface.transform.TransformPoint(outsideLocal);
            highOutside.y = surface.transform.TransformPoint(lipLocal).y;
            Vector3 lip = surface.transform.TransformPoint(lipLocal);
            Vector3 goal;
            float speed = ClimbSpeed;
            switch (phase)
            {
                case Phase.Toe:
                    goal = Toe;
                    speed = walkingSpeed;
                    break;
                case Phase.Rise:
                    goal = highOutside;
                    break;
                case Phase.StepOn:
                    goal = lip;
                    break;
                case Phase.Search:
                    goal = target ?? surface.transform.TransformPoint(searchLocal);
                    goal.y = lip.y;
                    speed = walkingSpeed;
                    if (target.HasValue) leaveAt = 0f;
                    break;
                case Phase.StepOff:
                    goal = highOutside;
                    break;
                case Phase.Drop:
                    goal = Toe;
                    break;
                case Phase.Return:
                    goal = Entry;
                    speed = walkingSpeed;
                    break;
                default:
                    moving = false;
                    return true;
            }

            Vector3 next = Vector3.MoveTowards(current, goal, speed * Time.deltaTime);
            moving = (next - current).sqrMagnitude > .000001f;
            if (moving)
            {
                if (!clear(current, next))
                {
                    moving = false;
                    if (phase == Phase.StepOn) phase = Phase.Drop;
                    else if (phase == Phase.Search) phase = Phase.StepOff;
                    else return false;
                    return true;
                }

                Vector3 direction = Vector3.ProjectOnPlane(goal - current, Vector3.up);
                if (direction.sqrMagnitude > .001f)
                    actor.rotation = Quaternion.Slerp(actor.rotation, Quaternion.LookRotation(direction), Time.deltaTime * 11f);
                actor.position = next;
            }

            if ((next - goal).sqrMagnitude > .0001f) return true;
            switch (phase)
            {
                case Phase.Toe: phase = Phase.Rise; break;
                case Phase.Rise: phase = Phase.StepOn; break;
                case Phase.StepOn: phase = Phase.Search; break;
                case Phase.Search:
                    if (target.HasValue) break;
                    if (leaveAt == 0f) leaveAt = now + 1.5f;
                    else if (now >= leaveAt) phase = Phase.StepOff;
                    break;
                case Phase.StepOff: phase = Phase.Drop; break;
                case Phase.Drop: phase = Phase.Return; break;
                case Phase.Return: return false;
            }
            return true;
        }
    }
}

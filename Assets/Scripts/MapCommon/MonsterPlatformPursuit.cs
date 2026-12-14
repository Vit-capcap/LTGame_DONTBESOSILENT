using System;
using UnityEngine;

namespace PressurePump.Rooms
{
    internal sealed class MonsterPlatformPursuit
    {
        private enum Phase { Approach, Rise, StepOn, Search, StepOff, Drop }

        private const float MaxRise = 2.2f;
        private const float MinRise = .15f;
        private const float EdgeClearance = .85f;
        private const float Inset = .55f;
        private const float ClimbSpeed = 2.7f;
        private static readonly Vector2[] Edges = { Vector2.left, Vector2.right, Vector2.down, Vector2.up };

        private Phase phase;
        private readonly BoxCollider surface;
        private readonly Vector3 outsideLocal;
        private readonly Vector3 lipLocal;
        private readonly Vector3 searchLocal;
        private readonly Func<Vector3, Vector3> ground;
        private float leaveAt;

        private MonsterPlatformPursuit(BoxCollider surface, Vector3 outside, Vector3 lip,
            Vector3 source, Func<Vector3, Vector3> ground)
        {
            this.surface = surface;
            Transform frame = surface.transform;
            outsideLocal = frame.InverseTransformPoint(outside);
            lipLocal = frame.InverseTransformPoint(lip);
            searchLocal = frame.InverseTransformPoint(source);
            this.ground = ground;
        }

        internal bool Valid => surface != null && surface.enabled && surface.gameObject.activeInHierarchy;
        internal bool Approaching => phase == Phase.Approach;
        internal bool OnTop => phase == Phase.Search;
        internal Vector3 Entry => ground(surface.transform.TransformPoint(outsideLocal));

        internal static MonsterPlatformPursuit Find(Vector3 from, Vector3 source, int layers,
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
            MonsterPlatformPursuit best = null;
            float bestScore = float.PositiveInfinity;
            foreach (Vector2 edge in Edges)
            {
                bool alongX = edge.x != 0f;
                Vector3 axis = alongX ? frame.right * edge.x : frame.forward * edge.y;
                float xWidth = frame.TransformVector(Vector3.right * box.size.x).magnitude;
                float zWidth = frame.TransformVector(Vector3.forward * box.size.z).magnitude;
                if (Mathf.Min(xWidth, zWidth) < Inset * 2f) continue;
                float padX = Inset * box.size.x / xWidth;
                float padZ = Inset * box.size.z / zWidth;
                Vector3 rimLocal = local;
                rimLocal.x = Mathf.Clamp(rimLocal.x, center.x - half.x + padX, center.x + half.x - padX);
                rimLocal.z = Mathf.Clamp(rimLocal.z, center.z - half.z + padZ, center.z + half.z - padZ);
                if (alongX) rimLocal.x = center.x + edge.x * half.x;
                else rimLocal.z = center.z + edge.y * half.z;
                Vector3 rim = frame.TransformPoint(rimLocal);
                Vector3 outside = rim + axis * EdgeClearance;
                Vector3 entry = ground(outside);
                float rise = top.y - entry.y;
                if (rise < MinRise || rise > MaxRise || !canTravel(entry, entry)) continue;

                Vector3 lip = rim - axis * Inset + Vector3.up * .04f;
                Vector3 highOutside = new Vector3(outside.x, lip.y, outside.z);
                if (!clear(entry, highOutside) || !clear(highOutside, lip) || !clear(lip, top))
                    continue;
                bool direct = canTravel(from, entry);
                float score = (entry - from).sqrMagnitude + (direct ? 0f : 64f);
                if (score >= bestScore) continue;
                best = new MonsterPlatformPursuit(box, outside, lip, top, ground);
                bestScore = score;
            }
            return best;
        }

        internal void StartClimbing() => phase = Phase.Rise;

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
                    goal = Entry;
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
                case Phase.Rise: phase = Phase.StepOn; break;
                case Phase.StepOn: phase = Phase.Search; break;
                case Phase.Search:
                    if (target.HasValue) break;
                    if (leaveAt == 0f) leaveAt = now + 1.5f;
                    else if (now >= leaveAt) phase = Phase.StepOff;
                    break;
                case Phase.StepOff: phase = Phase.Drop; break;
                case Phase.Drop: return false;
            }
            return true;
        }
    }
}

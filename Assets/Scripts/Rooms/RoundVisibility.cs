using UnityEngine;

namespace PressurePump.Rooms
{
    internal static class RoundVisibility
    {
        internal static bool ClearView(Vector3 origin, Vector3 point, Transform actors, RaycastHit[] hits)
        {
            Vector3 delta = point - origin;
            if (delta.sqrMagnitude < .0001f) return true;
            Vector3 direction = delta.normalized;
            float distance = delta.magnitude;
            int count = Physics.RaycastNonAlloc(origin, direction, hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                foreach (var hit in Physics.RaycastAll(origin, direction, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (Blocks(hit.collider)) return false;
                return true;
            }
            for (int index = 0; index < count; index++)
                if (Blocks(hits[index].collider)) return false;
            return true;

            bool Blocks(Collider collider) => collider != null && !collider.transform.IsChildOf(actors);
        }
    }
}

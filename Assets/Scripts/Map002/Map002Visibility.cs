using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class Map002Visibility : MonoBehaviour
{
    [SerializeField, Min(1f)] private float sightRange = 72f;
    [SerializeField, Range(10f, 180f)] private float fieldOfView = 108f;
    [SerializeField, Range(0.1f, 1f)] private float darkRangeMultiplier = 0.68f;
    [SerializeField, Range(1f, 2f)] private float litRangeMultiplier = 1.38f;

    private readonly RaycastHit[] rayHits = new RaycastHit[24];
    private HashSet<Collider> blockers;
    private MapSpotlights lights;
    private Transform playerEye;

    internal void Bind(HashSet<Collider> colliders, MapSpotlights lightField)
    {
        blockers = colliders;
        lights = lightField;
    }

    public void SetPlayerEye(Transform eye) => playerEye = eye;

    public float ExposureAt(Vector3 position) => lights == null ? 0f : lights.Influence(position);

    internal float RoundSightRange => sightRange;
    internal float RoundFieldOfView => fieldOfView;
    internal float RoundRangeMultiplier(float exposure) =>
        Mathf.Lerp(darkRangeMultiplier,litRangeMultiplier,Mathf.Clamp01(exposure));

    public bool CanSeePlayer(Transform observer)
    {
        return observer != null && playerEye != null &&
            CanSee(observer.position, observer.forward, playerEye.position);
    }

    public bool CanSee(Vector3 eye, Vector3 facing, Vector3 target)
    {
        if (blockers == null || facing.sqrMagnitude <= 0.0001f)
            return false;

        Vector3 offset = target - eye;
        float distance = offset.magnitude;
        float range = sightRange * Mathf.Lerp(darkRangeMultiplier, litRangeMultiplier, ExposureAt(target));
        if (distance > range)
            return false;
        if (distance < 0.001f)
            return true;

        Vector3 direction = offset / distance;
        if (Vector3.Dot(facing.normalized, direction) < Mathf.Cos(fieldOfView * 0.5f * Mathf.Deg2Rad))
            return false;

        int count = Physics.RaycastNonAlloc(eye, direction, rayHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == rayHits.Length)
        {
            var all = Physics.RaycastAll(eye, direction, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return !HitsCover(all, all.Length);
        }

        return !HitsCover(rayHits, count);
    }

    private bool HitsCover(RaycastHit[] hits, int count)
    {
        for (int i = 0; i < count; i++)
            if (blockers.Contains(hits[i].collider))
                return true;
        return false;
    }
}

using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class Map003DroppedItemCollision : MonoBehaviour
{
    private readonly List<CharacterController> leaving = new List<CharacterController>();
    private BoxCollider solid;

    private void OnEnable()
    {
        solid = GetComponent<BoxCollider>();
        if (!Application.isPlaying) return;

        // A network drop can materialize at the owner's feet. Let overlapping players step clear.
        Vector3 center = transform.TransformPoint(solid.center);
        Vector3 scale = transform.lossyScale;
        Vector3 half = Vector3.Scale(solid.size * .5f,
            new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        foreach (var collider in Physics.OverlapBox(center, half, transform.rotation,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!(collider is CharacterController player) || !Overlaps(player)) continue;
            Physics.IgnoreCollision(solid, player, true);
            leaving.Add(player);
        }
    }

    private void LateUpdate()
    {
        for (int i = leaving.Count - 1; i >= 0; i--)
        {
            var player = leaving[i];
            if (player != null && player.enabled && player.gameObject.activeInHierarchy && Overlaps(player)) continue;
            Restore(player);
            leaving.RemoveAt(i);
        }
    }

    private bool Overlaps(CharacterController player) =>
        Physics.ComputePenetration(solid, transform.position, transform.rotation,
            player, player.transform.position, player.transform.rotation, out _, out _);

    private void OnDisable()
    {
        foreach (var player in leaving) Restore(player);
        leaving.Clear();
    }

    private void Restore(CharacterController player)
    {
        if (solid != null && solid.gameObject.activeInHierarchy &&
            player != null && player.gameObject.activeInHierarchy)
            Physics.IgnoreCollision(solid, player, false);
    }
}

using System.Linq;
using PressurePump.Items;
using PressurePump.Rooms;
using UnityEngine;

[DisallowMultipleComponent]
internal sealed class Map003PickupLabel : MonoBehaviour
{
    private static readonly Color MissionColor = new Color(1f, .76f, .4f);
    private Map003 map;
    private TextMesh text;
    private Renderer label;
    private string itemKind;
    private float viewDistance;
    private Color defaultColor;
    private readonly RaycastHit[] blockers = new RaycastHit[16];

    internal void Bind(Map003 owner, string kind, float range, Color color)
    {
        map = owner;
        itemKind = kind;
        viewDistance = Mathf.Clamp(range, 0f, SharedMapItems.PickupLabelDistance);
        defaultColor = color;
        text = GetComponent<TextMesh>();
        label = GetComponent<Renderer>();
        label.enabled = false;
    }

    private void LateUpdate()
    {
        if (label == null) return;

        Camera view = map != null ? map.MapView : null;
        Vector3 position = transform.position;
        if (view == null || viewDistance <= 0f ||
            (view.transform.position - position).sqrMagnitude > viewDistance * viewDistance)
        {
            label.enabled = false;
            return;
        }

        Vector3 eye = view.transform.position;
        Vector3 offset = position - eye;
        label.enabled = ClearView(view, offset);
        if (!label.enabled) return;
        if (offset.sqrMagnitude > .01f)
            transform.rotation = Quaternion.LookRotation(offset, view.transform.up);
        text.color = Map003Items.IsMission(itemKind) && IsCurrentMission() ? MissionColor : defaultColor;
    }

    private bool IsCurrentMission()
    {
        if (RoomFlow.IsPlaying && RoomFlow.State?.map == "Map003")
        {
            var player = RoomFlow.State.players?.FirstOrDefault(member => member != null && RoomFlow.IsMe(member.id));
            string id = player?.mission?.FirstOrDefault(value => !string.IsNullOrEmpty(value));
            return player != null && !player.dead && !player.exited && SharedMapItems.Same(id, itemKind);
        }

        var local = map.Players.FirstOrDefault(player => player != null);
        return SharedMapItems.Same(map.ItemSettings.SoloMissionKind(local), itemKind);
    }

    private bool ClearView(Camera view, Vector3 offset)
    {
        float distance = offset.magnitude;
        if (distance <= .01f) return true;
        int count = Physics.RaycastNonAlloc(view.transform.position, offset / distance, blockers, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        var player = view.GetComponentInParent<CharacterController>();
        for (int i = 0; i < count; i++)
        {
            var hit = blockers[i].collider;
            if (hit == null || hit.transform.IsChildOf(transform.parent)) continue;
            if (player != null && hit.transform.IsChildOf(player.transform)) continue;
            return false;
        }
        return count < blockers.Length;
    }
}

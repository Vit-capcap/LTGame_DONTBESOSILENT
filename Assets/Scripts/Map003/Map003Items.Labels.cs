using PressurePump.Items;
using PressurePump.Rooms;
using UnityEngine;

public partial class Map003Items
{
    [Header("Hiển thị vật phẩm trên sàn")]
    [SerializeField, Range(0f, SharedMapItems.PickupLabelDistance)]
    private float pickupLabelRange = SharedMapItems.PickupLabelDistance;
    [SerializeField] private Color pickupLabelColor = new Color(.75f, 1f, .87f);

    internal Transform CreateWorldPickup(RoomItem item, Transform parent, Vector3 position, Map003 owner) =>
        CreateGroundPickup(item, parent, position, owner, preview: false);

    private Transform CreateGroundPickup(RoomItem item, Transform parent, Vector3 floor, Map003 owner, bool preview)
    {
        var entry = Find(item.kind, item.keyIndex);
        string name = item.chest ? $"Rương {item.keyIndex:00}" : ItemName(item.kind, item.keyIndex);

        var anchor = new GameObject(name).transform;
        anchor.SetParent(parent, false);
        anchor.position = floor + Vector3.up * owner.PickupLift(floor);

        var geometry = new GameObject("Mô hình vật phẩm").transform;
        geometry.SetParent(anchor, false);
        var definition = Definition(item.kind, item.keyIndex);
        if (definition?.overrideHeight == true)
            geometry.localPosition = Vector3.up * Mathf.Max(-.44f, definition.heightOffset);

        float scale = Mathf.Max(.05f, entry?.size ?? 1f);
        var prefab = item.chest ? SharedMapItems.Chest(null) : entry?.prefab;
        var material = item.chest ? null : entry?.materialOverride;
        Color? tint = !item.chest && entry?.tintPrefab == true ? entry.color : (Color?)null;
        bool prefabCreated = SharedMapItems.TryCreatePickup(prefab, geometry, Vector3.up, scale, material, tint);
        bool hasPrefab = prefabCreated && HasVisiblePickupMesh(geometry.gameObject) &&
            TryVisualBounds(geometry, out var modelBounds) && modelBounds.size.sqrMagnitude >= .0004f;

        if (hasPrefab)
        {
            // TryCreatePickup places the model bottom 20 cm below its parent.
            geometry.position += Vector3.up * .20f;
            foreach (var source in geometry.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
        }
        else
        {
            if (prefabCreated)
            {
                var invalidModel = geometry.GetChild(0).gameObject;
                invalidModel.SetActive(false);
                RemoveUnusedDecoration(invalidModel);
            }
            CreateGroundFallback(item, entry, geometry, scale);
        }

        AddPickupLabel(item, name, anchor, owner, preview);
        if (owner.MapView != null)
        {
            int visibleLayers = owner.MapView.cullingMask;
            int pickupLayer = parent.gameObject.layer;
            if ((visibleLayers & (1 << pickupLayer)) == 0)
            {
                for (int layer = 0; layer < 32; layer++)
                {
                    if ((visibleLayers & (1 << layer)) == 0) continue;
                    pickupLayer = layer;
                    break;
                }
            }
            foreach (var renderer in anchor.GetComponentsInChildren<Renderer>(true))
                if ((visibleLayers & (1 << renderer.gameObject.layer)) == 0)
                    renderer.gameObject.layer = pickupLayer;
        }
        return anchor;
    }

    private void CreateGroundFallback(RoomItem item, RoundContent.Item entry, Transform parent, float scale)
    {
        Color color = entry?.color ?? Color.white;
        color.a = 1f;
        if (!item.chest && (item.kind == "key" || item.kind == "coin"))
        {
            AddBuiltIn();
            return;
        }
        if (!item.chest && entry?.icon != null)
        {
            var icon = new GameObject("Biểu tượng vật phẩm", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            icon.transform.SetParent(parent, false);
            icon.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float width = Mathf.Max(.01f, Mathf.Max(entry.icon.bounds.size.x, entry.icon.bounds.size.y));
            icon.transform.localScale = Vector3.one * (.52f * scale / width);
            icon.sprite = entry.icon;
            return;
        }
        if (!item.chest && item.kind == "flashlight")
        {
            AddBuiltIn();
            return;
        }
        var box = Primitive(PrimitiveType.Cube, parent, item.chest ? "Rương" : "Hộp vật phẩm", "Support");
        var size = (item.chest ? new Vector3(.8f, .46f, .62f) : new Vector3(.44f, .24f, .32f)) * scale;
        box.transform.localScale = size;
        box.transform.localPosition = Vector3.up * (size.y * .5f);
        SetTint(box, color);
        DisablePhysics(box);

        void AddBuiltIn()
        {
            var model = CreateDefaultItem(item.kind, parent.parent.name, parent, color, scale * .45f);
            if (entry?.materialOverride != null)
            {
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterial = entry.materialOverride;
            }
            if (TryVisualBounds(model, out var bounds))
                model.position += parent.position - bounds.center + Vector3.up * bounds.extents.y;
            DisablePhysics(model.gameObject);
        }
    }

    private void AddPickupLabel(RoomItem item, string name, Transform anchor, Map003 owner, bool preview)
    {
        var label = new GameObject("Tên vật phẩm", typeof(TextMesh)).GetComponent<TextMesh>();
        label.transform.SetParent(anchor, false);
        label.transform.localPosition = Vector3.up * .72f;
        label.text = name;
        label.characterSize = preview ? .09f : .03f;
        label.fontSize = 52;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = pickupLabelColor;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null)
        {
            label.font = font;
            label.GetComponent<Renderer>().sharedMaterial = font.material;
        }

        if (preview)
            label.transform.rotation = owner.BuiltGeometry.rotation * Quaternion.Euler(90f, 0f, 0f);
        else
            label.gameObject.AddComponent<Map003PickupLabel>().Bind(owner, item.kind, pickupLabelRange, pickupLabelColor);
    }
}

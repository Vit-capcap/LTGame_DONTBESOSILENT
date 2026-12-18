using PressurePump.Player;
using PressurePump.Rooms;
using UnityEngine;

namespace PressurePump.MapTwo
{
    // Adapter giữ GUID của component và cách tạo mô hình riêng của map.
    public sealed class Map002HeldView : SharedHeldItemView
    {
        internal void Show(Map002Stage stage, RoomItem item)
        {
            ShowVisual(stage != null ? item?.id : null, item?.chest == true ? 1 : 0, (stage, item), static (display, data) =>
            {
                var model = Map002Stage.Group(display, "Mô hình trên tay");
                data.stage.Items.CreatePickupVisual(data.stage, model, data.item);
                foreach (var marker in model.GetComponentsInChildren<SpriteRenderer>())
                    marker.transform.localRotation = Quaternion.identity;
                foreach (var label in model.GetComponentsInChildren<TextMesh>())
                    label.transform.localRotation = Quaternion.identity;
                return model;
            });
        }
    }
}

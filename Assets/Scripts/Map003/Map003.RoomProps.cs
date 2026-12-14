using System.Collections.Generic;
using UnityEngine;

public partial class Map003
{
    private readonly HashSet<Map003RoomPropLighting> roomProps = new HashSet<Map003RoomPropLighting>();
    private float nextRoomPropRefresh;

    internal void RegisterRoomProp(Map003RoomPropLighting prop)
    {
        roomProps.Add(prop);
        RefreshRoomProp(prop, true);
    }

    internal void UnregisterRoomProp(Map003RoomPropLighting prop) => roomProps.Remove(prop);

    private void RefreshRoomProps(bool force = false)
    {
        if (!force && Time.unscaledTime < nextRoomPropRefresh) return;
        nextRoomPropRefresh = Time.unscaledTime + .08f;
        foreach (var prop in roomProps)
            if (prop != null && prop.isActiveAndEnabled) RefreshRoomProp(prop, force);
    }

    private void RefreshRoomProp(Map003RoomPropLighting prop, bool force)
    {
        bool inRoom = prop.FixedRoom;
        if (!inRoom && rooms != null)
            foreach (var room in rooms)
                if (room != null && room.Contains(prop.transform.position))
                {
                    inRoom = true;
                    break;
                }

        var lamp = Application.isPlaying && playerLamp != null && playerLamp.isActiveAndEnabled && playerLamp.intensity > 0f
            ? playerLamp : null;
        float blend = Mathf.Approximately(darkRoomPropBlend, .97f) ? 1f : darkRoomPropBlend;
        prop.Refresh(inRoom, inRoom ? blend : 0f, DarkRoomColor, darkRoomPropBrightness, lamp, force);
    }
}

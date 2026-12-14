using System;
using PressurePump.Rooms;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003ItemTask : MonoBehaviour
{
    [HideInInspector]
    public RoundContent.Item[] items = Array.Empty<RoundContent.Item>();
    [HideInInspector] public Map003Items.PickupMarker[] markers = Array.Empty<Map003Items.PickupMarker>();
}

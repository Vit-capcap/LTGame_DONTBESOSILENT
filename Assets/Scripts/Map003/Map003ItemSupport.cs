using System;
using PressurePump.Rooms;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003ItemSupport : MonoBehaviour
{
    public bool inDarkRooms = true;
    public bool inCorridors = true;
    [SerializeField, HideInInspector] private bool showStarterSet;
    [HideInInspector]
    public RoundContent.Item[] items = Array.Empty<RoundContent.Item>();
    public Map003Items.PickupMarker[] markers = Array.Empty<Map003Items.PickupMarker>();
}

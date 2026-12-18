using PressurePump.Player;
using UnityEngine;

namespace PressurePump.MapTwo
{
    [AddComponentMenu("Pressure Pump/Map 002 Action Audio")]
    public sealed class Map002ActionAudio : PlayerActionAudio
    {
        [SerializeField, HideInInspector] private float maxDistance = 32f;
        protected override float AudibleDistance => maxDistance;
    }
}

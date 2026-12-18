using PressurePump.Player;
using UnityEngine;

namespace PressurePump.MapOne
{
    [AddComponentMenu("Pressure Pump/Map 001 Action Audio")]
    public sealed class Map001ActionAudio : PlayerActionAudio
    {
        protected override bool UseVolumeScale => false;
    }
}

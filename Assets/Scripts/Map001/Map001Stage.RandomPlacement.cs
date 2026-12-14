using PressurePump.Rooms;
using UnityEngine;

namespace PressurePump.MapOne
{
    public sealed partial class Map001Stage
    {
        internal System.Random PlacementRandom(int salt)
        {
            int seed = previewSeed;
            if (Application.isPlaying)
            {
                var round = RoomFlow.State;
                if (round != null && round.map == "Map001" && round.phase == "playing")
                    seed = round.seed;
                else if (TryGetComponent<Map001Rules>(out var rules))
                    seed = rules.soloSeed;
            }
            return new System.Random(unchecked(seed * 397 ^ salt));
        }

        internal bool TryRandomObstacle(System.Random random, float radius, float edgeGap, float gap,
            float reservedGap, out Vector2 point)
        {
            float bound = worldSize * .5f - Mathf.Max(0f, radius) - Mathf.Max(0f, edgeGap);
            if (bound > 0f)
            {
                const int samples = 96;
                for (int i = 0; i < samples; i++)
                {
                    var candidate = new Vector2(
                        (float)(random.NextDouble() * 2 - 1) * bound,
                        (float)(random.NextDouble() * 2 - 1) * bound);
                    if (NearReserved(candidate, radius + reservedGap) || !ClearPoint(candidate, radius + gap))
                        continue;
                    point = candidate;
                    return true;
                }
            }

            point = default;
            return false;
        }
    }
}

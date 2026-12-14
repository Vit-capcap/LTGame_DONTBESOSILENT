using System;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Rooms;
using UnityEngine;

public partial class Map003
{
    private void EnsureRoster()
    {
        var legacy = GetComponent<MapMonsterRoster>();
        var legacyHunt = GetComponent<Map003Hunt>();
        EnsureSystem<Map003Monster>(settings =>
        {
            if (legacy != null)
            {
                settings.occupiedRooms = legacy.darkRoomsWithMonsters;
                settings.monstersPerRoom = legacy.monstersPerRoom;
                settings.sightBlockers = legacy.sightBlockers;
                settings.testWithoutLobby = legacy.testAiWithoutLobby;
            }
            var configuredTypes = legacy != null && legacy.useSceneRoster ? legacy.species : null;
            if (configuredTypes == null)
            {
                var content = RoundContent.Load();
                var anchor = GetComponent<RoundMapAnchors>();
                var entries = anchor != null && anchor.monstersOverride?.Length > 0
                    ? anchor.monstersOverride : content?.FindLevel("Map003")?.creatures;
                configuredTypes = entries?.Where(spec => spec != null)
                    .Select(spec => MapMonsterRoster.FromLegacy(spec, "Map003", content?.watchDistance ?? 100f)).ToArray();
                if (configuredTypes == null || configuredTypes.Length == 0)
                    configuredTypes = new[] { MapMonsterRoster.DefaultFor("Map003") };
            }
            settings.variants = configuredTypes.Where(spec => spec != null).Select(Map003Monster.Variant.FromLegacy).ToArray();
            if (settings.variants.Length == 1 && settings.variants[0].maximum > 0) settings.variants[0].maximum = 24;
            if (legacyHunt != null)
            {
                settings.portrait = legacyHunt.portrait;
                settings.previewFrame = legacyHunt.previewFrame;
                settings.previewPose = legacyHunt.previewPose switch
                {
                    Map003Hunt.PreviewPose.Attack => Map003Monster.Pose.Attack,
                    Map003Hunt.PreviewPose.Walk or Map003Hunt.PreviewPose.Run => Map003Monster.Pose.Walk,
                    _ => Map003Monster.Pose.Idle
                };
            }
        });
        EnsureSystem<MapMonsterRoster>();
    }

    internal Map003Monster MonsterSettings => GetComponent<Map003Monster>();

    internal Map003Items ItemSettings => GetComponent<Map003Items>();

    internal RoomOrder BuildSharedPlan(int roundSeed)
    {
        if (!Ready || SharedExit == null || SharedSwitch == null)
            throw new InvalidOperationException("Map003 chưa dựng đủ mốc sinh, trạm bơm và điểm thoát.");

        Physics.SyncTransforms();
        return new RoomOrder
        {
            op="plan",
            spawns=SharedSpawnPositions(),
            exit=RoomFlow.Vec(SharedExit.position),
            switchPoint=RoomFlow.Vec(SharedSwitch.position),
            pumpSeconds=SharedPumpDuration, map003Seconds=RoundTimeLimit,
            items=ItemSettings.PlanItems(this,roundSeed).ToArray()
        };
    }

    private RoomVector[] SharedSpawnPositions()
    {
        const float spacing = .8f;
        var points = new List<Vector3>(4);
        foreach (var marker in spawnPoints)
            if (marker != null && points.All(other => (other - marker.position).sqrMagnitude >= spacing * spacing))
                points.Add(marker.position);
        if (points.Count == 4) return points.Select(RoomFlow.Vec).ToArray();

        // Replace overlapping custom markers with clear positions at the default starting area.
        points.Clear();
        Vector3 origin = Point(2, new Vector2Int(6, 15));
        for (float radius = 1f; radius <= 5f && points.Count < 4; radius += 1f)
        for (int i = 0; i < 8 && points.Count < 4; i++)
        {
            float angle = i * Mathf.PI * .25f;
            Vector3 probe = generatedRoot.TransformPoint(origin +
                new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
            if (!TryGetChaseGround(probe, out float y)) continue;
            Vector3 feet = new Vector3(probe.x, y + .07f, probe.z);
            if (points.Any(other => (other - feet).sqrMagnitude < spacing * spacing)) continue;
            if (Physics.CheckCapsule(feet + Vector3.up * .38f,
                feet + Vector3.up * Mathf.Max(.4f, Controls.StandHeight - .33f), .33f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            points.Add(feet);
        }
        if (points.Count < 4)
            throw new InvalidOperationException("Không tìm đủ 4 điểm sinh. Kiểm tra các mốc sinh và vật cản ở khu xuất phát.");

        return points.Select(RoomFlow.Vec).ToArray();
    }

}

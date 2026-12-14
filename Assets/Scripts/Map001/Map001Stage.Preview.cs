using System;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Rooms;
using UnityEngine;

namespace PressurePump.MapOne
{
    public sealed partial class Map001Stage
    {
        private const HideFlags PreviewFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        private readonly List<Material> previewItemMaterials = new List<Material>();

        internal static Transform PreviewGroup(Transform parent, string label)
        {
            var group = Group(parent, label);
            group.gameObject.hideFlags = PreviewFlags;
            return group;
        }

        internal static void RemovePreviewGroup(Transform parent, string label)
        {
            for (int index = parent.childCount - 1; index >= 0; index--)
            {
                var child = parent.GetChild(index);
                if (child.name == label && (child.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0)
                    DestroyGenerated(child.gameObject);
            }
        }

        private RoomOrder PreviewPlan()
        {
            if (!TryGetComponent<Map001Rules>(out var rules)) return null;
            try { return rules.Plan(this, previewSeed); }
            catch (InvalidOperationException error)
            {
                Debug.LogWarning(error.Message, this);
                return null;
            }
        }

        private void BuildMarkersPreview()
        {
            var plan = PreviewPlan();
            BuildItemPreview(plan);
            var actors = PreviewGroup(transform, "Generated Player - Monsters");
            var players = Group(actors, "Generated Players");
            var monsters = Group(actors, "Generated Monsters");
            BuildPlayerMarkers(players, plan);
            BuildMonsterMarkers(monsters, plan);
        }

        private void BuildPlayerMarkers(Transform seats, RoomOrder plan)
        {
            if (!showPreviewSpawns) return;
            var color = new Color(.40f, .91f, .82f);
            var material = Surface(color, color);
            for (int i = 0; i < 4; i++)
            {
                var marker = Group(seats, $"P{i + 1} · Điểm sinh");
                marker.position = plan != null ? Map001Rules.Vec(plan.spawns[i]) : Spawn(i);
                float elevation = Wet(marker.position) ? WaterLevel : 0f;
                Box("Dấu điểm sinh", marker, Vector3.up * (elevation + .03f),
                    new Vector3(2.3f, .08f, 2.3f), material, false);
                PreviewLabel(marker, $"P{i + 1}", color, elevation + 2.2f);
            }
        }

        private void BuildMonsterMarkers(Transform group, RoomOrder plan)
        {
            if (!showPreviewMonsters) return;
            var roster = GetComponent<MapMonsterRoster>();
            var points = PatrolCells().Where(MonsterOpen).Select(Point).ToArray();
            if (points.Length == 0) return;
            var spawns = plan != null ? plan.spawns.Select(Map001Rules.Vec).ToArray() :
                Enumerable.Range(0, 4).Select(Spawn).ToArray();
            var distant = points.Where(point => spawns.All(spawn => (point - spawn).sqrMagnitude > 400f)).ToArray();
            var types = MapMonsterRoster.Types(roster, new[] { MapMonsterRoster.DefaultFor("Map001") });
            if (roster == null || !roster.useSceneRoster) types[0].count = Mathf.Clamp(Monsters.monsterCount, 0, 24);
            var placements = MapMonsterRoster.Layout(types, previewSeed, points, null, roster, Monsters.monsterMarkers, distant);
            int i = 0;
            foreach (var monster in placements)
            {
                var marker = Group(group, $"Quái {++i:00}");
                marker.position = monster.position;
                if (roster != null && roster.useSceneRoster)
                    MonsterActor.Build(monster.type, marker, marker.position, true);
                else
                    Map001Hunt.CreateVisual(this, marker);
                PreviewLabel(marker, $"QUÁI {i:00}", new Color(.99f, .39f, .27f), 3.5f);
            }
        }

        public void RefreshItemPreview()
        {
            if (Application.isPlaying) return;
            if (built == null)
            {
                Build(true);
                return;
            }
            Physics.SyncTransforms();
            BuildItemPreview(PreviewPlan());
        }

        private void BuildItemPreview(RoomOrder plan)
        {
            ClearItemPreview();
            var group = PreviewGroup(transform, "Generated Item");
            var keys = Group(group, "Generated Item Keys");
            var supports = Group(group, "Generated Item Supports");
            var tasks = Group(group, "Generated Item Tasks");
            if (!showPreviewItems || plan == null) return;

            int start = materials.Count;
            foreach (var item in plan.items)
            {
                string label = Map001Hud.Name(this, item);
                Transform category = item.kind == "key" ? keys :
                    Map001Rules.MissionKinds.Contains(item.kind) ? tasks : supports;
                var marker = Group(category, label);
                marker.position = Items.VisualPosition(this, item);
                Items.CreatePickupVisual(this, marker, item);
                PreviewLabel(marker, label, Get(item.kind)?.color ?? new Color(.82f, .71f, .32f), 1.45f);
            }
            for (int i = start; i < materials.Count; i++) previewItemMaterials.Add(materials[i]);
        }

        private void ClearItemPreview()
        {
            RemovePreviewGroup(transform, "Generated Item");
            foreach (var material in previewItemMaterials)
            {
                materials.Remove(material);
                DestroyGenerated(material);
            }
            previewItemMaterials.Clear();
        }

        private static void PreviewLabel(Transform node, string word, Color color, float y)
        {
            Text(node, Vector3.up * y, word, color, .10f);
            var overhead = Text(node, Vector3.up * (y + .5f), word, color, .16f);
            overhead.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
    }
}

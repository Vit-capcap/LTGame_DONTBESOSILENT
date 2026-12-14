using System;
using System.Collections.Generic;
using PressurePump.Hub;
using PressurePump.Player;
using PressurePump.Rooms;
using UnityEngine;

namespace PressurePump.MapTwo
{
    public sealed partial class Map002Stage
    {
        public enum MonsterPreviewPose { Idle, Walk, Run, Attack }

        [Header("Xem trước trong Scene")]
        public bool previewPlayers = true;
        public bool previewSupportItems = true;
        public bool previewMissionItems = true;
        public bool previewMonsters = true;
        public int previewSeed = 2002;
        public MonsterPreviewPose previewMonsterPose;
        public string[] previewOutfits = { "001", "002", "003", "004" };

        private readonly List<Material> previewPickupMaterials = new List<Material>();

        internal const string PlayersMonstersName = "Generated Players - Monsters";
        private const string PreviousPreviewName = "Xem trước Map002 · người chơi và quái";
        private const string LegacyPreviewName = "Xem trước Map002 · người chơi, vật phẩm và quái";

        public void BuildEditorPreview()
        {
            if (Application.isPlaying) return;
            ClearEditorPreview();
            var rules = PrepareEditorPreview();
            var plan = rules.Plan(this, previewSeed);
            BuildPickupPreview(plan);
            var root = transform.Find(PlayersMonstersName);
            if (previewPlayers)
            {
                var players = Group(root, "04 vị trí người chơi");
                var catalog = AnimationPlayerCharacters.ResolveCharacterCatalog(rules.characterCatalog);
                for (int i = 0; i < plan.spawns.Length; i++)
                {
                    var player = Group(players, $"Người chơi {i + 1}");
                    player.position = Map002Rules.Vec(plan.spawns[i]);
                    string outfit = previewOutfits != null && i < previewOutfits.Length
                        ? previewOutfits[i] : MainHubCharacterCatalog.DefaultId;
                    player.gameObject.AddComponent<Map002Avatar>().Build(this, catalog, outfit,
                        rules.fallbackPlayerPrefab, rules.outfitClips, rules.defaultClips, false, preview: true);
                    Text(player, Vector3.up * 2.15f, player.name, Color.white, .055f);
                }
            }
            if (previewMonsters)
                Monsters.BuildPreview(this, Group(root, "Quái vật"), plan, previewSeed, previewMonsterPose.ToString().ToLowerInvariant());
            MarkTemporary(root);
        }

        public void RefreshItemPreview()
        {
            if (Application.isPlaying) return;
            if (Layout != null) Layout.ResetPreview();
            cells = null;
            PlayerSolidMask = 0;
            BuildPickupPreview(PrepareEditorPreview().Plan(this, previewSeed));
        }

        private Map002Rules PrepareEditorPreview()
        {
            Layout = GetComponent<Map002Gameplay>();
            if (Layout == null || !Layout.Prepare(this, preview: true))
                throw new InvalidOperationException("Cần dựng địa hình Map002 trước khi tạo điểm xem trước.");

            var rules = GetComponent<Map002Rules>();
            if (rules == null || Objectives == null)
                throw new InvalidOperationException("Map002 thiếu Map002 Rules hoặc Map002 Objectives.");

            var items = Map002Hierarchy.ItemRoot(transform);
            GetComponent<global::Map002Decorations>()?.EnsureDecorationsHierarchy();
            Map002Hierarchy.DecorationGroup(items);
            var root = transform.Find(PlayersMonstersName);
            if (root == null)
            {
                root = Group(transform, PlayersMonstersName);
                MarkTemporary(root);
            }
            var geometry = Layout.Root;
            if (geometry.Find(Map002Objectives.GroupName) == null)
                Objectives.Build(this, geometry, preview: true);
            return rules;
        }

        private void BuildPickupPreview(RoomOrder plan)
        {
            var root = Map002Hierarchy.ItemRoot(transform);
            ClearPreviewPickups();
            Map002Hierarchy.CreatePickupGroups(root, preview: true);
            int firstMaterial = materials.Count;
            foreach (var item in plan.items)
            {
                bool task = Array.Exists(Map002Rules.MissionKinds, id => Map002Rules.Same(id,item.kind));
                bool key = Map002Rules.Same(item.kind,"key");
                if (task && !previewMissionItems || !task && !key && !previewSupportItems) continue;
                var parent = Map002Hierarchy.PickupGroup(root, item.kind, preview: true);
                string name = Map002Hud.Name(this, item);
                var pickup = Group(parent, name);
                pickup.position = Items.VisualPosition(this, item);
                Items.CreatePickupVisual(this, pickup, item);
                Color tint = task || key ? new Color(1,.8f,.46f) : Items.pickupLabelColor;
                Text(pickup, Vector3.up * 1.25f, name, tint, .065f);
                MarkTemporary(pickup);
            }
            for (int i = firstMaterial; i < materials.Count; i++) previewPickupMaterials.Add(materials[i]);
        }

        private static void MarkTemporary(Transform root)
        {
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
                node.gameObject.hideFlags |= HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        }

        private void ClearPreviewPickups()
        {
            var root = transform.Find(Map002Hierarchy.ItemName);
            if (root != null)
                foreach (string name in Map002Hierarchy.PickupNames)
                    ClearTemporary(root.Find(name));
            foreach (var material in previewPickupMaterials)
            {
                materials.Remove(material);
                if (material != null) DestroyImmediate(material);
            }
            previewPickupMaterials.Clear();
        }

        private static void ClearTemporary(Transform node)
        {
            if (node != null && (node.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0)
                DestroyImmediate(node.gameObject);
        }

        public void ClearEditorPreview()
        {
            if (Application.isPlaying) return;
            ClearPreviewPickups();
            ClearTemporary(transform.Find(PlayersMonstersName));
            ClearTemporary(transform.Find(PreviousPreviewName));
            ClearTemporary(transform.Find(LegacyPreviewName));
            var geometry = transform.Find("Generated Map002");
            if (geometry != null)
                ClearTemporary(geometry.Find(Map002Objectives.GroupName));
            GetComponent<Map002Hud>()?.ClearPreview();
            ReleaseMaterials();
            if (Layout != null) Layout.ResetPreview();
            if (Objectives != null) Objectives.ResetPreview();
            cells = null;
            PlayerSolidMask = 0;
        }
    }
}

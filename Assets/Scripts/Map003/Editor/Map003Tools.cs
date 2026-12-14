using System;
using System.Linq;
using PressurePump.Player;
using PressurePump.Items;
using UnityEditor.SceneManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Map003Tools
{
    private const string Menu = "Tools/Pressure Pump/Map003/";

    [MenuItem(Menu + "Xây dựng Map003", false, 10)]
    private static void Rebuild() => Run(map =>
    {
        Map003VisionInstaller.Install();
        map.BuildInScene();
        LinkCharacters(map);
        LinkMonsterAnimations(map);
    });

    [MenuItem(Menu + "Cập nhật Map003", false, 11)]
    private static void Refresh() => Run(UpdateMap);

    internal static void UpdateMap(Map003 map)
    {
        Map003VisionInstaller.Install();
        if (!map.EnsurePreviewGeometry()) return;
        LinkCharacters(map);
        LinkMonsterAnimations(map);
        RemoveLegacyHunt(map);
        map.RefreshRampShell();
        map.ShowScenePreview();
        map.ShowHudPreview();
        EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
    }

    internal static void LinkCharacters(Map003 map)
    {
        var owner = new SerializedObject(map);
        Link<PlayerVisionCharaters>(owner, "playerVision");
        Link<PlayerAudioCharaters>(owner, "playerAudio");
        EnsureRoomPalette();
        owner.ApplyModifiedProperties();
        if (!map.TryGetComponent<Map003Items>(out var items)) return;

        var catalogs = new SerializedObject(items);
        Link<ItemKeyCharaters>(catalogs, "keyCatalog");
        Link<ItemTaskCharaters>(catalogs, "taskCatalog");
        Link<ItemSupportCharaters>(catalogs, "supportCatalog");
        catalogs.ApplyModifiedProperties();

        static void Link<T>(SerializedObject settings, string field) where T : ScriptableObject
        {
            var reference = settings.FindProperty(field);
            if (reference == null || reference.objectReferenceValue != null) return;
            string asset = typeof(T).Name + ".asset";
            var source = AssetDatabase.LoadAssetAtPath<T>($"Assets/Characters/{asset}") ??
                AssetDatabase.LoadAssetAtPath<T>($"Assets/Characters/Resources/{asset}");
            if (source != null) reference.objectReferenceValue = source;
            else Debug.LogWarning($"Map003: không tìm thấy {asset}. Gán asset trong Inspector.", settings.targetObject);
        }
    }

    private static void EnsureRoomPalette()
    {
        if (Resources.Load<Map003DarkRoomVisionCharaters>(nameof(Map003DarkRoomVisionCharaters)) != null) return;
        const string characters = "Assets/Characters";
        const string resources = characters + "/Resources";
        const string path = resources + "/Map003DarkRoomVisionCharaters.asset";
        if (System.IO.File.Exists(path)) return;
        if (!AssetDatabase.IsValidFolder(characters)) AssetDatabase.CreateFolder("Assets", "Characters");
        if (!AssetDatabase.IsValidFolder(resources)) AssetDatabase.CreateFolder(characters, "Resources");
        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<Map003DarkRoomVisionCharaters>(), path);
    }

    [MenuItem(Menu + "Gán animation quái có sẵn", false, 28)]
    private static void Animations() => Run(LinkMonsterAnimations);

    internal static void LinkMonsterAnimations(Map003 map)
    {
        if (!map.TryGetComponent<Map003Monster>(out var settings) || settings.variants == null) return;
        Undo.RecordObject(settings, "Gán Idle, Walk, Attack cho Map003");
        foreach (var variant in settings.variants.Where(entry => entry?.prefab != null))
        {
            var prefab = variant.prefab;
            var animator = prefab.GetComponentInChildren<Animator>(true);
            if (variant.avatar == null && animator != null) variant.avatar = animator.avatar;
            var controller = variant.animatorController != null ? variant.animatorController : animator?.runtimeAnimatorController;
            var paths = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(renderer => renderer.sharedMesh != null)
                .Select(renderer => AssetDatabase.GetAssetPath(renderer.sharedMesh))
                .Append(AssetDatabase.GetAssetPath(prefab))
                .Where(path => !string.IsNullOrEmpty(path)).Distinct();
            var sources = paths.SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>()
                .Concat(AnimationUtility.GetAnimationClips(prefab) ?? Array.Empty<AnimationClip>())
                .Concat(controller?.animationClips ?? Array.Empty<AnimationClip>()).Distinct().ToArray();
            if (variant.idle == null)
                variant.idle = Map003Monster.FindClip(sources, Map003Monster.Pose.Idle, variant.avatar);
            if (variant.walk == null)
                variant.walk = Map003Monster.FindClip(sources, Map003Monster.Pose.Walk, variant.avatar);
            if (variant.attack == null)
                variant.attack = Map003Monster.FindClip(sources, Map003Monster.Pose.Attack, variant.avatar);
            if (variant.idle == null || variant.walk == null || variant.attack == null)
                Debug.LogWarning($"Map003 · {prefab.name}: thiếu clip Idle, Walk hoặc Attack. Gán clip trong Map003 Monster hoặc dùng công cụ tạo clip.", settings);
        }
        EditorUtility.SetDirty(settings);
    }

    private static void RemoveLegacyHunt(Map003 map)
    {
        if (!map.TryGetComponent<Map003Hunt>(out var oldHunt) ||
            !map.TryGetComponent<Map003Monster>(out var monster) ||
            monster.variants == null || !monster.variants.Any(variant => variant != null)) return;

        if (monster.portrait == null && oldHunt.portrait != null)
        {
            Undo.RecordObject(monster, "Giữ ảnh quái Map003");
            monster.portrait = oldHunt.portrait;
        }
        Undo.DestroyObjectImmediate(oldHunt);
    }

    [MenuItem(Menu + "Cập nhật Item", false, 12)]
    private static void Items() => Run(UpdateItems);

    internal static void UpdateItems(Map003 map)
    {
        if (!map.EnsurePreviewGeometry()) return;
        LinkCharacters(map);
        map.GetComponent<Map003Items>()?.ShowPickupPreview();
    }

    [MenuItem(Menu + "Cập nhật HUD", false, 25)]
    private static void Hud() => Run(UpdateHud);

    internal static void UpdateHud(Map003 map)
    {
        if (!map.EnsurePreviewGeometry()) return;
        map.ShowHudPreview();
        EditorApplication.ExecuteMenuItem("Window/General/Game");
    }

    [MenuItem(Menu + "Ẩn cửa sổ người chơi xem trước", false, 26)]
    private static void HideHud() => Run(map => map.ClearHudPreview());

    [MenuItem(Menu + "Hiển thị toàn bộ Map003", false, 40)]
    private static void AllFloors() => Run(map => map.ShowAllFloors(), true);

    [MenuItem(Menu + "Hiển thị tầng 1", false, 41)]
    private static void FloorOne() => Floor(0);

    [MenuItem(Menu + "Hiển thị tầng 2", false, 42)]
    private static void FloorTwo() => Floor(1);

    [MenuItem(Menu + "Hiển thị tầng 3", false, 43)]
    private static void FloorThree() => Floor(2);

    private static void Floor(int floor) => Run(map =>
    {
        map.ShowScenePreview();
        map.ShowPreviewFloor(floor);
    }, true);

    private static void Run(Action<Map003> action, bool scenePreview = false)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        var map = Selection.activeGameObject?.GetComponentInParent<Map003>();
        if (map == null || !map.gameObject.scene.IsValid())
        {
            map = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Map003>(true)).FirstOrDefault();
        }
        if (map == null)
        {
            EditorUtility.DisplayDialog("Map003", "Mở scene Map003 hoặc chọn GameObject có component Map003.", "Đóng");
            return;
        }

        Selection.activeGameObject = map.gameObject;
        if (scenePreview)
        {
            if (!map.EnsurePreviewGeometry()) return;
            EditorApplication.ExecuteMenuItem("Window/General/Scene");
        }
        action(map);
    }
}

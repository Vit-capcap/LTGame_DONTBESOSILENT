using System;
using System.Collections.Generic;
using System.IO;
using PressurePump.Player;
using UnityEditor;
using UnityEngine;

internal static class GameAudioRepairEditor
{
    private const string Menu = "Tools/Pressure Pump/Âm thanh/Áp dụng clip từ Assets Audio";
    private const string AssetName = "GameAudioCharaters";
    private const string CharactersFolder = "Assets/Characters";
    private const string AssetPath = GameAudioCatalogLink.SourcePath;
    private const string ClipFolder = "Assets/Audio";

    private static readonly Dictionary<string, (string clip, float interval, float gain)> Assignments = new()
    {
        { "audioGame", ("Game", 0f, 1f) },
        { "audioMap001", ("Map001", 0f, 1f) },
        { "audioMap002", ("Map002", 0f, 1f) },
        { "audioMap003", ("Map003", 20f, 1f) },
        { "audioResultDefeat", ("ResultDefeat", -1f, 1f) },
        { "audioResultVictory", ("ResultVictory", -1f, 1f) },
        { "audioMonster001", ("Monster001", 2f, .84f) },
        { "audioMonster002", ("Monster002", 2f, .94f) },
        { "audioMonster001Walk", ("Monster001Walk", .64f, .45f) },
        { "audioMonster002Walk", ("Monster002Walk", .57f, .51f) },
        { "audioMonster001Run", ("Monster001Walk", .38f, .71f) },
        { "audioMonster002Run", ("Monster002Walk", .34f, .76f) },
        { "audioPlayerBack", ("PlayerWalk", .52f, .43f) },
        { "audioPlayerWalk", ("PlayerWalk", .48f, .48f) },
        { "audioPlayerRun", ("PlayerRun", .28f, .67f) },
        { "audioPlayerWalkWater", ("PlayerWalkWater", .44f, .56f) },
        { "audioPlayerRunWater", ("PlayerWalkWater", .32f, .72f) },
        { "audioPlayerDeath", ("PlayerDefeat", -1f, .74f) },
        { "audioPlayerJump", ("PlayerJump", -1f, .50f) },
        { "audioPlayerLand", ("PlayerLand", -1f, .63f) },
        { "audioPlayerWaterEnter", ("PlayerWaterEnter", -1f, .69f) },
        { "audioPlayerPutDown", ("PlayerPutDown", -1f, .39f) },
        { "audioExit", ("Exit", 0f, .75f) }
    };

    [MenuItem(Menu, true)]
    private static bool CanRepair() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(Menu)]
    private static void Repair()
    {
        var asset = LoadOrCreate();
        if (asset == null) return;

        var samples = CollectClips();
        var serialized = new SerializedObject(asset);
        var properties = serialized.GetIterator();
        var missing = new List<string>();
        int restored = 0;
        for (bool available = properties.NextVisible(true); available; available = properties.NextVisible(false))
        {
            if (!properties.name.StartsWith("audio", StringComparison.Ordinal)) continue;
            var clip = properties.FindPropertyRelative("audio");
            if (clip == null) continue;
            if (!Assignments.TryGetValue(properties.name, out var assignment))
            {
                clip.objectReferenceValue = null;
                continue;
            }

            bool found = samples.TryGetValue(assignment.clip, out string path);
            if (!found && assignment.clip == "PlayerDefeat")
                found = samples.TryGetValue("PlayerDeath", out path);

            var sample = found ? AssetDatabase.LoadAssetAtPath<AudioClip>(path) : null;
            clip.objectReferenceValue = sample;
            properties.FindPropertyRelative("interval").floatValue = assignment.interval;
            properties.FindPropertyRelative("gain").floatValue = assignment.gain;
            properties.FindPropertyRelative("legacyReplayDelay").floatValue = -2f;
            if (sample != null) restored++;
            else missing.Add(assignment.clip);
        }

        if (serialized.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(asset);
        GameAudioCatalogBuildLink.Sync(asset);
        Selection.activeObject = asset;
        EditorGUIUtility.PingObject(asset);

        if (missing.Count > 0)
            Debug.LogWarning($"Ô Audio còn trống: {string.Join(", ", missing)}. Đặt clip MP3 hoặc WAV trùng tên mục vào {ClipFolder}, hoặc kéo clip vào Inspector.", asset);
        Debug.Log($"Đã mở {AssetDatabase.GetAssetPath(asset)} và gán {restored} clip. Đã áp dụng danh sách và nhịp phát mới.", asset);
    }

    private static GameAudioCharaters LoadOrCreate()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameAudioCharaters>(AssetPath)
            ?? Resources.Load<GameAudioCharaters>(AssetName);
        if (asset != null) return asset;

        if (AssetDatabase.LoadMainAssetAtPath(AssetPath) != null || File.Exists(AssetPath))
        {
            Debug.LogError($"Đường dẫn {AssetPath} đã có file thuộc loại khác. Đổi tên file đó rồi chạy lại.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder(CharactersFolder))
            AssetDatabase.CreateFolder("Assets", "Characters");

        asset = ScriptableObject.CreateInstance<GameAudioCharaters>();
        AssetDatabase.CreateAsset(asset, AssetPath);
        AssetDatabase.SaveAssetIfDirty(asset);
        return asset;
    }

    private static Dictionary<string, string> CollectClips()
    {
        var clips = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!AssetDatabase.IsValidFolder(ClipFolder)) return clips;

        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { ClipFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string extension = Path.GetExtension(path);
            bool mp3 = extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase);
            if (!mp3 && !extension.Equals(".wav", StringComparison.OrdinalIgnoreCase)) continue;

            string name = Path.GetFileNameWithoutExtension(path);
            if (!clips.TryGetValue(name, out string oldPath) ||
                (mp3 && Path.GetExtension(oldPath).Equals(".wav", StringComparison.OrdinalIgnoreCase)))
                clips[name] = path;
        }
        return clips;
    }
}

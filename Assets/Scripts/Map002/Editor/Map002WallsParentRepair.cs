using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

internal static class Map002WallsParentRepair
{
    private const string Menu = "Tools/Pressure Pump/Vật liệu/Sửa material Walls Map002 bị mất cha";

    private static readonly Regex WallsName = new Regex(@"^  m_Name: Walls[ \t]*\r?$", RegexOptions.Multiline);
    private static readonly Regex BrokenParent = new Regex(
        @"^  m_Parent: \{fileID: 2100000,[ \t]*guid: a38c20ddd8daed740945298df5975712,[ \t]*type: 2\}",
        RegexOptions.Multiline);

    [MenuItem(Menu, true)]
    private static bool CanRepair() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(Menu)]
    private static void Repair()
    {
        var repaired = new List<string>();
        foreach (string path in AssetDatabase.GetAllAssetPaths())
        {
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !string.Equals(Path.GetExtension(path), ".mat", StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(path))
                continue;

            try
            {
                string source = File.ReadAllText(path);
                if (!WallsName.IsMatch(source) || !BrokenParent.IsMatch(source)) continue;

                // Edit the serialized link directly so Unity can reimport even an unresolved variant.
                File.WriteAllText(path, BrokenParent.Replace(source, "  m_Parent: {fileID: 0}", 1));
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                repaired.Add(path);
            }
            catch (IOException error)
            {
                Debug.LogError($"Map002 chưa sửa được {path}. {error.Message}");
            }
            catch (UnauthorizedAccessException error)
            {
                Debug.LogError($"Map002 chưa có quyền ghi {path}. {error.Message}");
            }
        }

        string message = repaired.Count == 0
            ? "Không tìm thấy material Walls còn trỏ đến GUID cha bị lỗi."
            : "Đã sửa và nhập lại " + repaired.Count + " material Walls.\n" + string.Join("\n", repaired);
        Debug.Log("Map002 · " + message);
        EditorUtility.DisplayDialog("Sửa material Walls", message, "Đóng");
    }
}

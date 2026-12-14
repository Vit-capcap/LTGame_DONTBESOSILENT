using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PressurePump.Rooms
{
    internal static class LobbyPaletteEditor
    {
        public static void Apply(RoomScreens screen)
        {
            Transform lobby = screen.BakedLobby;
            RoundContent settings = screen.LobbyContent;
            if (lobby == null || settings == null) return;

            string path = screen.gameObject.scene.path;
            if (string.IsNullOrEmpty(path)) return;
            string directory = Path.GetDirectoryName(path).Replace('\\', '/');
            string folderName = Path.GetFileNameWithoutExtension(path) + " Palette";
            string folder = directory + "/" + folderName;
            if (settings.lobbyRoomPrefab == null && !AssetDatabase.IsValidFolder(folder))
            {
                if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(directory, folderName))) return;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Áp dụng màu Lobby");
            var palette = new Dictionary<string, Material>();
            if (settings.lobbyRoomPrefab == null)
            {
                foreach (var renderer in lobby.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var style = Surface(renderer.gameObject.name, settings);
                    if (style.key == null || renderer.sharedMaterial == null) continue;
                    if (!palette.TryGetValue(style.key, out var material))
                    {
                        string asset = $"{folder}/{style.key}.mat";
                        material = AssetDatabase.LoadAssetAtPath<Material>(asset);
                        if (material == null)
                        {
                            material = new Material(settings.lobbySurfaceMaterial != null ?
                                settings.lobbySurfaceMaterial : renderer.sharedMaterial) { name = style.key };
                            AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(asset));
                        }
                        Undo.RecordObject(material, "Đổi màu vật liệu Lobby");
                        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", style.color);
                        if (material.HasProperty("_Color")) material.SetColor("_Color", style.color);
                        EditorUtility.SetDirty(material);
                        palette.Add(style.key, material);
                    }
                    if (renderer.sharedMaterial == material) continue;
                    Undo.RecordObject(renderer, "Đổi vật liệu Lobby");
                    renderer.sharedMaterial = material;
                }
            }

            EditorSceneManager.MarkSceneDirty(screen.gameObject.scene);
            AssetDatabase.SaveAssets();
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
            Undo.CollapseUndoOperations(group);
        }

        private static (string key, Color color) Surface(string name, RoundContent settings) => name switch
        {
            "Sàn bê tông" => ("San", settings.lobbyFloor),
            "Tường cuối phòng" or "Tường hông" or "Cánh cửa A" or "Cánh cửa B" or "Mặt tủ" or "Đèn vị trí"
                => ("Tuong", settings.lobbyWall),
            "Trần" or "Hốc cửa thép" or "Gờ dưới tường" or "Khung bảo trì" or "Bệ đứng"
                => ("Kim-loai", settings.lobbyMetal),
            "Thanh tín hiệu" or "Đèn tủ" => ("Diem-nhan", settings.lobbyAccent),
            "Máng cáp" => ("Mang-cap", settings.lobbyAccent * .55f),
            "Vạch dẫn đường" => ("Vach-san", settings.lobbyKeyLight * .61f),
            _ => (null, Color.white)
        };
    }
}

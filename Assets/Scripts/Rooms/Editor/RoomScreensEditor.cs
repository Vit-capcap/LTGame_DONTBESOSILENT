using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PressurePump.Rooms
{
    [CustomEditor(typeof(RoomScreens))]
    internal sealed class RoomScreensEditor : Editor
    {
        private static RoomScreens previewOwner;
        private static GameObject preview;
        private static RoomScreens.PreviewPanel previewPanel;
        private static string previewMap;
        private static bool refreshQueued;

        private static readonly string[] Panels = { "Tổng quan / Chat", "Luật chơi",
            "Túi đồ mang theo", "Tìm phòng", "Tất cả cửa sổ" };

        static RoomScreensEditor()
        {
            AssemblyReloadEvents.beforeAssemblyReload += ClosePreview;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) ClosePreview();
            };
            Undo.postprocessModifications += SettingsChanged;
            Undo.undoRedoPerformed += QueuePreviewRefresh;
        }

        private static UndoPropertyModification[] SettingsChanged(UndoPropertyModification[] changes)
        {
            if (previewOwner != null &&
                changes.Any(change => change.currentValue?.target == previewOwner.LobbyContent))
                QueuePreviewRefresh();
            return changes;
        }

        private static void QueuePreviewRefresh()
        {
            if (refreshQueued || previewOwner == null) return;
            refreshQueued = true;
            EditorApplication.delayCall += () =>
            {
                refreshQueued = false;
                if (previewOwner != null && !EditorApplication.isPlayingOrWillChangePlaymode)
                    ShowPreview(previewOwner);
            };
        }

        private static void ClosePreview()
        {
            if (preview != null) DestroyImmediate(preview);
            preview = null;
            previewOwner = null;
        }

        private static void ShowPreview(RoomScreens screen)
        {
            ClosePreview();
            string map = string.IsNullOrEmpty(previewMap)
                ? screen.LobbyContent?.levels?.FirstOrDefault(level => level != null && !string.IsNullOrWhiteSpace(level.map))?.map ?? "Map001"
                : previewMap;
            preview = screen.CreateLobbyPreview(map, previewPanel);
            if (preview != null) previewOwner = screen;
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }

        private static bool CanPreview(RoomScreens screen) =>
            screen != null && !screen.results && !EditorApplication.isPlayingOrWillChangePlaymode &&
            screen.gameObject.scene.IsValid() && PrefabStageUtility.GetPrefabStage(screen.gameObject) == null;

        private void OnEnable()
        {
            var screen = (RoomScreens)target;
            EditorApplication.delayCall += () =>
            {
                if (CanPreview(screen) && Selection.activeGameObject == screen.gameObject)
                    ShowPreview(screen);
            };
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var screen = (RoomScreens)target;
            if (!CanPreview(screen)) return;

            var maps = (screen.LobbyContent?.levels ?? System.Array.Empty<RoundContent.Level>())
                .Where(level => level != null && !string.IsNullOrWhiteSpace(level.map))
                .Select(level => level.map).Distinct().ToArray();
            if (maps.Length == 0) maps = new[] { "Map001" };
            EditorGUI.BeginChangeCheck();
            previewMap = maps[EditorGUILayout.Popup("Map xem trước",
                Mathf.Max(0, System.Array.IndexOf(maps, previewMap)), maps)];
            previewPanel = (RoomScreens.PreviewPanel)EditorGUILayout.Popup("Cửa sổ bên phải", (int)previewPanel, Panels);
            if (EditorGUI.EndChangeCheck()) ShowPreview(screen);

            if (GUILayout.Button("Cập nhật Lobby 3D"))
            {
                var content = LobbyContentLocation.Update(screen);
                if (content != null && Build(screen, focus: false))
                {
                    LobbyPaletteEditor.Apply(screen);
                    var camera = FindCamera(screen);
                    if (camera != null)
                    {
                        Undo.RecordObjects(new Object[] { camera, camera.transform }, "Căn camera Lobby");
                        screen.FrameLobbyCamera(camera);
                    }
                    ShowPreview(screen);
                }
            }

            if (GUILayout.Button("Cập nhật cửa sổ người chơi"))
            {
                if (LobbyContentLocation.Update(screen) != null)
                    ShowPreview(screen);
            }
        }

        internal static bool Build(RoomScreens screen, bool focus)
        {
            if (screen.BakedLobby != null)
            {
                ApplyLight(screen);
                if (focus) Focus(screen);
                return true;
            }

            var scene = screen.gameObject.scene;
            if (string.IsNullOrWhiteSpace(scene.path) || screen.LobbyContent == null)
            {
                Debug.LogWarning("Hãy lưu scene Lobby và gán RoundContent hoặc chạy Thiết lập phòng chờ 3D.", screen);
                return false;
            }

            string directory = Path.GetDirectoryName(scene.path).Replace('\\', '/');
            string folderName = Path.GetFileNameWithoutExtension(scene.path) + " Materials";
            string folder = directory + "/" + folderName;
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder(directory, folderName);
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    Debug.LogError("Không tạo được thư mục lưu vật liệu cho phòng chờ.", screen);
                    return false;
                }
            }

            var settings = screen.LobbyContent;
            var oldCamera = FindCamera(screen);
            var palette = new Dictionary<Color, Material>();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Dựng phòng chờ 3D");
            Undo.RecordObject(screen, "Lưu bố cục phòng chờ");
            var root = screen.BakeLobby(SaveColor, (prefab, parent) =>
                PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject ?? Object.Instantiate(prefab, parent, false));
            if (root == null) return false;

            Undo.RegisterCreatedObjectUndo(root.gameObject, "Tạo phòng chờ 3D");
            ApplyLight(screen);
            var prefabCamera = root.GetComponentInChildren<Camera>();
            if (oldCamera != null && (prefabCamera == null || !prefabCamera.isActiveAndEnabled))
            {
                Undo.RecordObject(oldCamera, "Căn camera theo phòng chờ");
                Undo.RecordObject(oldCamera.transform, "Căn góc camera phòng chờ");
                screen.FrameLobbyCamera(oldCamera);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undo);
            if (focus) Focus(screen);
            return true;

            Material SaveColor(Material template, Color color)
            {
                if (palette.TryGetValue(color, out var existing)) return existing;
                string name = color == settings.lobbyFloor ? "San" : color == settings.lobbyWall ? "Tuong" :
                    color == settings.lobbyMetal ? "Kim-loai" : color == settings.lobbyAccent ? "Diem-nhan" : "Chi-tiet";
                var material = new Material(template) { name = name };
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}.mat"));
                palette.Add(color, material);
                return material;
            }
        }

        private static void ApplyLight(RoomScreens screen)
        {
            const string action = "Cập nhật đèn trần Lobby";
            var scene = screen.gameObject.scene;
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            bool switched = active != scene && UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            try
            {
                screen.UpdateLobbyLighting(
                    light => Undo.RecordObjects(new Object[] { light, light.transform, light.gameObject }, action),
                    item => Undo.RegisterCreatedObjectUndo(item, action),
                    item => Undo.RecordObject(item, action));
            }
            finally
            {
                if (switched) UnityEngine.SceneManagement.SceneManager.SetActiveScene(active);
            }
            EditorSceneManager.MarkSceneDirty(screen.gameObject.scene);
        }

        internal static void Focus(RoomScreens screen)
        {
            var root = screen.BakedLobby;
            if (root == null) return;
            Selection.activeGameObject = root.gameObject;
            var view = SceneView.lastActiveSceneView;
            if (view == null) return;
            var camera = FindCamera(screen);
            if (camera == null) view.FrameSelected();
            else view.LookAt(root.TransformPoint(new Vector3(0f, 1.2f, .5f)), camera.transform.rotation, 5.7f, false, true);
        }

        private static Camera FindCamera(RoomScreens screen)
        {
            var cameras = screen.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Camera>())
                .Where(camera => camera.isActiveAndEnabled);
            var roomCamera = screen.BakedLobby != null ? screen.BakedLobby.GetComponentInChildren<Camera>() : null;
            return roomCamera != null && roomCamera.isActiveAndEnabled ? roomCamera :
                cameras.FirstOrDefault(camera => camera.CompareTag("MainCamera")) ?? cameras.FirstOrDefault();
        }
    }
}

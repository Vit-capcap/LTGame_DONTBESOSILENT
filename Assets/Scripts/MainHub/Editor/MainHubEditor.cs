using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PressurePump.Hub
{
    [CustomEditor(typeof(MainHubController))]
    public sealed class MainHubEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var hub = (MainHubController)target;
            if (EditorApplication.isPlayingOrWillChangePlaymode || !hub.gameObject.scene.IsValid() ||
                PrefabStageUtility.GetPrefabStage(hub.gameObject) != null)
                return;

            if (GUILayout.Button("Cập nhật toàn bộ MainHub"))
                UpdateMainHub(hub);
            using (new EditorGUI.DisabledScope(!hub.HasUi || hub.GetComponent<MainHubStage>() == null))
                if (GUILayout.Button("Xem từng cửa sổ"))
                    Refresh(hub, "Xem từng cửa sổ", refreshAll: false);
        }

        private static void UpdateMainHub(MainHubController hub)
        {
            var stage = hub.GetComponent<MainHubStage>();
            if ((stage == null || !stage.HasStage) && string.IsNullOrWhiteSpace(hub.gameObject.scene.path))
            {
                Debug.LogWarning("Lưu scene MainHub trước khi dựng phòng 3D.", hub);
                return;
            }

            var catalog = MainHubCatalogLocation.GetExistingCatalog();
            if (catalog != null)
                MainHubCatalogLocation.UpdateProject(catalog);

            const string action = "Cập nhật toàn bộ MainHub";
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(action);

            if (stage == null)
                stage = Undo.AddComponent<MainHubStage>(hub.gameObject);
            Undo.RegisterCompleteObjectUndo(stage, action);

            if (stage.HasStage)
                UpdateModel(stage, action);
            else
                BuildStage(stage, action);

            stage.RefreshLighting(light => Undo.RecordObjects(
                    new Object[] { light, light.transform, light.gameObject }, action),
                fixture => Undo.RegisterCreatedObjectUndo(fixture, action));
            Refresh(hub, action, refreshAll: true);
            Undo.CollapseUndoOperations(group);
        }

        private static void BuildStage(MainHubStage stage, string action)
        {
            string scenePath = stage.gameObject.scene.path;
            string parent = Path.GetDirectoryName(scenePath).Replace('\\', '/');
            string folderName = Path.GetFileNameWithoutExtension(scenePath) + " Materials";
            string folder = parent + "/" + folderName;
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(parent, folderName);

            stage.Build(material =>
            {
                string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{material.name}.mat");
                AssetDatabase.CreateAsset(material, path);
                return material;
            });
            Undo.RegisterCreatedObjectUndo(stage.StageRoot, action);
            AssetDatabase.SaveAssets();
        }

        private static void UpdateModel(MainHubStage stage, string action)
        {
            if (!stage.CanShowDefaultCharacter || !EditorUtility.IsPersistent(stage.DefaultCharacterPrefab))
                return;

            var previous = stage.BaseModel;
            Undo.RecordObjects(new Object[] { previous, previous.transform }, action);
            var model = stage.ReplaceCharacterInScene((source, parent) =>
                PrefabUtility.InstantiatePrefab(source, parent) as GameObject);
            if (model != null && model != previous)
                Undo.RegisterCreatedObjectUndo(model, action);
        }

        private static void Refresh(MainHubController hub, string action, bool refreshAll)
        {
            var oldCanvas = hub.SceneCanvas;
            var oldEvents = hub.SceneEventSystem;
            Undo.RegisterCompleteObjectUndo(hub, action);
            if (oldCanvas != null)
                Undo.RegisterFullObjectHierarchyUndo(oldCanvas.gameObject, action);

            hub.ShowPreview(refreshAll);
            if (hub.SceneCanvas != null && hub.SceneCanvas != oldCanvas)
                Undo.RegisterCreatedObjectUndo(hub.SceneCanvas.gameObject, action);
            if (hub.SceneEventSystem != null && hub.SceneEventSystem != oldEvents)
                Undo.RegisterCreatedObjectUndo(hub.SceneEventSystem, action);
            EditorSceneManager.MarkSceneDirty(hub.gameObject.scene);
        }
    }
}

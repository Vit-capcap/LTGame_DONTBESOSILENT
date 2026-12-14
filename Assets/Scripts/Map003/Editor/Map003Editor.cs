using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[CustomEditor(typeof(Map003))]
public class Map003Editor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var map = (Map003)target;
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorUtility.IsPersistent(map)))
        {
            if (GUILayout.Button("Cập nhật Map003")) Map003Tools.UpdateMap(map);
            if (GUILayout.Button("Cập nhật Item")) Map003Tools.UpdateItems(map);
            if (GUILayout.Button("Cập nhật HUD")) Map003Tools.UpdateHud(map);
            if (GUILayout.Button("Kết nối Login, Lobby và Result")) Map003SceneSetup.Connect(map.gameObject.scene);

            EditorGUILayout.Space();
            if (GUILayout.Button("Hiển thị toàn bộ Map003"))
                map.ShowAllFloors();
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Tầng 1") && map.EnsurePreviewGeometry()) map.ShowPreviewFloor(0);
                if(GUILayout.Button("Tầng 2") && map.EnsurePreviewGeometry()) map.ShowPreviewFloor(1);
                if(GUILayout.Button("Tầng 3") && map.EnsurePreviewGeometry()) map.ShowPreviewFloor(2);
                if(GUILayout.Button("Hiện lại trần")) map.RestorePreviewVisibility();
            }
        }
    }
}

[InitializeOnLoad]
internal static class Map003PreviewRefresh
{
    static Map003PreviewRefresh()
    {
        EditorSceneManager.sceneOpened += (scene, mode) =>
        {
            foreach(var root in scene.GetRootGameObjects())
                foreach(var map in root.GetComponentsInChildren<Map003>(true))
                    if(map.HasBuiltMap)
                    {
                        map.ApplyAppearance();
                        map.RefreshScenePreviewOnOpen();
                    }
        };
        EditorApplication.playModeStateChanged += state =>
        {
            if(state!=PlayModeStateChange.ExitingEditMode) return;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var map in root.GetComponentsInChildren<Map003>(true))
                    {
                        map.ClearHudPreview();
                        map.ClearScenePreview();
                    }
            }
        };
    }
}

[CustomEditor(typeof(Map003Hunt))]
internal sealed class Map003LegacyHuntEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (((Map003Hunt)target).GetComponent<Map003Monster>() == null) DrawDefaultInspector();
        else EditorGUILayout.HelpBox("Chỉnh mô hình và hoạt ảnh trong component Map003 Monster.", MessageType.Info);
    }
}

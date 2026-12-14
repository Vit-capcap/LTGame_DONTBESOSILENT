using System.Linq;
using PressurePump.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class ResultCanvasEditor
{
    [MenuItem("Tools/Pressure Pump/Result/Tạo hoặc chọn Canvas")]
    private static void CreateOrSelect()
    {
        var owner = FindResult() ?? ConvertLegacyResult();
        if (owner == null)
        {
            EditorUtility.DisplayDialog("Canvas Result",
                "Mở scene Result có RoomScreens hoặc ResultScreens trước.", "OK");
            return;
        }

        var canvas = FindCanvas(owner);
        if (canvas == null)
        {
            canvas = ResultView.Create(owner.transform);
            canvas.ShowPreview(true);
            Undo.RegisterCreatedObjectUndo(canvas.gameObject,"Tạo Canvas Result");
            EditorSceneManager.MarkSceneDirty(owner.gameObject.scene);
        }
        Selection.activeGameObject = canvas.gameObject;
        EditorGUIUtility.PingObject(canvas.gameObject);
    }

    [MenuItem("Tools/Pressure Pump/Result/Xem mẫu thắng")]
    private static void ShowWin() => SetPreview(true);

    [MenuItem("Tools/Pressure Pump/Result/Xem mẫu thua")]
    private static void ShowLoss() => SetPreview(false);

    [MenuItem("Tools/Pressure Pump/Result/Chuyển sang ResultScreens")]
    private static void MigrateResult()
    {
        var owner = ConvertLegacyResult() ?? FindResult();
        if (owner != null) Selection.activeGameObject = owner.gameObject;
        else EditorUtility.DisplayDialog("ResultScreens",
            "Mở scene Result có RoomScreens cũ, hoặc gắn ResultScreens vào GameObject quản lý một scene Result mới.","OK");
    }

    private static ResultScreens ConvertLegacyResult()
    {
        var legacy = SceneComponents<RoomScreens>().FirstOrDefault(screen=>screen.results);
        if (legacy == null) return null;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Chuyển sang ResultScreens");
        var replacement = legacy.GetComponent<ResultScreens>() ?? FindResult();
        if (replacement == null) replacement = Undo.AddComponent<ResultScreens>(legacy.gameObject);

        Undo.RecordObject(replacement,"Chuyển thiết lập Result");
        var properties = new SerializedObject(replacement);
        var settings = properties.FindProperty("resultContent");
        if (settings.objectReferenceValue == null)
        {
            settings.objectReferenceValue = legacy.LobbyContent;
            properties.ApplyModifiedProperties();
        }
        replacement.enabled = true;

        Undo.DestroyObjectImmediate(legacy);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(replacement.gameObject.scene);
        return replacement;
    }

    [MenuItem("Tools/Pressure Pump/Result/Chuyển sang ResultScreens",true)]
    [MenuItem("Tools/Pressure Pump/Result/Tạo hoặc chọn Canvas",true)]
    [MenuItem("Tools/Pressure Pump/Result/Xem mẫu thắng",true)]
    [MenuItem("Tools/Pressure Pump/Result/Xem mẫu thua",true)]
    private static bool CanEdit() => !EditorApplication.isPlayingOrWillChangePlaymode;

    private static void SetPreview(bool won)
    {
        var canvas = FindCanvas(FindResult());
        if (canvas == null)
        {
            EditorUtility.DisplayDialog("Canvas Result","Chạy Tạo hoặc chọn Canvas trước khi đổi mẫu.","OK");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject,"Đổi mẫu kết quả");
        canvas.ShowPreview(won);
        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = canvas.gameObject;
    }

    private static ResultView FindCanvas(ResultScreens owner) =>
        owner == null ? null : owner.GetComponentInChildren<ResultView>(true) ??
            SceneComponents<ResultView>().FirstOrDefault();

    private static ResultScreens FindResult() => SceneComponents<ResultScreens>().FirstOrDefault();

    private static T[] SceneComponents<T>() where T : Component
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return System.Array.Empty<T>();
        return scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<T>(true)).ToArray();
    }
}

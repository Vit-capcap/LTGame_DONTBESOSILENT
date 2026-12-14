using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

public partial class Map003
{
#if UNITY_EDITOR
    [ContextMenu("Build Map003 In Scene")]
    public void BuildInScene() => BuildInScene(true);

    public void UpdateInScene() => BuildInScene(false);

    private void BuildInScene(bool confirm)
    {
        if (Application.isPlaying || EditorUtility.IsPersistent(this))
            return;
        if (confirm && HasBuiltMap && !EditorUtility.DisplayDialog("Dựng lại Map003",
            "Thay nhóm địa hình đã dựng. Có thể hoàn tác bằng Ctrl+Z.", "Dựng lại", "Hủy"))
            return;
        if (Mat("Steel") == null)
        {
            Debug.LogError("Map003: thiếu material trong Resources/Map003.", this);
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build Map003");
        Undo.RegisterCompleteObjectUndo(this, "Build Map003");
        ClearHudPreview();
        ClearScenePreview();
        EnsureMapSystems();
        if (generatedRoot != null)
            Undo.DestroyObjectImmediate(generatedRoot.gameObject);
        if (BuildMap())
        {
            Undo.RegisterCreatedObjectUndo(generatedRoot.gameObject, "Build Map003");
            ApplyAppearance();
            var placement = GetComponent<Map003Items>();
            if (placement == null)
                placement = Undo.AddComponent<Map003Items>(gameObject);
            RefreshSpawnMarkers();
            placement.RebuildDecorations();
            EnsureRoster();
            ShowScenePreview();
            ShowHudPreview();
        }
        Undo.CollapseUndoOperations(group);
        EditorUtility.SetDirty(this);
        EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    private void OnDrawGizmosSelected()
    {
        if (rooms == null)
            return;
        foreach (DarkRoom room in rooms)
        {
            if (room == null || room.keyPoint == null || room.monsterA == null || room.monsterB == null)
                continue;
            Gizmos.color = new Color(0.9f, 0.75f, 0.28f);
            Gizmos.DrawWireSphere(room.keyPoint.position + Vector3.up * 0.5f, 0.45f);
            Handles.Label(room.keyPoint.position + Vector3.up, room.roomName + " · chìa");
            Gizmos.color = new Color(0.95f, 0.3f, 0.32f);
            Gizmos.DrawWireSphere(room.monsterA.position + Vector3.up * 0.5f, 0.65f);
            Gizmos.DrawWireSphere(room.monsterB.position + Vector3.up * 0.5f, 0.65f);
        }
    }
#endif
}

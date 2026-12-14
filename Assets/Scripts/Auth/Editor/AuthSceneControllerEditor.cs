using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PressurePump.Auth
{
    [CustomEditor(typeof(AuthSceneController))]
    public sealed class AuthSceneControllerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var controller = (AuthSceneController)target;
            serializedObject.Update();
            var preview = serializedObject.FindProperty("previewPage");
            int previous = preview.enumValueIndex;
            DrawDefaultInspector();
            if (Application.isPlaying || !controller.gameObject.scene.IsValid() ||
                PrefabStageUtility.GetPrefabStage(controller.gameObject) != null)
                return;

            if (!controller.HasSceneUi)
            {
                EditorGUILayout.HelpBox("Dựng Canvas để xem và chỉnh giao diện trước khi Play.", MessageType.Info);
                if (GUILayout.Button("Dựng giao diện Auth trong Scene"))
                {
                    Undo.IncrementCurrentGroup();
                    int group = Undo.GetCurrentGroup();
                    Undo.SetCurrentGroupName("Dựng giao diện Auth");
                    Undo.RecordObject(controller, "Dựng giao diện Auth");
                    controller.BuildSceneUi();
                    if (controller.SceneUi != null)
                        Undo.RegisterCreatedObjectUndo(controller.SceneUi, "Dựng Auth Canvas");
                    if (controller.SceneEventSystem != null)
                        Undo.RegisterCreatedObjectUndo(controller.SceneEventSystem, "Dựng Auth EventSystem");
                    Undo.CollapseUndoOperations(group);
                    EditorUtility.SetDirty(controller);
                    EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
                }
                return;
            }

            serializedObject.Update();
            if (previous != preview.enumValueIndex)
            {
                var objects = controller.SceneUi.GetComponentsInChildren<CanvasGroup>(true)
                    .Select(group => (Object)group.gameObject).ToArray();
                Undo.RecordObjects(objects, "Đổi màn hình xem trước");
                controller.ApplyScenePreview();
                EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            }

            if (GUILayout.Button("Cập nhật giao diện Auth"))
            {
                var canvas = controller.SceneUi;
                var components = canvas.GetComponentsInChildren<Graphic>(true).Cast<Object>()
                    .Concat(canvas.GetComponentsInChildren<InputField>(true).Cast<Object>()).ToArray();
                Undo.RecordObjects(components, "Cập nhật giao diện Auth");

                controller.ApplySceneAppearance();

                EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
                SceneView.RepaintAll();
                Repaint();
            }

            if (GUILayout.Button("Chọn Auth Canvas"))
            {
                Selection.activeGameObject = controller.SceneUi;
                EditorGUIUtility.PingObject(controller.SceneUi);
            }
        }
    }
}

using UnityEditor;
using UnityEngine.Rendering.Universal;

internal static class Map003VisionInstaller
{
    internal static void DisableLegacyPass() => Install();

    internal static bool Install()
    {
        bool changed = false;
        foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (renderer == null) continue;

            foreach (var feature in renderer.rendererFeatures)
            {
                if (feature is not FullScreenPassRendererFeature screenPass || !screenPass.isActive) continue;
                bool isLegacyVision = screenPass is Map003VisionRendererFeature ||
                    screenPass.passMaterial != null && screenPass.passMaterial.shader != null &&
                    screenPass.passMaterial.shader.name == "Hidden/Map003/VisionPass";
                if (!isLegacyVision) continue;

                Undo.RecordObject(screenPass, "Tắt hiệu ứng tầm nhìn toàn màn hình cũ");
                screenPass.SetActive(false);
                EditorUtility.SetDirty(screenPass);
                renderer.SetDirty();
                EditorUtility.SetDirty(renderer);
                changed = true;
            }
        }

        if (changed) AssetDatabase.SaveAssets();
        return true;
    }
}

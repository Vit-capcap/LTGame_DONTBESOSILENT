using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

internal static class Map003ShadowBudget
{
    private static readonly HashSet<Scene> MapScenes = new HashSet<Scene>();
    private static readonly List<GameObject> Roots = new List<GameObject>();
    private static readonly List<Light> SceneLights = new List<Light>();
    private static readonly List<Light> RootLights = new List<Light>();
    private static int checkedFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        MapScenes.Clear();
        checkedFrame = -1;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ConfigureInitialScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!MapScenes.Contains(scene))
                OnSceneLoaded(scene, LoadSceneMode.Single);
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsMapScene(scene)) return;
        MapScenes.Add(scene);
        CollectSceneLights(scene, SceneLights);
        foreach (var lamp in SceneLights)
            DisableShadow(lamp);
        SceneLights.Clear();
        checkedFrame = -1;
    }

    private static void OnSceneUnloaded(Scene scene)
    {
        MapScenes.Remove(scene);
    }

    private static void OnBeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera == null || (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView))
            return;
        if (!MapScenes.Contains(camera.gameObject.scene) &&
            !MapScenes.Contains(SceneManager.GetActiveScene())) return;
        if (checkedFrame == Time.frameCount) return;

        // Also catch lights carried by prefabs that were instantiated after the scene loaded.
        checkedFrame = Time.frameCount;
        foreach (var lamp in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            if (MapScenes.Contains(lamp.gameObject.scene))
                DisableShadow(lamp);
    }

    private static void DisableShadow(Light lamp)
    {
        if (lamp != null && lamp.shadows != LightShadows.None)
            lamp.shadows = LightShadows.None;
    }

    private static bool IsMapScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return false;
        scene.GetRootGameObjects(Roots);
        foreach (var root in Roots)
        {
            if (root.GetComponentInChildren<Map003>(true) == null) continue;
            Roots.Clear();
            return true;
        }
        Roots.Clear();
        return false;
    }

    private static void CollectSceneLights(Scene scene, List<Light> result)
    {
        result.Clear();
        scene.GetRootGameObjects(Roots);
        foreach (var root in Roots)
        {
            root.GetComponentsInChildren(true, RootLights);
            result.AddRange(RootLights);
        }
        Roots.Clear();
        RootLights.Clear();
    }

#if UNITY_EDITOR
    private const string Menu = "Tools/Pressure Pump/Map003/Tắt đổ bóng toàn bộ đèn";

    [MenuItem(Menu, true)]
    private static bool CanApply() =>
        !EditorApplication.isPlayingOrWillChangePlaymode &&
        PrefabStageUtility.GetCurrentPrefabStage() == null &&
        IsMapScene(SceneManager.GetActiveScene());

    [MenuItem(Menu)]
    private static void Apply()
    {
        if (!CanApply()) return;
        var scene = SceneManager.GetActiveScene();
        var lights = new List<Light>();
        CollectSceneLights(scene, lights);
        lights.RemoveAll(lamp => lamp == null || lamp.shadows == LightShadows.None);
        if (lights.Count > 0)
        {
            Undo.RecordObjects(lights.ToArray(), "Tắt đổ bóng toàn bộ đèn Map003");
            foreach (var lamp in lights)
            {
                DisableShadow(lamp);
                PrefabUtility.RecordPrefabInstancePropertyModifications(lamp);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            SceneView.RepaintAll();
        }
        Debug.Log($"Map003 đã tắt đổ bóng cho {lights.Count} đèn có sẵn trong scene.");
    }
#endif
}

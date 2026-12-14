using System;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Items;
using PressurePump.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PressurePump.MapOne
{
    [InitializeOnLoad]
    internal static class Map001PreviewEditor
    {
        private const string Menu = "Tools/Pressure Pump/Map001 mới/";
        private static double nextFogFrame, lastFogFrame, nextMarkerCheck;
        private static int markerHash;

        static Map001PreviewEditor()
        {
            EditorSceneManager.sceneOpened += (_, _) => SchedulePreview();
            EditorApplication.playModeStateChanged += PlayModeChanged;
            EditorApplication.update += UpdatePreview;
            Undo.postprocessModifications += WatchSettings;
            Undo.undoRedoPerformed += SchedulePreview;
            SchedulePreview();
        }

        private static IEnumerable<Map001Stage> Stages()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !scene.name.StartsWith("Map001", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var stage in root.GetComponentsInChildren<Map001Stage>(true))
                        if (stage.HasSystems && stage.GetComponent<Map001Round>() != null && stage.GetComponent<Map001Hud>() != null)
                            yield return stage;
            }
        }

        internal static void SchedulePreview()
        {
            EditorApplication.delayCall -= RefreshAll;
            EditorApplication.delayCall += RefreshAll;
        }

        private static void PlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
                foreach (var stage in Stages())
                {
                    stage.GetComponent<Map001Hud>().ClearPreview();
                    stage.ClearPreview();
                }
            else if (change == PlayModeStateChange.EnteredEditMode) SchedulePreview();
        }

        private static UndoPropertyModification[] WatchSettings(UndoPropertyModification[] modifications)
        {
            foreach (var modification in modifications)
            {
                var target = modification.currentValue?.target;
                if (target is ItemKeyCharaters or ItemSupportCharaters or ItemTaskCharaters or Map001Items)
                    ScheduleItems();
                else if (target is Map001Hud)
                    ScheduleHud();
                else if (target is Map001Stage or Map001Lighting or Map001Water or Map001Fog or Map001Pillars
                    or Map001Blocks or Map001Objectives or Map001Hunt or MapMonsterRoster or Map001Rules)
                    SchedulePreview();
            }
            return modifications;
        }

        private static void ScheduleItems()
        {
            EditorApplication.delayCall -= RefreshItems;
            EditorApplication.delayCall += RefreshItems;
        }

        private static void ScheduleHud()
        {
            EditorApplication.delayCall -= RefreshHud;
            EditorApplication.delayCall += RefreshHud;
        }

        private static int Markers(IEnumerable<Map001Stage> stages)
        {
            unchecked
            {
                int hash = 17;
                foreach (var stage in stages)
                {
                    var markers = (stage.playerMarkers ?? System.Array.Empty<Transform>())
                        .Concat(stage.Objectives.machineMarkers ?? System.Array.Empty<Transform>())
                        .Concat(stage.Lighting.lampMarkers ?? System.Array.Empty<Transform>())
                        .Concat(stage.Monsters.monsterMarkers ?? System.Array.Empty<Transform>())
                        .Concat((stage.Items.pickupMarkers ?? System.Array.Empty<Map001Items.PickupMarker>()).Select(m => m?.marker))
                        .Append(stage.Objectives.exitMarker).Append(stage.transform);
                    foreach (var marker in markers)
                        if (marker != null) hash = hash * 31 + marker.localToWorldMatrix.GetHashCode();
                }
                return hash;
            }
        }

        private static void UpdatePreview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < nextFogFrame) return;
            nextFogFrame = now + .05;
            float delta = Mathf.Clamp((float)(now - lastFogFrame), 0f, .12f);
            lastFogFrame = now;
            var stages = Stages().ToArray();
            if (now >= nextMarkerCheck)
            {
                nextMarkerCheck = now + .35;
                if (Markers(stages) != markerHash) SchedulePreview();
            }

            bool repaint = false;
            foreach (var stage in stages) repaint |= stage.Fog.PreviewTick(delta);
            if (repaint) Repaint();
        }

        [MenuItem(Menu + "Cập nhật Map001", false, 10)]
        private static void RefreshAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var stages = Stages().ToArray();
            foreach (var stage in stages)
            {
                stage.ClearPreview();
                stage.Build(true);
                var camera = stage.GetComponent<Map001Round>().gameplayCamera;
                if (camera != null)
                {
                    camera.transform.SetPositionAndRotation(
                        stage.transform.TransformPoint(Vector3.up * (stage.worldSize + stage.wallHeight + 15f)),
                        stage.transform.rotation * Quaternion.Euler(90f, 0f, 0f));
                    camera.orthographic = true;
                    camera.orthographicSize = stage.worldSize * .56f;
                    camera.farClipPlane = stage.worldSize * 2f;
                }
                RebuildHud(stage);
            }
            markerHash = Markers(stages);
            Repaint();
        }

        [MenuItem(Menu + "Cập nhật HUD", false, 11)]
        private static void RefreshHud()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (var stage in Stages()) RebuildHud(stage);
            Repaint();
        }

        [MenuItem(Menu + "Cập nhật Item", false, 12)]
        private static void RefreshItems()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (var stage in Stages()) stage.RefreshItemPreview();
            Repaint();
        }

        private static void RebuildHud(Map001Stage stage)
        {
            var hud = stage.GetComponent<Map001Hud>();
            hud.ClearPreview();
            hud.Preview(stage);
        }

        private static void Repaint()
        {
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
    }

    [CustomEditor(typeof(Map001Stage))]
    internal sealed class StageInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            if (DrawDefaultInspector()) Map001PreviewEditor.SchedulePreview();
            if (GUILayout.Button("Cập nhật Map001")) Map001PreviewEditor.SchedulePreview();
        }
    }

    [CustomEditor(typeof(Map001Hud))]
    internal sealed class HudInspector : Editor
    {
        public override void OnInspectorGUI() => DrawDefaultInspector();
    }
}

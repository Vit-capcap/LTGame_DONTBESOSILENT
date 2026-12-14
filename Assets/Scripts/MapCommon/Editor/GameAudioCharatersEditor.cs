using PressurePump.Player;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(GameAudioCharaters))]
internal sealed class GameAudioCharatersEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        UpgradeIntervals(serializedObject);
        serializedObject.ApplyModifiedProperties();
        DrawDefaultInspector();
    }

    internal static void UpgradeIntervals(SerializedObject settings)
    {
        var cue = settings.GetIterator();
        for (bool visible = cue.NextVisible(true); visible; visible = cue.NextVisible(false))
        {
            var legacy = cue.FindPropertyRelative("legacyReplayDelay");
            if (legacy == null || legacy.floatValue < -1f) continue;
            var clip = cue.FindPropertyRelative("audio")?.objectReferenceValue as AudioClip;
            var interval = cue.FindPropertyRelative("interval");
            interval.floatValue = GameAudioCharaters.Cue.ConvertReplayDelay(legacy.floatValue, clip != null ? clip.length : 0f);
            legacy.floatValue = -2f;
        }
    }
}

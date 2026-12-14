using PressurePump.Player;
using UnityEditor;

[CustomEditor(typeof(Map003DarkRoomVisionCharaters))]
internal sealed class Map003DarkRoomVisionCharatersEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "alphaPercentByMeter");

        var values = serializedObject.FindProperty("alphaPercentByMeter");
        int range = Map003DarkRoomVisionCharaters.Range;
        if (values.arraySize != range + 1)
        {
            int previousSize = values.arraySize;
            values.arraySize = range + 1;
            for (int meter = previousSize; meter <= range; meter++)
                values.GetArrayElementAtIndex(meter).intValue = meter * 100 / range;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Alpha lớp phủ theo mét (%)", EditorStyles.boldLabel);
        for (int meter = 0; meter <= range; meter++)
        {
            var value = values.GetArrayElementAtIndex(meter);
            bool endpoint = meter == 0 || meter == range;
            if (endpoint) value.intValue = meter == 0 ? 0 : 100;
            using (new EditorGUI.DisabledScope(endpoint))
                EditorGUILayout.IntSlider(value, 0, 100, new UnityEngine.GUIContent($"{meter} m"));
        }
        serializedObject.ApplyModifiedProperties();
    }
}

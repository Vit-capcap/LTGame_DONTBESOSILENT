using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(Map002))]
public sealed class Map002Editor : Editor
{
    private static readonly string[] Dimensions =
        { "cellSize", "ceilingHeight" };
    private static readonly string[] Walls =
        { "wallSizeScale", "overrideWallColors", "wallBaseColor", "wallLitColor",
          "concreteWalls", "concreteFloor", "concreteCeiling" };
    private static readonly string[] Lighting =
        { "lampSpacingCells", "lampFixtureSize", "lampBrightness", "showLightBeams",
          "beamOpacity", "beamViewDistance", "maxVisibleBeams" };
    private static readonly string[] Water =
        { "waterMaterial", "detailedWater", "roundWaterOpacity" };
    private static readonly string[] WaterDetail =
        { "waterSubdivisions", "roundWaveHeight", "roundWaveScale", "roundWaveSpeed", "fineRipples",
          "waterGloss", "roundCaustics", "roundRippleSpeed", "roundRippleLifetime" };

    private bool showWalls;
    private bool showLighting;
    private bool showWater;
    private bool showWaterDetail;
    private bool showOther;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var map = (Map002)target;
        using (new EditorGUI.DisabledScope(true))
            DrawField("m_Script");

        EditorGUILayout.LabelField("Kích thước khi dựng", $"{map.MapWidth:0} × {map.MapDepth:0} m");
        DrawFields(Dimensions);
        DrawGroup("Bê tông · Tường, sàn và trần", ref showWalls, Walls);
        DrawGroup("Đèn hành lang và chùm sáng", ref showLighting, Lighting);
        showWater = EditorGUILayout.Foldout(showWater, "Nước", true);
        if (showWater)
        {
            using (new EditorGUI.IndentLevelScope())
            {
                DrawFields(Water);
                var detailed = serializedObject.FindProperty("detailedWater");
                if (detailed != null && detailed.boolValue)
                    DrawGroup("Chi tiết sóng và gợn nước", ref showWaterDetail, WaterDetail);
            }
        }

        showOther = EditorGUILayout.Foldout(showOther, "Thiết lập khác", true);
        if (showOther)
        {
            var excluded = new List<string> { "m_Script" };
            excluded.AddRange(Dimensions);
            excluded.AddRange(Walls);
            excluded.AddRange(Lighting);
            excluded.AddRange(Water);
            excluded.AddRange(WaterDetail);
            using (new EditorGUI.IndentLevelScope())
                DrawPropertiesExcluding(serializedObject, excluded.ToArray());
        }
        serializedObject.ApplyModifiedProperties();
    }

    private void DrawGroup(string title, ref bool expanded, string[] names)
    {
        expanded = EditorGUILayout.Foldout(expanded, title, true);
        if (!expanded) return;
        using (new EditorGUI.IndentLevelScope()) DrawFields(names);
    }

    private void DrawFields(string[] names)
    {
        foreach (string name in names) DrawField(name);
    }

    private void DrawField(string name)
    {
        var property = serializedObject.FindProperty(name);
        if (property != null) EditorGUILayout.PropertyField(property, true);
    }
}

using System;
using System.Linq;
using PressurePump.MapTwo;
using PressurePump.Player;
using PressurePump.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class Map002PreviewEditor
{
    private const string Menu = "Tools/Pressure Pump/Map002/";
    private const string MonsterMenu = "Tools/Pressure Pump/Quái vật/Map002/";

    static Map002PreviewEditor()
    {
        EditorApplication.playModeStateChanged += ClearBeforePlay;
    }

    private static void ClearBeforePlay(PlayModeStateChange mode)
    {
        if (mode != PlayModeStateChange.ExitingEditMode) return;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var stage in root.GetComponentsInChildren<Map002Stage>(true))
                    stage.ClearEditorPreview();
        }
    }

    [MenuItem(Menu + "Xây dựng Map002",false,10)]
    private static void BuildMap() => Run((map,stage) =>
    {
        var previous = map.transform.Find("Generated Map002");
        map.GenerateMapInScene();
        var geometry = map.transform.Find("Generated Map002");
        if (geometry == null || geometry == previous) return;
        RefreshMap(map, stage);
    });

    [MenuItem(Menu + "Cập nhật Map002",false,11)]
    private static void UpdateMap() => Run(RefreshMap);

    [MenuItem(Menu + "Cập nhật Item",false,12)]
    private static void UpdateItems() => Run((map,stage) =>
    {
        RequireGeometry(map);
        map.GetComponent<Map002Decorations>()?.RefreshGeneratedDecorations();
        stage.RefreshItemPreview();
    });

    [MenuItem(Menu + "Cập nhật HUD",false,13)]
    private static void UpdateHud() => Run((map,stage) =>
    {
        stage.GetComponent<Map002Hud>().Preview(stage);
        EditorApplication.ExecuteMenuItem("Window/General/Game");
    });

    private static void RefreshMap(Map002 map,Map002Stage stage)
    {
        RequireGeometry(map);
        stage.ClearEditorPreview();
        map.PreviewWallColors();
        var decorations=map.GetComponent<Map002Decorations>();
        if(decorations!=null) decorations.RefreshGeneratedDecorations();
        stage.BuildEditorPreview();
        stage.GetComponent<Map002Hud>().Preview(stage);
        RemoveUnusedRootComponents(map);
    }

    [MenuItem(MonsterMenu+"Gán One Eye với 4 animation")]
    private static void SetupOneEye() => Run((map,stage) =>
    {
        string path=Map002OneEyeImporter.ModelPath;
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var clips=LoadFourClips(path);
        if(AssetImporter.GetAtPath(path) is ModelImporter importer &&
            (model==null||clips.Any(clip=>clip==null)||importer.animationType!=ModelImporterAnimationType.Generic||
             importer.clipAnimations.Length!=4))
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            clips=LoadFourClips(path);
        }
        if(model==null||clips.Any(clip=>clip==null))
        {
            EditorUtility.DisplayDialog("One Eye Map002",
                "Không đọc được đủ bốn clip từ One_Eye_Map002.fbx. Kiểm tra file trong Assets/Map002Assets/OneEye.","OK");
            return;
        }

        string materialPath=AssetDatabase.GUIDToAssetPath(Map002OneEyeImporter.MaterialGuid);
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        var hunt=stage.Monsters;
        Undo.RecordObject(hunt,"Gán One Eye Map002");
        hunt.monsterPrefab=model;
        hunt.animatorController=null; // Use the clips baked for this skeleton.
        hunt.rigAvatar=null;
        hunt.idleClip=clips[0];
        hunt.patrolClip=clips[1];
        hunt.chaseClip=clips[2];
        hunt.attackClip=clips[3];
        if(material!=null) hunt.monsterMaterial=material;
        EditorUtility.SetDirty(hunt);

        var roster=stage.GetComponent<MapMonsterRoster>();
        if(roster!=null&&roster.useSceneRoster)
        {
            var species=roster.species??Array.Empty<MapMonsterRoster.Species>();
            var eye=species.FirstOrDefault(row=>row?.prefab!=null&&
                (row.prefab.name=="One_Eye"||row.prefab.name=="One_Eye_Map002"));
            if(eye==null&&species.Where(row=>row!=null).Sum(row=>Mathf.Max(0,row.count))>=MapMonsterRoster.MaxMonsters)
                Debug.LogWarning("Danh sách quái đã đủ 24 con. Giảm số lượng hoặc gán model và clip vào một loài trong roster.",roster);
            else
            {
                Undo.RecordObject(roster,"Gán One Eye vào danh sách quái Map002");
                if(eye==null)
                {
                    eye=MapMonsterRoster.DefaultFor("Map002");
                    eye.label="One Eye Monster";
                    eye.count=Mathf.Min(Mathf.Max(1,hunt.monsterCount),
                        MapMonsterRoster.MaxMonsters-species.Where(row=>row!=null).Sum(row=>Mathf.Max(0,row.count)));
                    roster.species=species.Append(eye).ToArray();
                }
                eye.prefab=model;
                eye.animatorOverride=null;
                eye.avatar=null;
                eye.idle=clips[0];
                eye.patrol=clips[1];
                eye.chase=clips[2];
                eye.attack=clips[3];
                if(material!=null) eye.materialOverride=material;
                EditorUtility.SetDirty(roster);
            }
        }
        if(material==null)
            Debug.LogWarning("Chưa có vật liệu gốc One_Eye. Import gói One_Eye_Monster hoặc gán One_Eye.mat trong Map002 Hunt/Map Monster Roster.",hunt);
        EditorSceneManager.MarkSceneDirty(stage.gameObject.scene);
        Selection.activeGameObject=stage.gameObject;
        if(map.HasBuiltLayout) stage.BuildEditorPreview();
    });

    private static AnimationClip[] LoadFourClips(string path)
    {
        var found=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();
        return new[]{"Idle","Walk","Run","Attack"}.Select(name=>found.FirstOrDefault(clip=>
            clip.name.EndsWith("Map002_"+name,StringComparison.OrdinalIgnoreCase))).ToArray();
    }

    private static void RemoveUnusedRootComponents(Map002 map)
    {
        var round = map.GetComponent<Map002Round>();
        var gameplay = map.GetComponent<Map002Gameplay>();
        if (round == null || !round.enabled || gameplay == null || !gameplay.enabled) return;

        var escape = map.GetComponent<Map002Escape>();
        if (escape != null) Undo.DestroyObjectImmediate(escape);

        var animation = map.GetComponent<AnimationPlayer>();
        if (animation == null || map.GetComponent<Animator>() != null) return;

        var serialized = new SerializedObject(animation);
        var animator = serialized.FindProperty("animator");
        var pivot = serialized.FindProperty("modelPivot");
        if (animator != null && pivot != null &&
            animator.objectReferenceValue == null && pivot.objectReferenceValue == null)
            Undo.DestroyObjectImmediate(animation);
    }

    private static void RequireGeometry(Map002 map)
    {
        if (!map.HasBuiltLayout)
            throw new InvalidOperationException("Chọn Xây dựng Map002 trước khi cập nhật.");
    }

    private static void Run(Action<Map002, Map002Stage> action)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null) return;
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;
        var selected = Selection.activeGameObject;
        var map = selected != null && selected.scene == scene ? selected.GetComponentInParent<Map002>() : null;
        if (map == null)
            map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Map002>(true)).FirstOrDefault();
        if (map == null)
        {
            EditorUtility.DisplayDialog("Map002", "Mở scene Map002 có component Map002.", "Đóng");
            return;
        }

        try
        {
            var stage=Map002GameplayEditor.EnsureInstallation(map);
            action(map,stage);
            Selection.activeGameObject=map.gameObject;
            SceneView.RepaintAll();
        }
        catch (Exception error)
        {
            Debug.LogException(error,map);
        }
    }
}

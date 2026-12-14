using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PressurePump.MapOne;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PressurePump.Rooms
{
    [CustomEditor(typeof(MapMonsterRoster))]
    public sealed class MapMonsterRosterEditor : Editor
    {
        [MenuItem("Tools/Pressure Pump/Quái vật/Cài bảng quái vào scene đang mở")]
        private static void AddToActiveScene()
        {
            var scene=SceneManager.GetActiveScene();
            if(!scene.IsValid()||!scene.isLoaded) return;
            var map=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonoBehaviour>(true))
                .FirstOrDefault(c=>c is Map001Stage or global::Map002 or global::Map003);
            if(map==null)
            {
                EditorUtility.DisplayDialog("Bảng quái vật","Mở scene Map001, Map002 hoặc Map003 rồi chạy công cụ này.","Đóng");
                return;
            }
            string id=map is Map001Stage?"Map001":map is global::Map002?"Map002":"Map003";
            var roster=map.GetComponent<MapMonsterRoster>();
            if(roster==null)
            {
                roster=Undo.AddComponent<MapMonsterRoster>(map.gameObject);
                roster.previewSeed=id=="Map001"?3612:id=="Map002"?2002:3003;
                roster.species=InitialTypes(map,id);
                EditorUtility.SetDirty(roster);
                EditorSceneManager.MarkSceneDirty(scene);
            }
            if(map is Map001Stage) Map001PreviewEditor.SchedulePreview();
            Selection.activeGameObject=roster.gameObject;
            MapMonsterPreviewLifecycle.Refresh();
        }

        private static MapMonsterRoster.Species[] InitialTypes(MonoBehaviour map,string id)
        {
            var spec=MapMonsterRoster.DefaultFor(id);
            if(map is Map001Stage map1&&map1.Monsters!=null)
            {
                var previous=map1.Monsters;
                spec.prefab=previous.monsterPrefab;
                spec.count=previous.monsterCount;
                spec.scale=previous.monsterScale;
                spec.patrolSpeed=previous.monsterPatrolSpeed;
                spec.chaseSpeed=previous.monsterChaseSpeed;
                // Legacy Map001 scenes serialized a hearing radius. Newer Hunt scripts use map-wide hearing.
                var legacyRange=new SerializedObject(previous).FindProperty("hearingDistance");
                if(legacyRange!=null && legacyRange.propertyType==SerializedPropertyType.Float)
                    spec.hearingRange=legacyRange.floatValue;
                spec.spawnPoints=previous.monsterMarkers;
            }
            else
            {
                var content=global::PressurePump.Rooms.RoundContent.LoadConfigured();
                var anchor=map.GetComponent<RoundMapAnchors>();
                var previous=anchor!=null&&anchor.monstersOverride?.Length>0?
                    anchor.monstersOverride:content?.FindLevel(id)?.creatures;
                var types=previous?.Where(value=>value!=null).Select(value=>
                    MapMonsterRoster.FromLegacy(value,id,content!=null?content.watchDistance:100)).ToArray();
                if(types?.Length>0)
                {
                    if(id=="Map003"&&(anchor==null||anchor.monstersOverride?.Length==0||
                        anchor.monstersOverride==null)&&types.Length==1) types[0].count=14;
                    if(types.Length==1) FillDefaultPrefab(types[0],id);
                    foreach(var type in types) FindClips(type);
                    return types;
                }
            }
            FillDefaultPrefab(spec,id);
            FindClips(spec);
            return new[]{spec};
        }

        private static void FillDefaultPrefab(MapMonsterRoster.Species spec,string id)
        {
            if(spec.prefab!=null) return;
            string folder="Assets/Characters/Monsters/"+id;
            if(!AssetDatabase.IsValidFolder(folder)) return;
            var paths=AssetDatabase.FindAssets("t:GameObject",new[]{folder}).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            var first=paths.FirstOrDefault(path=>path.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase))??
                paths.FirstOrDefault(path=>path.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase));
            if(first!=null) spec.prefab=AssetDatabase.LoadAssetAtPath<GameObject>(first);
        }

        public override void OnInspectorGUI()
        {
            var roster = (MapMonsterRoster)target;
            if (roster.GetComponent<global::Map003Monster>() != null)
            {
                EditorGUILayout.HelpBox("Chỉnh quái của Map003 trong component Map003 Monster.", MessageType.Info);
                return;
            }
            if(DrawDefaultInspector()&&!Application.isPlaying) MapMonsterPreviewLifecycle.Schedule();
            if(Application.isPlaying) return;
            if(GUILayout.Button("Dò clip còn thiếu từ prefab / FBX"))
            {
                Undo.RecordObject(roster,"Dò clip quái vật");
                foreach(var type in roster.species??Array.Empty<MapMonsterRoster.Species>())
                    if(type!=null) FindClips(type);
                EditorUtility.SetDirty(roster);
                EditorSceneManager.MarkSceneDirty(roster.gameObject.scene);
                MapMonsterPreviewLifecycle.Schedule();
            }
            if(GUILayout.Button("Dựng lại hình quái trong Scene"))
                MapMonsterPreviewLifecycle.Refresh();
        }

        private static void FindClips(MapMonsterRoster.Species spec)
        {
            if(spec.prefab==null) return;
            string path=AssetDatabase.GetAssetPath(spec.prefab);
            if(string.IsNullOrEmpty(path)) return;
            var clips=new List<AnimationClip>();
            var controller=spec.prefab.GetComponentInChildren<Animator>(true);
            if(controller!=null)
            {
                if(spec.avatar==null) spec.avatar=controller.avatar;
                if(controller.runtimeAnimatorController!=null)
                    clips.AddRange(controller.runtimeAnimatorController.animationClips);
            }

            foreach(string source in AssetDatabase.GetDependencies(path,true).Append(path).Distinct())
            {
                string ext=Path.GetExtension(source).ToLowerInvariant();
                if(ext!=".fbx"&&ext!=".anim") continue;
                foreach(var item in AssetDatabase.LoadAllAssetsAtPath(source))
                {
                    if(item is AnimationClip clip&&!clip.legacy&&!clip.name.StartsWith("__preview__",StringComparison.Ordinal)) clips.Add(clip);
                    if(spec.avatar==null&&item is Avatar avatar&&avatar.isValid) spec.avatar=avatar;
                }
            }
            spec.idle=spec.idle??Pick(clips,"idle","stand");
            spec.patrol=spec.patrol??Pick(clips,"walk","patrol");
            spec.chase=spec.chase??Pick(clips,"run","sprint","chase","jog");
            spec.attack=spec.attack??Pick(clips,"attack","bite","claw","punch","grab");
            spec.watched=spec.watched??Pick(clips,"freeze","watched","frozen");
        }

        private static AnimationClip Pick(List<AnimationClip> clips,params string[] terms)
        {
            foreach(string term in terms)
            {
                var exact=clips.FirstOrDefault(c=>c!=null&&c.name.Equals(term,StringComparison.OrdinalIgnoreCase));
                if(exact!=null) return exact;
            }
            foreach(string term in terms)
            {
                var similar=clips.FirstOrDefault(c=>c!=null&&c.name.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
                if(similar!=null) return similar;
            }
            return null;
        }
    }

    [InitializeOnLoad]
    internal static class MapMonsterPreviewLifecycle
    {
        static MapMonsterPreviewLifecycle()
        {
            EditorSceneManager.sceneOpened+=(_,__)=>Schedule();
            EditorApplication.playModeStateChanged+=change=>
            {
                if(change==PlayModeStateChange.ExitingEditMode)
                    foreach(var roster in Rosters()) roster.ClearPreview();
                if(change==PlayModeStateChange.EnteredEditMode) Schedule();
            };
            Undo.undoRedoPerformed+=Schedule;
            Schedule();
        }
        internal static void Schedule()
        {
            EditorApplication.delayCall-=Refresh;
            EditorApplication.delayCall+=Refresh;
        }
        internal static void Refresh()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach(var roster in Rosters())
                if(roster.GetComponent<global::Map003>()==null) roster.RebuildPreview();
            SceneView.RepaintAll();
        }
        private static IEnumerable<MapMonsterRoster> Rosters()
        {
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var scene=SceneManager.GetSceneAt(i);
                if(!scene.IsValid()||!scene.isLoaded) continue;
                foreach(var root in scene.GetRootGameObjects())
                    foreach(var roster in root.GetComponentsInChildren<MapMonsterRoster>())
                        yield return roster;
            }
        }
    }
}

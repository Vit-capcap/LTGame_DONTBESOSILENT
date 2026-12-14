using System.Collections.Generic;
using System.IO;
using System.Linq;
using PressurePump.WorkerTools;
using PressurePump.Hub;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PressurePump.Rooms
{
    internal static class PreparePressurePump
    {
        private const string Source="Assets/Characters/Players/PolyMolly/factory-worker_u1oyhu/factory-worker_u1oyhu.prefab";
        private const string Content=global::PressurePump.Rooms.RoundContent.AssetPath;

        [MenuItem("Tools/Pressure Pump/Chuẩn bị dự án")]
        private static void Run()
        {
            if(EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var avatar=Find("FactoryWorker_MainHub");
            var player=Find("FactoryWorker_Player");
            if(avatar==null || player==null)
            {
                Selection.activeObject=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
                if(Selection.activeObject==null)
                {
                    Debug.LogError("Thiếu prefab Poly Molly. Chạy Tools > Poly Molly > Rebuild prefabs trước.");
                    return;
                }
                FactoryWorkerBuilder.Build();
                avatar=Find("FactoryWorker_MainHub");
                player=Find("FactoryWorker_Player");
            }
            if(avatar==null || player==null)return;
            var asset=AssetDatabase.LoadAssetAtPath<RoundContent>(Content);
            if(asset==null)
            {
                if(!AssetDatabase.IsValidFolder("Assets/Scripts/Rooms/Resources"))
                    AssetDatabase.CreateFolder("Assets/Scripts/Rooms","Resources");
                asset=ScriptableObject.CreateInstance<RoundContent>();
                AssetDatabase.CreateAsset(asset,Content);
            }
            Undo.RecordObject(asset,"Chuẩn bị asset trận");
            if(asset.avatarPrefab==null)asset.avatarPrefab=avatar;
            if(asset.playerPrefab==null)asset.playerPrefab=player;
            EditorUtility.SetDirty(asset);

            const string path="Assets/Scenes/MainHub.unity";
            var hubScene=EditorSceneManager.GetSceneByPath(path);
            bool opened=!hubScene.IsValid() || !hubScene.isLoaded;
            if(opened) hubScene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            LinkMainHub(hubScene,avatar);
            EditorSceneManager.SaveScene(hubScene);
            if(opened) EditorSceneManager.CloseScene(hubScene,true);

            var desired=new[]{"Auth","MainHub","Lobby","Map001","Map002","Map003","Result"}
                .Select(name=>$"Assets/Scenes/{name}.unity").Where(File.Exists).ToArray();
            var old=EditorBuildSettings.scenes.Where(scene=>!desired.Contains(scene.path));
            EditorBuildSettings.scenes=desired.Select(path=>new EditorBuildSettingsScene(path,true)).Concat(old).ToArray();
            AssetDatabase.SaveAssets();
#if !ENABLE_LEGACY_INPUT_MANAGER
            Debug.LogWarning("Bật Edit > Project Settings > Player > Active Input Handling = Both rồi khởi động lại Unity để Lobby và Túi đồ nhận thao tác.");
#endif
            Debug.Log("Đã đặt prefab và đăng ký Auth, MainHub, Lobby, 3 map, Result. Nếu dùng Build Profile riêng, kiểm tra Scenes In Build của profile đó.",asset);
        }

        private static GameObject Find(string label)
        {
            foreach(string guid in AssetDatabase.FindAssets(label+" t:Prefab"))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                if(Path.GetFileNameWithoutExtension(path)==label)
                    return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            return null;
        }

        private static void LinkMainHub(UnityEngine.SceneManagement.Scene scene,GameObject avatar)
        {
            var stage=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MainHubStage>(true)).FirstOrDefault();
            if(stage==null || stage.CharacterPrefab!=null)return;
            Undo.RecordObject(stage,"Gán Factory Worker");
            var properties=new SerializedObject(stage);
            properties.FindProperty("characterPrefab").objectReferenceValue=avatar;
            properties.ApplyModifiedProperties();
            if(stage.CanReplaceCharacter)
            {
                Undo.RecordObject(stage.BaseModel,"Tắt mô hình mẫu");
                var instance=stage.ReplaceCharacterInScene((prefab,parent)=>PrefabUtility.InstantiatePrefab(prefab,parent) as GameObject);
                if(instance!=null) Undo.RegisterCreatedObjectUndo(instance,"Đặt Factory Worker");
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}

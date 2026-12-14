using System;
using System.Linq;
using PressurePump.MapTwo;
using PressurePump.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Map002OneEyeClipsEditor
{
    private const string Menu="Tools/Pressure Pump/Quái vật/Map002/Tạo 4 file Animation cho One Eye";
    private static readonly string[] RotationProperties=
        { "m_LocalRotation.x","m_LocalRotation.y","m_LocalRotation.z","m_LocalRotation.w" };
    private static readonly string[] PositionProperties=
        { "m_LocalPosition.x","m_LocalPosition.y","m_LocalPosition.z" };

    [MenuItem(Menu,true)]
    private static bool CanGenerate()=>!EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(Menu)]
    private static void Generate()
    {
        var hunt=FindHunt();
        var selected=Selection.activeObject as GameObject;
        var model=selected!=null&&EditorUtility.IsPersistent(selected)&&Map002OneEyeMotion.MatchesModel(selected.name)
            ? selected : hunt!=null&&hunt.monsterPrefab!=null&&Map002OneEyeMotion.MatchesModel(hunt.monsterPrefab.name)
                ? hunt.monsterPrefab : null;
        if(model==null)
        {
            EditorUtility.DisplayDialog("Hoạt ảnh One Eye",
                "Chọn prefab One_Eye hoặc FBX One_Eye_Map002 trong Project rồi chạy lại lệnh.","OK");
            return;
        }

        string modelPath=AssetDatabase.GetAssetPath(model);
        string guid=AssetDatabase.AssetPathToGUID(modelPath);
        if(string.IsNullOrEmpty(guid)) return;
        var instance=UnityEngine.Object.Instantiate(model);
        instance.hideFlags=HideFlags.HideAndDontSave;
        try
        {
            foreach(var animator in instance.GetComponentsInChildren<Animator>(true)) animator.enabled=false;
            var motion=Map002OneEyeMotion.Bind(instance.transform);
            if(motion==null)
            {
                EditorUtility.DisplayDialog("Hoạt ảnh One Eye",
                    "Không tìm đủ xương của One Eye. Chọn FBX gốc trong Project, vào Rig và tắt Optimize Game Objects.","OK");
                return;
            }
            const string root="Assets/Map002Assets";
            EnsureFolder("Assets","Map002Assets");
            EnsureFolder(root,"OneEye");
            string folderName="Clips_"+guid.Substring(0,8);
            EnsureFolder(root+"/OneEye",folderName);
            string folder=root+"/OneEye/"+folderName;
            var states=(Map002OneEyeMotion.State[])Enum.GetValues(typeof(Map002OneEyeMotion.State));
            var clips=new AnimationClip[states.Length];
            foreach(var state in states)
            {
                string clipName="OneEye_"+state;
                string path=folder+"/"+clipName+".anim";
                var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if(clip==null)
                {
                    clip=BuildClip(instance.transform,motion,state,clipName);
                    AssetDatabase.CreateAsset(clip,path);
                }
                clips[(int)state]=clip;
            }

            AssignClips(hunt,model,clips);
            AssetDatabase.SaveAssets();
            Selection.activeObject=AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder);
            EditorGUIUtility.PingObject(Selection.activeObject);
            Debug.Log("Đã lưu bốn file Animation riêng của One Eye trong "+folder+".");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    private static AnimationClip BuildClip(Transform root,Map002OneEyeMotion motion,
        Map002OneEyeMotion.State state,string clipName)
    {
        const int frameRate=30;
        float duration=Map002OneEyeMotion.Duration(state);
        int frames=Mathf.Max(1,Mathf.CeilToInt(duration*frameRate));
        var clip=new AnimationClip { name=clipName, frameRate=frameRate };
        var rotations=motion.Bones.Select(bone=>NewCurves(4)).ToArray();
        var position=NewCurves(3);
        for(int frame=0;frame<=frames;frame++)
        {
            float phase=frame/(float)frames;
            float time=phase*duration;
            motion.Apply(state,phase);
            for(int bone=0;bone<motion.Bones.Count;bone++)
            {
                Quaternion rotation=motion.Bones[bone].localRotation;
                for(int channel=0;channel<4;channel++)
                    rotations[bone][channel].AddKey(time,rotation[channel]);
            }
            var hipAt=motion.Hip.localPosition;
            for(int channel=0;channel<3;channel++) position[channel].AddKey(time,hipAt[channel]);
        }

        for(int bone=0;bone<motion.Bones.Count;bone++)
            SetCurves(clip,root,motion.Bones[bone],RotationProperties,rotations[bone]);
        SetCurves(clip,root,motion.Hip,PositionProperties,position);
        clip.EnsureQuaternionContinuity();
        var settings=AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime=state!=Map002OneEyeMotion.State.Attack;
        AnimationUtility.SetAnimationClipSettings(clip,settings);
        return clip;
    }

    private static AnimationCurve[] NewCurves(int count)
    {
        var curves=new AnimationCurve[count];
        for(int i=0;i<count;i++) curves[i]=new AnimationCurve();
        return curves;
    }

    private static void SetCurves(AnimationClip clip,Transform root,Transform bone,string[] properties,AnimationCurve[] curves)
    {
        string path=AnimationUtility.CalculateTransformPath(bone,root);
        for(int channel=0;channel<properties.Length;channel++)
        {
            var binding=EditorCurveBinding.FloatCurve(path,typeof(Transform),properties[channel]);
            AnimationUtility.SetEditorCurve(clip,binding,curves[channel]);
        }
    }

    private static void AssignClips(Map002Hunt hunt,GameObject model,AnimationClip[] clips)
    {
        if(hunt==null) return;
        if(hunt.monsterPrefab==null || hunt.monsterPrefab==model)
        {
            Undo.RecordObject(hunt,"Gán bốn hoạt ảnh One Eye");
            hunt.monsterPrefab=model;
            hunt.idleClip=clips[0];
            hunt.patrolClip=clips[1];
            hunt.chaseClip=clips[2];
            hunt.attackClip=clips[3];
            EditorUtility.SetDirty(hunt);
        }

        var roster=hunt.GetComponent<MapMonsterRoster>();
        if(roster!=null&&roster.useSceneRoster)
        {
            var eye=(roster.species??Array.Empty<MapMonsterRoster.Species>())
                .FirstOrDefault(row=>row!=null&&row.prefab==model);
            if(eye!=null)
            {
                Undo.RecordObject(roster,"Gán hoạt ảnh One Eye trong roster");
                eye.idle=clips[0];
                eye.patrol=clips[1];
                eye.chase=clips[2];
                eye.attack=clips[3];
                EditorUtility.SetDirty(roster);
            }
        }
        EditorSceneManager.MarkSceneDirty(hunt.gameObject.scene);
    }

    private static void EnsureFolder(string parent,string folder)
    {
        if(!AssetDatabase.IsValidFolder(parent+"/"+folder)) AssetDatabase.CreateFolder(parent,folder);
    }

    private static Map002Hunt FindHunt()
    {
        var scene=SceneManager.GetActiveScene();
        if(!scene.IsValid()||!scene.isLoaded) return null;
        return scene.GetRootGameObjects()
            .SelectMany(root=>root.GetComponentsInChildren<Map002Hunt>(true)).FirstOrDefault();
    }
}

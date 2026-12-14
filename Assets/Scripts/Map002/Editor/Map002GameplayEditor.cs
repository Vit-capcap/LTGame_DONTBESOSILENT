using System.Linq;
using PressurePump.MapTwo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Map002GameplayEditor
{
    internal static Map002Stage EnsureInstallation(Map002 map)
    {
        var scene = map.gameObject.scene;
        var existing = map.GetComponent<Map002Stage>();
        if (existing != null && map.GetComponent<Map002Gameplay>() != null &&
            map.GetComponent<Map002Round>() != null &&
            !map.GetComponents<MonoBehaviour>().Any(component => component != null &&
                component.GetType().Namespace == "PressurePump.MapOne" && IsPreviousComponent(component.GetType().Name)))
            return existing;

        Undo.IncrementCurrentGroup();
        int group=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Gắn hệ thống Map002");
        if(map.GetComponent<Map002Gameplay>()==null) Undo.AddComponent<Map002Gameplay>(map.gameObject);
        // A scene saved from the preceding release may already have the marker, but lacks the new requirements.
        if(map.GetComponent<Map002Round>()==null) Undo.AddComponent<Map002Round>(map.gameObject);
        var old=map.GetComponents<MonoBehaviour>().Where(component=>component!=null&&
            component.GetType().Namespace=="PressurePump.MapOne"&&IsPreviousComponent(component.GetType().Name)).ToArray();
        foreach(var component in old)
        {
            string name=component.GetType().Name;
            var target=map.GetComponents<MonoBehaviour>().FirstOrDefault(candidate=>candidate!=null&&
                candidate.GetType().Name=="Map002"+name.Substring(6));
            if(target!=null) CopyTuning(component,target);
        }
        // Remove dependency owners before the components they require.
        foreach(var component in old.OrderBy(component=>component.GetType().Name switch
        {
            "Map001Round"=>0, "Map001Stage"=>1, _=>2
        }))
            Undo.DestroyObjectImmediate(component);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        return map.GetComponent<Map002Stage>();
    }

    private static bool IsPreviousComponent(string name)=>name is
        "Map001Round" or "Map001Stage" or "Map001Rules" or "Map001Items" or "Map001Hunt" or
        "Map001ActionAudio" or "Map001Hud" or "Map001Lighting" or "Map001Water" or
        "Map001Fog" or "Map001Pillars" or "Map001Blocks" or "Map001Objectives";

    private static void CopyTuning(MonoBehaviour source,MonoBehaviour target)
    {
        Undo.RecordObject(target,"Chuyển thiết lập Map002");
        var from=new SerializedObject(source);
        var to=new SerializedObject(target);
        var property=from.GetIterator();
        bool enterChildren=true;
        while(property.NextVisible(enterChildren))
        {
            enterChildren=false;
            if(property.name.StartsWith("m_",System.StringComparison.Ordinal)) continue;
            var receiver=to.FindProperty(property.propertyPath);
            if(receiver==null||receiver.propertyType!=property.propertyType) continue;
            if(property.isArray&&property.propertyType!=SerializedPropertyType.String)
                continue;
            if(property.propertyType!=SerializedPropertyType.Generic)
                to.CopyFromSerializedProperty(property);
        }
        to.ApplyModifiedProperties();
    }

}

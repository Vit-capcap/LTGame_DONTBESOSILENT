using UnityEditor;

internal sealed class Map002OneEyeImporter : AssetPostprocessor
{
    internal const string ModelPath = "Assets/Map002Assets/OneEye/One_Eye_Map002.fbx";
    internal const string MaterialGuid = "491286cc1bcfe764fa6c5f9e610e95f4";

    private void OnPreprocessModel()
    {
        if(assetPath!=ModelPath) return;
        var importer=(ModelImporter)assetImporter;
        importer.animationType=ModelImporterAnimationType.Generic;
        importer.importAnimation=true;
        importer.optimizeGameObjects=false;
    }

    private void OnPreprocessAnimation()
    {
        if(assetPath!=ModelPath) return;
        var importer=(ModelImporter)assetImporter;
        if(importer.clipAnimations.Length!=0) return;
        var clips=importer.defaultClipAnimations;
        if(clips.Length==0) return;
        foreach(var clip in clips)
            clip.loopTime=!(clip.takeName??clip.name??"").EndsWith("_Attack",System.StringComparison.OrdinalIgnoreCase);
        importer.clipAnimations=clips;
    }
}

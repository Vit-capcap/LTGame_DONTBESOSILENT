using UnityEngine;
#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using PressurePump.Rooms;
using UnityEngine.Rendering;
#endif

public partial class Map003
{
    private const string ActorPreviewName = "Generated Players - Monsters";
    private const string LegacyActorPreviewName = "Xem trước · người chơi và quái Map003";
    [Header("Xem trước toàn cảnh")]
    [SerializeField] private bool previewOnSceneOpen=true;
    [SerializeField] private bool previewPlayers=true;
    [SerializeField] private bool previewMonsters=true;
    [SerializeField] private string[] previewOutfits={"001","002","003","004"};
    [SerializeField] private GameObject previewPlayerPrefab;

    public void ClearScenePreview()
    {
#if UNITY_EDITOR
        RestorePreviewVisibility();
#endif
        GetComponent<Map003Items>()?.ClearPickupPreview();
        RemovePreviewRoot(transform.Find(ActorPreviewName));
        RemovePreviewRoot(transform.Find(LegacyActorPreviewName));
        RemovePreviewRoot(transform.Find("Generated Player - Monster"));
    }

    internal Transform RuntimeActorGroup(string name)
    {
        var root = transform.Find(ActorPreviewName);
        if (root == null || !root.gameObject.activeSelf)
            root = Marker(ActorPreviewName, transform, Vector3.zero);
        var group = root.Find(name);
        return group != null ? group : Marker(name, root, Vector3.zero);
    }

    private void RemovePreviewRoot(Transform root)
    {
        if (root == null) return;
        root.gameObject.SetActive(false);
        if (Application.isPlaying) Destroy(root.gameObject);
        else DestroyImmediate(root.gameObject);
    }

#if UNITY_EDITOR
    private readonly List<GameObject> previewHidden=new List<GameObject>();

    public void RefreshScenePreviewOnOpen()
    {
        if (!HasBuiltMap || builtMapVersion != MapVersion || !previewOnSceneOpen) return;
        ShowScenePreview();
        ShowHudPreview();
    }

    public void RestorePreviewVisibility()
    {
        if(previewHidden.Count==0) return;
        var visibility=UnityEditor.SceneVisibilityManager.instance;
        foreach(var target in previewHidden)
            if(target!=null) visibility.Show(target,false);
        previewHidden.Clear();
        UnityEditor.SceneView.RepaintAll();
    }

    public void ShowAllFloors()
    {
        if (!EnsurePreviewGeometry()) return;
        ShowScenePreview();
        var view = UnityEditor.SceneView.lastActiveSceneView;
        if (view != null)
        {
            var center = generatedRoot.TransformPoint(Point(1, new Vector2Int(Columns / 2, Rows / 2)));
            view.LookAt(center, generatedRoot.rotation * Quaternion.Euler(49f,30f,0f), Mathf.Max(Columns, Rows) * Cell * .8f);
        }
    }

    public bool EnsurePreviewGeometry()
    {
        if (Application.isPlaying || UnityEditor.EditorUtility.IsPersistent(this)) return false;
        if (!HasBuiltMap || builtMapVersion != MapVersion) UpdateInScene();
        return HasBuiltMap && builtMapVersion == MapVersion;
    }

    public void ShowPreviewFloor(int floor)
    {
        if(Application.isPlaying || !HasBuiltMap || floor < 0 || floor >= Levels) return;
        RestorePreviewVisibility();
        float height=floor*LevelStep;
        var visibility=UnityEditor.SceneVisibilityManager.instance;
        var actors=transform.Find(ActorPreviewName);
        HideOtherFloors(generatedRoot);
        var center = generatedRoot.TransformPoint(Point(floor, new Vector2Int(Columns / 2, Rows / 2)));
        var view = UnityEditor.SceneView.lastActiveSceneView;
        if (view != null)
            view.LookAt(center, generatedRoot.rotation * Quaternion.Euler(90f,0f,0f), Mathf.Max(Columns, Rows) * Cell * .76f, true);
        if(actors!=null) HideOtherFloors(actors);
        var itemHierarchy = ItemSettings?.ItemHierarchy;
        if (itemHierarchy != null) HideOtherFloors(itemHierarchy);
        UnityEditor.SceneView.RepaintAll();

        void HideOtherFloors(Transform root)
        {
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var target=renderer.gameObject;
                float y=generatedRoot.InverseTransformPoint(renderer.bounds.center).y;
                bool outside=y<height-.8f||y>height+LevelStep-.8f;
                if((!outside&&!target.name.StartsWith("Trần",StringComparison.Ordinal))||visibility.IsHidden(target,false))
                    continue;
                visibility.Hide(target,false);
                previewHidden.Add(target);
            }
        }
    }

    public void ShowScenePreview()
    {
        if(Application.isPlaying || UnityEditor.EditorUtility.IsPersistent(this)) return;
        if(!HasBuiltMap || builtMapVersion!=MapVersion)
        {
            Debug.LogWarning("Map003: bấm Dựng lại Map003 trước khi xem toàn cảnh.",this);
            return;
        }
        EnsureMapSystems();
        RefreshSpawnMarkers();
        ClearScenePreview();
        if (generatedRoot.name == "Generated Map 003")
        {
            UnityEditor.Undo.RecordObject(generatedRoot.gameObject, "Đổi tên nhóm địa hình Map003");
            generatedRoot.name = GeneratedMapName;
        }
        UnityEditor.Undo.RecordObject(ItemSettings,"Cập nhật danh sách vật phẩm Map003");
        ItemSettings.UpgradeEquipment();
        ItemSettings.ShowPickupPreview();
        ApplyAppearance();
        var root=Marker(ActorPreviewName,transform,Vector3.zero);
        root.gameObject.hideFlags=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild;
        try
        {
            var playersRoot = Marker("Generated Players", root, Vector3.zero);
            var monstersRoot = Marker("Generated Monsters", root, Vector3.zero);
            if (previewPlayers) BuildPreviewPlayers(playersRoot);
            if (previewMonsters) BuildPreviewMonsters(monstersRoot);
            foreach(var node in root.GetComponentsInChildren<Transform>(true))
                node.gameObject.hideFlags|=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild;
        }
        catch
        {
            ClearScenePreview();
            throw;
        }
        UnityEditor.SceneView.RepaintAll();
    }

    private void BuildPreviewPlayers(Transform group)
    {
        var content=global::PressurePump.Rooms.RoundContent.LoadConfigured();
        for(int i=0;i<spawnPoints.Length;i++)
        {
            var node=Marker($"Người chơi {i+1:00}",group,Vector3.zero);
            node.SetPositionAndRotation(spawnPoints[i].position,spawnPoints[i].rotation);
            string id=previewOutfits!=null&&i<previewOutfits.Length?previewOutfits[i]:null;
            var character=CharacterSettings.Find(id);
            GameObject prefab=previewPlayerPrefab??character?.prefab??content?.avatarPrefab??content?.playerPrefab;
            if(prefab!=null)
            {
                var model=Instantiate(prefab,node,false);
                if(previewPlayerPrefab==null&&character?.prefab!=null)
                {
                    model.transform.localScale*=Mathf.Max(.01f,character.scale);
                    model.transform.localPosition+=character.offset;
                    model.transform.localRotation*=Quaternion.Euler(0,character.yawOffset,0);
                }
                foreach(var script in model.GetComponentsInChildren<Behaviour>(true)) script.enabled=false;
                foreach(var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
                foreach(var body in model.GetComponentsInChildren<Rigidbody>(true))
                {
                    body.isKinematic=true;
                    body.detectCollisions=false;
                }
                foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
                    if(renderer.shadowCastingMode==ShadowCastingMode.ShadowsOnly)
                        renderer.shadowCastingMode=ShadowCastingMode.On;
                model.SetActive(true);
            }
            else Box("Mẫu người chơi",node,Vector3.up*.9f,new Vector3(.65f,1.8f,.55f),Mat("Support"),false);
            Map003RoomPropLighting.Attach(node, this, false, false, Color.white);
            Label(node,Vector3.up*(2.2f+(i%2)*.3f),$"P{i+1}",Vector3.forward);
        }
    }

    private void BuildPreviewMonsters(Transform group)
    {
        var roster=GetComponent<MapMonsterRoster>();
        roster.ClearPreview();
        var tools = MonsterSettings;
        var species = tools.Types();
        var slots=MapMonsterRoster.Layout(species,PreviewSeed,Array.Empty<Vector3>(),this,roster);
        foreach(var slot in slots)
        {
            var actor=MonsterActor.Build(slot.type,group,slot.position,true);
            tools?.SamplePreview(slot.type,actor.gameObject);
            Label(actor.transform,Vector3.up*Mathf.Max(2.3f,slot.type.scale*2.25f),
                slot.type.label,Vector3.forward);
        }
    }
#endif
}

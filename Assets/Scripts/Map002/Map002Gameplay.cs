using System.Collections.Generic;
using PressurePump.MapTwo;
using UnityEngine;
using PressurePump.Player;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[RequireComponent(typeof(Map002),typeof(Map002Round))]
public sealed class Map002Gameplay : MonoBehaviour
{
    public const string Title = "Trạm lọc chìm";

    [Tooltip("Sáng 5 phút, tối 1 phút.")]
    public bool cycleLights = true;
    [Tooltip("Rải và giao nhiệm vụ cá nhân khi có vật phẩm mission được cấu hình.")]
    public bool spawnMissionItems = true;
    [Tooltip("Chỉ áp dụng khi quái Map002 nhận biết bằng tầm nhìn. Dùng ánh sáng để điều chỉnh tầm nhìn.")]
    public bool reactToLighting = true;
    [Tooltip("Độ sâu bổ sung của khu an toàn phía sau cửa, tính bằng mét.")]
    [Min(0)] public float safeExitRadius = 8;
    [Tooltip("Chừa chỗ đứng ngoài các bức tường và vật cản.")]
    [Min(.05f)] public float navigationClearance = .65f;

    [Tooltip("Các nhóm vật trang trí đặt tay ngoài cây Generated Decorations.")]
    public Transform[] extraSolidDecorations;

    private Map002 map;
    private readonly List<Vector2Int> walkable = new List<Vector2Int>();
    private readonly HashSet<Vector2Int> nodes = new HashSet<Vector2Int>();
    private readonly HashSet<Collider> sceneSolids = new HashSet<Collider>();
    private const int SamplesPerTile = 2;
    private readonly Collider[] blockers = new Collider[32];
    private readonly RaycastHit[] rayHits = new RaycastHit[32];
    private bool preparedForPreview;
    private float step;
    private int columns, rows;
    private Camera view;
    private ExitGateFrame exitFrame;
    private ExitGateSafety exitSafety;
    private Map002Visibility visibility;
    private float nextLightUpdate;
    private Light previousTorch;
    internal Transform Root { get; private set; }
    internal bool Initialized => Root != null;
    internal float Extent => Mathf.Max(columns,rows)*step;
    internal float WaterHeight => map.RoundWaterHeight;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Attach;
        SceneManager.sceneLoaded += Attach;
    }

    private static void Attach(Scene scene, LoadSceneMode mode)
    {
        foreach(var root in scene.GetRootGameObjects())
        foreach(var nativeMap in root.GetComponentsInChildren<Map002>())
        {
            if(nativeMap.GetComponent<Map002Gameplay>() == null)
                nativeMap.gameObject.AddComponent<Map002Gameplay>();
            if(nativeMap.GetComponent<Map002Round>() == null)
                nativeMap.gameObject.AddComponent<Map002Round>();
            // Ignore an old controller until the scene has been saved with the separate components.
            foreach(var script in nativeMap.GetComponents<MonoBehaviour>())
                if(script!=null && script.GetType().FullName=="PressurePump.MapOne.Map001Round")
                    script.enabled=false;
            return;
        }
    }

    internal bool Prepare(Map002Stage stage,bool preview=false)
    {
        if(Initialized&&preparedForPreview==preview) return true;
        preparedForPreview=preview;
        map = GetComponent<Map002>();
        walkable.Clear();
        nodes.Clear();
        Root = preview?map.PreviewLayout:map.RoundLayout;
        visibility = map.GetComponent<Map002Visibility>();
        if(Root == null || map.SharedExit == null || map.SharedSwitch == null || map.SpawnPoints.Count < 4)
        {
            Root = null;
            return false;
        }
        Vector3 gateFloor = Gate;
        Vector3 axis = Vector3.ProjectOnPlane(Exit - gateFloor, Root.up);
        Vector3 forward = axis.sqrMagnitude > .0001f ? axis.normalized : Root.forward;
        exitSafety = new ExitGateSafety(gateFloor, forward, Root.up, map.RoundCellSize,
            axis.magnitude + safeExitRadius, map.ExitFrameHeight);
        if (!preview && exitFrame == null)
        {
            map.HideLegacyExitSign();
            exitFrame = ExitGateFrame.Build(Root, gateFloor, forward, Root.up, map.RoundCellSize, map.ExitFrameHeight);
        }
        step = map.RoundCellSize / SamplesPerTile;
        columns = map.RoundColumns*SamplesPerTile;
        rows = map.RoundRows*SamplesPerTile;
        sceneSolids.Clear();
        foreach(var shape in Root.GetComponentsInChildren<Collider>(true))
            if(shape.enabled && !shape.isTrigger) stage.RegisterPlayerSolid(shape);
        foreach(var rootObject in gameObject.scene.GetRootGameObjects())
        foreach(var decorations in rootObject.GetComponentsInChildren<Map002Decorations>())
        {
            var decorationRoot=preview?decorations.PreviewDecorationRoot():decorations.PrepareSolidDecorationRoot();
            if(decorationRoot!=null) RegisterDecorationColliders(decorationRoot,stage);
        }
        foreach(var decorationRoot in extraSolidDecorations??System.Array.Empty<Transform>())
        {
            if(decorationRoot==null) continue;
            if(!preview) Map002Decorations.EnsureSolid(decorationRoot);
            RegisterDecorationColliders(decorationRoot,stage);
        }
        Physics.SyncTransforms();
        for(int y=0;y<rows;y++)
        for(int x=0;x<columns;x++)
        {
            if(!map.RoundTileAllowsMovement(x/SamplesPerTile,y/SamplesPerTile)) continue;
            var cell = new Vector2Int(x,y);
            if(BlockedAt(Point(cell)+Root.up*1.15f,navigationClearance)) continue;
            if (CrossesExit(Point(cell), Point(cell), navigationClearance)) continue;
            nodes.Add(cell);
            walkable.Add(cell);
        }
        if(walkable.Count >= 4) return true;
        Root = null;
        return false;
    }

    internal void ResetPreview()
    {
        if(!preparedForPreview) return;
        Root=null;
        nodes.Clear();
        walkable.Clear();
        sceneSolids.Clear();
        preparedForPreview=false;
    }

    internal IEnumerable<Vector2Int> Cells => walkable;
    internal bool Open(Vector2Int cell)=>nodes.Contains(cell);
    internal Vector3 Spawn(int slot)=>Ground(map.SpawnPoints[slot].position);
    internal Vector3 Exit => Ground(map.SharedExit.position);
    internal Vector3 Gate=>Ground(map.RoundGatePosition);
    internal Vector3 DefaultStation(int index)=>Ground(map.RoundDefaultStation(index));
    internal int NavigationColumns=>columns;
    internal int NavigationRows=>rows;
    internal bool GatePassable => map.RoundGatePassable;

    internal bool ProtectedExit(Vector3 at) => exitSafety.ContainsInterior(at);

    internal bool CrossesExit(Vector3 start, Vector3 end, float radius = .64f) =>
        exitSafety.BlocksMonster(start, end, radius);

    internal bool Wet(Vector3 at) => Root.InverseTransformPoint(at).y < WaterHeight+.12f && map.IsWet(at);

    internal Vector3 Ground(Vector3 at)
    {
        var p = Root.InverseTransformPoint(at);
        p.y=map.RoundGroundHeight(p);
        return Root.TransformPoint(p);
    }

    internal Vector2Int Cell(Vector3 at)
    {
        Vector3 p = Root.InverseTransformPoint(at);
        return new Vector2Int(Mathf.FloorToInt(p.x/step+columns*.5f),Mathf.FloorToInt(rows*.5f-p.z/step));
    }

    internal Vector3 Point(Vector2Int index)=>Ground(Root.TransformPoint(new Vector3(
        (index.x+.5f-columns*.5f)*step,0,(rows*.5f-index.y-.5f)*step)));

    internal bool Traverse(Vector3 start,Vector3 end,float radius)
    {
        Vector3 from = Ground(start)+Root.up*1.15f;
        Vector3 delta = Ground(end)+Root.up*1.15f-from;
        if(delta.sqrMagnitude<.001f) return !BlockedAt(from,radius);
        float distance = delta.magnitude;
        int count = Physics.SphereCastNonAlloc(from,radius,delta/distance,rayHits,distance,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        if(count == rayHits.Length)
        {
            foreach(var hit in Physics.SphereCastAll(from,radius,delta/distance,distance,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
                if(IsLayoutCollider(hit.collider)) return false;
            return true;
        }
        for(int i=0;i<count;i++) if(IsLayoutCollider(rayHits[i].collider)) return false;
        return true;
    }

    private bool BlockedAt(Vector3 end,float radius)
    {
        int count = Physics.OverlapSphereNonAlloc(end,radius,blockers,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        for(int i=0;i<count;i++) if(IsLayoutCollider(blockers[i])) return true;
        return count==blockers.Length;
    }

    private void RegisterDecorationColliders(Transform root,Map002Stage stage)
    {
        foreach(var collider in root.GetComponentsInChildren<Collider>())
        {
            if(!collider.enabled||collider.isTrigger) continue;
            sceneSolids.Add(collider);
            stage.RegisterPlayerSolid(collider);
        }
    }

    private bool IsLayoutCollider(Collider collider)=>collider!=null&&
        (collider.transform.IsChildOf(Root)||sceneSolids.Contains(collider));

    internal bool TryMapMarker(string kind,int keyNumber,int index,out Vector3 position)
    {
        position=default;
        int markerIndex = kind == "key" ? keyNumber-1 : index;
        var source = kind == "key" || kind.StartsWith("mission",System.StringComparison.Ordinal)
            ? map.SharedItems : kind=="coin" ? null : map.RoundSupportMarkers;
        if(source == null || markerIndex<0 || markerIndex>=source.Count || source[markerIndex]==null) return false;
        position = Ground(source[markerIndex].position);
        return !ProtectedExit(position)&&Traverse(position,position,.5f);
    }

    internal void UpdateClock(float elapsed)
    {
        if(cycleLights) map.SetRoundLightPower(Mathf.Max(0,elapsed)%360<300);
        else map.SetRoundLightPower(true);
    }

    internal float SightMultiplier(Vector3 target)
    {
        if(!reactToLighting) return 1;
        return visibility!=null ? visibility.RoundRangeMultiplier(map.RoundLightExposure(target)) : 1;
    }

    internal void SetCamera(Camera camera) { view=camera; map.SetRoundView(view,null); }
    internal void SetTorch(Light light)
    {
        if(!Initialized) return;
        if(previousTorch==light && Time.unscaledTime<nextLightUpdate) return;
        nextLightUpdate=Time.unscaledTime+.2f;
        previousTorch=light;
        map.SetRoundView(view,light);
    }

    internal void Ripple(Vector3 at,float strength)=>map.EmitRoundRipple(at,strength);
    internal void ShowGate(bool open)
    {
        map.ShowRoundGate(open);
        if (exitFrame != null) exitFrame.SetOpen(open && GatePassable);
    }
}

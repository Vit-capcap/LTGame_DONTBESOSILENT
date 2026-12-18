using PressurePump.Player;
using UnityEngine;


public partial class Map003
{
    private const string LegacyHudPreviewName = "Xem trước · HUD Map003";

    public void ClearHudPreview()
    {
        if (Application.isPlaying && HudOverlay != null && HudOverlay.IsBuilt && !HudOverlay.IsPreview) return;
        HudOverlay?.ForgetPreview();
        RemovePreviewRoot(transform.Find(Map003Hud.HubRootName));
        RemovePreviewRoot(transform.Find(LegacyHudPreviewName));
        RemovePreviewRoot(transform.Find("Generated Hub"));
    }

#if UNITY_EDITOR
    private bool buildingHudPreview;
    private const HideFlags HudPreviewFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;

    public void ShowHudPreview()
    {
        if (buildingHudPreview || Application.isPlaying || UnityEditor.EditorUtility.IsPersistent(this)) return;

        buildingHudPreview = true;
        try
        {
            EnsureMapSystems();
            RefreshSpawnMarkers();
            ClearHudPreview();
            var previewRoot = new GameObject(Map003Hud.HubRootName, typeof(RectTransform));
            previewRoot.hideFlags = HudPreviewFlags;
            previewRoot.transform.SetParent(transform, false);
            if(spawnPoints!=null && spawnPoints.Length>0 && spawnPoints[0]!=null)
            {
                var cameraNode=new GameObject("Camera xem trước hành lang",typeof(Camera));
                cameraNode.transform.SetParent(previewRoot.transform,false);
                Vector3 eye=spawnPoints[0].position+Vector3.up*(PlayerMovementCharaters.Current.standHeight-.16f);
                cameraNode.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(transform.right,Vector3.up));
                var camera=cameraNode.GetComponent<Camera>();
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.025f,.035f,.045f);
                camera.nearClipPlane=.07f;
                camera.farClipPlane=180f;
                camera.fieldOfView=67f;
                camera.depth=100f;
                ConfigurePlayerVision(camera);
            }
            var hud = EnsureHud();
            hud.Build(previewRoot.transform, true);
            var sample = PreviewHudData();
            foreach (var page in Map003Hud.MainPages)
            {
                hud.Open(page);
                hud.Draw(sample);
            }
            DrawHudPreview(hud, previewRoot.transform, sample);
        }
        finally
        {
            buildingHudPreview = false;
        }
    }

    public void RefreshHudPreviewKeys()
    {
        if (buildingHudPreview || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
        var hub = transform.Find(Map003Hud.HubRootName);
        if (hub == null) return;

        var hud = HudOverlay;
        if (hud == null || !hud.HasCompletePreview(hub))
        {
            ShowHudPreview();
            return;
        }

        DrawHudPreview(hud, hub, PreviewHudData());
    }

    private static void DrawHudPreview(Map003Hud hud, Transform hub, Map003Hud.Data sample)
    {
        if (!hud.HasCompletePreview(hub)) return;
        hud.Open(hud.previewPage);
        hud.Draw(sample);
        foreach (var node in hub.GetComponentsInChildren<Transform>(true))
            node.gameObject.hideFlags |= HudPreviewFlags;
    }

    private Map003Hud.Data PreviewHudData()
    {
        var sample = ItemSettings?.Find("mission1");
        return new Map003Hud.Data
        {
            monsterPortrait=GetComponent<Map003Monster>()?.portrait,
            monsterName=GetComponent<Map003Monster>()?.DisplayName,
            progress="CHÌA 0/3 · Cửa đóng",
            location=spawnPoints != null && spawnPoints.Length > 0 && spawnPoints[0] != null
                ? DescribePlayerLocation(spawnPoints[0].position) : "TẦNG 3  ·  Hành lang",
            clock=FormatTime(RoundTimeLimit)+"   ·   MẪU",
            controls=Controls?.GameplaySummary(true),
            mission=sample?.label??"Cầu chì máy bơm",
            missionKind="mission1",
            missionIcon=sample?.icon,
            messages=new[]{"Đồng đội: Tập trung ở trạm bơm."},
            bag=new[]
            {
                new Map003Hud.Item {kind="flashlight",name="Đèn pin",count=1,icon=ItemSettings?.Find("flashlight")?.icon},
                new Map003Hud.Item {kind="slippers",name="Dép",count=1,icon=ItemSettings?.Find("slippers")?.icon},
                new Map003Hud.Item {kind="map",name="Bản đồ",count=1,icon=ItemSettings?.Find("map")?.icon}
            },
            players=new[]
            {
                new Map003Hud.Player {slot=0,name="Người chơi (Bạn)",status="Còn sống"},
                new Map003Hud.Player {slot=1,name="Đồng đội 2",status="Đã chết",dead=true},
                new Map003Hud.Player {slot=2,name="Đồng đội 3",status="Còn sống"},
                new Map003Hud.Player {slot=3,name="Đồng đội 4",status="Đã thoát"}
            }
        };
    }

    public void FocusPreviewCorridor()
    {
        if(spawnPoints==null || spawnPoints.Length==0 || spawnPoints[0]==null) return;
        var view=UnityEditor.SceneView.lastActiveSceneView;
        var spawn=spawnPoints[0];
        // Look from the spawn corridor toward the east passage.
        var direction=transform.right;
        Vector3 pivot=spawn.position+Vector3.up*1.62f+direction*6f;
        if(view!=null) view.LookAt(pivot,Quaternion.LookRotation(direction,Vector3.up),4.5f);
    }
#endif
}

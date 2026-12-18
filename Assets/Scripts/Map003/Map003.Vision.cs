using PressurePump.Player;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class Map003
{
    [SerializeField, Tooltip("Dự phòng khi Characters chưa có bảng tầm nhìn chung.")]
    private PlayerVisionCharaters playerVision;
    private PlayerVisionCharaters VisionSettings => PlayerVisionCharaters.Resolve(playerVision);

    private float TorchVisionEnd => VisionSettings.Range(PlayerVisionCharaters.Profile.Flashlight);
    private readonly HashSet<PlayerSight> visionCameras = new HashSet<PlayerSight>();
    private bool savedVisionFog, previousFog;
    private readonly RaycastHit[] monsterSightHits = new RaycastHit[24];

    internal float VisionEnd => BaseVisionEnd(MapView != null ? MapView.transform.position : transform.position);

    private float BaseVisionEnd(Vector3 position)
    {
        if(IsVisionDarkRoom(position)) return Map003DarkRoomVisionCharaters.Range;
        var settings=VisionSettings;
        return settings.Range(circuitOn?PlayerVisionCharaters.Profile.Lit:PlayerVisionCharaters.Profile.Dark);
    }

    internal bool IsVisionDarkRoom(Vector3 position)
    {
        if (rooms == null) return false;
        foreach (var room in rooms)
            if (room != null && room.Contains(position)) return true;
        return false;
    }

    internal float VisionLimitAt(Vector3 position, Vector3 forward, Vector3 eyeToSample, bool usingTorch)
    {
        var actions = ItemActions;
        if (usingTorch && actions != null && actions.flashlightPower > 0f &&
            Vector3.Dot(forward, eyeToSample.normalized) >= Mathf.Cos(actions.TorchAngle * .5f * Mathf.Deg2Rad))
            return Mathf.Max(TorchVisionEnd,BaseVisionEnd(position));
        return BaseVisionEnd(position);
    }

    internal bool CanObserveMonster(Vector3 playerFeet, Vector3 eye, Vector3 forward,
        float verticalFov, float aspect, bool usingTorch, Vector3 monsterFeet, float eyeHeight, float radius)
    {
        forward = forward.normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        if (right.sqrMagnitude < .001f) right = Vector3.right;
        Vector3 up = Vector3.Cross(forward, right);
        float slope = Mathf.Tan(Mathf.Clamp(verticalFov, 10f, 150f) * Mathf.Deg2Rad * .5f);
        bool cloaked = IsVisionDarkRoom(monsterFeet + Vector3.up * .15f);
        Vector3 center = monsterFeet + Vector3.up * Mathf.Clamp(eyeHeight, .4f, 3f);
        return Visible(center) || Visible(center + right * radius) || Visible(center - right * radius) ||
            Visible(center + Vector3.up * radius);

        bool Visible(Vector3 point)
        {
            Vector3 offset = point - eye;
            float depth = Vector3.Dot(offset, forward);
            if (depth <= 0f) return false;
            float height = depth * slope;
            if (Mathf.Abs(Vector3.Dot(offset, right)) > height * aspect ||
                Mathf.Abs(Vector3.Dot(offset, up)) > height) return false;

            if (cloaked)
            {
                var actions = ItemActions;
                float torchRange = TorchVisionEnd;
                if (!usingTorch || actions == null || actions.flashlightPower <= 0f ||
                    offset.sqrMagnitude > torchRange * torchRange ||
                    Vector3.Dot(forward, offset.normalized) < Mathf.Cos(actions.TorchAngle * .5f * Mathf.Deg2Rad))
                    return false;
            }
            else
            {
                float range = VisionLimitAt(playerFeet, forward, offset, usingTorch);
                if (offset.sqrMagnitude > range * range) return false;
            }

            return MonsterSightClear(eye, point);
        }
    }

    private bool MonsterSightClear(Vector3 origin, Vector3 point)
    {
        Vector3 delta = point - origin;
        float distance = delta.magnitude;
        if (distance < .01f) return true;

        int mask = MonsterSettings?.sightBlockers.value ?? Physics.DefaultRaycastLayers;
        int count = Physics.RaycastNonAlloc(origin, delta / distance, monsterSightHits, distance, mask,
            QueryTriggerInteraction.Ignore);
        if (count == monsterSightHits.Length)
        {
            foreach (var hit in Physics.RaycastAll(origin, delta / distance, distance, mask, QueryTriggerInteraction.Ignore))
                if (BlocksView(hit.collider)) return false;
            return true;
        }
        for (int i = 0; i < count; i++)
            if (BlocksView(monsterSightHits[i].collider)) return false;
        return true;

        static bool BlocksView(Collider collider) => collider != null &&
            collider.GetComponentInParent<CharacterController>() == null && !Map003TestBots.IsBotBody(collider);
    }

    internal void ConfigurePlayerVision(Camera camera)
    {
        if (camera == null) return;
        var controller = camera.GetComponentInParent<CharacterController>();
        var motor = camera.GetComponentInParent<WorkerMotor>();
        Transform player = motor != null ? motor.transform : controller != null ? controller.transform : camera.transform;
        var attachedLamp = camera.GetComponentInChildren<Light>(true);
        camera.nearClipPlane = Mathf.Min(camera.nearClipPlane,.035f);
        visionCameras.Add(PlayerSight.Attach(camera,player,() => playerLamp != null && playerLamp.transform.IsChildOf(camera.transform) ? playerLamp : attachedLamp,() => this != null && circuitOn,
            () => this != null && player != null && IsVisionDarkRoom(player.position + Vector3.up*.15f),
            () => darkRoomBackground,
            () => VisionSettings));
    }

    private void SetMapVision()
    {
        if (SceneManager.GetActiveScene() != gameObject.scene || savedVisionFog) return;
        previousFog = RenderSettings.fog;
        savedVisionFog = true;
        ApplyVisionForCircuit();
    }

    private void UpdateVisionCameras()
    {
        visionCameras.RemoveWhere(sight => sight == null);
    }

    private void ApplyVisionForCircuit()
    {
        if (savedVisionFog && SceneManager.GetActiveScene() == gameObject.scene)
            RenderSettings.fog = false;
    }

    private void RestoreMapVision()
    {
        foreach (var sight in visionCameras)
            if (sight != null) sight.enabled = false;
        visionCameras.Clear();

        if (savedVisionFog && SceneManager.GetActiveScene() == gameObject.scene)
            RenderSettings.fog = previousFog;
        savedVisionFog = false;
    }
}

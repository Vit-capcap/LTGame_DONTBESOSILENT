using PressurePump.Player;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class Map003
{
    [SerializeField, Tooltip("Dự phòng khi Characters chưa có bảng tầm nhìn chung.")]
    private PlayerVisionCharaters playerVision;
    [SerializeField, Tooltip("Âm thanh hành động dùng chung với hai map trước.")]
    private PlayerAudioCharaters playerAudio;
    private PlayerVisionCharaters VisionSettings => PlayerVisionCharaters.Resolve(playerVision);

    private void BindPlayerAudio() => PlayerAudioCharaters.BindMap003(gameObject.scene, playerAudio);
    private void UnbindPlayerAudio() => PlayerAudioCharaters.UnbindMap003(gameObject.scene);
    private float TorchVisionEnd => VisionSettings.Range(PlayerVisionCharaters.Profile.Flashlight);
    private readonly HashSet<PlayerSight> visionCameras = new HashSet<PlayerSight>();
    private bool savedVisionFog, previousFog;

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

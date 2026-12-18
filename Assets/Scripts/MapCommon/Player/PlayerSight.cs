using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PressurePump.Player
{
    [DefaultExecutionOrder(-120)]
    internal sealed class PlayerSight : MonoBehaviour
    {
        private static readonly int SightRangeId = Shader.PropertyToID("_PlayerSceneFadeRange");
        private static readonly int EndColorId = Shader.PropertyToID("_PlayerVisionEndColor");
        private static readonly int RoomOpacityId = Shader.PropertyToID("_PlayerRoomOpacityByMeter");
        private static readonly int OriginId = Shader.PropertyToID("_PlayerVisionOrigin");
        private static readonly int ForwardId = Shader.PropertyToID("_PlayerVisionForward");
        private static readonly int TorchRangeId = Shader.PropertyToID("_PlayerTorchFadeRange");
        private static readonly int TorchPositionId = Shader.PropertyToID("_PlayerTorchPosition");
        private static readonly int TorchColorId = Shader.PropertyToID("_PlayerTorchColor");
        private static readonly int TorchDirectionId = Shader.PropertyToID("_PlayerTorchDirection");

        private readonly float[] roomOpacity = new float[Map003DarkRoomVisionCharaters.Range + 1];

        private Camera view;
        private Transform origin;
        private Func<Light> flashlight;
        private Func<bool> mapLightsOn;
        private Func<bool> inDarkRoom;
        private Func<Color> roomColor;
        private Func<PlayerVisionCharaters> getVisionSettings;
        private float originalFarClip;
        private CameraClearFlags previousClearFlags;
        private Color previousBackgroundColor;
        private bool backgroundApplied;
        private bool fogApplied;
        private bool previousFog;
        private FogMode previousFogMode;
        private float previousFogStart;
        private float previousFogEnd;
        private Color previousFogColor;

        internal static PlayerSight Attach(Camera camera, Transform player, Func<Light> getFlashlight,
            Func<bool> getMapLightsOn, Func<bool> isInDarkRoom=null, Func<Color> getRoomColor=null,
            Func<PlayerVisionCharaters> visionSettings=null)
        {
            var sight=camera.GetComponent<PlayerSight>();
            if(sight==null) sight=camera.gameObject.AddComponent<PlayerSight>();
            if(sight.view!=camera) sight.originalFarClip=camera.farClipPlane;
            sight.view=camera;
            sight.origin=player;
            sight.flashlight=getFlashlight;
            sight.mapLightsOn=getMapLightsOn;
            sight.inDarkRoom=isInDarkRoom;
            sight.roomColor=getRoomColor;
            sight.getVisionSettings=visionSettings;
            sight.enabled=true;
            return sight;
        }

        internal static PlayerSight Attach(Camera camera, Func<Light> getFlashlight, Func<bool> getMapLightsOn) =>
            Attach(camera,camera.transform,getFlashlight,getMapLightsOn);

        internal static PlayerSight Attach(Camera camera, Light flashlight) =>
            Attach(camera, camera.transform, () => flashlight, () => !RenderSettings.fog);

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering+=BeginCamera;
            RenderPipelineManager.endCameraRendering+=EndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=BeginCamera;
            RenderPipelineManager.endCameraRendering-=EndCamera;
            RestoreFog();
            RestoreBackground();
            if(view!=null) view.farClipPlane=originalFarClip;
        }

        private PlayerVisionCharaters.Profile MapProfile() => mapLightsOn?.Invoke()==true
            ? PlayerVisionCharaters.Profile.Lit : PlayerVisionCharaters.Profile.Dark;

        private Vector3 PlayerOrigin => origin!=null ? origin.position : view.transform.position;
        private float CameraOffset => Vector3.Dot(view.transform.position-PlayerOrigin,view.transform.forward);

        private Light ActiveTorch(float range)
        {
            var lamp=flashlight?.Invoke();
            if(lamp==null||lamp.type!=LightType.Spot||!lamp.transform.IsChildOf(view.transform)) return null;
            if(!Mathf.Approximately(lamp.range,range)) lamp.range=range;
            return lamp.isActiveAndEnabled&&lamp.intensity>0f ? lamp : null;
        }

        private void LateUpdate()
        {
            if(view==null||!view.isActiveAndEnabled) return;
            var settings=getVisionSettings?.Invoke() ?? PlayerVisionCharaters.Current;
            bool darkRoom=inDarkRoom?.Invoke()==true;
            ApplyBackground(darkRoom ? RoomEndColor : settings.endColor);
            float baseRange=darkRoom?Map003DarkRoomVisionCharaters.Range:settings.Range(MapProfile());
            float torchRange=settings.Range(PlayerVisionCharaters.Profile.Flashlight);
            var lamp=ActiveTorch(torchRange);
            float far=lamp!=null?Mathf.Max(baseRange,torchRange):baseRange;
            view.farClipPlane=Mathf.Max(view.nearClipPlane+.1f,far-CameraOffset);
        }

        private Color RoomEndColor => roomColor?.Invoke() ?? Map003DarkRoomVisionCharaters.Current.RoomColor;

        private void ApplyBackground(Color color)
        {
            if (!backgroundApplied)
            {
                previousClearFlags = view.clearFlags;
                previousBackgroundColor = view.backgroundColor;
                backgroundApplied = true;
            }
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = color;
        }

        private void RestoreBackground()
        {
            if (!backgroundApplied) return;
            if (view != null)
            {
                view.clearFlags = previousClearFlags;
                view.backgroundColor = previousBackgroundColor;
            }
            backgroundApplied = false;
        }

        private void BeginCamera(ScriptableRenderContext context,Camera camera)
        {
            if(view==null||camera!=view||camera.cameraType!=CameraType.Game) return;
            var settings=getVisionSettings?.Invoke() ?? PlayerVisionCharaters.Current;
            var profile=MapProfile();
            bool darkRoom=inDarkRoom?.Invoke()==true;
            float range=darkRoom?Map003DarkRoomVisionCharaters.Range:settings.Range(profile);
            Color endColor = darkRoom ? RoomEndColor : settings.endColor;

            float torchRange = settings.Range(PlayerVisionCharaters.Profile.Flashlight);
            var lamp = ActiveTorch(torchRange);
            bool extendsVision = lamp != null;
            ApplyCameraFog(darkRoom, extendsVision ? Mathf.Max(range, torchRange) : range, endColor);

            Shader.SetGlobalVector(OriginId, PlayerOrigin);
            Shader.SetGlobalVector(ForwardId, view.transform.forward);
            Color shaderEndColor = QualitySettings.activeColorSpace == ColorSpace.Linear ? endColor.linear : endColor;
            Shader.SetGlobalColor(EndColorId, shaderEndColor);
            Shader.SetGlobalVector(SightRangeId, new Vector4(0f, range, 1f, darkRoom ? 1f : 0f));

            if (darkRoom)
            {
                Map003DarkRoomVisionCharaters.Current.CopyMeterOpacity(roomOpacity);
                Shader.SetGlobalFloatArray(RoomOpacityId, roomOpacity);
            }

            if (!extendsVision)
            {
                Shader.SetGlobalVector(TorchRangeId, Vector4.zero);
                return;
            }

            Shader.SetGlobalVector(TorchRangeId, new Vector4(0f, torchRange, 1f, 0f));
            Shader.SetGlobalVector(TorchPositionId,lamp.transform.position);
            Color torchColor = QualitySettings.activeColorSpace == ColorSpace.Linear ? lamp.color.linear : lamp.color;
            Shader.SetGlobalVector(TorchColorId, new Vector4(torchColor.r, torchColor.g, torchColor.b, lamp.intensity / 6f));
            Vector3 direction=lamp.transform.forward;
            Shader.SetGlobalVector(TorchDirectionId,new Vector4(direction.x,direction.y,direction.z,
                Mathf.Cos(lamp.spotAngle*.5f*Mathf.Deg2Rad)));
        }

        private void ApplyCameraFog(bool darkRoom, float range, Color color)
        {
            previousFog = RenderSettings.fog;
            previousFogMode = RenderSettings.fogMode;
            previousFogStart = RenderSettings.fogStartDistance;
            previousFogEnd = RenderSettings.fogEndDistance;
            previousFogColor = RenderSettings.fogColor;
            fogApplied = true;

            // Unity materials that use built-in fog read the active camera's range.
            RenderSettings.fog = !darkRoom;
            if (darkRoom) return;

            float start = Mathf.Max(0f, -CameraOffset);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = Mathf.Max(start + .01f, range - CameraOffset);
            RenderSettings.fogColor = color;
        }

        private void EndCamera(ScriptableRenderContext context,Camera camera)
        {
            if(camera==view) RestoreFog();
        }

        private void RestoreFog()
        {
            if(!fogApplied) return;
            RenderSettings.fogMode = previousFogMode;
            RenderSettings.fogStartDistance = previousFogStart;
            RenderSettings.fogEndDistance = previousFogEnd;
            RenderSettings.fogColor = previousFogColor;
            RenderSettings.fog = previousFog;
            Shader.SetGlobalVector(SightRangeId,Vector4.zero);
            Shader.SetGlobalVector(TorchRangeId,Vector4.zero);
            fogApplied=false;
        }
    }
}

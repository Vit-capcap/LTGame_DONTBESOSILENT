using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PressurePump.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerAnimationView : MonoBehaviour
    {
        private Camera gameplayCamera;
        private bool thirdPerson, rendering;
        private Vector3 eyePosition;
        private Quaternion eyeRotation;
        private readonly RaycastHit[] hits = new RaycastHit[24];
        private readonly List<Renderer> revealed = new List<Renderer>();
        private readonly List<(Transform transform, Vector3 position, Quaternion rotation)> cameraChildren = new();

        internal void Bind(Camera view) => gameplayCamera = view;

        private void OnEnable()
        {
            Camera.onPreCull += BeginCamera;
            Camera.onPostRender += EndCamera;
            RenderPipelineManager.beginCameraRendering += BeginPipelineCamera;
            RenderPipelineManager.endCameraRendering += EndPipelineCamera;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= BeginCamera;
            Camera.onPostRender -= EndCamera;
            RenderPipelineManager.beginCameraRendering -= BeginPipelineCamera;
            RenderPipelineManager.endCameraRendering -= EndPipelineCamera;
            RestoreCamera();
            thirdPerson = false;
        }

        private void Update()
        {
            RestoreCamera();
            if (gameplayCamera == null || !gameplayCamera.isActiveAndEnabled || !Application.isFocused) return;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            bool pressed = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
#else
            bool pressed = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
            if (!pressed) return;
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected != null && selected.TryGetComponent<InputField>(out var input) && input.isFocused)
                return;
            thirdPerson = !thirdPerson;
            if (thirdPerson && TryGetComponent<AnimationPlayer>(out var animation))
                animation.ReloadAnimationClips();
        }

        private void OnGUI()
        {
            if (!thirdPerson || gameplayCamera == null || !gameplayCamera.isActiveAndEnabled ||
                !TryGetComponent<AnimationPlayer>(out var animation)) return;
            GUILayout.BeginArea(new Rect(12, Screen.height - 94, Mathf.Min(820, Screen.width - 24), 82), GUI.skin.box);
            GUILayout.Label(animation.ViewStatus);
            GUILayout.EndArea();
        }

        private void BeginPipelineCamera(ScriptableRenderContext _, Camera camera) => BeginCamera(camera);
        private void EndPipelineCamera(ScriptableRenderContext _, Camera camera) => EndCamera(camera);

        private void BeginCamera(Camera camera)
        {
            if (!thirdPerson || rendering || camera != gameplayCamera) return;
            var view = camera.transform;
            eyePosition = view.position;
            eyeRotation = view.rotation;
            Vector3 up = transform.up;
            Vector3 heading = Vector3.ProjectOnPlane(view.forward, up);
            if (heading.sqrMagnitude < .001f) heading = transform.forward;
            heading.Normalize();
            Vector3 shoulder = Vector3.Cross(up, heading);
            float eyeHeight = Mathf.Max(.45f, Vector3.Dot(eyePosition - transform.position, up));
            Vector3 focus = transform.position + up * (eyeHeight * .65f);
            Vector3 offset = -heading * 3.15f + up * .95f + shoulder * .45f;
            Vector3 direction = offset.normalized;
            float distance = offset.magnitude;
            int count = Physics.SphereCastNonAlloc(focus, .16f, direction, hits, distance,
                camera.cullingMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider != null && !hit.collider.transform.IsChildOf(transform))
                    distance = Mathf.Min(distance, hit.distance - .16f);
            }
            if (distance < .55f) return;

            foreach (Transform child in view)
                cameraChildren.Add((child, child.position, child.rotation));
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly) continue;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                revealed.Add(renderer);
            }
            Vector3 position = focus + direction * distance;
            view.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position, up));
            foreach (var child in cameraChildren)
                if (child.transform != null) child.transform.SetPositionAndRotation(child.position, child.rotation);
            rendering = true;
        }

        private void EndCamera(Camera camera)
        {
            if (camera == gameplayCamera) RestoreCamera();
        }

        private void RestoreCamera()
        {
            if (!rendering) return;
            if (gameplayCamera != null)
                gameplayCamera.transform.SetPositionAndRotation(eyePosition, eyeRotation);
            foreach (var child in cameraChildren)
                if (child.transform != null) child.transform.SetPositionAndRotation(child.position, child.rotation);
            cameraChildren.Clear();
            foreach (var renderer in revealed)
                if (renderer != null) renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            revealed.Clear();
            rendering = false;
        }
    }
}

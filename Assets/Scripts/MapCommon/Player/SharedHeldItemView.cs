using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PressurePump.Player
{
    [DisallowMultipleComponent]
    public abstract class SharedHeldItemView : MonoBehaviour
    {
        private Transform display;
        private string shownId;
        private int shownVariant;

        protected virtual Vector3 HeldOffset => new Vector3(.11f, -.19f, .62f);
        protected virtual Quaternion HeldRotation => Quaternion.identity;
        protected virtual float HeldSize => .26f;
        protected virtual bool ScaleDisplay => false;

        protected void LateUpdate() => AnimationPlayer.Local?.AnimateHeldItem(display, HeldOffset, HeldRotation);

        protected void ShowVisual<T>(string id, int variant, T data, Func<Transform, T, Transform> create)
        {
            if (string.IsNullOrEmpty(id) && display != null && AnimationPlayer.Local?.ShowingRelease == true) return;
            if (id == shownId && variant == shownVariant) return;

            shownId = id;
            shownVariant = variant;
            if (display != null)
            {
                display.gameObject.SetActive(false);
                Destroy(display.gameObject);
                display = null;
            }
            if (string.IsNullOrEmpty(id)) return;

            display = new GameObject("Vật phẩm đang cầm").transform;
            display.SetParent(transform, false);
            display.SetLocalPositionAndRotation(HeldOffset, HeldRotation);
            Transform visual = create(display, data);
            if (visual == null) return;

            foreach (var light in visual.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (var camera in visual.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (var audio in visual.GetComponentsInChildren<AudioSource>(true)) audio.enabled = false;
            foreach (var listener in visual.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;

            Bounds bounds = default;
            bool found = false;
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                if (!ScaleDisplay && !renderer.enabled) continue;
                if (!found) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                found = true;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (!found) return;

            float extent = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (ScaleDisplay && extent > .001f)
            {
                visual.localPosition = -display.InverseTransformPoint(bounds.center);
                display.localScale = Vector3.one * (HeldSize / extent);
            }
            else if (!ScaleDisplay)
            {
                Vector3 center = visual.InverseTransformPoint(bounds.center);
                visual.localScale = Vector3.one * (HeldSize / Mathf.Max(.01f, extent));
                visual.localPosition = -center * visual.localScale.x;
            }
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;

namespace PressurePump.Player
{
    internal sealed class ExitGateFrame : MonoBehaviour
    {
        private Material casing, signal;
        private TextMesh status;
        private bool? openState;
        private static readonly Color ClosedColor = new Color32(255, 167, 57, 255);
        private static readonly Color OpenColor = new Color32(72, 255, 163, 255);

        internal static ExitGateFrame Build(Transform parent, Vector3 floor, Vector3 forward, Vector3 up,
            float width, float height)
        {
            var root = new GameObject("Cổng thoát hiểm · Khung hộp");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(floor, Quaternion.LookRotation(forward, up));
            var frame = root.AddComponent<ExitGateFrame>();
            frame.BuildFrame(Mathf.Max(2f, width), Mathf.Max(2.4f, height));
            return frame;
        }

        private void BuildFrame(float width, float height)
        {
            var shader = Resources.Load<Shader>("ExitGateSignal") ?? Shader.Find("Universal Render Pipeline/Unlit") ??
                Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            if (shader == null) return;
            casing = new Material(shader) { hideFlags = HideFlags.DontSave, color = new Color32(35, 46, 49, 255) };
            signal = new Material(shader) { hideFlags = HideFlags.DontSave };
            float side = Mathf.Clamp(width * .075f, .38f, .85f);
            float top = Mathf.Clamp(height * .12f, .45f, .85f);
            const float depth = 1.1f;
            for (int direction = -1; direction <= 1; direction += 2)
            {
                float x = direction * (width * .5f + side * .5f);
                Panel("Vách hộp cổng", new Vector3(x, height * .5f, 0f), new Vector3(side, height, depth), casing);
                Panel("Viền tín hiệu", new Vector3(x, height * .5f, -depth * .5f - .02f),
                    new Vector3(side * .22f, height * .78f, .04f), signal);
            }
            Panel("Hộp biển thoát", new Vector3(0f, height - top * .5f, 0f),
                new Vector3(width + side * 2f, top, depth), casing);
            Panel("Vạch qua cổng", new Vector3(0f, .035f, -.7f), new Vector3(width, .04f, .15f), signal);

            var label = new GameObject("Biển Lối thoát", typeof(TextMesh));
            label.transform.SetParent(transform, false);
            label.transform.localPosition = new Vector3(0f, height - top * .47f, -depth * .5f - .04f);
            status = label.GetComponent<TextMesh>();
            status.anchor = TextAnchor.MiddleCenter;
            status.alignment = TextAlignment.Center;
            status.fontSize = 54;
            status.fontStyle = FontStyle.Bold;
            status.characterSize = top * .14f;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
            {
                status.font = font;
                label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            SetOpen(false);
        }

        private void Panel(string label, Vector3 position, Vector3 size, Material material)
        {
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = label;
            panel.transform.SetParent(transform, false);
            panel.transform.localPosition = position;
            panel.transform.localScale = size;
            var collider = panel.GetComponent<Collider>();
            collider.enabled = false;
            var renderer = panel.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void SetOpen(bool open)
        {
            if (openState == open || signal == null || status == null) return;
            openState = open;
            signal.color = open ? OpenColor : ClosedColor;
            status.color = signal.color;
            status.text = open ? "LỐI THOÁT · MỞ" : "LỐI THOÁT · KHÓA";
        }

        private void OnDestroy()
        {
            Release(casing);
            Release(signal);
        }

        private static void Release(Material material)
        {
            if (material == null) return;
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }
    }
}

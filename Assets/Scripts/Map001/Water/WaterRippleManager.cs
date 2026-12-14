using UnityEngine;

[DisallowMultipleComponent]
public class WaterRippleManager : MonoBehaviour
{
    public WaterController waterController;
    [Range(1, 16)] public int maxRipples = 16;
    [Min(0.1f)] public float rippleLifetime = 3f;
    [Min(0.1f)] public float rippleSpeed = 4f;
    [Range(0.01f, 1f)] public float minimumStrength = 0.05f;
    [Min(0f)] public float minimumInterval = 0.12f;

    // X/Z của mặt nước, thời gian phát và cường độ.
    private readonly Vector4[] ripples = new Vector4[16];
    private readonly Vector4[] activeRipples = new Vector4[16];
    private int nextIndex;
    private float lastEmitTime = float.NegativeInfinity;

    private void Awake()
    {
        if (waterController == null)
            waterController = GetComponentInParent<WaterController>();
    }

    private void Update()
    {
        if (waterController == null)
            return;

        int count = 0;
        int limit = Mathf.Clamp(maxRipples, 1, ripples.Length);
        float lifetime = Mathf.Max(0.1f, rippleLifetime);
        for (int i = 0; i < limit; i++)
        {
            Vector4 ripple = ripples[i];
            if (ripple.w > 0f && Time.time - ripple.z < lifetime)
                activeRipples[count++] = ripple;
        }

        waterController.SetRippleSettings(rippleSpeed, lifetime);
        waterController.SetRippleData(activeRipples, count);
    }

    public void EmitRipple(Vector3 worldPosition, float strength = 1f)
    {
        strength = Mathf.Clamp01(strength);
        if (strength < minimumStrength || Time.time - lastEmitTime < minimumInterval)
            return;

        int limit = Mathf.Clamp(maxRipples, 1, ripples.Length);
        nextIndex %= limit;
        ripples[nextIndex] = new Vector4(worldPosition.x, worldPosition.z, Time.time, strength);
        nextIndex = (nextIndex + 1) % limit;
        lastEmitTime = Time.time;
    }

    public void ClearRipples()
    {
        System.Array.Clear(ripples, 0, ripples.Length);
        nextIndex = 0;
        lastEmitTime = float.NegativeInfinity;
        if (waterController != null)
            waterController.SetRippleData(activeRipples, 0);
    }

    private void OnDisable() => ClearRipples();

    public void EmitFootstep(Vector3 position) => EmitRipple(position, 0.35f);
    public void EmitSplash(Vector3 position) => EmitRipple(position, 1f);
}

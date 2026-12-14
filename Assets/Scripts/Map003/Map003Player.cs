using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003Player : MonoBehaviour
{
    [Min(.1f)] public float walkSpeed = 4f;
    [Min(.1f)] public float backwardSpeed = 2.4f;
    [Min(.1f)] public float runSpeed = 7f;
    [Min(.1f)] public float crouchSpeed = 2.4f;
    [Min(.1f)] public float crawlSpeed = 1f;
    [Min(0)] public float jumpHeight = 1.2f;
    [Min(.1f)] public float gravity = 19.6f;
    [Min(.01f)] public float mouseSensitivity = .12f;
    [Range(1.4f,2.1f)] public float standHeight = 1.8f;
    [Range(.9f,1.35f)] public float crouchHeight = 1.16f;
    [Range(.55f,.9f)] public float crawlHeight = .70f;
    public Transform[] scenePlayers = new Transform[4];
    public bool createTestPlayer = true;
    [Tooltip("Tối đa bốn mốc. Ô trống sử dụng điểm sinh mặc định.")]
    public Transform[] spawnMarkers = new Transform[4];
}

public partial class Map003
{
    internal Map003Player PlayerSettings => GetComponent<Map003Player>();

    private void RefreshSpawnMarkers()
    {
        var markers = PlayerSettings.spawnMarkers;
        if (spawnPoints == null || spawnPoints.Length != 4) return;
        Vector3 start = Point(2, new Vector2Int(6, 15));
        for (int i = 0; i < spawnPoints.Length; i++)
        {
            var spawn = spawnPoints[i];
            if (spawn == null) continue;
            var marker = markers != null && i < markers.Length ? markers[i] : null;
            if (marker != null && !marker.IsChildOf(generatedRoot))
                spawn.SetPositionAndRotation(marker.position, marker.rotation);
            else
            {
                var offset = new Vector3(i % 2 == 0 ? -.55f : .55f, .07f, i < 2 ? -.55f : .55f);
                spawn.SetPositionAndRotation(generatedRoot.TransformPoint(start + offset), generatedRoot.rotation);
            }
        }
    }

    private void EnsurePlayerSettings()
    {
        EnsureSystem<Map003Player>(settings =>
        {
            Controls.CopyLegacyPlayerSettings(settings);
            settings.scenePlayers = scenePlayers;
            settings.createTestPlayer = createTestPlayer;
        });
    }
}

using System.Collections.Generic;
using UnityEngine;

public partial class Map002
{
    private const int SpawnCount = 4;
    private static readonly Color SpawnMarkerColor = new Color32(137, 176, 255, 255);
    [SerializeField, HideInInspector] private Transform playerSpawn;
    [SerializeField, HideInInspector] private List<Transform> spawnPoints = new List<Transform>();
    private readonly List<Transform> shuffledSpawns = new List<Transform>(SpawnCount);
    private readonly Dictionary<Transform, Transform> placedPlayers = new Dictionary<Transform, Transform>();
    private Transform primaryPlayer;
    public IReadOnlyList<Transform> SpawnPoints => spawnPoints;
    private Camera previousCamera;
    private AudioListener previousListener;
    private bool previousListenerEnabled;

    public Transform PlayerSpawn => playerSpawn;

    private void ShuffleSpawnPoints()
    {
        shuffledSpawns.Clear();
        shuffledSpawns.AddRange(spawnPoints);
        for (int i = shuffledSpawns.Count - 1; i > 0; i--)
        {
            int other = Random.Range(0, i + 1);
            (shuffledSpawns[i], shuffledSpawns[other]) = (shuffledSpawns[other], shuffledSpawns[i]);
        }
    }

    public bool TryPlacePlayer(Transform player)
    {
        if (!roundReady || player == null)
            return false;
        if (placedPlayers.ContainsKey(player))
            return true;
        if (placedPlayers.Count >= shuffledSpawns.Count)
            return false;

        Transform spawn = shuffledSpawns[placedPlayers.Count];
        placedPlayers.Add(player, spawn);
        if (primaryPlayer == null)
            primaryPlayer = player;

        bool hasController = player.TryGetComponent(out CharacterController controller) && controller.enabled;
        if (hasController)
            controller.enabled = false;
        player.SetPositionAndRotation(spawn.position, spawn.rotation);
        if (player.TryGetComponent(out Rigidbody body))
        {
            body.position = spawn.position;
            body.rotation = spawn.rotation;
        }
        if (hasController)
            controller.enabled = true;
        if (placedPlayers.Count == 1)
            escape.AssignPlayer(player);
        return true;
    }

    private Map002TestPlayer BuildTestPlayer()
    {
        var player = new GameObject("Map002 Test Player");
        player.tag = "Player";
        player.transform.SetParent(layoutRoot, false);
        TryPlacePlayer(player.transform);
        previousCamera = Camera.main;
        if (previousCamera != null)
        {
            previousCamera.enabled = false;
            if (previousCamera.TryGetComponent(out previousListener))
            {
                previousListenerEnabled = previousListener.enabled;
                previousListener.enabled = false;
            }
        }
        var preview = player.AddComponent<Map002TestPlayer>();
        preview.Bind(visibility);
        return preview;
    }
}

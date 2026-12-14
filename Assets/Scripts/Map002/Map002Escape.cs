using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class Map002Escape : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform playerEye;
    [SerializeField] private Key interactKey = Key.R;
    [SerializeField, Min(0.5f)] private float interactDistance = 1.8f;
    [SerializeField] private bool showObjective = true;
    [SerializeField] private UnityEvent onEscaped = new UnityEvent();

    private Map002 map;
    private Transform stationA;
    private Transform stationB;
    private Transform goal;
    private bool activeA;
    private bool activeB;
    private bool escaped;

    public bool ExitOpen => activeA && activeB;
    public bool Escaped => escaped;

    internal void Bind(Map002 room, Transform a, Transform b, Transform exit, Transform testPlayer)
    {
        map = room;
        stationA = a;
        stationB = b;
        goal = exit;
        if (testPlayer != null)
            AssignPlayer(testPlayer, testPlayer.GetComponentInChildren<Camera>().transform);
        else if (player != null)
            AssignPlayer(player, playerEye);
        else
        {
            var taggedPlayer = GameObject.FindGameObjectWithTag("Player");
            if (taggedPlayer != null)
                AssignPlayer(taggedPlayer.transform);
        }
    }

    public void AssignPlayer(Transform target, Transform eye = null)
    {
        player = target;
        playerEye = eye;
        if (playerEye == null && player != null)
        {
            var camera = player.GetComponentInChildren<Camera>();
            playerEye = camera != null ? camera.transform : player;
        }
        GetComponent<Map002Visibility>().SetPlayerEye(playerEye);
    }

    public bool TryUseStation()
    {
        if (map == null || player == null || escaped)
            return false;

        if (!activeA && IsNear(stationA))
            activeA = true;
        else if (!activeB && IsNear(stationB))
            activeB = true;
        else
            return false;

        map.RefreshLighting(activeA, activeB);
        return true;
    }

    private void Update()
    {
        if (map == null || player == null || escaped)
            return;

        var keyboard = Keyboard.current;
        if (keyboard != null && interactKey != Key.None && keyboard[interactKey].wasPressedThisFrame)
            TryUseStation();

        if (ExitOpen && IsNear(goal))
        {
            escaped = true;
            onEscaped.Invoke();
        }
    }

    private bool IsNear(Transform location)
    {
        return location != null &&
            (player.position - location.position).sqrMagnitude <= interactDistance * interactDistance;
    }

    private void OnGUI()
    {
        if (!showObjective || map == null || player == null)
            return;

        string detail = escaped ? "Đã thoát khỏi Map002." :
            ExitOpen ? "Cửa Bắc đã mở. Đi qua cửa để thoát." :
            $"Trạm A · Tây Bắc [{(activeA ? "X" : " ")}]     Trạm B · Đông Bắc [{(activeB ? "X" : " ")}]";
        string nearby = !activeA && IsNear(stationA) ? "A" : !activeB && IsNear(stationB) ? "B" : null;
        if (nearby != null && interactKey != Key.None)
            detail += $"     [{interactKey}] Dùng trạm {nearby}";

        GUI.Box(new Rect(16, 16, Mathf.Min(Screen.width - 32, 570), 34), detail);
    }
}

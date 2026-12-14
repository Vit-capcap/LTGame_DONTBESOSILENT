using PressurePump.Player;
using System.Collections.Generic;
using UnityEngine;

public partial class Map003
{
    // Các controller ngoài đăng ký người chơi rồi gọi API này từ phím tương tác của họ.
    public bool TryStartPump(Transform player)
    {
        if (!ready || PumpRunning || KeysCollected < RequiredKeys || player == null ||
            !CanAct(player) || !players.Contains(player) || !player.gameObject.activeInHierarchy ||
            (player.position - pumpConsole.position).sqrMagnitude > consoleDistance * consoleDistance)
            return false;

        BeginPump();
        return true;
    }

    private void BeginPump()
    {
        if (PumpRunning) return;
        PumpRunning = true;
        if (!sharedRound && pumpConsole != null) GameAudioRuntime.Key(pumpConsole.position);
        if (pumpSignal != null) pumpSignal.enabled=true;
        if (pumpStatusLabel != null) { pumpStatusLabel.text="ĐÃ NHẬN 3 CHÌA · ĐANG BƠM"; pumpStatusLabel.color=new Color(.38f,1f,.67f); }
        UpdateKeySockets();
        ApplyRoundLighting(0f);
    }

    private void TickPump()
    {
        float duration = SharedPumpDuration;
        if (pumpElapsed >= duration && ExitOpen)
            return;
        pumpElapsed = Mathf.Min(pumpElapsed + Time.deltaTime, duration);
        float waterLevel = Mathf.Lerp(HighWater, LowWater, pumpElapsed / duration);
        SetWaterHeight(waterLevel);

        if (pumpElapsed >= duration)
            SetSharedDoor(true);
    }

    private ExitGateFrame exitFrame;
    private ExitGateSafety exitSafety;

    private void PrepareExitFrame()
    {
        if (gate == null || SharedExit == null || exitFrame != null) return;
        Vector3 up = generatedRoot.up;
        Vector3 axis = Vector3.ProjectOnPlane(SharedExit.position - gate.position, up);
        Vector3 forward = axis.sqrMagnitude > .0001f ? axis.normalized : generatedRoot.right;
        Vector3 scale = gate.lossyScale;
        float height = Mathf.Abs(scale.y);
        float width = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        Vector3 floor = gate.position - up * (height * .5f);
        exitFrame = ExitGateFrame.Build(generatedRoot, floor, forward, up, width, height);
        exitSafety = new ExitGateSafety(floor, forward, up, width, axis.magnitude + 4f, height);
        var oldSignal = generatedRoot.Find("Đèn đỏ cửa thoát");
        if (oldSignal != null) oldSignal.gameObject.SetActive(false);
        foreach (var sign in generatedRoot.GetComponentsInChildren<TextMesh>(true))
            if (sign.text == "THOÁT" && (sign.transform.position - gate.position).sqrMagnitude < 9f)
                sign.gameObject.SetActive(false);
        exitFrame.SetOpen(ExitOpen);
    }

    internal bool MonsterExitProtected(Vector3 point) => exitSafety.ContainsInterior(point);

    internal bool BlocksMonsterAtExit(Vector3 from, Vector3 to, float radius) =>
        exitSafety.BlocksMonster(from, to, radius);

    private bool IsInExit(Vector3 worldPosition)
    {
        Vector3 p = exitZone.transform.InverseTransformPoint(worldPosition) - exitZone.center;
        Vector3 half = exitZone.size * 0.5f;
        return Mathf.Abs(p.x) <= half.x && p.y >= -half.y && p.y <= half.y && Mathf.Abs(p.z) <= half.z;
    }

    public Transform SharedExit => exitZone != null ? exitZone.transform : null;
    public Transform SharedSwitch => pumpConsole;
    public const float SharedPumpDurationSeconds = 300f;
    public float SharedPumpDuration => SharedPumpDurationSeconds;
    public void PlaySharedPump(float remaining)
    {
        if (!ready || ExitOpen) return;
        BeginPump();
        float authoritative = SharedPumpDuration - Mathf.Clamp(remaining > 0f ? remaining : SharedPumpDuration, 0f, SharedPumpDuration);
        pumpElapsed = Mathf.Min(Mathf.Max(pumpElapsed + Time.deltaTime, authoritative), SharedPumpDuration);
        SetWaterHeight(Mathf.Lerp(HighWater, LowWater, pumpElapsed / SharedPumpDuration));
    }
    public void SetSharedDoor(bool open)
    {
        if (!open || ExitOpen) return;
        if (gate != null)
        {
            if (gate.TryGetComponent<Collider>(out var gateCollider)) gateCollider.enabled = false;
            gate.localPosition += Vector3.up * 6.7f;
        }
        ExitOpen = true;
        if (exitFrame != null) exitFrame.SetOpen(true);
        if (!sharedRound)
        {
            var alarmPosition = gate != null ? gate.position - Vector3.up * 6.7f : SharedExit != null ? SharedExit.position : transform.position;
            GameAudioRuntime.SoloExit(alarmPosition);
        }
        SetWaterHeight(LowWater);
        if (pumpStatusLabel != null) pumpStatusLabel.text="CỬA THOÁT ĐÃ MỞ";
    }

    [SerializeField, HideInInspector] private Light[] keySocketLights;
    private int sharedSocketCount = -1;

    internal void RefreshSharedKeyIndicators(int count)
    {
        if (count == sharedSocketCount) return;
        sharedSocketCount = count;
        UpdateKeySockets();
    }

    private void UpdateKeySockets()
    {
        if (keySocketLights == null) return;
        for (int i = 0; i < keySocketLights.Length; i++)
        {
            var socket = keySocketLights[i];
            if (socket == null) continue;
            bool filled = i < Mathf.Max(KeysCollected, sharedSocketCount) || PumpRunning || ExitOpen;
            socket.color = filled ? new Color(.3f, 1f, .48f) : new Color(1f, .22f, .09f);
            socket.intensity = filled ? 1.3f : .48f;
        }
    }

    private void BuildObjectives(List<Light> circuit, List<Renderer> fixtures)
    {
        Vector3 consoleSite = Point(1, new Vector2Int(21, 11));
        pumpConsole = Marker("Trạm khóa · ba chìa", generatedRoot, consoleSite + new Vector3(2.2f, .9f, 0f));
        Box("Bệ trạm", pumpConsole, new Vector3(1.15f, -.72f, 0f),
            new Vector3(2.5f, .36f, 4.1f), Mat("Steel"));
        Box("Thân trạm", pumpConsole, new Vector3(1.35f, .05f, 0f),
            new Vector3(1.85f, 1.8f, 3.5f), Mat("Pump"));
        Box("Mặt bảng điều khiển", pumpConsole, new Vector3(.37f, .33f, 0f),
            new Vector3(.18f, .88f, 3.15f), Mat("Steel"), false);
        keySocketLights = new Light[3];
        for (int i = 0; i < keySocketLights.Length; i++)
        {
            Vector3 notch = new Vector3(.25f, .35f, (i - 1) * .94f);
            Box($"Khe chìa {i + 1:00}", pumpConsole, notch,
                new Vector3(.08f, .34f, .46f), Mat("Dark"), false);
            Label(pumpConsole, notch + new Vector3(-.04f, .27f, 0f), $"{i + 1:00}", Vector3.right);
            var indicator = Marker($"Đèn chìa {i + 1:00}", pumpConsole, notch - Vector3.right * .1f).gameObject.AddComponent<Light>();
            indicator.type = LightType.Point;
            indicator.range = 1.05f;
            keySocketLights[i] = indicator;
        }
        UpdateKeySockets();
        pumpStatusLabel = Label(generatedRoot, consoleSite + new Vector3(2.45f, 2.4f, 0f),
            "TRẠM BƠM · 3 CHÌA", Vector3.right);
        var signal = Marker("Đèn báo máy bơm", generatedRoot, consoleSite + new Vector3(2f, 2.15f, 0f));
        pumpSignal=signal.gameObject.AddComponent<Light>();
        pumpSignal.type=LightType.Point;
        pumpSignal.color=new Color(.3f,1f,.66f);
        pumpSignal.range=7f;
        pumpSignal.intensity=2.5f;
        pumpSignal.enabled=false;
        BuildLamp(consoleSite, generatedRoot, true, circuit, fixtures);

        Vector3 doorSite = (Point(0, new Vector2Int(22, 15)) + Point(0, new Vector2Int(23, 15))) * 0.5f;
        gate = Box("Cửa thoát ngập", generatedRoot, doorSite + Vector3.up * 3.3f,
            new Vector3(0.5f, 6.6f, Cell), Mat("Gate")).transform;

        // Khung và các thanh giằng đi lên cùng cánh cổng khi mở.
        Transform bracing = Marker("Khung cổng đỏ", generatedRoot, doorSite);
        bracing.SetParent(gate, true);
        for (int i = -1; i <= 1; i++)
            Box("Thanh gia cường đỏ", bracing, new Vector3(-.3f, 3.25f + i * 2.05f, 0f),
                new Vector3(.22f, .24f, Cell - .55f), Mat("Gate"), false);
        var gateLight = Marker("Đèn đỏ cửa thoát", generatedRoot, doorSite + new Vector3(-1.2f, 5.2f, 0f))
            .gameObject.AddComponent<Light>();
        gateLight.type = LightType.Point;
        gateLight.color = new Color(1f, .09f, .055f);
        gateLight.range = 13f;
        gateLight.intensity = 2.8f;

        // Trần chụp ở cửa ngăn nhảy qua cửa từ đường vào.
        Box("Trần cửa thoát", generatedRoot, doorSite + Vector3.up * 6.8f,
            new Vector3(4f, 0.5f, Cell + 0.3f), Mat("Wall"));
        Label(generatedRoot, doorSite + new Vector3(-0.45f, 3.8f, 0f), "THOÁT", Vector3.right);

        Vector3 exit = Point(0, new Vector2Int(26, 15));
        Transform zone = Marker("Vùng thoát", generatedRoot, exit + Vector3.up * 1.2f);
        exitZone = zone.gameObject.AddComponent<BoxCollider>();
        exitZone.isTrigger = true;
        exitZone.size = new Vector3(8f, 3.5f, 8f);
        BuildLamp(exit, generatedRoot, true, circuit, fixtures);

    }

}

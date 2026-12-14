using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class Map003Controls : MonoBehaviour
{
    [SerializeField, HideInInspector] private float walkSpeed = 4f;
    public float WalkSpeed => GetComponent<Map003Player>() is Map003Player player ? player.walkSpeed : walkSpeed;
    [SerializeField, HideInInspector] private float backwardSpeed = 2.4f;
    public float BackwardSpeed => GetComponent<Map003Player>() is Map003Player player ? player.backwardSpeed : backwardSpeed;
    [SerializeField, HideInInspector] private float runSpeed = 7f;
    public float RunSpeed => GetComponent<Map003Player>() is Map003Player player ? player.runSpeed : runSpeed;
    [SerializeField, HideInInspector] private float crouchSpeed = 2.4f;
    public float CrouchSpeed => GetComponent<Map003Player>() is Map003Player player ? player.crouchSpeed : crouchSpeed;
    [SerializeField, HideInInspector] private float crawlSpeed = 1f;
    public float CrawlSpeed => GetComponent<Map003Player>() is Map003Player player ? player.crawlSpeed : crawlSpeed;
    [SerializeField, HideInInspector] private float jumpHeight = 1.2f;
    public float JumpHeight => GetComponent<Map003Player>() is Map003Player player ? player.jumpHeight : jumpHeight;
    [SerializeField, HideInInspector] private float gravity = 19.6f;
    public float Gravity => GetComponent<Map003Player>() is Map003Player player ? player.gravity : gravity;
    [SerializeField, HideInInspector] private float mouseSensitivity = .12f;
    public float MouseSensitivity => GetComponent<Map003Player>() is Map003Player player ? player.mouseSensitivity : mouseSensitivity;
    [SerializeField, HideInInspector] private float standHeight = 1.8f;
    public float StandHeight => GetComponent<Map003Player>() is Map003Player player ? player.standHeight : standHeight;
    [SerializeField, HideInInspector] private float crouchHeight = 1.16f;
    public float CrouchHeight => GetComponent<Map003Player>() is Map003Player player ? player.crouchHeight : crouchHeight;
    internal void CopyLegacyPlayerSettings(Map003Player settings)
    {
        settings.walkSpeed = walkSpeed;
        settings.backwardSpeed = backwardSpeed;
        settings.runSpeed = runSpeed;
        settings.crouchSpeed = crouchSpeed;
        settings.crawlSpeed = crawlSpeed;
        settings.jumpHeight = jumpHeight;
        settings.gravity = gravity;
        settings.mouseSensitivity = mouseSensitivity;
        settings.standHeight = standHeight;
        settings.crouchHeight = crouchHeight;
    }
    // Map003 pickups are intentional and use the same key in solo and online rounds.
    public bool manualSoloPickup => true;

#if ENABLE_INPUT_SYSTEM
    [Header("Phím Map003")]
    public Key forward=Key.W, backward=Key.S, left=Key.A, right=Key.D;
    public Key run=Key.E, jump=Key.Q;
    public Key crawl=Key.C, sit=Key.X;
    public Key interact=Key.R, pickup=Key.M, useItem=Key.F, drop=Key.N, stow=Key.Z;
    [SerializeField, HideInInspector] private int keyLayoutVersion;

    internal void UpgradeKeyLayout()
    {
        if(keyLayoutVersion>=1) return;
        forward=Key.W; backward=Key.S; left=Key.A; right=Key.D;
        crawl=Key.C; sit=Key.X; run=Key.E; jump=Key.Q;
        pickup=Key.M; drop=Key.N; useItem=Key.F; interact=Key.R; stow=Key.Z;
        keyLayoutVersion=1;
#if UNITY_EDITOR
        if(!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    public bool Held(Key key) =>
        Keyboard.current!=null && key!=Key.None && Keyboard.current[key].isPressed;
    public bool Pressed(Key key) =>
        Keyboard.current!=null && key!=Key.None && Keyboard.current[key].wasPressedThisFrame;

    private static string Caption(Key key)
    {
        if(key==Key.None) return "—";
        var name=Keyboard.current!=null?Keyboard.current[key].displayName:null;
        return string.IsNullOrEmpty(name)?key.ToString():name;
    }
#endif

#if UNITY_EDITOR
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall -= RefreshPreview;
        UnityEditor.EditorApplication.delayCall += RefreshPreview;
    }

    private void RefreshPreview()
    {
        if(this==null||Application.isPlaying) return;
#if ENABLE_INPUT_SYSTEM
        UpgradeKeyLayout();
#endif
        GetComponent<Map003>()?.RefreshHudPreviewKeys();
    }
#endif

    public string GameplaySummary(bool online)
    {
#if ENABLE_INPUT_SYSTEM
        return $"{Caption(forward)}/{Caption(backward)} - Đi tới / đi lùi chậm\t{Caption(left)}/{Caption(right)} - Sang trái / phải\n"+
            $"{Caption(crawl)} - Bò / đứng\t{Caption(sit)} - Ngồi / đứng\n"+
            $"{Caption(run)} - Chạy nhanh\t{Caption(jump)} - Nhảy\n"+
            $"{Caption(pickup)} - Nhặt vật phẩm\t{Caption(drop)} - Bỏ vật phẩm\n"+
            $"{Caption(useItem)} - Dùng món đang cầm\t{Caption(interact)} - Lắp chìa vào trạm\n"+
            $"{Caption(stow)} - Cất món vào túi";
#else
        return "W/S - Đi tới / đi lùi chậm\tA/D - Sang trái / phải\n"+
            "C - Bò / đứng\tX - Ngồi / đứng\nE - Chạy nhanh\tQ - Nhảy\n"+
            "M - Nhặt vật phẩm\tN - Bỏ vật phẩm\nF - Dùng món đang cầm\tR - Lắp chìa vào trạm\n"+
            "Z - Cất món vào túi";
#endif
    }
}

public partial class Map003
{
    public Map003Controls Controls => GetComponent<Map003Controls>();

    private void EnsureControls()
    {
        if (Controls!=null)
        {
#if ENABLE_INPUT_SYSTEM
            Controls.UpgradeKeyLayout();
#endif
            return;
        }
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.Undo.AddComponent<Map003Controls>(gameObject);
            return;
        }
#endif
        gameObject.AddComponent<Map003Controls>();
    }
}

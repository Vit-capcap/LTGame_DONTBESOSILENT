using System;
using System.Linq;
using PressurePump.Rooms;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003Monster : MonoBehaviour
{
    public enum Pose { Idle, Walk, Attack }

    internal const float DefaultRoomDetectionRadius = 50f;
    internal const float DefaultHallwayDetectionRadius = 60f;

    [Serializable]
    public sealed class Variant
    {
        public string label = "Bóng Tối";
        public GameObject prefab;
        [Range(0,24)] public int maximum = 24;
        [Min(.05f)] public float scale = 1f;
        public Vector3 modelOffset;
        public float yawOffset;
        [Min(.05f)] public float walkSpeed = 2.35f;
        [Min(0f), Tooltip("Bán kính phát hiện người chơi khi quái ở trong phòng tối.")]
        public float detectionRadius = DefaultRoomDetectionRadius;
        [Min(0f)] public float watchedRange = 100f;
        [Range(.15f,2.2f)] public float attackRange = 1.65f;
        [Min(.2f)] public float attackCooldown = 1.2f;
        [Min(.1f)] public float eyeHeight = 1.15f;
        public Transform[] spawnMarkers;
        public Avatar avatar;
        public RuntimeAnimatorController animatorController;
        public AnimationClip idle, walk, attack;
        [Range(.15f,3f)] public float animationSpeed = 1f;
        public Material material;
        public bool tintPrefab;
        public Color color = new Color(.26f,.12f,.16f);

        internal MapMonsterRoster.Species Build() => new MapMonsterRoster.Species
        {
            label=label, prefab=prefab, count=maximum, scale=scale, modelOffset=modelOffset,
            yawOffset=yawOffset, patrolSpeed=walkSpeed, chaseSpeed=walkSpeed,
            detection=MapMonsterRoster.Detection.Watched, hearingRange=0f, sightRange=detectionRadius,
            watchedRange=watchedRange, attackRange=attackRange, attackCooldown=attackCooldown, eyeHeight=eyeHeight,
            spawnPoints=spawnMarkers, avatar=avatar, animatorOverride=animatorController, idle=idle, patrol=walk, chase=walk, attack=attack,
            animationSpeed=animationSpeed, materialOverride=material, tintPrefab=tintPrefab, color=color
        };

        internal static Variant FromLegacy(MapMonsterRoster.Species spec) => new Variant
        {
            label=spec.label, prefab=spec.prefab, maximum=spec.count, scale=spec.scale, modelOffset=spec.modelOffset,
            yawOffset=spec.yawOffset, walkSpeed=spec.chaseSpeed, detectionRadius=DefaultRoomDetectionRadius,
            watchedRange=spec.watchedRange, attackRange=spec.attackRange, attackCooldown=spec.attackCooldown,
            eyeHeight=spec.eyeHeight, spawnMarkers=spec.spawnPoints, avatar=spec.avatar, animatorController=spec.animatorOverride,
            idle=spec.idle, walk=spec.patrol != null ? spec.patrol : spec.chase, attack=spec.attack,
            animationSpeed=spec.animationSpeed, material=spec.materialOverride, tintPrefab=spec.tintPrefab, color=spec.color
        };
    }

    [Serializable]
    public sealed class RoomCount
    {
        [Range(1,9)] public int room = 1;
        [Range(0,8)] public int count = 2;
    }

    [Range(0,9)] public int occupiedRooms = 7;
    [Range(0,8)] public int monstersPerRoom = 2;
    [Tooltip("Đặt số riêng cho phòng 01–09. Phòng đặt 0 sẽ trống. Các phòng còn lại dùng Monsters Per Room.")]
    public RoomCount[] perRoomOverrides = Array.Empty<RoomCount>();
    [Tooltip("Tổng số quái tối đa trong phòng mạng là 24. Mốc đặt tay phải nằm trong phòng tối.")]
    public Variant[] variants = { new Variant() };
    [Min(0f), Tooltip("Bán kính phát hiện người chơi khi quái ở ngoài phòng tối.")]
    public float hallwayDetectionRadius = DefaultHallwayDetectionRadius;
    [SerializeField, HideInInspector] private bool detectionRadiusUpgraded;
    public LayerMask sightBlockers = Physics.DefaultRaycastLayers;
    public bool testWithoutLobby = true;
    [Tooltip("Nếu bật, quái trong phòng tối chỉ hiện khi đèn pin chiếu tới.")]
    public bool hideUntilFlashlight;
    [Header("Hình ảnh và di chuyển")]
    [Range(0f, .75f), Tooltip("Mức làm tối màu của mô hình. 0 giữ độ sáng gốc.")]
    public float modelDarkness = .22f;
    [Min(.3f), Tooltip("Khoảng cách tối thiểu giữa tâm hai quái trong cùng phòng.")]
    public float minimumSeparation = 1f;
    public Sprite portrait;
    public Pose previewPose;
    [Range(0,1)] public float previewFrame = .35f;

    internal string DisplayName => variants?.FirstOrDefault(type => type != null && type.maximum > 0)?.label ?? "Bóng Tối";
    private void OnValidate() => UpgradeDetectionRadius();

    private void UpgradeDetectionRadius()
    {
        if (detectionRadiusUpgraded) return;
        foreach (var variant in variants ?? Array.Empty<Variant>())
            if (variant != null) variant.detectionRadius = DefaultRoomDetectionRadius;
        detectionRadiusUpgraded = true;
    }

    internal MapMonsterRoster.Species[] Types()
    {
        UpgradeDetectionRadius();
        return (variants ?? Array.Empty<Variant>()).Where(type => type != null).Select(type =>
        {
            var spec = type.Build();
            spec.modelBrightness = 1f - Mathf.Clamp01(modelDarkness);
            return spec;
        }).ToArray();
    }

    public static AnimationClip FindClip(AnimationClip[] clips, Pose pose, Avatar avatar)
    {
        string[] terms = pose switch
        {
            Pose.Walk => new[] { "walk", "patrol", "locomotion", "run", "move" },
            Pose.Attack => new[] { "attack", "bite", "strike", "claw", "hit", "atk" },
            _ => new[] { "idle", "stand", "rest", "breathe" }
        };

        bool Compatible(AnimationClip clip) => clip != null && !clip.legacy && clip.length > .001f &&
            !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase) &&
            (!clip.isHumanMotion || (avatar != null && avatar.isHuman && avatar.isValid));

        foreach (string term in terms)
        {
            var exact = Array.Find(clips, clip => Compatible(clip) && clip.name.Equals(term, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;
        }
        foreach (string term in terms)
        {
            var match = Array.Find(clips, clip => Compatible(clip) &&
                clip.name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
            if (match != null) return match;
        }
        return null;
    }

#if UNITY_EDITOR
    internal void SamplePreview(MapMonsterRoster.Species species, GameObject model)
    {
        var animator = model.GetComponentInChildren<Animator>(true);
        if (animator == null) return;

        var clip = previewPose switch { Pose.Walk => species.patrol, Pose.Attack => species.attack, _ => species.idle };
        var controller = species.animatorOverride != null ? species.animatorOverride : animator.runtimeAnimatorController;
        if (clip == null && controller != null)
            clip = FindClip(controller.animationClips, previewPose, species.avatar != null ? species.avatar : animator.avatar);
        if (clip != null) clip.SampleAnimation(animator.gameObject, clip.length * previewFrame);
    }
#endif
}

using PressurePump.Player;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003ItemActions : MonoBehaviour
{
    // Kept for existing scenes and the Map003 lighting/vision adapters.
    internal static float FlashlightRange => PlayerItemActionsCharaters.Current.flashlightRange;
    internal float flashlightPower => PlayerItemActionsCharaters.Current.flashlightPower;
    internal float TorchAngle => Mathf.Clamp(PlayerItemActionsCharaters.Current.flashlightAngle, 5f, 150f);
    internal float SlippersSpeedMultiplier => PlayerItemActionsCharaters.Current.SlippersMultiplier;
    internal float stoneDistance => PlayerItemActionsCharaters.Current.ThrowRange;
    internal float strikeDistance => PlayerItemActionsCharaters.Current.StrikeRange;
    internal Color safeTeammateColor => PlayerItemActionsCharaters.Current.normalColor;
    internal Color targetedTeammateColor => PlayerItemActionsCharaters.Current.targetedColor;
    [SerializeField, HideInInspector] private float soundVolume = .65f;
    [SerializeField, HideInInspector] private AudioClip stoneClip, strikeClip, dropClip;

    internal void ConfigureTorch(Light light)
    {
        if (light != null) PlayerItemActionsCharaters.Current.ApplyFlashlight(light);
    }

    internal Vector3 Target(Transform player, Camera view, float distance)
    {
        Vector3 origin=player.position;
        Vector3 forward=Vector3.ProjectOnPlane(view!=null?view.transform.forward:player.forward,Vector3.up).normalized;
        if(forward.sqrMagnitude<.001f) forward=player.forward;
        // Bỏ qua collider của người đang dùng vật phẩm.
        float length=distance;
        foreach(var hit in Physics.RaycastAll(origin+Vector3.up*.85f,forward,distance,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            if(hit.collider!=null&&!hit.collider.transform.IsChildOf(player)) length=Mathf.Min(length,hit.distance-.28f);
        Vector3 point=origin+forward*Mathf.Max(.15f,length);
        if(Physics.Raycast(point+Vector3.up*.55f,Vector3.down,out var floor,2.05f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!floor.collider.transform.IsChildOf(player))
            return floor.point;
        return distance<=3f?point:origin;
    }

    internal void PlayImpact(string kind,Vector3 point)
    {
        AudioClip clip=kind switch { "throw"=>stoneClip, "strike"=>strikeClip, _=>dropClip };
        var map = GetComponent<Map003>();
        if (kind == "throw" && map != null && map.IsWading(point))
            kind = "throw_water";
        PlayerAudioCharaters.Current.Play(kind, point, clip, soundVolume);
    }
}

public partial class Map003
{
    internal Map003ItemActions ItemActions => GetComponent<Map003ItemActions>();

    private void EnsureItemActions()
    {
        if(ItemActions!=null) return;
#if UNITY_EDITOR
        if(!Application.isPlaying)
        {
            UnityEditor.Undo.AddComponent<Map003ItemActions>(gameObject);
            return;
        }
#endif
        gameObject.AddComponent<Map003ItemActions>();
    }
}

using UnityEngine;
using PressurePump.Rooms;

[DisallowMultipleComponent]
public sealed class Map003Hunt : MonoBehaviour
{
    public enum PreviewPose { Idle, Walk, Run, Attack, Watched }
    [Tooltip("Ảnh quái hiện trong cửa sổ Luật chơi Map003.")]
    public Sprite portrait;
    public PreviewPose previewPose;
    [Range(0,1)] public float previewFrame=.35f;
    public MapMonsterRoster Roster => GetComponent<MapMonsterRoster>();
    internal string DisplayName
    {
        get
        {
            var species=Roster?.species;
            if(species!=null)
                foreach(var entry in species)
                    if(entry!=null&&entry.count>0&&!string.IsNullOrWhiteSpace(entry.label))
                        return entry.label;
            return "Bóng Tối";
        }
    }

#if UNITY_EDITOR
    internal void SamplePreview(MapMonsterRoster.Species species,GameObject model)
    {
        var clip=previewPose switch
        {
            PreviewPose.Walk=>species.patrol,PreviewPose.Run=>species.chase,
            PreviewPose.Attack=>species.attack,PreviewPose.Watched=>species.watched,_=>species.idle
        };
        var animator=model.GetComponentInChildren<Animator>(true);
        if(clip!=null&&animator!=null) clip.SampleAnimation(animator.gameObject,clip.length*previewFrame);
    }
#endif
}

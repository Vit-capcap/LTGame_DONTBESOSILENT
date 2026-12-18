using UnityEngine;
using PressurePump.Player;

public sealed class Map003HeldView : SharedHeldItemView
{
    protected override Vector3 HeldOffset => new Vector3(.27f, -.25f, .66f);
    protected override Quaternion HeldRotation => Quaternion.Euler(10f, -16f, 0f);
    protected override float HeldSize => .32f;
    protected override bool ScaleDisplay => true;

    internal void Show(Map003Items settings, string item, int keyIndex = 0)
    {
        ShowVisual(settings != null ? item : null, keyIndex, (settings, item, keyIndex), static (root, data) =>
        {
            var visual = data.settings.CreatePlanVisual(data.item, root, root.position, data.keyIndex);
            visual.localPosition = Vector3.zero;
            return visual;
        });
    }
}

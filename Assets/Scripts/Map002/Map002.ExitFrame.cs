using UnityEngine;

public partial class Map002
{
    internal float ExitFrameHeight => ceilingHeight;

    internal void HideLegacyExitSign()
    {
        if (door == null || door.parent == null) return;
        foreach (var sign in door.parent.GetComponentsInChildren<TextMesh>(true))
            if (sign.text == "EXIT") sign.gameObject.SetActive(false);
    }
}

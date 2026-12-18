using System.Linq;
using PressurePump.Player;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003Controls : MonoBehaviour
{
    public string GameplaySummary(bool online) =>
        string.Join("\n", SharedPlayerInput.GameplayRows().Select(row =>
            string.IsNullOrEmpty(row.right) ? row.left : $"{row.left}\t{row.right}"));
}

public partial class Map003
{
    public Map003Controls Controls => GetComponent<Map003Controls>();

    private void EnsureControls()
    {
        if (Controls != null) return;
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

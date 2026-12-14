using System;
using UnityEngine;

public partial class Map003
{
    internal T EnsureSystem<T>(Action<T> migrate = null) where T : MonoBehaviour
    {
        if (TryGetComponent<T>(out var existing)) return existing;
#if UNITY_EDITOR
        var system = Application.isPlaying ? gameObject.AddComponent<T>() : UnityEditor.Undo.AddComponent<T>(gameObject);
#else
        var system = gameObject.AddComponent<T>();
#endif
        migrate?.Invoke(system);
#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(system);
#endif
        return system;
    }

    private void EnsureMapSystems()
    {
        EnsureControls();
        EnsurePlayerSettings();
        EnsureLighting();
        EnsureWater();
        EnsureItemActions();
        EnsureCharacters();
        EnsureRoster();
        var inventory = EnsureSystem<Map003Items>();
        inventory.UpgradeEquipment();
        inventory.EnsureItemSystems(this);
    }
}

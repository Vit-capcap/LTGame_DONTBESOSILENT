using UnityEngine;

namespace PressurePump.MapTwo
{
    internal static class Map002Hierarchy
    {
        internal const string ItemName = "Generated Item";
        internal const string DecorationsName = "Generated Item Decorations";
        internal const string SupportsName = "Generated Item Supports";
        internal const string KeysName = "Generated Item Keys";
        internal const string TasksName = "Generated Item Tasks";
        internal const string HudName = "Generated HUD";
        internal static readonly string[] PickupNames = { SupportsName, KeysName, TasksName };

        internal static Transform ItemRoot(Transform map) => Ensure(map, ItemName, false);
        internal static Transform DecorationGroup(Transform items) => Ensure(items, DecorationsName, false);

        internal static void CreatePickupGroups(Transform items, bool preview = false)
        {
            foreach (string name in PickupNames) Ensure(items, name, preview);
        }

        internal static Transform PickupGroup(Transform items, string kind, bool preview = false)
        {
            string name = Map002Rules.Same(kind, "key") ? KeysName :
                System.Array.Exists(Map002Rules.MissionKinds, id => Map002Rules.Same(id,kind)) ? TasksName :
                SupportsName;
            return Ensure(items, name, preview);
        }

        private static Transform Ensure(Transform parent, string name, bool preview)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing;
            var group = Map002Stage.Group(parent, name);
            if (preview)
                group.gameObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
#if UNITY_EDITOR
            else if (!Application.isPlaying)
                UnityEditor.Undo.RegisterCreatedObjectUndo(group.gameObject, "Tạo nhóm Map002");
#endif
            return group;
        }
    }
}

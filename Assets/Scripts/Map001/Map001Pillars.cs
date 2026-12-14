using UnityEngine;
using static PressurePump.MapOne.Map001Stage;

namespace PressurePump.MapOne
{
    [DisallowMultipleComponent]
    public sealed class Map001Pillars : MonoBehaviour
    {
        [Header("Trụ tròn và biển phân khu")]
        public Material pillarMaterial;
        public Color pillarColor=new Color(.35f,.39f,.43f), pillarInLight=new Color(.53f,.64f,.64f);
        [Tooltip("Số cột rải ngẫu nhiên. -1 dùng số lượng từ cài đặt cũ.")]
        [Range(-1,225)] public int pillarCount = -1;
        public int pillarSeed = 6719;
        [Min(0)] public float pillarSpacing = 5f;
        [HideInInspector] public int pillarRows = 5, pillarColumns = 5;
        [Min(1)] public float pillarMargin=40, pillarDiameter=12, pillarHeight=50;
        public bool pillarMatchWallHeight=true, showSigns=true;
        [Min(1)] public float signHeight=10, signWidth=8;
        public Color signColor=new Color(.61f,.98f,.85f), plateColor=new Color(.08f,.14f,.16f);

        internal void Build(Map001Stage stage,Transform root)
        {
            var plate=stage.Surface(plateColor,new Color(.35f,.51f,.50f));
            var group = Group(root, "Cột rải ngẫu nhiên · biển phân khu");
            var material = pillarMaterial != null ? pillarMaterial : stage.Surface(pillarColor, pillarInLight);
            var random = stage.PlacementRandom(pillarSeed);
            float diameter = Mathf.Max(1f, pillarDiameter);
            float radius = diameter * .5f;
            float height = pillarMatchWallHeight ? stage.wallHeight : Mathf.Clamp(pillarHeight, 1f, stage.wallHeight);
            int requested = pillarCount >= 0 ? pillarCount : Mathf.Clamp(pillarRows, 0, 15) * Mathf.Clamp(pillarColumns, 0, 15);
            int count = 0;
            for (int attempt = 0; attempt < requested; attempt++)
            {
                if (!stage.TryRandomObstacle(random, radius, pillarMargin, pillarSpacing, 3f, out var spot)) continue;
                stage.AddObstacle(spot, radius);
                string code = $"C{++count:00}";
                var node = Group(group, "Cột " + code);
                node.localPosition = new Vector3(spot.x, 0f, spot.y);
                node.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                var column = Primitive(PrimitiveType.Cylinder, "Thân trụ", node, Vector3.up * height * .5f,
                    new Vector3(diameter, height * .5f, diameter), material, false);
                var shell = column.AddComponent<MeshCollider>();
                shell.sharedMesh = column.GetComponent<MeshFilter>().sharedMesh;
                shell.convex = true;
                stage.RegisterPlayerSolid(shell);
                if (!showSigns) continue;

                float boardHeight = Mathf.Clamp(signHeight, 1f, Mathf.Max(1f, height - .4f));
                for (int face = 0; face < 4; face++)
                {
                    var rotation = Quaternion.Euler(0f, 90f * face, 0f);
                    var outward = rotation * Vector3.back;
                    var position = outward * (radius + .14f) + Vector3.up * boardHeight;
                    var board = Box("Biển " + code, node, position,
                        new Vector3(signWidth, signWidth * .38f, .21f), plate, false);
                    board.transform.localRotation = rotation;
                    Text(node, position + outward * .13f, code, signColor, signWidth * .036f).transform.localRotation = rotation;
                }
            }

            if (count < requested)
                Debug.LogWarning($"Map001: đặt được {count}/{requested} cột trong vùng sàn trống.", this);
        }
    }
}

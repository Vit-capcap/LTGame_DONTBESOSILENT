using UnityEngine;
using UnityEngine.UI;

namespace PressurePump.Hub
{
    public sealed class MainHubIcon : Graphic
    {
        public enum Kind { Play, Hanger, Backpack, Shop, Profile, History, Coin, Map, Box }
        [SerializeField] private Kind symbol;
        public Kind Symbol
        {
            get => symbol;
            set { symbol = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            Rect area = GetPixelAdjustedRect();
            float scale = Mathf.Min(area.width, area.height);
            Vector2 P(float x, float y) => area.center + new Vector2(x - 0.5f, 0.5f - y) * scale;
            void Line(float x1, float y1, float x2, float y2)
            {
                Vector2 a = P(x1, y1), b = P(x2, y2);
                Vector2 delta = b - a;
                Vector2 normal = new Vector2(-delta.y, delta.x).normalized * scale * 0.024f;
                int index = vertices.currentVertCount;
                vertices.AddVert(a - normal, color, Vector2.zero);
                vertices.AddVert(a + normal, color, Vector2.zero);
                vertices.AddVert(b + normal, color, Vector2.zero);
                vertices.AddVert(b - normal, color, Vector2.zero);
                vertices.AddTriangle(index, index + 1, index + 2);
                vertices.AddTriangle(index, index + 2, index + 3);
            }
            void Path(params float[] points)
            {
                for (int i = 2; i < points.Length; i += 2)
                    Line(points[i - 2], points[i - 1], points[i], points[i + 1]);
            }
            void Ring(float cx, float cy, float rx, float ry)
            {
                for (int i = 0; i < 18; i++)
                {
                    float a = i * Mathf.PI / 9, b = (i + 1) * Mathf.PI / 9;
                    Line(cx + rx * Mathf.Cos(a), cy + ry * Mathf.Sin(a),
                        cx + rx * Mathf.Cos(b), cy + ry * Mathf.Sin(b));
                }
            }

            switch (Symbol)
            {
                case Kind.Play:
                    vertices.AddVert(P(.24f, .14f), color, Vector2.zero);
                    vertices.AddVert(P(.24f, .86f), color, Vector2.zero);
                    vertices.AddVert(P(.85f, .50f), color, Vector2.zero);
                    vertices.AddTriangle(0, 1, 2);
                    break;
                case Kind.Hanger:
                    Path(.39f,.25f,.43f,.14f,.56f,.13f,.63f,.24f,.58f,.35f,.50f,.39f,.50f,.49f,.88f,.76f,.85f,.85f,.15f,.85f,.12f,.76f,.50f,.49f);
                    break;
                case Kind.Backpack:
                    Path(.35f,.28f,.35f,.15f,.65f,.15f,.65f,.28f);
                    Path(.20f,.80f,.20f,.39f,.30f,.27f,.70f,.27f,.80f,.39f,.80f,.80f,.70f,.90f,.30f,.90f,.20f,.80f);
                    Path(.31f,.75f,.31f,.59f,.69f,.59f,.69f,.75f,.31f,.75f);
                    break;
                case Kind.Shop:
                    Path(.18f,.38f,.82f,.38f,.88f,.89f,.12f,.89f,.18f,.38f);
                    Path(.35f,.49f,.35f,.29f,.42f,.16f,.58f,.16f,.65f,.29f,.65f,.49f);
                    break;
                case Kind.Profile:
                    Path(.12f,.23f,.88f,.23f,.88f,.79f,.12f,.79f,.12f,.23f);
                    Ring(.34f,.43f,.11f,.11f);
                    Path(.21f,.68f,.27f,.59f,.41f,.59f,.47f,.68f);
                    Line(.54f,.41f,.77f,.41f); Line(.54f,.58f,.77f,.58f);
                    break;
                case Kind.History:
                    Ring(.52f,.50f,.35f,.35f);
                    Path(.51f,.26f,.51f,.51f,.68f,.61f);
                    Path(.11f,.24f,.16f,.47f,.33f,.32f);
                    break;
                case Kind.Coin:
                    Ring(.50f,.38f,.34f,.19f);
                    Path(.16f,.38f,.16f,.59f,.24f,.71f,.50f,.77f,.76f,.71f,.84f,.59f,.84f,.38f);
                    break;
                case Kind.Map:
                    Path(.12f,.28f,.37f,.16f,.63f,.29f,.87f,.16f,.87f,.75f,.63f,.87f,.37f,.74f,.12f,.87f,.12f,.28f);
                    Line(.37f,.16f,.37f,.74f); Line(.63f,.29f,.63f,.87f);
                    break;
                case Kind.Box:
                    Path(.13f,.29f,.50f,.12f,.87f,.29f,.87f,.71f,.50f,.88f,.13f,.71f,.13f,.29f,.50f,.46f,.87f,.29f);
                    Line(.50f,.46f,.50f,.88f);
                    break;
            }
        }
    }
}

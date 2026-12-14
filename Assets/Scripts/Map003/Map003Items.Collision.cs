using UnityEngine;

public partial class Map003Items
{
    private static void AddSolidCollider(Transform model, bool pickup = false)
    {
        var renderers = Measure(model.gameObject, model);
        if (renderers.Count == 0 && !pickup) return;

        var bounds = new Bounds(Vector3.zero, Vector3.one * .12f);
        if (renderers.Count > 0)
        {
            bounds = TransformBounds(renderers[0].bounds, renderers[0].toMap);
            for (int i = 1; i < renderers.Count; i++)
                bounds.Encapsulate(TransformBounds(renderers[i].bounds, renderers[i].toMap));
        }

        if (pickup)
        {
            // The loose model is lifted above the spawn point. Block movement down to that point.
            Vector3 foot = bounds.center;
            foot.y = Mathf.Min(bounds.min.y, model.InverseTransformVector(Vector3.down * .44f).y);
            bounds.Encapsulate(foot);
        }

        var solid = new GameObject("Va chạm vật phẩm");
        solid.transform.SetParent(model, false);
        var box = solid.AddComponent<BoxCollider>();
        box.center = bounds.center;
        Vector3 size = bounds.size;
        box.size = new Vector3(Mathf.Max(.05f, size.x), Mathf.Max(.05f, size.y), Mathf.Max(.05f, size.z));
        if (pickup) solid.AddComponent<Map003DroppedItemCollision>();
    }
}

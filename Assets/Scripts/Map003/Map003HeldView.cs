using UnityEngine;
using PressurePump.Player;

[DisallowMultipleComponent]
public sealed class Map003HeldView : MonoBehaviour
{
    private string shown;
    private int shownKeyIndex;
    private Transform model;

    private void LateUpdate()
    {
        AnimationPlayer.Local?.AnimateHeldItem(model, new Vector3(.27f, -.25f, .66f), Quaternion.Euler(10f, -16f, 0f));
    }

    internal void Show(Map003Items settings,string item) => Show(settings, item, 0);

    internal void Show(Map003Items settings,string item,int keyIndex)
    {
        if (string.IsNullOrEmpty(item) && model != null && AnimationPlayer.Local?.ShowingRelease == true) return;
        if (shown == item && shownKeyIndex == keyIndex) return;
        shown = item;
        shownKeyIndex = keyIndex;
        if(model!=null)
        {
            model.gameObject.SetActive(false);
            Destroy(model.gameObject);
            model = null;
        }
        if(string.IsNullOrEmpty(item)||settings==null) return;

        var root=new GameObject("Map003 · vật phẩm đang cầm").transform;
        root.SetParent(transform,false);
        root.localPosition=new Vector3(.27f,-.25f,.66f);
        root.localEulerAngles=new Vector3(10f,-16f,0f);
        var visual=settings.CreatePlanVisual(item,root,root.position,keyIndex);
        visual.localPosition=Vector3.zero;
        var renderers=visual.GetComponentsInChildren<Renderer>();
        if(renderers.Length>0)
        {
            Bounds bounds=renderers[0].bounds;
            foreach(var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            float extent=Mathf.Max(bounds.size.x,Mathf.Max(bounds.size.y,bounds.size.z));
            if(extent>.001f)
            {
                visual.localPosition=-root.InverseTransformPoint(bounds.center);
                root.localScale=Vector3.one*(.32f/extent);
            }
        }
        model=root;
    }
}

using System.Linq;
using PressurePump.Rooms;
using PressurePump.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace PressurePump.MapOne
{
    [DisallowMultipleComponent]
    public sealed class Map001HeldView : MonoBehaviour
    {
        private Transform display;
        private string shownId;
        private bool shownChest;

        private void LateUpdate()
        {
            AnimationPlayer.Local?.AnimateHeldItem(display, new Vector3(.11f, -.19f, .62f), Quaternion.identity);
        }

        internal void Show(Map001Stage stage,RoomItem item)
        {
            if (item == null && display != null && AnimationPlayer.Local?.ShowingRelease == true) return;
            if(item?.id==shownId&&(item==null||item.chest==shownChest)) return;
            shownId=item?.id;
            shownChest=item?.chest==true;
            if(display!=null)
            {
                display.gameObject.SetActive(false);
                Destroy(display.gameObject);
                display=null;
            }
            if(item==null||stage==null) return;

            display=Map001Stage.Group(transform,"Vật phẩm đang cầm");
            display.localPosition=new Vector3(.11f,-.19f,.62f);
            var model=Map001Stage.Group(display,"Mô hình trên tay");
            stage.Items.CreatePickupVisual(stage,model,item);
            foreach(var marker in model.GetComponentsInChildren<SpriteRenderer>())
                marker.transform.localRotation=Quaternion.identity;
            foreach(var label in model.GetComponentsInChildren<TextMesh>())
                label.transform.localRotation=Quaternion.identity;
            foreach(var light in model.GetComponentsInChildren<Light>(true)) light.enabled=false;
            foreach(var camera in model.GetComponentsInChildren<Camera>(true)) camera.enabled=false;
            foreach(var audio in model.GetComponentsInChildren<AudioSource>(true)) audio.enabled=false;
            foreach(var listener in model.GetComponentsInChildren<AudioListener>(true)) listener.enabled=false;
            var renderers=model.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
            if(renderers.Length==0) return;
            Bounds bounds=renderers[0].bounds;
            foreach(var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            Vector3 center=model.InverseTransformPoint(bounds.center);
            float size=Mathf.Max(.01f,bounds.size.x,bounds.size.y,bounds.size.z);
            model.localScale=Vector3.one*(.26f/size);
            model.localPosition=-center*model.localScale.x;
        }
    }
}

using PressurePump.Player;
using System.Linq;
using UnityEngine;

namespace PressurePump.Rooms
{
    public sealed partial class RoundWorld
    {
        private Map003HeldView map003HeldView;
        private int lastMap003Impact;
        private float itemActionAfter;
        private const float Map003ThrowSeconds=.4f;
        private readonly System.Collections.Generic.Dictionary<string,(Vector3 origin,float started,Vector3 landing)>
            map003Throws=new System.Collections.Generic.Dictionary<string,(Vector3,float,Vector3)>();

        private bool Map003ActiveEquipment(RoomMember player,string kind) =>
            player?.held==kind&&player.heldActive;

        private void StowMap003Equipment()
        {
            selected=null;
            Queue(new RoomOrder{op="hold",item="none"});
            if(map003Hud?.CurrentPage==Map003Hud.Page.Phone)
                map003Hud.Open(Map003Hud.Page.Closed);
        }

        private void UseMap003Equipment()
        {
            var me=Local;
            if(me==null || me.down || me.exited || me.dead || motor==null) return;
            var item=RoomFlow.State.items.FirstOrDefault(copy=>copy!=null&&!copy.used&&
                copy.id==selected&&copy.carrier==me.id);
            if(item==null) { status="Chọn vật phẩm trong túi đồ."; return; }
            if(item.id!=me.heldItem) { Queue(new RoomOrder{op="hold",item=item.id}); return; }
            if(item.kind is "flashlight" or "slippers" or "map" or "phone")
            {
                if(item.kind=="phone" && !PlayerItemActionsCharaters.Current.allowPhoneChat)
                { status="Điện thoại đã tắt chức năng nhắn tin."; return; }
                Queue(new RoomOrder{op="activate",item=item.id,itemActive=!me.heldActive});
            }
            else if(item.kind is "stick" or "stone")
            {
                if(Time.unscaledTime<itemActionAfter) return;
                bool thrown=item.kind=="stone";
                var actions=PlayerItemActionsCharaters.Current;
                itemActionAfter=Time.unscaledTime+(thrown?Map003ThrowSeconds:actions.StrikeCooldown);
                var settings=map3.ItemActions;
                var point=settings.Target(motor.transform,motor.View,thrown?settings.stoneDistance:settings.strikeDistance);
                if(thrown)
                {
                    var delta=point-motor.transform.position;
                    if(Mathf.Abs(delta.y)>1.6f || delta.sqrMagnitude>16.5f*16.5f)
                    { status="Điểm ném nằm ngoài tầm."; return; }
                }
                else
                {
                    var chest=RoomFlow.State.items.FirstOrDefault(entry=>entry!=null&&entry.chest&&
                        !entry.used&&entry.carrier==null&&entry.p!=null&&
                        Vector3.Distance(point,RoomFlow.Vec(entry.p))<1.4f&&
                        Vector3.Distance(motor.transform.position,RoomFlow.Vec(entry.p))<=3f);
                    if(chest!=null)
                    {
                        Queue(new RoomOrder{op="pick",item=chest.id,noise=PlayerAudioCharaters.Current.Noise("strike")});
                        return;
                    }
                }
                Queue(new RoomOrder
                {
                    op=thrown?"throw":"strike",item=item.id,p=RoomFlow.Vec(point),
                    noise=PlayerAudioCharaters.Current.Noise(thrown?"throw":"strike")
                });
                if(thrown) selected=null;
            }
            else status="Món này dùng cho trạm bơm hoặc nhiệm vụ.";
        }

        private void PlayMap003Impacts(RoomState state)
        {
            foreach(var id in map003Throws.Keys.ToArray())
            {
                var flight=map003Throws[id];
                if(Time.unscaledTime-flight.started<Map003ThrowSeconds) continue;
                map003Throws.Remove(id);
                map3.ItemActions.PlayImpact("throw",flight.landing);
            }
            if(state.impacts==null) return;
            foreach(var impact in state.impacts)
            {
                if(impact?.p==null || impact.sequence<=lastMap003Impact) continue;
                lastMap003Impact=impact.sequence;
                if(impact.kind=="throw" && impact.start!=null && !string.IsNullOrEmpty(impact.item))
                    map003Throws[impact.item]=(RoomFlow.Vec(impact.start)+Vector3.up*.9f,
                        Time.unscaledTime,RoomFlow.Vec(impact.p));
                else
                    map3.ItemActions.PlayImpact(impact.kind,RoomFlow.Vec(impact.p));
            }
        }
    }
}

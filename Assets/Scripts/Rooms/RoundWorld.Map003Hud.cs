using PressurePump.Player;
using System;
using System.Collections;
using PressurePump.Navigation;
using System.Linq;
using UnityEngine;
using PressurePump.Items;

namespace PressurePump.Rooms
{
    public sealed partial class RoundWorld
    {
        private Map003Hud map003Hud;
        private float nextMap003HudDraw;

        private void PrepareMap003Hud()
        {
            map003Hud=map3?.BuildRoundHud();
            if(map003Hud==null) return;
            map003Hud.SelectItem=SelectMap003Item;
            map003Hud.SubmitPhone=SendMap003Message;
            map003Hud.Retry=()=>{ nextPlan=nextSpawn=nextSend=0f; status=map003StartupProblem=null; };
            map003Hud.Leave=()=>{ if(!terminal) StartCoroutine(LeaveMap003FromHud()); };
        }

        private IEnumerator LeaveMap003FromHud()
        {
            terminal=true;
            while(busy) yield return null;
            string error=null;
            long responseCode=0;
            if(RoomFlow.State!=null)
                yield return RoomFlow.Send(new RoomOrder{op="leave"},value=>error=value,code=>responseCode=code);
            if(error!=null && responseCode!=403 && responseCode!=404)
            {
                status=error;
                terminal=false;
                yield break;
            }
            RoomFlow.Forget();
            terminal=SceneNavigation.TryGo(GameScene.MainHub,out status);
        }

        private void SelectMap003Item(string id)
        {
            var me=Local;
            if(me==null || me.dead || me.exited || me.down) return;
            if(RoomFlow.State.items.Any(item=>item!=null&&!item.used&&item.carrier==me.id&&item.id==id))
            {
                selected=id;
                Queue(new RoomOrder{op="hold",item=id});
            }
        }

        private void SendMap003Message(string value)
        {
            var me=Local;
            if(me==null || me.dead || me.exited || me.down || !Map003ActiveEquipment(me,"phone")) return;
            if(PlayerItemActionsCharaters.Current.allowPhoneChat)
                Queue(new RoomOrder{op="phone_chat",text=value,noise=PlayerAudioCharaters.Current.Noise("phone")});
        }

        private void DrawMap003Hud(RoomState state,RoomMember me)
        {
            if(map003Hud==null || Time.unscaledTime<nextMap003HudDraw) return;
            nextMap003HudDraw=Time.unscaledTime+.12f;
            bool active=me!=null&&!me.dead&&!me.exited;
            var owned=me!=null&&!me.dead?(state.items??Array.Empty<RoomItem>())
                .Where(item=>item!=null&&!item.used&&item.carrier==me.id).ToArray():Array.Empty<RoomItem>();
            string missionId=me?.mission?.FirstOrDefault(id=>!string.IsNullOrEmpty(id));
            var task=missionId!=null?RoundItem(missionId):null;
            string objective=state.door?"Cửa thoát đã mở":
                state.pump?"Trạm đã nhận đủ ba chìa":state.keys>=3?"Đủ ba chìa · Tới trạm bơm":null;
            string hint=null;
            if(active&&motor!=null&&state.planReady&&!me.down&&map003Hud.CurrentPage==Map003Hud.Page.Closed)
            {
                Vector3 at=motor.transform.position;
                if(!state.pump&&state.switchPoint!=null&&Vector3.Distance(at,RoomFlow.Vec(state.switchPoint))<3.5f)
                    hint="Dùng phím tương tác tại trạm bơm";
                else
                {
                    var nearby=state.items?.Where(item=>item!=null&&!item.used&&item.carrier==null&&item.p!=null)
                        .OrderBy(item=>(RoomFlow.Vec(item.p)-at).sqrMagnitude).FirstOrDefault();
                    if(nearby!=null&&Map003PickupWithinReach(at, RoomFlow.Vec(nearby.p)))
                    {
                        string label=nearby.kind=="key"?map3.ItemSettings.KeyNameFor(nearby.keyIndex):
                            SharedMapItems.DisplayName(nearby, RoundItem(nearby.kind)?.label ?? content.NameOf(nearby.kind));
                        hint="Nhặt · "+label;
                    }
                }
            }
            var held=owned.FirstOrDefault(item=>item.id==me?.heldItem);
            string heldCaption=held==null?"Tay trống":"Đang cầm · "+(held.kind=="key"
                ? map3.ItemSettings.KeyNameFor(held.keyIndex) : RoundItem(held.kind)?.label??content.NameOf(held.kind));
            if(held?.kind is "flashlight" or "phone" or "map" or "slippers") heldCaption+=me.heldActive?" · Bật":" · Tắt";
            var huntSettings=map3.GetComponent<Map003Monster>();
            map003Hud.Draw(new Map003Hud.Data
            {
                monsterPortrait=huntSettings?.portrait,
                monsterName=huntSettings?.DisplayName,
                progress=$"CHÌA {state.keys}/3 · "+(state.door?"Cửa mở":state.pump?$"Nước rút · {Map003.FormatTime(Mathf.CeilToInt(state.map003PumpRemaining))}":"Cửa đóng"),
                location=active && motor != null ? map3.DescribePlayerLocation(motor.transform.position)
                    : me?.p != null ? map3.DescribePlayerLocation(RoomFlow.Vec(me.p)) : null,
                elapsedSeconds = state.seconds,
                clock = $"{(Map003PlanAccepted(state) ? Map003.FormatTime(state.seconds) : "Đang chuẩn bị")}   ·   {state.code}",
                objective=objective,
                note=Map003StartupNote(state),
                waiting = motor == null && (me == null || active) &&
                    (!string.IsNullOrEmpty(map003StartupProblem) ||
                        (map003PreparationStarted > 0f && Time.unscaledTime - map003PreparationStarted > 6f)),
                notice=Time.unscaledTime<phoneNoticeUntil?phoneNotice:null,
                hint=hint,
                heldCaption=heldCaption,
                teammates=active&&motor!=null&&Map003ActiveEquipment(me,"map")?
                    string.Join("\n",(state.players??Array.Empty<RoomMember>())
                        .Where(other=>other!=null&&other.id!=me.id&&other.p!=null&&!other.dead&&!other.exited)
                        .Select(other=>$"{other.name} · {Vector3.Distance(motor.transform.position,RoomFlow.Vec(other.p)):0} m")):null,
                room=state.code,
                round=state.round,
                messages=(state.chat??Array.Empty<RoomMessage>()).Where(message=>message!=null)
                    .Select(message=>$"{message.from}: {message.text}"),
                controls=map3.Controls.GameplaySummary(true),
                mission=missionId==null?null:task?.label??content.NameOf(missionId),
                missionKind=missionId,
                missionIcon=task?.icon,
                missionFound=missionId!=null&&owned.Any(item=>item.kind==missionId),
                phone=active&&!me.down&&PlayerItemActionsCharaters.Current.allowPhoneChat&&Map003ActiveEquipment(me,"phone"),
                players=(state.players??Array.Empty<RoomMember>()).Where(player=>player!=null)
                    .OrderBy(player=>player.slot).Select(player=>new Map003Hud.Player
                    {
                        id=player.id,slot=player.slot,dead=player.dead,
                        name=player.id==me?.id?$"{player.name} (Bạn)":player.name,
                        status=player.dead?"Đã chết":player.exited?"Đã thoát":player.wounded?"Bị thương":"Còn sống"
                    }),
                bag=owned.GroupBy(item=>(item.kind,item.keyIndex)).Select(group=>
                {
                    var item=group.FirstOrDefault(copy=>copy.id==selected)??group.First();
                    var spec=RoundItem(item.kind);
                    return new Map003Hud.Item
                    {
                        id=item.id,kind=item.kind,gold=item.kind=="coin"?group.Sum(copy=>copy.amount):0,
                        name=item.kind=="key"?map3.ItemSettings.KeyNameFor(item.keyIndex):
                            SharedMapItems.DisplayName(item, spec?.label ?? content.NameOf(item.kind)),
                        icon=item.kind=="key"?map3.ItemSettings.KeyIconFor(item.keyIndex):spec?.icon,
                        count=group.Count(),
                        selected=item.id==selected
                    };
                })
            });
        }
    }
}

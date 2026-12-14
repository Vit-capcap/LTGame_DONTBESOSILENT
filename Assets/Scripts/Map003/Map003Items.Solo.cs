using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Rooms;
using PressurePump.Player;
using UnityEngine;

public partial class Map003Items
{
    private sealed class SoloLoot
    {
        internal RoomItem item;
        internal Transform model, carrier;
        internal bool inFlight;
    }

    private readonly Dictionary<Transform,float> nextSoloStrike=new Dictionary<Transform,float>();
    private readonly List<SoloLoot> soloLoot=new List<SoloLoot>();
    private readonly Dictionary<Transform,string> soloTasks=new Dictionary<Transform,string>();
    private readonly Dictionary<Transform, bool> soloMissionResults = new Dictionary<Transform, bool>();
    private bool soloMissionsFinalized;
    private readonly Dictionary<Transform,SoloLoot> soloSelected=new Dictionary<Transform,SoloLoot>();
    private readonly HashSet<Transform> soloUsing=new HashSet<Transform>();
    private string soloNotice;
    private float soloNoticeUntil;
    private Map003 map;

    internal void BeginRound(Map003 owner, IEnumerable<RoomItem> plan)
    {
        map=owner;
        int next=1;
        foreach (var item in plan)
        {
            item.id=(next++).ToString();
            var model=CreateWorldPickup(item,RuntimeGroup(item.kind),RoomFlow.Vec(item.p),owner);
            if (item.kind == "key") owner.AddSoloKey(model, item.keyIndex);
            else soloLoot.Add(new SoloLoot{item=item,model=model});
        }
        TickSoloLoot();
    }

    internal void TickSoloLoot()
    {
        foreach(var loot in soloLoot)
        {
            if(loot.carrier!=null || !loot.model.gameObject.activeSelf) continue;
            Vector3 point=RoomFlow.Vec(loot.item.p);
            loot.model.position=point+Vector3.up*map.PickupLift(point);
        }
    }

    internal void AssignSoloMission(Transform player)
    {
        var available=soloLoot.Select(loot=>loot.item.kind).Where(IsMission).Distinct().ToArray();
        if(soloTasks.Count<available.Length) soloTasks[player]=available[soloTasks.Count];
    }

    internal void CollectSupport(Transform player,float radius)
    {
        Vector3 point = player.position;
        var best=soloLoot.Where(loot=>loot.carrier==null&&!loot.inFlight&&loot.model.gameObject.activeSelf&&
            WithinReach(RoomFlow.Vec(loot.item.p)))
            .OrderBy(loot=>(loot.model.position-point).sqrMagnitude).FirstOrDefault();
        if(best==null) return;
        if(best.item.chest) { Notice("Cầm gậy và bấm F để mở rương."); return; }
        best.carrier=player;
        best.model.gameObject.SetActive(false);
        player.GetComponent<AnimationPlayer>()?.PlayAction("pick_up");
        map.ItemActions.PlayImpact("pick_up", player.position);

        bool WithinReach(Vector3 position)
        {
            Vector3 delta = position - point;
            return Mathf.Abs(delta.y) <= 2.5f && delta.x * delta.x + delta.z * delta.z <= radius * radius;
        }
    }

    internal string SoloMissionKind(Transform player) =>
        player!=null&&soloTasks.TryGetValue(player,out string id)?id:null;

    internal RoundContent.Item SoloMission(Transform player) =>
        SoloMissionKind(player) is string id?Find(id):null;

    internal bool HasSoloMissionItem(Transform player)
    {
        if (player == null) return false;
        if (soloMissionsFinalized)
            return soloMissionResults.TryGetValue(player, out bool passed) && passed;

        return soloTasks.TryGetValue(player, out string id) &&
            soloLoot.Any(loot => loot.carrier == player && loot.item.kind == id);
    }

    internal void FinalizeSoloMissions()
    {
        if (soloMissionsFinalized) return;
        foreach (var player in soloTasks.Keys)
            if (player != null) soloMissionResults[player] = HasSoloMissionItem(player);

        for (int i = soloLoot.Count - 1; i >= 0; i--)
        {
            var loot = soloLoot[i];
            if (!IsMission(loot.item.kind)) continue;
            if (loot.carrier != null && soloSelected.TryGetValue(loot.carrier, out var held) && held == loot)
                StowSoloItem(loot.carrier);
            loot.model.gameObject.SetActive(false);
            Destroy(loot.model.gameObject);
            soloLoot.RemoveAt(i);
        }
        soloMissionsFinalized = true;
    }

    internal IEnumerable<Map003Hud.Item> SoloBag(Transform player)
    {
        if(player==null) yield break;
        soloSelected.TryGetValue(player,out var selected);
        foreach(var group in soloLoot.Where(loot=>loot.carrier==player).GroupBy(loot=>loot.item.kind))
        {
            var loot=group.FirstOrDefault(copy=>copy==selected)??group.First();
            var entry=Find(group.Key);
            yield return new Map003Hud.Item{id=loot.item.id,kind=group.Key,name=entry?.label??group.Key,icon=entry?.icon,
                gold=group.Key=="coin"?group.Sum(copy=>copy.item.amount):0,
                count=group.Count(),selected=loot==selected};
        }
    }

    internal void DropSoloInventory(Transform player)
    {
        foreach (var loot in soloLoot.Where(copy => copy.carrier == player))
        {
            loot.carrier = null;
            Vector3 point = player.position;
            loot.item.p = RoomFlow.Vec(point);
            loot.model.position = point + Vector3.up * map.PickupLift(point);
            loot.model.gameObject.SetActive(true);
        }
        StowSoloItem(player);
    }

    internal void SelectSoloItem(Transform player,string id)
    {
        var loot=soloLoot.Find(copy=>copy.carrier==player&&copy.item.id==id);
        if(loot==null) return;
        bool changed = !soloSelected.TryGetValue(player, out var old) || old != loot;
        if (changed) soloUsing.Remove(player);
        soloSelected[player] = loot;
        var animation = player.GetComponent<AnimationPlayer>();
        animation?.SetHolding(true);
        if (changed) animation?.PlayAction("hold");
    }

    internal string SoloHeldKind(Transform player) =>
        player!=null&&soloSelected.TryGetValue(player,out var loot)&&loot.carrier==player?loot.item.kind:null;

    internal bool SoloUses(Transform player,string kind) => SoloHeldKind(player)==kind&&soloUsing.Contains(player);

    internal void UseSoloItem(Transform player,Camera view)
    {
        var kind=SoloHeldKind(player);
        if(kind==null) { Notice("Chọn một món trong túi đồ."); return; }
        if(kind is "flashlight" or "slippers" or "map")
        {
            if(!soloUsing.Add(player)) soloUsing.Remove(player);
            return;
        }
        if(kind=="phone")
        {
            Notice(PlayerItemActionsCharaters.Current.allowPhoneChat
                ? "Điện thoại gửi tin cho đồng đội khi chơi qua Lobby."
                : "Điện thoại đã tắt chức năng nhắn tin.");
            return;
        }
        var tuning=map.ItemActions;
        if(kind=="stick")
        {
            if(nextSoloStrike.TryGetValue(player,out var readyAt)&&Time.time<readyAt) return;
            nextSoloStrike[player]=Time.time+PlayerItemActionsCharaters.Current.StrikeCooldown;
            Vector3 hit=tuning.Target(player,view,tuning.strikeDistance);
            player.GetComponent<AnimationPlayer>()?.PlayAction("strike");
            PlayerActionNoise.For(player).Emit("strike",hit,false);
            tuning.PlayImpact("strike",hit);
            var chest=soloLoot.Find(entry=>entry.item.chest && entry.carrier==null && !entry.inFlight &&
                Vector3.Distance(RoomFlow.Vec(entry.item.p),hit)<1.4f);
            if(chest!=null)
            {
                chest.item.chest=false;
                chest.carrier=player;
                chest.model.gameObject.SetActive(false);
                Notice("Đã mở rương và nhặt vật phẩm.");
            }
        }
        else if(kind=="stone") DropSoloItem(player,tuning.Target(player,view,tuning.stoneDistance),"throw");
    }

    internal void StowSoloItem(Transform player)
    {
        bool wasHeld = soloSelected.Remove(player);
        soloUsing.Remove(player);
        var animation = player.GetComponent<AnimationPlayer>();
        animation?.SetHolding(false);
        if (wasHeld) animation?.PlayAction("drop");
    }

    internal void DropSoloItem(Transform player,Vector3 floor,string kind="drop")
    {
        if(!soloSelected.TryGetValue(player,out var loot)||loot.carrier!=player) return;
        loot.carrier=null;
        loot.item.p=RoomFlow.Vec(floor);
        loot.model.position=floor+Vector3.up*map.PickupLift(floor);
        loot.model.gameObject.SetActive(true);
        soloSelected.Remove(player);
        soloUsing.Remove(player);
        var animation = player.GetComponent<AnimationPlayer>();
        animation?.SetHolding(false);
        animation?.PlayAction(kind == "throw" ? "throw" : "drop");
        if(kind=="throw")
        {
            loot.inFlight=true;
            StartCoroutine(AnimateSoloStone(loot,player.position+Vector3.up*.9f,floor));
        }
        else map.ItemActions.PlayImpact(kind,floor);
    }

    private IEnumerator AnimateSoloStone(SoloLoot loot,Vector3 origin,Vector3 floor)
    {
        const float duration=.4f;
        Vector3 landing=floor+Vector3.up*map.PickupLift(floor);
        for(float elapsed=0f; elapsed<duration; elapsed+=Time.deltaTime)
        {
            if(loot.model==null) yield break;
            loot.model.position=PlayerItemActionsCharaters.Current.ThrowPosition(origin,landing,elapsed/duration);
            yield return null;
        }
        if(loot.model!=null) loot.model.position=landing;
        loot.inFlight=false;
        map.ItemActions.PlayImpact("throw",floor);
    }

    public bool TryGetSupportHint(Transform player,out string hint)
    {
        hint=Time.time<soloNoticeUntil?soloNotice:null;
        if(!string.IsNullOrEmpty(hint)) return true;
        if(player==null||!SoloUses(player,"map")) return false;
        var target=map.FindNearestObjective(player.position);
        if(target==null) return false;
        Vector3 delta=map.transform.InverseTransformDirection(target.position-player.position);
        string level=delta.y>8f?" · tầng trên":delta.y< -8f?" · tầng dưới":"";
        string[] directions={"Bắc","Đông Bắc","Đông","Đông Nam","Nam","Tây Nam","Tây","Tây Bắc"};
        int index=Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,360f)/45f)%8;
        hint=$"Bản đồ · {directions[index]} · {delta.magnitude:0} m{level}";
        return true;
    }

    private void Notice(string message)
    {
        soloNotice=message;
        soloNoticeUntil=Time.time+3f;
    }
}

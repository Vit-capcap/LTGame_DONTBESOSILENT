using System;
using System.Collections.Generic;
using PressurePump.Items;
using UnityEngine;
using static PressurePump.MapTwo.Map002Stage;

namespace PressurePump.MapTwo
{
    [DisallowMultipleComponent]
    public sealed class Map002Items : MonoBehaviour
    {

        [HideInInspector] public GameObject chestPrefab;
        [Tooltip("Hiện hình hộp tạm cho vật phẩm chưa có prefab hoặc icon.")]
        public bool showPlaceholderBoxes;
        [Min(0)] public float pickupLabelRange=26;
        public Color pickupLabelColor=new Color(.75f,1,.87f);
        [HideInInspector] public int coinCount = 8;
        [Range(1,20)] public int coinValue = 5;
        [Tooltip("Độ cao tối thiểu của vàng so với mặt nước.")]
        [Min(.12f)] public float minimumCoinHeight=.42f;
        [HideInInspector] public AssetEntry[] items =
        {
            new AssetEntry("key", "Chìa khóa", 3), new AssetEntry("coin", "Xu", 0),
            new AssetEntry("mission1", "Cầu chì", 1), new AssetEntry("mission2", "Van áp lực", 1),
            new AssetEntry("mission3", "Bộ lọc", 1), new AssetEntry("mission4", "Cuộn dây", 1),
            new AssetEntry("mission5", "Hộp cảm biến", 1), new AssetEntry("mission6", "Ống đo", 1),
            new AssetEntry("stone", "Đá ném", 3),
            new AssetEntry("flashlight", "Đèn pin", 2), new AssetEntry("phone", "Điện thoại", 1),
            new AssetEntry("stick", "Gậy", 2), new AssetEntry("slippers", "Dép", 1), new AssetEntry("map", "Bản đồ", 1)
        };
        [Serializable] public sealed class AssetEntry : SharedItemDefinition
        {
            public AssetEntry() { }
            public AssetEntry(string id, string label, int count) : base(id, label, count) { }
        }

        public PickupMarker[] pickupMarkers;
        [Serializable] public sealed class PickupMarker
        {
            public string id;
            [Range(1,3)] public int keyNumber=1;
            public Transform marker;
        }
        private readonly Dictionary<string, AssetEntry> sharedEntries = new Dictionary<string, AssetEntry>(StringComparer.OrdinalIgnoreCase);

        public AssetEntry Get(string id) => Get(id, 0);

        public AssetEntry Get(string id, int keyIndex)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            var item = SharedMapItems.Resolve<AssetEntry>(id, null, sharedEntries, keyIndex);
            if (item != null && SharedMapItems.Find(id, keyIndex)?.count < 0)
            {
                if (Array.Exists(SharedMapItems.TaskIds, task => SharedMapItems.Same(task,id))) item.count = 1;
                else item.count = id.Trim().ToLowerInvariant() switch
                {
                    "key" => 3, "coin" => 8, "stone" => 3, "flashlight" or "stick" => 2,
                    "phone" or "slippers" or "map" => 1, _ => 0
                };
            }
            return item;
        }
        public string ItemLabel(string id) => SharedMapItems.PickupName(id, Get(id)?.label ?? id);

        internal Vector3 VisualPosition(Map002Stage stage,PressurePump.Rooms.RoomItem item)
        {
            float offset=Get(item.kind,item.keyIndex)?.heightOffset??0;
            var at=stage.OnFloor(Map002Rules.Vec(item.p));
            float surface=stage.Wet(at)?stage.WaterLevel:0;
            float height=.24f+Mathf.Max(-surface,offset);
            if(item.kind=="coin") height=Mathf.Max(.26f,minimumCoinHeight,height);
            return at+stage.Layout.Root.up*(surface+height);
        }

        internal void CreatePickupVisual(Map002Stage stage,Transform parent,PressurePump.Rooms.RoomItem item)
        {
            var entry=Get(item.kind,item.keyIndex);
            float scale=entry?.size??1;
            var prefab = item.chest ? SharedMapItems.Chest(null) : entry?.prefab;
            if (SharedMapItems.TryCreatePickup(prefab, parent, stage.transform.up, scale,
                item.chest ? null : entry?.materialOverride,
                !item.chest && entry?.tintPrefab == true ? (Color?)entry.color : null))
                return;

            if(!item.chest&&item.kind=="key")
            {
                var brass=entry?.materialOverride!=null?entry.materialOverride:stage.MaterialFor(entry?.color??Color.yellow);
                var key=Group(parent,"Chìa khóa");
                key.localScale=Vector3.one*scale;
                key.localPosition=Vector3.up*.085f;
                for(int i=0;i<8;i++)
                {
                    float angle=i*Mathf.PI/4;
                    var grip=Primitive(PrimitiveType.Cube,"Vòng chìa",key,
                        new Vector3(-.11f+Mathf.Cos(angle)*.086f,0,Mathf.Sin(angle)*.086f),
                        new Vector3(.035f,.04f,.073f),brass,false);
                    grip.transform.localRotation=Quaternion.Euler(0,-i*45,0);
                }
                Box("Thân chìa",key,new Vector3(.10f,0,0),new Vector3(.24f,.045f,.047f),brass,false);
                Box("Răng chìa",key,new Vector3(.19f,0,.038f),new Vector3(.038f,.043f,.063f),brass,false);
                Box("Răng chìa",key,new Vector3(.126f,0,.030f),new Vector3(.031f,.043f,.044f),brass,false);
                return;
            }

            if(!item.chest&&item.kind=="coin")
            {
                var coin=Group(parent,"Đồng vàng");
                coin.localScale=Vector3.one*Mathf.Max(.5f,scale);
                var goldMaterial=GoldMaterial(stage,entry?.materialOverride);
                var rim=Primitive(PrimitiveType.Cylinder,"Viền vàng",coin,Vector3.zero,new Vector3(.45f,.048f,.45f),goldMaterial,false);
                rim.transform.localRotation=Quaternion.Euler(90,0,0);
                var center=Box("Dấu mặt vàng",coin,new Vector3(0,0,-.055f),new Vector3(.15f,.15f,.018f),goldMaterial,false);
                center.transform.localRotation=Quaternion.Euler(0,0,45);
                return;
            }

            if(!item.chest&&entry?.icon!=null)
            {
                var marker=new GameObject("Biểu tượng "+ItemLabel(item.kind),typeof(SpriteRenderer));
                marker.transform.SetParent(parent,false);
                marker.transform.localRotation=Quaternion.Euler(90,0,0);
                float width=Mathf.Max(entry.icon.bounds.size.x,entry.icon.bounds.size.y,.01f);
                marker.transform.localScale=Vector3.one*(.52f*scale/width);
                marker.GetComponent<SpriteRenderer>().sprite=entry.icon;
                return;
            }

            if(!item.chest&&item.kind=="flashlight")
            {
                var body=Group(parent,"Đèn pin dự phòng");
                body.localRotation=Quaternion.Euler(90,0,0);
                body.localScale=Vector3.one*scale;
                var grip=stage.MaterialFor(new Color(.22f,.42f,.48f));
                var lens=stage.MaterialFor(new Color(.73f,.94f,1));
                Primitive(PrimitiveType.Cylinder,"Thân đèn",body,Vector3.zero,new Vector3(.12f,.19f,.12f),grip,false);
                Primitive(PrimitiveType.Cylinder,"Đầu đèn",body,Vector3.up*.20f,new Vector3(.20f,.055f,.20f),lens,false);
                return;
            }

            if(!showPlaceholderBoxes)
            {
                string label=item.chest?$"RƯƠNG {item.keyIndex:00}":ItemLabel(item.kind);
                var sign=Text(parent,Vector3.up*.08f,label,entry?.color??Color.white,.085f);
                sign.transform.localRotation=Quaternion.Euler(90,0,0);
                return;
            }
            var material=entry?.materialOverride!=null?entry.materialOverride:stage.MaterialFor(entry?.color??Color.yellow);
            var size=(item.chest?new Vector3(.8f,.46f,.62f):new Vector3(.44f,.24f,.32f))*scale;
            Primitive(PrimitiveType.Cube,item.chest?"Rương":"Vật phẩm",parent,Vector3.zero,size,material,false);
        }

        private Material fallbackGold;

        private Material GoldMaterial(Map002Stage stage,Material custom)
        {
            if(custom!=null) return custom;
            if(fallbackGold!=null) return fallbackGold;
            var shader=Resources.Load<Shader>("Map002GoldPickup");
            if(shader==null) return stage.MaterialFor(new Color(1,.78f,.24f));
            fallbackGold=new Material(shader){ hideFlags=HideFlags.DontSave };
            stage.TrackMaterial(fallbackGold);
            return fallbackGold;
        }
    }
}

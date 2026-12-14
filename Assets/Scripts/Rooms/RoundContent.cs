using System;
using PressurePump.Hub;
using PressurePump.Player;
using UnityEngine;

namespace PressurePump.Rooms
{
    public enum HuntRule { Sound, SightAndSound, Watched }
    [CreateAssetMenu(menuName="Game/Round Content",fileName="RoundContent")]
    public sealed class RoundContent : ScriptableObject
    {
        [Serializable]
        public sealed class Item
        {
            public string id, label;
            public GameObject prefab;
            public Material materialOverride;
            public bool tintPrefab;
            public Sprite icon;
            public Color color;
            [Min(.05f)] public float size=.45f;
            [Min(0)] public int count=1;
            [Min(1)] public int value=5;
            public Item(string id,string label,Color color) { this.id=id; this.label=label; this.color=color; }
        }
        [Serializable]
        public sealed class Creature
        {
            [Tooltip("Mã do người thiết kế đặt. Để trống sẽ dùng mã tự sinh theo map và thứ tự.")]
            public string id;
            public string label;
            public Sprite lobbyPortrait;
            [TextArea(2, 4)] public string lobbyBehavior;
            public HuntRule huntRule;
            public GameObject prefab;
            public Material materialOverride;
            public bool tintPrefab;
            public Color color=new Color(.18f,.1f,.11f);
            [Tooltip("Số lượng loại này. Mỗi trận dùng tối đa 24 quái cho cả map.")]
            [Range(0,24)] public int count=7;
            [Tooltip("Hệ số kích thước mô hình quái trong trận.")]
            [Min(.15f)] public float size=1;
            [Min(.1f)] public float pace=2, pursuit=6;
            [Min(1)] public float sight=28, hearing=40;
            [Range(30,180)] public float fieldOfView=120;
        }
        [Serializable]
        public sealed class Level
        {
            public string map, title, hint;
            [TextArea(2, 4)] public string lobbyRules;
            public Creature[] creatures;
        }

        [Serializable]
        public sealed class LobbyUiLayout
        {
            public Font font;
            [Range(0f, 1f)] public float panelOpacity = .95f;
            public Rect title = new Rect(24, 24, 1552, 94);
            public Rect menu = new Rect(24, 137, 296, 571);
            public Rect seats = new Rect(334, 579, 868, 129);
            public Rect footer = new Rect(24, 726, 1552, 150);
            public Rect chat = new Rect(1216, 137, 360, 571);
            public Rect search = new Rect(1216, 137, 360, 571);
            public Rect rules = new Rect(1216, 137, 360, 571);
            public Rect equipment = new Rect(1216, 137, 360, 571);
        }

        [Header("Giao diện Lobby · tọa độ theo khung 1600 × 900")]
        public LobbyUiLayout lobbyUi = new LobbyUiLayout();
        public LobbyUiLayout Layout => lobbyUi ?? (lobbyUi = new LobbyUiLayout());

        public GameObject playerPrefab, avatarPrefab;
        [Tooltip("Nhân vật riêng cho Map001. Để trống dùng Player Prefab chung.")]
        public GameObject map001PlayerPrefab;
        public MainHubCharacterCatalog map001CharacterCatalog;

        [Serializable]
        public sealed class OutfitAnimation
        {
            public string outfitId;
            public WorkerAnimations.Motion[] clips;
        }

        [Tooltip("Clip lấy từ các mẫu MainHub bằng công cụ Đồng bộ nhân vật Map001.")]
        public OutfitAnimation[] map001Animations = Array.Empty<OutfitAnimation>();
        public GameObject lobbyRoomPrefab;
        public Color lobbyFloor=new Color(.16f,.18f,.20f), uiPanel=new Color(.11f,.12f,.13f);
        [Header("Phòng chờ 3D")]
        public Material lobbySurfaceMaterial;
        public Color lobbyWall = new Color(.14f,.20f,.22f);
        public Color lobbyMetal = new Color(.065f,.09f,.10f);
        public Color lobbyAccent = new Color(.40f,.83f,.77f);
        public Color lobbyKeyLight = new Color(1f,.83f,.64f);
        [HideInInspector] public Color lobbyFillLight = new Color(.45f,.72f,1f);
        [HideInInspector] public Color lobbySeatSpotColor = new Color(1f, .88f, .67f);
        [HideInInspector] public float lobbySeatSpotIntensity = 5.5f;
        [HideInInspector] public float lobbySeatSpotHeight = 3.36f;
        [HideInInspector] public float lobbySeatSpotAngle = 42f;
        public Color lobbyText = new Color(.94f,.96f,.94f);
        [Header("Đèn trần Lobby")]
        [Min(0f)] public float lobbyLightIntensity = 5f;
        [Tooltip("Hệ số độ sáng theo vị trí. X = 1, Y = 2, Z = 3, W = 4. Giá trị 0 tắt đèn ở vị trí tương ứng.")]
        public Vector4 lobbySeatBrightness = Vector4.one;
        [Tooltip("Ánh sáng nền ngoài vùng đèn.")]
        public Color lobbyAmbientColor = new Color32(14, 16, 20, 255);
        [Tooltip("Độ rõ của quầng sáng dưới từng vị trí.")]
        [Range(0f, 1f)] public float lobbyFloorGlow = .26f;
        [Tooltip("Độ rõ của vệt sáng dưới bóng đèn. Đặt 0 để ẩn vệt sáng.")]
        [Range(0f, 1f)] public float lobbyBeamOpacity = .22f;
        [Tooltip("Độ cao của từng đèn tính từ vị trí đứng bên dưới.")]
        [Min(2.8f)] public float lobbyCeilingHeight = 4.38f;
        [Tooltip("Bán kính sáng tối đa tại sàn. Tự thu nhỏ nếu các vị trí đứng sát nhau.")]
        [Min(.1f)] public float lobbySeatBeamRadius = .85f;
        [HideInInspector] public int lobbyPaletteVersion;
        public Vector3 lobbyCameraPosition = new Vector3(0f, 2.7f, -10f);
        public Vector3 lobbyCameraTarget = new Vector3(0f, 1.22f, 0.75f);
        [Range(25, 75)] public float lobbyFieldOfView = 39f;
        public Vector3[] lobbySeatPositions =
        {
            new Vector3(-2.55f, .22f, .05f), new Vector3(-.85f, .22f, .05f),
            new Vector3(.85f, .22f, .05f), new Vector3(2.55f, .22f, .05f)
        };
        public Color flashlightColor=new Color(1f,.93f,.75f);
        [Min(0)] public float flashlightPower=5;
        [Min(1)] public float flashlightRange=23;
        [Min(1)] public float slippersMultiplier=1.4f;
        [Min(0)] public float crawlNoise=.08f, walkNoise=.32f, runNoise=.92f, waterNoise=.32f;
        public LayerMask visibilityLayers=~0;
        [Min(1)] public float watchDistance=100;
        [Min(1)] public float mapRevealDistance=20;
        public bool keysInChests=true;
        [Tooltip("Map001 có thể để chìa dưới sàn hoặc trong rương. Rương cần dùng gậy.")]
        public bool map001KeysInChests;
        public Item[] items =
        {
            new Item("key","Chìa khóa",new Color(.93f,.67f,.15f)),
            new Item("coin","Xu",new Color(1f,.78f,.11f)),
            new Item("flashlight","Đèn pin",new Color(.93f,.9f,.7f)),
            new Item("phone","Điện thoại",new Color(.29f,.65f,.92f)),
            new Item("stick","Gậy",new Color(.55f,.31f,.16f)),
            new Item("slippers","Dép chạy",new Color(.46f,.7f,.26f)),
            new Item("map","Bản đồ",new Color(.85f,.8f,.57f)),
            new Item("mission1","Vật phẩm nhiệm vụ 1", new Color(.7f,.45f,.86f)),
            new Item("mission2","Vật phẩm nhiệm vụ 2", new Color(.35f,.75f,.78f)),
            new Item("mission3","Vật phẩm nhiệm vụ 3", new Color(.56f,.84f,.44f)),
            new Item("mission4","Vật phẩm nhiệm vụ 4", new Color(.84f,.57f,.41f)),
            new Item("mission5","Vật phẩm nhiệm vụ 5", new Color(.55f,.58f,.88f)),
            new Item("mission6","Vật phẩm nhiệm vụ 6", new Color(.83f,.55f,.77f))
        };
        public Level[] levels =
        {
            new Level { map="Map001", title="Vùng nước tối", hint="Kẻ săn tiếng động đi tới chỗ nghe tiếng. Đổi vị trí trong im lặng.",
                creatures=new[]{new Creature { id="Map001-Q01", label="Kẻ săn tiếng động", huntRule=HuntRule.Sound, count=3, hearing=80, pursuit=9 }} },
            new Level { map="Map002", title="Mê cung", hint="Kẻ quan sát đuổi người nó thấy đầu tiên và bỏ đuổi khi mất dấu.",
                creatures=new[]{new Creature { id="Map002-Q01", label="Kẻ quan sát", huntRule=HuntRule.SightAndSound, count=4, hearing=23, sight=41, pursuit=8 }} },
            new Level { map="Map003", title="Trạm bơm áp lực", hint="Bóng tối dừng khi bị nhìn thấy. Nó chỉ bắt đầu săn sau khi có người tới gần trong phòng.",
                creatures=new[]{new Creature { id="Map003-Q01", label="Bóng tối", huntRule=HuntRule.Watched, count=14, sight=13, pursuit=2.3f }} }
        };

        public Item Find(string id) => Array.Find(items ?? Array.Empty<Item>(),x=>x!=null && x.id==id);
        public string NameOf(string id) => PressurePump.Items.SharedMapItems.PickupName(id, Find(id)?.label ?? id);
        public Level FindLevel(string map) => Array.Find(levels ?? Array.Empty<Level>(),x=>x!=null && x.map==map);
        public const string AssetPath = "Assets/Characters/LoddyCharaters.asset";
        public const string AssetName = "LoddyCharaters";
#if !UNITY_EDITOR
        private static RoundContent loadedContent;
#endif

        public static RoundContent LoadConfigured()
        {
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<RoundContent>(AssetPath);
            if (asset != null) return asset;
#else
            if (loadedContent != null) return loadedContent;
            loadedContent = Array.Find(Resources.FindObjectsOfTypeAll<RoundContent>(), asset => asset.name == AssetName);
            if (loadedContent != null) return loadedContent;
#endif
            return Resources.Load<RoundContent>("RoundContent");
        }

        public static RoundContent Load() => LoadConfigured() ?? CreateInstance<RoundContent>();
    }
}

using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace PressurePump.Rooms
{
    [DisallowMultipleComponent]
    public sealed class ResultView : MonoBehaviour
    {
        [Serializable]
        private sealed class PlayerRow
        {
            public GameObject root;
            public Text playerName, playerStatus, mission;
        }

        [Header("Màu trạng thái")]
        [SerializeField] private Color winColor = new Color(.55f,.9f,.8f);
        [SerializeField] private Color lossColor = new Color(1,.61f,.58f);
        [SerializeField] private Color neutralColor = new Color(.81f,.86f,.89f);
        [Header("Nội dung và nút")]
        [SerializeField] private Text verdict, summary, playedAt, bag, message;
        [SerializeField] private PlayerRow[] rows;
        [SerializeField] private Button lobbyButton, hubButton;

        private static readonly Color Background = new Color(.027f,.052f,.066f);
        private static readonly Color Panel = new Color(.06f,.12f,.15f);
        private static readonly Color White = new Color(.9f,.95f,.97f);
        private static readonly Color Muted = new Color(.72f,.8f,.83f);
        private static readonly Color Accent = new Color(.55f,.9f,.8f);
        private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

        private RoundContent content;
        private RoomState renderedResult;
        private string renderedViewer;
        private bool rendered;

        internal void Initialize(RoundContent settings, Action goLobby, Action goHub)
        {
            content = settings;
            rendered = false;
            lobbyButton.onClick.AddListener(() => goLobby());
            hubButton.onClick.AddListener(() => goHub());
            if (EventSystem.current != null) return;
            var events = new GameObject("Result EventSystem",typeof(EventSystem));
            events.transform.SetParent(transform,false);
#if ENABLE_INPUT_SYSTEM
            events.AddComponent<InputSystemUIInputModule>();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
        }

        internal void Render(RoomState result, string viewer, string notice, bool busy, bool canReturn)
        {
            lobbyButton.interactable = !busy && canReturn;
            hubButton.interactable = !busy;
            message.text = notice ?? "";
            if (rendered && ReferenceEquals(result,renderedResult) && renderedViewer == viewer) return;
            DrawData(result,viewer);
            rendered = true;
            renderedResult = result;
            renderedViewer = viewer;
        }

        public void ShowPreview(bool won)
        {
            var sample = new RoomState
            {
                map = "Map001", mapTitle = "Vùng nước tối", code = "123456", won = won, seconds = 747,
                playedAt = "2026-12-09T11:20:00Z",
                resultPlayers = new[]
                {
                    new RoomResultPlayer { id="preview", name="Người chơi 1", exited=won, dead=!won, missionPassed=won, mission=new[]{"mission1"} },
                    new RoomResultPlayer { id="two", name="Người chơi 2", slot=1, dead=true, mission=new[]{"mission2"} },
                    new RoomResultPlayer { id="three", name="Người chơi 3", slot=2, exited=won, dead=!won },
                    new RoomResultPlayer { id="four", name="Người máy", slot=3, bot=true, dead=true }
                },
                resultBag = won ? new[]
                {
                    new RoomResultItem {kind="coin",quantity=3,coinValue=15},
                    new RoomResultItem {kind="flashlight",quantity=1}
                } : Array.Empty<RoomResultItem>()
            };
            DrawData(sample,"preview");
        }

        private void DrawData(RoomState result, string viewer)
        {
            verdict.text = result == null ? "KẾT QUẢ TRẬN" : result.won ? "THẮNG" : "THUA";
            verdict.color = result == null ? neutralColor : result.won ? winColor : lossColor;
            if (result == null)
            {
                summary.text = "Chưa có kết quả trận đấu.";
                playedAt.text = "";
            }
            else
            {
                string map = string.IsNullOrWhiteSpace(result.mapTitle)
                    ? content?.FindLevel(result.map)?.title ?? result.map : result.mapTitle;
                summary.text = $"{map}  •  Phòng {result.code}";
                playedAt.text = $"Thời lượng  {Duration(result.seconds)}   •   Ngày chơi  {PlayedAt(result.playedAt)}";
            }

            var roster = result?.resultPlayers;
            if (roster == null || roster.Length == 0)
            {
                roster = (result?.players ?? Array.Empty<RoomMember>()).Where(player => player != null)
                    .Select(player => new RoomResultPlayer
                    {
                        id=player.id, name=player.name, slot=player.slot, bot=player.bot, dead=player.dead,
                        exited=player.exited, mission=player.mission, missionPassed=player.missionPassed
                    }).ToArray();
            }
            var listed = roster.Where(player => player != null).OrderBy(player => player.slot).Take(rows.Length).ToArray();
            for (int i=0;i<rows.Length;i++)
            {
                var row = rows[i];
                row.root.SetActive(i < listed.Length);
                if (i >= listed.Length) continue;
                var player = listed[i];
                string name = string.IsNullOrWhiteSpace(player.name) ? $"Người chơi {player.slot+1}" : player.name;
                string suffix = SamePlayer(viewer,player.id) ? " (Bạn)" : player.bot ? " (Bot)" : "";
                row.playerName.text = name+suffix;
                row.playerStatus.text = player.dead ? "Đã chết" : player.exited ? "Đã thoát" : "Chưa thoát";
                row.playerStatus.color = player.dead ? lossColor : player.exited ? winColor : neutralColor;
                string[] tasks = player.mission ?? Array.Empty<string>();
                row.mission.text = tasks.Length == 0 ? "Không có nhiệm vụ cá nhân" :
                    $"{(player.missionPassed ? "Hoàn thành" : "Không hoàn thành")} · {string.Join(", ",tasks.Select(ItemName))}";
            }
            bag.text = BagText(result,viewer);
        }

        private string BagText(RoomState result,string viewer)
        {
            if (result == null) return "—";
            if (result.resultPlayers?.Any(player => player != null && SamePlayer(viewer,player.id)) == true)
            {
                var lines = (result.resultBag ?? Array.Empty<RoomResultItem>())
                    .Where(item => item != null && item.quantity > 0).OrderBy(item => item.kind).ThenBy(item => item.keyIndex)
                    .Select(item =>
                    {
                        string name = item.kind == "key" && item.keyIndex > 0 ? $"Chìa {item.keyIndex:00}" : ItemName(item.kind);
                        string value = item.coinValue > 0 ? $"  ·  {item.coinValue} xu" : "";
                        return $"{name}  ×{item.quantity}{value}";
                    }).ToArray();
                return lines.Length == 0 ? "Balo trống." : string.Join("\n",lines);
            }
            var member = (result.players ?? Array.Empty<RoomMember>())
                .FirstOrDefault(player => player != null && SamePlayer(viewer,player.id));
            var legacy = member?.finishedItems ?? Array.Empty<string>();
            return legacy.Length == 0 ? "Balo trống." : string.Join("\n",legacy.Select(ItemName));
        }

        private string ItemName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Vật phẩm";
            return id switch
            {
                "coin" => "Vàng", "stone" => "Đá ném",
                _ => content?.NameOf(id) ?? (id == "flashlight" ? "Đèn pin" : id.StartsWith("mission",StringComparison.Ordinal)
                    ? "Vật phẩm nhiệm vụ "+id.Substring(7) : id)
            };
        }

        private static bool SamePlayer(string a,string b) =>
            !string.IsNullOrEmpty(a) && string.Equals(a,b,StringComparison.OrdinalIgnoreCase);

        private static string Duration(int seconds)
        {
            var time = TimeSpan.FromSeconds(Math.Max(0,seconds));
            return time.TotalHours >= 1 ? time.ToString(@"hh\:mm\:ss") : time.ToString(@"mm\:ss");
        }

        private static string PlayedAt(string timestamp) =>
            DateTimeOffset.TryParse(timestamp,CultureInfo.InvariantCulture,DateTimeStyles.None,out var time)
                ? time.ToLocalTime().ToString("dd/MM/yyyy HH:mm",Vietnamese) : "Chưa có dữ liệu";

        public static ResultView Create(Transform parent)
        {
            var go = new GameObject("Result Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),
                typeof(GraphicRaycaster),typeof(ResultView));
            go.transform.SetParent(parent,false);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var view = go.GetComponent<ResultView>();

            var backdrop = Block(go.transform,"Nền màn hình",0,0,0,0,Background);
            backdrop.rectTransform.anchorMin = Vector2.zero;
            backdrop.rectTransform.anchorMax = Vector2.one;
            var frame = Block(go.transform,"Bảng kết quả",0,0,960,650,new Color(.04f,.085f,.11f),.5f,.5f).rectTransform;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            view.verdict = Label(frame,"Thắng hoặc thua",20,-12,920,62,"KẾT QUẢ TRẬN",43,Accent,font,true,TextAnchor.MiddleCenter);
            view.summary = Label(frame,"Tên map và mã phòng",20,-78,920,33,"",24,White,font,true,TextAnchor.MiddleCenter);
            view.playedAt = Label(frame,"Ngày và thời lượng",20,-113,920,27,"",16,Muted,font,false,TextAnchor.MiddleCenter);

            var team = Block(frame,"Khung người chơi",24,-154,558,369,Panel).rectTransform;
            Label(team,"Tiêu đề",16,-7,526,32,"NGƯỜI CHƠI",17,Accent,font,true);
            view.rows = new PlayerRow[4];
            for (int i=0;i<view.rows.Length;i++)
            {
                var row = Block(team,"Người chơi "+(i+1),12,-45-i*79,534,72,new Color(.08f,.16f,.18f)).rectTransform;
                view.rows[i] = new PlayerRow
                {
                    root=row.gameObject,
                    playerName=Label(row,"Tên",12,-5,356,29,"",20,White,font,true),
                    playerStatus=Label(row,"Trạng thái",361,-5,160,29,"",17,Muted,font,true,TextAnchor.MiddleRight),
                    mission=Label(row,"Nhiệm vụ",12,-36,508,33,"",15,Muted,font)
                };
            }

            var bagPanel = Block(frame,"Khung balo",596,-154,340,369,Panel).rectTransform;
            Label(bagPanel,"Tiêu đề",16,-7,310,32,"BALO CỦA BẠN CUỐI TRẬN",17,Accent,font,true);
            var viewport = Block(bagPanel,"Khung cuộn balo",13,-44,314,310,new Color(.07f,.14f,.16f)).rectTransform;
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 22;
            view.bag = Label(viewport,"Danh sách vật phẩm",12,-8,290,0,"",18,White,font,false,TextAnchor.UpperLeft);
            view.bag.lineSpacing = 1.35f;
            view.bag.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = view.bag.rectTransform;

            view.message = Label(frame,"Thông báo",24,-531,912,38,"",16,Muted,font,false,TextAnchor.MiddleCenter);
            view.lobbyButton = CreateButton(frame,"Về phòng chờ cũ",181,-581,286,48,new Color(.17f,.36f,.34f),font);
            view.hubButton = CreateButton(frame,"Về MainHub",493,-581,286,48,new Color(.13f,.22f,.25f),font);
            return view;
        }

        private static Button CreateButton(Transform parent,string title,float x,float y,float w,float h, Color color, Font font)
        {
            var image = Block(parent,title,x,y,w,h,color);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Label(image.transform,"Chữ",0,0,w,h,title,18,White,font,true,TextAnchor.MiddleCenter);
            return button;
        }

        private static Text Label(Transform parent,string name,float x,float y,float w,float h,string value,
            int size,Color color,Font font,bool bold=false,TextAnchor alignment=TextAnchor.MiddleLeft)
        {
            var label = Rect(parent,name,x,y,w,h).gameObject.AddComponent<Text>();
            label.font=font;
            label.fontSize=size;
            label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            label.text=value;
            label.color=color;
            label.alignment=alignment;
            label.supportRichText=false;
            label.raycastTarget=false;
            return label;
        }

        private static Image Block(Transform parent,string name,float x,float y,float w,float h,Color color,float ax=0,float ay=1)
        {
            var image = Rect(parent,name,x,y,w,h,ax,ay).gameObject.AddComponent<Image>();
            image.color=color;
            image.raycastTarget=false;
            return image;
        }

        private static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h,float ax=0,float ay=1)
        {
            var rect = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(ax,ay);
            rect.sizeDelta=new Vector2(w,h);
            rect.anchoredPosition=new Vector2(x,y);
            return rect;
        }
    }
}

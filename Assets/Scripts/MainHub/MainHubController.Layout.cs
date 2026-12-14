using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace PressurePump.Hub
{
    public sealed partial class MainHubController
    {
        private const int UiVersion = 6;

        private static readonly Color DefaultPanel = new Color32(17, 28, 34, 251);
        private static readonly Color DefaultSurface = new Color32(26, 40, 47, 255);
        private static readonly Color DefaultText = new Color32(239, 242, 237, 255);
        private static readonly Color DefaultMuted = new Color32(161, 184, 186, 255);
        private static readonly Color DefaultAccent = new Color32(239, 188, 119, 255);
        private static readonly Color DefaultPrimaryText = new Color32(27, 24, 20, 255);
        private static readonly Color DefaultSelectedColor = new Color32(57, 55, 48, 255);
        private static readonly Color DefaultBorder = new Color32(61, 83, 88, 255);
        private static readonly Color DefaultBackdrop = new Color32(7, 13, 18, 204);

        [Header("Màu và kiểu chữ")]
        [SerializeField] private Font font;
        [SerializeField] private Color panel = DefaultPanel;
        [SerializeField] private Color surface = DefaultSurface;
        [SerializeField] private Color text = DefaultText;
        [SerializeField] private Color muted = DefaultMuted;
        [SerializeField] private Color accent = DefaultAccent;
        [SerializeField] private Color primaryText = DefaultPrimaryText;
        [SerializeField] private Color selectedColor = DefaultSelectedColor;
        [SerializeField] private Color border = DefaultBorder;
        [SerializeField] private Color backdrop = DefaultBackdrop;
        [SerializeField, Range(13, 25)] private int bodySize = 18;
        [SerializeField, Range(26, 50)] private int titleSize = 36;

        [Header("Vùng kéo xoay nhân vật")]
        [Tooltip("Vị trí và kích thước vùng kéo, tính từ góc trên trái giao diện 1600 × 900.")]
        [SerializeField] private Rect characterDragArea = new Rect(600, 190, 380, 635);

        private RectTransform characterDragTarget;

        [SerializeField, HideInInspector] private int builtUiVersion;
        [SerializeField, HideInInspector] private Canvas canvas;
        [SerializeField, HideInInspector] private RectTransform frame, contents;
        [SerializeField, HideInInspector] private CanvasGroup inputs;
        [SerializeField, HideInInspector] private Text account, balance, status, avatarLetter;
        [SerializeField, HideInInspector] private Image overlay;
        [SerializeField, HideInInspector] private GameObject ownedEventSystem;

        public bool HasUi => builtUiVersion == UiVersion && canvas != null && contents != null &&
            inputs != null && windows != null && windows.Length == 8 && matchDetailsRoot != null;
        public Canvas SceneCanvas => canvas;
        public GameObject SceneEventSystem => ownedEventSystem;

        public void BuildUi()
        {
            if (HasUi) return;
            if (canvas != null)
            {
                canvas.gameObject.SetActive(false);
                canvas.gameObject.name = "MainHub Canvas (bố cục cũ)";
            }
            if (builtUiVersion > 0 && builtUiVersion < 5)
                ApplyRedesignedPalette();

            var root = Rect("MainHub 3D Canvas", null);
            SceneManager.MoveGameObjectToScene(root.gameObject, gameObject.scene);
            canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.gameObject.AddComponent<GraphicRaycaster>();

            var dim = Rect("Lớp phủ chọn map", root);
            Stretch(dim, 0, 0, 0, 0);
            overlay = ImageOn(dim, backdrop, true);
            overlay.gameObject.SetActive(false);

            frame = Rect("Giao diện", root);
            frame.sizeDelta = new Vector2(1600, 900);
            inputs = frame.gameObject.AddComponent<CanvasGroup>();

            var header = Box("Thanh đầu", frame, 32, 24, 1536, 72);
            DefinePanel(header, panel, border);
            ImageOn(Box("Vạch nhận diện", header, 0, 0, 4, 72), accent);
            Label(header, "Tên trò chơi", 24, 0, 610, 72, "Pressure Pump", titleSize - 4, text, bold: true);

            var icon = Box("Ảnh đại diện", header, 1018, 13, 46, 46);
            DefinePanel(icon, surface, border);
            avatarLetter = Label(icon, "Chữ avatar", 0, 0, 46, 46, "?", 19, accent, TextAnchor.MiddleCenter, true);
            account = Label(header, "Tên tài khoản", 1078, 0, 260, 72, "Người chơi", bodySize + 3, text, bold: true);

            var wallet = Box("Số dư", header, 1354, 13, 166, 46);
            DefinePanel(wallet, surface, border);
            Icon(wallet, MainHubIcon.Kind.Coin, 13, 11, 24, accent);
            balance = Label(wallet, "Số xu", 43, 0, 109, 46, "0 xu", bodySize, accent, TextAnchor.MiddleRight, true);

            contents = Box("Cửa sổ", frame, 0, 0, 1600, 824);
            var feedback = Box("Thông báo", frame, 32, 840, 1536, 40);
            DefinePanel(feedback, panel, border);
            ImageOn(Box("Vạch thông báo", feedback, 0, 0, 3, 40), accent);
            status = Label(feedback, "Trạng thái", 18, 0, 1500, 40, "", bodySize, text, TextAnchor.MiddleCenter);
            BakeWindows();
            builtUiVersion = UiVersion;
        }

        private void ApplyRedesignedPalette()
        {
            panel = DefaultPanel;
            surface = DefaultSurface;
            text = DefaultText;
            muted = DefaultMuted;
            accent = DefaultAccent;
            primaryText = DefaultPrimaryText;
            selectedColor = DefaultSelectedColor;
            border = DefaultBorder;
            backdrop = DefaultBackdrop;
        }

        private void EnsureCharacterDragTarget()
        {
            if (!Application.isPlaying || frame == null || characterDragTarget != null) return;

            Rect area = characterDragArea;
            characterDragTarget = Box("Vùng kéo xoay nhân vật", frame, area.x, area.y, area.width, area.height);
            // Các nút và cửa sổ được ưu tiên nhận thao tác chuột.
            characterDragTarget.SetAsFirstSibling();
            ImageOn(characterDragTarget, Color.clear, true);

            var trigger = characterDragTarget.gameObject.AddComponent<EventTrigger>();
            var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            drag.callback.AddListener(data =>
            {
                if (busy || active == Tab.Play || data is not PointerEventData pointer ||
                    pointer.button != PointerEventData.InputButton.Left) return;

                float scale = Mathf.Max(0.01f, canvas.scaleFactor);
                stage.RotateCharacter(pointer.delta.x / scale);
            });
            trigger.triggers.Add(drag);
        }

        private void EnsureEventSystem()
        {
            EnsureCharacterDragTarget();
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root.GetComponentInChildren<EventSystem>() != null)
                    return;

            ownedEventSystem = new GameObject("MainHub EventSystem", typeof(EventSystem));
            ownedEventSystem.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM
            ownedEventSystem.AddComponent<InputSystemUIInputModule>();
#else
            ownedEventSystem.AddComponent<StandaloneInputModule>();
#endif
        }

        public void ShowPreview(bool refreshAll = false)
        {
            if (Application.isPlaying) return;
            bool alreadyBuilt = HasUi;
            EnsureScene();
            if (alreadyBuilt) RefreshPreview(refreshAll);
            active = previewWindow;
            ShowWindow();
        }

        private void RefreshPreview(bool refreshAll)
        {
            data = PreviewData();
            draftName = data.displayName;
            try
            {
                if (refreshAll)
                {
                    SetHeader(data.displayName, data.coins, data.avatar);
                    for (int i = 0; i < windows.Length; i++)
                        BindWindow((Tab)i);
                }
                else
                    BindWindow(previewWindow);
            }
            finally
            {
                data = null;
                selectedMap = null;
                shopItem = null;
            }
        }

        private void SetHeader(string name, long coins, string avatar)
        {
            account.text = string.IsNullOrWhiteSpace(name) ? "Người chơi" : name;
            balance.text = $"{coins:N0} xu";
            avatarLetter.enabled = true;
            avatarLetter.text = avatar switch
            {
                "signal" => "TH",
                "pump" => "TB",
                "watch" => "CT",
                _ => account.text.Substring(0, 1).ToUpperInvariant()
            };
        }

        private void Busy(bool enabled, string message)
        {
            busy = enabled;
            inputs.interactable = !enabled;
            SetStatus(message);
        }

        private void SetStatus(string message)
        {
            status.text = message ?? "";
            status.rectTransform.parent.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        private RectTransform Window(string title, float x, float y, float width, float height, RectTransform parent = null)
        {
            var window = Box(title, parent == null ? contents : parent, x, y, width, height);
            DefinePanel(window, panel, border, true);
            ImageOn(Box("Vạch nhấn", window, 0, 22, 4, 44), accent);
            Label(window, "Tiêu đề", 27, 16, width - 54, 61, title, titleSize, text, bold: true);
            ImageOn(Box("Đường phân cách", window, 27, 88, width - 54, 1), border);
            return window;
        }

        private Button ButtonAt(RectTransform parent, string label, float x, float y, float w, float h,
            bool primary, Action click, MainHubIcon.Kind? symbol = null)
        {
            var rect = Box(label, parent, x, y, w, h);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = DefinePanel(rect, primary ? accent : surface, primary ? accent : border, true);
            var palette = button.colors;
            palette.highlightedColor = primary ? Color.white : new Color(0.93f, 1f, 1f);
            palette.pressedColor = new Color(0.76f, 0.84f, 0.84f);
            palette.selectedColor = new Color(0.91f, 0.97f, 0.97f);
            palette.disabledColor = new Color(0.57f, 0.65f, 0.65f, 0.78f);
            button.colors = palette;
            Color color = primary ? primaryText : text;
            if (symbol.HasValue)
                Icon(rect, symbol.Value, 15, (h - 25) / 2, 25, primary ? primaryText : accent);
            float left = symbol.HasValue ? 50 : 8;
            Label(rect, "Nhãn", left, 0, w - left - 8, h, label, bodySize + (primary && symbol.HasValue ? 4 : 0),
                color, symbol.HasValue ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, true);
            if (click != null)
                button.onClick.AddListener(() => { if (!busy) click(); });
            return button;
        }

        private RectTransform Scroller(RectTransform window, float x, float y, float w, float h, bool horizontal)
        {
            var root = Box(horizontal ? "Cuộn ngang" : "Cuộn dọc", window, x, y, w, h);
            ImageOn(root, Color.clear, true);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = horizontal;
            scroll.vertical = !horizontal;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = horizontal ? 52 : 45;

            float viewWidth = horizontal ? w : w - 12;
            float viewHeight = horizontal ? h - 14 : h;
            var viewport = Box("Vùng nhìn", root, 0, 0, viewWidth, viewHeight);
            viewport.gameObject.AddComponent<RectMask2D>();
            var children = Box("Nội dung", viewport, 0, 0, viewWidth, viewHeight);
            var group = horizontal
                ? (HorizontalOrVerticalLayoutGroup)children.gameObject.AddComponent<HorizontalLayoutGroup>()
                : children.gameObject.AddComponent<VerticalLayoutGroup>();
            group.spacing = 13;
            group.childControlHeight = group.childControlWidth = true;
            group.childForceExpandHeight = false;
            group.childForceExpandWidth = !horizontal;
            var fitter = children.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = horizontal ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = horizontal ? ContentSizeFitter.FitMode.Unconstrained : ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = children;

            var rail = Box("Thanh cuộn", root, horizontal ? 0 : w - 8, horizontal ? h - 8 : 0,
                horizontal ? w : 8, horizontal ? 8 : h);
            ImageOn(rail, surface, true);
            var bar = rail.gameObject.AddComponent<Scrollbar>();
            bar.direction = horizontal ? Scrollbar.Direction.LeftToRight : Scrollbar.Direction.BottomToTop;
            var slide = Rect("Đường trượt", rail);
            Stretch(slide, 0, 0, 0, 0);
            var handle = Rect("Tay nắm", slide);
            Stretch(handle, 0, 0, 0, 0);
            bar.handleRect = handle;
            bar.targetGraphic = ImageOn(handle, accent, true);

            if (horizontal)
            {
                scroll.horizontalScrollbar = bar;
                scroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            else
            {
                scroll.verticalScrollbar = bar;
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            return children;
        }

        private Text Label(RectTransform parent, string name, float x, float y, float w, float h, string value,
            int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = Box(name, parent, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = value ?? "";
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.color = color;
            label.alignment = anchor;
            label.raycastTarget = false;
            label.supportRichText = false;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        private static void Icon(RectTransform parent, MainHubIcon.Kind symbol, float x, float y, float size, Color color)
        {
            var icon = Box(symbol.ToString(), parent, x, y, size, size).gameObject.AddComponent<MainHubIcon>();
            icon.Symbol = symbol;
            icon.color = color;
            icon.raycastTarget = false;
        }

        private static Image DefinePanel(RectTransform rect, Color fill, Color edge, bool raycast = false)
        {
            var image = ImageOn(rect, fill, raycast);
            Edge("Trên", Vector2.up, Vector2.one, new Vector2(0, -1), Vector2.zero);
            Edge("Dưới", Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, 1));
            Edge("Trái", Vector2.zero, Vector2.up, Vector2.zero, new Vector2(1, 0));
            Edge("Phải", Vector2.right, Vector2.one, new Vector2(-1, 0), Vector2.zero);
            return image;

            void Edge(string name, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
            {
                var line = Rect(name, rect);
                line.anchorMin = min;
                line.anchorMax = max;
                line.offsetMin = offsetMin;
                line.offsetMax = offsetMax;
                ImageOn(line, edge);
            }
        }

        private static Image ImageOn(RectTransform rect, Color value, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = value;
            image.raycastTarget = raycast;
            return image;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            if (parent != null) rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private static void Stretch(RectTransform rect, float left, float right, float top, float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}

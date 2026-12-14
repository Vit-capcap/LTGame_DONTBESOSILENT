using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace PressurePump.Auth
{
    public sealed partial class AuthSceneController
    {
        [Header("Giao diện Auth")]
        [SerializeField] private Sprite backgroundImage;
        [SerializeField] private Color backgroundColor = new Color32(11, 19, 24, 255);
        [SerializeField] private Color backgroundImageColor = Color.white;
        [SerializeField] private Color backgroundShade = new Color32(8, 16, 21, 159);
        [SerializeField] private Color cardColor = new Color32(18, 29, 35, 250);
        [SerializeField] private Color fieldColor = new Color32(28, 44, 49, 255);
        [SerializeField] private Color accent = new Color32(149, 221, 193, 255);
        [SerializeField] private Color textColor = new Color32(235, 244, 240, 255);
        [SerializeField] private Color muted = new Color32(165, 190, 185, 255);
        [SerializeField] private Color errorColor = new Color32(255, 170, 157, 255);
        [SerializeField] private Font font;
        [SerializeField, Range(24, 46)] private int headingSize = 35;
        [SerializeField, Range(14, 22)] private int bodySize = 17;

        public void BuildSceneUi()
        {
            if (HasSceneUi || ui != null)
                return;

            RectTransform canvas = Rect("Auth Canvas", null);
            SceneManager.MoveGameObjectToScene(canvas.gameObject, gameObject.scene);
            ui = canvas.gameObject.AddComponent<Canvas>();
            ui.renderMode = RenderMode.ScreenSpaceOverlay;
            ui.sortingOrder = 100;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 800);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            RectTransform background = Rect("Background", canvas);
            Stretch(background);
            Fill(background, backgroundColor);
            RectTransform artwork = Rect("Background Image", background);
            Stretch(artwork);
            var image = Fill(artwork, backgroundImageColor);
            image.sprite = backgroundImage;
            image.enabled = backgroundImage != null;
            RectTransform shade = Rect("Background Shade", background);
            Stretch(shade);
            var tint = Fill(shade, backgroundShade);
            tint.enabled = backgroundImage != null;

            RectTransform shell = Rect("Layout", canvas);
            shell.sizeDelta = new Vector2(1096, 632);
            RectTransform branding = Area("Branding", shell, 0, 0, 508, 632);
            Fill(Area("Accent", branding, 12, 145, 48, 4), accent);
            var brandTitle = Label(Area("Title", branding, 12, 172, 476, 166),
                "Tài khoản\nngười chơi", 64, textColor);
            brandTitle.fontStyle = FontStyle.Bold;
            brandTitle.lineSpacing = 0.88f;
            Fill(Area("Divider", branding, 12, 370, 324, 1), new Color(accent.r, accent.g, accent.b, 0.4f));

            RectTransform frame = Area("Card", shell, 556, 0, 540, 632);
            Fill(frame, cardColor);
            Fill(Area("Card Accent", frame, 0, 0, 540, 3), accent);
            forms = new Form[8];

            Form login = Make(Page.Login, frame, "Đăng nhập", "Nhập email và mật khẩu để vào game.");
            login.email = Field(login, "Email", 139, InputField.ContentType.EmailAddress, 254);
            login.password = Field(login, "Mật khẩu", 234, InputField.ContentType.Password, 256);
            login.primary = ActionButton(login, "Đăng nhập", 414, true);
            login.secondary = ActionButton(login, "Đăng ký", 480);
            login.back = ActionButton(login, "Quên mật khẩu", 542);

            EmailForm(Page.RegisterEmail, frame, "Đăng ký", "Nhập email để nhận mã đăng ký.");
            EmailForm(Page.ResetEmail, frame, "Quên mật khẩu", "Nhập email của tài khoản để nhận mã.");
            CodeForm(Page.RegisterCode, frame);
            CodeForm(Page.ResetCode, frame);

            Form details = Make(Page.RegisterDetails, frame, "Tạo tài khoản", "Đã xác nhận email.");
            details.nick = Field(details, "Tên nick", 129, InputField.ContentType.Standard, 32);
            details.password = Field(details, "Mật khẩu", 208, InputField.ContentType.Password, 256);
            details.repeat = Field(details, "Nhập lại mật khẩu", 287, InputField.ContentType.Password, 256);
            details.primary = ActionButton(details, "Hoàn tất đăng ký", 480, true);
            details.back = ActionButton(details, "Quay lại", 542);

            Form reset = Make(Page.ResetPassword, frame, "Đặt mật khẩu mới", "Đã xác nhận email.");
            reset.password = Field(reset, "Mật khẩu mới", 139, InputField.ContentType.Password, 256);
            reset.repeat = Field(reset, "Nhập lại mật khẩu mới", 234, InputField.ContentType.Password, 256);
            reset.primary = ActionButton(reset, "Lưu mật khẩu mới", 480, true);
            reset.back = ActionButton(reset, "Quay lại", 542);

            Form profile = Make(Page.Profile, frame, "Hồ sơ", "Tên nick\nEmail\n\nTiền và quyền tài khoản");
            profile.note.rectTransform.sizeDelta = new Vector2(448, 180);
            profile.primary = ActionButton(profile, "Vào game", 480, true);
            profile.back = ActionButton(profile, "Đăng xuất", 542);

            EnsureEventSystem();
            ApplyScenePreview();
        }

        private void EnsureEventSystem()
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                if (root.GetComponentInChildren<EventSystem>(true) != null)
                    return;
            if (EventSystem.current != null)
                return;

            ownedEventSystem = new GameObject("Auth EventSystem", typeof(EventSystem));
            ownedEventSystem.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM
            ownedEventSystem.AddComponent<InputSystemUIInputModule>();
#else
            ownedEventSystem.AddComponent<StandaloneInputModule>();
#endif
        }

        private void EmailForm(Page page, RectTransform parent, string title, string note)
        {
            Form form = Make(page, parent, title, note);
            form.email = Field(form, "Email", 152, InputField.ContentType.EmailAddress, 254);
            form.primary = ActionButton(form, "Gửi mã qua email", 480, true);
            form.back = ActionButton(form, "Về đăng nhập", 542);
        }

        private void CodeForm(Page page, RectTransform parent)
        {
            Form form = Make(page, parent, "Nhập mã xác nhận", "Địa chỉ đã nhập sẽ hiển thị ở đây.");
            form.code = Field(form, "Mã 8 chữ số", 152, InputField.ContentType.Standard, 8);
            form.code.keyboardType = TouchScreenKeyboardType.NumberPad;
            form.code.onValidateInput = (_, __, digit) => digit >= '0' && digit <= '9' ? digit : '\0';
            form.primary = ActionButton(form, "Xác nhận mã", 414, true);
            form.secondary = ActionButton(form, "Gửi lại mã", 480);
            form.countdown = form.secondary.GetComponentInChildren<Text>();
            form.back = ActionButton(form, "Đổi địa chỉ email", 542);
        }

        private Form Make(Page page, RectTransform parent, string title, string note)
        {
            RectTransform rect = Rect(page.ToString(), parent);
            Stretch(rect);
            var form = new Form { root = rect.gameObject.AddComponent<CanvasGroup>() };
            forms[(int)page] = form;
            Label(Area("Heading", rect, 46, 34, 448, 47), title, headingSize, textColor).fontStyle = FontStyle.Bold;
            form.note = Label(Area("Instructions", rect, 46, 85, 448, 43), note, bodySize, muted);
            form.note.alignment = TextAnchor.UpperLeft;
            form.status = Label(Area("Status", rect, 46, 371, 448, 42),
                "", bodySize - 1, muted);
            return form;
        }

        private InputField Field(Form form, string caption, float y, InputField.ContentType type, int limit)
        {
            Transform parent = form.root.transform;
            Label(Area(caption + " Label", parent, 46, y, 448, 24), caption, bodySize, textColor);
            RectTransform rect = Area(caption + " Field", parent, 46, y + 29, 448, 52);
            Image background = Fill(rect, fieldColor, true);
            var input = rect.gameObject.AddComponent<InputField>();
            input.targetGraphic = background;
            bool email = type == InputField.ContentType.EmailAddress;
            input.contentType = email ? InputField.ContentType.Standard : type;
            if (email) input.keyboardType = TouchScreenKeyboardType.EmailAddress;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = limit;
            input.textComponent = InnerLabel("Text", rect, "", textColor);
            input.placeholder = InnerLabel("Placeholder", rect,
                email ? "ban@example.com" : limit == 8 ? "00000000" : caption, muted);
            input.customCaretColor = true;
            input.caretColor = accent;
            return input;
        }

        private Button ActionButton(Form form, string caption, float y, bool primary = false)
        {
            RectTransform rect = Area(caption, form.root.transform, 46, y, 448, 49);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = Fill(rect, primary ? accent : fieldColor, true);
            var label = InnerLabel("Label", rect, caption, primary ? PrimaryButtonTextColor() : textColor);
            label.alignment = TextAnchor.MiddleCenter;
            label.fontStyle = FontStyle.Bold;
            return button;
        }

        private Text InnerLabel(string name, RectTransform parent, string caption, Color color)
        {
            RectTransform rect = Rect(name, parent);
            Stretch(rect, 15f, 5f);
            return Label(rect, caption, bodySize, color);
        }

        private Text Label(RectTransform rect, string caption, int size, Color color)
        {
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.color = color;
            label.text = caption;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.alignment = TextAnchor.MiddleLeft;
            return label;
        }

        private static Image Fill(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            if (parent != null) rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Area(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static void Stretch(RectTransform rect, float x = 0, float y = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(x, y);
            rect.offsetMax = new Vector2(-x, -y);
        }
    }
}

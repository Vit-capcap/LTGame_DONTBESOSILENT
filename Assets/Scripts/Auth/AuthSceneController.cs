using System;
using System.Collections;
using System.Net.Mail;
using UnityEngine;
using PressurePump.Navigation;
using UnityEngine.UI;

namespace PressurePump.Auth
{
    [DisallowMultipleComponent]
    public sealed partial class AuthSceneController : MonoBehaviour
    {
        public enum Page { Login, RegisterEmail, RegisterCode, RegisterDetails, ResetEmail, ResetCode, ResetPassword, Profile }

        [Serializable]
        private sealed class Form
        {
            public CanvasGroup root;
            public InputField email, code, nick, password, repeat;
            public Button primary, secondary, back;
            public Text note, status, countdown;
            [NonSerialized] public Color statusColor;
        }

        [Header("Máy chủ")]
        [SerializeField] private string apiBaseUrl = "https://localhost:7043";

        [Header("Giao diện đã dựng")]
        [SerializeField] private Page previewPage = Page.Login;
        [SerializeField, HideInInspector] private Canvas ui;
        [SerializeField, HideInInspector] private GameObject ownedEventSystem;
        [SerializeField, HideInInspector] private Form[] forms;

        private AuthApiClient api;
        private Page page;
        private bool busy;
        private string email;
        private string ticket;
        private float resendAt;

        public bool HasSceneUi => ui != null && forms != null && forms.Length == 8 &&
            Array.TrueForAll(forms, form => form != null && form.root != null);
        public GameObject SceneUi => ui != null ? ui.gameObject : null;
        public GameObject SceneEventSystem => ownedEventSystem;
        private Form Current => forms[(int)page];

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            api = new AuthApiClient(apiBaseUrl);
            if (!HasSceneUi)
                BuildSceneUi();
            EnsureEventSystem();

            foreach (Form form in forms)
                form.statusColor = form.status.color;

            Connect(Page.Login, Login, () => Begin(Page.RegisterEmail), () => Begin(Page.ResetEmail));
            Connect(Page.RegisterEmail, () => SendCode(true, false), null, BackToLogin);
            Connect(Page.ResetEmail, () => SendCode(false, false), null, BackToLogin);
            Connect(Page.RegisterCode, () => Verify(true), () => SendCode(true, true), () => Begin(Page.RegisterEmail));
            Connect(Page.ResetCode, () => Verify(false), () => SendCode(false, true), () => Begin(Page.ResetEmail));
            Connect(Page.RegisterDetails, () => Finish(true), null, () => Begin(Page.RegisterEmail));
            Connect(Page.ResetPassword, () => Finish(false), null, () => Begin(Page.ResetEmail));
            Connect(Page.Profile, Route, null, () => { AuthSession.Clear(); BackToLogin(); });
            Show(Page.Login);

            if (AuthSession.IsSignedIn)
                StartCoroutine(Restore());
        }

        private void Update()
        {
            if (HasSceneUi && (page == Page.RegisterCode || page == Page.ResetCode))
                UpdateResend();
        }

        private void Connect(Page target, Action primary, Action secondary, Action back)
        {
            Form form = forms[(int)target];
            form.primary.onClick.AddListener(() => { if (!busy) primary(); });
            if (secondary != null) form.secondary.onClick.AddListener(() => { if (!busy) secondary(); });
            if (back != null) form.back.onClick.AddListener(() => { if (!busy) back(); });
        }

        public void ApplyScenePreview()
        {
            if (!HasSceneUi)
                return;

            for (int i = 0; i < forms.Length; i++)
                forms[i].root.gameObject.SetActive(i == (int)previewPage);
        }

        private void Show(Page target)
        {
            page = target;
            for (int i = 0; i < forms.Length; i++)
                forms[i].root.gameObject.SetActive(i == (int)target);

            Status("");
            SetBusy(false);
        }

        private void Begin(Page target)
        {
            ClearSecrets();
            string previousEmail = email ?? forms[(int)Page.Login].email.text;
            email = null;
            Show(target);
            Current.email.SetTextWithoutNotify(previousEmail);
        }

        private void BackToLogin()
        {
            string previousEmail = email;
            ClearSecrets();
            email = null;
            Show(Page.Login);
            if (!string.IsNullOrWhiteSpace(previousEmail))
                Current.email.SetTextWithoutNotify(previousEmail);
        }

        private void ClearSecrets()
        {
            ticket = null;
            foreach (Form form in forms)
            {
                if (form.password != null) form.password.SetTextWithoutNotify("");
                if (form.repeat != null) form.repeat.SetTextWithoutNotify("");
                if (form.code != null) form.code.SetTextWithoutNotify("");
                if (form.nick != null) form.nick.SetTextWithoutNotify("");
            }
        }

        private void Login()
        {
            if (!TryEmail(out string address)) return;
            if (string.IsNullOrEmpty(Current.password.text))
            {
                Status("Hãy nhập mật khẩu.", true);
                return;
            }

            SetBusy(true, "Đang đăng nhập…");
            StartCoroutine(api.Login(address, Current.password.text, LoginResult));
        }

        private IEnumerator Restore()
        {
            SetBusy(true, "Đang kiểm tra phiên…");
            yield return api.GetProfile(LoginResult);
        }

        private void LoginResult(PlayerProfile profile, string error)
        {
            SetBusy(false);
            if (profile == null || !AuthSession.IsSignedIn || !ReferenceEquals(AuthSession.Current, profile))
            {
                Status(error ?? "Không đọc được hồ sơ của phiên hiện tại.", true);
                return;
            }

            ClearSecrets();
            Route();
        }

        private void Route()
        {
            if (SceneNavigation.TryGo(GameScene.MainHub, out string error))
            {
                SetBusy(true, "Đang mở MainHub…");
                return;
            }

            if (!AuthSession.IsSignedIn)
            {
                BackToLogin();
                Status(error, true);
                return;
            }

            PlayerProfile profile = AuthSession.Current;
            Show(Page.Profile);
            Current.note.text = $"{profile.displayName}\n{profile.email}\n\nTiền: {profile.coins:N0}   ·   {profile.role}";
            Status(error, true);
        }

        private void SendCode(bool register, bool resend)
        {
            if (resend && Time.unscaledTime < resendAt) return;
            if (!resend && !TryEmail(out email)) return;

            SetBusy(true, "Đang gửi yêu cầu…");
            StartCoroutine(api.SendCode(email, register, error =>
            {
                SetBusy(false);
                if (error != null) { Status(error, true); return; }

                resendAt = Time.unscaledTime + 60f;
                Show(register ? Page.RegisterCode : Page.ResetCode);
                Current.code.SetTextWithoutNotify("");
                Current.note.text = $"Địa chỉ đã nhập: {email}";
                Status("Nếu email đủ điều kiện, mã sẽ tới hộp thư trong ít phút.");
            }));
        }

        private void Verify(bool register)
        {
            string code = Current.code.text;
            if (code.Length != 8 || !IsDigits(code))
            {
                Status("Hãy nhập đủ 8 chữ số trong email.", true);
                return;
            }

            SetBusy(true, "Đang kiểm tra mã…");
            StartCoroutine(api.VerifyCode(email, register, code, (proof, error) =>
            {
                SetBusy(false);
                if (error != null) { Status(error, true); return; }

                ticket = proof;
                Current.code.SetTextWithoutNotify("");
                Show(register ? Page.RegisterDetails : Page.ResetPassword);
                Current.note.text = $"Đã xác nhận: {email}";
            }));
        }

        private void Finish(bool register)
        {
            string nick = Current.nick != null ? Current.nick.text.Trim() : null;
            string password = Current.password.text;
            string repeat = Current.repeat.text;
            if (register && (nick.Length < 2 || nick.Length > 32))
            {
                Status("Tên nick phải có từ 2 đến 32 ký tự.", true);
                return;
            }
            if (password.Length < 10 || password != repeat)
            {
                Status(password.Length < 10 ? "Mật khẩu cần ít nhất 10 ký tự." : "Hai mật khẩu phải giống nhau.", true);
                return;
            }

            SetBusy(true, "Đang lưu thông tin…");
            StartCoroutine(api.Finish(email, register, ticket, nick, password, repeat, (error, again) =>
            {
                SetBusy(false);
                if (error != null)
                {
                    if (again) Begin(register ? Page.RegisterEmail : Page.ResetEmail);
                    Status(error, true);
                    return;
                }

                BackToLogin();
                Status(register ? "Đã tạo tài khoản. Bạn có thể đăng nhập." : "Đã đổi mật khẩu. Hãy đăng nhập lại.");
            }));
        }

        private bool TryEmail(out string value)
        {
            value = Current.email.text.Trim();
            try
            {
                if (value.Length <= 254 && new MailAddress(value).Address == value) return true;
            }
            catch (FormatException) { }
            catch (ArgumentException) { }

            Status("Hãy nhập địa chỉ email hợp lệ.", true);
            return false;
        }

        private static bool IsDigits(string value)
        {
            foreach (char c in value)
                if (c < '0' || c > '9')
                    return false;
            return true;
        }

        private void SetBusy(bool value, string message = null)
        {
            busy = value;
            Current.root.interactable = !value;
            if (message != null)
                Status(message);
            UpdateResend();
        }

        private void UpdateResend()
        {
            if (Current.countdown == null)
                return;

            int seconds = Mathf.Max(0, Mathf.CeilToInt(resendAt - Time.unscaledTime));
            Current.secondary.interactable = !busy && seconds == 0;
            string caption = seconds > 0 ? $"Gửi lại mã sau {seconds}s" : "Gửi lại mã";
            if (Current.countdown.text != caption) Current.countdown.text = caption;
        }

        private void Status(string message, bool error = false)
        {
            Current.status.text = message ?? "";
            Current.status.color = error ? errorColor : Current.statusColor;
        }
    }
}

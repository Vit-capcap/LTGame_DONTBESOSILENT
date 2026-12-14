using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace PressurePump.Auth
{
    public sealed class AuthApiClient
    {
        private readonly string baseUrl;
        private readonly bool validUrl;

        [Serializable] private sealed class Credentials { public string email; public string password; }
        [Serializable] private sealed class CodeMessage { public string email; public string purpose; public string code; }
        [Serializable] private sealed class Proof { public string ticket; }
        [Serializable] private sealed class FinishMessage
        {
            public string email;
            public string ticket;
            public string displayName;
            public string password;
            public string confirmPassword;
        }
        [Serializable] private sealed class RefreshMessage { public string refreshToken; }
        [Serializable] private sealed class Problem { public string detail; public string title; }

        public AuthApiClient(string url)
        {
            baseUrl = (url ?? "").Trim().TrimEnd('/');
            validUrl = Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttps || (uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp &&
                 Application.isEditor));
        }

        public IEnumerator Login(string email, string password, Action<PlayerProfile, string> done)
        {
            AuthSession.Clear();
            int request = AuthSession.Revision;
            Response result = default;
            yield return Post("/api/auth/login", new Credentials { email = email, password = password }, v => result = v);
            if (AuthSession.Revision != request)
                yield break;
            if (!result.ok)
            {
                done(null, result.code == 401 || result.code == 403
                    ? "Sai thông tin đăng nhập, chưa xác nhận email hoặc tài khoản đang tạm khóa."
                    : result.error);
                yield break;
            }
            if (!AuthSession.Save(Parse<AuthTokens>(result.body), baseUrl))
            {
                done(null, "Máy chủ trả về phiên không hợp lệ.");
                yield break;
            }

            yield return GetProfile((profile, error) =>
            {
                if (profile == null)
                    AuthSession.Clear();
                done(profile, error);
            });
        }

        public IEnumerator SendCode(string email, bool register, Action<string> done) =>
            Post("/api/auth/otp/send", new CodeMessage { email = email, purpose = Purpose(register) },
                result => done(result.error));

        public IEnumerator VerifyCode(string email, bool register, string code, Action<string, string> done) =>
            Post("/api/auth/otp/verify", new CodeMessage { email = email, purpose = Purpose(register), code = code },
                result =>
                {
                    string ticket = result.ok ? Parse<Proof>(result.body)?.ticket : null;
                    done(ticket, ticket == null ? result.error ?? "Máy chủ chưa trả về xác nhận." : null);
                });

        public IEnumerator Finish(string email, bool register, string ticket, string displayName,
            string password, string confirmPassword, Action<string, bool> done)
        {
            string path = register ? "/api/auth/register/complete" : "/api/auth/reset/complete";
            return Post(path, new FinishMessage
            {
                email = email, ticket = ticket, displayName = displayName,
                password = password, confirmPassword = confirmPassword
            }, result => done(result.error, result.code == 409));
        }

        private static string Purpose(bool register) => register ? "register" : "reset";

        public IEnumerator EnsureValidSession(Action<string> done)
        {
            if (AuthSession.ServerUrl != null && !string.Equals(AuthSession.ServerUrl, baseUrl, StringComparison.Ordinal))
            {
                done("Phiên hiện tại thuộc máy chủ khác. Hãy đăng nhập lại.");
                yield break;
            }
            if (!string.IsNullOrEmpty(AuthSession.AccessToken) && AuthSession.ExpiresAt > DateTime.UtcNow.AddSeconds(20))
            {
                done(null);
                yield break;
            }
            yield return RefreshSession(done);
        }

        private IEnumerator RefreshSession(Action<string> done)
        {
            if (string.IsNullOrEmpty(AuthSession.RefreshToken))
            {
                done("Bạn cần đăng nhập.");
                yield break;
            }

            int request = AuthSession.Revision;
            Response result = default;
            yield return Post("/api/auth/refresh", new RefreshMessage { refreshToken = AuthSession.RefreshToken },
                value => result = value);
            if (AuthSession.Revision != request)
                yield break;
            if (result.ok && AuthSession.Save(Parse<AuthTokens>(result.body), baseUrl))
            {
                done(null);
                yield break;
            }
            if (result.code == 401 || result.code == 403)
            {
                AuthSession.Clear();
                done("Phiên đã hết hạn. Hãy đăng nhập lại.");
                yield break;
            }
            done(result.error ?? "Máy chủ trả về phiên không hợp lệ.");
        }

        public IEnumerator GetProfile(Action<PlayerProfile, string> done)
        {
            int request = AuthSession.Revision;
            string authError = null;
            yield return EnsureValidSession(value => authError = value);
            if (AuthSession.Revision != request)
            {
                if (authError != null)
                    done(null, authError);
                yield break;
            }
            if (authError != null)
            {
                done(null, authError);
                yield break;
            }

            Response result = default;
            yield return Send("GET", "/api/me", null, AuthSession.AccessToken, value => result = value);
            if (AuthSession.Revision != request)
                yield break;

            PlayerProfile profile = result.ok ? Parse<PlayerProfile>(result.body) : null;
            if (profile == null || string.IsNullOrWhiteSpace(profile.userId))
            {
                if (result.code == 401 || result.code == 403)
                    AuthSession.Clear();
                done(null, result.error ?? "Không đọc được hồ sơ tài khoản.");
                yield break;
            }
            AuthSession.Current = profile;
            done(profile, null);
        }

        public IEnumerator SignOutAllDevices(Action<string> done)
        {
            int request = AuthSession.Revision;
            string error = null;
            yield return EnsureValidSession(value => error = value);
            if (AuthSession.Revision != request)
            {
                if (error != null)
                    done(error);
                yield break;
            }
            if (error != null)
            {
                done(error);
                yield break;
            }

            Response result = default;
            yield return Send("POST", "/api/auth/logout-all", null, AuthSession.AccessToken, value => result = value);
            if (AuthSession.Revision != request)
                yield break;
            if (result.ok || result.code == 401 || result.code == 403)
                AuthSession.Clear();
            done(result.error);
        }

        private struct Response
        {
            public bool ok;
            public long code;
            public string body;
            public string error;
        }

        private IEnumerator Post<T>(string path, T data, Action<Response> done) =>
            Send("POST", path, JsonUtility.ToJson(data), null, done);

        private IEnumerator Send(string method, string path, string json, string token, Action<Response> done)
        {
            if (!validUrl)
            {
                done(new Response { error = "Hãy nhập địa chỉ HTTPS của API trong Inspector." });
                yield break;
            }

            using (var request = new UnityWebRequest(baseUrl + path, method))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 30;
                request.redirectLimit = 0;
                request.SetRequestHeader("Accept", "application/json");
                if (json != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                if (!string.IsNullOrEmpty(token))
                    request.SetRequestHeader("Authorization", "Bearer " + token);

                yield return request.SendWebRequest();

                long code = request.responseCode;
                if (request.result == UnityWebRequest.Result.Success)
                {
                    done(new Response { ok = true, code = code, body = request.downloadHandler.text });
                    yield break;
                }
                done(new Response { code = code, error = FriendlyError(code, request.downloadHandler.text) });
            }
        }

        private static T Parse<T>(string body) where T : class
        {
            if (string.IsNullOrWhiteSpace(body))
                return null;
            try { return JsonUtility.FromJson<T>(body); }
            catch (ArgumentException) { return null; }
        }

        private static string FriendlyError(long code, string body)
        {
            body ??= string.Empty;
            if (code == 0) return "Không kết nối được API. Kiểm tra địa chỉ, server và chứng chỉ HTTPS.";
            if (code == 401 || code == 403) return "Phiên hoặc thông tin xác thực không hợp lệ.";
            if (code == 404) return "API không có đường dẫn yêu cầu. Kiểm tra phiên bản AuthServer.";

            Problem problem = Parse<Problem>(body);
            if (!string.IsNullOrWhiteSpace(problem?.detail) && problem.detail.Length <= 160 &&
                (code == 400 || code == 409 || code == 429 || code == 503))
                return problem.detail;

            if (code == 429) return "Bạn thao tác quá nhanh. Hãy thử lại sau.";
            if (code >= 500) return "Máy chủ đang lỗi. Hãy thử lại sau.";
            return "Dữ liệu chưa hợp lệ. Hãy kiểm tra lại.";
        }
    }
}

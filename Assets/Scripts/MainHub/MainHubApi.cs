using System;
using System.Collections;
using System.Text;
using PressurePump.Auth;
using UnityEngine;
using UnityEngine.Networking;

namespace PressurePump.Hub
{
    [Serializable]
    internal sealed class HubData
    {
        public string userId, email, displayName, avatar, outfit;
        public long coins;
        public int played, wins;
        public HubItem[] catalog, products;
        public HubInventoryItem[] inventory;
        public HubMission[] missions;
        public HubMatchRow[] history;
    }

    [Serializable]
    internal sealed class HubItem
    {
        public string id, name, description;
        public int price;
        public bool owned;
    }

    [Serializable]
    internal sealed class HubInventoryItem
    {
        public string id, name, description;
        public int quantity;
    }

    [Serializable]
    internal sealed class HubMission
    {
        public string id, name, description;
        public int target, reward, progress;
        public bool claimed;
    }

    [Serializable]
    internal sealed class HubMatchRow
    {
        public string matchId, map, playedAt;
        public bool won, hasMission, missionPassed;
        public string missionItems;
        public int durationSeconds, reward;
    }

    [Serializable]
    internal sealed class HubMatchDetails
    {
        public string matchId;
        public HubMatchParticipant[] players;
    }

    [Serializable]
    internal sealed class HubMatchParticipant
    {
        public string name;
        public int slot;
        public bool bot, dead, exited, missionPassed;
    }

    internal sealed class MainHubApi
    {
        [Serializable] private sealed class ProfileEdit { public string displayName; }
        [Serializable] private sealed class Problem { public string detail; }
        [Serializable] private sealed class PurchaseOrder { public int quantity, unitPrice; public string requestId; }

        private readonly string url = AuthSession.ServerUrl;
        private readonly string userId = AuthSession.Current?.userId;
        private readonly int revision = AuthSession.Revision;
        private readonly AuthApiClient session;

        public bool MatchesSession => AuthSession.Matches(revision, userId);

        public MainHubApi() => session = new AuthApiClient(url);

        public IEnumerator Read(Action<HubData, string> done) =>
            Request("GET", "", null, (body, error) =>
            {
                HubData result = Parse<HubData>(body);
                if (error == null && (result == null || !MatchesSession ||
                    !string.Equals(result.userId, userId, StringComparison.OrdinalIgnoreCase)))
                    error = "Máy chủ trả về hồ sơ không hợp lệ.";
                done(error == null ? result : null, error);
            });

        public IEnumerator ReadMatch(string matchId, Action<HubMatchDetails, string> done) =>
            Request("GET", "/history/" + UnityWebRequest.EscapeURL(matchId), null, (body, error) =>
            {
                var result = error == null ? Parse<HubMatchDetails>(body) : null;
                if (error == null && (result == null ||
                    !string.Equals(result.matchId, matchId, StringComparison.OrdinalIgnoreCase)))
                    error = "Máy chủ trả về dữ liệu trận không hợp lệ.";
                done(result, error);
            });

        public IEnumerator Save(string name, Action<string> done) =>
            Request("POST", "/profile", JsonUtility.ToJson(new ProfileEdit { displayName = name }),
                (_, error) => done(error));

        public IEnumerator Act(string action, string id, Action<string> done) =>
            Request("POST", "/" + action + "/" + UnityWebRequest.EscapeURL(id), null, (_, error) => done(error));

        public IEnumerator Buy(string id, int quantity, int unitPrice, string requestId, Action<string> done) =>
            Request("POST", "/purchase/" + UnityWebRequest.EscapeURL(id),
                JsonUtility.ToJson(new PurchaseOrder { quantity = quantity, unitPrice = unitPrice, requestId = requestId }),
                (_, error) => done(error));

        private IEnumerator Request(string method, string path, string json, Action<string, string> done)
        {
            if (!MatchesSession)
            {
                done(null, "Phiên đã thay đổi. Hãy đăng nhập lại.");
                yield break;
            }

            string sessionError = null;
            yield return session.EnsureValidSession(error => sessionError = error);
            if (!MatchesSession || sessionError != null)
            {
                done(null, sessionError ?? "Phiên đã thay đổi. Hãy đăng nhập lại.");
                yield break;
            }

            using (var request = new UnityWebRequest(url + "/api/hub" + path, method))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                request.redirectLimit = 0;
                request.timeout = 15;
                request.SetRequestHeader("Authorization", "Bearer " + AuthSession.AccessToken);
                request.SetRequestHeader("Accept", "application/json");
                if (json != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                yield return request.SendWebRequest();
                if (!MatchesSession)
                {
                    done(null, "Phiên đã thay đổi. Hãy đăng nhập lại.");
                    yield break;
                }
                if (request.result == UnityWebRequest.Result.Success)
                {
                    done(request.downloadHandler.text, null);
                    yield break;
                }
                if (request.responseCode == 401 || request.responseCode == 403)
                {
                    AuthSession.Clear();
                    done(null, "Phiên đã hết hạn. Hãy đăng nhập lại.");
                    yield break;
                }
                string message = request.responseCode switch
                {
                    0 => "Không kết nối được máy chủ.",
                    404 => "Không tìm thấy chức năng trên máy chủ.",
                    429 => "Bạn thao tác quá nhanh. Hãy thử lại sau.",
                    >= 500 => "Lỗi máy chủ. Kiểm tra SetupMainHubCatalog.sql và log AuthServer.",
                    _ => "Không thể lưu thay đổi."
                };
                if (request.responseCode >= 400 && request.responseCode < 500)
                    message = Parse<Problem>(request.downloadHandler.text)?.detail ?? message;
                done(null, message);
            }
        }

        private static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }
    }

    public static class MainHubSelection
    {
        public static string MapId { get; internal set; }
        public static string MapTitle { get; internal set; }
        public static string MapScene { get; internal set; }
        public static string OutfitId { get; internal set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Clear() => (MapId, MapTitle, MapScene, OutfitId) = (null, null, null, null);
    }
}

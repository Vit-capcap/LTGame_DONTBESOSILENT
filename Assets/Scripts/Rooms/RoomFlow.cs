using System;
using System.Collections;
using System.Text;
using PressurePump.Auth;
using PressurePump.Navigation;
using PressurePump.Player;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace PressurePump.Rooms
{
    public static class RoomFlow
    {
        [Serializable] private sealed class Problem { public string detail; }
        private static RoomState state;
        public static RoomState State => revision==AuthSession.Revision ? state : null;
        private static int revision;
        public static string Me => AuthSession.Current?.userId;
        public static bool IsHost => State != null && IsMe(State.host);
        public static bool IsMe(string id) => !string.IsNullOrEmpty(id) && string.Equals(id, Me, StringComparison.OrdinalIgnoreCase);
        public static bool IsPlaying => State?.phase == "playing" && revision == AuthSession.Revision;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearSession()
        {
            state = null;
            revision = -1;
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
        }

        private static void OnScene(Scene scene, LoadSceneMode mode) => EnsureRoundScene(scene);

        public static void EnsureRoundScene(Scene scene)
        {
            if (!IsPlaying || State.map == "Map001" || !scene.IsValid() || !scene.isLoaded) return;
            string configured = SceneNavigation.MapSceneName(State.map)?.Trim().Replace('\\', '/');
            var roots = scene.GetRootGameObjects();
            bool configuredMap = !string.IsNullOrWhiteSpace(configured) && (configured.Contains("/")
                ? string.Equals(scene.path, System.IO.Path.ChangeExtension(configured, ".unity"), StringComparison.OrdinalIgnoreCase)
                : string.Equals(scene.name, System.IO.Path.GetFileNameWithoutExtension(configured), StringComparison.OrdinalIgnoreCase));
            if (State.map == "Map003")
            {
                bool containsMap = false;
                foreach (var root in roots)
                    if (root.GetComponentInChildren<Map003>() is Map003 map && map.isActiveAndEnabled)
                    {
                        containsMap = true;
                        break;
                    }
                if (!containsMap)
                {
                    if (configuredMap)
                        Debug.LogError("Scene đã cấu hình cho Map003 đang thiếu component Map003 hoạt động.");
                    return;
                }
            }
            else if (!configuredMap) return;

            RoundWorld disabledWorld = null;
            foreach (var root in roots)
                foreach (var world in root.GetComponentsInChildren<RoundWorld>(true))
                {
                    if (!world.gameObject.activeInHierarchy) continue;
                    if (world.enabled) return;
                    if (disabledWorld == null) disabledWorld = world;
                }

            if (disabledWorld != null)
            {
                disabledWorld.enabled = true;
                return;
            }

            var round = new GameObject("Điều phối trận");
            SceneManager.MoveGameObjectToScene(round, scene);
            round.AddComponent<RoundWorld>();
        }

        internal static bool SupportsBots(string map) => map is "Map001" or "Map002" or "Map003";

        public static void Forget() => state = null;
        public static GameScene MapScene(string id) => id == "Map001" ? GameScene.Map001 :
            id == "Map002" ? GameScene.Map002 : GameScene.Map003;
        public static RoomVector Vec(Vector3 v) => new RoomVector(v.x,v.y,v.z);
        public static Vector3 Vec(RoomVector v) => v == null ? Vector3.zero : new Vector3(v.x,v.y,v.z);

        internal static IEnumerator SendRoundOrder(RoomOrder order, Func<RoomOrder> snapshot,
            Func<bool> closing, Action<string> done)
        {
            string error = null;
            if (snapshot != null)
            {
                string room = State?.code;
                long response = 0;
                yield return Send(snapshot(), message => error = message, code => response = code);
                if (error != null && response is (0 or 502 or 503 or 504) && CanRetry())
                {
                    yield return new WaitForSecondsRealtime(.35f);
                    if (CanRetry()) yield return Send(snapshot(), message => error = message);
                }

                bool CanRetry() => !closing() && room != null && State?.code == room && IsPlaying;
            }
            if (error == null) yield return Send(order, message => error = message);
            done(error);
        }

        public static IEnumerator Send(RoomOrder order, Action<string> done, Action<long> status = null)
        {
            order.code ??= State?.code;
            yield return Request("/order","POST",JsonUtility.ToJson(order),(body,error) =>
            {
                if (error == null)
                {
                    RoomState updated;
                    try { updated = string.IsNullOrEmpty(body) ? null : JsonUtility.FromJson<RoomState>(body); }
                    catch (ArgumentException)
                    {
                        done("Phản hồi phòng không đọc được. Kiểm tra phiên bản AuthServer.");
                        return;
                    }
                    var priorPlayer = State?.players == null ? null : Array.Find(State.players, member => IsMe(member?.id));
                    string previousHeld = priorPlayer?.heldItem ?? priorPlayer?.held;
                    state = updated;
                    if (state != null)
                    {
                        state.players ??= Array.Empty<RoomMember>();
                        state.chat ??= Array.Empty<RoomMessage>();
                        state.items ??= Array.Empty<RoomItem>();
                        state.machines ??= Array.Empty<RoomVector>();
                    }
                    revision = AuthSession.Revision;
                    if (state?.phase == "playing" && AnimationPlayer.Local is AnimationPlayer local)
                    {
                        var member = Array.Find(state.players, candidate => IsMe(candidate?.id));
                        if (member != null) local.ApplyMemberState(member);
                        if (member != null && !member.dead && !member.down && !member.exited)
                            local.ApplyConfirmedItemOrder(order.op, previousHeld, member.heldItem ?? member.held);
                    }
                }
                done(error);
            }, status);
        }

        public static IEnumerator Equipment(Action<RoomEquipmentView,string> done) =>
            Request("/equipment","GET",null,(body,error) =>
                done(error == null ? JsonUtility.FromJson<RoomEquipmentView>(body) : null,error));

        public static IEnumerator Buy(string id, Action<string> done) =>
            Request("/equipment/" + UnityWebRequest.EscapeURL(id), "POST", null, (_, error) => done(error));

        private static IEnumerator Request(string route,string method,string json,Action<string,string> done,Action<long> status = null)
        {
            if (!AuthSession.IsSignedIn)
            {
                done(null,"Hãy đăng nhập để vào phòng.");
                yield break;
            }
            int account = AuthSession.Revision;
            string address=AuthSession.ServerUrl, problem=null;
            yield return new AuthApiClient(address).EnsureValidSession(e=>problem=e);
            if (problem!=null || account!=AuthSession.Revision)
            {
                done(null, problem ?? "Phiên đã thay đổi.");
                yield break;
            }
            using var request = new UnityWebRequest(address + "/api/rooms" + route,method);
            request.downloadHandler=new DownloadHandlerBuffer();
            request.timeout=12;
            request.redirectLimit=0;
            request.SetRequestHeader("Authorization","Bearer "+AuthSession.AccessToken);
            if (json!=null)
            {
                request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.SetRequestHeader("Content-Type","application/json");
            }
            yield return request.SendWebRequest();
            if (account!=AuthSession.Revision){ done(null,"Phiên đã thay đổi."); yield break; }
            status?.Invoke(request.responseCode);
            if (request.responseCode == 401)
            {
                AuthSession.Clear();
                done(null, "Phiên đã hết hạn. Hãy đăng nhập lại.");
                yield break;
            }
            if (request.result==UnityWebRequest.Result.Success)
            {
                done(request.downloadHandler.text,null);
                yield break;
            }
            string message = request.responseCode==0 ? "Mất kết nối máy chủ phòng." :
                request.responseCode>=500 ? "Máy chủ phòng lỗi. Kiểm tra SetupRooms.sql và log server." :
                $"Không thực hiện được ({request.responseCode}).";
            try
            {
                string body=request.downloadHandler.text;
                if (!string.IsNullOrEmpty(body)) message=JsonUtility.FromJson<Problem>(body)?.detail ?? message;
            }
            catch (ArgumentException) {}
            done(null,message);
        }
    }
}

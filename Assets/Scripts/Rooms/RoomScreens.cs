using System;
using System.Collections;
using System.Linq;
using PressurePump.Auth;
using PressurePump.Hub;
using PressurePump.Navigation;
using UnityEngine;

namespace PressurePump.Rooms
{
    public sealed class RoomScreens : MonoBehaviour
    {
        [HideInInspector] public bool results; // Dữ liệu scene cũ để công cụ Editor chuyển sang ResultScreens.
        [SerializeField] private RoundContent lobbyContent;
        [SerializeField, HideInInspector] private Transform bakedLobby;
        [SerializeField, HideInInspector] private Transform[] bakedSeats;
        [SerializeField, HideInInspector] private Renderer[] bakedStrips;
        private RoundContent content;
        private LobbyStage stage;
        private LobbyView view;
        private bool busy, polling, returning;
        private string status;
        private float nextPoll, nextSceneAttempt;
        private RoomEquipmentView supplies;
        private string selectedMap, selectedTitle;

        internal bool Busy => busy || returning;
        public Transform BakedLobby => bakedLobby;
        public RoundContent LobbyContent => lobbyContent != null ? lobbyContent : RoundContent.LoadConfigured();
        private bool HasBakedLobby => bakedLobby != null && bakedSeats?.Length == 4 && bakedSeats.All(seat => seat != null);

        public Transform BakeLobby(Func<Material, Color, Material> persistMaterial,
            Func<GameObject, Transform, GameObject> instantiatePrefab)
        {
            if (Application.isPlaying || results || HasBakedLobby || persistMaterial == null) return bakedLobby;
            var settings = LobbyContent;
            if (settings == null || bakedLobby != null) return null;

            var layout = new LobbyStage(transform, settings, persistMaterial, instantiatePrefab);
            lobbyContent = settings;
            bakedLobby = layout.Root;
            bakedSeats = layout.Seats;
            bakedStrips = layout.Strips;
            layout.FinishBake();
            return bakedLobby;
        }

        public void FrameLobbyCamera(Camera camera)
        {
            if (!Application.isPlaying && bakedLobby != null && LobbyContent != null && camera != null)
                LobbyStage.FrameCamera(camera, bakedLobby, LobbyContent, bakedSeats);
        }

        public enum PreviewPanel { Overview, Rules, Equipment, Search, All }

        public GameObject CreateLobbyPreview(string map, PreviewPanel panel)
        {
            var settings = LobbyContent;
            if (Application.isPlaying || results || settings == null) return null;
            return new LobbyView(this, settings, preview: true).Preview(map, panel);
        }

        private void Awake()
        {
            if (!results || !isActiveAndEnabled) return;

            // Configure the result controller before any scene controller reaches Start.
            ResultScreens.AttachToLegacy(this);
            enabled = false;
        }

        private void Start()
        {
            if (results) return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            content = LobbyContent ?? RoundContent.Load();
            selectedMap = MainHubSelection.MapId ?? "Map001";
            selectedTitle = MainHubSelection.MapTitle;
            if (!AuthSession.IsSignedIn)
            {
                Go(GameScene.Auth);
                return;
            }

            stage = HasBakedLobby ? new LobbyStage(bakedLobby, content, bakedSeats, bakedStrips)
                : new LobbyStage(transform, content);
            view = new LobbyView(this, content);
            Show();
            if (RoomFlow.State == null) CreateRoom();
        }

        private void Update()
        {
            if (returning) return;
            if (!AuthSession.IsSignedIn)
            {
                if (Time.unscaledTime >= nextSceneAttempt)
                {
                    nextSceneAttempt = Time.unscaledTime + 1.5f;
                    Go(GameScene.Auth);
                }
                return;
            }

            var state = RoomFlow.State;
            if (state?.phase == "playing")
            {
                if (Time.unscaledTime >= nextSceneAttempt)
                {
                    nextSceneAttempt = Time.unscaledTime + 1.5f;
                    Go(RoomFlow.MapScene(state.map));
                }
                return;
            }

            if (state != null && !busy && !polling && Time.unscaledTime >= nextPoll)
                Send(new RoomOrder { op = "sync", voiceReady = RoomVoice.Current?.Ready == true }, quiet: true);

            view?.RefreshVoice(state, Busy);
        }

        private void Show()
        {
            var state = RoomFlow.State;
            stage?.Sync(state?.players ?? Array.Empty<RoomMember>());
            view?.Refresh(state, selectedMap, selectedTitle, status, Busy);
        }

        private void Send(RoomOrder order, Action success = null, bool quiet = false, bool clearIfGone = false)
        {
            if (!Busy && (!quiet || !polling))
                StartCoroutine(SendOrder(order, success, quiet, clearIfGone));
        }

        private IEnumerator SendOrder(RoomOrder order, Action success, bool quiet, bool clearIfGone)
        {
            if (quiet) polling = true;
            else
            {
                busy = true;
                Show();
                // Serialize state-changing requests behind any in-flight sync response.
                while (polling) yield return null;
            }

            string error = null;
            long responseCode = 0;
            yield return RoomFlow.Send(order, value => error = value, code => responseCode = code);
            if (quiet) polling = false;
            else busy = false;
            nextPoll = Time.unscaledTime + .7f;
            if (error == null)
            {
                if (!quiet) status = "";
                success?.Invoke();
            }
            else if (!quiet || string.IsNullOrEmpty(status)) status = error;

            if ((clearIfGone || quiet) && responseCode is (403 or 404))
            {
                RoomFlow.Forget();
                ResetLocalRoom();
                if (clearIfGone) success?.Invoke();
            }
            Show();
        }

        internal void CreateRoom(bool test = false)
        {
            var state = RoomFlow.State;
            string map = state?.map ?? selectedMap;
            string title = map == "Map003" ? "Map003" : state?.mapTitle ?? (map == selectedMap ? selectedTitle : null);
            Send(new RoomOrder { op = "create", map = map, mapTitle = title, test = test }, ResetLocalRoom);
        }

        internal void JoinRoom(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length != 6 || code.Any(c => c < '0' || c > '9')) return;
            if (code == RoomFlow.State?.code)
            {
                status = "Bạn đang ở phòng này.";
                Show();
                return;
            }
            Send(new RoomOrder { op = "join", code = code }, ResetLocalRoom);
        }

        private void ResetLocalRoom()
        {
            supplies = null;
            view?.OpenChat();
        }

        internal void ToggleBot(int slot,string outfit)
        {
            var state=RoomFlow.State;
            if(state==null||!RoomFlow.IsHost||!RoomFlow.SupportsBots(state.map)||state.phase!="waiting"||slot<0||slot>3) return;
            var member=Array.Find(state.players,player=>player!=null&&player.slot==slot);
            if(member!=null&&!member.bot) return;
            Send(new RoomOrder{op=member==null?"add_bot":"remove_bot",machineIndex=slot,item=outfit});
        }

        internal void ToggleReady()
        {
            var state = RoomFlow.State;
            if (state?.phase != "waiting") return;
            var local = Array.Find(state.players, player => player.id == RoomFlow.Me);
            if (local == null) return;
            Send(new RoomOrder { op = "ready", playerReady = !local.playerReady, voiceReady = RoomVoice.Current?.Ready == true });
        }

        internal void ResetRound() => Send(new RoomOrder { op = "reset" });
        internal void ToggleMic() { RoomVoice.Current?.Toggle(); Show(); }

        internal void SendChat(string message)
        {
            if (RoomFlow.State?.phase != "waiting" || string.IsNullOrWhiteSpace(message)) return;
            Send(new RoomOrder { op = "chat", text = message.Trim() }, () => view?.ClearMessage());
        }

        internal void ReturnToHub()
        {
            if (RoomFlow.State == null) Go(GameScene.MainHub);
            else Send(new RoomOrder { op = "leave" }, () => Go(GameScene.MainHub), clearIfGone: true);
        }

        internal void LoadEquipment()
        {
            if (!Busy && RoomFlow.State?.phase == "waiting") StartCoroutine(LoadSupplies());
        }

        private IEnumerator LoadSupplies()
        {
            busy = true;
            Show();
            yield return RoomFlow.Equipment((list, error) => { supplies = list; status = error; });
            busy = false;
            view?.ShowEquipment(supplies);
            Show();
        }

        public bool HasSeatSpotlights => LobbyLighting.HasSeatSpotlights(bakedLobby, bakedSeats);

        public void AddSeatSpotlights(Action<GameObject> record = null) =>
            UpdateLobbyLighting(created: item => { if (item is GameObject root) record?.Invoke(root); });

        public void UpdateLobbyLighting(Action<Light> beforeChange = null, Action<UnityEngine.Object> created = null,
            Action<UnityEngine.Object> recordFixture = null)
        {
            if (!Application.isPlaying && !results && LobbyContent != null)
                LobbyLighting.Apply(bakedLobby, LobbyContent, bakedSeats, beforeChange, created, recordFixture);
        }

        internal void ChangeCarried(string id, int delta)
        {
            if (Busy || RoomFlow.State?.phase != "waiting") return;
            var offer = Array.Find(supplies?.offers ?? Array.Empty<RoomOffer>(), item => item != null && item.id == id);
            if (offer == null || !offer.canCarry) return;

            int next = offer.carried + delta;
            if (next < 0 || next > Mathf.Min(99, offer.quantity)) return;
            Send(new RoomOrder { op = "loadout", item = id, quantity = next }, () =>
            {
                offer.carried = next;
                view?.ShowEquipment(supplies);
            });
        }

        private void Go(GameScene scene)
        {
            returning = SceneNavigation.TryGo(scene, out status);
            Show();
        }

        private void OnDestroy()
        {
            view?.Dispose();
            stage?.Dispose();
        }
    }
}

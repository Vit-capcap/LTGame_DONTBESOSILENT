using System;
using System.Collections;
using System.Linq;
using PressurePump.Auth;
using PressurePump.Navigation;
using UnityEngine;

namespace PressurePump.Rooms
{
    [DisallowMultipleComponent]
    public sealed class ResultScreens : MonoBehaviour
    {
        [SerializeField] private RoundContent resultContent;
        private ResultView resultView;
        private RoomState completedRound;
        private bool returnToLobbyRequested;
        private bool busy, polling, returning;
        private string status;
        private float nextPoll, nextSceneAttempt;
        private bool Busy => busy || returning;

        internal static void AttachToLegacy(RoomScreens legacy)
        {
            var owner = legacy.GetComponent<ResultScreens>();
            if (owner == null || !owner.isActiveAndEnabled)
            {
                // A scene may already have its controller on another GameObject.
                var existing = legacy.gameObject.scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<ResultScreens>())
                    .FirstOrDefault(screen => screen.isActiveAndEnabled);
                owner = existing ?? owner;
                if (owner == null) owner = legacy.gameObject.AddComponent<ResultScreens>();
            }

            if (owner.resultContent == null) owner.resultContent = legacy.LobbyContent;
            owner.enabled = true;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (!AuthSession.IsSignedIn)
            {
                Go(GameScene.Auth);
                return;
            }

            resultView = GetComponentsInChildren<ResultView>()
                .FirstOrDefault(view => view.isActiveAndEnabled);
            if (resultView == null)
            {
                resultView = gameObject.scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<ResultView>())
                    .FirstOrDefault(view => view.isActiveAndEnabled);
            }
            if (resultView == null) resultView = ResultView.Create(transform);
            var content = resultContent != null ? resultContent : RoundContent.Load();
            resultView.Initialize(content, ReturnToSameLobby, ReturnToHub);
            CaptureResult(RoomFlow.State);
            RefreshResult();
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

            UpdateResult(RoomFlow.State);
            RefreshResult();
        }

        private void CaptureResult(RoomState state)
        {
            if (completedRound == null && state?.phase == "result") completedRound = state;
        }

        private void UpdateResult(RoomState state)
        {
            CaptureResult(state);
            if (returnToLobbyRequested && state?.phase == "waiting" && !Busy && Time.unscaledTime >= nextSceneAttempt)
            {
                nextSceneAttempt = Time.unscaledTime + 1.5f;
                Go(GameScene.Lobby);
                return;
            }
            if (completedRound == null || busy || polling || Time.unscaledTime < nextPoll) return;
            if (state?.phase == "result")
                Send(new RoomOrder { op = "result_seen", item = completedRound.round }, quiet: true);
            else if (state?.phase == "waiting")
                Send(new RoomOrder { op = "sync" }, quiet: true);
        }

        private void ReturnToSameLobby()
        {
            var state = RoomFlow.State;
            if (state?.phase == "waiting")
            {
                Go(GameScene.Lobby);
                return;
            }
            if (state?.phase != "result" || completedRound == null) return;
            Send(new RoomOrder { op = "return_lobby", item = completedRound.round }, () =>
            {
                returnToLobbyRequested = true;
                if (RoomFlow.State?.phase == "waiting") Go(GameScene.Lobby);
            });
        }

        private void RefreshResult()
        {
            if (resultView == null) return;
            var state = RoomFlow.State;
            bool canReturn = state?.phase == "waiting" ||
                (state?.phase == "result" && completedRound != null && !returnToLobbyRequested);
            string message = status;
            if (string.IsNullOrEmpty(message) && returnToLobbyRequested)
                message = "Đang chờ các thành viên vào màn hình kết quả.";
            if (string.IsNullOrEmpty(message) && state?.phase == "playing")
                message = "Phòng đã bắt đầu trận mới.";
            resultView.Render(completedRound, RoomFlow.Me, message, Busy, canReturn);
        }

        private void ReturnToHub()
        {
            if (RoomFlow.State == null) Go(GameScene.MainHub);
            else Send(new RoomOrder { op = "leave" }, () => Go(GameScene.MainHub), leaveLocally: true);
        }

        private void Go(GameScene scene)
        {
            returning = SceneNavigation.TryGo(scene, out status);
            RefreshResult();
        }

        private void Send(RoomOrder order, Action success = null, bool quiet = false, bool leaveLocally = false)
        {
            if (!Busy && (!quiet || !polling))
                StartCoroutine(SendOrder(order, success, quiet, leaveLocally));
        }

        private IEnumerator SendOrder(RoomOrder order, Action success, bool quiet, bool leaveLocally)
        {
            if (quiet) polling = true;
            else
            {
                busy = true;
                RefreshResult();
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
                if (!leaveLocally) success?.Invoke();
            }
            else if (!quiet || string.IsNullOrEmpty(status)) status = error;

            if ((leaveLocally && order.op == "leave") || (quiet && responseCode is (403 or 404)))
            {
                RoomFlow.Forget();
                if (leaveLocally) success?.Invoke();
            }
            RefreshResult();
        }
    }
}

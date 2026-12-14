using System;
using System.Collections;
using UnityEngine;

namespace PressurePump.Rooms
{
    public sealed partial class RoundWorld
    {
        private float map003PreparationStarted;
        private bool map003PreviewCameraPlaced;
        private bool map003SubmittingPlan;
        private string map003StartupProblem;

        private static bool Map003PlanAccepted(RoomState state) =>
            state?.planReady == true && !string.IsNullOrEmpty(state.round);

        private static bool HasValidMap003Spawn(RoomMember player) =>
            player?.p != null && Finite(player.p.x) && Finite(player.p.y) && Finite(player.p.z);

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private void PollMap003Startup()
        {
            if (busy || Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + 1f;
            StartCoroutine(Send(new RoomOrder { op = "sync" }));
        }

        private void PrepareMap003Plan(RoomState state)
        {
            float now = Time.unscaledTime;
            if (map003PreparationStarted <= 0f) map003PreparationStarted = now;
            if (map3.Ready && !map003PreviewCameraPlaced && map3.SpawnPoints != null)
            {
                foreach (var spawn in map3.SpawnPoints)
                {
                    if (spawn == null) continue;
                    spectator.transform.SetPositionAndRotation(spawn.position + Vector3.up * 1.55f,
                        Quaternion.Euler(4f, spawn.eulerAngles.y, 0f));
                    map3.SetMapCamera(spectator);
                    map003PreviewCameraPlaced = true;
                    break;
                }
            }

            SetCursor(false);
            if (Map003PlanAccepted(state) || !RoomFlow.IsHost || busy || now < nextPlan) return;
            if (!map3.Ready)
            {
                if (now - map003PreparationStarted >= 8f)
                    map003StartupProblem = "Map003 chưa dựng xong địa hình hoặc thiếu mốc. Kiểm tra scene rồi thử lại.";
                return;
            }

            nextPlan = now + 5f;
            try
            {
                RoomOrder plan = map3.BuildSharedPlan(state.seed);
                if (plan != null) StartCoroutine(SubmitMap003Plan(plan));
                else map003StartupProblem = "Chủ phòng chưa tạo được bố trí Map003.";
            }
            catch (Exception error)
            {
                map003StartupProblem = "Không tạo được bố trí Map003. " + error.Message;
                Debug.LogException(error, this);
            }
        }

        private IEnumerator SubmitMap003Plan(RoomOrder plan)
        {
            busy = map003SubmittingPlan = true;
            string pendingRound = RoomFlow.State?.round;
            string error = null;
            long responseCode = 0;
            try
            {
                yield return RoomFlow.Send(plan, value => error = value, code => responseCode = code);
                var state = RoomFlow.State;
                if (state != null && state.round != pendingRound) yield break;
                if (!string.IsNullOrEmpty(error))
                {
                    map003StartupProblem = responseCode > 0
                        ? $"Không gửi được bố trí Map003 (HTTP {responseCode}). {error}"
                        : $"Không gửi được bố trí Map003. {error}";
                    Debug.LogWarning(map003StartupProblem, this);
                }
                else if (!Map003PlanAccepted(state))
                {
                    map003StartupProblem = "Server trả lời nhưng chưa xác nhận bố trí Map003. Kiểm tra phiên bản AuthServer đang chạy.";
                    Debug.LogWarning(map003StartupProblem, this);
                }
                else
                {
                    map003StartupProblem = status = null;
                }
            }
            finally
            {
                busy = map003SubmittingPlan = false;
                nextPlan = Time.unscaledTime + 5f;
            }
        }

        private string Map003StartupNote(RoomState state)
        {
            if (!string.IsNullOrEmpty(map003StartupProblem)) return map003StartupProblem;
            if (Map003PlanAccepted(state))
            {
                if (motor != null || Local?.dead == true || Local?.exited == true) return status;
                if (!map3.Ready) return "Đang chờ địa hình Map003 sẵn sàng…";
                if (!HasValidMap003Spawn(Local)) return "Server đã nhận bố trí. Đang chờ điểm sinh của bạn…";
                return "Đang tạo nhân vật Map003…";
            }
            if (map003SubmittingPlan) return "Đang gửi điểm sinh và vật phẩm Map003 cho server…";
            if (!string.IsNullOrEmpty(status)) return status;
            if (!RoomFlow.IsHost) return "Đang chờ chủ phòng gửi bố trí Map003…";
            return map3.Ready ? "Đang chuẩn bị điểm sinh và vật phẩm Map003…" : "Đang dựng địa hình Map003…";
        }
    }
}

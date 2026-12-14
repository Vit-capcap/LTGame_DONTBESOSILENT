using System.Linq;
using UnityEngine;
#if PRESSURE_PUMP_VIVOX
using System;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;
#endif

namespace PressurePump.Rooms
{
    public sealed class RoomVoice : MonoBehaviour
    {
        public static RoomVoice Current { get; private set; }
        private bool lobbyMic;
        public bool Consent => RoomFlow.State?.phase == "playing" ||
            (RoomFlow.State?.phase == "waiting" && lobbyMic);
        public bool Ready { get; private set; }
        public string Status { get; private set; } = "Mic chưa bật.";
#if PRESSURE_PUMP_VIVOX
        public bool Available => true;
        private const string PositionalSuffix = "-nearby";
        private static readonly Channel3DProperties MatchRange =
            new Channel3DProperties(50, 3, 1f, AudioFadeModel.LinearByDistance);
        private bool working, initialized, transmitting;
        private string joined;
        private VivoxParticipant self;
        private float nextRetry, nextPosition;
        private int accountRevision = -1;
        private string wantedChannel;
#else
        public bool Available => false;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Current != null) return;
            Current = new GameObject("Voice của phòng").AddComponent<RoomVoice>();
            DontDestroyOnLoad(Current.gameObject);
        }

        public void Toggle()
        {
            if (!Available)
            {
                Status = "Mic cần Vivox và define PRESSURE_PUMP_VIVOX.";
                return;
            }

            if (RoomFlow.State?.phase == "playing")
            {
                if (Ready) Status = "Mic đang bật trong trận.";
                return;
            }
            if (RoomFlow.State?.phase != "waiting") return;

            lobbyMic = !lobbyMic;
            Ready = false;
#if PRESSURE_PUMP_VIVOX
            if (!lobbyMic) SetTransmission(false);
#endif
            Status = lobbyMic ? "Đang kết nối mic…" : "Mic đã tắt trong Lobby.";
        }

        private void Update()
        {
#if PRESSURE_PUMP_VIVOX
            int revision = PressurePump.Auth.AuthSession.Revision;
            if (revision != accountRevision)
            {
                accountRevision = revision;
                lobbyMic = false;
                Ready = false;
                SetTransmission(false);
            }
#endif
            var room = RoomFlow.State;
#if PRESSURE_PUMP_VIVOX
            var me = room?.players?.FirstOrDefault(player => player != null && player.id == RoomFlow.Me);
            string target = DesiredChannel(room, me);
            if (target != wantedChannel)
            {
                wantedChannel = target;
                nextRetry = 0f;
                SetTransmission(false);
                Status = target != null ? "Đang kết nối mic…" : "Mic đã tắt.";
            }
            Ready = !working && joined != null && joined == target;
            SetTransmission(Ready);
            if (joined != target && !working && Time.unscaledTime >= nextRetry) Switch(target);
            if (!Ready || room.phase != "playing") return;

            if (Time.unscaledTime >= nextPosition)
            {
                nextPosition = Time.unscaledTime + .2f;
                UpdatePosition(room.map, me, joined);
                if (me != null && !me.dead && !me.exited && self != null && self.SpeechDetected)
                    ReportSpeech(room.map, Mathf.Clamp((float)self.AudioEnergy, .38f, 1f));
            }
#endif
        }

#if PRESSURE_PUMP_VIVOX
        private string DesiredChannel(RoomState room, RoomMember me)
        {
            if (room == null || me == null || string.IsNullOrEmpty(room.voice)) return null;
            if (room.phase == "waiting" && lobbyMic) return "pp-" + room.voice;
            if (room.phase == "playing")
                return "pp-" + room.voice + PositionalSuffix;
            return null;
        }

        private void UpdatePosition(string map, RoomMember me, string channel)
        {
            if (me?.p == null) return;
            Transform source = map switch
            {
                "Map001" => FindAnyObjectByType<PressurePump.MapOne.Map001Round>()?.VoiceSource,
                "Map002" => FindAnyObjectByType<PressurePump.MapTwo.Map002Round>()?.VoiceSource,
                _ => null
            };
            if (source != null) transform.SetPositionAndRotation(source.position, source.rotation);
            else transform.SetPositionAndRotation(RoomFlow.Vec(me.p), Quaternion.Euler(0f, me.yaw, 0f));
            VivoxService.Instance.Set3DPosition(gameObject, channel);
        }

        private static void ReportSpeech(string map, float energy)
        {
            if (map == "Map001")
                FindAnyObjectByType<PressurePump.MapOne.Map001Round>()?.ReportVoiceActivity(energy);
            else if (map == "Map002")
                FindAnyObjectByType<PressurePump.MapTwo.Map002Round>()?.ReportVoiceActivity(energy);
        }

        private async void Switch(string target)
        {
            working = true;
            Ready = false;
            try
            {
                if (joined != null)
                {
                    SetTransmission(false);
                    await VivoxService.Instance.LeaveChannelAsync(joined);
                    joined = null;
                    self = null;
                }
                if (target == null)
                {
                    Status = "Mic đã tắt.";
                    return;
                }
                if (!initialized)
                {
                    await UnityServices.InitializeAsync();
                    if (!AuthenticationService.Instance.IsSignedIn)
                        await AuthenticationService.Instance.SignInAnonymouslyAsync();
                    await VivoxService.Instance.InitializeAsync();
                    VivoxService.Instance.ParticipantAddedToChannel += ParticipantAdded;
                    initialized = true;
                }
                if (!VivoxService.Instance.IsLoggedIn)
                    await VivoxService.Instance.LoginAsync(new LoginOptions
                    {
                        DisplayName = PressurePump.Auth.AuthSession.Current?.displayName ?? "Người chơi"
                    });
                VivoxService.Instance.MuteInputDevice();
                transmitting = false;

                var current = RoomFlow.State;
                var local = current?.players?.FirstOrDefault(player => player != null && player.id == RoomFlow.Me);
                if (target != DesiredChannel(current, local) ||
                    accountRevision != PressurePump.Auth.AuthSession.Revision) return;

                if (target.EndsWith(PositionalSuffix, StringComparison.Ordinal))
                    await VivoxService.Instance.JoinPositionalChannelAsync(target, ChatCapability.AudioOnly, MatchRange);
                else
                    await VivoxService.Instance.JoinGroupChannelAsync(target, ChatCapability.AudioOnly);
                joined = target;

                current = RoomFlow.State;
                local = current?.players?.FirstOrDefault(player => player != null && player.id == RoomFlow.Me);
                if (target != DesiredChannel(current, local) ||
                    accountRevision != PressurePump.Auth.AuthSession.Revision) return;

                if (target.EndsWith(PositionalSuffix, StringComparison.Ordinal))
                    UpdatePosition(current.map, local, target);
                Status = current?.phase == "playing" ? "Mic đang bật trong trận." : "Mic phòng đang bật.";
            }
            catch (Exception error)
            {
                nextRetry = Time.unscaledTime + 4f;
                Status = "Mic kết nối thất bại. Kiểm tra Unity Services và quyền microphone.";
                Debug.LogWarning($"Vivox: {error.GetType().Name}", this);
            }
            finally { working = false; }
        }

        private void SetTransmission(bool enabled)
        {
            if (!initialized || transmitting == enabled) return;
            if (enabled) VivoxService.Instance.UnmuteInputDevice();
            else VivoxService.Instance.MuteInputDevice();
            transmitting = enabled;
        }

        private void ParticipantAdded(VivoxParticipant participant)
        {
            if (participant.IsSelf) self = participant;
        }
#endif

        private void OnDestroy()
        {
#if PRESSURE_PUMP_VIVOX
            if (initialized)
            {
                VivoxService.Instance.MuteInputDevice();
                VivoxService.Instance.ParticipantAddedToChannel -= ParticipantAdded;
            }
#endif
            if (Current == this) Current = null;
        }
    }
}

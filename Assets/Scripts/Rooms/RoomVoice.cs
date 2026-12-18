using PressurePump.Player;
using UnityEngine;
#if PRESSURE_PUMP_VIVOX
using System;
using System.Linq;
using System.Threading.Tasks;
using PressurePump.Auth;
using PressurePump.MapOne;
using PressurePump.MapTwo;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine.SceneManagement;
#endif

namespace PressurePump.Rooms
{
    [DefaultExecutionOrder(100)]
    public sealed class RoomVoice : MonoBehaviour
    {
        public static RoomVoice Current { get; private set; }
        internal const float Map001VoiceThreshold = .20f;
        internal const float Map002VoiceThreshold = .50f;

        private bool lobbyMicEnabled, showMeter;
        public bool LobbyMicEnabled => lobbyMicEnabled;
        public string Status { get; private set; } = "Mic chưa bật.";

#if PRESSURE_PUMP_VIVOX
        public bool Available => true;
        public bool Transmitting { get; private set; }
        internal float SpeechNoise => Transmitting && readyChannel != null && readyChannel == wantedChannel &&
            Time.unscaledTime < speechUntil ? speechNoise : 0f;

        private const string PositionalSuffix = "-nearby";
        private const float SampleInterval = .1f;
        private const float FullNoiseEnergy = .10f;
        private const float SpeechHold = .70f;
        private static readonly Channel3DProperties MatchRange =
            new Channel3DProperties(50, 3, 1f, AudioFadeModel.LinearByDistance);

        private bool working, initialized, hasSpeech;
        private string joined, readyChannel, wantedChannel;
        private float nextRetry, nextSample, rawEnergy, speechNoise, speechUntil;
        private float measureUntil, measuredSum, measuredPeak;
        private int accountRevision = -1, measuredSamples;
        private Component roundController;
#else
        public bool Available => false;
        public bool Transmitting => false;
        internal float SpeechNoise => 0f;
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
            if (!Available || RoomFlow.State?.phase != "waiting") return;
            lobbyMicEnabled = !lobbyMicEnabled;
#if PRESSURE_PUMP_VIVOX
            if (!lobbyMicEnabled) SetTransmission(false);
#endif
        }

        private void LateUpdate()
        {
            var room = RoomFlow.State;
            bool inRoom = room?.phase is "waiting" or "playing";
            if (!inRoom) showMeter = false;
            if (inRoom && SharedPlayerInput.Down(KeyCode.F4))
            {
                showMeter = !showMeter;
#if PRESSURE_PUMP_VIVOX
                if (showMeter)
                {
                    measureUntil = Time.unscaledTime + 5f;
                    measuredSamples = 0;
                    measuredPeak = measuredSum = 0f;
                }
#endif
            }

#if PRESSURE_PUMP_VIVOX
            if (accountRevision != AuthSession.Revision)
            {
                accountRevision = AuthSession.Revision;
                lobbyMicEnabled = false;
                SetTransmission(false);
                readyChannel = null;
            }

            var local = LocalMember(room);
            string target = DesiredChannel(room, local);
            if (target != wantedChannel)
            {
                wantedChannel = target;
                nextRetry = nextSample = 0f;
                SetTransmission(false);
                Status = target == null ? "Mic đã tắt." : "Đang kết nối thoại…";
            }
            if (working) return;

            if (target == null)
            {
                if (joined != null && Time.unscaledTime >= nextRetry) Switch(null);
                return;
            }

            var channels = initialized ? VivoxService.Instance.ActiveChannels : null;
            if (readyChannel != target || channels == null || !channels.TryGetValue(target, out var participants))
            {
                readyChannel = null;
                SetTransmission(false);
                if (Time.unscaledTime >= nextRetry) Switch(target);
                return;
            }

            float now = Time.unscaledTime;
            bool playing = room.phase == "playing";
            var (body, view) = playing ? FindPose(room.map) : (null, null);
            bool shouldTransmit = playing ? body != null && view != null && !local.dead && !local.exited : lobbyMicEnabled;
            if (!shouldTransmit) SetTransmission(false);

            if (now >= nextSample)
            {
                nextSample = now + SampleInterval;
                if (playing && view != null)
                {
                    Vector3 mouth = view.position;
                    if (body != null && body.TryGetComponent<CharacterController>(out var controller))
                    {
                        mouth = body.position;
                        mouth.y = controller.bounds.max.y - .12f;
                    }
                    VivoxService.Instance.Set3DPosition(mouth, view.position, view.forward, view.up, target);
                }
                SetTransmission(shouldTransmit);
                SampleMicrophone(participants.FirstOrDefault(participant => participant.IsSelf), now);
            }

            Status = Transmitting ? "Mic đang mở." :
                shouldTransmit ? "Đã kết nối thoại, đang mở mic…" :
                playing ? "Đã kết nối thoại, đang chờ nhân vật." :
                "Mic tắt. Bạn vẫn nghe được người cùng phòng.";
#endif
        }

#if PRESSURE_PUMP_VIVOX
        private void SampleMicrophone(VivoxParticipant self, float now)
        {
            hasSpeech = Transmitting && self?.SpeechDetected == true;
            float energy = Transmitting && self != null ? (float)self.AudioEnergy : 0f;
            rawEnergy = float.IsNaN(energy) ? 0f : Mathf.Clamp01(energy);
            if (!hasSpeech) return;

            // Vivox identifies speech. The game maps its 0–1 energy to gameplay noise.
            // If a speech event arrives before energy, let a short confirmed phrase count.
            speechNoise = rawEnergy > 0f
                ? Mathf.Lerp(.20f, 1f, Mathf.Sqrt(Mathf.Clamp01(rawEnergy / FullNoiseEnergy)))
                : .55f;
            speechUntil = now + SpeechHold;

            if (!showMeter || now >= measureUntil) return;
            measuredSamples++;
            measuredSum += speechNoise;
            measuredPeak = Mathf.Max(measuredPeak, speechNoise);
        }

        private static RoomMember LocalMember(RoomState room) =>
            room?.players?.FirstOrDefault(player => player != null && RoomFlow.IsMe(player.id));

        private static string DesiredChannel(RoomState room, RoomMember local)
        {
            if (local == null || string.IsNullOrEmpty(room.voice)) return null;
            return room.phase switch
            {
                "waiting" => "pp-" + room.voice,
                "playing" => "pp-" + room.voice + PositionalSuffix,
                _ => null
            };
        }

        private (Transform body, Transform view) FindPose(string map)
        {
            var scene = SceneManager.GetActiveScene();
            if (roundController == null || roundController.gameObject.scene != scene)
            {
                roundController = map switch
                {
                    "Map001" => FindAnyObjectByType<Map001Round>(),
                    "Map002" => FindAnyObjectByType<Map002Round>(),
                    "Map003" => FindAnyObjectByType<RoundWorld>(),
                    _ => null
                };
            }
            return roundController switch
            {
                Map001Round one => (one.VoiceSource, one.VoiceView),
                Map002Round two => (two.VoiceSource, two.VoiceView),
                RoundWorld three => (three.VoiceSource, three.VoiceView),
                _ => (null, null)
            };
        }

        private bool StillWanted(string channel, int revision)
        {
            var current = RoomFlow.State;
            return this != null && AuthSession.Revision == revision &&
                channel == DesiredChannel(current, LocalMember(current));
        }

        private async void Switch(string target)
        {
            working = true;
            readyChannel = null;
            int revision = AuthSession.Revision;
            string step = "Rời kênh cũ";
            try
            {
                SetTransmission(false);
                if (initialized && joined != null && VivoxService.Instance.ActiveChannels.ContainsKey(joined))
                    await VivoxService.Instance.LeaveChannelAsync(joined);
                joined = null;
                if (target == null || !StillWanted(target, revision)) return;

                Status = "Đang kết nối thoại…";
                step = "Khởi tạo Unity Services";
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync();
                if (!StillWanted(target, revision)) return;

                step = "Đăng nhập Unity Authentication";
                // Separate saved UGS identities when two game accounts are tested on the same PC.
                if (!Guid.TryParse(AuthSession.Current?.userId, out var userId))
                    throw new InvalidOperationException("Không có ID tài khoản để kết nối mic.");
                string profile = "pp_" + userId.ToString("N").Substring(0, 27);
                var auth = AuthenticationService.Instance;
                if (auth.Profile != profile)
                {
                    if (initialized && VivoxService.Instance.IsLoggedIn)
                        await VivoxService.Instance.LogoutAsync();
                    if (!StillWanted(target, revision)) return;
                    if (auth.IsSignedIn) auth.SignOut();
                    auth.SwitchProfile(profile);
                }
                if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
                if (!StillWanted(target, revision)) return;

                step = "Đăng nhập Vivox";
                var voice = VivoxService.Instance;
                if (!initialized)
                {
                    await voice.InitializeAsync();
                    initialized = true;
                }
                if (!voice.IsLoggedIn)
                {
                    await voice.LoginAsync(new LoginOptions
                    {
                        DisplayName = AuthSession.Current?.displayName ?? "Người chơi",
                        ParticipantUpdateFrequency = ParticipantPropertyUpdateFrequency.FivePerSecond
                    });
                }

                SetTransmission(false);
                if (!StillWanted(target, revision)) return;
                step = "Vào kênh thoại";
                joined = target;
                if (target.EndsWith(PositionalSuffix, StringComparison.Ordinal))
                    await voice.JoinPositionalChannelAsync(target, ChatCapability.AudioOnly, MatchRange);
                else
                    await voice.JoinGroupChannelAsync(target, ChatCapability.AudioOnly);

                float deadline = Time.realtimeSinceStartup + 8f;
                // Keep the join serialized so a late Lobby connection can be left
                // before entering the match channel.
                while (this != null && !voice.ActiveChannels.ContainsKey(target))
                {
                    if (Time.realtimeSinceStartup >= deadline)
                        throw new TimeoutException("Vivox chưa xác nhận kênh.");
                    await Task.Yield();
                }
                if (!StillWanted(target, revision)) return;

                step = "Chọn kênh phát mic";
                await voice.SetChannelTransmissionModeAsync(TransmissionMode.Single, target);
                if (!StillWanted(target, revision)) return;

                readyChannel = target;
                nextSample = 0f;
            }
            catch (Exception error)
            {
                nextRetry = Time.unscaledTime + 4f;
                Status = $"{step} thất bại ({error.GetType().Name}).";
                Debug.LogWarning($"[Vivox] {step}: {error.GetType().Name} - {error.Message}", this);
            }
            finally { working = false; }
        }

        private void SetTransmission(bool enabled)
        {
            if (!enabled)
            {
                rawEnergy = speechUntil = 0f;
                hasSpeech = false;
            }
            Transmitting = false;
            if (!initialized || !VivoxService.Instance.IsLoggedIn) return;
            var voice = VivoxService.Instance;
            if (enabled && voice.IsInputDeviceMuted) voice.UnmuteInputDevice();
            else if (!enabled && !voice.IsInputDeviceMuted) voice.MuteInputDevice();
            Transmitting = enabled && !voice.IsInputDeviceMuted;
        }
#endif

        private void OnGUI()
        {
            if (!showMeter) return;
            GUILayout.BeginArea(new Rect(12, 12, Mathf.Min(Screen.width - 24, 510), 124), GUI.skin.box);
#if PRESSURE_PUMP_VIVOX
            var room = RoomFlow.State;
            GUILayout.Label($"{Status}  |  F4 để đóng");
            GUILayout.Label($"Mic {rawEnergy:0.000}  |  Noise {SpeechNoise:0.00}  |  {(hasSpeech ? "Có tiếng nói" : "Chưa có tiếng nói")}");
            if (Time.unscaledTime < measureUntil)
                GUILayout.Label("Đang đo 5 giây. Hãy nói với âm lượng bình thường.");
            else if (measuredSamples > 0)
                GUILayout.Label($"Noise khi nói  |  Trung bình {measuredSum / measuredSamples:0.00}  |  Đỉnh {measuredPeak:0.00}");
            else
                GUILayout.Label("Chưa nhận được tiếng nói. Kiểm tra đầu vào hoặc trạng thái kết nối.");

            if (room?.map is "Map001" or "Map002")
            {
                float threshold = room.map == "Map001" ? Map001VoiceThreshold : Map002VoiceThreshold;
                GUILayout.Label($"Ngưỡng quái nghe mic {threshold:0.00}  |  Chỉ gửi khi đang trong trận");
            }
#else
            GUILayout.Label("Bản game này chưa bật Vivox. Kiểm tra define PRESSURE_PUMP_VIVOX.  |  F4 để đóng");
#endif
            GUILayout.EndArea();
        }

        private void OnDestroy()
        {
#if PRESSURE_PUMP_VIVOX
            SetTransmission(false);
#endif
            if (Current == this) Current = null;
        }
    }
}

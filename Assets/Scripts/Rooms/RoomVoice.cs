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
        private float nextRetry, nextSample, audioWaitUntil, rawEnergy, speechNoise, speechUntil;
        private float measureUntil, measuredSum, measuredPeak;
        private int accountRevision = -1, measuredSamples, voicePeers;
        private bool changingDevice;
        private string deviceStatus;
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
                nextRetry = nextSample = audioWaitUntil = 0f;
                voicePeers = 0;
                deviceStatus = null;
                SetTransmission(false);
                Status = target == null ? "Mic đã tắt." : "Đang kết nối thoại…";
            }
            if (working) return;

            if (target == null)
            {
                if (joined != null && Time.unscaledTime >= nextRetry) Switch(null);
                return;
            }

            float now = Time.unscaledTime;
            bool playing = room.phase == "playing";
            bool wantsMic = playing ? !local.dead && !local.exited : lobbyMicEnabled;
            if (!wantsMic) SetTransmission(false);
            if (now < nextSample) return;
            nextSample = now + SampleInterval;

            var service = initialized ? VivoxService.Instance : null;
            if (service == null || !service.IsLoggedIn || readyChannel != target ||
                !service.ActiveChannels.TryGetValue(target, out var participants))
            {
                voicePeers = 0;
                readyChannel = null;
                SetTransmission(false);
                if (now >= nextRetry) Switch(target);
                return;
            }

            var self = participants.FirstOrDefault(participant => participant.IsSelf);
            voicePeers = participants.Count(participant => !participant.IsSelf && participant.IsInAudio);
            // An active channel alone does not establish local audio or the transmit route.
            var transmitRoutes = service.TransmittingChannels;
            if (self?.IsInAudio != true || transmitRoutes.Count != 1 || transmitRoutes[0] != target)
            {
                SetTransmission(false);
                Status = "Đang mở đường âm thanh của kênh…";
                if (audioWaitUntil == 0f) audioWaitUntil = now + 6f;
                else if (now >= audioWaitUntil) Switch(target);
                return;
            }
            audioWaitUntil = 0f;

            var (body, view) = playing ? FindPose(room.map) : (null, null);
            bool inWorld = body != null && view != null;
            if (playing && view != null)
            {
                Vector3 mouth = body != null ? body.position + Vector3.up * 1.5f : view.position;
                if (body != null && body.TryGetComponent<CharacterController>(out var controller))
                    mouth.y = controller.bounds.max.y - .12f;
                service.Set3DPosition(mouth, view.position, view.forward, view.up, target);
            }

            bool shouldTransmit = wantsMic && (!playing || inWorld);
            SetTransmission(shouldTransmit);
            SampleMicrophone(self, now);
            Status = Transmitting ? "Mic đang mở." :
                wantsMic && playing && !inWorld ? "Đã kết nối thoại, đang chờ nhân vật." :
                shouldTransmit ? "Đã kết nối thoại, đang mở mic…" :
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
            float sample = rawEnergy > 0f
                ? Mathf.Lerp(.20f, 1f, Mathf.Sqrt(Mathf.Clamp01(rawEnergy / FullNoiseEnergy)))
                : .55f;
            // A quiet tail must not overwrite a louder syllable before the next round sync.
            if (now >= speechUntil || sample >= speechNoise)
            {
                speechNoise = sample;
                speechUntil = now + SpeechHold;
            }

            if (!showMeter || now >= measureUntil) return;
            measuredSamples++;
            measuredSum += sample;
            measuredPeak = Mathf.Max(measuredPeak, sample);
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
            voicePeers = 0;
            audioWaitUntil = 0f;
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
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                    if (!voice.IsAudioEchoCancellationEnabled) voice.EnableAcousticEchoCancellation();
#endif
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

        private async void SelectNextDevice(bool microphone)
        {
            if (!initialized || working || changingDevice || RoomFlow.State?.phase != "waiting") return;
            var service = VivoxService.Instance;
            changingDevice = true;
            deviceStatus = null;
            try
            {
                if (microphone)
                {
                    var devices = service.AvailableInputDevices;
                    if (devices.Count == 0)
                    {
                        deviceStatus = "Vivox chưa thấy mic nào.";
                        return;
                    }
                    int index = 0;
                    for (int i = 0; i < devices.Count; i++)
                        if (devices[i].DeviceID == service.ActiveInputDevice?.DeviceID)
                        {
                            index = (i + 1) % devices.Count;
                            break;
                        }
                    await service.SetActiveInputDeviceAsync(devices[index]);
                }
                else
                {
                    var devices = service.AvailableOutputDevices;
                    if (devices.Count == 0)
                    {
                        deviceStatus = "Vivox chưa thấy loa hoặc tai nghe.";
                        return;
                    }
                    int index = 0;
                    for (int i = 0; i < devices.Count; i++)
                        if (devices[i].DeviceID == service.ActiveOutputDevice?.DeviceID)
                        {
                            index = (i + 1) % devices.Count;
                            break;
                        }
                    await service.SetActiveOutputDeviceAsync(devices[index]);
                }
            }
            catch (Exception error)
            {
                deviceStatus = "Đổi thiết bị thoại thất bại.";
                Debug.LogWarning($"[Vivox] Đổi thiết bị: {error.GetType().Name} - {error.Message}", this);
            }
            finally { changingDevice = false; }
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
            GUILayout.BeginArea(new Rect(12, 12, Mathf.Min(Screen.width - 24, 580), 208), GUI.skin.box);
#if PRESSURE_PUMP_VIVOX
            var room = RoomFlow.State;
            GUILayout.Label($"{Status}  |  F4 để đóng");
            if (initialized)
            {
                var service = VivoxService.Instance;
                string mic = service.AvailableInputDevices.Count == 0
                    ? "chưa thấy" : service.ActiveInputDevice?.DeviceName ?? "chưa thấy";
                string output = service.AvailableOutputDevices.Count == 0
                    ? "chưa thấy" : service.ActiveOutputDevice?.DeviceName ?? "chưa thấy";
                GUILayout.Label($"Mic: {mic}  |  Loa/tai nghe: {output}");
                GUILayout.Label($"Đồng đội đã kết nối âm thanh: {voicePeers}");
                if (room?.phase == "waiting")
                {
                    bool enabled = GUI.enabled;
                    GUI.enabled = enabled && !working && !changingDevice;
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Đổi mic")) SelectNextDevice(true);
                    if (GUILayout.Button("Đổi loa/tai nghe")) SelectNextDevice(false);
                    GUILayout.EndHorizontal();
                    GUI.enabled = enabled;
                }
                if (!string.IsNullOrEmpty(deviceStatus)) GUILayout.Label(deviceStatus);
            }
            GUILayout.Label($"Mic {rawEnergy:0.000}  |  Noise {SpeechNoise:0.00}  |  {(hasSpeech ? "Có tiếng nói" : "Chưa có tiếng nói")}");
            if (Time.unscaledTime < measureUntil)
                GUILayout.Label("Đang đo 5 giây. Hãy nói với âm lượng bình thường.");
            else if (measuredSamples > 0)
                GUILayout.Label($"Noise khi nói  |  Trung bình {measuredSum / measuredSamples:0.00}  |  Đỉnh {measuredPeak:0.00}");
            else
                GUILayout.Label("Chưa nhận được tiếng nói. Kiểm tra đầu vào hoặc trạng thái kết nối.");

            if (room?.phase == "playing" && room.map is ("Map001" or "Map002"))
            {
                float threshold = room.map == "Map001" ? Map001VoiceThreshold : Map002VoiceThreshold;
                var reported = room.impacts?.LastOrDefault(impact =>
                    impact != null && impact.kind == "voice_noise" && RoomFlow.IsMe(impact.player));
                string serverNoise = reported == null ? "chưa thấy mẫu" : $"{reported.noise:0.00}";
                GUILayout.Label($"Ngưỡng quái {threshold:0.00}  |  Noise gần nhất từ AuthServer: {serverNoise}");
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

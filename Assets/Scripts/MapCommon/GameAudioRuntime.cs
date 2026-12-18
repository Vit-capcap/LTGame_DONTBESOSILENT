using System;
using System.Collections.Generic;
using System.IO;
using PressurePump.Navigation;
using PressurePump.Rooms;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PressurePump.Player
{
    internal sealed class GameAudioRuntime : MonoBehaviour
    {
        internal const float PlayerHearingRange = 50f;
        private const float MonsterRoarRange = 200f;
        private const float MonsterStepRange = 60f;
        private const float Map002RoarRange = 120f;
        private const float Map002RoarMainRange = 100f;
        private const float Map002RoarAtMainRange = .1f;
        private const float Map002StepRange = 80f;

        private sealed class RepeatingCue
        {
            private readonly AudioSource source;
            private GameAudioCharaters.Cue cue;
            private AudioClip clip;
            private double next;

            internal RepeatingCue(AudioSource source) => this.source = source;

            internal void Update(GameAudioCharaters.Cue value, Vector3 position, float restartEvery = 0f, bool loop = false, float volumeScale = 1f)
            {
                source.transform.position = position;
                var nextClip = value?.audio;
                if (!ReferenceEquals(value, cue) || nextClip != clip)
                {
                    source.Stop();
                    cue = value;
                    clip = nextClip;
                    next = 0;
                }
                if (clip == null) return;
                float gain = Mathf.Clamp01(cue.gain);
                source.volume = gain * volumeScale;
                if (gain <= 0f)
                {
                    source.Stop();
                    return;
                }

                double now = AudioSettings.dspTime;
                if (now < next || (source.isPlaying && restartEvery <= 0f)) return;
                source.clip = clip;
                source.loop = loop;
                if (source.isPlaying) source.Stop();
                source.Play();
                float interval = cue.IntervalSeconds;
                next = restartEvery > 0f ? now + restartEvery :
                    interval < 0f ? double.PositiveInfinity : now + Mathf.Max(clip.length, interval);
            }

            internal void Stop() => Update(null, default);
        }

        private sealed class MonsterVoices
        {
            internal RepeatingCue roar;
            internal RepeatingCue steps;
            internal int frame;
        }

        private static GameAudioRuntime instance;
        private readonly List<AudioSource> effects = new List<AudioSource>();
        private readonly Dictionary<(GameAudioCharaters.Cue cue, int emitter), double> nextEffect =
            new Dictionary<(GameAudioCharaters.Cue, int), double>();
        private readonly Dictionary<int, MonsterVoices> monsters = new Dictionary<int, MonsterVoices>();
        private readonly HashSet<string> dead = new HashSet<string>(StringComparer.Ordinal);
        private GameAudioCharaters settings;
        private Scene? activeScene;
        private AudioListener fallbackListener;
        private Camera listenerCamera;
        private AudioListener activeListener;
        private float nextListenerScan;
        private const double Map003MusicRestartSeconds = 20d;
        private AudioSource background;
        private double nextMusicRestart;
        private RepeatingCue alarm;
        private bool resultScene;
        private bool menuMusicScene;
        private bool soloResult;
        private bool? won;
        private string map, round;
        private int seed, stationMask;
        private bool pumpWasOn, exitOpen;
        private Vector3 exitAt;
        private bool fromSnapshot;
        private bool wasHost;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartAudio()
        {
            if (instance != null) return;
            var asset = GameAudioCatalogLink.Load();
            if (asset == null)
            {
                Debug.LogWarning($"Âm thanh game chưa khởi động: chưa tải được {GameAudioCatalogLink.SourcePath}. Chạy lệnh Kiểm tra và gán lại clip thiếu trong Editor.");
                return;
            }
            var root = new GameObject("Âm thanh game dùng chung");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<GameAudioRuntime>();
            instance.settings = asset;
            instance.background = instance.CreateSource("Nhạc nền và kết quả", false);
            var exitSource = instance.CreateSource("Còi cửa thoát", true, 2000f);
            exitSource.rolloffMode = AudioRolloffMode.Custom;
            exitSource.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(.018f, .48f), new Keyframe(.12f, .24f),
                new Keyframe(1f, .12f)));
            instance.alarm = new RepeatingCue(exitSource);
            SceneManager.activeSceneChanged += instance.SceneChanged;
            instance.SceneChanged(default, SceneManager.GetActiveScene());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ActivateInitialScene()
        {
            if (instance != null) instance.SceneChanged(default, SceneManager.GetActiveScene());
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            if (instance == this) instance = null;
        }

        private static bool Matches(Scene scene, GameScene key, string alias = null)
        {
            string configured = SceneNavigation.SceneName(key);
            string configuredName = string.IsNullOrEmpty(configured) ? null : Path.GetFileNameWithoutExtension(configured.Replace('\\', '/'));
            return string.Equals(scene.name, configuredName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(scene.name, key.ToString(), StringComparison.OrdinalIgnoreCase)
                || (alias != null && string.Equals(scene.name, alias, StringComparison.OrdinalIgnoreCase));
        }

        private GameAudioCharaters.Cue ambient;

        private void SceneChanged(Scene previous, Scene next)
        {
            if (settings == null || (activeScene is Scene current && current == next)) return;
            activeScene = next;
            var scene = SceneKind(next);
            bool wasResult = resultScene;
            resultScene = scene == GameScene.Result;
            soloResult = false;
            menuMusicScene = scene is GameScene.Auth or GameScene.MainHub or GameScene.Lobby;
            ambient = scene switch
            {
                GameScene.Auth or GameScene.MainHub or GameScene.Lobby => settings.audioGame,
                GameScene.Map001 => settings.audioMap001,
                GameScene.Map002 => settings.audioMap002,
                GameScene.Map003 => settings.audioMap003,
                _ => null
            };
            if (!menuMusicScene) StopLegacyMenuSources();

            ResetRoundSounds();
            map = null;
            won = resultScene && !wasResult && RoomFlow.State?.phase == "result" ? RoomFlow.State.won : (bool?)null;
            nextListenerScan = 0f;
            listenerCamera = null;
            activeListener = null;
            if (fallbackListener != null) fallbackListener.enabled = false;
            if (scene is GameScene.Map001 or GameScene.Map002 or GameScene.Map003 &&
                (ambient?.audio == null || ambient.audio == settings.audioGame?.audio))
                Debug.LogWarning($"Âm thanh game: gán clip riêng cho {next.name} trong GameAudioCharaters.", settings);
            RefreshBackground();
        }

        private static GameScene? SceneKind(Scene scene)
        {
            // Published scene names take priority over compatibility aliases in the navigation asset.
            if (Enum.TryParse(scene.name, true, out GameScene builtIn) && Enum.IsDefined(typeof(GameScene), builtIn))
                return builtIn;
            if (Matches(scene, GameScene.Map001)) return GameScene.Map001;
            if (Matches(scene, GameScene.Map002)) return GameScene.Map002;
            if (Matches(scene, GameScene.Map003)) return GameScene.Map003;
            if (Matches(scene, GameScene.Result)) return GameScene.Result;
            if (Matches(scene, GameScene.Auth)) return GameScene.Auth;
            if (Matches(scene, GameScene.MainHub, "Main Hub")) return GameScene.MainHub;
            if (Matches(scene, GameScene.Lobby, "Loddy")) return GameScene.Lobby;
            return null;
        }

        private void StopLegacyMenuSources()
        {
            var menuClip = settings.audioGame?.audio;
            if (menuClip == null) return;
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
            {
                if (source == background || source.clip != menuClip) continue;
                // A reused prefab or an old persistent object must not keep playing the menu track.
                source.Stop();
                source.playOnAwake = false;
            }
        }

        private void RefreshBackground()
        {
            bool playingResult = resultScene || soloResult;
            var cue = playingResult
                ? won.HasValue ? (won.Value ? settings.audioResultVictory : settings.audioResultDefeat) : null
                : ambient;
            var clip = cue?.audio;
            float gain = cue != null ? Mathf.Clamp01(cue.gain) : 0f;
            if (gain <= 0f || (!menuMusicScene && clip == settings.audioGame?.audio)) clip = null;
            bool restartMap003 = !playingResult && ReferenceEquals(cue, settings.audioMap003);
            bool loop = !playingResult && !restartMap003;
            double now = AudioSettings.dspTime;
            background.volume = gain;
            bool changed = background.clip != clip || background.loop != loop;
            if (!changed && (clip == null || !restartMap003 || now < nextMusicRestart)) return;

            background.Stop();
            background.clip = clip;
            background.loop = loop;
            nextMusicRestart = now + Map003MusicRestartSeconds;
            if (clip != null) background.Play();
        }

        private void Update()
        {
            if (settings == null) return;
            RefreshListener();
            if (resultScene && !won.HasValue && RoomFlow.State?.phase == "result") won = RoomFlow.State.won;
            RefreshBackground();
            alarm.Update(exitOpen ? settings.audioExit : null, exitAt, loop: true);

            foreach (var voice in monsters.Values)
                if (Time.frameCount - voice.frame > 1)
                {
                    voice.roar.Stop();
                    voice.steps.Stop();
                }
        }

        private void RefreshListener()
        {
            if (activeScene is not Scene scene || !scene.isLoaded ||
                (!resultScene && ambient == null && monsters.Count == 0))
                return;

            var main = Camera.main;
            if (main != null && main.TryGetComponent<AudioListener>(out var mainListener) && mainListener.isActiveAndEnabled)
            {
                if (fallbackListener != null) fallbackListener.enabled = false;
                activeListener = mainListener;
                listenerCamera = null;
                return;
            }

            if (Time.unscaledTime >= nextListenerScan || activeListener == null || !activeListener.isActiveAndEnabled)
            {
                nextListenerScan = Time.unscaledTime + .25f;
                foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude))
                {
                    if (listener != fallbackListener && listener.isActiveAndEnabled)
                    {
                        if (fallbackListener != null) fallbackListener.enabled = false;
                        activeListener = listener;
                        listenerCamera = null;
                        return;
                    }
                }

                if (fallbackListener == null)
                {
                    var anchor = new GameObject("Audio Listener dự phòng");
                    anchor.transform.SetParent(transform, false);
                    anchor.SetActive(false);
                    fallbackListener = anchor.AddComponent<AudioListener>();
                    fallbackListener.enabled = false;
                    anchor.SetActive(true);
                }
                listenerCamera = main;
                if (listenerCamera == null)
                    foreach (var camera in Camera.allCameras)
                    {
                        if (camera.gameObject.scene != scene || !camera.isActiveAndEnabled) continue;
                        listenerCamera = camera;
                        break;
                    }
                MoveFallbackListener();
                fallbackListener.enabled = true;
                activeListener = fallbackListener;
            }

            if (fallbackListener != null && fallbackListener.enabled) MoveFallbackListener();
        }

        private void MoveFallbackListener()
        {
            if (listenerCamera == null) return;
            var cameraTransform = listenerCamera.transform;
            fallbackListener.transform.SetPositionAndRotation(cameraTransform.position, cameraTransform.rotation);
        }

        private void ResetRoundSounds()
        {
            foreach (var voice in monsters.Values)
            {
                voice.roar.Stop();
                voice.steps.Stop();
            }
            foreach (var source in effects) source.Stop();
            nextEffect.Clear();
            dead.Clear();
            exitOpen = false;
            alarm.Stop();
            fromSnapshot = false;
        }

        internal static float StepInterval(string action, float fallback)
        {
            var cue = instance?.settings?.Action(action);
            float interval = cue?.IntervalSeconds ?? -1f;
            return cue?.audio != null && interval > 0f ? interval : fallback;
        }

        // Keep callers from the previous audio patches compatible.
        internal static bool PlayAction(string kind, Vector3 at, float scale, int emitter) =>
            PlayAction(kind, at, emitter);

        internal static bool PlayAction(string kind, Vector3 at, int emitter)
        {
            var audio = instance;
            var cue = audio?.settings?.Action(kind);
            if (audio == null || audio.settings == null) return false;
            if (cue != null) audio.Play(cue, at, emitter);
            return true;
        }

        private void Play(GameAudioCharaters.Cue cue, Vector3 at, int emitter, float range = PlayerHearingRange)
        {
            if (cue?.audio == null || cue.gain <= 0f) return;
            var key = (cue, emitter);
            double now = AudioSettings.dspTime;
            if (nextEffect.TryGetValue(key, out double available) && now < available) return;
            float interval = cue.IntervalSeconds;
            if (!PlayClip(cue.audio, at, cue.gain, range, interval)) return;
            nextEffect[key] = now + (interval > 0f ? interval : cue.audio.length);
        }

        internal static bool PlayExplicitPlayerClip(AudioClip clip, Vector3 at, float gain)
        {
            if (instance == null || clip == null) return false;
            if (gain > 0f) instance.PlayClip(clip, at, gain, PlayerHearingRange);
            return true;
        }

        private bool PlayClip(AudioClip clip, Vector3 at, float gain, float range, float duration = -1f)
        {
            var source = effects.Find(candidate => !candidate.isPlaying);
            if (source == null)
            {
                if (effects.Count >= 32) return false;
                source = CreateSource("Hiệu ứng 3D", true);
                effects.Add(source);
            }
            source.transform.position = at;
            source.clip = clip;
            source.volume = Mathf.Clamp01(gain);
            source.maxDistance = range;
            source.Play();
            if (duration > 0f && duration < clip.length)
                source.SetScheduledEndTime(AudioSettings.dspTime + duration);
            return true;
        }

        private AudioSource CreateSource(string label, bool spatial, float range = PlayerHearingRange)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.volume = 1f;
            source.spatialBlend = spatial ? 1f : 0f;
            source.dopplerLevel = 0f;
            source.minDistance = 1.5f;
            source.maxDistance = range;
            source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }

        internal static void ObserveRound(RoomState state, bool map003, bool solo = false)
        {
            var audio = instance;
            if (audio == null || state == null) return;
            audio.ReadRound(state, map003);
            if (solo && state.phase == "result") ShowSoloResult(state.won);
        }

        private void ReadRound(RoomState state, bool map003)
        {
            bool playing = state.phase == "playing" && state.planReady;
            if (!fromSnapshot || map != state.map || round != state.round || seed != state.seed)
            {
                ResetRoundSounds();
                soloResult = false;
                fromSnapshot = true;
                map = state.map;
                round = state.round;
                seed = state.seed;
                stationMask = state.machineMask;
                pumpWasOn = state.pump;
                exitOpen = playing && state.door;
                if (state.exit != null) exitAt = RoomFlow.Vec(state.exit);
                foreach (var member in state.players ?? Array.Empty<RoomMember>())
                    if (member?.dead == true && member.id != null) dead.Add(member.id);
                return;
            }

            if (state.exit != null) exitAt = RoomFlow.Vec(state.exit);
            exitOpen = playing && state.door;
            if (playing && map003 && state.pump && !pumpWasOn && state.switchPoint != null)
                Key(RoomFlow.Vec(state.switchPoint));

            if (playing && !map003 && state.machines != null)
            {
                int installed = state.machineMask & ~stationMask;
                for (int index = 0; index < Mathf.Min(3, state.machines.Length); index++)
                    if ((installed & (1 << index)) != 0 && state.machines[index] != null)
                        Play(settings.audioKey, RoomFlow.Vec(state.machines[index]), index + 1);
            }
            stationMask = state.machineMask;
            pumpWasOn = state.pump;

            if (state.phase is "playing" or "result")
                foreach (var member in state.players ?? Array.Empty<RoomMember>())
                    if (member?.dead == true && member.id != null && member.p != null && dead.Add(member.id))
                        Play(settings.audioPlayerDeath, RoomFlow.Vec(member.p), member.id.GetHashCode());
        }

        internal static void Key(Vector3 at)
        {
            var audio = instance;
            if (audio?.settings != null) audio.Play(audio.settings.audioKey, at, 0);
        }

        internal static void ShowSoloResult(bool victory)
        {
            var audio = instance;
            if (audio == null || audio.soloResult) return;
            audio.soloResult = true;
            audio.won = victory;
            audio.exitOpen = false;
        }

        internal static void SoloExit(Vector3 at)
        {
            var audio = instance;
            if (audio == null) return;
            audio.exitAt = at;
            audio.exitOpen = true;
        }

        internal static void Monster(int mapNumber, int actor, Vector3 at, bool detected, bool running, bool host, bool walking = false)
        {
            var audio = instance;
            if (audio?.settings == null || (mapNumber != 1 && mapNumber != 2)) return;
            audio.UpdateMonster(mapNumber, actor, at, detected, running, host, walking);
        }

        private void UpdateMonster(int mapNumber, int actor, Vector3 at, bool detected, bool running, bool host, bool walking)
        {
            if (host != wasHost)
            {
                foreach (var active in monsters.Values)
                {
                    active.roar.Stop();
                    active.steps.Stop();
                }
                wasHost = host;
            }
            bool map002 = mapNumber == 2;
            if (!monsters.TryGetValue(actor, out var voice))
            {
                var roar = CreateSource("Quái gào", true, map002 ? Map002RoarRange : MonsterRoarRange);
                var steps = CreateSource("Bước chân quái", true, map002 ? Map002StepRange : MonsterStepRange);
                if (map002)
                {
                    UseManualAttenuation(roar);
                    UseManualAttenuation(steps);
                }
                voice = new MonsterVoices { roar = new RepeatingCue(roar), steps = new RepeatingCue(steps) };
                monsters.Add(actor, voice);
            }
            voice.frame = Time.frameCount;
            float distance = activeListener != null && activeListener.isActiveAndEnabled
                ? Vector3.Distance(activeListener.transform.position, at) : float.PositiveInfinity;
            voice.roar.Update(detected ? (mapNumber == 1 ? settings.audioMonster001 : settings.audioMonster002) : null,
                at, restartEvery: 6f, volumeScale: map002 ? Map002RoarGain(distance) : 1f);
            var footsteps = running ? (mapNumber == 1 ? settings.audioMonster001Run : settings.audioMonster002Run)
                : walking ? (mapNumber == 1 ? settings.audioMonster001Walk : settings.audioMonster002Walk) : null;
            voice.steps.Update(footsteps, at, footsteps == null ? 0f : Mathf.Max(.08f, footsteps.IntervalSeconds),
                volumeScale: map002 ? 1f - Mathf.Clamp01(distance / Map002StepRange) : 1f);
        }

        private static void UseManualAttenuation(AudioSource source)
        {
            source.rolloffMode = AudioRolloffMode.Custom;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
        }

        private static float Map002RoarGain(float distance)
        {
            if (distance <= Map002RoarMainRange)
                return Mathf.Lerp(1f, Map002RoarAtMainRange, distance / Map002RoarMainRange);

            float t = Mathf.InverseLerp(Map002RoarMainRange, Map002RoarRange, distance);
            return Mathf.Lerp(Map002RoarAtMainRange, 0f, t);
        }
    }
}

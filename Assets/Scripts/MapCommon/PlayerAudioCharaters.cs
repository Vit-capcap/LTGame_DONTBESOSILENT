using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PressurePump.Player
{
    [CreateAssetMenu(menuName = "Pressure Pump/Người chơi/Âm thanh và độ ồn")]
    public sealed class PlayerAudioCharaters : ScriptableObject
    {
        [Serializable]
        public sealed class Cue
        {
            public string action;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume;
            [Range(0f, 1.5f)] public float noise;
            [Min(.08f)] public float interval;

            public Cue(string action, float volume, float noise, float interval = .35f)
            {
                this.action = action;
                this.volume = volume;
                this.noise = noise;
                this.interval = interval;
            }

            internal AudioClip ChooseClip()
            {
                if (clips == null || clips.Length == 0) return null;
                int start = UnityEngine.Random.Range(0, clips.Length);
                for (int i = 0; i < clips.Length; i++)
                {
                    var clip = clips[(start + i) % clips.Length];
                    if (clip != null) return clip;
                }
                return null;
            }
        }

        private static PlayerAudioCharaters current, map003Audio;
        private static Scene? map003Scene;
        private static bool InMap003 => map003Scene is Scene scene && scene == SceneManager.GetActiveScene();

        internal static PlayerAudioCharaters Current => InMap003 && map003Audio != null
            ? map003Audio : current != null ? current : current = Load();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            current = null;
            map003Audio = null;
            map003Scene = null;
        }

        internal static void BindMap003(Scene scene, PlayerAudioCharaters settings)
        {
            map003Scene = scene;
            map003Audio = settings;
        }

        internal static void UnbindMap003(Scene scene)
        {
            if (map003Scene is not Scene boundScene || boundScene != scene) return;
            map003Scene = null;
            map003Audio = null;
        }

        private static PlayerAudioCharaters Load()
        {
#if UNITY_EDITOR
            var source = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerAudioCharaters>("Assets/Characters/PlayerAudioCharaters.asset");
            if (source != null) return source;
#endif
            var asset = Resources.Load<PlayerAudioCharaters>(nameof(PlayerAudioCharaters));
            return asset != null ? asset : CreateInstance<PlayerAudioCharaters>();
        }

        [Tooltip("Volume là âm lượng nghe được. Noise là mức phát tiếng mà hệ thống quái có thể nhận.")]
        public Cue[] actions =
        {
            new Cue("idle", 0, 0), new Cue("walk", .48f, .30f, .47f), new Cue("run", .67f, .94f, .25f),
            new Cue("backward", .48f, .28f, .48f), new Cue("crawl", .35f, .12f, .60f),
            new Cue("crouch_walk", .38f, .16f, .55f),
            new Cue("water_walk", .60f, .85f, .40f), new Cue("water_run", .73f, 1.13f, .25f),
            new Cue("water_crawl", .50f, .60f, .55f), new Cue("water_jump", .64f, .98f),
            new Cue("water_land", .82f, 1.18f), new Cue("water_enter", .69f, .90f, .38f),
            new Cue("jump_start", .55f, .46f), new Cue("jump_air", 0, 0), new Cue("jump_land", .64f, .63f),
            new Cue("crouch", .40f, .10f), new Cue("sit", .42f, .13f), new Cue("prone_idle", .40f, .12f),
            new Cue("stand_up", .44f, .15f), new Cue("pick_up", .44f, .12f), new Cue("hold", .40f, .10f),
            new Cue("drop", .48f, .45f), new Cue("throw", .72f, 1.05f), new Cue("strike", .82f, 1.25f),
            new Cue("flashlight", .38f, .10f), new Cue("phone", .40f, .08f), new Cue("interact", .48f, .21f),
            new Cue("hurt", .57f, .64f), new Cue("down", .65f, .76f), new Cue("get_up", .50f, .23f),
            new Cue("death", .65f, .65f), new Cue("assist", .48f, .19f)
        };

        private Dictionary<string, Cue> byAction;

        private void OnValidate() => byAction = null;

        private static readonly Cue WaterEntryCue = new Cue("water_enter", .69f, .90f, .38f);

        internal Cue Find(string action)
        {
            if (string.IsNullOrEmpty(action)) return null;
            if (byAction == null)
            {
                byAction = new Dictionary<string, Cue>(StringComparer.Ordinal);
                foreach (var cue in actions ?? Array.Empty<Cue>())
                    if (cue != null && !string.IsNullOrWhiteSpace(cue.action))
                        byAction[cue.action.Trim()] = cue;
            }
            return byAction.TryGetValue(action, out var result) ? result : action == "water_enter" ? WaterEntryCue : null;
        }

        internal float Noise(string action, float fallback = 0f) =>
            Mathf.Clamp(Find(action)?.noise ?? fallback, 0f, 1.5f);

        internal void Play(string action, Vector3 at, AudioClip fallback = null, float fallbackVolume = .65f, int emitter = 0)
        {
            if (GameAudioRuntime.PlayAction(action, at, emitter)) return;
            var cue = Find(action);
            var clip = cue?.ChooseClip() ?? fallback;
            if (clip == null) return;
            float gain = Mathf.Clamp01(cue?.volume ?? fallbackVolume);
            if (gain <= 0f || GameAudioRuntime.PlayExplicitPlayerClip(clip, at, gain)) return;

            var emitterObject = new GameObject("Âm thanh hành động");
            emitterObject.transform.position = at;
            var source = emitterObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.minDistance = 1.5f;
            source.maxDistance = GameAudioRuntime.PlayerHearingRange;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.clip = clip;
            source.volume = gain;
            source.Play();
            Destroy(emitterObject, clip.length + .1f);
        }
    }
}

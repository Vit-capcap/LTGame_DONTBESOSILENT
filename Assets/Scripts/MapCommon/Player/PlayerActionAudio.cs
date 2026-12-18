using System.Collections.Generic;
using UnityEngine;

namespace PressurePump.Player
{
    [DisallowMultipleComponent]
    public abstract class PlayerActionAudio : MonoBehaviour
    {
        public const float FlightDuration = .4f;
        private const int MaxSources = 16;

        // Giữ khoảng nghe 3D đã lưu trong scene.
        [SerializeField, HideInInspector] private float minDistance = 1.5f;
        protected virtual float AudibleDistance => GameAudioRuntime.PlayerHearingRange;
        protected virtual bool UseVolumeScale => true;

        private readonly List<AudioSource> sources = new List<AudioSource>(MaxSources);

        internal PlayerAudioCharaters.Cue Get(string kind) => PlayerAudioCharaters.Current.Find(kind);

        internal void Play(string kind, Vector3 at, float scale = 1f, int emitter = 0)
        {
            if (!UseVolumeScale) scale = 1f;
            if (GameAudioRuntime.PlayAction(kind, at, scale, emitter)) return;
            var cue = Get(kind);
            if (cue == null || cue.volume <= 0f || scale <= 0f) return;

            var clip = cue.ChooseClip();
            if (clip == null) return;

            sources.RemoveAll(candidate => candidate == null);
            var source = sources.Find(candidate => !candidate.isPlaying);
            if (source == null)
            {
                if (sources.Count >= MaxSources) return;
                var child = new GameObject("Tiếng động người chơi");
                child.transform.SetParent(transform, false);
                source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.dopplerLevel = 0f;
                sources.Add(source);
            }

            source.transform.position = at;
            source.minDistance = Mathf.Max(.1f, minDistance);
            source.maxDistance = Mathf.Max(source.minDistance + .1f, AudibleDistance);
            source.rolloffMode = AudioRolloffMode.Linear;
            source.PlayOneShot(clip, Mathf.Clamp01(cue.volume * scale));
        }
    }
}

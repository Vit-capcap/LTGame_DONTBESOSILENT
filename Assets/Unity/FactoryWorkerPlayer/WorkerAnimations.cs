using System;
using System.Linq;
using UnityEngine;

namespace PressurePump.Player
{
    [DisallowMultipleComponent]
    public sealed class WorkerAnimations : MonoBehaviour
    {
        [Serializable]
        public sealed class Motion
        {
            public string id;
            public AnimationClip clip;
        }

        [SerializeField] private Animator animator;
        [SerializeField] private Transform modelPivot;
        [SerializeField] private Motion[] motions;
        [SerializeField, Min(0)] private float blendSeconds = .12f;
        private AnimationPlayer player;
        private string characterId;

        public Motion[] Clips => motions ?? Array.Empty<Motion>();
        public AnimationPlayer Driver => player;

        public void Configure(Animator target, Transform pivot, Motion[] clips)
        {
            animator = target;
            modelPivot = pivot;
            motions = clips;
            if (isActiveAndEnabled) Bind();
        }

        public void SetCharacter(string id)
        {
            if (characterId == id) return;
            characterId = id;
            if (isActiveAndEnabled) Bind();
        }

        private void OnEnable() => Bind();

        private void Bind()
        {
            player = AnimationPlayer.Attach(gameObject, animator, modelPivot, Clips.Where(clip => clip != null)
                .Select(clip => new AnimationPlayer.ClipBinding { action = clip.id, clip = clip.clip }).ToArray(), blendSeconds, characterId);
            player.enabled = true;
        }

        private void OnDisable()
        {
            if (player != null) player.enabled = false;
        }

        public float Length(string id) => player != null ? player.Length(id) : 0f;

        public bool Play(string id, bool loop, float speed = 1f, bool restart = false)
        {
            if (player == null || !player.isActiveAndEnabled) return false;
            player.Drive(id, loop, speed, restart);
            return true;
        }

        public void Crawl(bool moving) => Play(moving ? "crawl" : "prone_idle", true);
    }
}

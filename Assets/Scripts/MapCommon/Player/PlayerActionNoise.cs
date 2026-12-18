using UnityEngine;

namespace PressurePump.Player
{
    internal sealed class PlayerActionNoise : MonoBehaviour
    {
        private float expires;
        private float strength;
        private float nextStep;
        private string previous;
        private bool previouslyWet;
        internal float Noise => Time.time < expires ? strength : 0f;
        internal Vector3 Position { get; private set; }

        internal static PlayerActionNoise For(Transform actor) =>
            actor.GetComponent<PlayerActionNoise>() ?? actor.gameObject.AddComponent<PlayerActionNoise>();

        internal void Emit(string action, Vector3 position, bool play = true)
        {
            var audio = PlayerAudioCharaters.Current;
            // The confirmed pickup impact handles audio on local and remote clients.
            if (play && action != "pick_up") audio.Play(action, position, emitter: GetEntityId().GetHashCode());
            float noise = audio.Noise(action);
            if (noise <= 0f || Noise > noise) return;
            strength = noise;
            Position = position;
            expires = Time.time + .85f;
        }

        internal void SampleMovement(string motion, bool wet, Vector3 position)
        {
            if (motion == "jump_air" && previous != motion) Emit(wet ? "water_jump" : "jump_start", position);
            else if (previous == "jump_air" && motion != previous) Emit(wet ? "water_land" : "jump_land", position);
            else if (wet && !previouslyWet && previous != null &&
                (motion is "walk" or "run" or "backward" or "crawl" or "crouch_walk"))
            {
                Emit("water_enter", position);
                nextStep = Time.time + .32f;
            }
            else if ((motion is "walk" or "run" or "backward" or "crawl" or "crouch_walk") && Time.time >= nextStep)
            {
                string cue = wet ? motion switch
                {
                    "run" => "water_run",
                    "crawl" or "crouch_walk" => "water_crawl",
                    _ => "water_walk"
                } : motion;
                Emit(cue, position);
                float fallback = PlayerAudioCharaters.Current.Find(cue)?.interval ?? .35f;
                nextStep = Time.time + Mathf.Max(.08f, GameAudioRuntime.StepInterval(cue, fallback));
            }

            previous = motion;
            previouslyWet = wet;
        }
    }
}

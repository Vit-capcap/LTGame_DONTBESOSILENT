using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace PressurePump.Player
{
    [CreateAssetMenu(menuName = "Pressure Pump/Âm thanh game dùng chung")]
    public sealed class GameAudioCharaters : ScriptableObject
    {
        [Serializable]
        public sealed class Cue
        {
            public AudioClip audio;
            [Range(0f, 1f), InspectorName("Âm lượng")]
            public float gain = 1f;
            [Min(-1f), Tooltip("Số giây giữa lúc bắt đầu hai lần phát. -1 chỉ phát khi có sự kiện. 0 cho phép phát tiếp khi clip kết thúc.")]
            public float interval = -1f;

            [SerializeField, HideInInspector, FormerlySerializedAs("replayDelay")]
            private float legacyReplayDelay = -2f;

            internal float IntervalSeconds => legacyReplayDelay >= -1f && audio != null
                ? ConvertReplayDelay(legacyReplayDelay, audio.length)
                : interval;

            public static float ConvertReplayDelay(float delay, float duration)
            {
                return delay < 0f ? -1f : delay == 0f ? 0f : duration + delay;
            }
        }

        [Header("Nhạc nền và kết quả")]
        public Cue audioGame = new Cue { interval = 0f };
        public Cue audioMap001 = new Cue { interval = 0f };
        public Cue audioMap002 = new Cue { interval = 0f };
        public Cue audioMap003 = new Cue { interval = 20f };
        public Cue audioResultDefeat = new Cue();
        public Cue audioResultVictory = new Cue();

        [Header("Quái vật")]
        public Cue audioMonster001 = new Cue { interval = 2f, gain = .84f };
        public Cue audioMonster002 = new Cue { interval = 2f, gain = .94f };
        public Cue audioMonster001Walk = new Cue { interval = .64f, gain = .45f };
        public Cue audioMonster002Walk = new Cue { interval = .57f, gain = .51f };
        public Cue audioMonster001Run = new Cue { interval = .38f, gain = .71f };
        public Cue audioMonster002Run = new Cue { interval = .34f, gain = .76f };

        [Header("Người chơi")]
        public Cue audioPlayerBack = new Cue { interval = .46f, gain = .43f };
        public Cue audioPlayerRun = new Cue { interval = .28f, gain = .67f };
        public Cue audioPlayerRunWater = new Cue { interval = .36f, gain = .72f };
        public Cue audioPlayerWalk = new Cue { interval = .48f, gain = .48f };
        public Cue audioPlayerWalkWater = new Cue { interval = .44f, gain = .56f };
        public Cue audioPlayerDeath = new Cue { gain = .74f };
        public Cue audioPlayerJump = new Cue { gain = .50f };
        public Cue audioPlayerWaterJump = new Cue { gain = .62f };
        public Cue audioPlayerWaterEnter = new Cue { gain = .69f };
        public Cue audioPlayerWaterLand = new Cue { gain = .81f };
        public Cue audioPlayerLand = new Cue { gain = .63f };
        public Cue audioPlayerPutDown = new Cue { gain = .39f };

        [Header("Trạm khóa, cửa thoát và vật phẩm")]
        public Cue audioKey = new Cue { gain = .65f };
        public Cue audioExit = new Cue { interval = 0f, gain = .75f };
        public Cue audioItemDrop = new Cue { gain = .58f };

        internal Cue Action(string kind) => kind switch
        {
            "backward" => audioPlayerBack,
            "run" => audioPlayerRun,
            "water_run" => audioPlayerRunWater,
            "walk" or "crawl" or "crouch_walk" => audioPlayerWalk,
            "water_walk" or "water_crawl" => audioPlayerWalkWater,
            "death" => audioPlayerDeath,
            "jump_start" => audioPlayerJump,
            "water_jump" => audioPlayerJump,
            "water_enter" => audioPlayerWaterEnter,
            "water_land" or "throw_water" => audioPlayerWaterEnter,
            "jump_land" => audioPlayerLand,
            "drop" or "pick_up" => audioPlayerPutDown,
            "throw" => audioPlayerLand,
            _ => null
        };
    }
}

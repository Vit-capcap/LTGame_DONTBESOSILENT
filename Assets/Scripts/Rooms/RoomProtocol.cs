using System;

namespace PressurePump.Rooms
{
    [Serializable]
    public sealed class RoomVector
    {
        public float x, y, z;
        public RoomVector() {}
        public RoomVector(float x, float y, float z) { this.x=x; this.y=y; this.z=z; }
    }

    [Serializable]
    public sealed class RoomItem
    {
        public string id, kind, carrier;
        public int amount, keyIndex;
        public bool chest, used;
        public RoomVector p;

        internal static bool IsOnGround(RoomItem item) => item?.p != null && !item.used &&
            !string.IsNullOrWhiteSpace(item.id) && string.IsNullOrEmpty(item.carrier);
    }

    [Serializable]
    public sealed class RoomLoadoutEntry
    {
        public string kind;
        public int quantity;
    }

    [Serializable]
    public sealed class RoomMember
    {
        public string id, name, outfit;
        public bool voiceReady, playerReady, bot;
        public int slot;
        public RoomVector p, facing, camera, noisePosition, soundPosition;
        public string soundCue;
        public int soundVersion;
        public int roundCoins;
        public bool dead, exited, down, wounded, missionPassed;
        public float yaw, noise, verticalFov, aspect;
        public string held, motion, heldItem;
        public bool heldActive;
        public string[] mission = Array.Empty<string>();
        public RoomLoadoutEntry[] startingLoadout = Array.Empty<RoomLoadoutEntry>();
        public string[] finishedItems = Array.Empty<string>();
    }

    [Serializable]
    public sealed class RoomMessage
    {
        public string from, text;
        public int sequence;
    }

    [Serializable]
    public sealed class RoomMonster
    {
        public RoomVector p;
        public string target;
        public float yaw;
        public int species, motion, attack;
    }

    [Serializable]
    public sealed class RoomImpact
    {
        public int sequence;
        public string kind, item, player;
        public RoomVector start, p;
        public float noise;
    }

    [Serializable]
    public sealed class RoomResultPlayer
    {
        public string id, name;
        public int slot;
        public bool bot, dead, exited, missionPassed;
        public string[] mission = Array.Empty<string>();
    }

    [Serializable]
    public sealed class RoomResultItem
    {
        public string kind;
        public int keyIndex, quantity, coinValue;
    }

    [Serializable]
    public sealed class RoomState
    {
        public string code, host, map, mapTitle, phase, round, voice;
        public int seed, keys, seconds, machineMask, map003Seconds;
        public float map003PumpRemaining;
        public bool door, won, test, pump, planReady;
        public RoomVector exit, switchPoint;
        public RoomVector[] machines = Array.Empty<RoomVector>();
        public RoomMember[] players = Array.Empty<RoomMember>();
        public string playedAt;
        public RoomResultPlayer[] resultPlayers = Array.Empty<RoomResultPlayer>();
        public RoomResultItem[] resultBag = Array.Empty<RoomResultItem>();
        public RoomItem[] items = Array.Empty<RoomItem>();
        public RoomMessage[] chat = Array.Empty<RoomMessage>();
        public RoomMonster[] monsters = Array.Empty<RoomMonster>();
        public RoomImpact[] impacts = Array.Empty<RoomImpact>();
    }

    [Serializable]
    public sealed class RoomBotMove
    {
        public string id, motion;
        public RoomVector p;
        public float yaw;
    }

    [Serializable]
    public sealed class RoomOrder
    {
        public string code, op, map, mapTitle, item, text, motion;
        public int quantity, map003Seconds;
        public string[] loadout;
        public RoomVector p, facing, camera, exit, switchPoint, noisePosition, soundPosition;
        public string soundCue;
        public int soundVersion;
        public RoomVector[] spawns, machines;
        public int machineIndex;
        public RoomItem[] items;
        public RoomBotMove[] bots;
        public RoomMonster[] monsters;
        public float yaw, noise, voiceNoise, pumpSeconds, verticalFov, aspect;
        public bool test, voiceReady, requireVoice, playerReady, itemActive;
    }

    [Serializable]
    public sealed class RoomOffer
    {
        public string id, name;
        public int price, quantity, carried;
        public bool canCarry;
    }

    [Serializable]
    public sealed class RoomEquipmentView
    {
        public long coins;
        public RoomOffer[] offers = Array.Empty<RoomOffer>();
    }
}

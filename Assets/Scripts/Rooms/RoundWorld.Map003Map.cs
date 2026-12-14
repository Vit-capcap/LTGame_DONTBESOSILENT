using PressurePump.Player;
using System;
using System.Linq;
using UnityEngine;

namespace PressurePump.Rooms
{
    public sealed partial class RoundWorld
    {
        private Material mapThreatMarker, mapDownMarker;
        private Texture2D[] map003FloorTextures;

        private bool IsMap003Target(RoomState state, string id) => RoomFlow.IsHost
            ? hunt?.HasTarget(id) == true
            : state.monsters?.Any(monster => monster != null && !string.IsNullOrEmpty(monster.target) && monster.target == id) == true;

        private Material GetTeamMapMaterial(bool down, bool danger)
        {
            var current = down ? mapDownMarker : danger ? mapThreatMarker : mapMarker;
            if (current != null) return current;
            var shader = Resources.Load<Shader>("PressurePumpSilhouette");
            if (shader == null) return null;
            current = new Material(shader);
            var colors=PlayerItemActionsCharaters.Current;
            current.SetColor("_Color",down?colors.downColor:danger?colors.targetedColor:colors.normalColor);
            if (down) mapDownMarker = current;
            else if (danger) mapThreatMarker = current;
            else mapMarker = current;
            return current;
        }

        private void DrawMap003TeamMap(RoomState state, RoomMember me)
        {
            if (Event.current.type != EventType.Repaint) return;
            map003FloorTextures ??= map3.BuildTeamMap();
            const float gap = 8f;
            float width = Mathf.Min(220f, (Screen.width - 36f - gap * 2f) / map003FloorTextures.Length);
            float height = width * map003FloorTextures[0].height / map003FloorTextures[0].width;
            float totalWidth = width * map003FloorTextures.Length + gap * (map003FloorTextures.Length - 1);
            float left = (Screen.width - totalWidth) * .5f;
            float top = Mathf.Max(92f, Screen.height - height - 153f);
            GUI.Label(new Rect(left, top - 44f, totalWidth, 22f), "BẢN ĐỒ ĐỒNG ĐỘI · CẢ BA TẦNG");
            var original = GUI.color;
            var players = state.players ?? Array.Empty<RoomMember>();

            for (int floor = 0; floor < map003FloorTextures.Length; floor++)
            {
                var area = new Rect(left + floor * (width + gap), top, width, height);
                GUI.Label(new Rect(area.x, area.y - 22f, width, 22f), $"Tầng {floor + 1}");
                GUI.DrawTexture(area, map003FloorTextures[floor]);
                foreach (var player in players)
                {
                    if (player == null || player.dead || player.exited || player.p == null ||
                        map3.LocateOnTeamMap(RoomFlow.Vec(player.p), out var uv) != floor) continue;

                    float x = Mathf.Clamp(area.x + uv.x * width, area.x + 4f, area.xMax - 4f);
                    float y = Mathf.Clamp(area.y + uv.y * height, area.y + 4f, area.yMax - 4f);
                    var colors=PlayerItemActionsCharaters.Current;
                    GUI.color = player.down ? colors.downColor : IsMap003Target(state, player.id)
                        ? colors.targetedColor : colors.normalColor;
                    GUI.DrawTexture(new Rect(x - 3f, y - 3f, 7f, 7f), Texture2D.whiteTexture);
                    GUI.Label(new Rect(Mathf.Min(x + 5f, area.xMax - 56f), y - 16f, 116f, 19f),
                        player.id == me.id ? "Bạn" : player.name ?? $"Người chơi {player.slot + 1}");
                    GUI.color = original;
                }
            }
        }

        private void ReleaseMap003Map()
        {
            if (mapThreatMarker != null) Destroy(mapThreatMarker);
            if (mapDownMarker != null) Destroy(mapDownMarker);
            if (map003FloorTextures == null) return;
            foreach (var texture in map003FloorTextures) Destroy(texture);
        }
    }
}

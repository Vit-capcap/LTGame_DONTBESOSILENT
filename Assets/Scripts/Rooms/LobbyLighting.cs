using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PressurePump.Rooms
{
    internal static class LobbyLighting
    {
        private const string CeilingLightName = "Đèn trần Lobby";

        internal static void Apply(Transform room, RoundContent settings, Transform[] anchors,
            Action<Light> beforeChange = null, Action<UnityEngine.Object> created = null,
            Action<UnityEngine.Object> recordFixture = null)
        {
            if (room == null || anchors == null || anchors.Length != 4 ||
                !Array.TrueForAll(anchors, anchor => anchor != null)) return;

            if (room.gameObject.scene == SceneManager.GetActiveScene())
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = settings.lobbyAmbientColor;
            }

            var positions = Array.ConvertAll(anchors, anchor => room.InverseTransformPoint(anchor.position));
            var lights = new HashSet<Light>();
            float height = Mathf.Max(2.8f, settings.lobbyCeilingHeight);

            for (int index = 0; index < positions.Length; index++)
            {
                Vector3 seat = positions[index];
                float radius = Mathf.Max(.1f, settings.lobbySeatBeamRadius);
                for (int other = 0; other < positions.Length; other++)
                {
                    if (other == index) continue;
                    var offset = positions[other] - seat;
                    float spacing = new Vector2(offset.x, offset.z).magnitude;
                    if (spacing > .01f)
                        radius = Mathf.Min(radius, spacing * .5f);
                }

                string name = SeatSpotlightName(index);
                var holder = room.Find(name);
                bool newHolder = holder == null;
                if (newHolder)
                {
                    holder = new GameObject(name).transform;
                    holder.SetParent(room, false);
                }

                // Components on a new holder are restored together by the holder's Undo record.
                if (!holder.TryGetComponent<Light>(out var lamp))
                {
                    lamp = holder.gameObject.AddComponent<Light>();
                    if (!newHolder) created?.Invoke(lamp);
                }
                if (!holder.TryGetComponent<LobbySeatFixture>(out var fixture))
                {
                    fixture = holder.gameObject.AddComponent<LobbySeatFixture>();
                    if (!newHolder) created?.Invoke(fixture);
                }
                if (newHolder) created?.Invoke(holder.gameObject);

                beforeChange?.Invoke(lamp);
                holder.localPosition = seat + Vector3.up * height;
                holder.localRotation = Quaternion.Euler(90f, 0f, 0f);
                lamp.type = LightType.Spot;
                float power = Mathf.Max(0f, settings.lobbyLightIntensity) *
                    Mathf.Max(0f, settings.lobbySeatBrightness[index]);
                lamp.spotAngle = Mathf.Clamp(2f * Mathf.Atan2(radius, height) * Mathf.Rad2Deg, 1f, 120f);
                lamp.innerSpotAngle = lamp.spotAngle * .58f;
                lamp.range = new Vector2(height, radius).magnitude + .35f;
                lamp.shadows = LightShadows.None;
                holder.gameObject.SetActive(true);
                lights.Add(lamp);

                float poolRadius = anchors[index].Find("Bệ đứng") != null ? Mathf.Min(.65f, radius) : radius;
                fixture.Configure(lamp, radius, poolRadius, height, settings.lobbyKeyLight, power,
                    settings.lobbyFloorGlow, settings.lobbyBeamOpacity, recordFixture, created);
            }

            foreach (var sceneRoot in room.gameObject.scene.GetRootGameObjects())
                foreach (var lamp in sceneRoot.GetComponentsInChildren<Light>(true))
                {
                    if (!lamp.enabled || lights.Contains(lamp)) continue;
                    beforeChange?.Invoke(lamp);
                    lamp.enabled = false;
                }
        }

        internal static bool HasSeatSpotlights(Transform room, Transform[] anchors)
        {
            if (room == null || anchors == null || anchors.Length != 4) return false;
            for (int i = 0; i < anchors.Length; i++)
            {
                var holder = room.Find(SeatSpotlightName(i));
                if (anchors[i] == null || holder == null || !holder.TryGetComponent<Light>(out var lamp) ||
                    lamp.type != LightType.Spot) return false;
            }
            return true;
        }

        private static string SeatSpotlightName(int index) => $"{CeilingLightName} {index + 1}";
    }
}

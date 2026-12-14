using System;
using System.Collections.Generic;
using PressurePump.Hub;
using UnityEngine;
using UnityEngine.Rendering;

namespace PressurePump.Rooms
{
    internal sealed class LobbyStage
    {
        private readonly Transform root;
        private readonly RoundContent content;
        private readonly Material material;
        private readonly bool ownsMaterial, ownsRoot;
        private readonly Func<Material, Color, Material> saveMaterial;
        private readonly Transform[] seats = new Transform[4];
        private readonly Renderer[] strips = new Renderer[4];
        private readonly string[] occupants = new string[4];
        private readonly MainHubCharacterCatalog wardrobe;
        private readonly List<Avatar> avatars = new List<Avatar>();
        private readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();

        private sealed class Avatar
        {
            public string id, outfit;
            public GameObject model;
        }

        public Transform Root => root;
        public Transform[] Seats => seats;
        public Renderer[] Strips => strips;

        public LobbyStage(Transform bakedRoot, RoundContent settings, Transform[] bakedSeats, Renderer[] bakedStrips)
        {
            root = bakedRoot;
            content = settings;
            seats = bakedSeats;
            strips = bakedStrips ?? Array.Empty<Renderer>();
            LobbyLighting.Apply(root, settings, seats);
            material = CreateMaterial(settings, out ownsMaterial);
            wardrobe = MainHubCharacterCatalog.LoadDefault();
        }

        public LobbyStage(Transform owner, RoundContent settings, Func<Material, Color, Material> persistMaterial = null,
            Func<GameObject, Transform, GameObject> instantiatePrefab = null)
        {
            content = settings;
            saveMaterial = persistMaterial;
            ownsRoot = true;
            root = new GameObject("Phòng chờ 3D").transform;
            root.SetParent(owner, false);
            wardrobe = MainHubCharacterCatalog.LoadDefault();
            material = CreateMaterial(settings, out ownsMaterial);

            if (content.lobbyRoomPrefab != null)
            {
                if (instantiatePrefab != null) instantiatePrefab(content.lobbyRoomPrefab, root);
                else UnityEngine.Object.Instantiate(content.lobbyRoomPrefab, root);
            }
            else BuildShell();

            for (int i = 0; i < seats.Length; i++)
            {
                Vector3 point = content.lobbySeatPositions != null && i < content.lobbySeatPositions.Length
                    ? content.lobbySeatPositions[i] : new Vector3(-2.55f + i * 1.7f, .22f, .05f);
                var anchor = new GameObject($"Vị trí {i + 1}").transform;
                anchor.SetParent(root, false);
                anchor.localPosition = point;
                seats[i] = anchor;

                if (content.lobbyRoomPrefab == null)
                {
                    Block("Bệ đứng", Vector3.down * .12f, new Vector3(1.34f, .22f, 1.35f), content.lobbyMetal, anchor);
                    strips[i] = Block("Đèn vị trí", new Vector3(0f, -.09f, -.674f),
                        new Vector3(1.17f, .075f, .018f), content.lobbyWall, anchor);
                }
            }

            bool hasCamera = false;
            foreach (var sceneRoot in owner.gameObject.scene.GetRootGameObjects())
                foreach (var cam in sceneRoot.GetComponentsInChildren<Camera>())
                    if (cam.isActiveAndEnabled) hasCamera = true;
            if (!hasCamera)
            {
                var camera = new GameObject("Camera phòng chờ", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
                camera.transform.SetParent(root, false);
                FrameCamera(camera, root, content, seats);
            }

            if (Application.isPlaying)
                LobbyLighting.Apply(root, content, seats);
        }

        internal static void FrameCamera(Camera camera, Transform relativeTo, RoundContent settings, Transform[] anchors = null)
        {
            Vector3 position = settings.lobbyCameraPosition;
            var offset = settings.lobbyCameraTarget - position;
            var cameraRotation = offset.sqrMagnitude > .001f ? Quaternion.LookRotation(offset) : Quaternion.identity;
            if (anchors != null)
            {
                var toCamera = Quaternion.Inverse(cameraRotation);
                float halfFov = Mathf.Tan(settings.lobbyFieldOfView * .5f * Mathf.Deg2Rad);
                float retreat = 0f;
                foreach (var anchor in anchors)
                {
                    if (anchor == null) continue;
                    var seat = relativeTo.InverseTransformPoint(anchor.position);
                    var basePoint = toCamera * (seat - Vector3.forward * .65f - position);
                    var topPoint = toCamera * (seat + Vector3.up * (Mathf.Max(2.8f, settings.lobbyCeilingHeight) + .4f) - position);
                    // Keep the floor above the player cards and the fixtures below the header.
                    retreat = Mathf.Max(retreat, -basePoint.y / (.24f * halfFov) - basePoint.z);
                    retreat = Mathf.Max(retreat, topPoint.y / (.66f * halfFov) - topPoint.z);
                }
                position -= cameraRotation * Vector3.forward * retreat;
            }
            camera.transform.SetPositionAndRotation(relativeTo.TransformPoint(position), relativeTo.rotation * cameraRotation);
            camera.orthographic = false;
            camera.fieldOfView = settings.lobbyFieldOfView;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = settings.lobbyMetal * .55f;
            camera.nearClipPlane = .08f;
            camera.farClipPlane = 120f;
        }

        private static Material CreateMaterial(RoundContent settings, out bool owns)
        {
            owns = settings.lobbySurfaceMaterial == null;
            if (!owns) return settings.lobbySurfaceMaterial;
            var shader = GraphicsSettings.currentRenderPipeline != null
                ? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("HDRP/Lit")
                : Shader.Find("Standard");
            shader ??= Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            return new Material(shader) { name = "Lobby material" };
        }

        public void FinishBake()
        {
            if (ownsMaterial && material != null) UnityEngine.Object.DestroyImmediate(material);
        }

        public void Sync(RoomMember[] players)
        {
            Array.Clear(occupants, 0, occupants.Length);
            foreach (var player in players)
                if (player != null && player.slot >= 0 && player.slot < seats.Length)
                    occupants[player.slot] = player.id;

            for (int i = avatars.Count - 1; i >= 0; i--)
            {
                var avatar = avatars[i];
                if (Array.Exists(players, player => player?.id == avatar.id && player.outfit == avatar.outfit)) continue;
                avatar.model.SetActive(false);
                UnityEngine.Object.Destroy(avatar.model);
                avatars.RemoveAt(i);
            }

            foreach (var player in players)
            {
                if (player == null || player.slot < 0 || player.slot >= seats.Length) continue;
                Transform seat = seats[player.slot];
                var avatar = avatars.Find(value => value.id == player.id);
                if (avatar != null)
                {
                    if (avatar.model.transform.parent != seat) avatar.model.transform.SetParent(seat, false);
                    continue;
                }
                var choice = wardrobe?.Find(player.outfit);
                var prefab = choice?.prefab != null ? choice.prefab : content.avatarPrefab;
                GameObject model = prefab != null ? UnityEngine.Object.Instantiate(prefab, seat, false) : Suit(seat);
                foreach (var light in model.GetComponentsInChildren<Light>(true))
                    light.enabled = false;
                model.name = player.name;
                model.SetActive(true);
                model.transform.localPosition = choice?.offset ?? Vector3.zero;
                model.transform.localRotation = Quaternion.Euler(0f, 180f + (choice?.yawOffset ?? 0f), 0f);
                model.transform.localScale *= Mathf.Max(.01f, choice?.scale ?? 1f);
                avatars.Add(new Avatar { id = player.id, outfit = player.outfit, model = model });
            }
            for (int i = 0; i < strips.Length && i < occupants.Length; i++)
            {
                if (strips[i] == null) continue;
                if (!ownsRoot && occupants[i] == null) strips[i].SetPropertyBlock(null);
                else Paint(strips[i], occupants[i] == null ? content.lobbyWall : content.lobbyAccent);
            }
        }

        public void Dispose()
        {
            if (ownsRoot && root != null) UnityEngine.Object.Destroy(root.gameObject);
            if (!ownsRoot)
            {
                foreach (var avatar in avatars)
                    if (avatar.model != null) UnityEngine.Object.Destroy(avatar.model);
                foreach (var strip in strips)
                    if (strip != null) strip.SetPropertyBlock(null);
            }
            if (ownsMaterial && material != null) UnityEngine.Object.Destroy(material);
        }

        private void BuildShell()
        {
            Block("Sàn bê tông", new Vector3(0f, -.17f, 1f), new Vector3(16f, .3f, 18f), content.lobbyFloor);
            Block("Tường cuối phòng", new Vector3(0f, 2.5f, 4.3f), new Vector3(16f, 5f, .26f), content.lobbyWall);
            Block("Trần", new Vector3(0f, 4.95f, .5f), new Vector3(16f, .25f, 16f), content.lobbyMetal);
            Block("Hốc cửa thép", new Vector3(0f, 1.7f, 4.12f), new Vector3(3.1f, 3.4f, .19f), content.lobbyMetal);
            Block("Cánh cửa A", new Vector3(-.71f, 1.63f, 3.98f), new Vector3(1.33f, 3.08f, .12f), content.lobbyWall);
            Block("Cánh cửa B", new Vector3(.71f, 1.63f, 3.98f), new Vector3(1.33f, 3.08f, .12f), content.lobbyWall);
            Block("Thanh tín hiệu", new Vector3(0f, 3.46f, 3.91f), new Vector3(2.6f, .06f, .06f), content.lobbyAccent);
            for (int side = -1; side <= 1; side += 2)
            {
                Block("Tường hông", new Vector3(side * 7.7f, 2.4f, .7f), new Vector3(.3f, 4.8f, 16f), content.lobbyWall);
                Block("Máng cáp", new Vector3(side * 4.1f, 4.22f, .6f), new Vector3(.28f, .22f, 7.5f), content.lobbyAccent * .55f);
                Block("Gờ dưới tường", new Vector3(side * 4.9f, .23f, 3.93f), new Vector3(6.4f, .46f, .24f), content.lobbyMetal);
                for (int i = 0; i < 4; i++)
                {
                    float x = side * (1.9f + i * 1.41f);
                    Block("Khung bảo trì", new Vector3(x, 1.95f, 4.04f), new Vector3(1.22f, 2.7f, .15f), content.lobbyMetal);
                    Block("Mặt tủ", new Vector3(x, 1.95f, 3.92f), new Vector3(1.06f, 2.53f, .1f), content.lobbyWall);
                    Block("Đèn tủ", new Vector3(x + .33f, 2.9f, 3.84f), new Vector3(.15f, .035f, .065f), content.lobbyAccent);
                }
                for (int i = 0; i < 7; i++)
                    Block("Vạch dẫn đường", new Vector3(side * 3.74f, -.014f, -3f + i * .82f),
                        new Vector3(.055f, .013f, .41f), content.lobbyKeyLight * .61f);
            }
        }

        private GameObject Suit(Transform seat)
        {
            var body = new GameObject("Đồng đội").transform;
            body.SetParent(seat, false);
            Block("Áo", Vector3.up * 1.13f, new Vector3(.49f, .61f, .28f), content.lobbyWall, body);
            Block("Mũ", Vector3.up * 1.62f, new Vector3(.34f, .31f, .34f), content.lobbyKeyLight * .78f, body);
            for (int side = -1; side <= 1; side += 2)
            {
                Block("Tay", new Vector3(side * .33f, 1.09f, 0f), new Vector3(.15f, .56f, .2f), content.lobbyWall, body);
                Block("Chân", new Vector3(side * .13f, .39f, 0f), new Vector3(.19f, .78f, .22f), content.lobbyMetal, body);
            }
            return body.gameObject;
        }

        private Renderer Block(string name, Vector3 position, Vector3 scale, Color color, Transform parent = null)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent != null ? parent : root, false);
            block.transform.localPosition = position;
            block.transform.localScale = scale;
            block.GetComponent<Collider>().enabled = false;
            var renderer = block.GetComponent<Renderer>();
            renderer.sharedMaterial = saveMaterial != null ? saveMaterial(material, color) : material;
            if (saveMaterial == null) Paint(renderer, color);
            return renderer;
        }

        private void Paint(Renderer renderer, Color color)
        {
            tint.SetColor("_BaseColor", color);
            tint.SetColor("_Color", color);
            renderer.SetPropertyBlock(tint);
        }


    }
}

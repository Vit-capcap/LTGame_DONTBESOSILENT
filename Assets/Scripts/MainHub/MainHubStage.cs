using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PressurePump.Hub
{
    [DisallowMultipleComponent]
    public sealed class MainHubStage : MonoBehaviour
    {
        [Serializable]
        private sealed class ClothingMaterial
        {
            public string rendererPath;
            [Min(0)] public int slot;
            public Material material;
        }

        [Serializable]
        private sealed class Outfit
        {
            public string id;
            [Tooltip("Tên hiển thị tùy chọn trong Trang phục.")]
            public string displayName;
            public Color color;
            public GameObject previewPrefab;
            public ClothingMaterial[] materials;
            public Outfit(string id, Color color) { this.id = id; this.color = color; }
        }

        [Header("Phòng 3D")]
        [SerializeField] private GameObject roomPrefab;
        [SerializeField] private Shader stageShader;
        [SerializeField] private Material floorMaterial, wallMaterial, metalMaterial;
        [SerializeField] private Color floorColor = new Color32(66, 60, 55, 255);
        [SerializeField] private Color wallColor = new Color32(63, 70, 70, 255);
        [SerializeField] private Color metalColor = new Color32(48, 54, 55, 255);
        [SerializeField] private Vector3 cameraPosition = new Vector3(0, 1.43f, -4.7f);
        [SerializeField] private Vector3 cameraFocus = new Vector3(0, 1.41f, 0);
        [SerializeField, Range(20, 70)] private float fieldOfView = 36;

        [Header("Ánh sáng")]
        [SerializeField] private Color spotlightColor = new Color32(255, 231, 192, 255);
        [SerializeField, Min(0)] private float spotlightIntensity = 5.5f;
        [SerializeField, Range(20, 115)] private float spotlightAngle = 56;

        // Giữ thiết lập từ các scene cũ và tương thích với công cụ gán prefab cũ.
        [SerializeField, HideInInspector] private GameObject characterPrefab;
        [SerializeField, HideInInspector] private Vector3 characterPosition;
        [SerializeField, HideInInspector] private float characterYaw = 180f;
        [SerializeField, HideInInspector] private float characterScale = 1f;
        [SerializeField, HideInInspector] private float dragRotationSpeed = 0.45f;
        [SerializeField, HideInInspector] private Outfit[] outfits =
        {
            new Outfit("base", new Color32(57, 61, 68, 255)),
            new Outfit("rescue", new Color32(171, 103, 41, 255)),
            new Outfit("survey", new Color32(83, 88, 66, 255)),
            new Outfit("night", new Color32(42, 55, 76, 255))
        };

        private const string CeilingLightName = "Đèn trần";
        private static readonly Vector3 CeilingLightPosition = new Vector3(0f, 2.67f, -0.17f);

        [SerializeField, HideInInspector] private Transform rig, actor;
        [SerializeField, HideInInspector] private GameObject baseModel;
        [SerializeField, HideInInspector] private GameObject appliedCharacterPrefab;
        [SerializeField, HideInInspector] private Material jacket;
        [SerializeField, HideInInspector] private bool isSampleAvatar;
        private GameObject model;
        private GameObject modelSource;
        private Material runtimeJacket;
        private string currentOutfit;
        private Func<Material, Material> persistMaterial;
        private readonly List<Material> createdMaterials = new List<Material>();
        private readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();

        public bool HasStage => rig != null && actor != null && baseModel != null;
        public GameObject StageRoot => rig != null ? rig.gameObject : null;
        public GameObject BaseModel => baseModel;
        public GameObject CharacterPrefab => characterPrefab;
        public MainHubCharacterCatalog CharacterCatalog => MainHubCharacterCatalog.LoadDefault();

        internal IReadOnlyList<MainHubCharacterCatalog.Character> Characters =>
            CharacterCatalog?.Characters ?? Array.Empty<MainHubCharacterCatalog.Character>();

        public GameObject DefaultCharacterPrefab => CharacterPrefabFor(MainHubCharacterCatalog.DefaultId);
        public bool CanShowDefaultCharacter => HasStage && DefaultCharacterPrefab != null;
        public bool CanReplaceCharacter => CanShowDefaultCharacter &&
            (isSampleAvatar || !baseModel.activeSelf || appliedCharacterPrefab != DefaultCharacterPrefab);

        internal MainHubCharacterCatalog.Character CharacterFor(string id) => CharacterCatalog?.Find(id);

        internal GameObject CharacterPrefabFor(string id)
        {
            id = MainHubCharacterCatalog.Normalize(id);
            var configured = CharacterFor(id)?.prefab;
            if (configured != null) return configured;
            if (id == MainHubCharacterCatalog.DefaultId)
            {
                var oldBase = FindOutfit("base")?.previewPrefab;
                return oldBase != null ? oldBase : characterPrefab;
            }
            return FindOutfit(id)?.previewPrefab;
        }

        internal string WardrobeName(string id, string fallback)
        {
            var name = CharacterFor(id)?.displayName;
            if (!string.IsNullOrWhiteSpace(name)) return name;
            var outfit = FindOutfit(id);
            if (!string.IsNullOrWhiteSpace(outfit?.displayName)) return outfit.displayName;
            var source = CharacterPrefabFor(id);
            return source != null ? source.name : fallback;
        }

        public GameObject ReplaceCharacterInScene(Func<GameObject, Transform, GameObject> instantiate)
        {
            if (Application.isPlaying || !CanShowDefaultCharacter || instantiate == null) return null;
            var source = DefaultCharacterPrefab;

            if (CanReplaceCharacter)
            {
                var replacement = instantiate(source, actor);
                if (replacement == null) return null;
                baseModel.SetActive(false);
                baseModel = replacement;
                baseModel.SetActive(true);
            }

            ApplyCharacterTransform(baseModel, source, CharacterFor(MainHubCharacterCatalog.DefaultId));
            appliedCharacterPrefab = source;
            isSampleAvatar = false;
            model = modelSource = null;
            currentOutfit = null;
            originalMaterials.Clear();
            return baseModel;
        }

        public void Ensure(string outfit)
        {
            if (!HasStage)
                Build();
            ShowOutfit(outfit);
            RefreshLighting();
        }

        public void Build(Func<Material, Material> saveMaterial = null)
        {
            if (HasStage) return;
            persistMaterial = saveMaterial;
            // Bản MainHub 3D trước có thể còn một phòng tạm trong Editor.
            var temporary = transform.Find("Generated MainHub 3D");
            if (temporary != null && (temporary.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0)
            {
                temporary.gameObject.SetActive(false);
                Remove(temporary.gameObject);
            }

            rig = Group("Phòng MainHub 3D", transform);

            var camera = Group("MainHub Camera", rig).gameObject.AddComponent<Camera>();
            camera.transform.localPosition = cameraPosition;
            camera.transform.localRotation = Quaternion.LookRotation(cameraFocus - cameraPosition);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(15, 19, 20, 255);
            camera.nearClipPlane = 0.06f;
            camera.farClipPlane = 60;
            camera.fieldOfView = fieldOfView;
            camera.depth = 25;

            if (roomPrefab != null)
                Instantiate(roomPrefab, rig, false).name = roomPrefab.name;
            else
                BuildRoom();

            actor = Group("Nhân vật xem trước", rig);
            actor.localPosition = characterPosition;
            actor.localScale = Vector3.one * Mathf.Max(0.01f, characterScale);
            var source = DefaultCharacterPrefab;
            isSampleAvatar = source == null;
            appliedCharacterPrefab = source;
            baseModel = isSampleAvatar ? CreateFallbackActor() :
                CreateModel(source, CharacterFor(MainHubCharacterCatalog.DefaultId));
            persistMaterial = null;
        }

        public void RefreshLighting(Action<Light> recordChange = null, Action<UnityEngine.Object> recordCreation = null)
        {
            if (rig == null) return;

            var fixture = rig.Find(CeilingLightName);
            bool newFixture = fixture == null;
            if (newFixture)
                fixture = Group(CeilingLightName, rig);
            if (!fixture.TryGetComponent<Light>(out var ceiling))
            {
                ceiling = fixture.gameObject.AddComponent<Light>();
                recordCreation?.Invoke(newFixture ? (UnityEngine.Object)fixture.gameObject : ceiling);
            }

            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    if (light == ceiling || !light.enabled) continue;
                    recordChange?.Invoke(light);
                    light.enabled = false;
                }
            }

            recordChange?.Invoke(ceiling);
            fixture.gameObject.SetActive(true);
            fixture.localPosition = CeilingLightPosition;
            fixture.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ceiling.type = LightType.Spot;
            ceiling.color = spotlightColor;
            ceiling.intensity = spotlightIntensity;
            ceiling.spotAngle = spotlightAngle;
            ceiling.range = 8f;
            ceiling.shadows = LightShadows.Soft;
            ceiling.enabled = true;
        }

        internal void RotateCharacter(float horizontalDrag)
        {
            if (!isActiveAndEnabled || actor == null) return;
            actor.Rotate(0f, -horizontalDrag * dragRotationSpeed, 0f, Space.Self);
        }

        public void ShowOutfit(string id)
        {
            if (!HasStage || !Application.isPlaying) return;
            id = MainHubCharacterCatalog.Normalize(id);
            var character = CharacterFor(id);
            var source = CharacterPrefabFor(id);
            if (source == null)
            {
                source = DefaultCharacterPrefab;
                character = CharacterFor(MainHubCharacterCatalog.DefaultId);
            }

            if (model != null && currentOutfit == id && modelSource == source) return;

            var choice = FindOutfit(id);
            if (id == MainHubCharacterCatalog.DefaultId && character?.prefab == null)
                choice = FindOutfit("base");
            RestoreMaterials();
            if (model != null && model != baseModel)
            {
                model.SetActive(false);
                Remove(model);
            }

            // Phòng đã dựng trong Editor luôn có thể chứa sẵn mô hình cũ.
            bool useBase = source == null || source == appliedCharacterPrefab;
            baseModel.SetActive(useBase);
            model = useBase ? baseModel : CreateModel(source, character);
            modelSource = source;
            if (useBase && source != null)
                ApplyCharacterTransform(model, source, character);

            originalMaterials.Clear();
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
                originalMaterials[renderer] = renderer.sharedMaterials;

            if (model == baseModel && isSampleAvatar && jacket != null && choice != null && id != MainHubCharacterCatalog.DefaultId)
            {
                if (runtimeJacket == null)
                {
                    runtimeJacket = new Material(jacket) { name = "Áo nhân vật đang mặc" };
                    createdMaterials.Add(runtimeJacket);
                }
                SetColor(runtimeJacket, choice.color);
                foreach (var entry in originalMaterials)
                {
                    if (entry.Key == null || Array.IndexOf(entry.Value, jacket) < 0) continue;
                    var slots = (Material[])entry.Value.Clone();
                    for (int i = 0; i < slots.Length; i++)
                        if (slots[i] == jacket) slots[i] = runtimeJacket;
                    entry.Key.sharedMaterials = slots;
                }
            }

            foreach (var entry in choice?.materials ?? Array.Empty<ClothingMaterial>())
            {
                if (entry?.material == null) continue;
                var target = string.IsNullOrEmpty(entry.rendererPath)
                    ? model.transform : model.transform.Find(entry.rendererPath);
                if (target == null || !target.TryGetComponent<Renderer>(out var renderer)) continue;
                var materials = renderer.sharedMaterials;
                if (entry.slot < 0 || entry.slot >= materials.Length) continue;
                materials[entry.slot] = entry.material;
                renderer.sharedMaterials = materials;
            }
            currentOutfit = id;
        }

        private Outfit FindOutfit(string id) =>
            Array.Find(outfits ?? Array.Empty<Outfit>(), entry => entry != null && entry.id == id);

        private GameObject CreateModel(GameObject prefab, MainHubCharacterCatalog.Character character)
        {
            var instance = Instantiate(prefab, actor, false);
            foreach (var light in instance.GetComponentsInChildren<Light>(true))
                light.enabled = false;
            ApplyCharacterTransform(instance, prefab, character);
            instance.SetActive(true);
            return instance;
        }

        private void ApplyCharacterTransform(GameObject instance, GameObject prefab, MainHubCharacterCatalog.Character character)
        {
            instance.transform.localPosition = character?.offset ?? Vector3.zero;
            instance.transform.localRotation = Quaternion.Euler(0, characterYaw + (character?.yawOffset ?? 0f), 0);
            instance.transform.localScale = prefab.transform.localScale * Mathf.Max(0.01f, character?.scale ?? 1f);
        }

        private void RestoreMaterials()
        {
            foreach (var entry in originalMaterials)
                if (entry.Key != null) entry.Key.sharedMaterials = entry.Value;
        }

        private void BuildRoom()
        {
            var floor = floorMaterial != null ? floorMaterial : Lit("Concrete floor", floorColor, 0.43f);
            var wall = wallMaterial != null ? wallMaterial : Lit("Concrete wall", wallColor, 0.22f);
            var metal = metalMaterial != null ? metalMaterial : Lit("Steel", metalColor, 0.38f, 0.35f);
            var trim = Lit("Trim", new Color32(33, 38, 40, 255), 0.3f, 0.4f);
            var amber = Lit("Amber paint", new Color32(151, 98, 45, 255), 0.33f);
            var glass = Lit("Warm bulb", new Color32(228, 177, 111, 255), 0.5f);
            if (glass.HasProperty("_EmissionColor"))
            {
                glass.EnableKeyword("_EMISSION");
                glass.SetColor("_EmissionColor", new Color(1f, 0.42f, 0.12f) * 1.35f);
            }

            Part(rig, "Sàn", PrimitiveType.Cube, new Vector3(0, -0.09f, 0), new Vector3(9.8f, 0.18f, 13), floor);
            Part(rig, "Trần", PrimitiveType.Cube, new Vector3(0, 3.35f, 0), new Vector3(9.8f, 0.18f, 13), wall);
            Part(rig, "Tường trái", PrimitiveType.Cube, new Vector3(-4.55f, 1.6f, 0), new Vector3(0.16f, 3.2f, 13), wall);
            Part(rig, "Tường phải", PrimitiveType.Cube, new Vector3(4.55f, 1.6f, 0), new Vector3(0.16f, 3.2f, 13), wall);
            Part(rig, "Tường sau", PrimitiveType.Cube, new Vector3(0, 1.6f, 4.4f), new Vector3(9.2f, 3.2f, 0.2f), wall);
            Part(rig, "Khung cửa", PrimitiveType.Cube, new Vector3(-2.02f, 1.27f, 4.24f), new Vector3(2.14f, 2.54f, 0.13f), trim);
            Part(rig, "Cửa máy bơm", PrimitiveType.Cube, new Vector3(-2.02f, 1.18f, 4.14f), new Vector3(1.85f, 2.35f, 0.07f), metal);
            Part(rig, "Bậu cửa", PrimitiveType.Cube, new Vector3(-2.02f, 0.06f, 4.01f), new Vector3(2.16f, 0.12f, 0.36f), trim);

            for (int i = 0; i < 6; i++)
            {
                float z = 3.6f - 0.69f * i;
                Part(rig, "Tủ thép", PrimitiveType.Cube, new Vector3(-4.21f, 1.12f, z), new Vector3(0.53f, 2.22f, 0.65f), metal);
                Part(rig, "Viền tủ", PrimitiveType.Cube, new Vector3(-3.93f, 1.1f, z), new Vector3(0.025f, 2.01f, 0.58f), trim);
                Part(rig, "Cánh tủ", PrimitiveType.Cube, new Vector3(-3.91f, 1.1f, z), new Vector3(0.035f, 1.96f, 0.54f), metal);
                for (int vent = 0; vent < 3; vent++)
                    Part(rig, "Khe thông gió", PrimitiveType.Cube, new Vector3(-3.88f, 1.73f + 0.08f * vent, z),
                        new Vector3(0.016f, 0.017f, 0.33f), trim);
                Part(rig, "Tay nắm", PrimitiveType.Cube, new Vector3(-3.84f, 1.1f, z + 0.14f), new Vector3(0.08f, 0.22f, 0.04f), trim);
            }

            for (int i = 0; i < 7; i++)
            {
                float z = -2.2f + 0.76f * i;
                var stripe = Part(rig, "Vạch sàn", PrimitiveType.Cube, new Vector3(3.19f, 0.001f, z),
                    new Vector3(0.14f, 0.005f, 0.45f), amber);
                stripe.localRotation = Quaternion.Euler(0, 27, 0);
            }

            Beam("Ống bên phải", new Vector3(4.2f, 2.83f, -3.6f), new Vector3(4.2f, 2.83f, 4.2f), 0.31f, metal);
            Beam("Ống ngang", new Vector3(-3.65f, 2.77f, 4.1f), new Vector3(4.2f, 2.77f, 4.1f), 0.22f, trim);
            Beam("Ống đứng", new Vector3(3.23f, 0.12f, 3.99f), new Vector3(3.23f, 2.79f, 3.99f), 0.28f, metal);
            Beam("Ty treo đèn", new Vector3(0, 2.8f, -0.17f), new Vector3(0, 3.28f, -0.17f), 0.09f, trim);
            Part(rig, "Chụp đèn", PrimitiveType.Sphere, new Vector3(0, 2.81f, -0.17f), new Vector3(0.69f, 0.21f, 0.69f), metal);
            Part(rig, "Kính đèn", PrimitiveType.Cylinder, new Vector3(0, 2.73f, -0.17f), new Vector3(0.54f, 0.015f, 0.54f), glass);
        }

        private GameObject CreateFallbackActor()
        {
            var body = Group("Mô hình mẫu", actor);
            jacket = Lit("Jacket", new Color32(57, 61, 68, 255), 0.25f);
            var trousers = Lit("Trousers", new Color32(45, 48, 50, 255), 0.22f);
            var boots = Lit("Boots", new Color32(30, 32, 33, 255), 0.39f);
            var skin = Lit("Face", new Color32(163, 113, 89, 255), 0.28f);
            var hair = Lit("Hair", new Color32(37, 31, 28, 255), 0.24f);
            var trim = Lit("Reflective band", new Color32(151, 153, 144, 255), 0.58f);

            Part(body, "Thân áo", PrimitiveType.Capsule, new Vector3(0, 1.225f, 0), new Vector3(0.43f, 0.30f, 0.26f), jacket);
            Part(body, "Thắt lưng", PrimitiveType.Cube, new Vector3(0, 0.97f, 0.015f), new Vector3(0.34f, 0.075f, 0.22f), boots);
            Part(body, "Khóa kéo", PrimitiveType.Cube, new Vector3(0, 1.20f, -0.134f), new Vector3(0.016f, 0.34f, 0.009f), boots);
            Part(body, "Cổ", PrimitiveType.Cylinder, new Vector3(0, 1.52f, 0), new Vector3(0.105f, 0.05f, 0.105f), skin);
            Part(body, "Đầu", PrimitiveType.Sphere, new Vector3(0, 1.678f, -0.01f), new Vector3(0.218f, 0.285f, 0.233f), skin);
            Part(body, "Tóc", PrimitiveType.Sphere, new Vector3(0, 1.77f, 0.018f), new Vector3(0.227f, 0.155f, 0.231f), hair);
            Part(body, "Mũi", PrimitiveType.Sphere, new Vector3(0, 1.665f, -0.119f), new Vector3(0.049f, 0.053f, 0.055f), skin);

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.12f;
                Part(body, "Chân", PrimitiveType.Capsule, new Vector3(x, 0.562f, 0.022f), new Vector3(0.17f, 0.43f, 0.187f), trousers);
                Part(body, "Ủng", PrimitiveType.Cube, new Vector3(x, 0.103f, -0.037f), new Vector3(0.163f, 0.19f, 0.30f), boots);
                var sleeve = Part(body, "Tay áo", PrimitiveType.Capsule, new Vector3(side * 0.245f, 1.195f, 0),
                    new Vector3(0.138f, 0.268f, 0.14f), jacket);
                sleeve.localRotation = Quaternion.Euler(0, 0, side * 9);
                Part(body, "Bàn tay", PrimitiveType.Sphere, new Vector3(side * 0.285f, 0.914f, -0.025f),
                    new Vector3(0.095f, 0.152f, 0.092f), skin);
                Part(body, "Phản quang", PrimitiveType.Cube, new Vector3(side * 0.104f, 1.32f, -0.115f),
                    new Vector3(0.095f, 0.027f, 0.028f), trim);
                Part(body, "Mắt", PrimitiveType.Sphere, new Vector3(side * 0.046f, 1.698f, -0.116f),
                    new Vector3(0.022f, 0.014f, 0.022f), boots);
            }
            return body.gameObject;
        }

        private void Beam(string label, Vector3 start, Vector3 end, float width, Material material)
        {
            var pipe = Part(rig, label, PrimitiveType.Cylinder, (start + end) / 2f,
                new Vector3(width, Vector3.Distance(start, end) / 2f, width), material);
            pipe.localRotation = Quaternion.FromToRotation(Vector3.up, end - start);
        }

        private Material Lit(string label, Color color, float gloss, float metallic = 0)
        {
            var shader = stageShader;
            if (shader == null && GraphicsSettings.currentRenderPipeline != null)
                shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("HDRP/Lit");
            shader ??= Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = label };
            SetColor(material, color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", gloss);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", gloss);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (persistMaterial != null)
                return persistMaterial(material);
            createdMaterials.Add(material);
            return material;
        }

        private static void SetColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }

        private static Transform Group(string label, Transform parent)
        {
            var group = new GameObject(label).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static Transform Part(Transform parent, string label, PrimitiveType shape, Vector3 at, Vector3 size, Material material)
        {
            var item = GameObject.CreatePrimitive(shape);
            item.name = label;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = at;
            item.transform.localScale = size;
            item.GetComponent<Renderer>().sharedMaterial = material;
            if (item.TryGetComponent<Collider>(out var collider))
            {
                collider.enabled = false;
                Remove(collider);
            }
            return item.transform;
        }

        private void OnDestroy()
        {
            foreach (var material in createdMaterials)
                if (material != null) Remove(material);
            createdMaterials.Clear();
        }

        private static void Remove(UnityEngine.Object value)
        {
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
    }
}

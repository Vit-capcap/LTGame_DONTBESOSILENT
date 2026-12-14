using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PressurePump.Hub
{
    [CreateAssetMenu(fileName = "MainHubCharacters", menuName = "Pressure Pump/MainHub Catalog")]
    public sealed class MainHubCharacterCatalog : ScriptableObject
    {
        public const string DefaultId = "001";
        public const string DefaultAssetPath = "Assets/Characters/MainHubCharacters.asset";

        [Serializable]
        public sealed class Character
        {
            public string id;
            public string displayName;
            public GameObject prefab;
            public Sprite thumbnail;
            [Min(0.01f)] public float scale = 1f;
            public Vector3 offset;
            public float yawOffset;
            [HideInInspector] public string generatedFrom;
        }

        [Serializable]
        public sealed class Product
        {
            public string id;
            public string displayName;
            [Min(0)] public int price;
            [TextArea(2, 4)] public string description;
            public Sprite thumbnail;
        }

        [SerializeField, HideInInspector] private MainHubCharacterCatalog sourceCatalog;
        [SerializeField, HideInInspector] private bool isDefaultCatalog;

#if !UNITY_EDITOR
        private static MainHubCharacterCatalog defaultCatalog;
#endif
        [SerializeField] private Character[] characters;
        [SerializeField] private Product[] products;
        [SerializeField, HideInInspector] private bool initialized;
        [SerializeField, HideInInspector] private int nextCharacterNumber = 5;

        // Giữ dữ liệu đã nhập ở bản danh mục bốn mẫu khi mở project lần đầu sau khi cập nhật.
        [SerializeField, HideInInspector] private Character model001, model002, model003, model004;

        public MainHubCharacterCatalog CatalogSource => sourceCatalog != null && sourceCatalog != this ? sourceCatalog : this;
        public IReadOnlyList<Character> Characters => CatalogSource.characters ?? Array.Empty<Character>();
        public IReadOnlyList<Product> Products => CatalogSource.products ?? Array.Empty<Product>();

        public static MainHubCharacterCatalog LoadDefault()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<MainHubCharacterCatalog>(DefaultAssetPath);
#else
            if (defaultCatalog == null)
                defaultCatalog = Array.Find(Resources.FindObjectsOfTypeAll<MainHubCharacterCatalog>(),
                    catalog => catalog.isDefaultCatalog);
            return defaultCatalog;
#endif
        }

        private void OnEnable() => Upgrade();

        public bool Upgrade()
        {
            if (CatalogSource != this || initialized) return false;

            characters = new[] { model001, model002, model003, model004 };
            for (int i = 0; i < characters.Length; i++)
            {
                characters[i] ??= new Character();
                characters[i].id = (i + 1).ToString("000", System.Globalization.CultureInfo.InvariantCulture);
            }
            model001 = model002 = model003 = model004 = null;
            products = new[]
            {
                new Product { id = "flashlight", displayName = "Đèn pin", price = 20, description = "Chiếu sáng khi đi qua khu vực tối." },
                new Product { id = "phone", displayName = "Điện thoại", price = 35, description = "Gửi tin nhắn cho đồng đội trong trận." },
                new Product { id = "stick", displayName = "Gậy", price = 30, description = "Dùng để đập rương lấy chìa khóa." },
                new Product { id = "slippers", displayName = "Dép chạy", price = 35, description = "Tăng tốc độ di chuyển." },
                new Product { id = "map", displayName = "Bản đồ", price = 40, description = "Xem vị trí của các đồng đội." }
            };
            initialized = true;
            return true;
        }

        public void ResizeCharacters(int count)
        {
            count = Mathf.Max(1, count);
            int firstNew = characters.Length;
            var reserved = new HashSet<string>(characters.Where(c => c != null).Select(c => c.id));
            Array.Resize(ref characters, count);
            for (int i = firstNew; i < count; i++)
            {
                string id;
                do id = (nextCharacterNumber++).ToString("000", System.Globalization.CultureInfo.InvariantCulture);
                while (!reserved.Add(id));
                characters[i] = new Character { id = id };
            }
        }

        public void ResizeProducts(int count)
        {
            int firstNew = products.Length;
            Array.Resize(ref products, Mathf.Max(0, count));
            for (int i = firstNew; i < products.Length; i++)
                products[i] = new Product();
        }

        internal static string Normalize(string id) => string.IsNullOrEmpty(id) || id == "base" ? DefaultId : id;

        public static bool ValidId(string id) => !string.IsNullOrEmpty(id) && id.Length <= 24 &&
            id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-');

        public static bool ValidCharacterId(string id) => ValidId(id) && id is not ("base" or "rescue" or "survey" or "night");

        public Character Find(string id)
        {
            id = Normalize(id);
            return Array.Find(CatalogSource.characters ?? Array.Empty<Character>(), character => character != null && character.id == id);
        }

        public Product FindProduct(string id) =>
            Array.Find(CatalogSource.products ?? Array.Empty<Product>(), product => product != null && product.id == id);
    }
}

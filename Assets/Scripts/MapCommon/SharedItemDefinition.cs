using System;
using UnityEngine;

namespace PressurePump.Items
{
    [Serializable]
    public class SharedItemDefinition
    {
        [Tooltip("Mã đang dùng trong game, ví dụ mission1, flashlight hoặc key.")]
        public string id;
        public string label;
        public GameObject prefab;
        public Sprite icon;
        public Material materialOverride;
        public Color color = new Color(.85f, .67f, .30f);
        [Tooltip("Áp màu chung cho vật phẩm, kể cả mô hình prefab.")]
        public bool tintPrefab;
        [Tooltip("Để 0 để giữ kích thước hiện tại của map.")]
        [Min(0)] public float size;
        public bool overrideHeight;
        public float heightOffset;
        [Tooltip("-1 giữ số lượng của map. 0 không sinh thêm vật phẩm loại này trên sàn.")]
        [Range(-1, 20)] public int count = -1;

        public SharedItemDefinition() { }

        public SharedItemDefinition(string id, string label, int count)
        {
            this.id = id;
            this.label = label;
            this.count = count;
            size = 1f;
        }
    }
}

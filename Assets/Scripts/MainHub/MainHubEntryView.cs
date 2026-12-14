using UnityEngine;
using UnityEngine.UI;

namespace PressurePump.Hub
{
    [DisallowMultipleComponent]
    public sealed class MainHubEntryView : MonoBehaviour
    {
        public Text title, detail, extra, date, buttonLabel;
        public Button button;
        public GameObject selected;
        public Image picture;
        public RawImage artwork;
        public MainHubIcon missingPicture;
        [Tooltip("Gán ảnh riêng cho ô này nếu muốn giữ ảnh đó khi tải dữ liệu.")]
        public Sprite customPicture;
    }
}

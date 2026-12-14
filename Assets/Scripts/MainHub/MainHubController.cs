using System;
using System.Collections;
using PressurePump.Auth;
using PressurePump.Navigation;
using UnityEngine;

namespace PressurePump.Hub
{
    [DisallowMultipleComponent]
    public sealed partial class MainHubController : MonoBehaviour
    {
        public enum Tab { Home, Play, Wardrobe, Inventory, Shop, Profile, History, Missions }

        [Serializable]
        private sealed class MapCard
        {
            public string id, title, difficulty, description, scene;
            public Sprite image;

            public MapCard(string id, string title, string difficulty, string description, string scene)
            {
                this.id = id;
                this.title = title;
                this.difficulty = difficulty;
                this.description = description;
                this.scene = scene;
            }
        }

        private static readonly Tab[] HomeTabs = { Tab.Play, Tab.Wardrobe, Tab.Inventory, Tab.Shop, Tab.Profile, Tab.Missions };

        [Header("Bản đồ và ảnh hiển thị")]
        [SerializeField] private MapCard[] maps =
        {
            new MapCard("Map001", "Map001", "Cơ bản", "Di chuyển yên lặng qua vùng ngập nước.", "Map001"),
            new MapCard("Map002", "Map002", "Khó", "Tìm đường trong mê cung và tận dụng các vùng khuất.", "Map002"),
            new MapCard("Map003", "Map003", "Rất khó", "Tìm ba chìa khóa và khởi động máy bơm.", "Map003")
        };
        [SerializeField] private Tab previewWindow = Tab.Home;

        private MainHubStage stage;
        private MainHubApi api;
        private HubData data;
        private Tab active;
        private bool busy;
        private string draftName;
        private string shopItem, draftOutfit;
        private bool confirmBuy;
        private int shopQuantity = 1;
        private string purchaseRequest;
        internal const int MaxPurchaseQuantity = 99;
        private HubInventoryItem inspectedItem;
        private MapCard selectedMap;

        private string VisibleOutfit => MainHubCharacterCatalog.Normalize(data?.outfit);

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureScene();
            BindCurrentSession();
        }

        public void EnsureScene()
        {
            foreach (var map in maps ?? Array.Empty<MapCard>())
                if (map?.id == "Map003")
                {
                    map.title = "Map003";
                    map.scene = "Map003";
                }

            if (!TryGetComponent(out stage))
                stage = gameObject.AddComponent<MainHubStage>();
            if (Application.isPlaying)
                stage.Ensure(VisibleOutfit);
            if (!HasUi) BuildUi();
            EnsureEventSystem();
        }

        private void BindCurrentSession()
        {
            ClearAccountView();
            if (!AuthSession.IsSignedIn)
            {
                OpenAuth();
                return;
            }

            SetHeader(AuthSession.Current.displayName, AuthSession.Current.coins, "default");
            api = new MainHubApi();
            StartCoroutine(Fetch());
        }

        private void Open(Tab tab)
        {
            CloseMatchDetails();
            active = tab;
            draftOutfit = null;
            confirmBuy = false;
            SetStatus("");
            Render();
            if (tab == Tab.Shop && data != null && !busy && KeepClient(api))
                StartCoroutine(Fetch());
        }

        private IEnumerator Fetch(string success = null)
        {
            var client = api;
            if (client == null) yield break;
            Busy(true, "Đang tải dữ liệu tài khoản…");
            yield return client.Read((result, error) =>
            {
                if (!KeepClient(client)) return;
                if (result == null)
                {
                    Busy(false, error);
                    Render();
                    return;
                }

                data = result;
                AuthSession.Current.displayName = result.displayName;
                AuthSession.Current.coins = result.coins;
                MainHubSelection.OutfitId = VisibleOutfit;
                draftName = result.displayName;
                SetHeader(result.displayName, result.coins, result.avatar);
                stage.ShowOutfit(VisibleOutfit);
                Busy(false, success);
                Render();
            });
        }

        private IEnumerator Write(Func<Action<string>, IEnumerator> save, string success)
        {
            var client = api;
            Busy(true, "Đang lưu…");
            string error = null;
            yield return save(value => error = value);
            if (!KeepClient(client)) yield break;
            if (error != null)
            {
                Busy(false, error);
                Render();
                yield break;
            }
            yield return Fetch(success);
        }

        private bool KeepClient(MainHubApi client)
        {
            if (client == null || !ReferenceEquals(api, client)) return false;
            if (client.MatchesSession) return true;
            BindCurrentSession();
            return false;
        }

        private void SelectOutfit(string id)
        {
            draftOutfit = id;
            Render();
        }

        private void ConfirmOutfit()
        {
            if (busy || data == null || draftOutfit == null || draftOutfit == VisibleOutfit || !KeepClient(api))
                return;
            StartCoroutine(EquipOnServer(draftOutfit));
        }

        private IEnumerator EquipOnServer(string id)
        {
            var client = api;
            Busy(true, "Đang lưu trang phục…");

            string error = null;
            yield return client.Act("equip", id, value => error = value);
            if (!KeepClient(client)) yield break;

            if (error == null)
            {
                data.outfit = id;
                draftOutfit = null;
                MainHubSelection.OutfitId = id;
                stage.ShowOutfit(VisibleOutfit);
            }
            Busy(false, error ?? "Đã đổi mẫu nhân vật.");
            Render();
        }

        private void ChooseProduct(string id)
        {
            if (shopItem != id)
            {
                shopItem = id;
                shopQuantity = 1;
                purchaseRequest = null;
            }
            confirmBuy = false;
            Render();
        }

        private void ChangeQuantity(int delta)
        {
            shopQuantity = Mathf.Clamp(shopQuantity + delta, 1, MaxPurchaseQuantity);
            purchaseRequest = null;
            Render();
        }

        private void SubmitPurchase(HubItem item)
        {
            if (busy || item == null || data == null || !KeepClient(api) ||
                data.coins < (long)item.price * shopQuantity) return;
            if (!confirmBuy)
            {
                confirmBuy = true;
                SetStatus("");
                Render();
                return;
            }
            StartCoroutine(BuyOnServer(item, shopQuantity));
        }

        private IEnumerator BuyOnServer(HubItem item, int quantity)
        {
            var client = api;
            purchaseRequest ??= Guid.NewGuid().ToString("D");
            Busy(true, "Đang mua vật phẩm…");
            string error = null;
            yield return client.Buy(item.id, quantity, item.price, purchaseRequest, value => error = value);
            if (!KeepClient(client)) yield break;
            if (error != null)
            {
                Busy(false, error);
                Render();
                yield break;
            }

            purchaseRequest = null;
            confirmBuy = false;
            yield return Fetch($"Đã mua {quantity} × {PressurePump.Items.SharedMapItems.PickupName(item.id, item.name)}.");
        }

        private void SaveProfile()
        {
            if (busy || !KeepClient(api)) return;
            string name = (draftName ?? "").Trim();
            if (name.Length < 2 || name.Length > 32)
            {
                SetStatus("Tên hiển thị phải có từ 2 đến 32 ký tự.");
                return;
            }
            StartCoroutine(Write(done => api.Save(name, done), "Đã lưu hồ sơ."));
        }

        private void Claim(HubMission mission)
        {
            if (busy || !KeepClient(api) || mission.claimed || mission.progress < mission.target) return;
            StartCoroutine(Write(done => api.Act("claim", mission.id, done), "Đã nhận thưởng."));
        }

        private void EnterLobby()
        {
            if (busy || selectedMap == null || data == null || !KeepClient(api)) return;

            string oldMap = MainHubSelection.MapId;
            string oldScene = MainHubSelection.MapScene;
            string oldTitle = MainHubSelection.MapTitle;
            MainHubSelection.MapId = selectedMap.id;
            MainHubSelection.MapTitle = selectedMap.title;
            MainHubSelection.MapScene = SceneNavigation.MapSceneName(selectedMap.id, selectedMap.scene);
            MainHubSelection.OutfitId = VisibleOutfit;

            if (SceneNavigation.TryGo(GameScene.Lobby, out string error))
                Busy(true, "Đang mở sảnh phòng…");
            else
            {
                MainHubSelection.MapId = oldMap;
                MainHubSelection.MapTitle = oldTitle;
                MainHubSelection.MapScene = oldScene;
                SetStatus(error);
            }
        }

        private void SignOut()
        {
            AuthSession.Clear();
            ClearAccountView();
            OpenAuth();
        }

        private void OpenAuth()
        {
            if (SceneNavigation.TryGo(GameScene.Auth, out string error))
                Busy(true, "Đang về đăng nhập…");
            else
                Busy(true, error);
        }

        private void ClearAccountView()
        {
            api = null;
            data = null;
            draftName = shopItem = draftOutfit = null;
            inspectedItem = null;
            purchaseRequest = null;
            shopQuantity = 1;
            selectedMap = null;
            confirmBuy = false;
            MainHubSelection.Clear();
            Busy(false, "");
            SetHeader("Người chơi", 0, "default");
            stage.ShowOutfit(MainHubCharacterCatalog.DefaultId);
            Open(Tab.Home);
        }

        private static string Caption(Tab tab) => tab switch
        {
            Tab.Play => "Chọn màn chơi",
            Tab.Wardrobe => "Trang phục",
            Tab.Inventory => "Túi đồ",
            Tab.Shop => "Cửa hàng",
            Tab.Profile => "Hồ sơ",
            Tab.History => "Lịch sử",
            Tab.Missions => "Nhiệm vụ",
            _ => ""
        };
    }
}

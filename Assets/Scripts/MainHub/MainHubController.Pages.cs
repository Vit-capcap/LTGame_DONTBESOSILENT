using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PressurePump.Hub
{
    public sealed partial class MainHubController
    {
        [Serializable]
        private sealed class WindowView
        {
            public RectTransform root, list, fields;
            public MainHubEntryView[] entries;
            public Button back, cancel, action, alternate, history, logout;
            public Button decrease, increase;
            public Text quantityLabel;
            public Button[] buttons;
            public Text message, actionCaption, name, email, played, wins;
            public InputField nick;
            [NonSerialized] public List<MainHubEntryView> runtimeEntries;
        }

        [SerializeField, HideInInspector] private WindowView[] windows;
        private Texture2D thumbnailAtlas;
        private int entryIndex;

        private void BakeWindows()
        {
            windows = new WindowView[8];
            var home = new WindowView
            {
                root = Window("Menu chính", 1074, 167, 494, 493),
                buttons = new Button[HomeTabs.Length]
            };
            windows[(int)Tab.Home] = home;
            for (int i = 0; i < HomeTabs.Length; i++)
            {
                Tab tab = HomeTabs[i];
                bool primary = tab == Tab.Play;
                MainHubIcon.Kind symbol = tab switch
                {
                    Tab.Play => MainHubIcon.Kind.Play,
                    Tab.Wardrobe => MainHubIcon.Kind.Hanger,
                    Tab.Inventory => MainHubIcon.Kind.Backpack,
                    Tab.Shop => MainHubIcon.Kind.Shop,
                    Tab.Profile => MainHubIcon.Kind.Profile,
                    _ => MainHubIcon.Kind.History
                };
                int index = i - 1;
                bool last = i == HomeTabs.Length - 1;
                float x = primary || last ? 27 : 27 + index % 2 * 228;
                float y = primary ? 111 : 204 + index / 2 * 70;
                home.buttons[i] = ButtonAt(home.root, Caption(tab), x, y,
                    primary || last ? 440 : 212, primary ? 73 : 57, primary, null, symbol);
            }
            home.action = ButtonAt(home.root, "Tải lại dữ liệu", 27, 425, 440, 43, false, null);

            int mapCount = 0;
            foreach (var map in maps ?? Array.Empty<MapCard>())
                if (map != null && !string.IsNullOrWhiteSpace(map.id)) mapCount++;
            BakeWindow(Tab.Play, Mathf.Max(3, mapCount));
            BakeWindow(Tab.Wardrobe, Mathf.Max(1, stage.Characters.Count));
            BakeWindow(Tab.Inventory, 3);
            BakeWindow(Tab.Shop, Mathf.Max(1, stage.CharacterCatalog?.Products.Count ?? 0));
            BakeWindow(Tab.Profile, 0);
            BakeWindow(Tab.History, 3);
            BakeWindow(Tab.Missions, 4);
            BakeMatchDetails();

            RefreshPreview(refreshAll: true);
            active = previewWindow;
            ShowWindow();
            SetStatus("");
        }

        private void BakeWindow(Tab tab, int slots)
        {
            bool map = tab == Tab.Play;
            float w = map ? 1216 : 586;
            var view = new WindowView { root = Window(Caption(tab), map ? 192 : 982, map ? 143 : 121,
                w, map ? 606 : 695) };
            windows[(int)tab] = view;

            int bottom = map ? 530 : 613;
            view.back = ButtonAt(view.root, "Quay lại", 27, bottom, 227, 49, false, null);
            if (tab == Tab.Shop)
                view.cancel = ButtonAt(view.root, "Hủy", 27, bottom, 227, 49, false, null);
            view.message = Label(view.root, "Thông tin", 27, map ? 477 : 522, w - 54, map ? 38 : 74, "", bodySize, muted);

            if (tab == Tab.Profile)
                BakeProfile(view);
            else
            {
                bool horizontal = tab != Tab.History && tab != Tab.Missions;
                view.list = Scroller(view.root, 27, map ? 106 : 111, w - 54,
                    map ? 361 : horizontal ? 401 : 400, horizontal);
                view.entries = new MainHubEntryView[slots];
                for (int i = 0; i < slots; i++)
                    view.entries[i] = BakeEntry(view.list, tab, i);
            }

            if (tab == Tab.Wardrobe) EnsureWardrobeAction(view);
            if (map || tab == Tab.Shop || tab == Tab.Profile || tab == Tab.Missions)
            {
                string label = map ? "Vào sảnh" : tab == Tab.Shop ? "Mua" : tab == Tab.Profile ? "Lưu" : "Tải lại";
                view.action = ButtonAt(view.root, label, w - 258, bottom, 230, 49, tab != Tab.Missions, null);
                view.actionCaption = view.action.GetComponentInChildren<Text>();
            }
            if (!map)
                view.alternate = ButtonAt(view.root, "Tải lại", w - 258, bottom, 230, 49, false, null);
        }

        private void BakeProfile(WindowView view)
        {
            var root = view.fields = Box("Dữ liệu hồ sơ", view.root, 0, 0, 586, 597);
            var avatar = Box("Ảnh đại diện", root, 27, 110, 82, 82);
            DefinePanel(avatar, surface, border);
            Icon(avatar, MainHubIcon.Kind.Profile, 13, 13, 56, accent);
            view.name = Label(root, "Người chơi", 128, 116, 430, 63, "", bodySize + 7, text, bold: true);

            Label(root, "Tên hiển thị", 27, 208, 532, 28, "Tên hiển thị", bodySize, muted);
            var field = Box("Nhập tên", root, 27, 241, 532, 49);
            view.nick = field.gameObject.AddComponent<InputField>();
            view.nick.targetGraphic = DefinePanel(field, surface, border, true);
            view.nick.textComponent = Label(field, "Tên nick", 14, 0, 502, 49, "", bodySize, text);
            view.nick.characterLimit = 32;
            Label(root, "Email", 27, 305, 532, 29, "Email", bodySize, muted);
            var email = Box("Địa chỉ email", root, 27, 339, 532, 46);
            DefinePanel(email, surface, border);
            view.email = Label(email, "Địa chỉ", 14, 0, 502, 46, "", bodySize, text);
            view.played = Stat(root, 27, "Trận đã chơi");
            view.wins = Stat(root, 300, "Thắng");
            view.history = ButtonAt(root, "Lịch sử", 27, 526, 227, 50, false, null, MainHubIcon.Kind.History);
            view.logout = ButtonAt(view.root, "Đăng xuất", 328, 526, 230, 50, false, null);
        }

        private Text Stat(RectTransform parent, float x, string caption)
        {
            var card = Box(caption, parent, x, 401, 259, 82);
            DefinePanel(card, surface, border);
            Label(card, "Nhãn", 11, 5, 237, 25, caption, bodySize - 1, muted, TextAnchor.MiddleCenter);
            return Label(card, "Giá trị", 11, 30, 237, 43, "", bodySize + 11, text, TextAnchor.MiddleCenter, true);
        }

        private MainHubEntryView BakeEntry(RectTransform parent, Tab tab, int index)
        {
            bool map = tab == Tab.Play, history = tab == Tab.History, mission = tab == Tab.Missions;
            float width = map ? 378 : history || mission ? 520 : 168;
            float height = map ? 344 : history ? 111 : mission ? 141 : 367;
            var rect = Rect($"Ô {index + 1:00}", parent);
            var layout = rect.gameObject.AddComponent<LayoutElement>();
            layout.minWidth = layout.preferredWidth = width;
            layout.minHeight = layout.preferredHeight = height;
            var view = rect.gameObject.AddComponent<MainHubEntryView>();
            var background = DefinePanel(rect, surface, border, !mission);
            if (!history && !mission)
            {
                var mark = Rect("Màu khi được chọn", rect);
                Stretch(mark, 0, 0, 0, 0);
                DefinePanel(mark, selectedColor, accent);
                view.selected = mark.gameObject;
                view.button = rect.gameObject.AddComponent<Button>();
                view.button.targetGraphic = background;
            }

            if (history)
            {
                view.button = rect.gameObject.AddComponent<Button>();
                view.button.targetGraphic = background;
                BakePicture(view, rect, 10, 21, 77, 69, MainHubIcon.Kind.Map);
                view.title = Label(rect, "Màn", 98, 10, 195, 36, "", bodySize + 2, text, bold: true);
                view.detail = Label(rect, "Kết quả", 98, 47, 195, 28, "", bodySize, muted);
                view.date = Label(rect, "Ngày chơi", 98, 75, 195, 24, "", bodySize - 3, muted);
                view.extra = Label(rect, "Thời lượng và xu", 294, 20, 217, 67, "", bodySize, accent, TextAnchor.MiddleCenter);
            }
            else if (mission)
            {
                view.title = Label(rect, "Tên", 13, 7, 486, 30, "", bodySize + 3, text, bold: true);
                view.detail = Label(rect, "Mô tả", 13, 38, 486, 44, "", bodySize - 1, muted);
                view.extra = Label(rect, "Tiến độ", 13, 88, 230, 42, "", bodySize, accent);
                view.button = ButtonAt(rect, "Nhận thưởng", 306, 88, 196, 41, true, null);
                view.buttonLabel = view.button.GetComponentInChildren<Text>();
            }
            else
            {
                var icon = map ? MainHubIcon.Kind.Map : tab == Tab.Inventory ? MainHubIcon.Kind.Box : MainHubIcon.Kind.Hanger;
                float imageHeight = map ? 221 : 241;
                BakePicture(view, rect, 9, 9, width - 18, imageHeight, icon);
                ImageOn(Box("Đường phân cách", rect, 12, imageHeight + 17, width - 24, 1), border);
                view.title = Label(rect, "Tên", 12, imageHeight + 23, width - 24, 40, "", bodySize + 1, text,
                    TextAnchor.MiddleCenter, true);
                view.detail = Label(rect, "Chi tiết", 14, imageHeight + 65, width - 28, 50, "",
                    bodySize - 2, muted, TextAnchor.MiddleCenter);
            }
            return view;
        }

        private void BakePicture(MainHubEntryView view, RectTransform rect, float x, float y, float w, float h, MainHubIcon.Kind kind)
        {
            var container = Box("Ảnh vật phẩm", rect, x, y, w, h);
            DefinePanel(container, panel, border);
            view.picture = ImageOn(Box("Sprite", container, 0, 0, w, h), Color.white);
            view.picture.preserveAspect = true;
            bool map = kind == MainHubIcon.Kind.Map;
            float size = Mathf.Min(w, h);
            var image = map ? Box("Ảnh minh họa", container, 0, 0, w, h)
                : Box("Ảnh minh họa", container, (w - size) / 2, (h - size) / 2, size, size);
            view.artwork = image.gameObject.AddComponent<RawImage>();
            view.artwork.raycastTarget = false;
            size *= 0.54f;
            var glyph = Box("Biểu tượng thay thế", container, (w - size) / 2, (h - size) / 2, size, size);
            view.missingPicture = glyph.gameObject.AddComponent<MainHubIcon>();
            view.missingPicture.Symbol = kind;
            view.missingPicture.color = muted;
            view.missingPicture.raycastTarget = false;
        }

        private void Render()
        {
            ShowWindow();
            BindWindow(active);
        }

        private void ShowWindow()
        {
            for (int i = 0; i < windows.Length; i++)
                windows[i].root.gameObject.SetActive(i == (int)active);
            overlay.gameObject.SetActive(active == Tab.Play);
        }

        private void BindWindow(Tab tab)
        {
            var view = windows[(int)tab];
            if (tab == Tab.Home)
            {
                for (int i = 0; i < HomeTabs.Length; i++)
                {
                    Tab destination = HomeTabs[i];
                    Bind(view.buttons[i], () => Open(destination));
                }
                view.action.gameObject.SetActive(data == null);
                Bind(view.action, () => StartCoroutine(Fetch()));
                return;
            }

            entryIndex = 0;
            view.message.text = "";
            view.back.gameObject.SetActive(true);
            if (view.cancel != null) view.cancel.gameObject.SetActive(false);
            if (view.logout != null) Bind(view.logout, SignOut);
            Bind(view.back, () => Open(tab == Tab.History ? Tab.Profile : Tab.Home));
            if (view.alternate != null)
            {
                view.alternate.gameObject.SetActive(data == null);
                Bind(view.alternate, () => StartCoroutine(Fetch()));
            }
            if (view.fields != null) view.fields.gameObject.SetActive(data != null);
            if (view.list != null) view.list.parent.parent.gameObject.SetActive(data != null || tab == Tab.Play);
            if (tab == Tab.Wardrobe) EnsureWardrobeAction(view);
            if (view.quantityLabel != null)
            {
                view.quantityLabel.gameObject.SetActive(false);
                view.decrease.gameObject.SetActive(false);
                view.increase.gameObject.SetActive(false);
            }
            if (view.action != null) view.action.gameObject.SetActive(data != null || tab == Tab.Play);

            if (tab == Tab.Play)
                BindMaps(view);
            else if (data == null)
            {
                view.message.text = "Dữ liệu tài khoản chưa tải được.";

            }
            else
            {
                switch (tab)
                {
                    case Tab.Wardrobe: BindWardrobe(view); break;
                    case Tab.Inventory: BindInventory(view); break;
                    case Tab.Shop: BindShop(view); break;
                    case Tab.Profile: BindProfile(view); break;
                    case Tab.History: BindHistory(view); break;
                    case Tab.Missions: BindMissions(view); break;
                }
            }

            if (view.entries != null)
            {
                var entries = (IList<MainHubEntryView>)view.runtimeEntries ?? view.entries;
                for (int i = entryIndex; i < entries.Count; i++)
                    entries[i].gameObject.SetActive(false);
            }
        }

        private MainHubEntryView NextEntry(WindowView view)
        {
            int index = entryIndex++;
            if (index < view.entries.Length)
            {
                var item = view.entries[index];
                item.gameObject.SetActive(true);
                return item;
            }

            // Khi xem trước trong Editor, lưu thẻ mới cùng scene để lần mở sau có thể sửa tiếp.
            if (!Application.isPlaying)
            {
                var added = Instantiate(view.entries[view.entries.Length - 1], view.list, false);
#if UNITY_EDITOR
                UnityEditor.Undo.RegisterCreatedObjectUndo(added.gameObject, "Thêm thẻ MainHub");
#endif
                Array.Resize(ref view.entries, index + 1);
                view.entries[index] = added;
                added.gameObject.SetActive(true);
                return added;
            }

            view.runtimeEntries ??= new List<MainHubEntryView>(view.entries);
            if (index == view.runtimeEntries.Count)
                view.runtimeEntries.Add(Instantiate(view.entries[view.entries.Length - 1], view.list, false));
            var extra = view.runtimeEntries[index];
            extra.gameObject.SetActive(true);
            return extra;
        }

        private void Bind(Button button, Action click)
        {
            // Unity keeps the persistent On Click entries set in the Inspector.
            button.onClick.RemoveAllListeners();
            button.interactable = click != null;
            if (click != null && Application.isPlaying)
                button.onClick.AddListener(() => { if (!busy) click(); });
        }

        private void Entry(MainHubEntryView slot, string title, string detail, Sprite sprite, string artKey,
            bool selected, Action click, bool useSlotPicture = true)
        {
            slot.title.text = title;
            slot.detail.text = detail;
            slot.selected.SetActive(selected);
            SetPicture(slot, sprite, artKey, useSlotPicture);
            Bind(slot.button, click);
        }

        private void BindMaps(WindowView view)
        {
            foreach (var map in maps ?? Array.Empty<MapCard>())
            {
                if (map == null || string.IsNullOrWhiteSpace(map.id)) continue;
                selectedMap ??= map;
                Entry(NextEntry(view), map.title, $"{map.difficulty}\n{map.description}", map.image, map.id,
                    selectedMap == map, () => { selectedMap = map; Render(); });
            }
            Bind(view.action, selectedMap != null && data != null ? EnterLobby : (Action)null);
            if (entryIndex == 0) view.message.text = "Chưa có bản đồ. Hãy cấu hình Maps trong Inspector.";
        }

        private void EnsureWardrobeAction(WindowView view)
        {
            if (view.action == null)
                view.action = ButtonAt(view.root, "Xác nhận", 328, 613, 230, 49, true, null);
        }

        private void BindWardrobe(WindowView view)
        {
            foreach (var character in stage.Characters)
            {
                if (character == null) continue;
                string id = character.id;
                bool available = MainHubCharacterCatalog.ValidCharacterId(id) &&
                    (stage.CharacterPrefabFor(id) != null || id == MainHubCharacterCatalog.DefaultId);
                string name = stage.WardrobeName(id, $"Mẫu {id}");
                string state = id == VisibleOutfit ? "Đang dùng" : id == draftOutfit ? "Chờ xác nhận" : "";
                if (!available) state = "Chưa gán prefab";

                // Ảnh từ danh mục đi theo mã mẫu khi thứ tự các thẻ thay đổi.
                string detail = string.IsNullOrEmpty(state) ? id : $"{id} • {state}";
                Entry(NextEntry(view), name, detail, character?.thumbnail,
                    id, id == (draftOutfit ?? VisibleOutfit),
                    available ? () => SelectOutfit(id) : (Action)null, useSlotPicture: false);
            }

            if (entryIndex == 0)
                view.message.text = "Chưa có nhân vật trong danh mục MainHub.";
            else if (data.catalog?.Any(item => item?.id == VisibleOutfit) != true &&
                VisibleOutfit != MainHubCharacterCatalog.DefaultId &&
                (stage.CharacterFor(VisibleOutfit) == null || stage.CharacterPrefabFor(VisibleOutfit) == null))
                view.message.text = "Mẫu đã lưu hiện chưa có trong dự án. Bạn có thể chọn một mẫu khác.";
            Bind(view.action, draftOutfit != null && draftOutfit != VisibleOutfit ? ConfirmOutfit : (Action)null);
            if (!Application.isPlaying) return;

            foreach (var item in data.catalog ?? Array.Empty<HubItem>())
            {
                if (item == null || item.id == "base" || (!item.owned && item.id != VisibleOutfit))
                    continue;
                string state = item.id == VisibleOutfit ? "Đang dùng" : item.id == draftOutfit ? "Chờ xác nhận" : "";
                Entry(NextEntry(view), stage.WardrobeName(item.id, item.name), state, stage.CharacterFor(item.id)?.thumbnail,
                    item.id, item.id == (draftOutfit ?? VisibleOutfit), item.owned ? () => SelectOutfit(item.id) : (Action)null);
            }
        }

        private Sprite ProductPicture(string id) => stage.CharacterCatalog?.FindProduct(id)?.thumbnail;

        private void BindInventory(WindowView view)
        {
            var items = data.inventory ?? Array.Empty<HubInventoryItem>();
            inspectedItem = Array.Find(items, item => item != null && item.id == inspectedItem?.id && item.quantity > 0);
            foreach (var item in items)
            {
                if (item == null || item.quantity <= 0) continue;
                Entry(NextEntry(view), PressurePump.Items.SharedMapItems.PickupName(item.id, item.name), $"×{item.quantity:N0}", ProductPicture(item.id), item.id,
                    inspectedItem?.id == item.id, () => { inspectedItem = item; Render(); }, useSlotPicture: false);
            }
            view.message.text = entryIndex == 0 ? "Túi đồ hiện đang trống." : inspectedItem?.description ?? "";
        }

        private void EnsureShopQuantity(WindowView view)
        {
            if (view.quantityLabel != null) return;

            view.decrease = ButtonAt(view.root, "–", 356, 538, 51, 41, false, null);
            view.quantityLabel = Label(view.root, "Số lượng mua", 413, 538, 88, 41, "1", bodySize,
                text, TextAnchor.MiddleCenter);
            view.increase = ButtonAt(view.root, "+", 507, 538, 51, 41, false, null);
            view.message.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 312);
        }

        private void BindShop(WindowView view)
        {
            EnsureShopQuantity(view);
            var items = data.products ?? Array.Empty<HubItem>();
            var selected = Array.Find(items, item => item != null && item.id == shopItem) ??
                Array.Find(items, item => item != null);
            if (shopItem != selected?.id)
            {
                shopItem = selected?.id;
                shopQuantity = 1;
                confirmBuy = false;
                purchaseRequest = null;
            }

            foreach (var item in items)
            {
                if (item == null) continue;
                Entry(NextEntry(view), PressurePump.Items.SharedMapItems.PickupName(item.id, item.name), $"{item.price:N0} xu / món", ProductPicture(item.id), item.id,
                    item == selected, () => ChooseProduct(item.id), useSlotPicture: false);
            }

            bool canChooseAmount = selected != null;
            view.quantityLabel.gameObject.SetActive(canChooseAmount);
            view.decrease.gameObject.SetActive(canChooseAmount);
            view.increase.gameObject.SetActive(canChooseAmount);
            view.quantityLabel.text = $"{shopQuantity:N0}";
            Bind(view.decrease, canChooseAmount && !confirmBuy && shopQuantity > 1 ? () => ChangeQuantity(-1) : (Action)null);
            Bind(view.increase, canChooseAmount && !confirmBuy && shopQuantity < MaxPurchaseQuantity ? () => ChangeQuantity(1) : (Action)null);

            long total = (long)(selected?.price ?? 0) * shopQuantity;
            if (confirmBuy && selected != null)
            {
                view.message.text = $"Mua {shopQuantity} × {PressurePump.Items.SharedMapItems.PickupName(selected.id, selected.name)}? Tổng {total:N0} xu.";
                view.back.gameObject.SetActive(false);
                view.cancel.gameObject.SetActive(true);
                Bind(view.cancel, () => { confirmBuy = false; Render(); });
            }
            else
                view.message.text = selected == null ? "Cửa hàng chưa có sản phẩm." :
                    $"Tổng {total:N0} xu\n{selected.description}";

            view.actionCaption.text = selected == null ? "Mua" : data.coins < total ? "Chưa đủ xu" :
                confirmBuy ? "Xác nhận mua" : "Mua";
            Bind(view.action, selected != null && data.coins >= total ? () => SubmitPurchase(selected) : (Action)null);
        }

        private void BindProfile(WindowView view)
        {
            view.name.text = data.displayName;
            view.email.text = data.email;
            view.played.text = $"{data.played:N0}";
            view.wins.text = $"{data.wins:N0}";
            view.nick.SetTextWithoutNotify(draftName ?? data.displayName ?? "");
            view.nick.onValueChanged.RemoveAllListeners();
            if (Application.isPlaying) view.nick.onValueChanged.AddListener(value => draftName = value);
            Bind(view.history, () => Open(Tab.History));
            Bind(view.action, SaveProfile);
        }

        private void BindHistory(WindowView view)
        {
            foreach (var match in data.history ?? Array.Empty<HubMatchRow>())
            {
                if (match == null) continue;
                var row = NextEntry(view);
                var map = Array.Find(maps ?? Array.Empty<MapCard>(), item => item != null && item.id == match.map);
                SetPicture(row, map?.image, match.map);
                row.title.text = map?.title ?? match.map;
                row.detail.text = (match.won ? "Thoát thành công" : "Chưa thoát") +
                    (match.hasMission ? match.missionPassed ? " · NV đạt" : " · NV trượt" : "");
                row.date.text = DateTimeOffset.TryParse(match.playedAt, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var date) ? date.LocalDateTime.ToString("dd/MM/yyyy HH:mm") : "—";
                var duration = TimeSpan.FromSeconds(match.durationSeconds);
                row.extra.text = $"{(int)duration.TotalMinutes:00}:{duration.Seconds:00}   +{match.reward:N0} xu\nXem kết quả ›";
                Bind(row.button, () => OpenMatchDetails(match));
            }
            if (entryIndex == 0) view.message.text = "Chưa có trận nào được ghi nhận.";
        }

        private void BindMissions(WindowView view)
        {
            foreach (var mission in data.missions ?? Array.Empty<HubMission>())
            {
                if (mission == null) continue;
                var row = NextEntry(view);
                bool ready = !mission.claimed && mission.progress >= mission.target;
                row.title.text = mission.name;
                row.detail.text = mission.description;
                row.extra.text = $"{mission.progress}/{mission.target}  ·  +{mission.reward:N0} xu";
                row.buttonLabel.text = mission.claimed ? "Đã nhận" : ready ? "Nhận thưởng" : "Đang thực hiện";
                Bind(row.button, ready ? () => Claim(mission) : (Action)null);
            }
            if (entryIndex == 0) view.message.text = "Chưa có nhiệm vụ.";
            Bind(view.action, () => StartCoroutine(Fetch()));
        }

        private void SetPicture(MainHubEntryView view, Sprite sprite, string key, bool useSlotPicture = true)
        {
            if (useSlotPicture && view.customPicture != null) sprite = view.customPicture;
            view.picture.sprite = sprite;
            view.picture.enabled = sprite != null;
            Rect uv = default;
            bool hasArt = sprite == null && TryAtlasCell(key, out uv);
            view.artwork.enabled = hasArt;
            view.missingPicture.enabled = sprite == null && !hasArt;
            if (!hasArt) return;
            view.artwork.texture = thumbnailAtlas;
            float aspect = view.artwork.rectTransform.rect.width / Mathf.Max(1, view.artwork.rectTransform.rect.height);
            if (aspect >= 1)
            {
                float height = uv.height / aspect;
                uv.y += (uv.height - height) / 2;
                uv.height = height;
            }
            else
            {
                float width = uv.width * aspect;
                uv.x += (uv.width - width) / 2;
                uv.width = width;
            }
            view.artwork.uvRect = uv;
        }

        private bool TryAtlasCell(string key, out Rect cell)
        {
            cell = default;
            int index = key switch
            {
                "base" => 0, "rescue" => 1, "survey" => 2, "night" => 3,
                "Map001" => 4, "Map002" => 5, "Map003" => 6, "backpack" => 7, _ => -1
            };
            if (index < 0) return false;
            if (thumbnailAtlas == null) thumbnailAtlas = Resources.Load<Texture2D>("MainHub3DArt");
            if (thumbnailAtlas == null) return false;
            const float margin = 0.003f;
            cell = new Rect(index % 4 * 0.25f + margin, (index < 4 ? 0.5f : 0f) + margin,
                0.25f - 2 * margin, 0.5f - 2 * margin);
            return true;
        }

        private HubData PreviewData() => new HubData
        {
            displayName = "Người chơi", email = "player@example.com", avatar = "default", outfit = MainHubCharacterCatalog.DefaultId,
            coins = 1250, played = 12, wins = 7,
            products = stage.CharacterCatalog?.Products.Where(p => p != null &&
                MainHubCharacterCatalog.ValidId(p.id) && !string.IsNullOrWhiteSpace(p.displayName)).Select(p => new HubItem
                {
                    id = p.id, name = p.displayName, price = p.price, description = p.description
                }).ToArray(),
            inventory = Array.Empty<HubInventoryItem>(),
            history = new[]
            {
                new HubMatchRow { map = "Map003", won = true, durationSeconds = 522, reward = 50 },
                new HubMatchRow { map = "Map002", durationSeconds = 738, reward = 10 },
                new HubMatchRow { map = "Map001", won = true, durationSeconds = 546, reward = 50 }
            },
            missions = new[]
            {
                new HubMission { id = "login", name = "Đăng nhập tài khoản", description = "Đăng nhập vào tài khoản để nhận thưởng.", target = 1, progress = 1, reward = 10 },
                new HubMission { id = "win-map001", name = "Chiến thắng Map001", description = "Thắng một trận ở Map001.", target = 1, progress = 1, reward = 15 },
                new HubMission { id = "win-map002", name = "Chiến thắng Map002", description = "Thắng một trận ở Map002.", target = 1, progress = 0, reward = 20 },
                new HubMission { id = "win-map003", name = "Chiến thắng Map003", description = "Thắng một trận ở Trạm bơm áp lực.", target = 1, progress = 0, reward = 25 }
            }
        };
    }
}

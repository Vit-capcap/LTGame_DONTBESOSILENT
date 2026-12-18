using System;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Hub;
using PressurePump.Items;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace PressurePump.Rooms
{
    internal sealed class LobbyView
    {
        internal const string PreviewName = "Lobby · Xem trước giao diện";
        internal const string PreviewStatus = "Dữ liệu mẫu để xem bố cục Lobby.";

        private enum Panel { Chat, Search, Rules, Equipment }

        private readonly RoomScreens actions;
        private readonly RoundContent content;
        private readonly Font font;
        private readonly Color surface, accent, muted;
        private readonly RectTransform screen, sidebar, lower, chat, search, rules, equipment, ruleList, equipmentList, chatList;
        private readonly Text title, mapId, code, size, voiceStatus, status, chatNote, searchNote;
        private readonly Button[] botButtons=new Button[4];
        private readonly Text[] seatNames = new Text[4], seatMic = new Text[4];
        private readonly InputField roomCode, roomAddress, message;
        private readonly Button readyButton, reset, hostRoom, soloRoom, copyInvite, testRoom, mic, join, send;
        private readonly ScrollRect chatScroll, equipmentScroll;
        private readonly Text equipmentTotals;
        private readonly MainHubCharacterCatalog productCatalog;
        private readonly Texture2D itemAtlas;
        private readonly List<Text> lines = new List<Text>();
        private readonly List<(Button button, bool allowed)> loadoutButtons = new List<(Button, bool)>();
        private Panel panel;
        private string displayedMap, displayedRoom;
        private string[] displayedMessages = Array.Empty<string>();

        public LobbyView(RoomScreens owner, RoundContent settings, bool preview = false)
        {
            actions = owner;
            content = settings;
            productCatalog = MainHubCharacterCatalog.LoadDefault() ??
                Resources.Load<MainHubCharacterCatalog>("MainHubCharacters");
            itemAtlas = Resources.Load<Texture2D>("LobbyPortraits/EquipmentAtlas");
            var layout = content.Layout;
            font = layout.font != null ? layout.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            surface = Color.Lerp(content.uiPanel, Color.black, .28f);
            surface.a = layout.panelOpacity;
            accent = content.lobbyAccent;
            muted = Color.Lerp(content.lobbyText, surface, .40f);
            if (!preview && EventSystem.current == null)
            {
                var events = new GameObject("Lobby EventSystem", typeof(EventSystem));
                events.transform.SetParent(owner.transform, false);
#if ENABLE_INPUT_SYSTEM
                events.AddComponent<InputSystemUIInputModule>();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }

            var ui = new GameObject("Giao diện phòng chờ", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            // Canvas root stays at scene root so its scale is independent of the 3D stage.
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ui, owner.gameObject.scene);
            screen = ui.GetComponent<RectTransform>();
            if (preview)
            {
                ui.name = PreviewName;
                ui.tag = "EditorOnly";
                ui.GetComponent<GraphicRaycaster>().enabled = false;
            }
            var canvas = ui.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = ui.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var frame = Box("Khung sảnh", ui.transform, 0f, 0f, 1600f, 900f);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
            frame.anchoredPosition = Vector2.zero;

            var header = PanelBox("Tiêu đề", frame, 24, 24, 1552, 94);
            Bar(header, 0, 0, 5, 94);
            mapId = Label(header, "Mã màn", 22, 12, 900, 22, "", 15, accent, bold: true);
            title = Label(header, "Tên màn", 22, 35, 1000, 46, "", 36, content.lobbyText, bold: true);
            Label(header, "Nhãn mã phòng", 1102, 17, 205, 20, "MÃ PHÒNG", 13, muted, bold: true);
            code = Label(header, "Mã phòng", 1101, 37, 195, 42, "------", 31, content.lobbyText, bold: true);
            copyInvite = ActionButton(header, "Sao chép", 1310, 44, 99, 34, () =>
            {
                var room = RoomFlow.State;
                if (room != null && !room.test && !actions.IsPrivateRoom(room))
                    GUIUtility.systemCopyBuffer = $"{actions.ServerAddress}\n{room.code}";
            });
            ActionButton(header, "Tìm phòng", 1419, 26, 109, 52, () => SetPanel(Panel.Search), true);

            sidebar = PanelBox("Điều khiển", frame, 24, 137, 296, 571);
            Label(sidebar, "Đội", 19, 16, 258, 31, "Đội của bạn", 25, content.lobbyText, bold: true);
            size = Label(sidebar, "Số người", 19, 54, 258, 36, "0 / 4", 27, accent);
            Bar(sidebar, 19, 99, 258, 2);
            ActionButton(sidebar, "Luật chơi", 19, 118, 258, 44, () => SetPanel(Panel.Rules));
            ActionButton(sidebar, "Chat phòng", 19, 172, 258, 44, OpenChat);
            ActionButton(sidebar, "Trang bị mang theo", 19, 226, 258, 44, () =>
            {
                SetPanel(Panel.Equipment);
                actions.LoadEquipment();
            });
            mic = ActionButton(sidebar, "Bật mic", 19, 290, 258, 44, actions.ToggleMic, true);
            voiceStatus = Label(sidebar, "Trạng thái mic", 20, 340, 252, 54, "", 15, muted);
            soloRoom = ActionButton(sidebar, "Chơi riêng", 19, 402, 123, 43, actions.CreatePrivateRoom);
            hostRoom = ActionButton(sidebar, "Tạo phòng chung", 148, 402, 129, 43, () => actions.CreateRoom());
            testRoom = ActionButton(sidebar, "Phòng kiểm thử admin", 19, 461, 258, 37, () => actions.CreateRoom(true));
            ActionButton(sidebar, "Về MainHub", 19, 513, 258, 39, actions.ReturnToHub);

            var right = Box("Bảng thông tin", frame, 0, 0, 1600, 900);
            chat = PanelBox("Chat", right, 0, 0, 360, 571);
            Label(chat, "Tiêu đề chat", 18, 16, 324, 39, "Liên lạc phòng", 25, content.lobbyText, bold: true);
            chatScroll = Scroll(chat, 18, 64, 324, 365, out chatList);
            chatNote = Label(chat, "Tình trạng chat", 18, 432, 324, 44, "", 14, muted);
            message = Input(chat, "Tin nhắn", 18, 484, 245, 52, 160, "Nhập tin nhắn…");
            send = ActionButton(chat, "Gửi", 269, 484, 73, 52, SendMessage, true);
            message.onEndEdit.AddListener(value =>
            {
#if ENABLE_INPUT_SYSTEM
                var keys = UnityEngine.InputSystem.Keyboard.current;
                if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)) SendMessage();
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) SendMessage();
#endif
            });

            search = PanelBox("Tìm phòng", right, 0, 0, 360, 571);
            Label(search, "Tiêu đề tìm phòng", 18, 16, 324, 39, "Tìm phòng", 25, content.lobbyText, bold: true);
            roomAddress = Input(search, "Địa chỉ máy chủ", 18, 67, 324, 48, 256, "URL/IP từ chủ phòng");
            roomAddress.onValueChanged.AddListener(_ => UpdateJoin());
            roomCode = Input(search, "Mã 6 chữ số", 18, 123, 324, 47, 6, "Nhập mã 6 chữ số");
            roomCode.contentType = InputField.ContentType.IntegerNumber;
            roomCode.onValueChanged.AddListener(value =>
            {
                string digits = new string(value.Where(c => c >= '0' && c <= '9').Take(6).ToArray());
                if (value != digits) roomCode.SetTextWithoutNotify(digits);
                UpdateJoin();
            });

            for (int i = 0; i < 9; i++)
            {
                string digit = (i + 1).ToString();
                ActionButton(search, digit, 18 + i % 3 * 109, 183 + i / 3 * 52, 106, 46, () => Digit(digit));
            }
            ActionButton(search, "Xóa", 18, 341, 106, 56, () =>
            {
                if (roomCode.text.Length > 0) roomCode.text = roomCode.text.Substring(0, roomCode.text.Length - 1);
            });
            ActionButton(search, "0", 127, 341, 106, 56, () => Digit("0"));
            ActionButton(search, "Hủy", 236, 341, 106, 56, OpenChat);
            join = ActionButton(search, "Vào phòng", 18, 417, 324, 52, () => actions.JoinRoom(roomAddress.text, roomCode.text), true);
            searchNote = Label(search, "Kết quả tìm phòng", 18, 481, 324, 59, "", 17, muted);

            rules = PanelBox("Luật chơi", right, 0, 0, 360, 571);
            Label(rules, "Tiêu đề luật", 18, 16, 324, 39, "Luật chơi", 25, content.lobbyText, bold: true);
            Scroll(rules, 18, 66, 324, 482, out ruleList);

            equipment = PanelBox("Trang bị", right, 0, 0, 360, 571);
            Label(equipment, "Tiêu đề trang bị", 18, 16, 324, 39, "Trang bị mang theo", 23, content.lobbyText, bold: true);
            equipmentTotals = Label(equipment, "Tổng túi đồ", 18, 63, 324, 54, "", 17, accent, bold: true);
            equipmentScroll = Scroll(equipment, 18, 125, 324, 422, out equipmentList);

            lower = PanelBox("Vị trí người chơi", frame, 334, 579, 868, 129);
            for (int i = 0; i < 4; i++)
            {
                var seat = PanelBox($"Vị trí {i + 1}", lower, 9 + i * 215, 12, 207, 105);
                Bar(seat, 9, 10, 22, 2);
                seatNames[i] = Label(seat, "Tên người chơi", 9, 22, 188, 37, "Đang trống", 19, content.lobbyText, bold: true);
                seatNames[i].resizeTextForBestFit = true;
                seatNames[i].resizeTextMinSize = 12;
                seatNames[i].resizeTextMaxSize = 19;
                seatMic[i] = Label(seat, "Vai trò và mic", 9, 61, 189, 30, "", 13, muted);
                int slot=i;
                botButtons[i]=ActionButton(seat,"Thêm bot",85,68,112,30,()=>ToggleBot(slot));
                botButtons[i].gameObject.SetActive(false);
            }

            var footer = PanelBox("Bắt đầu", frame, 24, 726, 1552, 150);
            status = Label(footer, "Phản hồi từ máy chủ", 22, 15, 1092, 112, "", 21, content.lobbyText);
            readyButton = ActionButton(footer, "Sẵn sàng", 1128, 30, 403, 90, actions.ToggleReady, true);
            reset = ActionButton(footer, "Mở lượt mới", 1128, 30, 403, 90, actions.ResetRound, true);
            Place(header, layout.title, 1552, 94);
            Place(sidebar, layout.menu, 296, 571);
            Place(lower, layout.seats, 868, 129);
            Place(footer, layout.footer, 1552, 150);
            Place(chat, layout.chat, 360, 571);
            Place(search, layout.search, 360, 571);
            Place(rules, layout.rules, 360, 571);
            Place(equipment, layout.equipment, 360, 571);
            SetPanel(Panel.Chat);
        }

        private static void Place(RectTransform target, Rect size, float baseWidth, float baseHeight)
        {
            target.anchoredPosition = new Vector2(size.x, -size.y);
            target.localScale = new Vector3(Mathf.Max(1f, size.width) / baseWidth,
                Mathf.Max(1f, size.height) / baseHeight, 1f);
        }

        public GameObject Preview(string map, RoomScreens.PreviewPanel tab)
        {
            var state = new RoomState
            {
                map = map, phase = "waiting", host = "preview-host",
                players = new[] { new RoomMember { id = "preview-host", name = "Chủ phòng (xem trước)", slot = 0 } },
                chat = Array.Empty<RoomMessage>()
            };
            Refresh(state, map, null, PreviewStatus, false);
            SetPanel(tab switch
            {
                RoomScreens.PreviewPanel.Search => Panel.Search,
                RoomScreens.PreviewPanel.Rules => Panel.Rules,
                RoomScreens.PreviewPanel.Equipment => Panel.Equipment,
                _ => Panel.Chat
            });
            Caption(readyButton, "Bắt đầu");
            voiceStatus.text = "Xem trước giao diện";
            readyButton.gameObject.SetActive(true);
            readyButton.interactable = false;
            ShowEquipment(new RoomEquipmentView
            {
                offers = new[]
                {
                    new RoomOffer { id = "flashlight", name = "Đèn pin", quantity = 5, carried = 2, canCarry = true },
                    new RoomOffer { id = "map", name = "Bản đồ", quantity = 2, carried = 1, canCarry = true }
                }
            });
            if (tab == RoomScreens.PreviewPanel.All)
            {
                sidebar.gameObject.SetActive(false);
                lower.gameObject.SetActive(false);
                var windows = new[] { chat, search, rules, equipment };
                for (int i = 0; i < windows.Length; i++)
                {
                    Place(windows[i], new Rect(24 + i * 392, 137, 376, 571), 360, 571);
                    windows[i].gameObject.SetActive(true);
                }
            }
            Canvas.ForceUpdateCanvases();
            return screen.gameObject;
        }

        public void OpenChat() => SetPanel(Panel.Chat);
        public void ClearMessage() => message.SetTextWithoutNotify("");

        private void SetPanel(Panel next)
        {
            panel = next;
            chat.gameObject.SetActive(next == Panel.Chat);
            search.gameObject.SetActive(next == Panel.Search);
            rules.gameObject.SetActive(next == Panel.Rules);
            equipment.gameObject.SetActive(next == Panel.Equipment);
            if (next == Panel.Search) searchNote.text = "Nhập URL/IP máy chủ và mã 6 số mà chủ phòng gửi.";
            UpdateJoin();
        }

        private void Digit(string digit)
        {
            if (roomCode.text.Length < 6) roomCode.text += digit;
        }

        private void UpdateJoin()
        {
            if (join != null)
                join.interactable = !actions.Busy && roomCode.text.Length == 6 &&
                    !string.IsNullOrWhiteSpace(roomAddress.text);
        }
        private void SendMessage() => actions.SendChat(message.text);

        public void Refresh(RoomState state, string selectedMap, string selectedTitle, string error, bool busy)
        {
            string map = state?.map ?? selectedMap;
            string room = state?.code;
            var level = content.FindLevel(map);
            string mapTitle = map == "Map003" ? "Map003" : state?.mapTitle ?? (map == selectedMap ? selectedTitle : null);
            mapId.text = state?.test == true ? $"{map} · PHÒNG KIỂM THỬ" : map;
            title.text = string.IsNullOrWhiteSpace(mapTitle) ? level?.title ?? map : mapTitle;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 18;
            title.resizeTextMaxSize = 36;
            bool privateRoom = actions.IsPrivateRoom(state);
            code.text = privateRoom ? "RIÊNG" : room ?? "------";
            copyInvite.gameObject.SetActive(state != null && !state.test && !privateRoom);
            if (displayedMap != map)
            {
                displayedMap = map;
                RebuildRules(level, map);
            }

            var players = state?.players ?? Array.Empty<RoomMember>();
            size.text = $"{players.Length} / 4 người";
            for (int i = 0; i < seatNames.Length; i++)
            {
                var player = Array.Find(players, value => value != null && value.slot == i);
                seatNames[i].text = player?.name ?? $"Vị trí {i + 1} · Trống";
                bool leader = player != null && player.id == state?.host;
                seatMic[i].text = player == null ? "" : leader ? "Chủ phòng" :
                    player.playerReady ? "Đã sẵn sàng" : player.voiceReady ? "Mic đã kết nối" : "Chưa sẵn sàng";
                seatMic[i].color = player?.playerReady == true ? accent : muted;
                bool editable = RoomScreens.CanEditBots(state) && (player == null || player.bot);
                botButtons[i].gameObject.SetActive(editable);
                botButtons[i].interactable=editable&&!busy;
                Caption(botButtons[i],player?.bot==true?"Gỡ bot":"Thêm bot");
                if(player?.bot==true) seatMic[i].text="BOT";
            }

            if (displayedRoom != room)
            {
                displayedRoom = room;
                if (state != null) roomCode.SetTextWithoutNotify("");
                ShowEquipment(null);
            }

            bool waiting = state?.phase == "waiting";
            bool host = RoomFlow.IsHost;
            chatNote.text = waiting ? "Tin nhắn chỉ hiện trong phòng chờ." : "Chat sẽ mở khi vào phòng chờ.";
            message.interactable = waiting && !busy;
            send.interactable = waiting && !busy;
            if (panel == Panel.Search)
                searchNote.text = string.IsNullOrEmpty(error)
                    ? "Nhập URL/IP máy chủ và mã 6 số mà chủ phòng gửi."
                    : error;
            reset.gameObject.SetActive(state?.phase == "result" && host);
            reset.interactable = !busy;
            soloRoom.gameObject.SetActive(state == null);
            soloRoom.interactable = !busy;
            hostRoom.gameObject.SetActive(state == null || (privateRoom && waiting));
            hostRoom.interactable = !busy;
            testRoom.gameObject.SetActive(PressurePump.Auth.AuthSession.IsAdmin && state?.test != true);
            testRoom.interactable = !busy;
            foreach (var entry in loadoutButtons) entry.button.interactable = entry.allowed && waiting && !busy;
            UpdateJoin();
            RefreshVoice(state, busy);
            status.text = !string.IsNullOrWhiteSpace(error) ? error :
                state == null ? (busy ? "Đang tạo phòng…" : "Tạo phòng hoặc nhập mã để tham gia.") :
                state.phase == "result" ? "Chờ chủ phòng mở lượt mới." :
                state.phase == "playing" ? "Đang chuyển vào màn chơi…" :
                privateRoom ? "Phòng riêng. Bạn có thể thêm bot rồi bấm Bắt đầu." :
                host ? (RoomScreens.GuestsReady(state) ? "Bấm Bắt đầu để vào trận." : "Đang chờ thành viên sẵn sàng.") :
                "Bấm Sẵn sàng rồi chờ chủ phòng bắt đầu.";
            RefreshMessages(waiting ? state.chat : Array.Empty<RoomMessage>());
        }

        private void ToggleBot(int slot)
        {
            var players = RoomFlow.State?.players ?? Array.Empty<RoomMember>();
            var choices = productCatalog?.Characters
                .Where(model => model != null && model.prefab != null && !string.IsNullOrWhiteSpace(model.id))
                .Select(model => model.id).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? Array.Empty<string>();
            var used = new HashSet<string>(players.Where(player => player != null)
                .Select(player => string.IsNullOrWhiteSpace(player.outfit) || player.outfit == "base"
                    ? MainHubCharacterCatalog.DefaultId : player.outfit), StringComparer.OrdinalIgnoreCase);
            var available = choices.Where(id => !used.Contains(id)).ToArray();
            if (available.Length == 0) available = choices;
            string outfit = available.Length > 0 ? available[UnityEngine.Random.Range(0, available.Length)] :
                MainHubCharacterCatalog.DefaultId;
            actions.ToggleBot(slot, outfit);
        }

        public void RefreshVoice(RoomState state, bool busy)
        {
            var voice = RoomVoice.Current;
            bool available = voice?.Available == true;
            mic.interactable = available && !busy && state?.phase == "waiting";
            Caption(mic, voice?.Consent == true ? "Tắt mic" : "Bật mic");
            voiceStatus.text = available
                ? (state?.phase == "waiting" && !voice.Consent ? "Mic tự bật khi vào trận." : voice.Status)
                : "Chưa cấu hình thoại Vivox.";
            bool waiting = state?.phase == "waiting";
            var local = Array.Find(state?.players ?? Array.Empty<RoomMember>(),
                player => player != null && !player.bot && player.id == RoomFlow.Me);
            bool host = local != null && state?.host == local.id;
            readyButton.gameObject.SetActive(waiting && local != null);
            Caption(readyButton, host ? "Bắt đầu" : local?.playerReady == true ? "Đã sẵn sàng" : "Sẵn sàng");
            readyButton.interactable = !busy && waiting && local != null &&
                (!host || RoomScreens.GuestsReady(state));
        }

        private void RefreshMessages(RoomMessage[] messages)
        {
            var display = messages.Select(line => $"{line.from}: {line.text}").ToArray();
            if (displayedMessages.SequenceEqual(display)) return;
            displayedMessages = display;
            while (lines.Count < display.Length)
                lines.Add(RowLabel(chatList, "", 16, content.lobbyText));
            for (int i = 0; i < lines.Count; i++)
            {
                lines[i].gameObject.SetActive(i < display.Length);
                if (i < display.Length) lines[i].text = display[i];
            }
            Canvas.ForceUpdateCanvases();
            chatScroll.verticalNormalizedPosition = 0f;
        }

        private void RebuildRules(RoundContent.Level level, string map)
        {
            ClearChildren(ruleList);
            var creatures = level?.creatures ?? Array.Empty<RoundContent.Creature>();
            int remaining = 24;
            for (int i = 0; i < creatures.Length && remaining > 0; i++)
            {
                var enemy = creatures[i];
                if (enemy == null || enemy.count <= 0) continue;
                int count = Mathf.Min(remaining, enemy.count);
                remaining -= count;
                string id = string.IsNullOrWhiteSpace(enemy.id) ? $"{map}-Q{i + 1:00}" : enemy.id;
                RowLabel(ruleList, string.IsNullOrWhiteSpace(enemy.label) ? id : enemy.label, 22, accent, true);
                RowLabel(ruleList, $"{id}  ·  {count} quái  ·  Kích thước ×{Mathf.Max(.15f, enemy.size):0.##}", 15, muted);
                AddPortrait(enemy);
                RowLabel(ruleList, string.IsNullOrWhiteSpace(enemy.lobbyBehavior) ? Behavior(enemy.huntRule) :
                    enemy.lobbyBehavior, 17, content.lobbyText);
            }
            if (!string.IsNullOrWhiteSpace(level?.hint)) RowLabel(ruleList, level.hint, 17, content.lobbyText);
            RowLabel(ruleList, "Mục tiêu", 20, accent, true);
            RowLabel(ruleList, map is "Map001" or "Map002"
                ? "Nhặt đủ ba chìa khóa để cổng tự mở rồi đưa mọi người còn sống tới lối thoát."
                : "Tìm đủ 3 chìa khóa, đến công tắc mở cổng rồi chạy tới lối thoát.", 17, content.lobbyText);
            if (map == "Map003")
                RowLabel(ruleList, "Khi bật công tắc, chờ bơm rút nước xong để cổng mở.", 16, muted);
            if (map == "Map003" && content.keysInChests) RowLabel(ruleList, "Dùng gậy mở rương để lấy chìa khóa.", 16, muted);
            RowLabel(ruleList, "Thắng", 19, accent, true);
            RowLabel(ruleList, "Ít nhất 1 người sống thoát ra và mọi người còn sống đều đã qua lối thoát.", 17, content.lobbyText);
            RowLabel(ruleList, "Thua", 19, accent, true);
            RowLabel(ruleList, "Cả đội bị loại hoặc hết 60 phút mà vẫn còn người sống chưa thoát.", 17, content.lobbyText);
            if (!string.IsNullOrWhiteSpace(level?.lobbyRules)) RowLabel(ruleList, level.lobbyRules, 16, muted);
            RowLabel(ruleList, "Trong trận chỉ dùng thoại.", 16, muted);
        }

        private void AddPortrait(RoundContent.Creature enemy)
        {
            var sprite = enemy.lobbyPortrait;
            var atlas = sprite == null ? Resources.Load<Texture2D>("LobbyPortraits/EnemyAtlas") : null;
            if (sprite == null && atlas == null) return;

            var frame = Box("Khung ảnh quái vật", ruleList, 0, 0, 324, 192);
            frame.gameObject.AddComponent<LayoutElement>().preferredHeight = 192;
            var background = frame.gameObject.AddComponent<Image>();
            background.color = Color.Lerp(surface, Color.black, .54f);
            background.raycastTarget = false;
            if (sprite != null)
            {
                var rect = Box("Ảnh tùy chỉnh", frame, 0, 0, 324, 192);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var portrait = rect.gameObject.AddComponent<Image>();
                portrait.sprite = sprite;
                portrait.preserveAspect = true;
                portrait.raycastTarget = false;
                return;
            }

            int column = (int)enemy.huntRule;
            float imageWidth = 192f * (atlas.width / 3f) / atlas.height;
            var tile = Box("Ảnh minh họa", frame, 0, 0, imageWidth, 192);
            tile.anchorMin = tile.anchorMax = tile.pivot = new Vector2(.5f, .5f);
            tile.anchoredPosition = Vector2.zero;
            var image = tile.gameObject.AddComponent<RawImage>();
            image.texture = atlas;
            image.uvRect = new Rect(column / 3f + .008f, 0f, 1f / 3f - .016f, 1f);
            image.raycastTarget = false;
        }

        public void Dispose()
        {
            if (screen != null) UnityEngine.Object.Destroy(screen.gameObject);
        }

        private static string Behavior(HuntRule rule) => rule switch
        {
            HuntRule.Sound => "Tiến đến nơi phát ra tiếng động. Di chuyển nhẹ và đổi vị trí sau khi gây tiếng.",
            HuntRule.SightAndSound => "Ưu tiên người gần nhất nhìn thấy. Khi chưa thấy ai, quái tìm đến vị trí phát tiếng động.",
            _ => "Chỉ bắt đầu săn sau khi có người tới gần trong phòng tối. Đứng yên khi có người nhìn và áp sát khi khuất tầm mắt."
        };

        public void ShowEquipment(RoomEquipmentView data)
        {
            float position = data == null || equipmentList.childCount == 0 ? 1f : equipmentScroll.verticalNormalizedPosition;
            ClearChildren(equipmentList);
            loadoutButtons.Clear();
            var offers = data?.offers ?? Array.Empty<RoomOffer>();
            long inBag = offers.Where(item => item != null).Sum(item => (long)Mathf.Max(0, item.quantity - item.carried));
            long carried = offers.Where(item => item != null).Sum(item => (long)item.carried);
            equipmentTotals.text = $"Trong túi: {inBag:N0} món\nMang theo: {carried:N0} món";
            if (data == null)
            {
                RowLabel(equipmentList, "Chọn Trang bị mang theo để tải túi đồ.", 16, muted);
                return;
            }
            if (offers.Length == 0) RowLabel(equipmentList, "Túi đồ của bạn đang trống.", 16, muted);

            foreach (var item in offers)
            {
                if (item == null) continue;
                var row = PanelBox("Vật phẩm", equipmentList, 0, 0, 317, 114);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 114;
                AddItemIcon(row, item.id);
                Label(row, "Tên vật phẩm", 86, 8, 215, 29, item.name, 18, content.lobbyText, bold: true);
                int remaining = Mathf.Max(0, item.quantity - item.carried);
                Label(row, "Số lượng", 86, 37, 220, 24,
                    $"Trong túi {remaining:N0}  ·  Mang {item.carried:N0}", 14, muted);

                if (item.canCarry)
                {
                    var minus = ActionButton(row, "−", 86, 68, 42, 33, () => actions.ChangeCarried(item.id, -1));
                    var plus = ActionButton(row, "+", 134, 68, 42, 33, () => actions.ChangeCarried(item.id, 1));
                    loadoutButtons.Add((minus, item.carried > 0));
                    loadoutButtons.Add((plus, remaining > 0 && item.carried < 99));
                }
                else Label(row, "Không hỗ trợ", 86, 68, 214, 26, "Chưa dùng được trong trận", 13, muted);
            }
            Canvas.ForceUpdateCanvases();
            equipmentScroll.verticalNormalizedPosition = position;
        }

        private void AddItemIcon(RectTransform row, string id)
        {
            var sprite = SharedMapItems.Find(id)?.icon ?? productCatalog?.FindProduct(id)?.thumbnail;
            if (sprite == null) sprite = content.Find(id)?.icon;
            var rect = Box("Ảnh vật phẩm", row, 8, 16, 68, 68);
            if (sprite != null)
            {
                var icon = rect.gameObject.AddComponent<Image>();
                icon.sprite = sprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            else if (itemAtlas != null)
            {
                int index = id?.Trim().ToLowerInvariant() switch
                {
                    "flashlight" => 0, "phone" => 1, "stick" => 2, "slippers" => 3, "map" => 4, _ => 5
                };
                var icon = rect.gameObject.AddComponent<RawImage>();
                icon.texture = itemAtlas;
                icon.uvRect = new Rect(index % 3 / 3f + .008f, (index < 3 ? .5f : 0f) + .01f, 1f / 3f - .016f, .48f);
                icon.raycastTarget = false;
            }
        }

        private ScrollRect Scroll(RectTransform parent, float x, float y, float w, float h, out RectTransform list)
        {
            var area = Box("Vùng cuộn", parent, x, y, w, h);
            var viewport = Box("Vùng nhìn", area, 0, 0, w, h);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            list = Box("Nội dung", viewport, 0, 0, w, h);
            list.anchorMin = new Vector2(0, 1);
            list.anchorMax = Vector2.one;
            list.sizeDelta = Vector2.zero;
            var group = list.gameObject.AddComponent<VerticalLayoutGroup>();
            group.spacing = 8;
            group.padding = new RectOffset(0, 7, 0, 12);
            group.childControlHeight = group.childControlWidth = true;
            group.childForceExpandHeight = false;
            var fit = list.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 33;
            return scroll;
        }

        private Text RowLabel(RectTransform parent, string value, int size, Color color, bool bold = false) =>
            Label(parent, "Dòng thông tin", 0, 0, 320, 29, value, size, color, bold: bold);

        private InputField Input(RectTransform parent, string name, float x, float y, float w, float h, int limit, string placeholder)
        {
            var area = PanelBox(name, parent, x, y, w, h);
            var field = area.gameObject.AddComponent<InputField>();
            field.targetGraphic = area.GetComponent<Image>();
            field.textComponent = Label(area, "Nội dung", 10, 0, w - 20, h, "", 18, content.lobbyText);
            field.placeholder = Label(area, "Gợi ý nhập", 10, 0, w - 20, h, placeholder, 16, muted);
            field.characterLimit = limit;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        private Button ActionButton(RectTransform parent, string name, float x, float y, float w, float h,
            Action click, bool primary = false)
        {
            var rect = Box(name, parent, x, y, w, h);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = primary ? accent : Color.Lerp(surface, accent, .19f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            Label(rect, "Nhãn", 5, 0, w - 10, h, name, h > 60 ? 29 : 17,
                primary ? surface : content.lobbyText, TextAnchor.MiddleCenter, true);
            button.onClick.AddListener(() => { if (!actions.Busy) click(); });
            return button;
        }

        private static void Caption(Button button, string value) => button.GetComponentInChildren<Text>(true).text = value;

        private Text Label(RectTransform parent, string name, float x, float y, float w, float h,
            string value, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
        {
            var text = Box(name, parent, x, y, w, h).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private RectTransform PanelBox(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = Box(name, parent, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = surface;
            return rect;
        }

        private void Bar(Transform parent, float x, float y, float width, float height)
        {
            var bar = Box("Viền nhấn", parent, x, y, width, height).gameObject.AddComponent<Image>();
            bar.color = accent;
            bar.raycastTarget = false;
        }

        private static RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
        {
            var part = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            part.SetParent(parent, false);
            part.anchorMin = part.anchorMax = part.pivot = new Vector2(0f, 1f);
            part.anchoredPosition = new Vector2(x, -y);
            part.sizeDelta = new Vector2(w, h);
            return part;
        }

        private static void ClearChildren(Transform parent)
        {
            foreach (Transform child in parent)
            {
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }
    }
}

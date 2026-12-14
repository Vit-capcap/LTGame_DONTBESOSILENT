using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PressurePump.Hub
{
    public sealed partial class MainHubController
    {
        [Serializable]
        private sealed class MatchPlayerRow
        {
            public GameObject root;
            public Text name, type, status, mission;
        }

        [SerializeField, HideInInspector] private RectTransform matchDetailsRoot;
        [SerializeField, HideInInspector] private Text matchSummary, matchDetailsMessage;
        [SerializeField, HideInInspector] private MatchPlayerRow[] matchPlayerRows;
        [SerializeField, HideInInspector] private Button matchDetailsCloseButton;
        private int matchDetailsRequest;

        private void BakeMatchDetails()
        {
            matchDetailsRoot = Box("Chi tiết trận", contents, 0, 0, 1600, 900);
            ImageOn(matchDetailsRoot, backdrop, true);
            var card = Window("Kết quả trận", 280, 152, 1040, 597, matchDetailsRoot);
            matchSummary = Label(card, "Tóm tắt", 30, 105, 980, 74, "", bodySize + 2, text);
            Label(card, "Người chơi", 30, 203, 354, 26, "Người chơi", bodySize, muted, bold: true);
            Label(card, "Loại", 401, 203, 145, 26, "Loại", bodySize, muted, bold: true);
            Label(card, "Trạng thái", 557, 203, 199, 26, "Trạng thái", bodySize, muted, bold: true);
            Label(card, "Nhiệm vụ trong trận", 768, 203, 242, 26, "Nhiệm vụ trong trận", bodySize, muted, bold: true);

            matchPlayerRows = new MatchPlayerRow[4];
            for (int i = 0; i < matchPlayerRows.Length; i++)
            {
                var row = Box("Người tham gia", card, 30, 237 + i * 58, 980, 48);
                DefinePanel(row, surface, border);
                matchPlayerRows[i] = new MatchPlayerRow
                {
                    root = row.gameObject,
                    name = Label(row, "Tên", 13, 0, 342, 48, "", bodySize + 1, text, bold: true),
                    type = Label(row, "Loại", 371, 0, 145, 48, "", bodySize, muted),
                    status = Label(row, "Trạng thái", 527, 0, 199, 48, "", bodySize, text),
                    mission = Label(row, "Nhiệm vụ", 738, 0, 224, 48, "", bodySize, accent)
                };
            }

            matchDetailsMessage = Label(card, "Thông báo", 30, 477, 980, 35, "", bodySize, muted);
            matchDetailsCloseButton = ButtonAt(card, "Về lịch sử", 780, 525, 230, 49, false, null);
            CloseMatchDetails();
        }

        private void OpenMatchDetails(HubMatchRow match)
        {
            if (!KeepClient(api) || string.IsNullOrWhiteSpace(match.matchId)) return;
            int request = ++matchDetailsRequest;
            var map = Array.Find(maps ?? Array.Empty<MapCard>(), item => item != null && item.id == match.map);
            var duration = TimeSpan.FromSeconds(match.durationSeconds);
            string date = DateTimeOffset.TryParse(match.playedAt, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var played) ? played.ToLocalTime().ToString("dd/MM/yyyy HH:mm") : "—";
            string mission = match.hasMission ? (match.missionPassed ? "  ·  Nhiệm vụ của bạn: Đạt" : "  ·  Nhiệm vụ của bạn: Chưa đạt") : "";
            matchSummary.text = $"{map?.title ?? match.map}  ·  {(match.won ? "Thoát thành công" : "Chưa thoát")}\n" +
                $"{date}  ·  {(int)duration.TotalMinutes:00}:{duration.Seconds:00}  ·  +{match.reward:N0} xu{mission}";
            ShowMatchPlayers(null, "Đang tải danh sách người tham gia…");
            Bind(matchDetailsCloseButton, CloseMatchDetails);
            matchDetailsRoot.gameObject.SetActive(true);
            var client = api;
            StartCoroutine(client.ReadMatch(match.matchId, (details, error) =>
            {
                if (request != matchDetailsRequest || !KeepClient(client)) return;
                ShowMatchPlayers(details?.players, error ?? "Trận này chưa có danh sách người tham gia được lưu.");
            }));
        }

        private void ShowMatchPlayers(HubMatchParticipant[] players, string emptyMessage)
        {
            var ordered = (players ?? Array.Empty<HubMatchParticipant>()).Where(player => player != null)
                .OrderBy(player => player.slot).Take(matchPlayerRows.Length).ToArray();
            for (int i = 0; i < matchPlayerRows.Length; i++)
            {
                var row = matchPlayerRows[i];
                row.root.SetActive(i < ordered.Length);
                if (i >= ordered.Length) continue;
                var player = ordered[i];
                row.name.text = player.name;
                row.type.text = player.bot ? "Người máy" : "Người chơi";
                row.status.text = player.dead ? "Bị loại" : player.exited ? "Đã thoát" : "Chưa thoát";
                row.mission.text = player.missionPassed ? "Đạt" : "Chưa đạt";
            }
            matchDetailsMessage.text = ordered.Length == 0 ? emptyMessage : "";
        }

        private void CloseMatchDetails()
        {
            matchDetailsRequest++;
            if (matchDetailsRoot != null) matchDetailsRoot.gameObject.SetActive(false);
        }
    }
}

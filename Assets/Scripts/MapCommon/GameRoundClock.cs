using UnityEngine;

internal static class GameRoundClock
{
    internal const int Duration = 60 * 60;
    internal const int WarningAt = 55 * 60;
    internal const string Warning = "Sắp hết thời gian. Hãy tìm cửa thoát!";
    internal static readonly Color WarningColor = new Color(1f, .30f, .30f);
    internal static bool IsWarning(int elapsed) => elapsed >= WarningAt && elapsed < Duration;
}

using UnityEngine;

public partial class Map003
{
    public int RoundTimeLimit => GameRoundClock.Duration;
    internal int SoloElapsed => RoundTimeLimit - SoloRemaining;
    internal int SoloRemaining => Mathf.Clamp(RoundTimeLimit-Mathf.FloorToInt(Time.time-localRoundStarted),0,RoundTimeLimit);
    internal bool SoloTimeExpired => !Escaped && SoloRemaining==0;
    internal static string FormatTime(int seconds)
    {
        seconds=Mathf.Max(0,seconds);
        return $"{seconds/60:00}:{seconds%60:00}";
    }
}

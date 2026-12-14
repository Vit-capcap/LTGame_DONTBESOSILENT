using System;
using UnityEngine;

namespace PressurePump.Auth
{
    [Serializable]
    public sealed class PlayerProfile
    {
        public string userId;
        public string email;
        public string displayName;
        public long coins;
        public string role;
    }

    [Serializable]
    internal sealed class AuthTokens
    {
        public string accessToken;
        public string refreshToken;
        public int expiresIn;
    }

    public static class AuthSession
    {
        public static PlayerProfile Current { get; internal set; }
        public static string AccessToken { get; private set; }
        public static string ServerUrl { get; private set; }
        internal static string RefreshToken { get; private set; }
        internal static DateTime ExpiresAt { get; private set; }
        public static int Revision { get; private set; }
        public static bool IsSignedIn => Current != null && !string.IsNullOrEmpty(AccessToken);
        public static bool Matches(int revision, string userId) =>
            revision == Revision && IsSignedIn && !string.IsNullOrEmpty(userId) &&
            string.Equals(userId, Current.userId, StringComparison.OrdinalIgnoreCase);

        public static bool IsAdmin => IsSignedIn && string.Equals(Current.role, "admin", StringComparison.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            Revision++;
            Current = null;
            AccessToken = null;
            ServerUrl = null;
            RefreshToken = null;
            ExpiresAt = default;
        }

        internal static bool Save(AuthTokens tokens, string serverUrl)
        {
            if (tokens == null || string.IsNullOrWhiteSpace(tokens.accessToken) ||
                string.IsNullOrWhiteSpace(tokens.refreshToken) || tokens.expiresIn <= 0)
                return false;

            AccessToken = tokens.accessToken;
            ServerUrl = serverUrl;
            RefreshToken = tokens.refreshToken;
            ExpiresAt = DateTime.UtcNow.AddSeconds(tokens.expiresIn);
            return true;
        }
    }
}

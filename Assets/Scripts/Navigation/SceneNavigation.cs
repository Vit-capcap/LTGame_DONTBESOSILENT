using System;
using System.IO;
using PressurePump.Auth;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PressurePump.Navigation
{
    public enum GameScene { Auth, MainHub, Lobby, Result, Admin, Map001, Map002, Map003 }

    [CreateAssetMenu(fileName = "SceneNavigation", menuName = "Game/Scene Navigation")]
    public sealed class SceneNavigation : ScriptableObject
    {
        [Tooltip("Nhập tên scene hoặc đường dẫn Assets/.../TenScene.unity.")]
        [SerializeField] private string auth = "Auth";
        [SerializeField] private string mainHub = "MainHub";
        [SerializeField] private string lobby = "Lobby";
        [SerializeField] private string result = "Result";
        [SerializeField] private string admin = "Admin";
        [SerializeField] private string map001 = "Map001";
        [SerializeField] private string map002 = "Map002";
        [SerializeField] private string map003 = "Map003";

        private static SceneNavigation settings;
        private static AsyncOperation pending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeState()
        {
            settings = null;
            pending = null;
        }

        public static string SceneName(GameScene destination)
        {
            if (settings == null)
            {
                settings = Resources.Load<SceneNavigation>("SceneNavigation");
                if (settings == null)
                    settings = CreateInstance<SceneNavigation>();
            }

            return destination switch
            {
                GameScene.Auth => settings.auth,
                GameScene.MainHub => settings.mainHub,
                GameScene.Lobby => settings.lobby,
                GameScene.Result => settings.result,
                GameScene.Admin => settings.admin,
                GameScene.Map001 => settings.map001,
                GameScene.Map002 => settings.map002,
                GameScene.Map003 => Map003SceneName(settings.map003),
                _ => ""
            };
        }

        private static string Map003SceneName(string configured)
        {
            if (string.IsNullOrWhiteSpace(configured)) return "Map003";
            string name = Path.GetFileNameWithoutExtension(configured.Trim().Replace('\\', '/'));
            return string.Equals(name, "Map003", StringComparison.OrdinalIgnoreCase) ? configured : "Map003";
        }

        public static string MapSceneName(string mapId, string customScene = null) => mapId switch
        {
            "Map001" => SceneName(GameScene.Map001),
            "Map002" => SceneName(GameScene.Map002),
            "Map003" => SceneName(GameScene.Map003),
            _ => customScene
        };

        public static bool TryGo(GameScene destination, out string error)
        {
            if (destination != GameScene.Auth && !AuthSession.IsSignedIn)
            {
                error = "Cần đăng nhập trước khi chuyển scene.";
                return false;
            }
            if (destination == GameScene.Admin && !AuthSession.IsAdmin)
            {
                error = "Tài khoản hiện tại không có quyền mở scene Admin.";
                return false;
            }

            string scene = SceneName(destination);
            if (string.IsNullOrWhiteSpace(scene))
            {
                error = $"Chưa đặt scene {destination} trong SceneNavigation.";
                return false;
            }
            if (pending != null && !pending.isDone)
            {
                error = "Game đang chuyển scene.";
                return false;
            }

            string target = scene.Trim().Replace('\\', '/');
            bool matchPath = target.Contains("/");
            if (matchPath && !Path.HasExtension(target))
                target += ".unity";

            int index = -1;
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                string candidate = matchPath ? path : Path.GetFileNameWithoutExtension(path);
                string expected = matchPath ? target : Path.GetFileNameWithoutExtension(target);
                if (!string.Equals(candidate, expected, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (index >= 0)
                {
                    error = $"Có nhiều scene tên '{scene}'. Hãy nhập đường dẫn đầy đủ trong SceneNavigation.";
                    return false;
                }
                index = i;
            }
            if (index < 0 || !Application.CanStreamedLevelBeLoaded(index))
            {
                error = $"Chưa bật scene '{scene}' trong Scene List của Build Profile đang chạy.";
                return false;
            }
            if (SceneManager.GetActiveScene().buildIndex == index)
            {
                error = $"Scene '{scene}' đã mở.";
                return false;
            }

            try
            {
                pending = SceneManager.LoadSceneAsync(index, LoadSceneMode.Single);
                if (pending != null)
                {
                    error = null;
                    return true;
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }

            error = $"Không mở được scene '{scene}'. Kiểm tra Console của Unity.";
            return false;
        }
    }
}

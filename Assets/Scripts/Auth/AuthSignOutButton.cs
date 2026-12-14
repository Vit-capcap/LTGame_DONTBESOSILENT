using System.Collections;
using UnityEngine;
using PressurePump.Navigation;

namespace PressurePump.Auth
{
    public sealed class AuthSignOutButton : MonoBehaviour
    {
        private bool busy;

        // Có thể gán trực tiếp vào On Click của một Button ở MainHub hoặc Admin.
        public void SignOut()
        {
            if (!busy)
                ReturnToAuth();
        }

        public void SignOutAllDevices()
        {
            if (busy)
                return;
            if (string.IsNullOrEmpty(AuthSession.ServerUrl))
            {
                ReturnToAuth();
                return;
            }
            StartCoroutine(Revoke());
        }

        private IEnumerator Revoke()
        {
            busy = true;
            var api = new AuthApiClient(AuthSession.ServerUrl);
            yield return api.SignOutAllDevices(error =>
            {
                busy = false;
                if (error == null)
                    ReturnToAuth();
                else
                    Debug.LogWarning(error, this);
            });
        }

        private void ReturnToAuth()
        {
            AuthSession.Clear();
            if (!SceneNavigation.TryGo(GameScene.Auth, out string error))
                Debug.LogWarning(error, this);
        }
    }
}

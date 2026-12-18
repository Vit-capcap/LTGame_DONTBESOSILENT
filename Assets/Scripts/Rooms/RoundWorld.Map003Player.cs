using PressurePump.Player;
using UnityEngine;

namespace PressurePump.Rooms
{
    public sealed partial class RoundWorld
    {
        private WorkerMotor CreateMap003Player(RoomMember member, Vector3 position, Quaternion facing)
        {
            var player = BuildMap003Avatar(member);
            if (player == null) player = CreateMap003StandIn(member);
            player.SetActive(false);
            player.transform.SetParent(transform, false);
            player.transform.SetPositionAndRotation(position, facing);

            var controller = player.AddComponent<CharacterController>();
            controller.radius = .33f;
            controller.height = Mathf.Max(.7f, PlayerMovementCharaters.Current.standHeight);
            controller.center = Vector3.up * (controller.height * .5f);
            controller.stepOffset = .23f;

            var eye = new GameObject("Camera người chơi Map003", typeof(Camera), typeof(AudioListener));
            eye.transform.SetParent(player.transform, false);
            eye.transform.localPosition = Vector3.up * (controller.height * .91f);
            eye.tag = "MainCamera";
            var camera = eye.GetComponent<Camera>();
            camera.fieldOfView = 70f;
            camera.nearClipPlane = .07f;

            var worker = player.AddComponent<WorkerMotor>();
            worker.Configure(player.GetComponent<WorkerAnimations>(), camera);
            player.SetActive(true);
            return worker;
        }

        private static GameObject CreateMap003StandIn(RoomMember member)
        {
            var root = new GameObject(member.name ?? "Người chơi Map003");
            Color color = member.bot ? new Color(.34f, .59f, .56f) : new Color(.54f, .42f, .31f);
            var body = Fallback(PrimitiveType.Capsule, color);
            body.name = "Mô hình nhân vật tạm";
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(.64f, .84f, .64f);
            body.transform.localPosition = Vector3.up * .84f;
            return root;
        }
    }
}

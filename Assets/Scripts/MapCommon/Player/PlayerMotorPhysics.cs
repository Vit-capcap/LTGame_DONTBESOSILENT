using UnityEngine;

namespace PressurePump.Player
{
    internal static class PlayerMotorPhysics
    {
        internal static CollisionFlags MoveWithCollisions(CharacterController body, Vector3 displacement)
        {
            // Giữ mỗi lượt quét ngắn kể cả khi tốc độ cao hoặc có một khung hình chậm.
            const float maxStep=.15f;
            const int maxSteps=32;
            displacement=Vector3.ClampMagnitude(displacement,maxStep*maxSteps);
            int steps=Mathf.Max(1,Mathf.CeilToInt(displacement.magnitude/maxStep));
            Vector3 step=displacement/steps;
            CollisionFlags flags=CollisionFlags.None;
            for(int i=0;i<steps;i++)
            {
                CollisionFlags hit=body.Move(step);
                flags|=hit;
                if(step.y>0&&(hit&CollisionFlags.Above)!=0) step.y=0;
            }
            return flags;
        }

        internal static void Resize(CharacterController body, float height) { body.height=height; body.center=Vector3.up*height*.5f; }
        internal static bool CanStand(CharacterController body, float height)
        {
            Vector3 at=body.transform.position;
            return !Physics.SphereCast(at+Vector3.up*(body.height-body.radius),body.radius*.85f,
                Vector3.up,out _,height-body.height,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }
    }
}

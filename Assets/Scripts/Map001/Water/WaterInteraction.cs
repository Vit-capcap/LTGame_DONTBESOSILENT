using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class WaterInteraction : MonoBehaviour
{
    // =====================================================
    // 1. WATER CONNECTION
    // =====================================================

    [Header("WATER CONNECTION")]
    public WaterController waterController;
    public WaterRippleManager rippleManager;

    // =====================================================
    // 2. PLAYER SETTINGS
    // =====================================================

    [Header("PLAYER SETTINGS")]
    public string playerTag = "Player";

    [Min(0.05f)]
    public float playerRippleInterval = 0.35f;

    [Range(0f, 1f)]
    public float playerRippleStrength = 0.35f;

    [Min(0f)]
    public float minimumPlayerSpeed = 0.15f;

    // =====================================================
    // 3. OBJECT SETTINGS
    // =====================================================

    [Header("OBJECT SETTINGS")]
    [Range(0f, 1f)]
    public float objectSplashStrength = 1f;

    [Min(0f)]
    public float minimumObjectImpactSpeed = 0.5f;

    // =====================================================
    // 4. CHARACTER CONTROLLER SETTINGS
    // =====================================================

    [Header("CHARACTER CONTROLLER")]
    public bool supportCharacterController = true;

    // =====================================================
    // 5. INTERNAL DATA
    // =====================================================

    private WaterInteraction triggerTarget;

    internal void ForwardTo(WaterInteraction target) => triggerTarget = target;

    private class ObjectState
    {
        public float lastRippleTime;
    }

    private readonly Dictionary<Collider, ObjectState>
        trackedObjects = new Dictionary<Collider, ObjectState>();

    // =====================================================
    // 6. INITIALIZATION
    // =====================================================

    private void Awake()
    {
        FindWaterComponents();
    }

    private void FindWaterComponents()
    {
        if (waterController == null)
        {
            waterController =
                GetComponentInParent<WaterController>();
        }

        if (waterController == null)
        {
            waterController =
                FindAnyObjectByType<WaterController>();
        }

        if (rippleManager == null && waterController != null)
        {
            rippleManager =
                waterController.GetComponent<WaterRippleManager>();
        }

        if (rippleManager == null)
        {
            rippleManager =
                FindAnyObjectByType<WaterRippleManager>();
        }
    }

    // =====================================================
    // 7. OBJECT ENTER WATER
    // =====================================================

    private void OnTriggerEnter(Collider other)
    {
        if (triggerTarget != null && triggerTarget.isActiveAndEnabled)
        {
            triggerTarget.OnTriggerEnter(other);
            return;
        }

        if (other == null)
            return;

        if (IsPlayer(other))
            return;

        Rigidbody body = other.attachedRigidbody;

        float impactSpeed = 0f;

        if (body != null)
        {
            impactSpeed = body.linearVelocity.magnitude;
        }

        if (impactSpeed < minimumObjectImpactSpeed)
            return;

        Vector3 splashPosition =
            GetWaterSurfacePosition(
                other.ClosestPoint(other.transform.position)
            );

        EmitSplash(
            splashPosition,
            objectSplashStrength
        );
    }

    // =====================================================
    // 8. PLAYER STAYS IN WATER
    // =====================================================

    private void OnTriggerStay(Collider other)
    {
        if (triggerTarget != null && triggerTarget.isActiveAndEnabled)
        {
            triggerTarget.OnTriggerStay(other);
            return;
        }

        if (other == null)
            return;

        if (!IsPlayer(other))
            return;

        float speed = GetPlayerSpeed(other);

        if (speed < minimumPlayerSpeed)
            return;

        if (!trackedObjects.TryGetValue(
            other, out ObjectState state))
        {
            state = new ObjectState();

            trackedObjects.Add(other, state);
        }

        if (Time.time - state.lastRippleTime <
            playerRippleInterval)
        {
            return;
        }

        state.lastRippleTime = Time.time;

        Vector3 ripplePosition =
            GetWaterSurfacePosition(
                other.transform.position
            );

        EmitRipple(
            ripplePosition,
            playerRippleStrength
        );
    }

    // =====================================================
    // 9. PLAYER / OBJECT EXIT WATER
    // =====================================================

    private void OnTriggerExit(Collider other)
    {
        if (triggerTarget != null && triggerTarget.isActiveAndEnabled)
        {
            triggerTarget.OnTriggerExit(other);
            return;
        }

        if (other == null)
            return;

        trackedObjects.Remove(other);
    }

    // =====================================================
    // 10. PLAYER DETECTION
    // =====================================================

    private bool IsPlayer(Collider other)
    {
        if (other == null)
            return false;

        if (other.CompareTag(playerTag))
            return true;

        Rigidbody body = other.attachedRigidbody;

        if (body != null &&
            body.gameObject.CompareTag(playerTag))
        {
            return true;
        }

        if (supportCharacterController)
        {
            CharacterController controller =
                other.GetComponent<CharacterController>();

            if (controller == null)
            {
                controller =
                    other.GetComponentInParent<CharacterController>();
            }

            if (controller != null &&
                controller.gameObject.CompareTag(playerTag))
            {
                return true;
            }
        }

        return false;
    }

    // =====================================================
    // 11. PLAYER SPEED
    // =====================================================

    private float GetPlayerSpeed(Collider other)
    {
        Rigidbody body = other.attachedRigidbody;

        if (body != null)
            return body.linearVelocity.magnitude;

        if (supportCharacterController)
        {
            CharacterController controller =
                other.GetComponent<CharacterController>();

            if (controller == null)
            {
                controller =
                    other.GetComponentInParent<CharacterController>();
            }

            if (controller != null)
                return controller.velocity.magnitude;
        }

        return 0f;
    }

    // =====================================================
    // 12. WATER SURFACE POSITION
    // =====================================================

    private Vector3 GetWaterSurfacePosition(
        Vector3 sourcePosition)
    {
        float waterY = waterController != null
            ? waterController.transform.position.y +
              waterController.waterHeight
            : transform.position.y;

        return new Vector3(
            sourcePosition.x,
            waterY + 0.02f,
            sourcePosition.z
        );
    }

    // =====================================================
    // 13. EMIT RIPPLE
    // =====================================================

    private void EmitRipple(
        Vector3 position,
        float strength)
    {
        if (rippleManager == null)
            FindWaterComponents();

        if (rippleManager != null)
        {
            rippleManager.EmitRipple(
                position,
                strength
            );
        }
        else if (waterController != null)
        {
            waterController.EmitRipple(
                position,
                strength
            );
        }
    }

    // =====================================================
    // 14. EMIT SPLASH
    // =====================================================

    private void EmitSplash(
        Vector3 position,
        float strength)
    {
        if (rippleManager == null)
            FindWaterComponents();

        if (rippleManager != null)
        {
            rippleManager.EmitRipple(
                position,
                strength
            );
        }
        else
        {
            EmitRipple(position, strength);
        }
    }

    // =====================================================
    // 15. CLEANUP
    // =====================================================

    private void OnDisable()
    {
        trackedObjects.Clear();
    }
}

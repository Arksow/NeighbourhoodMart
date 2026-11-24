using UnityEngine;
using UnityEngine.InputSystem;

// Runs before movement so this frame's mouse turn sets the player's movement direction.
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(Camera))]
public sealed class CameraFollowTarget : MonoBehaviour
{
    [SerializeField] Transform target;
    [SerializeField] float rotationSensitivity = .15f;
    [SerializeField] float eyeHeightOffset = .1f;

    Transform head;
    CharacterController controller;
    InputAction look;
    float pitch;
    float idleEyeHeight;
    Vector3? fixedEyePosition;

    // Called by the scene setup tool to assign the player.
    public void SetTarget(Transform player)
    {
        target = player;
        // Also align immediately when the editor setup assigns the player.
        CacheTarget();
        FollowHead();
    }

    // Face the register on entry while leaving normal mouse look enabled.
    public void SetPitch(float degrees)
    {
        pitch = Mathf.Clamp(degrees, -80f, 80f);
        if (target != null)
        {
            FollowHead();
        }
    }

    // Use the steady eye height when anchoring the view for cashier mode.
    public void SetPositionLocked(bool locked)
    {
        fixedEyePosition = locked && target != null ? IdleEyePosition() : null;
        if (target != null)
        {
            FollowHead();
        }
    }

    // Cache the assigned player's head and input once the scene starts.
    void Start()
    {
        if (target == null)
        {
            return;
        }
        CacheTarget();
        CacheInputActions();
    }

    // Read the standing eye height and keep the player model out of the first-person view.
    void CacheTarget()
    {
        head = target.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
        controller = target.GetComponent<CharacterController>();
        idleEyeHeight = (head != null ? head.position.y - target.position.y : 1.6f) + eyeHeightOffset;
        Camera camera = GetComponent<Camera>();
        camera.nearClipPlane = .03f;
        camera.cullingMask &= ~LayerMask.GetMask("PlayerBody");
    }

    // PlayerInput owns these actions and their bindings in InputSystem_Actions.
    void CacheInputActions()
    {
        var actions = target.GetComponent<PlayerInput>().actions;
        look = actions.FindAction("Player/Look", true);
    }

    // Read mouse input before the movement controller's Update runs.
    void Update()
    {
        if (target == null || look == null)
        {
            return;
        }
        RotatePlayer();
    }

    // Follow after movement and animation have updated the head's position.
    void LateUpdate()
    {
        if (target != null)
        {
            FollowHead();
        }
    }

    // Horizontal mouse movement turns the body; vertical movement tilts only the view.
    void RotatePlayer()
    {
        Vector2 delta = look.ReadValue<Vector2>();
        target.Rotate(Vector3.up, delta.x * rotationSensitivity, Space.World);
        pitch = Mathf.Clamp(pitch - delta.y * rotationSensitivity, -80f, 80f);
    }

    // Keep the camera at eye height with no orbit distance or zoom mode.
    void FollowHead()
    {
        Quaternion rotation = Quaternion.Euler(pitch, target.eulerAngles.y, 0);
        transform.SetPositionAndRotation(fixedEyePosition ?? EyePosition(), rotation);
    }

    // While idle, follow the body position instead of the animated head bone.
    Vector3 EyePosition()
    {
        Vector3 velocity = controller != null ? controller.velocity : Vector3.zero;
        bool walking = velocity.x * velocity.x + velocity.z * velocity.z > .0004f;
        return walking && head != null
            ? head.position + Vector3.up * eyeHeightOffset
            : IdleEyePosition();
    }

    Vector3 IdleEyePosition() => target.position + Vector3.up * idleEyeHeight;

}

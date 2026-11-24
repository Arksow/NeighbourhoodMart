using UnityEngine;
using UnityEngine.InputSystem;

// Move the shopkeeper and update the locomotion animator from player input.
[RequireComponent(typeof(CharacterController), typeof(Animator), typeof(PlayerInput))]
public sealed class PlayerController : MonoBehaviour
{
    [SerializeField] float walkSpeed = 1.6f;
    [SerializeField] float jogSpeed = 3.4f;
    CharacterController controller;
    Animator animator;
    InputAction move;
    InputAction sprint;
    Vector2 movementInput;
    Vector3 movementDirection;
    bool jogging;
    bool movementBlocked;
    float verticalSpeed;
    float currentSpeed;
    public bool InCashierMode { get; private set; }
    static readonly int Speed = Animator.StringToHash("Speed");
    // Cache the components and input actions used throughout gameplay.
    void Awake()
    {
        CacheComponents();
        CacheInputActions();
    }

    // Movement comes from CharacterController; animation root motion stays disabled.
    void CacheComponents()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
    }

    // Read the shared input asset through this player's PlayerInput component.
    void CacheInputActions()
    {
        var playerInput = GetComponent<PlayerInput>();
        move = playerInput.actions.FindAction("Player/Move", true);
        sprint = playerInput.actions.FindAction("Player/Sprint", true);
    }

    // Move in the heading already set by the mouse look controller.
    void Update()
    {
        if (InCashierMode)
        {
            animator.SetFloat(Speed, 0f, .12f, Time.deltaTime);
            return;
        }

        ReadMovementInput();
        CalculateMovementDirection();
        ApplyGravity();
        MovePlayer();
        UpdateAnimation();
    }

    // Snap to the cashier marker and suspend both horizontal motion and gravity.
    public bool TryEnterCashier(Transform stand)
    {
        if (!controller.enabled || !CashierSpaceIsClear(stand))
        {
            return false;
        }

        InCashierMode = true;
        verticalSpeed = 0f;
        controller.enabled = false;
        transform.SetPositionAndRotation(stand.position, stand.rotation);
        controller.enabled = true;
        return true;
    }

    // Check the standing capsule, leaving a small margin for the floor and controller skin.
    bool CashierSpaceIsClear(Transform stand)
    {
        Vector3 scale = transform.lossyScale;
        float width = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float fullRadius = controller.radius * width;
        float radius = Mathf.Max(.01f, fullRadius - controller.skinWidth * width);
        float segment = Mathf.Max(0f, controller.height * Mathf.Abs(scale.y) * .5f - fullRadius);
        Vector3 center = stand.position + stand.rotation * Vector3.Scale(controller.center, scale);
        foreach (Collider hit in Physics.OverlapCapsule(center - Vector3.up * segment, center + Vector3.up * segment,
                     radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(transform))
            {
                return false;
            }
        }
        return true;
    }

    // Resume normal movement from the stand after leaving cashier mode.
    public void ExitCashier()
    {
        InCashierMode = false;
        verticalSpeed = 0f;
    }

    // Pause horizontal input when a modal menu is open.
    public void SetMovementBlocked(bool blocked)
    {
        movementBlocked = blocked;
    }

    // Clamp diagonal input and choose walking or jogging speed.
    void ReadMovementInput()
    {
        movementInput = movementBlocked ? Vector2.zero : Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
        jogging = sprint.IsPressed();
        currentSpeed = movementInput.magnitude * (jogging ? jogSpeed : walkSpeed);
    }

    // W/S move along the body heading; A/D strafe without turning the body.
    void CalculateMovementDirection()
    {
        movementDirection = transform.forward * movementInput.y + transform.right * movementInput.x;
    }

    // Keep the controller grounded and apply gravity while airborne.
    void ApplyGravity()
    {
        if (controller.isGrounded && verticalSpeed < 0)
        {
            verticalSpeed = -2f;
        }
        verticalSpeed += Physics.gravity.y * Time.deltaTime;
    }

    // Combine horizontal movement and gravity into one collision-aware move.
    void MovePlayer()
    {
        Vector3 velocity = movementDirection * (jogging ? jogSpeed : walkSpeed);
        velocity.y = verticalSpeed;
        controller.Move(velocity * Time.deltaTime);
    }

    // Blend between idle, walk and jog using the Animator Speed parameter.
    void UpdateAnimation()
    {
        animator.SetFloat(Speed, movementInput.magnitude * (jogging ? 2f : 1f), .12f, Time.deltaTime);
    }
}

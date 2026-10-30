using System;
using UnityEngine;

/// <summary>
/// Third-person movement on a CharacterController: camera-relative walk/sprint,
/// smooth turning toward the movement direction, and gravity.
/// Uses the legacy Input Manager.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Camera that movement is relative to. Defaults to Camera.main.")]
    [SerializeField] private Transform cameraTransform;

    [Header("Movement")]
    [Tooltip("3 m/s pairs with the walk clip (authored at 2 m/s) played at 1.5x.")]
    [SerializeField] private float walkSpeed = 3f;
    [SerializeField] private float sprintSpeed = 6.5f;
    [Tooltip("How fast planar speed changes, in units/sec².")]
    [SerializeField] private float acceleration = 20f;
    [SerializeField] private KeyCode sprintKey = KeyCode.LeftShift;

    [Header("Turning")]
    [Tooltip("Approximate time to finish a turn, in seconds.")]
    [SerializeField] private float turnSmoothTime = 0.1f;

    [Header("Gravity")]
    [SerializeField] private float gravity = -20f;
    [Tooltip("Small downward push while grounded so the controller stays on slopes and steps.")]
    [SerializeField] private float groundedStickForce = -2f;

    private CharacterController controller;
    private Vector3 planarVelocity;
    private float verticalVelocity;
    private float turnVelocity;

    /// <summary>Horizontal speed in units/sec, ignoring vertical motion.</summary>
    public float PlanarSpeed { get; private set; }

    public bool IsDead { get; private set; }
    public bool IsSprinting { get; private set; }
    /// <summary>When false, movement input is ignored (gravity still applies). Used for cutscenes.</summary>
    public bool InputEnabled { get; set; } = true;
    public float WalkSpeed => walkSpeed;
    public float SprintSpeed => sprintSpeed;

    /// <summary>Raised when Kill() takes effect.</summary>
    public event Action Killed;
    /// <summary>Raised after Revive() has moved the player and restored control.</summary>
    public event Action Revived;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    private void Update()
    {
        if (IsDead)
        {
            PlanarSpeed = 0f;
            return;
        }

        Vector3 moveDirection = InputEnabled ? ReadMoveDirection() : Vector3.zero;
        IsSprinting = InputEnabled && moveDirection.sqrMagnitude > 0.01f && Input.GetKey(sprintKey);
        float targetSpeed = IsSprinting ? sprintSpeed : walkSpeed;

        // Ease planar velocity toward the target so starts and stops aren't instant.
        // On a slide (e.g. ice) steering is reduced and an outside push is added.
        bool sliding = Time.time < slideUntil;
        float control = sliding ? slideControl : 1f;
        Vector3 targetVelocity = moveDirection * targetSpeed;
        planarVelocity = Vector3.MoveTowards(planarVelocity, targetVelocity, acceleration * control * Time.deltaTime);
        Vector3 push = sliding ? slidePush : Vector3.zero;

        if (moveDirection.sqrMagnitude > 0.01f)
        {
            float targetYaw = Mathf.Atan2(moveDirection.x, moveDirection.z) * Mathf.Rad2Deg;
            float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetYaw, ref turnVelocity, turnSmoothTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = groundedStickForce;
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 motion = planarVelocity + push + Vector3.up * verticalVelocity;
        controller.Move(motion * Time.deltaTime);

        // Measure what actually happened, so walking into a wall reads as slow.
        Vector3 actual = controller.velocity;
        actual.y = 0f;
        PlanarSpeed = actual.magnitude;
    }

    /// <summary>Input mapped onto the ground plane relative to the camera, length 0-1.</summary>
    private Vector3 ReadMoveDirection()
    {
        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        input = Vector2.ClampMagnitude(input, 1f);
        if (input.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        Transform reference = cameraTransform != null ? cameraTransform : transform;
        Vector3 forward = Vector3.ProjectOnPlane(reference.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(reference.right, Vector3.up).normalized;
        return forward * input.y + right * input.x;
    }

    private Vector3 slidePush;
    private float slideControl = 1f;
    private float slideUntil;

    /// <summary>True while an outside push (e.g. ice) is acting on the player.</summary>
    public bool IsSliding => Time.time < slideUntil;

    /// <summary>
    /// Pushes the player with a world-space velocity and reduces steering (0 = none, 1 = full)
    /// for <paramref name="hold"/> seconds. Call every physics step while the push should last.
    /// </summary>
    public void ApplySlide(Vector3 push, float control, float hold)
    {
        if (IsDead) return;
        push.y = 0f;
        slidePush = push;
        slideControl = Mathf.Clamp01(control);
        slideUntil = Time.time + hold;
    }

    /// <summary>Stops all movement and input until Revive is called.</summary>
    public void Kill()
    {
        if (IsDead) return;
        IsDead = true;
        IsSprinting = false;
        planarVelocity = Vector3.zero;
        verticalVelocity = 0f;
        PlanarSpeed = 0f;
        Killed?.Invoke();
    }

    /// <summary>Teleports the player to <paramref name="position"/> and restores control.</summary>
    public void Revive(Vector3 position)
    {
        // A CharacterController overrides transform changes while enabled.
        controller.enabled = false;
        transform.position = position;
        controller.enabled = true;

        planarVelocity = Vector3.zero;
        verticalVelocity = 0f;
        turnVelocity = 0f;
        PlanarSpeed = 0f;
        slideUntil = 0f;
        IsDead = false;
        Revived?.Invoke();
    }
}

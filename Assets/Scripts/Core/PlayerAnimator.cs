using UnityEngine;

/// <summary>
/// Drives the Starter Assets third-person Animator Controller from our PlayerController.
/// Sits on the character model, next to its Animator.
///
/// Speed: the controller's blend tree has Idle at 0, Walk at 2 and Run at 6. Our movement
/// speeds differ, so planar speed is remapped piecewise: 0 → idle, walkSpeed → pure walk,
/// sprintSpeed → pure run.
/// Death: Kill() sets FreeFall, which sends the controller to its InAir (falling) state.
/// Also receives the clips' OnFootstep / OnLand animation events.
/// </summary>
[RequireComponent(typeof(Animator))]
public class PlayerAnimator : MonoBehaviour
{
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int FreeFallId = Animator.StringToHash("FreeFall");
    private static readonly int JumpId = Animator.StringToHash("Jump");

    [SerializeField] private PlayerController player;

    [Header("Blend tree mapping")]
    [Tooltip("Blend tree threshold of the walk clip.")]
    [SerializeField] private float walkBlendValue = 2f;
    [Tooltip("Blend tree threshold of the run clip.")]
    [SerializeField] private float runBlendValue = 6f;
    [SerializeField] private float speedDampTime = 0.1f;

    [Header("Playback rate (reduces foot sliding)")]
    [SerializeField] private bool matchPlaybackToSpeed = true;
    [Tooltip("Ground speed the walk clip was authored for, in m/s.")]
    [SerializeField] private float walkClipSpeed = 2f;
    [Tooltip("Ground speed the run clip was authored for, in m/s.")]
    [SerializeField] private float runClipSpeed = 5.335f;
    [SerializeField] private float minPlaybackRate = 0.75f;
    [SerializeField] private float maxPlaybackRate = 1.5f;

    [Header("Crouch (procedural, Humanoid IK on the idle/walk clips)")]
    [Tooltip("How far the hips drop when fully crouched, in metres.")]
    [SerializeField] private float crouchDepth = 0.42f;
    [Tooltip("Forward lean of the torso when fully crouched, in degrees.")]
    [SerializeField] private float crouchLean = 20f;
    [Tooltip("How far in front of the hips the knees are pushed.")]
    [SerializeField] private float kneeForward = 0.55f;
    [Tooltip("How wide apart the knees sit.")]
    [SerializeField] private float kneeSpread = 0.14f;
    [Tooltip("How strongly the head stays level to look ahead while leaning.")]
    [Range(0f, 1f)] [SerializeField] private float keepHeadLevel = 0.8f;

    [Header("Footsteps")]
    [SerializeField] private AudioClip[] footstepClips;
    [SerializeField] private AudioClip landClip;
    [Range(0f, 1f)]
    [SerializeField] private float footstepVolume = 0.5f;

    private Animator animator;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        if (player == null) player = GetComponentInParent<PlayerController>();
        ResetParameters();
    }

    private void OnEnable()
    {
        if (player == null) return;
        player.Killed += OnKilled;
        player.Revived += OnRevived;
    }

    private void OnDisable()
    {
        if (player == null) return;
        player.Killed -= OnKilled;
        player.Revived -= OnRevived;
    }

    private void Update()
    {
        if (player == null || player.IsDead) return;

        float speed = player.PlanarSpeed;
        animator.SetFloat(SpeedId, SpeedToBlend(speed), speedDampTime, Time.deltaTime);
        animator.SetFloat(MotionSpeedId, matchPlaybackToSpeed ? PlaybackRate(speed) : 1f);
    }

    /// <summary>Maps planar speed onto the blend tree so walk and sprint land on their clips exactly.</summary>
    private float SpeedToBlend(float speed)
    {
        float walk = Mathf.Max(0.01f, player.WalkSpeed);
        float sprint = Mathf.Max(walk + 0.01f, player.SprintSpeed);

        if (speed <= walk)
            return Mathf.Lerp(0f, walkBlendValue, speed / walk);
        return Mathf.Lerp(walkBlendValue, runBlendValue, Mathf.InverseLerp(walk, sprint, speed));
    }

    /// <summary>Speeds the clips up or down so the feet roughly keep pace with the ground.</summary>
    private float PlaybackRate(float speed)
    {
        float walk = Mathf.Max(0.01f, player.WalkSpeed);
        float sprint = Mathf.Max(walk + 0.01f, player.SprintSpeed);
        float walkRate = walk / walkClipSpeed;
        float runRate = sprint / runClipSpeed;

        // MotionSpeed scales the whole blend state, idle included, so fade the
        // adjustment in from normal speed at a standstill.
        float rate = speed <= walk
            ? Mathf.Lerp(1f, walkRate, speed / walk)
            : Mathf.Lerp(walkRate, runRate, Mathf.InverseLerp(walk, sprint, speed));
        return Mathf.Clamp(rate, minPlaybackRate, maxPlaybackRate);
    }

    /// <summary>
    /// There is no crouch clip in Starter Assets or the character pack, so the crouch is built here:
    /// the hips drop and the torso leans while the feet stay where the idle/walk clip put them, which
    /// bends the knees (pushed forward by IK hints). The head keeps looking ahead. Needs IK Pass on the
    /// base layer of the Animator Controller.
    /// </summary>
    private void OnAnimatorIK(int layerIndex)
    {
        if (player == null) return;
        float c = player.CrouchAmount;
        if (c <= 0.001f) return;

        // Animated foot goals (on the ground), read before the body moves.
        Vector3 leftFoot = animator.GetIKPosition(AvatarIKGoal.LeftFoot);
        Vector3 rightFoot = animator.GetIKPosition(AvatarIKGoal.RightFoot);
        Quaternion leftRot = animator.GetIKRotation(AvatarIKGoal.LeftFoot);
        Quaternion rightRot = animator.GetIKRotation(AvatarIKGoal.RightFoot);

        Transform t = transform;
        float eased = c * c * (3f - 2f * c);
        animator.bodyPosition -= Vector3.up * (crouchDepth * eased);
        animator.bodyRotation = Quaternion.AngleAxis(crouchLean * eased, t.right) * animator.bodyRotation;

        animator.SetIKPosition(AvatarIKGoal.LeftFoot, leftFoot);
        animator.SetIKPosition(AvatarIKGoal.RightFoot, rightFoot);
        animator.SetIKRotation(AvatarIKGoal.LeftFoot, leftRot);
        animator.SetIKRotation(AvatarIKGoal.RightFoot, rightRot);
        foreach (var goal in new[] { AvatarIKGoal.LeftFoot, AvatarIKGoal.RightFoot })
        {
            animator.SetIKPositionWeight(goal, c);
            animator.SetIKRotationWeight(goal, c);
        }

        Vector3 hips = animator.bodyPosition;
        Vector3 knee = hips + t.forward * kneeForward - Vector3.up * 0.15f;
        animator.SetIKHintPosition(AvatarIKHint.LeftKnee, knee - t.right * kneeSpread);
        animator.SetIKHintPosition(AvatarIKHint.RightKnee, knee + t.right * kneeSpread);
        animator.SetIKHintPositionWeight(AvatarIKHint.LeftKnee, c);
        animator.SetIKHintPositionWeight(AvatarIKHint.RightKnee, c);

        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        if (head != null)
        {
            animator.SetLookAtWeight(c * keepHeadLevel, 0f, 1f, 0f, 0.6f);
            animator.SetLookAtPosition(head.position + t.forward * 10f);
        }
    }

    private void OnKilled()
    {
        animator.SetFloat(SpeedId, 0f);
        animator.SetBool(GroundedId, false);
        animator.SetBool(FreeFallId, true);
    }

    private void OnRevived()
    {
        // Snap straight back to locomotion instead of playing a landing.
        animator.Rebind();
        ResetParameters();
        animator.Update(0f);
    }

    private void ResetParameters()
    {
        animator.SetFloat(SpeedId, 0f);
        animator.SetFloat(MotionSpeedId, 1f);
        animator.SetBool(GroundedId, true);
        animator.SetBool(FreeFallId, false);
        animator.SetBool(JumpId, false);
    }

    // ---- Animation event receivers (names are fixed by the Starter Assets clips) ----

    private void OnFootstep(AnimationEvent animationEvent)
    {
        // Both walk and run fire events while blending; only play the dominant clip's steps.
        if (animationEvent.animatorClipInfo.weight < 0.5f) return;
        if (footstepClips == null || footstepClips.Length == 0) return;
        var clip = footstepClips[Random.Range(0, footstepClips.Length)];
        if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position, footstepVolume);
    }

    private void OnLand(AnimationEvent animationEvent)
    {
        if (animationEvent.animatorClipInfo.weight < 0.5f || landClip == null) return;
        AudioSource.PlayClipAtPoint(landClip, transform.position, footstepVolume);
    }
}

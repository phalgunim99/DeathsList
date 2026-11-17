using System;
using UnityEngine;

/// <summary>
/// A small object the player can pick up (Take, through the Interactor) and throw. The first thing it hits after
/// a throw makes a noise there (NoiseSystem.Emit), which guards within earshot go and search. Later bounces are
/// silent, so one throw is one noise. Needs a collider on this object or a child.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Throwable : MonoBehaviour, IInteractable
{
    [SerializeField] private string displayName = "Mug";
    [Tooltip("How far the landing carries to guards, in metres.")]
    [Min(0f)] [SerializeField] private float noiseRadius = 8f;
    [Tooltip("A throw that hits nothing within this many seconds (out of the world) is abandoned silently.")]
    [SerializeField] private float maxFlightSeconds = 6f;
    [Tooltip("Drag after the first impact, so it clatters to a stop near where it landed instead of rolling away.")]
    [SerializeField] private float landedLinearDamping = 3f;
    [SerializeField] private float landedAngularDamping = 6f;

    public string DisplayName => displayName;
    public float NoiseRadius { get => noiseRadius; set => noiseRadius = value; }
    /// <summary>Thrown and not yet landed.</summary>
    public bool InFlight { get; private set; }
    /// <summary>Where the last throw landed (and the noise was made).</summary>
    public Vector3 LastImpact { get; private set; }

    /// <summary>Raised on landing with the impact point, after the noise is emitted.</summary>
    public static event Action<Throwable, Vector3> Landed;

    public string Prompt => Verbs.Take;
    public bool HoldToConfirm => false;
    public bool GrabbableNearby => true;
    public bool CanInteract => isActiveAndEnabled && !InFlight && (ThrowCarrier.Active == null || ThrowCarrier.Active.HasRoom);

    private Rigidbody body;
    private Collider[] colliders;
    private Collider[] ignored = new Collider[0];
    private float flightEnds;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>(true);
    }

    public void Interact(Interactor interactor)
    {
        var carrier = interactor != null ? interactor.GetComponent<ThrowCarrier>() : null;
        if (carrier != null) carrier.PickUp(this);
    }

    /// <summary>Called by the carrier: leaves the world until thrown.</summary>
    public void OnPickedUp()
    {
        InFlight = false;
        SetIgnored(new Collider[0]);
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        gameObject.SetActive(false);
    }

    /// <summary>Called by the carrier: back into the world at <paramref name="position"/>, moving at <paramref name="velocity"/>.</summary>
    public void Launch(Vector3 position, Vector3 velocity, Collider[] ignore)
    {
        transform.SetPositionAndRotation(position, UnityEngine.Random.rotation);
        gameObject.SetActive(true);
        SetIgnored(ignore ?? new Collider[0]);
        body.isKinematic = false;
        body.linearDamping = 0f;
        body.angularDamping = 0.05f;
        body.linearVelocity = velocity;
        body.angularVelocity = UnityEngine.Random.insideUnitSphere * 8f;
        body.WakeUp();
        InFlight = true;
        flightEnds = Time.time + maxFlightSeconds;
    }

    private void Update()
    {
        if (InFlight && Time.time > flightEnds) InFlight = false;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!InFlight) return;
        InFlight = false;
        SetIgnored(new Collider[0]);   // the thrower can bump it again once it has landed
        body.linearDamping = landedLinearDamping;
        body.angularDamping = landedAngularDamping;
        LastImpact = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        NoiseSystem.Emit(LastImpact, noiseRadius, gameObject);
        Landed?.Invoke(this, LastImpact);
    }

    /// <summary>The thrower's own colliders are ignored in flight, so the throw can't hit the player's capsule.</summary>
    private void SetIgnored(Collider[] next)
    {
        foreach (var other in ignored)
            if (other != null) foreach (var mine in colliders) if (mine != null) Physics.IgnoreCollision(mine, other, false);
        ignored = next;
        foreach (var other in ignored)
            if (other != null) foreach (var mine in colliders) if (mine != null) Physics.IgnoreCollision(mine, other, true);
    }
}

using UnityEngine;

/// <summary>
/// The first sighting: one of them carrying a laptop out of No. 14 to the dark car, and back for more. Walks
/// between the door and the car on its PrisonCharacter (PingPong route); the laptop is in his hands on the way
/// to the car and gone on the way back. Only during the chase proper; gone when the sirens come.
/// </summary>
[RequireComponent(typeof(PrisonCharacter))]
public class LaptopCarrier : MonoBehaviour
{
    [SerializeField] private GameObject laptop;
    [SerializeField] private Vector3 carPoint;
    [SerializeField] private float activeFrom = 11f, activeUntil = 240f;

    private Renderer[] renderers;

    private void Awake() => renderers = GetComponentsInChildren<Renderer>(true);

    // The walk clip's animation events; he makes no sound of his own.
    private void OnFootstep(AnimationEvent e) { }
    private void OnLand(AnimationEvent e) { }

    private void Update()
    {
        var director = ChaseDirector.Instance;
        bool on = director == null || (director.Clock >= activeFrom && director.Clock < activeUntil && director.CurrentPhase <= ChaseDirector.Phase.Squeeze);
        foreach (var r in renderers) r.enabled = on;
        if (laptop == null) return;
        Vector3 toCar = carPoint - transform.position; toCar.y = 0f;
        bool outbound = toCar.magnitude > 0.8f && Vector3.Dot(transform.forward, toCar.normalized) > 0.3f;
        laptop.SetActive(on && outbound);
    }
}

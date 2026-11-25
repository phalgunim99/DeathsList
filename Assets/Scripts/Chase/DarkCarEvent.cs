using UnityEngine;

/// <summary>
/// The dark car. It waits, a second figure already in the passenger seat, until the player is near enough to see
/// it; then it pulls away along its path, unhurried at first, and is gone. The plate is on the back, facing the
/// way he will be looking; a SightingWatcher on the plate sets saw_car_plate.
/// </summary>
public class DarkCarEvent : MonoBehaviour
{
    [SerializeField] private float triggerRadius = 24f;
    [Tooltip("Seconds between the player coming into view and the car moving.")]
    [SerializeField] private float waitSeconds = 2.2f;
    [Tooltip("World points to drive through, from where it is parked.")]
    [SerializeField] private Vector3[] path = new Vector3[0];
    [SerializeField] private float topSpeed = 11f;
    [SerializeField] private float acceleration = 2.2f;
    [SerializeField] private AudioSource engine;

    public bool Gone { get; private set; }
    private enum State { Waiting, Seen, Pulling }
    private State state;
    private float timer, speed;
    private int index;
    private Transform player;

    private void Update()
    {
        if (Gone) return;
        if (player == null)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return;
            player = pc.transform;
        }
        switch (state)
        {
            case State.Waiting:
                if (Vector3.Distance(player.position, transform.position) < triggerRadius
                    && !Physics.Linecast(player.position + Vector3.up * 1.6f, transform.position + Vector3.up * 1.0f, ~((1 << 1) | (1 << 2)), QueryTriggerInteraction.Ignore))
                {
                    state = State.Seen;
                    timer = waitSeconds;
                    if (engine != null) engine.Play();
                }
                break;
            case State.Seen:
                timer -= Time.deltaTime;
                if (timer <= 0f) state = State.Pulling;
                break;
            case State.Pulling:
                speed = Mathf.Min(topSpeed, speed + acceleration * Time.deltaTime);
                if (index >= path.Length) { Gone = true; gameObject.SetActive(false); return; }
                Vector3 target = path[index];
                Vector3 to = target - transform.position;
                to.y = 0f;
                if (to.magnitude < 0.3f) { index++; break; }
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 60f * Time.deltaTime);
                transform.position = Vector3.MoveTowards(transform.position, new Vector3(target.x, transform.position.y, target.z), speed * Time.deltaTime);
                if (engine != null) engine.pitch = 0.8f + speed / topSpeed * 0.6f;
                break;
        }
    }
}

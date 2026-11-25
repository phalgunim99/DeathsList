using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Runs the four minutes of the prologue chase in Prologue_Chase.
///
///   0:00-0:15  The sighting: input locked; one of them straightens, looks right at him, walks, then runs.
///   0:15-1:15  Flight: three of them in direct pursuit. Alley, gate, gardens. No hiding.
///   1:15-2:00  First hunt: sight broken; they spread and sweep. Hide, recover, move before 25 s are up.
///   2:00-2:30  Flushed: they find him again, and the fourth appears ahead, cutting off the way on.
///   2:30-3:15  Second hunt: torches; quicker checks; 15 s in one place at most.
///   3:15-4:00  The squeeze: all four, two pairs, methodical; 10 s in one place at most.
///   4:00       Real sirens. They look at each other and walk off; blue floods in; control is taken; a challenge;
///              the last shot: his face on the wet tarmac, a hand on his neck.
///
/// Death is contact: one of them within arm's reach. (They will not shoot: the frame needs him alive and running.)
/// Seeing him only brings them running; the stealth system's full awareness is not death here. The run restarts from the last of four checkpoints (start, the gate, the high street, the
/// underpass): flags as they were there, the clock as it was there, the hunters placed back behind him.
/// The flight record and time_survived are set silently as they happen. Nothing on screen reports any of it.
/// </summary>
public class ChaseDirector : MonoBehaviour
{
    public enum Phase { Intro, Flight, Hunt, Flushed, SecondHunt, Squeeze, Arrival, Arrest, Done }

    [Serializable]
    public class ChaseCheckpoint
    {
        public string name;
        [Tooltip("Reaching this box (player's body) saves the checkpoint.")]
        public Bounds area;
        public Vector3 spawn;
        public float yaw;
        [Tooltip("Where the hunters are put on a restart from here: behind him, out of sight.")]
        public Vector3[] hunterSpawns = new Vector3[3];
    }

    [SerializeField] private PlayerController player;
    [SerializeField] private PlayerCamera playerCamera;
    [SerializeField] private HunterSquad squad;
    [SerializeField] private ChaseAudio chaseAudio;

    [Header("Timing (seconds)")]
    [SerializeField] private float introSeconds = 15f;
    [Tooltip("Intro: he straightens and looks at Adrian, then walks, then runs.")]
    [SerializeField] private float introLookAt = 4f, introWalkAt = 8f, introRunAt = 13.5f;
    [SerializeField] private float flightEnds = 75f;
    [SerializeField] private float huntEnds = 120f;
    [SerializeField] private float flushedEnds = 150f;
    [SerializeField] private float secondHuntEnds = 195f;
    [SerializeField] private float chaseEnds = 240f;

    [Header("Contact")]
    [Tooltip("Arm's reach: one of them this close (and on his level) and it is over.")]
    [SerializeField] private float contactDistance = 0.9f;
    [Tooltip("When flushed, the fourth appears this far ahead of him along the route.")]
    [SerializeField] private float fourthAppearsAhead = 40f;

    [Header("Intro")]
    [Tooltip("What Adrian looks at: the open door and the stretcher.")]
    [SerializeField] private Vector3 introLookAtPoint;
    [SerializeField] private Vector3[] introHunterSpots = new Vector3[3];

    [Header("Checkpoints, in order: start, gate, high street, underpass")]
    [SerializeField] private ChaseCheckpoint[] checkpoints = new ChaseCheckpoint[0];

    [Header("Flight record areas")]
    [SerializeField] private Bounds highStreetFarSide;
    [SerializeField] private Bounds underpass;
    [SerializeField] private Bounds bridgeDeck;
    [SerializeField] private Bounds trackside;
    [Tooltip("Dark zones that count as hiding in the bins (the bin store, the skip).")]
    [SerializeField] private StealthZone[] binZones = new StealthZone[0];
    [SerializeField] private Collider[] bins = new Collider[0];
    [SerializeField] private AudioClip binClip;

    [Header("Ending")]
    [Tooltip("Flashing blue lights brought in at 4:00 from the far end, ahead of wherever he is.")]
    [SerializeField] private Transform arrivalLights;
    [SerializeField] private float arrivalAhead = 30f;
    [Tooltip("The arresting officer, built in local space: +Z along Adrian's body (feet to head), +X towards his face.")]
    [SerializeField] private Transform arrestRig;
    [SerializeField] private Light arrestLight;
    [SerializeField] private string[] challenge = { "POLICE! STAY WHERE YOU ARE!", "Hands! Show me your hands!", "Down! On the ground! Now!" };

    public static ChaseDirector Instance { get; private set; }
    public Phase CurrentPhase { get; private set; } = Phase.Intro;
    /// <summary>Seconds of the four minutes elapsed (rewound to the checkpoint's time on a restart).</summary>
    public float Clock { get; private set; }
    public int CheckpointIndex { get; private set; }
    public int Deaths { get; private set; }
    public bool Dying { get; private set; }
    /// <summary>Raised when a run restarts from a checkpoint (index).</summary>
    public static event Action<int> Restarted;

    private struct Saved { public int index; public float clock; public Vector3 position; public float yaw; public GameStateData flags; }
    private Saved saved;
    private PlayerStealth stealth;
    private float fade;
    private string subtitle;
    private float subtitleUntil;
    private bool ended;
    private GUIStyle subStyle;

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void OnEnable()
    {
        TraversalLink.Used += OnLinkUsed;
        TriggeredLights.SwitchedOn += OnLightsOn;
        NoiseSystem.NoiseEmitted += OnNoise;
    }

    private void OnDisable()
    {
        TraversalLink.Used -= OnLinkUsed;
        TriggeredLights.SwitchedOn -= OnLightsOn;
        NoiseSystem.NoiseEmitted -= OnNoise;
    }

    private void Start()
    {
        stealth = player.GetComponent<PlayerStealth>();
        // The chase is the start of the story: its flags begin clear.
        foreach (var f in new FlagDef[] { Flags.SawLaptopTaken, Flags.SawWrongUniform, Flags.SawCarPlate, Flags.RanAtAll, Flags.VaultedFences,
                     Flags.KnockedBins, Flags.TriggeredSecurityLight, Flags.CrossedHighStreet, Flags.ClimbedScaffolding, Flags.EnteredUnderpass,
                     Flags.CrossedRailwayBridge, Flags.WentTrackside, Flags.HidInBins, Flags.TimeSurvived })
            GameState.SetRaw(f, f.Default);
        SaveCheckpoint(0);
        BeginIntro();
    }

    // ---------------------------------------------------------------- the clock and the phases

    private void Update()
    {
        if (CurrentPhase == Phase.Done || ended) return;
        if (Dying || CurrentPhase == Phase.Arrival || CurrentPhase == Phase.Arrest) return;

        Clock += Time.deltaTime;
        if (Clock > GameState.Get(Flags.TimeSurvived) + 1f) GameState.Set(Flags.TimeSurvived, Mathf.Min(240, Mathf.FloorToInt(Clock)));

        switch (CurrentPhase)
        {
            case Phase.Intro:
                LookAtDoor();
                if (Clock >= introLookAt && Clock < introWalkAt && squad.Hunters.Count > 0) squad.Hunters[0].LookAt(player.transform.position, 0.5f);
                if (Clock >= introWalkAt) squad.Approach(player.transform.position, Clock >= introRunAt);
                if (Clock >= introSeconds) EnterPhase(Phase.Flight);
                break;
            case Phase.Flight: if (Clock >= flightEnds) EnterPhase(Phase.Hunt); break;
            case Phase.Hunt: if (Clock >= huntEnds) EnterPhase(Phase.Flushed); break;
            case Phase.Flushed: if (Clock >= flushedEnds) EnterPhase(Phase.SecondHunt); break;
            case Phase.SecondHunt: if (Clock >= secondHuntEnds) EnterPhase(Phase.Squeeze); break;
            case Phase.Squeeze: if (Clock >= chaseEnds) StartCoroutine(Arrival()); break;
        }
        if (CurrentPhase >= Phase.Flight && CurrentPhase <= Phase.Squeeze) CheckContact();

        if (CurrentPhase != Phase.Intro) RecordFlight();
        for (int i = CheckpointIndex + 1; i < checkpoints.Length; i++)
            if (checkpoints[i].area.Contains(player.transform.position + Vector3.up * 0.9f)) SaveCheckpoint(i);
    }

    private void EnterPhase(Phase phase)
    {
        CurrentPhase = phase;
        switch (phase)
        {
            case Phase.Flight:
                player.InputEnabled = true;
                squad.SetPhase(HunterSquad.Phase.Flight);
                break;
            case Phase.Hunt: squad.SetPhase(HunterSquad.Phase.Hunt); break;
            case Phase.Flushed:
                squad.SetPhase(HunterSquad.Phase.Flushed);
                squad.Appear(3, fourthAppearsAhead, player.transform.position);   // the fourth, ahead: the way on is shut
                break;
            case Phase.SecondHunt: squad.SetPhase(HunterSquad.Phase.SecondHunt); break;
            case Phase.Squeeze: squad.SetPhase(HunterSquad.Phase.Squeeze); break;
        }
    }

    private void BeginIntro()
    {
        CurrentPhase = Phase.Intro;
        Clock = 0f;
        player.InputEnabled = false;
        squad.ResetTo(introHunterSpots, player.transform.position, 3);
        squad.SetPhase(HunterSquad.Phase.Intro);
        var stamina = player.GetComponent<PlayerStamina>();
        if (stamina != null) stamina.Refill();
        // They face the house, not him, until one straightens and turns.
        foreach (var h in squad.Hunters) if (h.isActiveAndEnabled) h.LookAt(introLookAtPoint, introLookAt);
        LookAtDoor();
    }

    private void LookAtDoor()
    {
        Vector3 to = introLookAtPoint - player.transform.position; to.y = 0f;
        if (to.sqrMagnitude < 0.01f) return;
        float yaw = Quaternion.LookRotation(to).eulerAngles.y;
        player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (playerCamera != null) playerCamera.SnapTo(yaw);
    }

    // ---------------------------------------------------------------- checkpoints, death, restart

    private void SaveCheckpoint(int index)
    {
        CheckpointIndex = index;
        var cp = checkpoints.Length > index ? checkpoints[index] : null;
        saved = new Saved
        {
            index = index,
            clock = index == 0 ? 0f : Clock,
            position = index == 0 || cp == null ? player.transform.position : cp.spawn,
            yaw = index == 0 || cp == null ? player.transform.eulerAngles.y : cp.yaw,
            flags = GameState.Instance != null ? GameState.Instance.Capture() : null,
        };
    }

    /// <summary>Contact: any of them within arm's reach on his level (not mid-crossing) and he is taken.</summary>
    private void CheckContact()
    {
        if (Dying || player.IsDead) return;
        Vector3 p = player.transform.position;
        foreach (var h in HunterBrain.All)
        {
            if (h.Crossing) continue;
            Vector3 d = h.transform.position - p;
            if (Mathf.Abs(d.y) > 1.2f) continue;
            d.y = 0f;
            if (d.magnitude <= contactDistance) { StartCoroutine(Die(h)); return; }
        }
    }

    /// <summary>Raised when one of them reaches him (the hunter who did).</summary>
    public static event Action<HunterBrain> Taken;

    private IEnumerator Die(HunterBrain killer)
    {
        Dying = true;
        Deaths++;
        Taken?.Invoke(killer);
        TraversalLink.CancelAll(player);
        player.Kill();
        // A beat on the hunter closing in, then black.
        yield return new WaitForSecondsRealtime(0.7f);
        for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime) { fade = t / 0.8f; yield return null; }
        fade = 1f;
        yield return new WaitForSecondsRealtime(0.6f);

        int survived = GameState.Get(Flags.TimeSurvived);
        if (saved.flags != null) GameState.Instance.Restore(saved.flags);
        GameState.Set(Flags.TimeSurvived, Mathf.Max(survived, GameState.Get(Flags.TimeSurvived)));
        Clock = saved.clock;
        player.Revive(saved.position);
        var stamina = player.GetComponent<PlayerStamina>();
        if (stamina != null) stamina.Refill();
        player.transform.rotation = Quaternion.Euler(0f, saved.yaw, 0f);
        if (playerCamera != null) playerCamera.SnapTo(saved.yaw);

        var cp = checkpoints.Length > saved.index ? checkpoints[saved.index] : null;
        if (saved.index == 0) BeginIntro();
        else
        {
            var phase = Clock < flightEnds ? Phase.Flight : Clock < huntEnds ? Phase.Hunt : Clock < flushedEnds ? Phase.Flushed
                      : Clock < secondHuntEnds ? Phase.SecondHunt : Phase.Squeeze;
            // The fourth is only with them once he has been flushed; restarting into the flush brings him in again.
            squad.ResetTo(cp.hunterSpawns, saved.position, phase >= Phase.SecondHunt ? 4 : 3);
            squad.SetPhase(HunterSquad.Phase.Hold);
            CurrentPhase = Phase.Intro;    // so EnterPhase re-applies the squad phase
            EnterPhase(phase);
            player.InputEnabled = true;
        }
        Restarted?.Invoke(saved.index);
        for (float t = 0f; t < 0.9f; t += Time.unscaledDeltaTime) { fade = 1f - t / 0.9f; yield return null; }
        fade = 0f;
        Dying = false;
    }

    // ---------------------------------------------------------------- 4:00

    private IEnumerator Arrival()
    {
        CurrentPhase = Phase.Arrival;
        GameState.Set(Flags.TimeSurvived, 240);
        // Control is taken wherever he is (let a vault in progress finish first).
        while (TraversalLink.Busy) yield return null;
        player.InputEnabled = false;
        squad.SetPhase(HunterSquad.Phase.Leave);
        if (chaseAudio != null) chaseAudio.StartSirens();

        yield return new WaitForSeconds(3.5f);
        if (arrivalLights != null)
        {
            float s = squad.RouteDistance(player.transform.position);
            Vector3 p = squad.RoutePoint(s + arrivalAhead);
            if (Vector3.Distance(p, player.transform.position) < 12f) p = squad.RoutePoint(s - arrivalAhead);
            arrivalLights.position = p + Vector3.up * 1.2f;
            arrivalLights.gameObject.SetActive(true);
        }
        yield return new WaitForSeconds(4f);
        foreach (var line in challenge)
        {
            Say(line, 2.6f);
            yield return new WaitForSeconds(3f);
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime) { fade = t; yield return null; }
        fade = 1f;
        Arrest();
        yield return new WaitForSeconds(0.8f);
        for (float t = 0f; t < 2.5f; t += Time.deltaTime) { fade = 1f - t / 2.5f; yield return null; }
        fade = 0f;
        yield return new WaitForSeconds(14f);
        for (float t = 0f; t < 4f; t += Time.deltaTime) { fade = t / 4f; yield return null; }
        fade = 1f;
        CurrentPhase = Phase.Done;
        ended = true;
    }

    /// <summary>
    /// The last shot: Adrian face-down-sideways on the wet tarmac where he stood, blue light pulsing across his
    /// face, an officer kneeling with a hand on the back of his neck. Low camera, at the tarmac.
    /// </summary>
    private void Arrest()
    {
        CurrentPhase = Phase.Arrest;
        if (chaseAudio != null) chaseAudio.SetRelief(true);
        var cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.enabled = false;
        var anim = player.GetComponentInChildren<Animator>();

        Vector3 feet = player.transform.position;
        if (Physics.Raycast(feet + Vector3.up, Vector3.down, out var hit, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) feet = hit.point;
        Vector3 along = player.transform.forward; along.y = 0f; along.Normalize();
        Vector3 faceDir = Vector3.Cross(Vector3.up, along).normalized;   // his face turned to this side
        if (anim != null)
        {
            anim.speed = 0f;
            // Lying on his side along 'along': body up = along, face = faceDir.
            anim.transform.SetPositionAndRotation(feet + Vector3.up * 0.2f, Quaternion.LookRotation(faceDir, along));
        }
        Vector3 head = feet + along * 1.62f + Vector3.up * 0.2f + faceDir * 0.08f;

        if (arrestRig != null)
        {
            arrestRig.SetPositionAndRotation(feet, Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(0f, 0f, 0f));
            arrestRig.gameObject.SetActive(true);
        }
        if (arrestLight != null)
        {
            arrestLight.transform.position = head + faceDir * 3.5f + along * 2f + Vector3.up * 0.8f;
            arrestLight.gameObject.SetActive(true);
        }
        if (playerCamera != null) playerCamera.enabled = false;
        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 eye = head + faceDir * 0.62f + along * 0.12f + Vector3.up * 0.02f;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(head - eye + Vector3.up * 0.02f));
            cam.fieldOfView = 42f;
        }
        foreach (var h in squad.Hunters) h.gameObject.SetActive(false);
    }

    private void Say(string line, float seconds)
    {
        subtitle = line;
        subtitleUntil = Time.time + seconds;
    }

    // ---------------------------------------------------------------- the flight record (silent)

    private void RecordFlight()
    {
        Vector3 body = player.transform.position + Vector3.up * 0.9f;
        if (!GameState.Get(Flags.RanAtAll) && player.IsSprinting && player.PlanarSpeed > 4f) GameState.Set(Flags.RanAtAll, true);
        if (!GameState.Get(Flags.CrossedHighStreet) && highStreetFarSide.Contains(body)) GameState.Set(Flags.CrossedHighStreet, true);
        if (!GameState.Get(Flags.EnteredUnderpass) && underpass.Contains(body)) GameState.Set(Flags.EnteredUnderpass, true);
        if (!GameState.Get(Flags.CrossedRailwayBridge) && bridgeDeck.Contains(body)) GameState.Set(Flags.CrossedRailwayBridge, true);
        if (!GameState.Get(Flags.WentTrackside) && trackside.Contains(body)) GameState.Set(Flags.WentTrackside, true);
        if (!GameState.Get(Flags.HidInBins) && stealth != null && stealth.CurrentZone != null && Array.IndexOf(binZones, stealth.CurrentZone) >= 0)
            GameState.Set(Flags.HidInBins, true);
    }

    private void OnLinkUsed(TraversalLink link)
    {
        if (link.Kind == "fence" || link.Kind == "gate") GameState.Set(Flags.VaultedFences, true);
        else if (link.Kind == "scaffold") GameState.Set(Flags.ClimbedScaffolding, true);
        else if (link.Kind == "bridge") GameState.Set(Flags.WentTrackside, true);
    }

    private void OnLightsOn(TriggeredLights lights)
    {
        if (lights.IsSecurityLight) GameState.Set(Flags.TriggeredSecurityLight, true);
    }

    /// <summary>Bumping a bin is a noise the PlayerStealth already makes (noisy-to-bump surface); here it's recorded and heard.</summary>
    private void OnNoise(NoiseEvent e)
    {
        if (player == null || e.source != player.gameObject) return;
        foreach (var b in bins)
        {
            if (b == null || (b.ClosestPoint(e.position) - e.position).sqrMagnitude > 0.36f) continue;
            GameState.Set(Flags.KnockedBins, true);
            if (binClip != null) AudioSource.PlayClipAtPoint(binClip, b.transform.position, 0.9f);
            b.transform.Rotate(0f, UnityEngine.Random.Range(-12f, 12f), UnityEngine.Random.Range(-5f, 5f), Space.World);
            return;
        }
    }

    // ---------------------------------------------------------------- screen (fade, and the police shouting)

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.depth = -30;
        if (fade > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        if (Time.time < subtitleUntil && !string.IsNullOrEmpty(subtitle))
        {
            float scale = Screen.height / 1080f;
            if (subStyle == null) subStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            subStyle.fontSize = Mathf.RoundToInt(30 * scale);
            var r = new Rect(0, Screen.height * 0.8f, Screen.width, 60 * scale);
            subStyle.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(new Rect(r.x + 2 * scale, r.y + 2 * scale, r.width, r.height), subtitle, subStyle);
            subStyle.normal.textColor = new Color(0.92f, 0.94f, 1f);
            GUI.Label(r, subtitle, subStyle);
        }
    }
}

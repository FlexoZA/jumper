using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Sliding for the player. Press Ctrl while sprinting, or just after letting go of Shift, to drop into a fast slide that slows down by itself.
/// Space jumps out of it and keeps the speed. Holding Ctrl while landing from a fast jump slides on straight away.
/// He can still use his attacks, and he is only half as tall, so he fits under low things.
/// </summary>
[DefaultExecutionOrder(-5)] // before ThirdPersonController, so a press of Space becomes a jump out of the slide
public class PlayerSlide : MonoBehaviour
{
    public InputAction slideAction = new InputAction("Slide", InputActionType.Button);

    [Header("Sliding")]
    [Tooltip("Speed at the start of a slide, in metres per second. Sprinting is 6.")]
    public float slideSpeed = 9f;
    [Tooltip("How much speed he loses each second. Lower slides further.")]
    public float friction = 5f;
    [Tooltip("He has to go at least this fast to start a slide. Walking is 3, sprinting is 6.")]
    public float neededSpeed = 3.4f;
    [Tooltip("The slide ends when he is slower than this.")]
    public float endSpeed = 3.2f;
    [Tooltip("How quickly the movement keys bend the slide, in degrees per second.")]
    public float steering = 70f;
    [Tooltip("After a slide it takes this long before the next one gives extra speed again, in seconds.")]
    public float boostPause = 1f;
    [Tooltip("How tall he is while sliding, in metres.")]
    public float slideHeight = 1f;

    [Header("References")]
    public ThirdPersonController controller;
    public Animator animator;
    public ThirdPersonCamera followCamera;
    [Tooltip("How far the camera sinks during a slide, in metres.")]
    public float cameraDrop = 0.45f;
    public ParticleSystem dust;

    [Header("Sound")]
    public AudioSource slideSound;
    [Range(0f, 1f)] public float loudness = 0.5f;
    public AudioSource jumpSource;
    public SoundSet jumpSound;

    public bool IsSliding => controller.Sliding;

    static readonly int Sliding = Animator.StringToHash("Sliding");
    static readonly Collider[] around = new Collider[8];

    InputAction moveAction, jumpAction;
    CharacterController body;
    float standingHeight, standingStep;
    Vector3 standingCenter;
    Vector3 way;                   // the direction he slides in
    float speed, startTime, airTime;
    float pressTime, boostTime;
    bool wanted;                   // Ctrl was pressed, and the slide still has to start
    Vector3? mine;                 // the movement this script asked for

    void Awake()
    {
        body = GetComponent<CharacterController>();
        standingHeight = body.height;
        standingCenter = body.center;
        standingStep = body.stepOffset;
        moveAction = InputSystem.actions.FindAction("Player/Move", true);
        jumpAction = InputSystem.actions.FindAction("Player/Jump", true);
        if (followCamera == null && Camera.main != null) followCamera = Camera.main.GetComponent<ThirdPersonCamera>();
    }

    void OnEnable() => slideAction.Enable();

    void OnDisable()
    {
        slideAction.Disable();
        if (IsSliding) Stop();
    }

    void Update()
    {
        if (ExitDialog.IsOpen || Time.deltaTime <= 0f) return;

        if (IsSliding) Slide();
        else LookForStart();

        float wantedVolume = IsSliding && airTime == 0f ? loudness * Mathf.InverseLerp(0f, slideSpeed, speed) : 0f;
        slideSound.volume = Mathf.MoveTowards(slideSound.volume, wantedVolume, 4f * Time.deltaTime);
        if (slideSound.volume <= 0f && slideSound.isPlaying) slideSound.Stop();
        else if (slideSound.volume > 0f && !slideSound.isPlaying) slideSound.Play();
    }

    // ---------------------------------------------------------------- starting

    void LookForStart()
    {
        if (slideAction.WasPressedThisFrame())
        {
            wanted = true;
            pressTime = Time.time;
        }
        if (!wanted) return;

        if (controller.Frozen || controller.ForcedVelocity != null || controller.Channeling || controller.StandStill)
        {
            wanted = false;
            return;
        }
        if (!controller.IsGrounded)
        {
            // In the air: keep holding Ctrl, or press it just before landing.
            if (!slideAction.IsPressed() && Time.time > pressTime + 0.25f) wanted = false;
            return;
        }

        wanted = false;
        Vector3 run = Flat(controller.Velocity);
        if (run.magnitude < neededSpeed) return;

        way = run.normalized;
        // The extra speed has to come back first, or sliding over and over would be faster than anything else.
        speed = Time.time >= boostTime ? Mathf.Max(run.magnitude, slideSpeed) : run.magnitude;
        startTime = Time.time;
        airTime = 0f;
        controller.Sliding = true;
        body.height = slideHeight;
        body.center = standingCenter + Vector3.down * (standingHeight - slideHeight) * 0.5f; // his feet stay where they are
        body.stepOffset = 0.1f; // with high steps he would bump into low roofs
        animator.SetBool(Sliding, true);
        if (dust != null) dust.Play();
        if (followCamera != null) followCamera.Sink = cameraDrop;
        Move();
    }

    // ---------------------------------------------------------------- sliding

    void Slide()
    {
        // Knocked out, put somewhere else, or busy with another move such as the ground pound.
        if (controller.Frozen || controller.ForcedVelocity != mine)
        {
            Stop();
            return;
        }

        bool room = HasRoomToStand();
        if (room && jumpAction.WasPressedThisFrame())
        {
            Stop();
            controller.Leap(way * speed + Vector3.up * Mathf.Sqrt(2f * controller.jumpHeight * -controller.gravity));
            jumpSound.Play(jumpSource);
            wanted = slideAction.IsPressed(); // still holding Ctrl: slide on after landing
            return;
        }

        airTime = controller.IsGrounded ? 0f : airTime + Time.deltaTime;
        if (airTime > 0.1f && room) // over an edge: he falls on, and keeps his speed
        {
            Stop();
            controller.Leap(way * speed);
            return;
        }

        bool stuck = Time.time > startTime + 0.1f && Vector3.Dot(Flat(body.velocity), way) < speed * 0.3f;
        if (stuck) speed = 0f;
        if (room && speed < endSpeed)
        {
            Stop();
            controller.Launch(way * speed);
            return;
        }

        Vector3 wish = Wish();
        // Under something low he cannot stand up, so there he can crawl on in any direction.
        if (wish.sqrMagnitude > 0.04f)
            way = Vector3.RotateTowards(way, wish.normalized, (room ? steering : 360f) * Mathf.Deg2Rad * Time.deltaTime, 0f);

        speed += (Downhill() * -controller.gravity - friction) * Time.deltaTime;
        speed = Mathf.Clamp(speed, room ? 0f : controller.walkSpeed * 0.7f, slideSpeed * 1.5f);
        Move();
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 720f * Time.deltaTime);
    }

    void Move()
    {
        // Pressed down harder the faster he goes, so he stays on the ground when it slopes down.
        mine = way * speed + Vector3.down * (airTime > 0f ? 2f - controller.gravity * airTime : 2f + speed * 0.8f);
        controller.ForcedVelocity = mine;
    }

    /// <summary>How steeply the ground goes down the way he slides: above 0 downhill, below 0 uphill.</summary>
    float Downhill()
    {
        if (!Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out RaycastHit ground, 0.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || ground.normal.y < 0.6f) return 0f;
        return Vector3.Dot(ground.normal, way) * ground.normal.y;
    }

    /// <summary>Whether there is space above him to stand up. Other characters do not count.</summary>
    bool HasRoomToStand()
    {
        float r = body.radius * 0.9f;
        int count = Physics.OverlapCapsuleNonAlloc(transform.position + Vector3.up * (slideHeight - r), transform.position + Vector3.up * (standingHeight - r), r,
            around, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!(around[i] is CharacterController)) return false;
        return true;
    }

    void Stop()
    {
        if (controller.ForcedVelocity == mine) controller.ForcedVelocity = null;
        mine = null;
        controller.Sliding = false;
        boostTime = Time.time + boostPause;
        body.height = standingHeight;
        body.center = standingCenter;
        body.stepOffset = standingStep;
        if (animator != null) animator.SetBool(Sliding, false);
        if (dust != null) dust.Stop();
        if (followCamera != null) followCamera.Sink = 0f;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    /// <summary>The way the movement keys point, seen from the camera.</summary>
    Vector3 Wish()
    {
        Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        float yaw = controller.cameraTransform != null ? controller.cameraTransform.eulerAngles.y : 0f;
        return Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
    }
}

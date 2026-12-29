using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Wall running and wall jumping for the player. Sprint and jump at a wall to run along it for a moment.
/// Space leaps off to the other side, where the next wall can catch him. Facing a wall in the air, Space kicks off from it.
/// Works on every upright wall that has a collider and is taller than he is.
/// </summary>
[DefaultExecutionOrder(-10)] // before ThirdPersonController, so a press of Space near a wall is not used for a flip
public class WallRunner : MonoBehaviour
{
    [Header("Running along a wall")]
    [Tooltip("Speed along the wall, in metres per second.")]
    public float runSpeed = 7.5f;
    [Tooltip("How long he can stay on one wall, in seconds.")]
    public float runTime = 1.8f;
    [Tooltip("He has to go at least this fast along the wall to start. Walking is 3, sprinting is 6.")]
    public float neededSpeed = 3.5f;
    [Tooltip("How quickly he is pulled down while running. A normal fall is 20.")]
    public float wallGravity = 3.5f;

    [Header("Jumping off")]
    [Tooltip("How high the leap goes, in metres.")]
    public float jumpHeight = 1.4f;
    [Tooltip("Speed away from the wall, in metres per second.")]
    public float pushOff = 7f;
    [Tooltip("After dropping off a wall he can still jump for this long, in seconds.")]
    public float lateJump = 0.15f;

    [Header("References")]
    public ThirdPersonController controller;
    public ThirdPersonCamera followCamera;
    [Tooltip("How far the camera leans over while running on a wall, in degrees.")]
    public float cameraTilt = 9f;

    [Header("Sound")]
    public AudioSource soundSource;
    public SoundSet jumpSound;

    public bool IsRunning => controller.WallSide != 0;
    /// <summary>Points away from the wall he caught last.</summary>
    public Vector3 WallNormal => normal;
    /// <summary>How many times he caught a wall, to run along it or to kick off. The brawler watches this to follow him.</summary>
    public int Catches { get; private set; }

    const float reach = 0.35f;     // how close he has to be to a wall to catch it
    const float gap = 0.1f;        // room between him and the wall while running
    const float chest = 1.1f, head = 1.6f, foot = 0.15f;

    InputAction moveAction, jumpAction;
    CharacterController body;
    Vector3 normal;                // points away from the wall
    Vector3 along;                 // the way he runs
    float height;                  // speed up or down
    float airTime, startTime, leftTime = -10f;
    Vector3? mine;                 // the movement this script asked for
    Collider wall, usedWall;       // the wall he is on, and the last one, which he cannot use twice in a row
    Vector3 usedNormal;

    void Awake()
    {
        body = GetComponent<CharacterController>();
        moveAction = InputSystem.actions.FindAction("Player/Move", true);
        jumpAction = InputSystem.actions.FindAction("Player/Jump", true);
        if (followCamera == null && Camera.main != null) followCamera = Camera.main.GetComponent<ThirdPersonCamera>();
    }

    void OnDisable()
    {
        if (mine != null) LetGo();
    }

    void Update()
    {
        if (ExitDialog.IsOpen) return;

        if (IsRunning) Run();
        else LookForWall();

        if (followCamera != null) followCamera.Lean(controller.WallSide, controller.WallSide * cameraTilt);
    }

    // ---------------------------------------------------------------- catching a wall

    void LookForWall()
    {
        if (controller.IsGrounded)
        {
            airTime = 0f;
            usedWall = null; // back on the ground, every wall is new again
            leftTime = -10f;
            return;
        }
        airTime += Time.deltaTime;
        if (controller.Frozen || controller.Channeling || controller.ForcedVelocity != null) return;

        bool jump = jumpAction.WasPressedThisFrame();
        if (jump && Time.time < leftTime + lateJump)
        {
            JumpOff();
            return;
        }

        Vector3 wish = Wish();
        if (airTime < 0.12f || !FindWall(out RaycastHit hit) || HasUsed(hit)) return;

        Vector3 speed = controller.Velocity;
        speed.y = 0f;
        Vector3 sideways = Vector3.ProjectOnPlane(speed, hit.normal);
        bool wants = wish.sqrMagnitude > 0.2f && Vector3.Dot(wish, sideways) > 0f && Vector3.Dot(speed, hit.normal) < 0.5f;
        bool highEnough = !Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        if (jump)
        {
            Catch(hit, sideways);
            JumpOff();
        }
        else if (wants && highEnough && sideways.magnitude > neededSpeed)
        {
            Catch(hit, sideways);
            startTime = Time.time;
            // Coming down onto a wall catches the fall, so he can go on from wall to wall.
            height = Mathf.Clamp(controller.Velocity.y, 0.8f, 3.2f);
            controller.WallSide = Vector3.Dot(Vector3.Cross(Vector3.up, along), normal) < 0f ? 1 : -1;
            Move(Mathf.Max(sideways.magnitude, neededSpeed));
        }
    }

    void Catch(RaycastHit hit, Vector3 sideways)
    {
        Catches++;
        wall = usedWall = hit.collider;
        normal = usedNormal = hit.normal;
        along = sideways.sqrMagnitude > 0.01f ? sideways.normalized : Vector3.zero;
    }

    bool HasUsed(RaycastHit hit) => hit.collider == usedWall && Vector3.Dot(hit.normal, usedNormal) > 0.9f;

    /// <summary>The nearest wall around him.</summary>
    bool FindWall(out RaycastHit nearest)
    {
        nearest = default;
        float best = float.MaxValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 way = transform.rotation * Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            if (!Touches(chest, way, (body.radius + reach) * 1.1f, out RaycastHit hit)) continue;
            // Again, now straight at it, to know how far it really is.
            if (!Touches(chest, -hit.normal, body.radius + reach, out hit) || hit.distance >= best) continue;
            if (!Touches(foot, -hit.normal, body.radius + reach, out _)) continue;
            best = hit.distance;
            nearest = hit;
        }
        return best < float.MaxValue;
    }

    /// <summary>Whether there is an upright wall that way, at this height above his feet.</summary>
    bool Touches(float level, Vector3 way, float distance, out RaycastHit hit)
    {
        return Physics.Raycast(transform.position + Vector3.up * level, way, out hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && Mathf.Abs(hit.normal.y) < 0.1f
            && !(hit.collider is CharacterController)
            && hit.collider.attachedRigidbody == null;
    }

    // ---------------------------------------------------------------- running

    void Run()
    {
        // Knocked out, put somewhere else, or busy with another move such as the ground pound.
        if (controller.Frozen || controller.ForcedVelocity != mine)
        {
            LetGo();
            return;
        }
        if (jumpAction.WasPressedThisFrame())
        {
            LetGo();
            JumpOff();
            return;
        }

        Vector3 wish = Wish();
        bool stops = wish.sqrMagnitude < 0.04f || Vector3.Dot(wish, along) < -0.5f;
        bool wallEnds = !Touches(chest, -normal, body.radius + reach + 0.2f, out RaycastHit hit) || hit.collider != wall;
        bool blocked = Time.time > startTime + 0.1f && (controller.Touching & CollisionFlags.Sides) != 0 && Touches(chest, along, body.radius + 0.25f, out _);
        bool landed = height < 0f && controller.IsGrounded;
        if (stops || wallEnds || blocked || landed || Time.time > startTime + runTime)
        {
            float speed = Flat(controller.Velocity).magnitude;
            LetGo();
            // Falls away from the wall, keeping his speed.
            controller.Leap(along * (blocked ? 0f : speed) + normal * (wallEnds ? 0f : 1.5f) + Vector3.up * Mathf.Min(height, 1f));
            leftTime = Time.time;
            return;
        }

        height -= wallGravity * Time.deltaTime;
        if (height > 0f && !Touches(head, -normal, body.radius + reach + 0.2f, out _)) height = 0f; // not over the top
        float pull = Mathf.Clamp((hit.distance - body.radius - gap) * 10f, -2f, 4f);
        Move(Mathf.MoveTowards(Flat(controller.Velocity).magnitude, runSpeed, 12f * Time.deltaTime), pull);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(along), 900f * Time.deltaTime);
    }

    void Move(float speed, float pull = 0f)
    {
        mine = along * speed - normal * pull + Vector3.up * height;
        controller.ForcedVelocity = mine;
    }

    void LetGo()
    {
        if (controller.ForcedVelocity == mine) controller.ForcedVelocity = null;
        mine = null;
        controller.WallSide = 0;
    }

    void JumpOff()
    {
        leftTime = -10f;
        Vector3 wish = Wish();
        float speed = Mathf.Max(0f, Vector3.Dot(Flat(controller.Velocity), along));
        if (Vector3.Dot(wish, along) < -0.3f) speed = 0f; // pulling back: straight off the wall
        float up = Mathf.Sqrt(2f * jumpHeight * -controller.gravity);
        controller.Leap(along * speed + normal * pushOff + Vector3.up * up);
        jumpSound.Play(soundSource);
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

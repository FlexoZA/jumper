using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lets the player grab the top edge of a wall or a box and pull himself up. It happens by itself in the air,
/// when the edge is within reach of his hands and the movement keys point at the wall.
/// </summary>
[DefaultExecutionOrder(-20)] // before WallRunner: close to the top, climbing goes before kicking off
public class LedgeClimber : MonoBehaviour
{
    [Tooltip("How far above his feet the edge may be, in metres. His hands reach about 2.")]
    public float highestEdge = 2f;
    [Tooltip("Edges lower than this he simply jumps onto.")]
    public float lowestEdge = 0.6f;
    [Tooltip("How fast he pulls himself up, in metres per second.")]
    public float climbSpeed = 4.2f;
    [Tooltip("How fast he steps onto the top, in metres per second.")]
    public float stepSpeed = 2.8f;

    [Header("References")]
    public ThirdPersonController controller;
    public Animator animator;

    [Header("Sound")]
    public AudioSource soundSource;
    public SoundSet grabSound;

    public bool IsClimbing { get; private set; }

    static readonly int Climbing = Animator.StringToHash("Climbing");
    static readonly int Climb = Animator.StringToHash("Climb");
    static readonly Collider[] around = new Collider[8];
    const float reach = 0.4f;      // how close to the wall he has to be
    const float depth = 0.25f;     // how far from the edge he ends up
    const float animatedHeight = 2f, pullPart = 0.7f; // the first 70% of the animation pulls him up 2 metres

    InputAction moveAction, jumpAction;
    CharacterController body;
    Vector3 normal, edge;          // the edge in front of him, and the way the wall faces
    float airTime, startTime, stepped;
    Vector3? mine;                 // the movement this script asked for
    bool waiting;                  // on a narrow top, until the movement keys are let go

    void Awake()
    {
        body = GetComponent<CharacterController>();
        moveAction = InputSystem.actions.FindAction("Player/Move", true);
        jumpAction = InputSystem.actions.FindAction("Player/Jump", true);
    }

    void OnDisable()
    {
        if (IsClimbing) Stop(Vector3.zero);
        StopWaiting();
    }

    void Update()
    {
        if (ExitDialog.IsOpen || Time.deltaTime <= 0f) return;

        if (IsClimbing)
        {
            PullUp();
            return;
        }

        Vector3 wish = Wish();
        // Turning round, letting go or jumping gets him moving again.
        if (waiting && (wish.sqrMagnitude < 0.04f || Vector3.Dot(wish.normalized, -normal) < 0.5f || jumpAction.WasPressedThisFrame() || !controller.StandStill))
            StopWaiting();

        airTime = controller.IsGrounded ? 0f : airTime + Time.deltaTime;
        bool otherMove = controller.ForcedVelocity != null && controller.WallSide == 0;
        if (airTime < 0.1f || controller.Frozen || controller.Channeling || otherMove) return;
        if (wish.sqrMagnitude < 0.2f || controller.Velocity.y > 2f) return; // first let the jump do its work

        if (FindEdge(wish.normalized)) Grab();
    }

    // ---------------------------------------------------------------- finding an edge

    bool FindEdge(Vector3 wish)
    {
        Vector3 feet = transform.position;
        if (!Hits(feet + Vector3.up * (lowestEdge - 0.1f), wish, body.radius + reach, out RaycastHit wall)
            || Mathf.Abs(wall.normal.y) > 0.1f || wall.collider is CharacterController || wall.collider.attachedRigidbody != null)
            return false;

        // Passing by at speed is for wall running. Then the keys have to point right at the wall.
        Vector3 passing = Vector3.ProjectOnPlane(controller.Velocity, wall.normal);
        passing.y = 0f;
        bool fast = controller.WallSide != 0 || passing.magnitude > 3.5f;
        if (Vector3.Dot(wish, -wall.normal) < (fast ? 0.85f : 0.5f)) return false;

        // Look down from above, just behind the edge.
        Vector3 above = wall.point - wall.normal * depth;
        above.y = feet.y + highestEdge + 0.05f;
        if (!Hits(above, Vector3.down, highestEdge + 0.05f - lowestEdge, out RaycastHit top) || top.normal.y < 0.9f) return false;

        // There has to be room to stand up there, and to get there.
        if (!IsFree(top.point)) return false;
        Vector3 beside = new Vector3(feet.x, top.point.y, feet.z);
        if (Hits(feet + Vector3.up * body.radius, Vector3.up, top.point.y - feet.y + body.height - body.radius, out _) || !IsFree(beside)) return false;

        normal = wall.normal;
        edge = new Vector3(wall.point.x, top.point.y, wall.point.z);
        return true;
    }

    static bool Hits(Vector3 from, Vector3 way, float distance, out RaycastHit hit)
        => Physics.Raycast(from, way, out hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

    /// <summary>Whether he fits there, standing. Other characters do not count.</summary>
    bool IsFree(Vector3 feet)
    {
        float r = body.radius * 0.8f;
        int count = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (r + 0.1f), feet + Vector3.up * (body.height - r), r, around,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!(around[i] is CharacterController)) return false;
        return true;
    }

    // ---------------------------------------------------------------- climbing

    void Grab()
    {
        IsClimbing = true;
        startTime = Time.time;
        stepped = 0f;
        controller.WallSide = 0;
        grabSound.Play(soundSource);
        animator.SetBool(Climbing, true);
        ShowPose();
        Move(Vector3.zero);
    }

    void PullUp()
    {
        // Knocked out, or put somewhere else.
        if (controller.Frozen || controller.ForcedVelocity != mine)
        {
            Stop(null);
            return;
        }

        float time = Time.time - startTime;
        float left = edge.y + 0.03f - transform.position.y;
        float toWall = Vector3.Dot(transform.position - edge, normal); // above 0 he is still in front of it
        if (time > 1.5f) // something holds him back
        {
            Stop(normal);
            return;
        }

        Vector3 speed;
        if (left > 0.01f && stepped == 0f)
        {
            float up = Mathf.Lerp(0.5f, climbSpeed, time / 0.2f); // a short moment hanging, then up
            float inFront = body.radius + 0.1f;
            speed = Vector3.up * Mathf.Min(up, left / Time.deltaTime) + normal * Mathf.Clamp((inFront - toWall) * 12f, -3f, 3f);
        }
        else if (toWall > -depth + 0.01f)
        {
            stepped += Time.deltaTime;
            speed = -normal * Mathf.Min(stepSpeed, (toWall + depth) / Time.deltaTime);
        }
        else
        {
            Arrive();
            return;
        }

        Move(speed);
        ShowPose();
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(-normal), 900f * Time.deltaTime);
    }

    void Arrive()
    {
        // On top of a thin wall he would run straight off the other side, because the key is still down.
        bool roomAhead = Hits(transform.position - normal * 0.9f + Vector3.up * 0.5f, Vector3.down, 0.9f, out _);
        Stop(roomAhead ? -normal * controller.walkSpeed : Vector3.zero);
        if (roomAhead) return;
        waiting = controller.StandStill = true;
    }

    void ShowPose()
    {
        float left = Mathf.Clamp01((edge.y - transform.position.y) / animatedHeight);
        float toWall = Vector3.Dot(transform.position - edge, normal);
        float step = Mathf.InverseLerp(body.radius + 0.1f, -depth, toWall);
        animator.SetFloat(Climb, stepped > 0f ? Mathf.Lerp(pullPart, 1f, step) : pullPart * (1f - left));
    }

    void Move(Vector3 speed)
    {
        mine = speed;
        controller.ForcedVelocity = speed;
    }

    /// <summary>Ends the climb. Without a speed, whatever else happened to him goes on.</summary>
    void Stop(Vector3? speed)
    {
        IsClimbing = false;
        bool stillMine = controller.ForcedVelocity == mine;
        if (stillMine) controller.Launch(speed ?? Vector3.zero);
        mine = null;
        airTime = 0f;
        if (animator != null) animator.SetBool(Climbing, false);
    }

    void StopWaiting()
    {
        if (waiting) controller.StandStill = false;
        waiting = false;
    }

    /// <summary>The way the movement keys point, seen from the camera.</summary>
    Vector3 Wish()
    {
        Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        float yaw = controller.cameraTransform != null ? controller.cameraTransform.eulerAngles.y : 0f;
        return Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
    }
}

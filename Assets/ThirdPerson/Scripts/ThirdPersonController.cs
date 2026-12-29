using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Moves the character with WASD / left stick, relative to where the camera is looking.
/// Left Shift sprints, Space jumps, and Space again in the air does a flip. The numbers below can be changed in the Inspector.
/// WallRunner adds running along walls, LedgeClimber climbing onto edges and PlayerSlide sliding. RivalController builds on this script, but decides for itself where to go.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class ThirdPersonController : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("Normal speed, in metres per second.")]
    public float walkSpeed = 3f;
    [Tooltip("Speed while holding Left Shift.")]
    public float sprintSpeed = 6f;
    [Tooltip("How quickly the character reaches full speed.")]
    public float acceleration = 25f;
    [Tooltip("How quickly he slows down from sprinting to walking after letting go of Left Shift. Lower takes longer, which leaves more time to press Ctrl for a slide. Letting go of the movement keys always stops him quickly.")]
    public float sprintSlowdown = 25f;
    [Tooltip("How quickly the character turns to face where it is going, in degrees per second.")]
    public float turnSpeed = 720f;
    [Tooltip("On: he keeps facing where he aims and steps sideways or backwards. Off: he turns to face the way he runs.")]
    public bool strafe = true;

    [Header("Jumping")]
    [Tooltip("How high a jump goes, in metres.")]
    public float jumpHeight = 1.2f;
    public float gravity = -20f;
    [Tooltip("On: pressing jump again in the air does a flip in the direction he is moving, or a backflip when he stands still.")]
    public bool flips = true;
    [Tooltip("How much higher the flip lifts him, in metres.")]
    public float flipHeight = 1f;
    [Tooltip("How long a flip takes, in seconds. The flip animations are made for 0.62.")]
    public float flipTime = 0.62f;
    [Tooltip("How quickly he can change direction after a leap off a wall. Lower keeps more speed.")]
    public float leapSteering = 3f;

    [Header("References")]
    [Tooltip("The camera that decides which way is forward. Uses the Main Camera if left empty.")]
    public Transform cameraTransform;

    /// <summary>Current speed along the ground, used by the walk animation.</summary>
    public float GroundSpeed => new Vector2(velocity.x, velocity.z).magnitude;
    public bool IsGrounded => controller.isGrounded;
    public Vector3 Velocity => velocity;
    /// <summary>While true the character cannot move, for example when knocked out.</summary>
    public bool Frozen { get; set; }

    /// <summary>True from the start of a flip until it is finished or he lands.</summary>
    public bool IsFlipping { get; private set; }
    /// <summary>Which flip: x is -1 left or 1 right, y is 1 forwards or -1 backwards. The other one is 0.</summary>
    public Vector2 FlipDirection { get; private set; }

    /// <summary>While this is set he moves exactly like that, whatever the keys say. The ground pound uses it.</summary>
    public Vector3? ForcedVelocity { get; set; }
    /// <summary>Which sides of him touched something in the last step.</summary>
    public CollisionFlags Touching { get; private set; }
    /// <summary>While true he is firing a barrage or charging a fireball: he can walk and jump, but not sprint or flip.</summary>
    public bool Channeling { get; set; }
    /// <summary>In the middle of a flip, a ground pound, a barrage or a charge, so he cannot start another move.</summary>
    public bool IsBusy => IsFlipping || ForcedVelocity != null && WallSide == 0 && !Sliding || Channeling;
    /// <summary>Which side the wall is on while he runs along one: -1 left, 1 right, 0 when he does not. WallRunner sets it.</summary>
    public int WallSide { get; set; }
    /// <summary>True while he slides over the ground. PlayerSlide sets it.</summary>
    public bool Sliding { get; set; }

    /// <summary>While true the movement keys do nothing, but he can still jump. LedgeClimber uses it on top of a thin wall.</summary>
    public bool StandStill { get; set; }

    CharacterController controller;
    bool canFlip;
    bool leaping;      // after a leap off a wall, until he lands: he keeps most of his speed
    int leapFrame = -1;
    float flipEnd;
    float faceAimUntil;
    InputAction moveAction, sprintAction, jumpAction;
    Vector3 velocity;

    /// <summary>Makes the character face what it is aiming at for a moment.</summary>
    public void FaceAim(float seconds) => faceAimUntil = Time.time + seconds;

    /// <summary>Shoves the character, for example when something hits it.</summary>
    public void Push(Vector3 push)
    {
        // A push without any lift leaves his falling speed alone, or many light hits would make him hover.
        float vertical = push.y > 0f ? Mathf.Max(velocity.y, push.y) : velocity.y;
        velocity = new Vector3(velocity.x + push.x, vertical, velocity.z + push.z);
    }

    /// <summary>Sends the character off at exactly this speed, for example when he bounces off a shield.</summary>
    public void Launch(Vector3 speed)
    {
        ForcedVelocity = null;
        velocity = speed;
    }

    /// <summary>Leaps off a wall or out of a slide. Until he lands he keeps most of this speed, and he can flip once more.</summary>
    public void Leap(Vector3 speed)
    {
        Launch(speed);
        IsFlipping = false;
        canFlip = flips;
        leaping = true;
        leapFrame = Time.frameCount; // the key press that made him leap does not count for a flip
    }

    /// <summary>Puts the character somewhere else straight away.</summary>
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        controller.enabled = false; // the Character Controller would undo the move otherwise
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;
        velocity = Vector3.zero;
        IsFlipping = canFlip = leaping = false;
        ForcedVelocity = null;
        Channeling = StandStill = false;
    }

    /// <summary>Picks the flip that fits the direction he is going, compared to the way he faces.</summary>
    void StartFlip(Vector3 direction)
    {
        // While aiming he may still be turning, so go by where he will be facing.
        Quaternion facing = Time.time < faceAimUntil ? Quaternion.Euler(0f, AimYaw, 0f) : transform.rotation;
        Vector3 local = Quaternion.Inverse(facing) * direction;
        if (direction.sqrMagnitude < 0.01f)
            FlipDirection = Vector2.down; // standing still: a backflip on the spot
        else if (Mathf.Abs(local.x) > Mathf.Abs(local.z) + 0.05f)
            FlipDirection = new Vector2(Mathf.Sign(local.x), 0f);
        else
            FlipDirection = new Vector2(0f, Mathf.Sign(local.z));

        IsFlipping = true;
        flipEnd = Time.time + flipTime;
    }

    /// <summary>Compass direction the character aims in, in degrees. For the player that is where the camera looks.</summary>
    protected virtual float AimYaw => cameraTransform != null ? cameraTransform.eulerAngles.y : 0f;

    protected virtual void Awake()
    {
        controller = GetComponent<CharacterController>();
        SetUp();
    }

    protected virtual void SetUp()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        // These come from Assets/InputSystem_Actions, where the keys can be changed.
        moveAction = InputSystem.actions.FindAction("Player/Move", true);
        sprintAction = InputSystem.actions.FindAction("Player/Sprint", true);
        jumpAction = InputSystem.actions.FindAction("Player/Jump", true);
    }

    /// <summary>Which way to go (length 0 to 1), and whether to sprint or jump.</summary>
    protected virtual Vector3 ReadMovement(out bool sprint, out bool jump)
    {
        Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        jump = jumpAction.WasPressedThisFrame();
        sprint = sprintAction.IsPressed() && !(strafe && input.y < -0.1f); // no sprinting backwards

        // Turn "up on the stick" into "away from the camera".
        return Quaternion.Euler(0f, AimYaw, 0f) * new Vector3(input.x, 0f, input.y);
    }

    protected virtual void Update()
    {
        if (ExitDialog.IsOpen) return;

        if (ForcedVelocity != null && !Frozen)
        {
            velocity = ForcedVelocity.Value;
            Touching = controller.Move(velocity * Time.deltaTime);
            IsFlipping = canFlip = false;
            return;
        }

        bool sprint = false, jump = false;
        Vector3 direction = Frozen ? Vector3.zero : ReadMovement(out sprint, out jump);
        if (StandStill) direction = Vector3.zero;

        float speed = sprint && !Channeling ? sprintSpeed : walkSpeed;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        if (sprintSlowdown < acceleration && !sprint && !Channeling && horizontal.magnitude > walkSpeed && Vector3.Dot(horizontal.normalized, direction) > 0.5f)
            speed = Mathf.Max(walkSpeed, horizontal.magnitude - sprintSlowdown * Time.deltaTime); // still going the same way: ease down to walking
        horizontal = Vector3.MoveTowards(horizontal, direction * speed, (leaping ? leapSteering : acceleration) * Time.deltaTime);

        float vertical = velocity.y;
        if (controller.isGrounded && Time.frameCount != leapFrame) // leaping off this frame, he is already on his way up
        {
            // A small downward push keeps the character on the ground on slopes.
            if (vertical < 0f) vertical = -2f;
            IsFlipping = canFlip = leaping = false;
            if (jump)
            {
                vertical = Mathf.Sqrt(2f * jumpHeight * -gravity);
                canFlip = flips;
            }
        }
        else if (jump && canFlip && !Channeling && Time.frameCount != leapFrame)
        {
            // The second press lifts him a bit more, so there is always time to finish the flip.
            vertical = Mathf.Max(vertical, Mathf.Sqrt(2f * flipHeight * -gravity));
            canFlip = false; // one flip per jump
            StartFlip(direction);
        }
        if (Time.time > flipEnd) IsFlipping = false;
        vertical += gravity * Time.deltaTime;

        velocity = new Vector3(horizontal.x, vertical, horizontal.z);
        CollisionFlags hit = controller.Move(velocity * Time.deltaTime);
        if ((hit & CollisionFlags.Above) != 0 && velocity.y > 0f)
            velocity.y = 0f;

        float turn = turnSpeed;
        bool aiming = Time.time < faceAimUntil;
        bool strafing = strafe && direction.sqrMagnitude > 0.001f;
        if ((aiming || strafing) && !Frozen)
        {
            direction = Quaternion.Euler(0f, AimYaw, 0f) * Vector3.forward;
            if (aiming) turn *= 2.5f; // snap round quickly when aiming
        }

        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion facing = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turn * Time.deltaTime);
        }
    }
}

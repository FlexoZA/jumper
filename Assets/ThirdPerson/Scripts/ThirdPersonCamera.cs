using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Follows a target and orbits around it with the mouse / right stick.
/// Moves closer when a wall is in the way. Clicking in the game captures the mouse; ExitDialog frees it again.
/// </summary>
public class ThirdPersonCamera : MonoBehaviour
{
    [Tooltip("What the camera follows.")]
    public Transform target;
    [Tooltip("Height above the target's feet that the camera looks at.")]
    public float lookHeight = 1.5f;
    [Tooltip("How far behind the target the camera sits.")]
    public float distance = 4.5f;
    [Tooltip("How far the camera sits to the right, so the character does not block the crosshair.")]
    public float shoulderOffset = 0.7f;

    [Header("Looking around")]
    [Tooltip("Degrees turned per pixel of mouse movement.")]
    public float mouseSensitivity = 0.12f;
    [Tooltip("Degrees turned per second with a gamepad stick.")]
    public float stickSensitivity = 180f;
    public float minPitch = -30f;
    public float maxPitch = 70f;

    [Header("Walls")]
    [Tooltip("Which layers the camera should not pass through.")]
    public LayerMask obstacles = Physics.DefaultRaycastLayers;
    public float cameraRadius = 0.2f;

    InputAction lookAction;
    float yaw;
    float pitch = 15f;
    float tilt, wantedTilt;          // leaning over, while running along a wall
    float shoulder = 1f, wantedShoulder = 1f; // 1 is over the right shoulder, -1 over the left

    float sunk;

    /// <summary>How far the camera sinks, in metres, for example during a slide.</summary>
    public float Sink { get; set; }

    /// <summary>Leans the camera over by that many degrees, and looks over the shoulder away from the wall. Side: -1 left, 1 right, 0 none.</summary>
    public void Lean(int wallSide, float degrees)
    {
        wantedTilt = degrees;
        wantedShoulder = wallSide > 0 ? -1f : 1f;
    }

    void Start()
    {
        lookAction = InputSystem.actions.FindAction("Player/Look", true);
        if (target != null) yaw = target.eulerAngles.y;
        Cursor.lockState = CursorLockMode.Locked;
    }

    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
    }

    void Update()
    {
        if (ExitDialog.IsOpen) return; // also while choosing a hero
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            Cursor.lockState = CursorLockMode.Locked;
    }

    // LateUpdate runs after the character has moved, so the camera never lags a frame behind.
    void LateUpdate()
    {
        if (target == null || ExitDialog.IsOpen) return;

        Vector2 look = lookAction.ReadValue<Vector2>();
        bool usingMouse = lookAction.activeControl?.device is Pointer;
        if (usingMouse)
            look = Cursor.lockState == CursorLockMode.Locked ? look * mouseSensitivity : Vector2.zero;
        else
            look *= stickSensitivity * Time.deltaTime;

        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        float smooth = 1f - Mathf.Exp(-9f * Time.deltaTime);
        sunk = Mathf.Lerp(sunk, Sink, smooth);
        Vector3 focus = target.position + Vector3.up * (lookHeight - sunk);
        Vector3 backwards = rotation * Vector3.back;

        // Step sideways over the shoulder first, less if there is a wall on that side.
        tilt = Mathf.Lerp(tilt, wantedTilt, smooth);
        shoulder = Mathf.Lerp(shoulder, wantedShoulder, smooth);
        if (Mathf.Abs(tilt - wantedTilt) < 0.01f) tilt = wantedTilt;
        if (Mathf.Abs(shoulder - wantedShoulder) < 0.001f) shoulder = wantedShoulder;
        Vector3 sideways = rotation * Vector3.right * Mathf.Sign(shoulder);
        focus += sideways * FreeDistance(focus, sideways, shoulderOffset * Mathf.Abs(shoulder));

        transform.SetPositionAndRotation(focus + backwards * FreeDistance(focus, backwards, distance), rotation * Quaternion.Euler(0f, 0f, tilt));
    }

    static readonly RaycastHit[] hits = new RaycastHit[16];

    /// <summary>How far the camera can move before it reaches a wall. Characters running past do not count.</summary>
    float FreeDistance(Vector3 from, Vector3 direction, float wanted)
    {
        int count = Physics.SphereCastNonAlloc(from, cameraRadius, direction, hits, wanted, obstacles, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (hits[i].distance > 0f && hits[i].distance < wanted && !(hits[i].collider is CharacterController))
                wanted = hits[i].distance;
        return wanted;
    }
}

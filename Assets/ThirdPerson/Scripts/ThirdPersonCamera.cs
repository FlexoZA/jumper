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
        if (ExitDialog.IsOpen) return;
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
        Vector3 focus = target.position + Vector3.up * lookHeight;
        Vector3 backwards = rotation * Vector3.back;

        // Step sideways over the shoulder first, less if there is a wall on that side.
        Vector3 sideways = rotation * Vector3.right;
        focus += sideways * FreeDistance(focus, sideways, shoulderOffset);

        transform.SetPositionAndRotation(focus + backwards * FreeDistance(focus, backwards, distance), rotation);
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

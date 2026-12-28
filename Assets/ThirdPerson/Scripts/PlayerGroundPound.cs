using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lets the player do the ground pound. Q (or the right shoulder button) jumps up, the crosshair moves the marker,
/// and Q again or the attack button comes down straight away.
/// </summary>
public class PlayerGroundPound : MonoBehaviour
{
    public GroundPound pound;
    [Tooltip("The keys for it.")]
    public InputAction poundAction = new InputAction("Ground Pound", InputActionType.Button);
    [Tooltip("How long he can hang in the air to aim, in seconds.")]
    public float aimTime = 1.5f;
    [Tooltip("Dark cover over the picture on screen. It shrinks until the move is ready again.")]
    public RectTransform cooldownCover;

    static readonly RaycastHit[] hits = new RaycastHit[24];
    InputAction attackAction;
    Transform cam;

    void Awake()
    {
        attackAction = InputSystem.actions.FindAction("Player/Attack", true);
        cam = Camera.main.transform;
    }

    void OnEnable() => poundAction.Enable();
    void OnDisable() => poundAction.Disable();

    void Update()
    {
        cooldownCover.anchorMax = new Vector2(1f, pound.CooldownLeft);
        if (ExitDialog.IsOpen) return;

        bool pressed = poundAction.WasPressedThisFrame();
        if (pound.IsBusy)
        {
            pound.AimAt(AimPoint());
            if (pressed || attackAction.WasPressedThisFrame()) pound.Drop();
        }
        else if (pressed)
        {
            pound.Begin(AimPoint(), aimTime, 0f);
        }
    }

    /// <summary>The spot under the crosshair, or far away when he looks at the sky.</summary>
    Vector3 AimPoint()
    {
        int count = Physics.RaycastNonAlloc(cam.position, cam.forward, hits, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = 100f;
        Vector3 point = cam.position + cam.forward * best;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider is CharacterController || hits[i].distance >= best) continue;
            best = hits[i].distance;
            point = hits[i].point + hits[i].normal * 0.5f; // in front of a wall, not inside it
        }
        return point;
    }
}

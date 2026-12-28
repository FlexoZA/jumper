using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lets the player put up a shield. R (or the north button on a gamepad) shows the area under the crosshair,
/// and the attack button casts the shield there. R again or the right mouse button puts the marker away.
/// </summary>
public class PlayerShield : MonoBehaviour
{
    [Tooltip("The keys that show and hide the area.")]
    public InputAction aimAction = new InputAction("Shield", InputActionType.Button);
    [Tooltip("The keys that only hide it.")]
    public InputAction cancelAction = new InputAction("Cancel Shield", InputActionType.Button);
    [Tooltip("How far away he can put it, in metres.")]
    public float range = 10f;
    [Tooltip("Seconds before he can cast another one, counted from when the last one is gone.")]
    public float cooldown = 8f;

    [Header("References")]
    [Tooltip("The size, time and strength of the shield are on this prefab.")]
    public Shield shieldPrefab;
    public PoundMarker markerPrefab;
    public FireballShooter shooter;
    public ThirdPersonController controller;
    public Animator animator;
    [Tooltip("Dark cover over the picture on screen. It shrinks until the shield is ready again.")]
    public RectTransform cooldownCover;
    [Tooltip("Lights up around the picture while he picks a place.")]
    public GameObject aimingFrame;

    /// <summary>True while the area is showing.</summary>
    public bool IsAiming { get; private set; }
    /// <summary>The shield that is standing now, if there is one.</summary>
    public Shield Current { get; private set; }
    /// <summary>1 while a shield is standing, then going down to 0 when he can cast again.</summary>
    public float CooldownLeft => Current != null && Current.IsStanding ? 1f : Mathf.Clamp01((readyTime - Time.time) / cooldown);

    static readonly int Cast = Animator.StringToHash("Cast");
    static readonly RaycastHit[] hits = new RaycastHit[24];
    PoundMarker marker;
    Transform cam;
    float readyTime = -1f;

    void Awake() => cam = Camera.main.transform;

    void OnEnable()
    {
        aimAction.Enable();
        cancelAction.Enable();
    }

    void OnDisable()
    {
        aimAction.Disable();
        cancelAction.Disable();
        StopAiming();
    }

    void Update()
    {
        if (Current != null)
        {
            readyTime = Time.time + cooldown;
            if (!Current.IsStanding) Current = null;
        }
        cooldownCover.anchorMax = new Vector2(1f, CooldownLeft);
        if (ExitDialog.IsOpen) return;

        // Being knocked out or starting another move puts the marker away. A flip does not.
        bool otherMove = controller.IsBusy && !controller.IsFlipping;
        if (!IsAiming)
        {
            if (aimAction.WasPressedThisFrame() && CooldownLeft <= 0f && !controller.Frozen && !otherMove)
            {
                IsAiming = true;
                shooter.Blocked = true;
                aimingFrame.SetActive(true);
                marker = Instantiate(markerPrefab);
                ShowMarker();
            }
            return;
        }

        if (controller.Frozen || otherMove || aimAction.WasPressedThisFrame() || cancelAction.WasPressedThisFrame())
        {
            StopAiming();
            return;
        }

        bool possible = ShowMarker();
        if (possible && !controller.IsBusy && shooter.AttackPressed())
        {
            Current = Instantiate(shieldPrefab, place, Quaternion.identity);
            Current.owner = transform;
            controller.FaceAim(0.5f);
            animator.SetTrigger(Cast);
            StopAiming();
        }
    }

    // The click that casts the shield is over now, so the next one can throw fireballs again.
    void LateUpdate()
    {
        if (!IsAiming) shooter.Blocked = false;
    }

    void StopAiming()
    {
        IsAiming = false;
        aimingFrame.SetActive(false);
        if (marker != null) Destroy(marker.gameObject);
    }

    // ---------------------------------------------------------------- where to put it

    Vector3 place;

    bool ShowMarker()
    {
        bool found = FindPlace(out Vector3 normal);
        marker.gameObject.SetActive(found);
        if (found) marker.Show(place, normal, shieldPrefab.radius, 0f, false);
        return found;
    }

    /// <summary>The ground under the crosshair, or as far that way as he can reach.</summary>
    bool FindPlace(out Vector3 normal)
    {
        Vector3 here = transform.position;
        Vector3 aim = Nearest(cam.position, cam.forward, 100f, out RaycastHit seen)
            ? seen.point + seen.normal * 0.3f
            : cam.position + cam.forward * 100f;
        Vector3 flat = Vector3.ClampMagnitude(new Vector3(aim.x - here.x, 0f, aim.z - here.z), range);
        float top = Mathf.Clamp(aim.y, here.y, here.y + 4f) + 1.5f;

        // Nothing to stand on there, for example past the edge? Then a bit nearer.
        for (float part = 1f; part > -0.01f; part -= 0.05f)
        {
            Vector3 above = here + flat * part;
            above.y = top;
            if (!Nearest(above, Vector3.down, 12f, out RaycastHit ground) || ground.normal.y < 0.6f) continue;
            place = ground.point;
            normal = ground.normal;
            return true;
        }
        normal = Vector3.up;
        return false;
    }

    /// <summary>The first thing on that line that is not a character.</summary>
    static bool Nearest(Vector3 from, Vector3 direction, float distance, out RaycastHit nearest)
    {
        nearest = default;
        float best = float.MaxValue;
        int count = Physics.RaycastNonAlloc(from, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider is CharacterController || hits[i].distance >= best) continue;
            best = hits[i].distance;
            nearest = hits[i];
        }
        return best < float.MaxValue;
    }
}

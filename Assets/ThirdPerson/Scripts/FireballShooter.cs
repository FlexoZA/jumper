using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Shoots a fireball from the character's hand towards the crosshair in the middle of the screen.
/// Left mouse button, or the west button (X / Square) on a gamepad.
/// </summary>
public class FireballShooter : MonoBehaviour
{
    [Tooltip("The fireball to shoot.")]
    public Fireball fireballPrefab;
    [Tooltip("Where the fireball appears.")]
    public Transform hand;
    public ThirdPersonController controller;
    public Animator animator;

    [Header("Casting")]
    [Tooltip("Shortest time between two fireballs, in seconds.")]
    public float cooldown = 0.45f;
    [Tooltip("Time between the click and the fireball leaving the hand, so the arm can come up first.")]
    public float releaseDelay = 0.12f;
    [Tooltip("How long he keeps facing the crosshair after shooting.")]
    public float faceAimTime = 0.7f;
    [Tooltip("How far away the crosshair can pick a target, in metres.")]
    public float aimRange = 100f;

    [Header("Sound")]
    public AudioSource soundSource;
    public SoundSet throwSound;

    static readonly int Cast = Animator.StringToHash("Cast");
    InputAction attackAction;
    Transform cam;
    float nextShotTime;
    bool mouseWasCaptured;

    void Awake()
    {
        attackAction = InputSystem.actions.FindAction("Player/Attack", true);
        cam = Camera.main.transform;
    }

    void Update()
    {
        if (ExitDialog.IsOpen || Blocked || controller.Frozen || controller.IsBusy) return;
        if (Time.time < nextShotTime || !AttackPressed()) return;

        nextShotTime = Time.time + cooldown;
        StartCoroutine(Shoot());
    }

    /// <summary>While true the attack button is needed for something else, such as casting the shield.</summary>
    public bool Blocked { get; set; }

    /// <summary>Whether the attack button was pressed just now. A click that only captures the mouse does not count.</summary>
    public bool AttackPressed()
    {
        return attackAction.WasPressedThisFrame() && ClickCounts(attackAction);
    }

    /// <summary>False for a mouse click while the mouse is not captured by the game.</summary>
    public bool ClickCounts(InputAction action) => !(action.activeControl?.device is Mouse) || mouseWasCaptured;

    void LateUpdate()
    {
        mouseWasCaptured = Cursor.lockState == CursorLockMode.Locked;
    }

    IEnumerator Shoot()
    {
        controller.FaceAim(faceAimTime);
        animator.SetTrigger(Cast);
        yield return new WaitForSeconds(releaseDelay);
        if (controller.Frozen) yield break; // knocked out before he could throw it

        Throw(fireballPrefab, hand, 0f);
        throwSound.Play(soundSource);
    }

    /// <summary>Sends one fireball from that hand to the crosshair, or up to "spread" degrees beside it.</summary>
    public Fireball Throw(Fireball prefab, Transform from, float spread)
    {
        Vector3 chest = transform.position + Vector3.up * 1.25f;
        Vector3 start = from.position + cam.forward * 0.25f;
        Vector3 direction = (AimPoint() - start).normalized;

        // When standing right against a wall the hand can be inside it, so start from the chest instead.
        if (Physics.Linecast(chest, start, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            start = chest;
            direction = cam.forward;
        }

        Vector2 stray = Random.insideUnitCircle * spread;
        Fireball ball = Instantiate(prefab, start, Quaternion.LookRotation(direction) * Quaternion.Euler(stray.x, stray.y, 0f));
        ball.owner = transform;
        return ball;
    }

    /// <summary>The point in the world that is under the crosshair.</summary>
    Vector3 AimPoint()
    {
        // Begin level with the character, so things between the camera and his back are ignored.
        float skip = Mathf.Max(0f, Vector3.Dot(transform.position + Vector3.up - cam.position, cam.forward)) + 0.5f;
        Vector3 from = cam.position + cam.forward * skip;
        if (Physics.Raycast(from, cam.forward, out RaycastHit hit, aimRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return hit.point;
        return from + cam.forward * aimRange;
    }
}

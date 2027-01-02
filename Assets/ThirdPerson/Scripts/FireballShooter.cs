using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Shoots a fireball, or a lightning bolt, from the character's hand towards the crosshair in the middle of the screen.
/// Left mouse button, or the west button (X / Square) on a gamepad.
/// </summary>
public class FireballShooter : MonoBehaviour
{
    [Tooltip("The fireball to shoot.")]
    public Fireball fireballPrefab;
    [Tooltip("Where the fireball appears.")]
    public Transform hand;

    [Header("Lightning")]
    [Tooltip("With this he shoots lightning bolts instead of fireballs. PlayerHero fills it in for the lightning hero.")]
    public LightningBolt boltPrefab;
    [Tooltip("A bolt always hits what is under the crosshair, so it does less damage than a fireball.")]
    public float boltDamage = 16f;
    public float boltKnockback = 6f;
    public float boltRange = 40f;

    [Header("Character")]
    [Tooltip("Optional. The upgrade that makes the attack jump to one more enemy.")]
    public ChainAttack chain;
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

    static readonly RaycastHit[] hits = new RaycastHit[16];
    static readonly int Cast = Animator.StringToHash("Cast");
    static readonly int CastSpeed = Animator.StringToHash("CastSpeed");
    InputAction attackAction;
    Transform cam;
    float nextShotTime, pressedTime = -10f;
    const float earlyClick = 0.2f;
    bool mouseWasCaptured;

    void Awake()
    {
        attackAction = InputSystem.actions.FindAction("Player/Attack", true);
        cam = Camera.main.transform;
    }

    void Update()
    {
        if (ExitDialog.IsOpen || Blocked || controller.Frozen || controller.IsBusy)
        {
            pressedTime = -10f;
            return;
        }
        if (AttackPressed()) pressedTime = Time.time;
        // A click that comes a moment too early still counts, so fast clicking gives the full speed.
        if (Time.time < nextShotTime || Time.time > pressedTime + earlyClick) return;

        pressedTime = -10f;
        nextShotTime = Time.time + cooldown / AttackSpeed;
        StartCoroutine(Shoot());
    }

    /// <summary>How many times faster than normal he attacks. PlayerLevel raises it with his kills.</summary>
    public float AttackSpeed { get; set; } = 1f;
    /// <summary>1 right after an attack, 0 when he can attack again.</summary>
    public float CooldownLeft => Mathf.Clamp01((nextShotTime - Time.time) * AttackSpeed / cooldown);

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
        animator.SetFloat(CastSpeed, AttackSpeed);
        animator.SetTrigger(Cast);
        yield return new WaitForSeconds(releaseDelay / AttackSpeed);
        if (controller.Frozen) yield break; // knocked out before he could throw it

        if (boltPrefab != null)
        {
            StrikeBolt();
            yield break;
        }
        Fireball ball = Throw(fireballPrefab, hand, 0f);
        if (chain != null) ball.Hit = chain.Jump;
        throwSound.Play(soundSource);
    }

    void StrikeBolt()
    {
        Vector3 chest = transform.position + Vector3.up * 1.25f;
        Vector3 end = ZapAlong(transform, chest, AimPoint() - chest, boltRange, boltDamage, boltKnockback, false, BoltAbility, out Health struck);
        Instantiate(boltPrefab).Strike(hand.position, end); // the bolt makes its own sound
        if (chain != null && struck != null) chain.Jump(struck, end);
    }

    /// <summary>Lightning from that point to the crosshair. Hurts the first thing in the way and returns where it ends.</summary>
    public Vector3 Zap(Vector3 from, float range, float damage, float knockback, bool small, Ability ability) =>
        ZapAlong(transform, from, AimPoint() - from, range, damage, knockback, small, ability, out _);

    /// <summary>What the normal attack of the lightning hero is, for whoever is hit by it.</summary>
    public Ability BoltAbility => new Ability { kind = AbilityKind.Shot, bolt = boltPrefab, damage = boltDamage, knockback = boltKnockback };

    /// <summary>Lightning from that point in that direction, by anybody. "struck" is the character that was hurt, if there was one.</summary>
    public static Vector3 ZapAlong(Transform shooter, Vector3 from, Vector3 direction, float range, float damage, float knockback, bool small, Ability ability, out Health struck)
    {
        struck = null;
        direction = direction.normalized;
        RaycastHit nearest = default;
        float distance = range;
        int count = Physics.SphereCastNonAlloc(from, 0.12f, direction, hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform.IsChildOf(shooter) || hits[i].distance <= 0f || hits[i].distance >= distance) continue;
            distance = hits[i].distance;
            nearest = hits[i];
        }

        if (Shield.Stops(from, direction, distance, shooter, out Shield shield, out Vector3 point))
        {
            if (damage > 0f) shield.Absorb(damage, point);
            return point;
        }
        if (nearest.collider == null) return from + direction * range;
        if (damage <= 0f) return nearest.point;

        Vector3 push = new Vector3(direction.x, 0f, direction.z).normalized * knockback;
        Health health = nearest.collider.GetComponent<Health>();
        if (health != null)
        {
            if (small) health.TakeSmallHit(damage, push, shooter, ability);
            else health.TakeHit(damage, push + Vector3.up * 2.5f, shooter, ability);
            if (health.LastHitTime == Time.time) struck = health;
        }
        if (nearest.rigidbody != null) nearest.rigidbody.AddForceAtPosition(direction * knockback * 0.6f, nearest.point, ForceMode.VelocityChange);
        return nearest.point;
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

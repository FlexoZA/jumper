using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The player's charged fireball, or ball of lightning. Hold the right mouse button (or the right trigger) and a fireball grows above his hands.
/// Let go to throw it: the longer it was held, the bigger it is and the harder it hits.
/// He can walk and jump meanwhile, but not sprint, flip or do another attack.
/// </summary>
public class ChargedShot : MonoBehaviour
{
    [Tooltip("The buttons for it.")]
    public InputAction chargeAction = new InputAction("Charged Fireball", InputActionType.Button);

    [Header("Charging")]
    [Tooltip("Seconds of holding until it is fully charged. He can hold it longer, but it does not get stronger.")]
    public float chargeTime = 1.5f;
    [Tooltip("Seconds before he can charge again, counted from the throw.")]
    public float cooldown = 4f;

    [Header("From a quick click (X) to fully charged (Y)")]
    [Tooltip("Damage of a direct hit. A normal fireball does 25.")]
    public Vector2 damage = new Vector2(20f, 85f);
    [Tooltip("Size of the fireball, in metres across.")]
    public Vector2 size = new Vector2(0.3f, 1f);
    [Tooltip("How far the explosion reaches, in metres. A normal one reaches 3.")]
    public Vector2 explosionRadius = new Vector2(2.5f, 5.5f);
    [Tooltip("How hard a character is pushed back.")]
    public Vector2 knockback = new Vector2(8f, 15f);

    [Header("References")]
    [Tooltip("The fireball he throws. Its speed is on the fireball itself.")]
    public Fireball fireballPrefab;
    public Transform leftHand, rightHand;
    public FireballShooter shooter;
    public ThirdPersonController controller;
    public Animator animator;
    [Tooltip("The fireball that grows above his hands.")]
    public Transform heldBall;
    public Light heldGlow;
    [Tooltip("Sparks that are pulled in while it grows.")]
    public ParticleSystem gathering;
    [Tooltip("One flash when it is fully charged.")]
    public ParticleSystem fullFlash;
    [Tooltip("Ring around the crosshair that fills up.")]
    public Image chargeRing;
    public Color ringColor = new Color(1f, 0.55f, 0.12f, 0.95f), fullRingColor = new Color(1f, 0.93f, 0.55f, 1f);
    [Tooltip("Dark cover over the picture on screen. It shrinks until he can charge again.")]
    public RectTransform cooldownCover;

    [Header("Sound")]
    [Tooltip("Loops while he charges, and gets higher and louder.")]
    public AudioSource chargeSound;
    public SoundSet fullSound, throwSound;

    /// <summary>True while he is holding a fireball.</summary>
    public bool IsCharging { get; private set; }
    /// <summary>How far it is charged, from 0 to 1.</summary>
    public float Charge { get; private set; }
    /// <summary>1 just after throwing, going down to 0 when he can charge again.</summary>
    public float CooldownLeft => IsCharging ? 1f : Mathf.Clamp01((readyTime - Time.time) / cooldown);

    static readonly int Charging = Animator.StringToHash("Charging Up");
    static readonly int Heave = Animator.StringToHash("Heave");
    float readyTime = -1f, loudness, brightness;

    void Awake()
    {
        if (brightness <= 0f) GetReady();
    }

    /// <summary>Remembers how loud and bright it should be. PlayerHero calls this when it has changed the ball and the sound.</summary>
    public void GetReady()
    {
        loudness = chargeSound.volume;
        brightness = heldGlow.intensity;
        ShowBall(false);
    }

    void OnEnable() => chargeAction.Enable();

    void OnDisable()
    {
        chargeAction.Disable();
        if (IsCharging) Stop();
    }

    void Update()
    {
        cooldownCover.anchorMax = new Vector2(1f, CooldownLeft);
        if (ExitDialog.IsOpen)
        {
            // Letting go while the game is paused puts it away instead of throwing it.
            if (IsCharging && !chargeAction.IsPressed()) Stop();
            return;
        }

        if (!IsCharging)
        {
            // While the shield marker is showing, this click only puts the marker away.
            if (Time.time < readyTime || shooter.Blocked || controller.Frozen || controller.IsBusy) return;
            if (chargeAction.WasPressedThisFrame() && shooter.ClickCounts(chargeAction)) Begin();
            return;
        }

        if (controller.Frozen || !controller.Channeling) // knocked out or put somewhere else
        {
            Stop();
            return;
        }

        controller.FaceAim(0.3f);
        bool wasFull = Charge >= 1f;
        Charge = Mathf.Clamp01(Charge + Time.deltaTime / chargeTime);
        if (Charge >= 1f && !wasFull)
        {
            fullSound.Play(shooter.soundSource);
            fullFlash.Play();
        }
        chargeSound.pitch = Mathf.Lerp(0.7f, 1.35f, Charge);
        chargeSound.volume = loudness * Mathf.Lerp(0.35f, 1f, Charge);
        chargeRing.fillAmount = Charge;
        chargeRing.color = Charge < 1f ? ringColor : Color.Lerp(ringColor, fullRingColor, 0.6f + 0.4f * Mathf.Sin(Time.time * 14f));

        if (!chargeAction.IsPressed()) Throw();
    }

    // After the animation has moved the hands, so the ball stays above them.
    void LateUpdate()
    {
        if (!IsCharging) return;
        float across = Mathf.Lerp(size.x, size.y, Charge);
        if (Charge >= 1f) across *= 1f + 0.04f * Mathf.Sin(Time.time * 22f);
        heldBall.position = (leftHand.position + rightHand.position) * 0.5f + Vector3.up * (across * 0.5f + 0.06f);
        heldBall.localScale = Vector3.one * across;
        heldGlow.intensity = brightness * Mathf.Lerp(0.3f, 1f, Charge);
    }

    void Begin()
    {
        IsCharging = controller.Channeling = true;
        Charge = 0f;
        animator.ResetTrigger(Heave);
        animator.SetBool(Charging, true);
        chargeSound.volume = 0f;
        chargeSound.Play();
        chargeRing.fillAmount = 0f;
        ShowBall(true);
        gathering.Play();
    }

    void Throw()
    {
        Fireball ball = shooter.Throw(fireballPrefab, heldBall, 0f);
        ball.charged = true;
        ball.damage = Mathf.Lerp(damage.x, damage.y, Charge);
        ball.explosionRadius = Mathf.Lerp(explosionRadius.x, explosionRadius.y, Charge);
        ball.knockback = Mathf.Lerp(knockback.x, knockback.y, Charge);
        float across = Mathf.Lerp(size.x, size.y, Charge);
        ball.radius = across * 0.4f;
        ball.transform.localScale = Vector3.one * across;
        ball.explosionScale = ball.explosionRadius / 3f; // the explosion is drawn for a reach of 3 metres
        throwSound.Play(shooter.soundSource, Mathf.Lerp(0.6f, 1f, Charge));
        animator.SetTrigger(Heave);
        readyTime = Time.time + cooldown;
        Stop();
    }

    /// <summary>Puts everything away. Without a throw there is nothing to recharge.</summary>
    void Stop()
    {
        IsCharging = controller.Channeling = false;
        animator.SetBool(Charging, false);
        chargeSound.Stop();
        gathering.Stop();
        ShowBall(false);
    }

    void ShowBall(bool show)
    {
        heldBall.gameObject.SetActive(show);
        chargeRing.gameObject.SetActive(show);
    }
}

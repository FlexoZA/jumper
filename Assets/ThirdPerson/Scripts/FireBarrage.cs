using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's barrage. E (or the left shoulder button) fires a stream of small fireballs from both hands
/// for a few seconds. He can walk and jump meanwhile, but not sprint, flip or do another attack.
/// </summary>
public class FireBarrage : MonoBehaviour
{
    [Tooltip("The keys for it.")]
    public InputAction barrageAction = new InputAction("Fire Barrage", InputActionType.Button);

    [Header("The stream")]
    [Tooltip("How long he keeps firing, in seconds.")]
    public float duration = 2.5f;
    [Tooltip("Fireballs per second, from both hands together. The damage of each one is on the fireball itself.")]
    public float ballsPerSecond = 12f;
    [Tooltip("How far the fireballs stray from the crosshair, in degrees.")]
    public float spread = 1.2f;
    [Tooltip("Seconds before the first fireball, so the arms can come up.")]
    public float windUp = 0.2f;
    [Tooltip("Seconds before he can do it again, counted from the end.")]
    public float cooldown = 7f;

    [Header("References")]
    public Fireball fireballPrefab;
    public Transform leftHand, rightHand;
    public FireballShooter shooter;
    public ThirdPersonController controller;
    public Animator animator;
    [Tooltip("Flames around the hands while he fires.")]
    public ParticleSystem[] handFlames;
    [Tooltip("Dark cover over the picture on screen. It shrinks until the barrage is ready again.")]
    public RectTransform cooldownCover;

    [Header("Sound")]
    [Tooltip("Loops while he fires.")]
    public AudioSource streamSound;

    /// <summary>True while he is firing.</summary>
    public bool IsFiring { get; private set; }
    /// <summary>1 just after using it, going down to 0 when it is ready again.</summary>
    public float CooldownLeft => IsFiring ? 1f : Mathf.Clamp01((readyTime - Time.time) / cooldown);

    static readonly int Barrage = Animator.StringToHash("Barrage");
    float readyTime = -1f, loudness;

    void Awake() => loudness = streamSound.volume;
    void OnEnable() => barrageAction.Enable();

    void OnDisable()
    {
        barrageAction.Disable();
        if (!IsFiring) return;
        StopAllCoroutines();
        End();
    }

    void Update()
    {
        cooldownCover.anchorMax = new Vector2(1f, CooldownLeft);

        // The roar dies away quickly instead of stopping dead.
        if (!IsFiring && streamSound.isPlaying)
        {
            streamSound.volume = Mathf.MoveTowards(streamSound.volume, 0f, loudness * Time.deltaTime / 0.2f);
            if (streamSound.volume <= 0f) streamSound.Stop();
        }

        if (ExitDialog.IsOpen || IsFiring || Time.time < readyTime || controller.Frozen || controller.IsBusy) return;
        if (barrageAction.WasPressedThisFrame()) StartCoroutine(Fire());
    }

    IEnumerator Fire()
    {
        IsFiring = controller.Channeling = true;
        animator.SetBool(Barrage, true);
        foreach (ParticleSystem flames in handFlames) flames.Play();

        bool left = true;
        float next = windUp;
        for (float t = 0f; t < windUp + duration; t += Time.deltaTime)
        {
            controller.FaceAim(0.3f);
            if (t >= windUp && !streamSound.isPlaying)
            {
                streamSound.volume = loudness;
                streamSound.Play();
            }
            // Catches up after a slow frame, so the number of fireballs stays the same.
            for (; next <= t; next += 1f / ballsPerSecond)
            {
                shooter.Throw(fireballPrefab, left ? leftHand : rightHand, spread);
                left = !left;
            }
            yield return null;
            if (controller.Frozen || !controller.Channeling) break; // knocked out or put somewhere else
        }
        End();
    }

    void End()
    {
        IsFiring = controller.Channeling = false;
        animator.SetBool(Barrage, false);
        foreach (ParticleSystem flames in handFlames) flames.Stop();
        readyTime = Time.time + cooldown;
    }
}

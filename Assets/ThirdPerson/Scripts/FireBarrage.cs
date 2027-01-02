using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's barrage. E (or the left shoulder button) fires a stream of small fireballs from both hands
/// for a few seconds, or two thunderbolts that stay on for the lightning hero. He can walk and jump meanwhile, but not sprint, flip or do another attack.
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

    [Header("Lightning")]
    [Tooltip("With these he holds two beams instead of a stream. PlayerHero fills them in for the lightning hero.")]
    public LightningBeam[] beams;
    [Tooltip("Damage of each beam, per second that it touches somebody.")]
    public float beamDamage = 14f;
    public float beamRange = 24f;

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

    float nextHurt;

    /// <summary>Remembers how loud the sound should be. PlayerHero calls this when it has changed the sound.</summary>
    public void GetReady() => loudness = streamSound.volume;

    void Awake()
    {
        if (loudness <= 0f) GetReady();
    }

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
        nextHurt = windUp;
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
            if (beams.Length > 0)
            {
                if (t >= windUp) Beam(t);
            }
            else for (; next <= t; next += 1f / ballsPerSecond)
            {
                shooter.Throw(fireballPrefab, left ? leftHand : rightHand, spread);
                left = !left;
            }
            yield return null;
            if (controller.Frozen || !controller.Channeling) break; // knocked out or put somewhere else
        }
        End();
    }

    /// <summary>Keeps both beams on the crosshair. They hurt five times a second.</summary>
    void Beam(float time)
    {
        const float hurtEvery = 0.2f;
        bool hurtNow = time >= nextHurt;
        if (hurtNow) nextHurt += hurtEvery;
        for (int i = 0; i < beams.Length; i++)
        {
            Vector3 from = transform.position + Vector3.up * 1.2f + transform.right * (i == 0 ? -0.2f : 0.2f);
            Vector3 end = shooter.Zap(from, beamRange, hurtNow ? beamDamage * hurtEvery : 0f, 0.4f, true,
                hurtNow ? new Ability { kind = AbilityKind.Barrage, beams = beams, damage = beamDamage } : null);
            beams[i].Show(i == 0 ? leftHand.position : rightHand.position, end);
        }
    }

    void End()
    {
        foreach (LightningBeam beam in beams) beam.Hide();
        IsFiring = controller.Channeling = false;
        animator.SetBool(Barrage, false);
        foreach (ParticleSystem flames in handFlames) flames.Stop();
        readyTime = Time.time + cooldown;
    }
}

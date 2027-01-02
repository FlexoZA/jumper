using System.Collections;
using UnityEngine;

/// <summary>
/// Pyro's main ability. When he is hit by the same ability twice in a row, he catches it and casts it back at the one who shot it.
/// His claws glow after the first hit, in the colour of what hit him. A hit with another ability makes him forget the first one.
/// The hits still hurt him.
/// </summary>
public class PyroCastBack : MonoBehaviour
{
    public enum Step { None = 0, Catch = 1, Throw = 2, Stream = 3 }

    [Tooltip("Hits with the same ability before he casts it back.")]
    public int hitsNeeded = 2;
    [Tooltip("A barrage or a beam that stays on him counts as another hit after this many seconds.")]
    public float streamHitTime = 0.8f;
    [Tooltip("Seconds between catching it and casting it. This is the warning, so longer is easier.")]
    public float catchTime = 0.65f;
    [Tooltip("How long before he casts it he stops following with his aim. Longer is easier to dodge.")]
    public float aimLockTime = 0.15f;
    [Tooltip("How hard it hits compared to the original. 1 is just as hard.")]
    [Range(0f, 1.5f)] public float damageShare = 0.75f;

    [Header("A barrage or beams")]
    public float streamTime = 1.4f;
    public float ballsPerSecond = 12f;
    [Tooltip("How fast it follows, in degrees per second. Lower is easier to outrun.")]
    public float streamTurnSpeed = 35f;

    [Header("Ground pound")]
    [Tooltip("How long he hangs in the air, and how long before he falls the marker stays put.")]
    public float poundAimTime = 0.9f;
    public float poundLockTime = 0.5f;

    [Header("References")]
    public BrawlerController controller;
    public BrawlerAttack attack;
    public Health health;
    public Animator animator;
    public GroundPound pound;
    public Transform leftHand, rightHand;
    [Tooltip("On his claws, as long as he remembers a hit.")]
    public ParticleSystem[] handGlow;
    [Tooltip("The ball between his claws after he catches it.")]
    public ParticleSystem caughtBall;
    [Tooltip("Flash at the moment he catches it.")]
    public ParticleSystem catchFlash;
    public Light glow;
    public Color fireColor = new Color(1f, 0.45f, 0.08f), lightningColor = new Color(0.35f, 0.7f, 1f);

    [Header("Sound")]
    public AudioSource soundSource;
    public SoundSet rememberSound, catchSound, throwSound;
    [Tooltip("Loops while he casts a barrage or beams back.")]
    public AudioSource streamSound;

    public Step Current { get; private set; }
    /// <summary>True from the moment he catches an ability until he has cast it back.</summary>
    public bool IsCasting { get; private set; }
    /// <summary>The ability that hit him last, or nothing, and how many times in a row.</summary>
    public AbilityKind? Remembered => memory?.kind;
    public int HitCount { get; private set; }
    /// <summary>How many abilities he has cast back.</summary>
    public int CastCount { get; private set; }

    static readonly int CastBackStep = Animator.StringToHash("CastBack");
    Ability memory;
    Transform shooter;
    Fireball kept;              // a copy of the ball that hit him, switched off
    LightningBeam[] ownBeams = new LightningBeam[0];
    float countedTime, brightness;

    void Awake()
    {
        brightness = glow.intensity;
        glow.enabled = false;
    }

    void OnEnable() => health.Struck += TakeIn;

    void OnDisable()
    {
        health.Struck -= TakeIn;
        StopAllCoroutines();
        End();
    }

    void Update()
    {
        if (controller.Frozen && (IsCasting || memory != null)) // knocked out
        {
            StopAllCoroutines();
            End();
        }
        glow.intensity = Mathf.MoveTowards(glow.intensity, IsCasting ? brightness : brightness * 0.35f, brightness * 4f * Time.deltaTime);
    }

    // ---------------------------------------------------------------- being hit

    void TakeIn(Ability ability, Transform from)
    {
        if (IsCasting || ability == null || from == null || from == transform || controller.Frozen) return;

        bool same = memory != null && memory.kind == ability.kind && shooter == from;
        if (same && ability.kind == AbilityKind.Barrage && Time.time < countedTime + streamHitTime) return;
        if (!same) Forget();

        Remember(ability, from);
        if (HitCount >= hitsNeeded) StartCoroutine(CastBack());
        else rememberSound.Play(soundSource);
    }

    void Remember(Ability ability, Transform from)
    {
        memory = ability;
        shooter = from;
        countedTime = Time.time;
        HitCount++;
        if (ability.ball != null) Keep(ability.ball);

        Color color = ColorOf(from);
        glow.color = color;
        glow.enabled = true;
        Tint(caughtBall, color);
        Tint(catchFlash, color);
        foreach (ParticleSystem hand in handGlow)
        {
            Tint(hand, color);
            hand.Play(true);
        }
    }

    /// <summary>The ball itself explodes now, so he keeps a copy.</summary>
    void Keep(Fireball ball)
    {
        if (kept != null) Destroy(kept.gameObject);
        kept = Instantiate(ball);
        kept.gameObject.SetActive(false);
        kept.name = "Kept by Pyro";
        kept.owner = transform;
        kept.ignore = kept.target = null;
        kept.damage *= damageShare;
        kept.partOfStream = memory.kind == AbilityKind.Barrage;
        kept.isEcho = true;
    }

    void Forget()
    {
        memory = null;
        shooter = null;
        HitCount = 0;
        glow.enabled = false;
        foreach (ParticleSystem hand in handGlow) hand.Stop(true);
        if (kept != null) Destroy(kept.gameObject);
        kept = null;
    }

    Color ColorOf(Transform who)
    {
        HeroKind hero = who.TryGetComponent(out PlayerHero player) ? player.Current
            : who.TryGetComponent(out RivalHero rival) ? rival.Current : HeroKind.Fire;
        return hero == HeroKind.Fire ? fireColor : lightningColor;
    }

    static void Tint(ParticleSystem effect, Color color)
    {
        foreach (ParticleSystem part in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = part.main;
            main.startColor = color;
        }
    }

    // ---------------------------------------------------------------- casting it back

    IEnumerator CastBack()
    {
        IsCasting = true;
        attack.Stop();
        attack.Occupied = true;
        controller.Watch = shooter;

        // He finishes a jump, a flip or a wall run first.
        for (float t = 0f; t < 2f && (!controller.IsGrounded || controller.IsBusy || controller.ForcedVelocity != null); t += Time.deltaTime)
            yield return null;

        Set(Step.Catch);
        catchSound.Play(soundSource);
        catchFlash.Play(true);
        caughtBall.Play(true);

        Vector3 aim = Vector3.zero;
        bool locked = false;
        for (float t = 0f; t < catchTime; t += Time.deltaTime)
        {
            if (Lost()) yield break;
            if (!locked) controller.FaceAim(0.1f);
            if (!locked && t >= catchTime - aimLockTime)
            {
                locked = true;
                aim = AimPoint();
            }
            yield return null;
        }
        if (Lost()) yield break;
        if (!locked) aim = AimPoint();

        caughtBall.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        CastCount++;
        switch (memory.kind)
        {
            case AbilityKind.Barrage: yield return Stream(aim); break;
            case AbilityKind.Pound: yield return Pound(); break;
            default: yield return Throw(aim); break;
        }
        End();
    }

    /// <summary>The one who shot it is gone or knocked out, so there is nobody to cast it at.</summary>
    bool Lost()
    {
        bool lost = shooter == null || shooter.TryGetComponent(out Health other) && other.IsDown;
        if (lost) End();
        return lost;
    }

    IEnumerator Throw(Vector3 aim)
    {
        Set(Step.Throw);
        yield return new WaitForSeconds(0.1f); // until his arms are forward
        Vector3 direction = (aim - Chest).normalized;
        if (kept != null)
        {
            Launch(Chest + direction * 0.5f, Quaternion.LookRotation(direction));
            throwSound.Play(soundSource);
        }
        else if (memory.bolt != null)
        {
            const float range = 60f;
            Vector3 end = FireballShooter.ZapAlong(transform, Chest, direction, range, memory.damage * damageShare, memory.knockback, false, null, out _);
            Instantiate(memory.bolt).Strike(Hands, end); // the bolt makes its own sound
        }
        yield return new WaitForSeconds(0.45f);
    }

    /// <summary>Small fireballs or two beams, whatever it was that hit him.</summary>
    IEnumerator Stream(Vector3 aim)
    {
        Set(Step.Stream);
        Vector3 direction = (aim - Chest).normalized;
        if (memory.beams != null)
            ownBeams = System.Array.ConvertAll(memory.beams, beam => Instantiate(beam, transform));
        foreach (LightningBeam beam in ownBeams) beam.Hide();
        streamSound.Play();

        const float hurtEvery = 0.2f;
        float nextBall = 0.12f, nextHurt = 0.12f;
        bool left = true;
        for (float t = 0f; t < streamTime; t += Time.deltaTime)
        {
            if (shooter == null) break;
            direction = Vector3.RotateTowards(direction, (ChestOf(shooter) - Chest).normalized, streamTurnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
            controller.FaceAim(0.1f);
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized * 0.24f;

            if (kept != null)
            {
                for (; nextBall <= t; nextBall += 1f / ballsPerSecond, left = !left)
                {
                    Vector2 stray = Random.insideUnitCircle * 1.2f;
                    Launch(Chest + (left ? -side : side) + direction * 0.5f, Quaternion.LookRotation(direction) * Quaternion.Euler(stray.x, stray.y, 0f));
                }
            }
            else if (t >= 0.12f)
            {
                bool hurtNow = t >= nextHurt;
                if (hurtNow) nextHurt += hurtEvery;
                for (int i = 0; i < ownBeams.Length; i++)
                {
                    Vector3 end = FireballShooter.ZapAlong(transform, Chest + (i == 0 ? -side : side), direction, 24f,
                        hurtNow ? memory.damage * damageShare * hurtEvery : 0f, 0.4f, true, null, out _);
                    ownBeams[i].Show(i == 0 ? leftHand.position : rightHand.position, end);
                }
            }
            yield return null;
        }
        StopStream();
        yield return new WaitForSeconds(0.25f);
    }

    /// <summary>He does the ground pound himself, on the spot where the other one is.</summary>
    IEnumerator Pound()
    {
        GroundPound original = memory.pound;
        if (original == null) yield break;
        pound.markerPrefab = original.markerPrefab;
        pound.blastPrefab = original.blastPrefab;
        pound.radius = original.radius;
        pound.damage = original.damage * damageShare;
        pound.edgeDamage = original.edgeDamage * damageShare;
        pound.knockback = original.knockback;
        Tint(pound.trail, glow.color);

        Set(Step.None);
        pound.Begin(shooter.position, poundAimTime, poundLockTime);
        while (pound.IsBusy)
        {
            if (shooter != null) pound.AimAt(shooter.position);
            yield return null;
        }
    }

    void Launch(Vector3 from, Quaternion way)
    {
        Fireball ball = Instantiate(kept, from, way);
        ball.name = "Cast back";
        ball.gameObject.SetActive(true);
    }

    void StopStream()
    {
        streamSound.Stop();
        foreach (LightningBeam beam in ownBeams)
            if (beam != null) Destroy(beam.gameObject);
        ownBeams = new LightningBeam[0];
    }

    void End()
    {
        StopStream();
        caughtBall.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        Set(Step.None);
        Forget();
        IsCasting = false;
        attack.Occupied = false;
        controller.Watch = null;
    }

    void Set(Step step)
    {
        Current = step;
        if (animator.isActiveAndEnabled) animator.SetInteger(CastBackStep, (int)step);
    }

    // After the animation has moved his claws, so the ball stays between them.
    void LateUpdate()
    {
        if (Current == Step.Catch) caughtBall.transform.position = Hands;
    }

    Vector3 Hands => (leftHand.position + rightHand.position) * 0.5f + transform.forward * 0.15f;
    Vector3 Chest => transform.position + Vector3.up * 1.35f;
    static Vector3 ChestOf(Transform who) => who.position + Vector3.up * 1.1f;

    /// <summary>He guesses how far the other one will have run by the time it gets there.</summary>
    Vector3 AimPoint()
    {
        Vector3 chest = ChestOf(shooter);
        if (!shooter.TryGetComponent(out ThirdPersonController other)) return chest;
        Vector3 running = other.Velocity;
        running.y = 0f;
        float flight = kept != null ? Vector3.Distance(chest, Chest) / kept.speed : 0f;
        return chest + running * ((aimLockTime + 0.1f + flight) * Random.value);
    }
}

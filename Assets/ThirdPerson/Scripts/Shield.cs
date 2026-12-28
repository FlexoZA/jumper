using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A dome that stops attacks coming from outside, until its time is up or it has taken too much.
/// Everybody can walk through it, and its owner can shoot through it. Attacks from inside are not stopped.
/// </summary>
public class Shield : MonoBehaviour
{
    [Tooltip("Size of the dome, in metres from the middle.")]
    public float radius = 3f;
    [Tooltip("How long it lasts, in seconds.")]
    public float duration = 8f;
    [Tooltip("How much damage it can take before it breaks.")]
    public float strength = 80f;
    [Tooltip("Seconds it takes to grow to its full size. It already protects from the start.")]
    public float growTime = 0.25f;

    [Header("References")]
    public Renderer dome;
    public Light glow;
    [Tooltip("Sparks where something hits it.")]
    public ParticleSystem hitSparks;
    [Tooltip("Pieces that fly off when it breaks.")]
    public ParticleSystem shards;

    [Header("Sound")]
    public AudioSource soundSource;
    public AudioSource humSource;
    public SoundSet castSound, hitSound, breakSound, endSound;

    /// <summary>All shields that are standing right now.</summary>
    public static readonly List<Shield> Active = new List<Shield>();

    /// <summary>Who cast it. His own attacks pass through.</summary>
    [HideInInspector] public Transform owner;
    public float StrengthLeft { get; private set; }
    public float TimeLeft => Mathf.Max(0f, duration - age);
    public bool IsStanding { get; private set; } = true;

    static readonly int Damage = Shader.PropertyToID("_Damage");
    static readonly int Fade = Shader.PropertyToID("_Fade");
    static readonly int[] Hits = { Shader.PropertyToID("_Hit0"), Shader.PropertyToID("_Hit1"), Shader.PropertyToID("_Hit2"), Shader.PropertyToID("_Hit3") };

    readonly Vector4[] ripples = new Vector4[4]; // direction of the hit, and how long ago it was
    MaterialPropertyBlock look;
    float age, goneFor, brightness, humVolume, nextHitSound;
    int nextRipple;

    void Awake()
    {
        look = new MaterialPropertyBlock();
        StrengthLeft = strength;
        brightness = glow.intensity;
        humVolume = humSource.volume;
        for (int i = 0; i < ripples.Length; i++) ripples[i] = new Vector4(0f, 1f, 0f, 10f);
    }

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    void Start()
    {
        castSound.Play(soundSource);
        humSource.Play();
        UpdateLook();
    }

    void Update()
    {
        age += Time.deltaTime;
        for (int i = 0; i < ripples.Length; i++) ripples[i].w += Time.deltaTime;
        if (IsStanding && age >= duration) Disappear(false);
        if (!IsStanding) goneFor += Time.deltaTime;
        UpdateLook();
    }

    void UpdateLook()
    {
        // Grows with a little overshoot, blinks in the last second and a half, and fades when it is over.
        float grown = Mathf.Clamp01(age / growTime);
        float size = 1f - Mathf.Pow(1f - grown, 3f) + 0.12f * Mathf.Sin(grown * Mathf.PI);
        float fade = IsStanding ? 1f : Mathf.Clamp01(1f - goneFor / 0.3f);
        if (IsStanding && TimeLeft < 1.5f) fade *= 0.65f + 0.35f * Mathf.Cos(TimeLeft * 18f);

        dome.transform.localScale = Vector3.one * (radius * 2f * Mathf.Max(0.01f, size) * (IsStanding ? 1f : 1f + goneFor * 0.4f));
        dome.enabled = fade > 0f;
        look.SetFloat(Fade, fade);
        look.SetFloat(Damage, 1f - StrengthLeft / strength);
        for (int i = 0; i < ripples.Length; i++) look.SetVector(Hits[i], ripples[i]);
        dome.SetPropertyBlock(look);
        glow.intensity = brightness * fade;
        humSource.volume = humVolume * fade;
    }

    /// <summary>Takes a hit at that point. Even a hit that breaks it does not get through.</summary>
    public void Absorb(float damage, Vector3 point)
    {
        if (!IsStanding) return;
        Vector3 outwards = (point - transform.position).normalized;
        ripples[nextRipple] = new Vector4(outwards.x, outwards.y, outwards.z, 0f);
        nextRipple = (nextRipple + 1) % ripples.Length;
        hitSparks.transform.SetPositionAndRotation(point, Quaternion.LookRotation(outwards));
        hitSparks.Emit(Mathf.Clamp(Mathf.RoundToInt(damage), 4, 30));
        if (Time.time >= nextHitSound)
        {
            nextHitSound = Time.time + 0.15f;
            hitSound.Play(soundSource);
        }

        StrengthLeft = Mathf.Max(0f, StrengthLeft - damage);
        if (StrengthLeft <= 0f) Disappear(true);
    }

    void Disappear(bool broken)
    {
        IsStanding = false;
        Active.Remove(this);
        (broken ? breakSound : endSound).Play(soundSource);
        if (broken) shards.Play();
        Destroy(gameObject, 2f);
    }

    bool Contains(Vector3 point) => (point - transform.position).sqrMagnitude < radius * radius;

    /// <summary>An explosion on the dome itself, or right at its rim, still counts as outside.</summary>
    bool IsInside(Vector3 explosion) => (explosion - transform.position).magnitude < radius - 0.3f;

    // ---------------------------------------------------------------- used by the attacks

    /// <summary>Whether a shield stops something that flies this way, and where. Shields of the attacker himself do not count.</summary>
    public static bool Stops(Vector3 from, Vector3 direction, float distance, Transform attacker, out Shield shield, out Vector3 point)
    {
        shield = null;
        point = from + direction.normalized * distance;
        direction = direction.normalized;
        foreach (Shield other in Active)
        {
            if (other.owner == attacker || other.Contains(from)) continue;

            // Where does the line enter the ball?
            Vector3 offset = from - other.transform.position;
            float b = Vector3.Dot(offset, direction);
            float d = b * b - offset.sqrMagnitude + other.radius * other.radius;
            if (b >= 0f || d < 0f) continue;
            float at = -b - Mathf.Sqrt(d);
            if (at > distance) continue;
            distance = at;
            shield = other;
            point = from + direction * at;
        }
        return shield != null;
    }

    /// <summary>Whether somebody is safe in a shield from an explosion outside it.</summary>
    public static bool Covers(Vector3 target, Vector3 explosion, Transform attacker)
    {
        foreach (Shield shield in Active)
            if (shield.owner != attacker && shield.Contains(target) && !shield.IsInside(explosion))
                return true;
        return false;
    }

    /// <summary>Lets every shield near an explosion take its share of it.</summary>
    public static void TakeBlast(Vector3 explosion, float size, float damage, float edgeDamage, Transform attacker)
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            Shield shield = Active[i];
            if (shield.owner == attacker || shield.IsInside(explosion)) continue;
            Vector3 away = explosion - shield.transform.position;
            float gap = away.magnitude - shield.radius;
            if (gap < size) shield.Absorb(Mathf.Lerp(damage, edgeDamage, gap / size), shield.transform.position + away.normalized * shield.radius);
        }
    }
}

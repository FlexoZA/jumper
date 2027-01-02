using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A very high jump, a moment to aim a marker on the ground, and then a fast fall that ends in an explosion.
/// Used by the player (see PlayerGroundPound) and by the rival (see RivalController).
/// </summary>
public class GroundPound : MonoBehaviour
{
    public enum Step { None, Rising, Aiming, Falling, Landed }

    [Header("The move")]
    [Tooltip("How high he jumps, in metres.")]
    public float height = 7f;
    [Tooltip("Seconds it takes to get up there.")]
    public float riseTime = 0.45f;
    [Tooltip("Speed on the way down, in metres per second.")]
    public float fallSpeed = 45f;
    [Tooltip("How far away he can land, in metres.")]
    public float range = 12f;
    [Tooltip("Seconds he kneels after landing.")]
    public float landTime = 0.45f;
    [Tooltip("Seconds before he can do it again.")]
    public float cooldown = 5f;

    [Header("The explosion")]
    [Tooltip("Size of the area that gets hurt, in metres from the middle. The marker shows it.")]
    public float radius = 4.5f;
    [Tooltip("Damage in the middle of the area.")]
    public float damage = 45f;
    [Tooltip("Damage at the edge of the area.")]
    public float edgeDamage = 10f;
    [Tooltip("How hard others are thrown away from it.")]
    public float knockback = 11f;

    [Header("References")]
    public ThirdPersonController controller;
    public Animator animator;
    public PoundMarker markerPrefab;
    public GameObject blastPrefab;
    [Tooltip("Flames or sparks behind him on the way up and down.")]
    public ParticleSystem trail;

    [Header("Sound")]
    public AudioSource soundSource;
    public SoundSet jumpSound;
    public SoundSet fallSound;

    /// <summary>Every ground pound that is going on right now. The rival uses this to get out of the way.</summary>
    public static readonly List<GroundPound> Active = new List<GroundPound>();

    public Step Current { get; private set; }
    public bool IsBusy => Current != Step.None;
    public bool IsReady => !IsBusy && Time.time >= readyTime && !controller.Frozen && !controller.IsBusy;
    /// <summary>1 just after using it, going down to 0 when it is ready again.</summary>
    public float CooldownLeft => IsBusy ? 1f : Mathf.Clamp01((readyTime - Time.time) / cooldown);
    /// <summary>Where he is going to land.</summary>
    public Vector3 Landing { get; private set; }

    static readonly int Pound = Animator.StringToHash("Pound");
    static readonly RaycastHit[] hits = new RaycastHit[24];

    PoundMarker marker;
    /// <summary>Off when somebody casts a ground pound back. That cannot be cast back again.</summary>
    [Tooltip("Off for somebody who only does this to cast a ground pound back.")]
    public bool canBeCastBack = true;
    Vector3 wanted;
    float readyTime = -1f, topHeight;
    bool dropNow;

    /// <summary>Starts the move. He falls after aimTime seconds, and for the last lockTime seconds the marker stays put.</summary>
    public bool Begin(Vector3 firstTarget, float aimTime, float lockTime)
    {
        if (!IsReady) return false;
        wanted = firstTarget;
        StartCoroutine(Move(aimTime, lockTime));
        return true;
    }

    /// <summary>Moves the marker, as long as he is not falling yet.</summary>
    public void AimAt(Vector3 point) => wanted = point;

    /// <summary>Falls right away instead of waiting for the aiming time to run out.</summary>
    public void Drop() => dropNow = true;

    IEnumerator Move(float aimTime, float lockTime)
    {
        Active.Add(this);
        dropNow = false;
        topHeight = transform.position.y + height;
        marker = Instantiate(markerPrefab);
        UpdateMarker(0f, false);

        // Up: fast at first, then slowing down towards the top.
        SetStep(Step.Rising);
        jumpSound.Play(soundSource);
        trail.Play();
        for (float t = 0f; t < riseTime; t += Time.deltaTime)
        {
            controller.ForcedVelocity = Vector3.up * (2f * height / riseTime * (1f - t / riseTime));
            yield return null;
            if (Stopped()) yield break;
            if ((controller.Touching & CollisionFlags.Above) != 0) break; // a ceiling
            UpdateMarker(0f, false);
        }

        // Hanging in the air while aiming.
        SetStep(Step.Aiming);
        trail.Stop();
        topHeight = transform.position.y;
        controller.ForcedVelocity = Vector3.zero;
        for (float t = 0f; t < aimTime && !dropNow; t += Time.deltaTime)
        {
            yield return null;
            if (Stopped()) yield break;
            UpdateMarker(t / aimTime, t >= aimTime - lockTime);
        }

        // Down, straight at the marker.
        SetStep(Step.Falling);
        marker.Show(Landing, marker.transform.up, radius, 1f, true);
        fallSound.Play(soundSource);
        trail.Play();
        bool straightDown = false;
        for (float t = 0f; t < 2f; t += Time.deltaTime)
        {
            Vector3 way = Landing - transform.position;
            if (way.magnitude < 0.15f) break;
            float speed = Mathf.Min(fallSpeed, way.magnitude / Mathf.Max(Time.deltaTime, 0.001f) + 2f);
            Vector3 dive = straightDown ? Vector3.down : way.normalized;

            // Somebody else's shield in the way: the bomb goes off on it, and he bounces away.
            Vector3 body = transform.position + Vector3.up * 0.9f;
            if (Shield.Stops(body, dive, speed * Time.deltaTime + 0.6f, transform, out Shield shield, out Vector3 touch))
            {
                Explode(touch);
                Vector3 off = touch - shield.transform.position;
                off.y = 0f;
                if (off.magnitude < 0.3f) off = -transform.forward;
                End();
                controller.Launch(off.normalized * 9f + Vector3.up * 6f);
                yield break;
            }
            controller.ForcedVelocity = dive * speed;
            yield return null;
            if (Stopped()) yield break;
            if ((controller.Touching & CollisionFlags.Below) != 0) break;
            if ((controller.Touching & CollisionFlags.Sides) != 0) straightDown = true; // slid into a wall
        }

        SetStep(Step.Landed);
        trail.Stop();
        Explode(transform.position);
        Destroy(marker.gameObject);
        controller.ForcedVelocity = Vector3.down * 4f; // keeps his feet on the ground
        for (float t = 0f; t < landTime; t += Time.deltaTime)
        {
            yield return null;
            if (Stopped()) yield break;
        }
        End();
    }

    /// <summary>Being knocked out, or put somewhere else, ends the move without an explosion.</summary>
    bool Stopped()
    {
        if (!controller.Frozen && controller.ForcedVelocity != null) return false;
        End();
        return true;
    }

    void End()
    {
        controller.ForcedVelocity = null;
        trail.Stop();
        if (marker != null) Destroy(marker.gameObject);
        Active.Remove(this);
        readyTime = Time.time + cooldown;
        SetStep(Step.None);
    }

    void OnDisable()
    {
        if (!IsBusy) return;
        StopAllCoroutines();
        End();
    }

    void SetStep(Step step)
    {
        Current = step;
        animator.SetInteger(Pound, (int)step);
    }

    // ---------------------------------------------------------------- where to land

    void UpdateMarker(float progress, bool locked)
    {
        Vector3 up = marker.transform.up;
        if (!locked)
        {
            Landing = FindLanding(out up);
            Vector3 facing = Landing - transform.position;
            facing.y = 0f;
            if (facing.magnitude > 0.5f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), 900f * Time.deltaTime);
        }
        marker.Show(Landing, up, radius, progress, locked);
    }

    /// <summary>The spot closest to the wanted one that has ground, and that he can fall to without hitting anything.</summary>
    Vector3 FindLanding(out Vector3 normal)
    {
        Vector3 here = transform.position;
        Vector3 top = new Vector3(here.x, Mathf.Max(here.y, topHeight), here.z);
        Vector3 flat = Vector3.ClampMagnitude(new Vector3(wanted.x - here.x, 0f, wanted.z - here.z), range);

        for (float part = 1f; part > -0.01f; part -= 0.05f)
        {
            Vector3 above = top + flat * part + Vector3.up;
            if (!Nearest(above, Vector3.down, 0f, 60f, out RaycastHit ground) || ground.normal.y < 0.6f) continue;

            Vector3 from = top + Vector3.up;
            Vector3 way = ground.point + Vector3.up * 0.7f - from;
            if (Nearest(from, way, 0.32f, way.magnitude, out _)) continue;

            normal = ground.normal;
            return ground.point;
        }
        normal = Vector3.up;
        return Nearest(here + Vector3.up, Vector3.down, 0f, 60f, out RaycastHit below) ? below.point : here;
    }

    /// <summary>The first thing in the way that is not a character. A radius of 0 is a thin line.</summary>
    static bool Nearest(Vector3 from, Vector3 direction, float radius, float distance, out RaycastHit nearest)
    {
        int count = radius > 0f
            ? Physics.SphereCastNonAlloc(from, radius, direction.normalized, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            : Physics.RaycastNonAlloc(from, direction.normalized, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        nearest = default;
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider is CharacterController || hits[i].distance >= best) continue;
            best = hits[i].distance;
            nearest = hits[i];
        }
        return best < float.MaxValue;
    }

    // ---------------------------------------------------------------- the explosion

    void Explode(Vector3 middle)
    {
        LightningBurst lightning = Instantiate(blastPrefab, middle, Quaternion.identity).GetComponent<LightningBurst>();
        if (lightning != null) lightning.radius = radius; // as far as it hurts

        foreach (Collider other in Physics.OverlapSphere(middle, radius))
        {
            if (other.transform == transform || Shield.Covers(other.bounds.center, middle, transform)) continue;
            Vector3 away = other.transform.position - middle;
            away.y = 0f;
            float closeness = 1f - Mathf.Clamp01(Vector3.Distance(other.ClosestPoint(middle), middle) / radius);

            Health health = other.GetComponent<Health>();
            if (health != null)
                health.TakeHit(Mathf.Lerp(edgeDamage, damage, closeness),
                    (away.normalized * knockback + Vector3.up * 6f) * Mathf.Lerp(0.5f, 1f, closeness), transform,
                    canBeCastBack ? new Ability { kind = AbilityKind.Pound, pound = this } : null);

            if (other.attachedRigidbody != null)
                other.attachedRigidbody.AddExplosionForce(knockback, middle, radius, 0.6f, ForceMode.VelocityChange);
        }
        Shield.TakeBlast(middle, radius, damage, edgeDamage, transform);
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Flies straight ahead and explodes on the first thing it touches.
/// Objects with a Rigidbody are knocked away by the explosion, and characters with Health are hurt.
/// </summary>
public class Fireball : MonoBehaviour
{
    [Tooltip("Speed in metres per second.")]
    public float speed = 22f;
    [Tooltip("Size used for hitting things, in metres.")]
    public float radius = 0.18f;
    [Tooltip("Seconds before it disappears if it hits nothing.")]
    public float lifetime = 4f;

    [Header("Explosion")]
    public GameObject explosionPrefab;
    public float explosionRadius = 3f;
    [Tooltip("Damage for a direct hit. Less further away from the explosion.")]
    public float damage = 25f;
    [Tooltip("How hard characters are pushed back.")]
    public float knockback = 9f;
    [Tooltip("How far characters are thrown up.")]
    public float lift = 3f;
    [Tooltip("On for the small fireballs of a barrage: many light hits instead of one hard one.")]
    public bool partOfStream;
    [Tooltip("How hard objects with a Rigidbody are pushed.")]
    public float explosionForce = 8f;

    [Tooltip("Flames that should fade out by themselves after the hit.")]
    public ParticleSystem trail;

    /// <summary>Who shot it. The fireball passes through its owner.</summary>
    [HideInInspector] public Transform owner;

    /// <summary>Somebody it also passes through. It is not hurt by it either.</summary>
    [HideInInspector] public Transform ignore;
    /// <summary>When filled in, the fireball follows this character instead of flying straight ahead.</summary>
    [HideInInspector] public Transform target;
    /// <summary>It hurt somebody: who was closest to it, and where it exploded.</summary>
    public Action<Health, Vector3> Hit;

    /// <summary>On for the charged one.</summary>
    [HideInInspector] public bool charged;
    /// <summary>On when somebody casts back what hit him. That cannot be cast back again.</summary>
    [HideInInspector] public bool isEcho;

    /// <summary>All fireballs that are flying right now. The rival uses this to dodge.</summary>
    public static readonly List<Fireball> InFlight = new List<Fireball>();

    /// <summary>How big the explosion is drawn. A charged fireball makes it bigger.</summary>
    [HideInInspector] public float explosionScale = 1f;

    static readonly RaycastHit[] hits = new RaycastHit[16];
    float age;

    void OnEnable() => InFlight.Add(this);
    void OnDisable() => InFlight.Remove(this);

    void Update()
    {
        age += Time.deltaTime;
        if (age > lifetime)
        {
            Remove();
            return;
        }

        if (target != null)
        {
            Vector3 way = target.position + Vector3.up * 1.2f - transform.position;
            if (way.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(way);
        }

        // Check the whole path covered this frame, so it cannot skip through thin walls.
        float step = speed * Time.deltaTime;
        int count = Physics.SphereCastNonAlloc(transform.position, radius, transform.forward, hits, step,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        for (int i = 0; i < count; i++)
            if (!PassesThrough(hits[i].transform) && hits[i].distance < nearest)
                nearest = hits[i].distance;

        float reach = Mathf.Min(nearest, step);
        if (Shield.Stops(transform.position, transform.forward, reach, owner, out Shield shield, out Vector3 point))
        {
            transform.position = point;
            shield.Absorb(damage, point);
            Explode();
        }
        else if (nearest < float.MaxValue)
        {
            transform.position += transform.forward * nearest;
            Explode();
        }
        else
        {
            transform.position += transform.forward * step;
        }
    }

    bool PassesThrough(Transform other) =>
        (owner != null && other.IsChildOf(owner)) || (ignore != null && other.IsChildOf(ignore));

    void Explode()
    {
        Health struck = null;
        Ability ability = isEcho ? null : new Ability { kind = partOfStream ? AbilityKind.Barrage : charged ? AbilityKind.Charged : AbilityKind.Shot, ball = this };
        float closest = 0.2f;
        if (explosionPrefab != null)
            Instantiate(explosionPrefab, transform.position, Quaternion.identity).transform.localScale *= explosionScale;

        foreach (Collider other in Physics.OverlapSphere(transform.position, explosionRadius))
        {
            Health health = other.GetComponent<Health>();
            if (health != null && health.transform != owner && health.transform != ignore && !Shield.Covers(other.bounds.center, transform.position, owner))
            {
                float closeness = 1f - Vector3.Distance(other.ClosestPoint(transform.position), transform.position) / explosionRadius;
                Vector3 away = other.transform.position - transform.position;
                away.y = 0f;
                Vector3 push = (away.normalized * knockback + Vector3.up * lift) * closeness;
                if (closeness > 0.2f)
                {
                    if (partOfStream) health.TakeSmallHit(damage * closeness, push, owner, ability);
                    else health.TakeHit(damage * closeness, push, owner, ability);
                }
                if (closeness > closest && health.LastHitTime == Time.time)
                {
                    closest = closeness;
                    struck = health;
                }
            }

            if (other.attachedRigidbody != null)
                other.attachedRigidbody.AddExplosionForce(explosionForce, transform.position, explosionRadius, 0.4f, ForceMode.VelocityChange);
        }

        if (struck != null) Hit?.Invoke(struck, transform.position);
        Remove();
    }

    void Remove()
    {
        // Let the trail burn out instead of vanishing.
        if (trail != null)
        {
            trail.transform.SetParent(null, true);
            trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(trail.gameObject, 1.5f);
        }
        Destroy(gameObject);
    }
}

using System.Collections;
using UnityEngine;

/// <summary>
/// An upgrade for the normal attack: when it hits an enemy, it jumps on to one more enemy close by.
/// The player gets it from a ChainPickup and keeps it until he is knocked out.
/// </summary>
public class ChainAttack : MonoBehaviour
{
    [Tooltip("How far it can jump from one enemy to the next, in metres.")]
    public float range = 8f;
    [Tooltip("Damage of the jump, compared to the normal attack. 0.6 is 60%.")]
    [Range(0f, 1f)] public float damageShare = 0.6f;
    [Tooltip("Seconds between the hit and the jump, so you can see it go from one to the other.")]
    public float delay = 0.08f;
    [Tooltip("How far the explosion of the second fireball reaches, in metres.")]
    public float secondExplosion = 1.6f;

    [Header("References")]
    public FireballShooter shooter;
    public PlayerHero hero;
    public PlayerLevel level;
    public Health health;
    [Tooltip("The picture on screen that shows that he has it.")]
    public GameObject picture;
    [Tooltip("Bursts out around him when he picks it up.")]
    public ParticleSystem effect;
    public AudioSource soundSource;
    public SoundSet pickUpSound;
    public Color messageColor = new Color(0.45f, 1f, 0.75f);

    /// <summary>True while he has the upgrade.</summary>
    public bool Active { get; private set; }

    static readonly Collider[] near = new Collider[64];
    static readonly RaycastHit[] hits = new RaycastHit[16];

    void Awake() => Show(false);

    void OnEnable()
    {
        Health.Killed += KnockedOut;
        health.CameBack += Lose; // also after a fall that nobody gets the kill for
    }

    void OnDisable()
    {
        Health.Killed -= KnockedOut;
        health.CameBack -= Lose;
    }

    public void Give()
    {
        Show(true);
        effect.Play(true);
        pickUpSound.Play(soundSource);
        level.ShowMessage("CHAIN ATTACK!", hero.Current == HeroKind.Lightning
            ? "Your lightning bolt jumps to one more enemy"
            : "Your fireball jumps to one more enemy", messageColor);
    }

    void KnockedOut(Health who, Transform killer)
    {
        if (who == health) Lose();
    }

    void Lose() => Show(false);

    void Show(bool active)
    {
        Active = active;
        picture.SetActive(active);
    }

    /// <summary>The normal attack hit this enemy, at that point.</summary>
    public void Jump(Health first, Vector3 from)
    {
        if (Active && first != health) StartCoroutine(JumpOn(first, from));
    }

    IEnumerator JumpOn(Health first, Vector3 from)
    {
        yield return new WaitForSeconds(delay);
        Health next = FindNext(first, from);
        if (next == null) yield break;

        Vector3 way = Chest(next) - from;
        if (shooter.boltPrefab != null) Strike(next, from, way);
        else Throw(first, next, from, way);
    }

    void Strike(Health next, Vector3 from, Vector3 way)
    {
        Vector3 end = Chest(next);
        float damage = shooter.boltDamage * damageShare;
        if (Shield.Stops(from, way.normalized, way.magnitude, transform, out Shield shield, out Vector3 point))
        {
            end = point;
            shield.Absorb(damage, point);
        }
        else
        {
            way.y = 0f;
            next.TakeHit(damage, way.normalized * shooter.boltKnockback * damageShare + Vector3.up * 1.5f, transform, shooter.BoltAbility);
        }
        Instantiate(shooter.boltPrefab).Strike(from, end);
    }

    void Throw(Health first, Health next, Vector3 from, Vector3 way)
    {
        Fireball ball = Instantiate(shooter.fireballPrefab, from, Quaternion.LookRotation(way));
        ball.owner = transform;
        ball.ignore = first.transform;
        ball.target = next.transform;
        ball.damage *= damageShare;
        ball.knockback *= damageShare;
        ball.lift *= damageShare;
        ball.explosionScale = secondExplosion / ball.explosionRadius;
        ball.explosionRadius = secondExplosion;
        ball.transform.localScale *= 0.75f;
    }

    /// <summary>The nearest other enemy that it can reach without a wall in between.</summary>
    Health FindNext(Health first, Vector3 from)
    {
        Health best = null;
        float nearest = range;
        int count = Physics.OverlapSphereNonAlloc(from, range + 1f, near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (!(near[i] is CharacterController) || !near[i].TryGetComponent(out Health other)) continue;
            if (other == first || other == health || other.IsDown || other.Protected) continue;
            float distance = Vector3.Distance(from, Chest(other));
            if (distance >= nearest || !IsClear(from, Chest(other))) continue;
            nearest = distance;
            best = other;
        }
        return best;
    }

    static bool IsClear(Vector3 from, Vector3 to)
    {
        Vector3 way = to - from;
        int count = Physics.RaycastNonAlloc(from, way.normalized, hits, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!(hits[i].collider is CharacterController)) return false;
        return true;
    }

    static Vector3 Chest(Health who) => who.GetComponent<CharacterController>().bounds.center + Vector3.up * 0.2f;
}

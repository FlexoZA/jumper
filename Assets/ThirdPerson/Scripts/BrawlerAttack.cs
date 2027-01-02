using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The brawler's attacks. His normal attack is a quick punch when the player is within reach, sometimes two in a row.
/// Now and then he does his special move: from a distance he crouches, leaps at the player and brings both fists down as he lands.
/// Hitting him does not stop an attack, only knocking him out does.
/// BrawlerController asks this script now and then whether it is time to attack.
/// </summary>
public class BrawlerAttack : MonoBehaviour
{
    [Header("Leap (his special move)")]
    [Tooltip("He leaps when the player is between these distances, in metres.")]
    public float leapFrom = 3.5f;
    public float leapTo = 10f;
    [Tooltip("How long he crouches first. This is the player's warning, so longer is easier.")]
    public float crouchTime = 0.65f;
    [Tooltip("How well he guesses where the player is running to. 0 leaps at where the player was, 1 is exact.")]
    [Range(0f, 1f)] public float leading = 0.5f;
    public float leapDamage = 22f;
    public float leapKnockback = 10f;
    [Tooltip("How far his fist reaches when he lands, in metres.")]
    public float leapReach = 2.2f;
    [Tooltip("How far in front of the player he lands, in metres. That is where his fists come down.")]
    public float landingGap = 1.35f;
    [Tooltip("Shortest and longest time between two leaps, in seconds.")]
    public float shortestLeapWait = 8f;
    public float longestLeapWait = 14f;

    [Header("Punch (his normal attack)")]
    [Tooltip("He punches when the player is closer than this, in metres.")]
    public float punchFrom = 2.3f;
    [Tooltip("How long he draws his fist back first. Longer is easier to dodge.")]
    public float drawBackTime = 0.3f;
    public float punchDamage = 10f;
    public float punchKnockback = 6f;
    public float punchReach = 2.3f;
    [Tooltip("How far from the player he wants to be when his fist lands, in metres. About as far as his arm reaches.")]
    public float punchGap = 1.55f;
    [Tooltip("How far he can step forward with a punch, in metres.")]
    public float punchStep = 1.2f;
    [Tooltip("How often a second punch with his other fist follows. 0 is never, 1 is always.")]
    [Range(0f, 1f)] public float secondPunchChance = 0.45f;
    [Tooltip("Shortest and longest time between two punches, in seconds.")]
    public float shortestPunchWait = 1.1f;
    public float longestPunchWait = 2.2f;

    [Header("References")]
    public ThirdPersonController controller;
    public Animator animator;
    [Tooltip("Who he fights. Finds the object tagged Player if left empty.")]
    public Health target;
    [Tooltip("Appears where his fist hits.")]
    public GameObject hitEffect;
    [Tooltip("Dust where he lands after a leap.")]
    public GameObject landingEffect;

    [Header("Sound")]
    public AudioSource soundSource;
    public SoundSet growlSound, swingSound;

    /// <summary>The numbers match the Attack parameter in the Animator.</summary>
    public enum Step { None = 0, Crouch = 1, Leap = 2, Smash = 3, Punch = 4, LeftPunch = 5 }
    public Step Current { get; private set; }
    /// <summary>How fast his punches are: how soon the next one comes and how long he draws back. EnemyRank raises it.</summary>
    public float AttackSpeed { get; set; } = 1f;
    public bool IsBusy => Current != Step.None || Occupied;
    /// <summary>He is doing something else, so he does not move or attack. PyroCastBack uses it.</summary>
    public bool Occupied { get; set; }
    /// <summary>Whether there is somebody to fight who is not knocked out.</summary>
    public bool HasTarget => target != null && !target.IsDown;

    const float gravity = 28f;    // for the leap only, a bit more than normal so it looks heavy
    const float swingTime = 0.16f; // from the start of the smash until his fist is in front

    static readonly int Attack = Animator.StringToHash("Attack");
    static readonly int PunchSpeed = Animator.StringToHash("PunchSpeed");
    static readonly RaycastHit[] hits = new RaycastHit[16];
    float punchReadyTime, leapReadyTime;

    void Start()
    {
        if (target == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) target = player.GetComponent<Health>();
        }
        RestFromPunch();
        RestFromLeap();
    }

    void OnDisable() => Stop();

    void Update()
    {
        if (controller.Frozen) Stop(); // knocked out
    }

    void RestFromPunch() => punchReadyTime = Time.time + Random.Range(shortestPunchWait, longestPunchWait) / AttackSpeed;

    void RestFromLeap()
    {
        leapReadyTime = Time.time + Random.Range(shortestLeapWait, longestLeapWait);
        RestFromPunch();
    }

    void Set(Step step)
    {
        Current = step;
        animator.SetInteger(Attack, (int)step);
    }

    /// <summary>Breaks off whatever he is doing.</summary>
    public void Stop()
    {
        StopAllCoroutines();
        if (Current == Step.None) return;
        controller.ForcedVelocity = null;
        if (Current == Step.Punch || Current == Step.LeftPunch) RestFromPunch();
        else RestFromLeap();
        Set(Step.None);
    }

    /// <summary>Starts an attack when he is ready and the player is in a good spot for it.</summary>
    public bool TryStart()
    {
        if (IsBusy || target == null || target.IsDown) return false;

        Vector3 to = target.transform.position - transform.position;
        if (Mathf.Abs(to.y) > 1.5f) return false;
        to.y = 0f;
        float distance = to.magnitude;

        if (distance < punchFrom && Time.time > punchReadyTime) StartCoroutine(Punch());
        else if (Time.time > leapReadyTime && distance > leapFrom && distance < leapTo && CanLandAt(LandingFor(target.transform.position)) && !WallBetween()) StartCoroutine(Leap());
        else return false;
        return true;
    }

    // ---------------------------------------------------------------- the leap

    IEnumerator Leap()
    {
        Set(Step.Crouch);
        growlSound.Play(soundSource);
        for (float t = 0f; t < crouchTime; t += Time.deltaTime)
        {
            controller.FaceAim(0.1f);
            yield return null;
        }

        // From here on he cannot change his mind.
        Vector3 flight = target.transform.position - transform.position;
        flight.y = 0f;
        float time = Mathf.Lerp(0.5f, 0.75f, flight.magnitude / leapTo);
        Vector3 running = target.controller.Velocity;
        running.y = 0f;
        Vector3 landing = LandingFor(target.transform.position + running * (time * leading));
        if (!CanLandAt(landing)) landing = LandingFor(target.transform.position);

        Vector3 way = landing - transform.position;
        float up = way.y / time + 0.5f * gravity * time;
        way.y = 0f;
        Vector3 along = Vector3.ClampMagnitude(way, leapTo + 2f) / time;

        Set(Step.Leap);
        bool swung = false;
        for (float t = 0f; t < time + 1f; t += Time.deltaTime)
        {
            Vector3 velocity = along + Vector3.up * (up - gravity * t);
            controller.ForcedVelocity = velocity;
            if (!swung && t > time - swingTime)
            {
                swung = true;
                swingSound.Play(soundSource);
                Set(Step.Smash);
            }

            // A shield throws him back.
            if (Shield.Stops(Chest, velocity, velocity.magnitude * Time.deltaTime + 0.6f, transform, out Shield shield, out Vector3 point))
            {
                shield.Absorb(leapDamage, point);
                Vector3 back = transform.position - shield.transform.position;
                back.y = 0f;
                controller.Launch(back.normalized * 7f + Vector3.up * 5f);
                Set(Step.None);
                RestFromLeap();
                yield break;
            }

            yield return null;
            if (t > 0.15f && (controller.Touching & CollisionFlags.Below) != 0) break;
        }

        controller.Launch(Vector3.down * 2f); // stop dead
        if (!swung) Set(Step.Smash);
        if (landingEffect != null) Destroy(Instantiate(landingEffect, transform.position, Quaternion.identity), 2.5f);
        Strike(leapDamage, leapKnockback, leapReach, 4.5f);

        yield return new WaitForSeconds(0.65f); // a good moment to get away from him
        Set(Step.None);
        RestFromLeap();
    }

    /// <summary>Where he has to land so that somebody standing there is right in front of his fists.</summary>
    Vector3 LandingFor(Vector3 player)
    {
        Vector3 back = transform.position - player;
        back.y = 0f;
        return player + back.normalized * landingGap;
    }

    static bool CanLandAt(Vector3 place) => NavMesh.SamplePosition(place, out _, 0.8f, NavMesh.AllAreas);

    // ---------------------------------------------------------------- the punch

    IEnumerator Punch()
    {
        bool again = Random.value < secondPunchChance;
        yield return Swing(Step.Punch, again);

        // The other fist, if the player is still there.
        if (again && !target.IsDown && Vector3.Distance(target.transform.position, transform.position) < punchFrom + 0.7f)
            yield return Swing(Step.LeftPunch, false);

        yield return new WaitForSeconds(0.35f / AttackSpeed);
        Set(Step.None);
        RestFromPunch();
    }

    /// <summary>One punch: draw the fist back, step forward and hit.</summary>
    IEnumerator Swing(Step fist, bool more)
    {
        const float stepTime = 0.2f, hitTime = 0.07f;
        animator.SetFloat(PunchSpeed, AttackSpeed); // the animation keeps up
        Set(fist);
        float total = (drawBackTime + hitTime) / AttackSpeed;
        float step = 0f;
        bool stepping = false;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            if (t < total - stepTime)
            {
                controller.FaceAim(0.1f);
            }
            else if (!stepping)
            {
                // From here on he no longer turns with the player.
                stepping = true;
                swingSound.Play(soundSource);
                Vector3 to = target.transform.position - transform.position;
                to.y = 0f;
                step = Mathf.Clamp(to.magnitude - punchGap, 0f, punchStep);
                if (!CanLandAt(transform.position + transform.forward * step)) step = 0f;
            }
            if (stepping) controller.ForcedVelocity = transform.forward * (step / stepTime) + Vector3.down * 2f;
            yield return null;
        }
        controller.ForcedVelocity = null;
        controller.Launch(Vector3.down * 2f);

        // A first punch hardly pushes, so the second one can follow.
        if (more) Strike(punchDamage, 2f, punchReach, 0f);
        else Strike(punchDamage, punchKnockback, punchReach, 2.5f);
        yield return new WaitForSeconds((more ? 0.12f : 0.1f) / AttackSpeed);
    }

    // ---------------------------------------------------------------- hitting

    Vector3 Chest => transform.position + Vector3.up * 1.3f;

    /// <summary>Hurts the player when he is in front of the fist and nothing is in between.</summary>
    void Strike(float damage, float knockback, float reach, float lift)
    {
        if (target == null) return;
        Vector3 to = target.transform.position - transform.position;
        if (Mathf.Abs(to.y) > 1.6f) return;
        to.y = 0f;
        float distance = to.magnitude;
        if (distance > reach || distance > 1.1f && Vector3.Angle(transform.forward, to) > 65f || WallBetween()) return;

        Vector3 chest = target.transform.position + Vector3.up * 1.1f;
        Vector3 blow = chest - Chest;
        if (Shield.Stops(Chest, blow, blow.magnitude, transform, out Shield shield, out Vector3 point))
        {
            shield.Absorb(damage, point);
            return;
        }

        Vector3 push = distance > 0.05f ? to / distance : transform.forward;
        target.TakeHit(damage, push * knockback + Vector3.up * lift, transform);
        if (hitEffect != null) Destroy(Instantiate(hitEffect, chest - push * 0.3f, Quaternion.LookRotation(push)), 2.5f);
    }

    /// <summary>Whether a wall is between him and the player. Characters do not count.</summary>
    bool WallBetween()
    {
        Vector3 to = target.transform.position + Vector3.up * 1.3f - Chest;
        int count = Physics.RaycastNonAlloc(Chest, to.normalized, hits, to.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!(hits[i].collider is CharacterController)) return true;
        return false;
    }
}

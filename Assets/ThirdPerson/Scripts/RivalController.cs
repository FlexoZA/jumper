using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The computer-controlled rival. He keeps running around the player, finds his way round walls,
/// and stops now and then to throw a lightning bolt when he can see the player.
/// Now and then he does a ground pound instead, on the spot where the player is,
/// or he holds two continuous thunderbolts on the player, one from each hand, that turn too slowly for a sprinter.
/// When the player is the lightning hero, he throws fireballs instead of all that lightning (see RivalHero).
/// He flips out of the way of fireballs, but not every time, and never while he charges up.
/// Walking, turning and jumping come from ThirdPersonController.
/// </summary>
public class RivalController : ThirdPersonController
{
    [Header("Target")]
    [Tooltip("Who he fights. Finds the object tagged Player if left empty.")]
    public Health target;
    public Health ownHealth;
    [Tooltip("He likes to stay between these distances from the player, in metres.")]
    public float closest = 5f;
    public float furthest = 10f;

    [Header("Lightning")]
    public LightningBolt boltPrefab;
    public Transform hand;
    public Animator animator;
    [Tooltip("Sparks around his hand while he charges up.")]
    public ParticleSystem chargeSparks;
    [Tooltip("Crackle while he charges up.")]
    public AudioSource chargeSound;
    public float damage = 15f;
    public float knockback = 6f;
    public float range = 18f;
    [Tooltip("Shortest and longest time between two bolts, in seconds.")]
    public float shortestWait = 1.4f;
    public float longestWait = 2.8f;
    [Tooltip("How long he charges up. This is the player's warning, so longer is easier.")]
    public float chargeTime = 0.7f;
    [Tooltip("How long before the bolt he stops following the player with his aim. Longer is easier to dodge.")]
    public float aimLockTime = 0.15f;

    [Header("Fire")]
    [Tooltip("With these he throws fireballs instead of lightning. RivalHero fills them in when he is the fire hero.")]
    public Fireball fireballPrefab;
    public Fireball smallFireballPrefab;
    [Tooltip("Damage of a direct hit with a fireball. It can be dodged, so it is more than a bolt.")]
    public float fireballDamage = 20f;
    [Tooltip("How far the explosion of his fireball reaches, in metres.")]
    public float fireballReach = 2.2f;
    [Tooltip("Small fireballs per second in a barrage, from both hands together.")]
    public float ballsPerSecond = 12f;
    public SoundSet throwSound;

    [Header("Flips")]
    [Tooltip("How often he tries to flip away from a fireball that would hit him. 0 is never, 1 is always.")]
    [Range(0f, 1f)] public float dodgeChance = 0.5f;
    [Tooltip("He sees a fireball coming this many seconds before it hits. Lower is easier to hit.")]
    public float reactionTime = 0.45f;
    [Tooltip("How often a hop while running turns into a front flip.")]
    [Range(0f, 1f)] public float trickChance = 0.5f;
    [Tooltip("When the player comes closer than this, he may backflip away.")]
    public float tooClose = 3.5f;

    [Header("Ground pound")]
    public GroundPound pound;
    [Tooltip("How often he picks a ground pound instead of a lightning bolt, when it is ready.")]
    [Range(0f, 1f)] public float poundChance = 0.4f;
    [Tooltip("How long he hangs in the air. This is the player's warning, so longer is easier.")]
    public float poundAimTime = 1f;
    [Tooltip("How long before he falls the marker stops following the player. Longer is easier to dodge.")]
    public float poundLockTime = 0.6f;

    [Header("Twin beams")]
    [Tooltip("How often he picks two continuous thunderbolts instead of a single bolt, when they are ready.")]
    [Range(0f, 1f)] public float beamChance = 0.35f;
    [Tooltip("The beam from his left hand and the one from his right hand.")]
    public LightningBeam[] beams;
    public Transform leftHand;
    [Tooltip("Sparks around his left hand while he charges up.")]
    public ParticleSystem leftSparks;
    [Tooltip("How long he charges up first. This is the player's warning, so longer is easier.")]
    public float beamChargeTime = 1f;
    [Tooltip("How long the beams last, in seconds.")]
    public float beamTime = 2.2f;
    [Tooltip("How fast the beams follow the player, in degrees per second. Lower is easier to outrun.")]
    public float beamTurnSpeed = 28f;
    [Tooltip("Damage of each beam, per second that it touches the player.")]
    public float beamDamage = 11f;
    [Tooltip("Seconds before he can do it again.")]
    public float beamCooldown = 10f;
    [Tooltip("Hum that loops as long as the beams last.")]
    public AudioSource beamSound;

    static readonly int Barrage = Animator.StringToHash("Barrage");
    static readonly int Charging = Animator.StringToHash("Charging");
    static readonly int Cast = Animator.StringToHash("Cast");
    static readonly RaycastHit[] hits = new RaycastHit[16];

    NavMeshPath path, reachable;
    int corner;
    float newRouteTime, checkStuckTime, nextHopTime;
    Vector3 lastCheckedPosition, home;
    bool attacking, hop;
    WayDown wayDown; // off the highway or a roof, when he landed there

    Vector3 beamDirection;       // where the beams point, zero when he does not use them
    float beamReadyTime;

    /// <summary>How fast his normal attack is: how soon the next one comes and how long he charges up. EnemyRank raises it.</summary>
    public float AttackSpeed { get; set; } = 1f;

    /// <summary>True while the two beams are on.</summary>
    public bool IsBeaming { get; private set; }

    const float flipRoom = 5.5f; // how far a flip at full speed carries him
    GroundPound lastPound;       // the newest ground pound he has already decided about
    Fireball lastSeen;           // the newest fireball he has already decided about
    float nextStreamLook;        // a barrage is many fireballs, but he decides about it only now and then
    Vector3 evadeDirection;
    float secondPressTime = float.MaxValue, evadeStart, nextBackflipTime;
    bool evading;

    protected override void SetUp()
    {
        WalkableArea.Ensure();
        path = new NavMeshPath();
        reachable = new NavMeshPath();
        home = transform.position;
        wayDown = new WayDown(this, home, () => Teleport(home, transform.rotation));
        if (target == null)
            target = GameObject.FindWithTag("Player").GetComponent<Health>();
    }

    void OnEnable() => StartCoroutine(Fight());

    void OnDisable()
    {
        attacking = false;
        StopBeams();
    }

    protected override void Update()
    {
        if (!ExitDialog.IsOpen) wayDown.Tick(!attacking && !IsFlipping);
        base.Update();
    }

    protected override float AimYaw
    {
        get
        {
            // He turns along with the beams, and those are slower than he is.
            Vector3 toTarget = beamDirection != Vector3.zero ? beamDirection : target.transform.position - transform.position;
            return Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
        }
    }

    // ---------------------------------------------------------------- running around

    protected override Vector3 ReadMovement(out bool sprint, out bool jump)
    {
        sprint = true;
        jump = false;
        if (attacking) return Vector3.zero;

        // The second press of a double jump.
        if (Time.time > secondPressTime)
        {
            secondPressTime = float.MaxValue;
            jump = !IsGrounded;
        }

        if (evading)
        {
            if (!IsGrounded || Time.time < evadeStart + 0.2f || StillInDanger()) return evadeDirection;
            evading = false;
            PickRoute();
        }
        else if (IsGrounded && (SeesFireball() || SeesPound() || PlayerTooClose()))
        {
            // Face the player and flip away, sideways or backwards.
            evading = true;
            evadeStart = Time.time;
            secondPressTime = Time.time + 0.08f;
            FaceAim(0.9f);
            jump = true;
            return evadeDirection;
        }

        if (Time.time > newRouteTime || corner >= path.corners.Length)
            PickRoute();

        // If he has hardly moved for a while, hop and try another way.
        if (Time.time > checkStuckTime)
        {
            if (Vector3.Distance(transform.position, lastCheckedPosition) < 0.5f)
            {
                hop = true;
                PickRoute();
            }
            lastCheckedPosition = transform.position;
            checkStuckTime = Time.time + 0.6f;
        }

        // A hop now and then makes him harder to hit.
        if (Time.time > nextHopTime)
        {
            hop = nextHopTime > 0f;
            nextHopTime = Time.time + Random.Range(2.5f, 6f);
        }

        Vector3 direction = AlongRoute();
        if (hop && IsGrounded)
        {
            hop = false;
            jump = true;
            if (Random.value < trickChance && HasRoom(direction))
                secondPressTime = Time.time + 0.15f;
        }
        return direction;
    }

    Vector3 AlongRoute()
    {
        while (corner < path.corners.Length)
        {
            Vector3 step = path.corners[corner] - transform.position;
            step.y = 0f;
            if (step.magnitude > 0.35f) return step.normalized;
            corner++;
        }
        return Vector3.zero;
    }

    // ---------------------------------------------------------------- flipping away

    /// <summary>True when a fireball is about to hit him and he decides to dodge it.</summary>
    bool SeesFireball()
    {
        foreach (Fireball ball in Fireball.InFlight)
        {
            if (ball == lastSeen || ball.owner == transform) continue;
            if (ball.partOfStream && Time.time < nextStreamLook) continue;

            // Where will the fireball and he be closest to each other, if both carry on like this?
            Vector3 offset = ball.transform.position - (transform.position + Vector3.up);
            Vector3 running = Velocity;
            running.y = 0f;
            Vector3 approach = ball.transform.forward * ball.speed - running;
            float time = -Vector3.Dot(offset, approach) / approach.sqrMagnitude;
            if (time <= 0f || time > reactionTime) continue;
            Vector3 miss = offset + approach * time;
            if (miss.magnitude > 1.2f) continue;

            lastSeen = ball; // decide only once for each fireball
            if (ball.partOfStream) nextStreamLook = Time.time + 1f;
            if (Random.value >= dodgeChance) continue;

            // To the side, preferably the one he is already running to.
            Vector3 side = Vector3.Cross(Vector3.up, ball.transform.forward).normalized;
            if (Vector3.Dot(side, running) < 0f) side = -side;
            if (!HasRoom(side)) side = -side;
            if (!HasRoom(side)) continue;
            evadeDirection = side;
            return true;
        }
        return false;
    }

    /// <summary>True when the player's marker is on him and he decides to get away from it.</summary>
    bool SeesPound()
    {
        if (lastPound != null && !lastPound.IsBusy) lastPound = null;
        foreach (GroundPound other in GroundPound.Active)
        {
            if (other == pound || other == lastPound || other.Current != GroundPound.Step.Aiming) continue;
            Vector3 away = transform.position - other.Landing;
            away.y = 0f;
            if (away.magnitude > other.radius) continue;

            lastPound = other; // decide only once for each ground pound
            if (Random.value >= dodgeChance) continue;

            // Keep the speed he has: turning round costs time.
            Vector3 running = Velocity;
            running.y = 0f;
            away += running * 0.4f;
            if (away.magnitude < 0.3f) away = transform.right;
            foreach (float turn in new[] { 0f, 50f, -50f, 100f, -100f })
            {
                Vector3 direction = Quaternion.Euler(0f, turn, 0f) * away.normalized;
                if (!HasRoom(direction)) continue;
                evadeDirection = direction;
                return true;
            }
        }
        return false;
    }

    /// <summary>He keeps running until the ground pound he saw has landed or he is well outside the circle.</summary>
    bool StillInDanger()
    {
        if (lastPound == null || !lastPound.IsBusy || lastPound.Current == GroundPound.Step.Landed) return false;
        Vector3 away = transform.position - lastPound.Landing;
        away.y = 0f;
        return away.magnitude < lastPound.radius + 1.5f && Time.time < evadeStart + 2f;
    }

    bool PlayerTooClose()
    {
        if (Time.time < nextBackflipTime || target.IsDown) return false;
        Vector3 away = transform.position - target.transform.position;
        away.y = 0f;
        if (away.magnitude > tooClose || away.magnitude < 0.01f || !HasRoom(away.normalized)) return false;
        nextBackflipTime = Time.time + Random.Range(3f, 6f);
        evadeDirection = away.normalized;
        return true;
    }

    /// <summary>Whether he can go that way for the length of a flip without a wall or an edge.</summary>
    bool HasRoom(Vector3 direction)
    {
        return direction != Vector3.zero
            && NavMesh.SamplePosition(transform.position, out NavMeshHit here, 1f, NavMesh.AllAreas)
            && !NavMesh.Raycast(here.position, here.position + direction * flipRoom, out _, NavMesh.AllAreas);
    }

    void PickRoute()
    {
        newRouteTime = Time.time + 3f;
        corner = path.corners.Length;

        Vector3 around = target.transform.position;
        Vector3 fromTarget = transform.position - around;
        float angle = Mathf.Atan2(fromTarget.x, fromTarget.z) * Mathf.Rad2Deg;

        for (int attempt = 0; attempt < 12; attempt++)
        {
            // Circle round the player to one side, a bit nearer or further than now.
            float turn = Random.Range(30f, 110f) * (Random.value < 0.5f ? -1f : 1f);
            Vector3 place = around + Quaternion.Euler(0f, angle + turn, 0f) * Vector3.forward * Random.Range(closest, furthest);
            place.y = home.y; // the player may stand high up, but the way there is over the ground

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit from, 3f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(place, out NavMeshHit to, 2f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete)
            {
                corner = 1; // corner 0 is where he stands
                return;
            }
        }
        path.ClearCorners();
        corner = 0;
    }

    // ---------------------------------------------------------------- lightning

    IEnumerator Fight()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(shortestWait, longestWait) / AttackSpeed);
            while (IsFlipping || evading || wayDown.IsLeaping || !CanSeeTarget()) yield return null;

            if (pound.IsReady && Random.value < poundChance && CanReachTarget()) yield return Pound();
            else if (Time.time > beamReadyTime && Random.value < beamChance) yield return Beams();
            else yield return Attack();

            StopBeams();
            attacking = false;
            animator.SetBool(Charging, false);
            chargeSparks.Stop();
            chargeSound.Stop();
        }
    }

    IEnumerator Pound()
    {
        attacking = true;
        pound.Begin(target.transform.position, poundAimTime, poundLockTime);
        while (pound.IsBusy)
        {
            if (CanReachTarget()) pound.AimAt(target.transform.position);
            yield return null;
        }
        PickRoute();
    }

    /// <summary>Whether the player stands somewhere he can walk away from again after landing there.</summary>
    bool CanReachTarget()
    {
        return NavMesh.SamplePosition(target.transform.position, out NavMeshHit there, 1f, NavMesh.AllAreas)
            && NavMesh.SamplePosition(home, out NavMeshHit ground, 3f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(there.position, ground.position, NavMesh.AllAreas, reachable)
            && reachable.status == NavMeshPathStatus.PathComplete;
    }

    IEnumerator Attack()
    {
        // Charge up: he stands still with his arm raised, so the player can see it coming.
        attacking = true;
        animator.SetBool(Charging, true);
        chargeSparks.Play();
        chargeSound.Play();
        float charge = Mathf.Max(aimLockTime, chargeTime / AttackSpeed);
        FaceAim(charge + 0.5f);

        float started = Time.time;
        while (Time.time < started + charge - aimLockTime)
        {
            if (Interrupted(started)) yield break;
            yield return null;
        }

        // From here on the aim is fixed. He guesses how far the player will have run by then.
        const float armTime = 0.1f;
        Vector3 running = target.controller.Velocity;
        running.y = 0f;
        Vector3 aim = target.transform.position + Vector3.up * 1.1f + running * ((aimLockTime + armTime + FlightTime()) * Random.value);

        yield return new WaitForSeconds(aimLockTime);
        if (Interrupted(started)) yield break;

        animator.SetBool(Charging, false);
        animator.SetTrigger(Cast);
        yield return new WaitForSeconds(armTime);
        if (Interrupted(started)) yield break;

        Shoot(aim);
        yield return new WaitForSeconds(0.25f);
    }

    /// <summary>Two thunderbolts that stay on and slowly turn after the player.</summary>
    IEnumerator Beams()
    {
        // Charge up with both hands forward.
        attacking = true;
        animator.SetBool(Barrage, true);
        chargeSparks.Play();
        leftSparks.Play();
        chargeSound.Play();

        float started = Time.time;
        beamDirection = Chest(target.transform) - Chest(transform);
        while (Time.time < started + beamChargeTime)
        {
            // Like the single bolt, the aim stands still just before it starts.
            if (Time.time < started + beamChargeTime - aimLockTime)
                beamDirection = Chest(target.transform) - Chest(transform);
            FaceAim(0.3f);
            if (Interrupted(started)) yield break;
            yield return null;
        }

        IsBeaming = true;
        chargeSound.Stop();
        beamSound.Play();
        float nextBall = 0f;
        bool leftBall = true;
        float nextHurt = 0f;
        const float hurtEvery = 0.2f;
        for (float t = 0f; t < beamTime; t += Time.deltaTime)
        {
            beamDirection = Vector3.RotateTowards(beamDirection.normalized,
                (Chest(target.transform) - Chest(transform)).normalized, beamTurnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
            FaceAim(0.3f);

            if (smallFireballPrefab != null)
            {
                for (; nextBall <= t; nextBall += 1f / ballsPerSecond, leftBall = !leftBall)
                    ThrowSmall(leftBall ? leftHand : hand);
                yield return null;
                if (Interrupted(started)) yield break;
                continue;
            }

            bool hurtNow = t >= nextHurt;
            if (hurtNow) nextHurt += hurtEvery;
            float hurt = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, beamDirection).normalized * 0.24f;
            for (int i = 0; i < beams.Length; i++)
            {
                Vector3 from = Chest(transform) + (i == 0 ? -side : side);
                Vector3 end = from + beamDirection * (range + 4f);
                bool blocked = FirstHit(from, beamDirection, range + 4f, 0.12f, out RaycastHit hit);
                if (Shield.Stops(from, beamDirection, blocked ? hit.distance : range + 4f, transform, out Shield shield, out Vector3 point))
                {
                    end = point;
                    if (hurtNow) shield.Absorb(beamDamage * hurtEvery, point);
                }
                else if (blocked)
                {
                    end = hit.point;
                    if (hit.transform == target.transform) hurt += beamDamage * hurtEvery;
                }
                beams[i].Show(i == 0 ? leftHand.position : hand.position, end);
            }
            if (hurtNow && hurt > 0f)
                target.TakeSmallHit(hurt, new Vector3(beamDirection.x, 0f, beamDirection.z).normalized * 0.5f, transform,
                    new Ability { kind = AbilityKind.Barrage, beams = beams, damage = beamDamage });

            yield return null;
            if (Interrupted(started)) yield break;
        }
        StopBeams();
        yield return new WaitForSeconds(0.4f); // out of breath, a good moment to hit him
    }

    void StopBeams()
    {
        if (beamDirection != Vector3.zero) beamReadyTime = Time.time + beamCooldown;
        IsBeaming = false;
        beamDirection = Vector3.zero;
        animator.SetBool(Barrage, false);
        foreach (LightningBeam beam in beams) beam.Hide();
        chargeSparks.Stop();
        leftSparks.Stop();
        beamSound.Stop();
    }

    static Vector3 Chest(Transform who) => who.position + Vector3.up * 1.15f;

    /// <summary>Hitting him while he charges up stops the attack. The beams stop that way too.</summary>
    bool Interrupted(float started) => Frozen || ownHealth.LastHitTime >= started || target.IsDown;

    bool CanSeeTarget()
    {
        if (Frozen || target.IsDown) return false;
        Vector3 eyes = transform.position + Vector3.up * 1.5f;
        Vector3 chest = target.transform.position + Vector3.up * 1.1f;
        if (Vector3.Distance(eyes, chest) > range) return false;
        return !FirstHit(eyes, chest - eyes, Vector3.Distance(eyes, chest), 0.05f, out RaycastHit hit)
               || hit.transform == target.transform;
    }

    /// <summary>How long his shot takes to reach the player. Lightning is there straight away.</summary>
    float FlightTime() => fireballPrefab == null ? 0f
        : Vector3.Distance(target.transform.position, transform.position) / fireballPrefab.speed;

    void ThrowSmall(Transform from)
    {
        Vector2 stray = Random.insideUnitCircle * 1.2f;
        Vector3 side = Vector3.Cross(Vector3.up, beamDirection).normalized * (from == hand ? 0.24f : -0.24f);
        Fireball ball = Instantiate(smallFireballPrefab, Chest(transform) + side + beamDirection.normalized * 0.4f,
            Quaternion.LookRotation(beamDirection) * Quaternion.Euler(stray.x, stray.y, 0f));
        ball.owner = transform;
        ball.damage = beamDamage * beams.Length / ballsPerSecond; // together as much as the beams
    }

    void Shoot(Vector3 aim)
    {
        // Start from the chest line, so his hand cannot reach through a wall.
        Vector3 chest = transform.position + Vector3.up * 1.3f;
        Vector3 direction = (aim - chest).normalized;

        if (fireballPrefab != null)
        {
            Fireball ball = Instantiate(fireballPrefab, chest + direction * 0.4f, Quaternion.LookRotation(direction));
            ball.owner = transform;
            ball.damage = fireballDamage;
            ball.explosionRadius = fireballReach;
            ball.explosionScale = fireballReach / 3f; // the explosion is drawn for a reach of 3 metres
            throwSound.Play(pound.soundSource);
            return;
        }

        Vector3 end = chest + direction * (range + 4f);

        bool blocked = FirstHit(chest, direction, range + 4f, 0.15f, out RaycastHit hit);
        if (Shield.Stops(chest, direction, blocked ? hit.distance : range + 4f, transform, out Shield shield, out Vector3 point))
        {
            end = point;
            shield.Absorb(damage, point);
        }
        else if (blocked)
        {
            end = hit.point;
            Health hurt = hit.transform.GetComponent<Health>();
            if (hurt != null)
                hurt.TakeHit(damage, new Vector3(direction.x, 0f, direction.z).normalized * knockback + Vector3.up * 2.5f, transform,
                    new Ability { kind = AbilityKind.Shot, bolt = boltPrefab, damage = damage, knockback = knockback });
        }

        LightningBolt bolt = Instantiate(boltPrefab);
        bolt.Strike(hand.position, end);
    }

    /// <summary>The first thing in the way, not counting himself.</summary>
    bool FirstHit(Vector3 from, Vector3 direction, float distance, float radius, out RaycastHit nearest)
    {
        nearest = default;
        float best = float.MaxValue;
        int count = Physics.SphereCastNonAlloc(from, radius, direction.normalized, hits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].transform == transform || hits[i].distance <= 0f || hits[i].distance >= best) continue;
            best = hits[i].distance;
            nearest = hits[i];
        }
        return best < float.MaxValue;
    }
}

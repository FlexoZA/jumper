using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The brawler: big, heavy and computer-controlled. He does not attack yet.
/// He takes turns between three things: resting, stalking (walking around the player while watching him)
/// and running to another place. Now and then he hops or flips, and he backs off when the player comes close.
/// Walking, turning, jumping and flipping come from ThirdPersonController.
/// </summary>
public class BrawlerController : ThirdPersonController
{
    [Header("Moving around")]
    [Tooltip("Off: he stays where he is and only breathes.")]
    public bool wander = true;
    [Tooltip("Who he watches. Finds the object tagged Player if left empty.")]
    public Transform target;
    [Tooltip("He likes to stay between these distances from the player, in metres.")]
    public float closest = 4f;
    public float furthest = 9f;
    [Tooltip("When the player comes closer than this, he backs off or does a backflip.")]
    public float tooClose = 3f;

    [Header("Jumps and flips")]
    [Tooltip("Shortest and longest time between two hops, in seconds.")]
    public float shortestHopWait = 4f;
    public float longestHopWait = 8f;
    [Tooltip("How often a hop turns into a flip. 0 is never, 1 is always.")]
    [Range(0f, 1f)] public float flipChance = 0.6f;

    /// <summary>What he is doing at the moment.</summary>
    public enum Plan { Rest, Stalk, Run }
    public Plan Current { get; private set; }

    const float flipRoom = 5.5f;     // how far a flip at full speed carries him
    const float lowestHeight = -15f; // below this he has fallen off the world

    NavMeshPath path;
    int corner;
    Vector3 home, lastCheckedPosition, leapDirection;
    Quaternion homeRotation;
    Vector2 stalk;                   // which way he stalks: x is sideways, y is towards the player
    bool stalkFast, leaping, hopNow;
    float planEnd, nextHopTime, nextBackOffTime, checkStuckTime, leapStart;
    float secondPressTime = float.MaxValue;

    protected override void SetUp()
    {
        path = new NavMeshPath();
        home = transform.position;
        homeRotation = transform.rotation;
        if (target == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) target = player.transform;
        }
        // Somebody has to work out where characters can walk. Usually the rival already does.
        if (wander && FindAnyObjectByType<WalkableArea>() == null)
            gameObject.AddComponent<WalkableArea>();

        planEnd = Time.time + 1.5f;
        nextHopTime = Time.time + Random.Range(shortestHopWait, longestHopWait);
    }

    protected override float AimYaw
    {
        get
        {
            Vector3 to = ToTarget();
            return to == Vector3.zero ? transform.eulerAngles.y : Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        }
    }

    /// <summary>From him to the player, along the ground.</summary>
    Vector3 ToTarget()
    {
        if (target == null) return Vector3.zero;
        Vector3 to = target.position - transform.position;
        to.y = 0f;
        return to;
    }

    protected override void Update()
    {
        base.Update();
        if (transform.position.y < lowestHeight)
        {
            leaping = false;
            Teleport(home, homeRotation);
        }
    }

    protected override Vector3 ReadMovement(out bool sprint, out bool jump)
    {
        sprint = jump = false;
        if (!wander) return Vector3.zero;

        // The second press of a double jump, which starts the flip.
        if (Time.time > secondPressTime)
        {
            secondPressTime = float.MaxValue;
            jump = !IsGrounded;
        }

        if (leaping)
        {
            sprint = true;
            if (!IsGrounded || Time.time < leapStart + 0.2f) return leapDirection;
            leaping = false;
            StartRest(0.5f);
        }

        if (IsGrounded && PlayerTooClose(out bool flipAway))
        {
            Vector3 away = -ToTarget().normalized;
            if (flipAway && HasRoom(away, flipRoom))
            {
                strafe = true; // keep facing the player, so it becomes a backflip
                FaceAim(0.9f);
                return Leap(away, out sprint, out jump);
            }
            StartStalk(new Vector2(0f, -1f), 1.5f);
        }

        if (Time.time > planEnd) NextPlan();
        LookIfStuck();

        Vector3 direction = Vector3.zero;
        if (Current == Plan.Run)
        {
            sprint = true;
            direction = AlongRoute();
            if (direction == Vector3.zero) planEnd = 0f; // arrived
        }
        else if (Current == Plan.Stalk)
        {
            direction = StalkDirection();
            sprint = stalkFast;
            if (!HasRoom(direction, 1.2f)) { direction = Vector3.zero; planEnd = 0f; }
        }
        else if (Quaternion.Angle(transform.rotation, Quaternion.Euler(0f, AimYaw, 0f)) > 25f)
        {
            FaceAim(0.15f);
        }

        if (Time.time > nextHopTime && IsGrounded && direction != Vector3.zero)
            hopNow = true;
        if (hopNow && IsGrounded)
        {
            hopNow = false;
            nextHopTime = Time.time + Random.Range(shortestHopWait, longestHopWait);
            if (Random.value < flipChance && HasRoom(direction, flipRoom))
                return Leap(direction, out sprint, out jump);
            jump = true;
        }
        return direction;
    }

    /// <summary>Jumps that way and flips a moment later. Which flip it is depends on the way he faces.</summary>
    Vector3 Leap(Vector3 direction, out bool sprint, out bool jump)
    {
        leaping = sprint = jump = true;
        leapStart = Time.time;
        secondPressTime = Time.time + 0.2f;
        nextHopTime = Time.time + Random.Range(shortestHopWait, longestHopWait);
        leapDirection = direction;
        return direction;
    }

    bool PlayerTooClose(out bool flipAway)
    {
        flipAway = false;
        float distance = ToTarget().magnitude;
        if (Time.time < nextBackOffTime || distance > tooClose || distance < 0.01f) return false;
        nextBackOffTime = Time.time + Random.Range(2.5f, 5f);
        flipAway = Random.value < 0.5f;
        return true;
    }

    // ---------------------------------------------------------------- what to do next

    void NextPlan()
    {
        float choice = Random.value;
        bool farAway = ToTarget().magnitude > furthest + 3f;
        if (farAway || choice < 0.35f) StartRun();
        else if (choice < 0.8f || Current == Plan.Rest) StartStalk(RandomStalk(), Random.Range(1.8f, 3.5f));
        else StartRest(Random.Range(0.8f, 2f));
    }

    void StartRest(float seconds)
    {
        Current = Plan.Rest;
        planEnd = Time.time + seconds;
    }

    void StartRun()
    {
        if (!PickRoute()) { StartRest(0.5f); return; }
        Current = Plan.Run;
        strafe = false; // he looks where he runs
        planEnd = Time.time + 4f;
    }

    void StartStalk(Vector2 way, float seconds)
    {
        Current = Plan.Stalk;
        strafe = true; // he keeps watching the player
        stalk = way;
        stalkFast = way.y >= 0f && Random.value < 0.35f; // never fast backwards
        planEnd = Time.time + seconds;
        if (HasRoom(StalkDirection(), 1.5f)) return;

        stalk = -way; // something in the way, so the other way round
        stalkFast &= stalk.y >= 0f;
        if (!HasRoom(StalkDirection(), 1.5f)) StartRest(0.5f);
    }

    Vector2 RandomStalk()
    {
        float distance = ToTarget().magnitude;
        float side = Random.value < 0.5f ? -1f : 1f;
        float choice = Random.value;
        Vector2 way = choice < 0.45f ? new Vector2(side, 0f) : choice < 0.75f ? new Vector2(side, 1f) : new Vector2(0f, 1f);
        if (distance < closest || distance < furthest && Random.value < 0.4f) way.y = -way.y;
        return way.normalized;
    }

    Vector3 StalkDirection()
    {
        Vector3 forward = ToTarget().normalized;
        return Vector3.Cross(Vector3.up, forward) * stalk.x + forward * stalk.y;
    }

    // ---------------------------------------------------------------- finding the way

    /// <summary>If he hardly moved for a while although he wants to, he hops and thinks of something else.</summary>
    void LookIfStuck()
    {
        if (Time.time < checkStuckTime) return;
        bool stuck = Current != Plan.Rest && Vector3.Distance(transform.position, lastCheckedPosition) < 0.4f;
        lastCheckedPosition = transform.position;
        checkStuckTime = Time.time + 0.8f;
        if (!stuck) return;
        hopNow = true;
        NextPlan();
    }

    /// <summary>Whether he can go that way for this many metres without a wall or an edge.</summary>
    bool HasRoom(Vector3 direction, float metres)
    {
        return direction != Vector3.zero
            && NavMesh.SamplePosition(transform.position, out NavMeshHit here, 1f, NavMesh.AllAreas)
            && !NavMesh.Raycast(here.position, here.position + direction * metres, out _, NavMesh.AllAreas);
    }

    /// <summary>Finds a way to somewhere else around the player.</summary>
    bool PickRoute()
    {
        Vector3 around = target != null ? target.position : home;
        Vector3 from = transform.position - around;
        float angle = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            float turn = Random.Range(40f, 140f) * (Random.value < 0.5f ? -1f : 1f);
            Vector3 place = around + Quaternion.Euler(0f, angle + turn, 0f) * Vector3.forward * Random.Range(closest, furthest);
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit start, 3f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(place, out NavMeshHit end, 2f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete)
            {
                corner = 1; // corner 0 is where he stands
                return true;
            }
        }
        return false;
    }

    Vector3 AlongRoute()
    {
        while (corner < path.corners.Length)
        {
            Vector3 step = path.corners[corner] - transform.position;
            step.y = 0f;
            if (step.magnitude > 0.45f) return step.normalized;
            corner++;
        }
        return Vector3.zero;
    }
}

using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Gets an enemy down from a high place that he cannot walk away from, such as the highway after a ground pound.
/// It looks for a spot around him that he can leap to without hitting anything, over a railing if he has to.
/// When the ground is too far away he goes to another part of the roof first.
/// If nothing helps, for example in a room without a way out, he goes back to his starting place after a while.
/// RivalController and BrawlerController call Tick every frame.
/// </summary>
public class WayDown
{
    const float furthest = 11f;     // metres, along the ground
    const float fastest = 9f;       // metres per second, along the ground
    const float lookEvery = 0.4f;   // seconds
    const float patience = 10f;     // seconds
    static readonly float[] arcs = { 1.2f, 2.2f }; // how high the leap goes: as high as a jump, or as a jump with a flip
    static readonly Collider[] touching = new Collider[16];

    readonly ThirdPersonController who;
    readonly CharacterController body;
    readonly Vector3 home;
    readonly NavMeshPath path = new NavMeshPath();

    Vector3 start;      // speed at the beginning of the leap
    readonly System.Action goHome;
    float time, lookTime, stuckSince = -1f;
    int timesStuck;

    /// <summary>True from the moment he takes off until he lands.</summary>
    public bool IsLeaping { get; private set; }

    /// <param name="home">Somewhere on the ground. When he can walk there, he is not stuck.</param>
    /// <param name="goHome">Puts him back at his starting place.</param>
    public WayDown(ThirdPersonController who, Vector3 home, System.Action goHome)
    {
        this.goHome = goHome;
        this.who = who;
        this.home = home;
        body = who.GetComponent<CharacterController>();
    }

    /// <param name="free">False while he is in the middle of something else.</param>
    /// <param name="stayWith">When he can walk to this one he stays where he is. Can be empty.</param>
    public void Tick(bool free, Transform stayWith = null)
    {
        if (IsLeaping)
        {
            Fly();
            return;
        }
        if (!free || who.Frozen || who.ForcedVelocity != null || !who.IsGrounded || Time.time < lookTime) return;

        lookTime = Time.time + lookEvery;
        Vector3 here = who.transform.position;
        if (CanWalk(here, home) || stayWith != null && CanWalk(here, stayWith.position))
        {
            timesStuck = 0;
            stuckSince = -1f;
            return;
        }
        if (stuckSince < 0f) stuckSince = Time.time;
        if (Time.time > stuckSince + patience)
        {
            stuckSince = -1f;
            goHome();
            return;
        }
        if (here.y < home.y + 0.5f) return; // on the ground, perhaps inside a closed shop: only the patience counts
        if (++timesStuck < 2) return; // look twice, he may just be hopping over something
        if (FindLeap(here, true, out Vector3 leap) || FindDetour(here, out leap)) TakeOff(leap);
    }

    // ---------------------------------------------------------------- the leap

    void TakeOff(Vector3 leap)
    {
        IsLeaping = true;
        start = leap;
        time = 0f;
        who.ForcedVelocity = leap;
    }

    void Fly()
    {
        // Something else took over: he was hit, knocked out or put somewhere else.
        if (who.ForcedVelocity == null || who.Frozen)
        {
            Land();
            return;
        }
        if (time > 0.15f && (who.Touching & CollisionFlags.Below) != 0 || time > 3f)
        {
            Land();
            return;
        }
        Vector3 flat = new Vector3(start.x, 0f, start.z);
        if (flat.sqrMagnitude > 0.01f)
            who.transform.rotation = Quaternion.RotateTowards(who.transform.rotation, Quaternion.LookRotation(flat), 900f * Time.deltaTime);
        who.ForcedVelocity = start + Vector3.up * (who.gravity * (time + Time.deltaTime * 0.5f));
        time += Time.deltaTime;
    }

    void Land()
    {
        IsLeaping = false;
        who.ForcedVelocity = null;
        timesStuck = 0;
        lookTime = Time.time + 0.2f;
    }

    // ---------------------------------------------------------------- where to go

    /// <summary>The shortest leap to the ground, or with toGround off a random one to somewhere else up here.</summary>
    bool FindLeap(Vector3 from, bool toGround, out Vector3 leap)
    {
        const int ways = 16;
        float turned = Random.Range(0f, 360f);
        for (float distance = 1.5f; distance <= furthest; distance += 0.95f)
        {
            for (int i = 0; i < ways; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, turned + i * 360f / ways, 0f) * Vector3.forward;
                if (FindSpot(from, direction * (toGround ? distance : furthest + 1.5f - distance), out Vector3 spot)
                    && CanWalk(spot, home) == toGround && CanLeap(from, spot, out leap)) return true;
            }
        }
        leap = default;
        return false;
    }

    /// <summary>First to another place up here, if possible one from where he can reach the ground.</summary>
    bool FindDetour(Vector3 from, out Vector3 leap)
    {
        leap = default;
        bool found = false;
        for (int attempt = 0; attempt < 14; attempt++)
        {
            Vector3 way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(2f, furthest);
            if (!FindSpot(from, way, out Vector3 spot) || !CanLeap(from, spot, out Vector3 there)) continue;
            leap = there;
            found = true;
            if (FindLeap(spot, true, out _)) return true;
        }
        return found;
    }

    /// <summary>Whether there is flat ground with enough room to stand on, that far away from him.</summary>
    bool FindSpot(Vector3 from, Vector3 way, out Vector3 spot)
    {
        spot = default;
        if (!Physics.Raycast(from + way + Vector3.up * 2.5f, Vector3.down, out RaycastHit ground, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || ground.normal.y < 0.75f) return false;
        spot = ground.point;
        return HasRoom(spot + Vector3.up * 0.1f);
    }

    bool CanLeap(Vector3 from, Vector3 to, out Vector3 leap)
    {
        Vector3 flat = to - from;
        flat.y = 0f;
        float pull = -who.gravity;
        foreach (float arc in arcs)
        {
            leap = default;
            float fall = arc + from.y - to.y;
            if (fall < 0.2f) continue;
            float up = Mathf.Sqrt(2f * pull * arc);
            float total = up / pull + Mathf.Sqrt(2f * fall / pull);
            if (flat.magnitude / total > fastest) continue;
            leap = flat / total + Vector3.up * up;

            bool clear = true;
            for (float t = 0.05f; t < total - 0.03f && clear; t += 0.05f)
                clear = HasRoom(from + leap * t + Vector3.down * (0.5f * pull * t * t) + Vector3.up * 0.1f);
            if (clear) return true;
        }
        leap = default;
        return false;
    }

    /// <summary>Whether he fits there. Other characters do not count, because they move.</summary>
    bool HasRoom(Vector3 feet)
    {
        float radius = body.radius;
        Vector3 bottom = feet + Vector3.up * radius, top = feet + Vector3.up * Mathf.Max(radius, body.height - radius);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, touching, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!(touching[i] is CharacterController)) return false;
        return true;
    }

    bool CanWalk(Vector3 from, Vector3 to)
    {
        return NavMesh.SamplePosition(from, out NavMeshHit a, 1f, NavMesh.AllAreas) && Mathf.Abs(a.position.y - from.y) < 0.6f
            && NavMesh.SamplePosition(to, out NavMeshHit b, 2f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)
            && path.status == NavMeshPathStatus.PathComplete;
    }
}

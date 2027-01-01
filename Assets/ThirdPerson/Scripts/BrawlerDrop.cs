using UnityEngine;
using UnityEngine.AI;

/// <summary>Sometimes the brawler leaves an upgrade behind when the player knocks him out.</summary>
public class BrawlerDrop : MonoBehaviour
{
    [Tooltip("How often he drops something. 0.35 is about once in three knockouts.")]
    [Range(0f, 1f)] public float chance = 0.35f;
    public ChainPickup pickupPrefab;

    Health own;
    Vector3 home;

    void Awake()
    {
        own = GetComponent<Health>();
        home = transform.position;
    }

    void OnEnable() => Health.Killed += KnockedOut;
    void OnDisable() => Health.Killed -= KnockedOut;

    void KnockedOut(Health who, Transform killer)
    {
        if (who != own || killer == null || !killer.TryGetComponent(out ChainAttack player)) return;
        // No second one while he already has it, or while one is still lying around.
        if (player.Active || ChainPickup.Lying.Count > 0 || Random.value >= chance) return;
        if (!FindPlace(killer.position, out Vector3 place)) return;
        // It hops out of him, unless he fell off the world.
        Vector3 chest = transform.position + Vector3.up * 1.4f;
        Instantiate(pickupPrefab, place, Quaternion.identity).HopFrom(chest.y > place.y - 1f ? chest : place + Vector3.up);
    }

    /// <summary>On the ground beside him, on the player's side, or else beside the player. Never on a spot that nobody can walk to.</summary>
    bool FindPlace(Vector3 player, out Vector3 place)
    {
        Vector3 side = player - transform.position;
        side.y = 0f;
        Vector3 beside = transform.position + Vector3.ClampMagnitude(side * 0.5f, 1.8f);
        foreach (Vector3 from in new[] { beside, transform.position, player })
        {
            // He may be up in the air when it happens.
            if (!Ground(from + Vector3.up, out Vector3 ground) || !NavMesh.SamplePosition(ground, out NavMeshHit spot, 3f, NavMesh.AllAreas)) continue;
            if (!CanWalk(home, spot.position, 3f) && !CanWalk(player, spot.position, 1f)) continue;
            place = spot.position;
            return true;
        }
        place = default;
        return false;
    }

    static bool CanWalk(Vector3 from, Vector3 to, float search)
    {
        var way = new NavMeshPath();
        return NavMesh.SamplePosition(from, out NavMeshHit start, search, NavMesh.AllAreas)
            && NavMesh.CalculatePath(start.position, to, NavMesh.AllAreas, way)
            && way.status == NavMeshPathStatus.PathComplete;
    }

    static readonly RaycastHit[] hits = new RaycastHit[24];

    static bool Ground(Vector3 from, out Vector3 ground)
    {
        int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        ground = default;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider is CharacterController || hits[i].distance >= best) continue;
            best = hits[i].distance;
            ground = hits[i].point;
        }
        return best < float.MaxValue;
    }
}

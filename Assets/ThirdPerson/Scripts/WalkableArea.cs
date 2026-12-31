using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Works out where characters can walk when the game starts, using everything in the scene
/// that has a collider. New walls and platforms are picked up by themselves the next time you press Play.
/// </summary>
[DefaultExecutionOrder(-50)]
public class WalkableArea : MonoBehaviour
{
    [Tooltip("Size of the area to look at, centred on the middle of the scene.")]
    public Vector3 size = new Vector3(300f, 60f, 300f);

    NavMeshDataInstance instance;
    static WalkableArea current;

    /// <summary>Works it out once for the whole scene. Enemies call this when they appear, and it stays when they are gone.</summary>
    public static void Ensure()
    {
        if (current != null) return;
        WalkableArea own = FindAnyObjectByType<WalkableArea>(); // a scene can have its own, with its own size
        if (own != null) own.WorkOut();
        else new GameObject("Walkable Area").AddComponent<WalkableArea>();
    }

    void OnEnable() => WorkOut();

    void WorkOut()
    {
        if (current != null) return; // one is enough
        current = this;
        var sources = new List<NavMeshBuildSource>();
        var area = new Bounds(Vector3.zero, size);
        NavMeshBuilder.CollectSources(area, Physics.DefaultRaycastLayers, NavMeshCollectGeometry.PhysicsColliders, 0,
            new List<NavMeshBuildMarkup>(), sources);

        // Things that move are not part of the ground.
        sources.RemoveAll(s => s.component != null
            && (s.component is CharacterController || s.component.GetComponentInParent<Rigidbody>() != null));

        NavMeshData data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources, area, Vector3.zero, Quaternion.identity);
        instance = NavMesh.AddNavMeshData(data);
    }

    void OnDisable()
    {
        if (current != this) return;
        instance.Remove();
        current = null;
    }
}

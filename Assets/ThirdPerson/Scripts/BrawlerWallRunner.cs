using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Lets the brawler run along walls and jump off them by copying the player. It remembers the way the player went
/// from the ground, over the walls and back to the ground. The brawler runs to where the player took off and goes the same way.
/// BrawlerController asks this script whether there is something to follow, and walks him to the start.
/// </summary>
[DefaultExecutionOrder(-10)] // before ThirdPersonController, which carries out the movement
public class BrawlerWallRunner : MonoBehaviour
{
    [Tooltip("How often he follows when the player runs along a wall. 0 is never, 1 is always.")]
    [Range(0f, 1f)] public float followChance = 0.85f;
    [Tooltip("How fast he goes, compared to the player. 1 is just as fast.")]
    [Range(0.5f, 1f)] public float pace = 0.9f;
    [Tooltip("He only follows when the place where the player took off is closer than this, in metres.")]
    public float furthestStart = 18f;
    [Tooltip("How long he keeps trying to get to that place, in seconds.")]
    public float patience = 5f;

    [Tooltip("How hard he shoves the player back when he stands right at the edge where the brawler comes up, in metres per second.")]
    public float shove = 9f;

    [Header("References")]
    public ThirdPersonController controller;

    /// <summary>True while he is copying the player's way over the walls.</summary>
    public bool IsFollowing => current != null;

    const float startReach = 0.9f;  // this close to the start he takes off
    const float furthestOff = 1.6f; // when something holds him back further than this, he lets go

    /// <summary>One way of the player: from the ground, through the air and back to the ground.</summary>
    class Trail
    {
        public readonly List<Vector3> places = new List<Vector3>(), normals = new List<Vector3>();
        public readonly List<float> times = new List<float>();
        public readonly List<int> sides = new List<int>(); // where the wall was: -1 left, 1 right, 0 no wall
        public bool usesWall, done, bad;
        public float caught;

        public Vector3 Start => places[0];
        public Vector3 End => places[places.Count - 1];

        public void Add(Vector3 place, int side, Vector3 normal)
        {
            places.Add(place);
            normals.Add(normal);
            sides.Add(side);
            times.Add(Time.time);
        }
    }

    CharacterController body;
    ThirdPersonController player;
    WallRunner playerWalls;
    float widerThanPlayer;
    Trail recording, next, current;
    Vector3 lastGround;
    int lastCatches;

    float clock;        // the moment of the trail he is at
    int at;
    bool shoved;
    Vector3 offset;     // how far beside the player's way he is
    Vector3? mine;      // the movement this script asked for

    void Start()
    {
        body = GetComponent<CharacterController>();
        GameObject found = GameObject.FindWithTag("Player");
        if (found == null) return;
        player = found.GetComponent<ThirdPersonController>();
        playerWalls = found.GetComponent<WallRunner>();
        widerThanPlayer = Mathf.Max(0f, body.radius - found.GetComponent<CharacterController>().radius);
        lastGround = player.transform.position;
    }

    void OnDisable()
    {
        LetGo();
        next = null;
    }

    void Update()
    {
        if (ExitDialog.IsOpen || Time.deltaTime <= 0f || player == null || playerWalls == null) return;
        Record();
        if (IsFollowing) Follow();
    }

    // ---------------------------------------------------------------- remembering the player's way

    void Record()
    {
        Vector3 place = player.transform.position;
        bool caughtWall = playerWalls.Catches != lastCatches;
        lastCatches = playerWalls.Catches;

        if (recording != null && Vector3.Distance(place, recording.End) > 3f)
        {
            // Put somewhere else, for example after falling off the world.
            recording.bad = recording.done = true;
            recording = null;
        }

        if (player.IsGrounded)
        {
            if (recording != null)
            {
                recording.Add(place, 0, Vector3.zero);
                recording.done = true;
                // Not onto something he does not fit on, such as the top of a thin wall.
                recording.bad = !NavMesh.SamplePosition(place, out _, 0.8f, NavMesh.AllAreas);
                recording = null;
            }
            lastGround = place;
            return;
        }

        if (recording == null)
        {
            recording = new Trail();
            recording.Add(Vector3.Distance(place, lastGround) < 3f ? lastGround : place, 0, Vector3.zero);
        }
        recording.Add(place, player.WallSide, player.WallSide != 0 ? playerWalls.WallNormal : Vector3.zero);
        if (recording.usesWall || !caughtWall) return;

        recording.usesWall = true;
        recording.caught = Time.time;
        if (Random.value < followChance) next = recording;
    }

    /// <summary>Whether the player just went over a wall and he wants to go after him, and where that starts.</summary>
    public bool WantsToFollow(out Vector3 start)
    {
        start = Vector3.zero;
        if (next == null || IsFollowing) return false;
        start = next.Start;
        float toStart = Vector3.Distance(transform.position, start);
        bool pointless = next.done && Vector3.Distance(transform.position, next.End) < toStart; // the player is closer by now
        if (next.bad || pointless || toStart > furthestStart || Time.time > next.caught + patience)
        {
            next = null;
            return false;
        }
        return true;
    }

    /// <summary>Whether he is close enough to the start to take off.</summary>
    public bool IsAtStart
    {
        get
        {
            if (next == null) return false;
            Vector3 to = next.Start - transform.position;
            return Mathf.Abs(to.y) < 0.8f && new Vector2(to.x, to.z).magnitude < startReach;
        }
    }

    /// <summary>Gives up on it, for example because he cannot get to the start.</summary>
    public void Forget() => next = null;

    // ---------------------------------------------------------------- going the same way

    /// <summary>Takes off. From here on he goes where the player went.</summary>
    public void TakeOff()
    {
        current = next;
        next = null;
        at = 0;
        shoved = false;
        clock = current.times[0];
        offset = transform.position - current.Start;
        Move(controller.Velocity);
    }

    void Follow()
    {
        // Knocked out, put somewhere else or thrown back.
        if (controller.Frozen || controller.ForcedVelocity != mine)
        {
            LetGo();
            return;
        }

        clock += Time.deltaTime * pace;
        while (at < current.times.Count - 2 && current.times[at + 1] < clock) at++;
        int to = Mathf.Min(at + 1, current.times.Count - 1);
        float part = to == at ? 1f : Mathf.InverseLerp(current.times[at], current.times[to], clock);
        int side = current.sides[to];

        // He is wider than the player, so he stays further from the wall.
        offset = Vector3.Lerp(offset, current.normals[to] * widerThanPlayer, 1f - Mathf.Exp(-8f * Time.deltaTime));
        Vector3 way = Vector3.Lerp(current.places[at], current.places[to], part) + offset - transform.position;

        if (current.bad || way.magnitude > furthestOff)
        {
            Fall(current.normals[to] * 2f);
            return;
        }
        Vector3 velocity = Vector3.ClampMagnitude(way / Time.deltaTime, 13f);
        if (current.done && clock >= current.times[current.times.Count - 1])
        {
            Fall(Flat(velocity) * 0.5f);
            return;
        }

        // He does not land on top of the player, but in front of him.
        Vector3 toPlayer = player.transform.position - transform.position;
        if (side == 0 && player.IsGrounded && toPlayer.y < 0.3f && toPlayer.y > -2f && Flat(toPlayer).magnitude < 2f)
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Fall(Vector3.zero);
                return;
            }
            // No ground below him yet, so the player has to make room.
            if (!shoved && Flat(toPlayer).magnitude < 1.3f)
            {
                shoved = true;
                player.Push(Flat(velocity).normalized * shove);
            }
        }

        Vector3 chest = transform.position + Vector3.up * 1.3f;
        if (Shield.Stops(chest, velocity, velocity.magnitude * Time.deltaTime + 0.6f, transform, out Shield shield, out _))
        {
            Vector3 back = Flat(transform.position - shield.transform.position).normalized;
            LetGo();
            controller.Launch(back * 7f + Vector3.up * 4f);
            return;
        }

        controller.WallSide = side;
        Move(velocity);
        if (Flat(velocity).magnitude > 1f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(Flat(velocity)), 600f * Time.deltaTime);
    }

    void Move(Vector3 velocity)
    {
        mine = velocity;
        controller.ForcedVelocity = velocity;
    }

    /// <summary>Lets go and drops, with this speed over the ground.</summary>
    void Fall(Vector3 speed)
    {
        float vertical = Mathf.Min(controller.Velocity.y, 0f);
        LetGo();
        controller.Launch(speed + Vector3.up * vertical);
    }

    void LetGo()
    {
        if (current == null) return;
        if (controller.ForcedVelocity == mine) controller.ForcedVelocity = null;
        controller.WallSide = 0;
        mine = null;
        current = null;
        if (next != null) next.caught = Time.time; // the player went on over another wall meanwhile
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}

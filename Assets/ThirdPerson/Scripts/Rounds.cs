using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

/// <summary>
/// The game in rounds, each with more enemies than the one before. Everybody has to be knocked out a few times
/// before he stays down. When nobody is left, one Pyro comes in alone as the last opponent of the round, and the next
/// round starts after he is beaten. After the last round it begins again.
/// The rival and the brawler that stand in the scene show where the first ones appear. The others come up around the player.
/// </summary>
[DefaultExecutionOrder(-200)] // before the enemies wake up
public class Rounds : MonoBehaviour
{
    [Serializable]
    public class Round
    {
        public int opponents, brawlers;
        public int Enemies => opponents + brawlers;
    }

    [Header("Rounds")]
    public Round[] rounds =
    {
        new Round { opponents = 1 },
        new Round { brawlers = 1 },
        new Round { brawlers = 2 },
        new Round { brawlers = 3 },
        new Round { brawlers = 3, opponents = 2 },
    };
    [Tooltip("How often the player has to knock out every enemy before he stays down.")]
    public int killsPerEnemy = 3;
    [Tooltip("Seconds between the last kill of the other enemies and Pyro, who ends every round.")]
    public float pauseBeforePyro = 3f;
    [Tooltip("Seconds between the last kill of a round and the next round.")]
    public float pause = 3.5f;
    [Tooltip("Seconds after the last round before the first one starts again.")]
    public float pauseAfterWinning = 8f;

    [Header("Where they appear")]
    [Tooltip("Between these distances from the player, in metres.")]
    public float closest = 7f;
    public float furthest = 13f;
    [Tooltip("At least this far from each other, in metres.")]
    public float apart = 4f;

    [Header("References")]
    public GameObject opponentPrefab;
    public GameObject brawlerPrefab;
    public GameObject pyroPrefab;
    public PlayerLevel player;
    public GameObject box;
    public Text roundText, killsText;
    public Color messageColor = new Color(1f, 0.96f, 0.8f);
    public Color pyroColor = new Color(1f, 0.5f, 0.15f);

    /// <summary>Turn this off before the scene loads to play without rounds, with everybody who stands in the scene.</summary>
    public static bool Enabled { get; set; } = true;

    /// <summary>Which round it is. The first one is 1.</summary>
    public int Number { get; private set; }
    /// <summary>The other enemies of this round are beaten, and now it is Pyro's turn.</summary>
    public bool PyrosTurn { get; private set; }
    /// <summary>Kills since the round began, or since Pyro came in.</summary>
    public int Kills { get; private set; }
    public int KillsNeeded { get; private set; }
    public bool Won { get; private set; }

    readonly Dictionary<Health, int> left = new Dictionary<Health, int>(); // how many kills each enemy still needs
    readonly List<Vector3> taken = new List<Vector3>();
    Pose? opponentPlace, brawlerPlace;
    GameObject firstOpponent;
    Vector3 home;

    void Awake()
    {
        home = transform.position;
        if (!Enabled)
        {
            if (box != null) box.SetActive(false);
            enabled = false;
            return;
        }
        WalkableArea.Ensure();
        foreach (RivalController opponent in FindObjectsByType<RivalController>(FindObjectsInactive.Exclude))
        {
            if (opponentPlace == null && rounds[0].opponents > 0)
            {
                firstOpponent = opponent.gameObject; // he is there from the start
                opponentPlace = PlaceOf(opponent.transform);
            }
            else
            {
                opponentPlace ??= PlaceOf(opponent.transform);
                TakeAway(opponent.gameObject);
            }
        }
        foreach (BrawlerController brawler in FindObjectsByType<BrawlerController>(FindObjectsInactive.Exclude))
        {
            brawlerPlace ??= PlaceOf(brawler.transform);
            TakeAway(brawler.gameObject);
        }
    }

    static Pose PlaceOf(Transform who) => new Pose(who.position, who.rotation);

    static void TakeAway(GameObject who)
    {
        who.SetActive(false); // straight away, so he never starts
        Destroy(who);
    }

    void OnEnable() => Health.Killed += CountKill;
    void OnDisable() => Health.Killed -= CountKill;

    void Start() => StartCoroutine(Play());

    IEnumerator Play()
    {
        while (true)
        {
            for (int i = 0; i < rounds.Length; i++)
            {
                yield return StartRound(i);
                while (Kills < KillsNeeded) yield return null;
                yield return new WaitForSeconds(pauseBeforePyro);
                StartPyro();
                while (Kills < KillsNeeded) yield return null;
                yield return new WaitForSeconds(pause);
            }

            Won = true;
            player.ShowMessage("YOU WIN!", $"You cleared all {rounds.Length} rounds", messageColor);
            yield return new WaitForSeconds(pauseAfterWinning);
            Won = false;
        }
    }

    IEnumerator StartRound(int index)
    {
        Round round = rounds[index];
        Number = index + 1;
        PyrosTurn = false;
        Kills = 0;
        KillsNeeded = round.Enemies * killsPerEnemy;
        left.Clear();
        taken.Clear();
        Show();
        player.ShowMessage(index == rounds.Length - 1 ? "LAST ROUND" : "ROUND " + Number, $"{Names(round)}: {KillsNeeded} kills", messageColor);

        for (int i = 0; i < round.opponents; i++)
        {
            if (firstOpponent != null)
            {
                Add(firstOpponent, "Rival");
                firstOpponent = null;
            }
            else
            {
                Spawn(opponentPrefab, i == 0 ? "Rival" : "Rival " + (i + 1), i == 0 ? opponentPlace : null, 0f);
            }
        }
        for (int i = 0; i < round.brawlers; i++)
        {
            if (i > 0) yield return new WaitForSeconds(0.45f); // one after the other
            Spawn(brawlerPrefab, i == 0 ? "Brawler" : "Brawler " + (i + 1), i == 0 ? brawlerPlace : null, 1.29f);
        }
    }

    /// <summary>The last opponent of every round. He comes alone.</summary>
    void StartPyro()
    {
        PyrosTurn = true;
        Kills = 0;
        KillsNeeded = killsPerEnemy;
        left.Clear();
        taken.Clear();
        Show();
        player.ShowMessage("PYRO", "Hit him twice in a row with the same ability and he casts it back", pyroColor);
        Spawn(pyroPrefab, "Pyro", null, 1.29f);
    }

    static string Names(Round round)
    {
        string brawlers = round.brawlers == 0 ? "" : round.brawlers == 1 ? "1 brawler" : round.brawlers + " brawlers";
        string opponents = round.opponents == 0 ? "" : round.opponents == 1 ? "1 rival" : round.opponents + " rivals";
        return brawlers != "" && opponents != "" ? brawlers + " and " + opponents : brawlers + opponents;
    }

    void Spawn(GameObject prefab, string called, Pose? favourite, float roomBehind)
    {
        Pose place = FindPlace(favourite, roomBehind);
        GameObject enemy = Instantiate(prefab, place.position, place.rotation);
        Add(enemy, called);
    }

    void Add(GameObject enemy, string called)
    {
        enemy.name = called;
        taken.Add(enemy.transform.position);
        left[enemy.GetComponent<Health>()] = killsPerEnemy;
    }

    // ---------------------------------------------------------------- kills

    void CountKill(Health who, Transform killer)
    {
        // Only the player's own kills count. Whoever is knocked out by somebody else simply comes back.
        if (killer != transform || !left.TryGetValue(who, out int more) || more <= 0) return;
        left[who] = --more;
        Kills++;
        Show();
        if (more > 0) return;
        who.ComesBack = false;
        StartCoroutine(Leave(who));
    }

    /// <summary>Lies there for as long as always, and then sinks into the ground.</summary>
    IEnumerator Leave(Health who)
    {
        if (who.IsDown) // otherwise he fell off the world
        {
            yield return new WaitForSeconds(who.respawnDelay);
            who.controller.enabled = false;
            who.GetComponent<CharacterController>().enabled = false;
            foreach (Canvas bar in who.GetComponentsInChildren<Canvas>()) bar.enabled = false;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                who.transform.position += Vector3.down * (1.2f * Time.deltaTime);
                yield return null;
            }
        }
        Destroy(who.gameObject);
    }

    void Show()
    {
        roundText.text = PyrosTurn ? "PYRO" : Number == rounds.Length ? "LAST ROUND" : "ROUND " + Number;
        killsText.text = Kills + " / " + KillsNeeded;
    }

    // ---------------------------------------------------------------- finding a place

    /// <summary>A free spot around the player for one more enemy.</summary>
    public Pose PlaceNearPlayer(float roomBehind)
    {
        WalkableArea.Ensure();
        return FindPlace(null, roomBehind);
    }

    /// <summary>His own place in the scene when it is free, otherwise somewhere around the player, if possible where he can see it.</summary>
    Pose FindPlace(Pose? favourite, float roomBehind)
    {
        Vector3 around = transform.position;
        if (Mathf.Abs(around.y - home.y) > 1f && NavMesh.SamplePosition(new Vector3(around.x, home.y, around.z), out NavMeshHit below, 3f, NavMesh.AllAreas))
            around = below.position; // the player stands high up, but they come from the ground
        if (favourite != null && Suits(favourite.Value.position, favourite.Value.rotation, roomBehind, around, closest * 0.6f, furthest * 2f)) return favourite.Value;

        Transform eye = Camera.main != null ? Camera.main.transform : transform;
        float ahead = Mathf.Atan2(eye.forward.x, eye.forward.z) * Mathf.Rad2Deg;
        for (int attempt = 0; attempt < 300; attempt++)
        {
            // In front of the player first, then all around him, and at last also further away.
            float side = attempt < 80 ? 40f : 180f;
            float far = attempt < 200 ? furthest : furthest * 2.5f;
            Vector3 place = around + Quaternion.Euler(0f, ahead + UnityEngine.Random.Range(-side, side), 0f) * Vector3.forward * UnityEngine.Random.Range(closest, far);
            if (!NavMesh.SamplePosition(place, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
            Vector3 facing = around - hit.position;
            facing.y = 0f;
            Quaternion turned = Quaternion.LookRotation(facing);
            if (Suits(hit.position, turned, roomBehind, around, closest * 0.8f, far + 2f)) return new Pose(hit.position + Vector3.up * 0.05f, turned);
        }
        return favourite ?? new Pose(home + Vector3.up * 0.05f, Quaternion.identity);
    }

    bool Suits(Vector3 place, Quaternion turned, float roomBehind, Vector3 around, float nearest, float far)
    {
        float distance = Vector3.Distance(place, around);
        if (distance < nearest || distance > far || Mathf.Abs(place.y - home.y) > 0.6f) return false;
        foreach (Vector3 other in taken)
            if (Vector3.Distance(place, other) < apart) return false;
        if (!IsFree(place, 0.9f)) return false;
        // The hole that a brawler climbs out of is behind him.
        if (roomBehind > 0f && !IsFree(place - turned * Vector3.forward * roomBehind, 1.2f)) return false;

        var way = new NavMeshPath();
        return NavMesh.SamplePosition(place, out NavMeshHit from, 1f, NavMesh.AllAreas)
            && NavMesh.SamplePosition(home, out NavMeshHit to, 2f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, way)
            && way.status == NavMeshPathStatus.PathComplete;
    }

    /// <summary>Flat ground there, and nothing in the way, not even another character.</summary>
    static bool IsFree(Vector3 place, float radius)
    {
        if (Physics.CheckCapsule(place + Vector3.up * (radius + 0.25f), place + Vector3.up * 2.6f, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        for (int i = 0; i < 4; i++)
        {
            Vector3 edge = place + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * radius;
            if (!Physics.Raycast(edge + Vector3.up, Vector3.down, out RaycastHit ground, 1.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(ground.point.y - place.y) > 0.25f) return false;
        }
        return true;
    }
}

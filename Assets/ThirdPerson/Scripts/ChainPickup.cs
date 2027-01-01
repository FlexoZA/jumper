using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lies on the ground where a brawler was knocked out. Walking over it gives the player the ChainAttack.
/// Two small balls circle around a bigger one. It is made of fire or lightning, just like the player's own attack.
/// </summary>
public class ChainPickup : MonoBehaviour
{
    [Tooltip("How close the player has to come, in metres.")]
    public float reach = 1.4f;
    [Tooltip("Seconds before it disappears. It blinks for the last few.")]
    public float lifetime = 20f;
    public float blinkTime = 4f;
    [Tooltip("How high it floats, in metres.")]
    public float height = 1f;

    [Header("References")]
    public Transform looks;
    [Tooltip("The part that turns round.")]
    public Transform circling;
    public GameObject fireLook, lightningLook;

    /// <summary>All of them that are lying around now.</summary>
    public static readonly List<ChainPickup> Lying = new List<ChainPickup>();

    ChainAttack player;
    Vector3 start;
    float age;
    const float hopTime = 0.55f;

    /// <summary>It hops out of him, from that point to where this object is.</summary>
    public void HopFrom(Vector3 point) => start = point;

    void OnEnable() => Lying.Add(this);
    void OnDisable() => Lying.Remove(this);

    void Start()
    {
        player = FindAnyObjectByType<ChainAttack>();
        bool lightning = player != null && player.hero.Current == HeroKind.Lightning;
        fireLook.SetActive(!lightning);
        lightningLook.SetActive(lightning);
        if (start == Vector3.zero) start = transform.position;
        Place();
    }

    void Update()
    {
        age += Time.deltaTime;
        Place();
        if (age > lifetime || player == null)
        {
            Destroy(gameObject);
            return;
        }
        looks.gameObject.SetActive(age < lifetime - blinkTime || Mathf.Repeat(age * 4f, 1f) < 0.6f);
        circling.Rotate(0f, 200f * Time.deltaTime, 0f, Space.Self);

        if (age < hopTime || player.health.IsDown) return;
        Vector3 away = player.transform.position - transform.position;
        float up = away.y;
        away.y = 0f;
        if (away.magnitude > reach || up < -1.8f || up > 1.8f) return;
        player.Give();
        Destroy(gameObject);
    }

    void Place()
    {
        Vector3 floating = transform.position + Vector3.up * (height + 0.12f * Mathf.Sin(age * 2.6f));
        float hop = Mathf.Clamp01(age / hopTime);
        looks.position = Vector3.Lerp(start, floating, hop) + Vector3.up * (1.6f * 4f * hop * (1f - hop));
        looks.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, hop);
    }
}

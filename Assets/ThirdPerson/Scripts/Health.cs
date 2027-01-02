using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Health for the player, the rival and the brawler. At zero the character is knocked out,
/// and after a few seconds he is back at his starting place with full health.
/// </summary>
public class Health : MonoBehaviour
{
    public float maxHealth = 100f;
    [Tooltip("Seconds on the ground before coming back.")]
    public float respawnDelay = 3f;
    [Tooltip("Seconds after coming back in which he cannot be hurt.")]
    public float safeTime = 1.5f;
    [Tooltip("How far hits push him. 1 is normal, 0.3 is for somebody heavy.")]
    public float pushedBy = 1f;
    [Tooltip("Falling below this height also brings him back.")]
    public float lowestHeight = -15f;

    [Header("References")]
    public ThirdPersonController controller;
    public Animator animator;
    public Renderer body;
    [Tooltip("The coloured part of the health bar.")]
    public RectTransform barFill;
    [Tooltip("Optional message that shows while knocked out.")]
    public GameObject knockedOutMessage;
    [Tooltip("Optional. He crawls out of the ground when he comes back.")]
    public BrawlerCrawlOut crawlOut;

    [Header("Sound")]
    public AudioSource soundSource;
    public SoundSet hitSound;
    [Tooltip("Optional thud when he hits the ground, knocked out.")]
    public SoundSet fallSound;
    [Tooltip("Seconds from the knockout until he hits the ground.")]
    public float fallTime = 0.5f;

    public float Current { get; private set; }
    public bool IsDown { get; private set; }
    /// <summary>When false he stays down after being knocked out. Rounds uses it for the last time.</summary>
    public bool ComesBack { get; set; } = true;
    /// <summary>He stands at his starting place again, after a knockout or a fall.</summary>
    public event Action CameBack;
    /// <summary>While true nothing can hurt him.</summary>
    public bool Protected { get; set; }
    /// <summary>When he was last hurt, in game time.</summary>
    public float LastHitTime { get; private set; } = -100f;

    /// <summary>Somebody was knocked out: who it was, and who did it.</summary>
    public static event Action<Health, Transform> Killed;

    /// <summary>He was hurt by an ability and is still standing: which one it was, and who did it.</summary>
    public event Action<Ability, Transform> Struck;

    const float fallCredit = 4f; // falling off the world this soon after a hit counts as a kill, in seconds
    Transform lastAttacker;

    static readonly int Down = Animator.StringToHash("Down");
    static readonly int Flash = Shader.PropertyToID("_Flash");
    Vector3 startPosition;
    Quaternion startRotation;
    MaterialPropertyBlock look;
    float safeUntil, nextSmallSound;

    void Awake()
    {
        startPosition = transform.position;
        startRotation = transform.rotation;
        look = new MaterialPropertyBlock();
        Current = maxHealth;
        ShowHealth();
        if (knockedOutMessage != null) knockedOutMessage.SetActive(false);
    }

    /// <summary>"attacker" is who gets the kill when this knocks him out.</summary>
    public void TakeHit(float damage, Vector3 push, Transform attacker = null, Ability ability = null)
    {
        if (IsDown || Protected || Time.time < safeUntil) return;
        hitSound.Play(soundSource);
        Hurt(damage, push, attacker, ability);
    }

    /// <summary>One of many light hits quickly after each other, from a barrage or a beam. Not every one makes a sound.</summary>
    public void TakeSmallHit(float damage, Vector3 push, Transform attacker = null, Ability ability = null)
    {
        if (IsDown || Protected || Time.time < safeUntil) return;
        if (Time.time >= nextSmallSound)
        {
            nextSmallSound = Time.time + 0.35f;
            hitSound.Play(soundSource, 0.7f);
        }
        Hurt(damage, push, attacker, ability);
    }

    void Hurt(float damage, Vector3 push, Transform attacker, Ability ability)
    {
        Current = Mathf.Max(0f, Current - damage);
        LastHitTime = Time.time;
        lastAttacker = attacker;
        controller.Push(push * pushedBy);
        ShowHealth();
        if (Current > 0f)
        {
            if (ability != null) Struck?.Invoke(ability, attacker);
            return;
        }
        StartCoroutine(KnockedOut());
        Killed?.Invoke(this, attacker);
    }

    /// <summary>He fell off the world. When somebody hit him just before, that one gets the kill.</summary>
    public void CountFall()
    {
        if (!IsDown && lastAttacker != null && Time.time < LastHitTime + fallCredit) Killed?.Invoke(this, lastAttacker);
        lastAttacker = null;
    }

    IEnumerator KnockedOut()
    {
        IsDown = true;
        controller.Frozen = true;
        animator.SetBool(Down, true);
        if (knockedOutMessage != null) knockedOutMessage.SetActive(true);

        yield return new WaitForSeconds(fallTime);
        fallSound.Play(soundSource);
        yield return new WaitForSeconds(Mathf.Max(0f, respawnDelay - fallTime));
        if (ComesBack) ComeBack();
    }

    void ComeBack()
    {
        controller.Teleport(startPosition, startRotation);
        controller.Frozen = false;
        animator.SetBool(Down, false);
        if (knockedOutMessage != null) knockedOutMessage.SetActive(false);
        Current = maxHealth;
        IsDown = false;
        bool crawls = crawlOut != null && crawlOut.isActiveAndEnabled;
        safeUntil = crawls ? 0f : Time.time + safeTime;
        ShowHealth();
        if (crawls) crawlOut.Begin(); // he cannot be hurt until he is out
        CameBack?.Invoke();
    }

    void Update()
    {
        if (transform.position.y < lowestHeight)
        {
            CountFall();
            StopAllCoroutines();
            ComeBack();
        }

        // Flash red when hurt, and blink white while he cannot be hurt.
        float hurt = Mathf.Clamp01(1f - (Time.time - LastHitTime) / 0.25f);
        Color flash = new Color(1f, 0.25f, 0.2f, hurt * 0.75f);
        if (Time.time < safeUntil)
            flash = new Color(1f, 1f, 1f, 0.35f + 0.35f * Mathf.Sin(Time.time * 20f));
        look.SetColor(Flash, flash);
        body.SetPropertyBlock(look);
    }

    void ShowHealth()
    {
        if (barFill != null) barFill.anchorMax = new Vector2(Current / maxHealth, 1f);
    }
}

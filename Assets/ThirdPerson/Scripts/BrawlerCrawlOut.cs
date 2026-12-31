using System.Collections;
using UnityEngine;

/// <summary>
/// The brawler comes out of the ground: his hands break through, he pulls himself up, climbs out and roars.
/// It plays at the start, and again every time Health brings him back. Until he is done nothing can hurt him, and he hurts nobody.
/// Switch this component off to let him simply appear.
/// </summary>
public class BrawlerCrawlOut : MonoBehaviour
{
    [Tooltip("The hole he comes out of.")]
    public CrawlHole hole;
    [Tooltip("How far behind his starting place the hole is, in metres. The animation is made for 1.29.")]
    public float holeBehind = 1.29f;
    [Tooltip("Somebody closer to the hole than this is shoved away when it breaks open, in metres.")]
    public float shoveReach = 2f;
    public float shoveSpeed = 7f;

    [Header("References")]
    public ThirdPersonController controller;
    public Animator animator;
    public Health health;
    [Tooltip("Hidden until he is out.")]
    public GameObject healthBar;
    [Tooltip("Whoever is shoved away. Finds the object tagged Player if left empty.")]
    public ThirdPersonController player;

    [Header("Sound")]
    public AudioSource soundSource;
    public SoundSet breakSound, handSound, roarSound;

    public bool IsCrawling { get; private set; }

    // Moments in the animation "BrawlerCrawlOut", in seconds.
    const float firstHand = 0.3f, firstSlap = 0.78f, secondHand = 0.94f, secondSlap = 1.26f, upright = 2.0f, roar = 3.05f, length = 3.9f;

    static readonly int State = Animator.StringToHash("Crawl Out");
    static readonly int Standing = Animator.StringToHash("Move");
    static readonly int Crawling = Animator.StringToHash("Crawling");
    CharacterController body;
    float fullHeight;
    Vector3 fullCenter;
    float time;

    void Awake()
    {
        body = GetComponent<CharacterController>();
        fullHeight = body.height;
        fullCenter = body.center;
    }

    void Start()
    {
        if (player == null)
        {
            GameObject found = GameObject.FindWithTag("Player");
            if (found != null) player = found.GetComponent<ThirdPersonController>();
        }
        if (!IsCrawling) Begin();
    }

    void OnDisable() => Finish();

    /// <summary>Starts from below the ground, at the place where he is now.</summary>
    public void Begin()
    {
        if (!isActiveAndEnabled) return;
        StopAllCoroutines();
        IsCrawling = true;
        time = 0f;
        controller.Frozen = true;
        health.Protected = true;
        if (healthBar != null) healthBar.SetActive(false);
        SetHeight(body.radius * 2f); // shots go over him while he is still in the ground
        animator.SetBool(Crawling, true);
        animator.Play(State, 0, 0f);
        animator.Update(0f);
        StartCoroutine(Crawl());
    }

    IEnumerator Crawl()
    {
        yield return null; // the start screen stops time, so this waits until the hero is chosen
        while (Time.timeScale == 0f) yield return null;

        CrawlHole opened = null;
        if (hole != null)
        {
            Vector3 place = transform.position - transform.forward * holeBehind;
            opened = Instantiate(hole, OnGround(place), transform.rotation);
        }

        yield return Until(firstHand);
        breakSound.Play(soundSource);
        if (opened != null) opened.Burst(1);
        ShoveAway();
        yield return Until(firstSlap);
        handSound.Play(soundSource, 0.8f);
        yield return Until(secondHand);
        if (opened != null) opened.Burst(-1);
        yield return Until(secondSlap);
        handSound.Play(soundSource, 0.8f);
        yield return Until(upright);
        SetHeight(fullHeight);
        yield return Until(roar);
        roarSound.Play(soundSource);
        yield return Until(length);
        Finish();
    }

    IEnumerator Until(float moment)
    {
        while (time < moment)
        {
            time += Time.deltaTime;
            yield return null;
        }
    }

    void Finish()
    {
        if (!IsCrawling) return;
        StopAllCoroutines();
        IsCrawling = false;
        SetHeight(fullHeight);
        controller.Frozen = false;
        health.Protected = false;
        if (healthBar != null) healthBar.SetActive(true);
        if (!animator.isActiveAndEnabled) return;
        animator.SetBool(Crawling, false);
        if (time >= length) return;
        animator.Play(Standing, 0, 0f); // broken off halfway: straight up, not through the ground
        animator.Update(0f);
    }

    void SetHeight(float height)
    {
        // The bottom stays where it is.
        body.height = height;
        body.center = fullCenter - Vector3.up * ((fullHeight - height) / 2f);
    }

    void ShoveAway()
    {
        if (player == null || player.Frozen) return;
        Vector3 away = player.transform.position - (transform.position - transform.forward * holeBehind);
        if (Mathf.Abs(away.y) > 1.5f) return;
        away.y = 0f;
        if (away.magnitude > shoveReach) return;
        Vector3 way = away.magnitude > 0.1f ? away.normalized : -transform.forward;
        player.Push(way * shoveSpeed + Vector3.up * 3f);
    }

    /// <summary>The ground there, without looking at characters.</summary>
    static Vector3 OnGround(Vector3 place)
    {
        float highest = float.NegativeInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(place + Vector3.up, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (!(hit.collider is CharacterController)) highest = Mathf.Max(highest, hit.point.y);
        if (!float.IsNegativeInfinity(highest)) place.y = highest;
        return place;
    }
}

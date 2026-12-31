using UnityEngine;

/// <summary>
/// The rival and the brawler rank up when they knock the player out, just like the player goes up a level with his kills.
/// Every rank makes the normal attack faster, up to the highest rank. Stars above the health bar show the rank.
/// When he is knocked out himself he loses all his ranks.
/// </summary>
public class EnemyRank : MonoBehaviour
{
    [Tooltip("What the message on screen calls him.")]
    public string displayName = "Rival";
    [Tooltip("What the message calls his normal attack.")]
    public string attackName = "attacks";

    [Header("Ranks")]
    [Tooltip("How often he can rank up. There are three stars.")]
    [Range(1, 3)] public int highestRank = 3;
    [Tooltip("How fast his normal attack is at the highest rank. 1.6 is 60% faster than at the start.")]
    public float highestSpeed = 1.6f;

    [Header("References")]
    [Tooltip("Fill in one of these two.")]
    public RivalController rival;
    public BrawlerAttack brawler;
    [Tooltip("One star for every rank, above his health bar.")]
    public GameObject[] stars;
    [Tooltip("Bursts out around him when he ranks up.")]
    public ParticleSystem rankEffect;
    public AudioSource soundSource;
    public SoundSet rankSound;
    public Color messageColor = new Color(1f, 0.36f, 0.22f);

    /// <summary>0 at the start of the game.</summary>
    public int Rank { get; private set; }
    /// <summary>How fast his normal attack is now, compared to the start.</summary>
    public float AttackSpeed => Mathf.Lerp(1f, highestSpeed, (float)Rank / highestRank);

    float rankTime = -100f;

    Health own;

    void Awake() => own = GetComponent<Health>();

    void OnEnable()
    {
        Health.Killed += CountKill;
        own.CameBack += Lose; // also after a fall that nobody gets the kill for
    }

    void OnDisable()
    {
        Health.Killed -= CountKill;
        own.CameBack -= Lose;
    }

    /// <summary>Back to no rank at all.</summary>
    public void Lose()
    {
        Rank = 0;
        Show();
    }

    void Start() => Show();

    void CountKill(Health who, Transform killer)
    {
        if (who == own)
        {
            Lose();
            return;
        }
        // Only for the player. When the rival and the brawler hit each other it does not count.
        if (killer != transform || Rank >= highestRank || !who.TryGetComponent(out PlayerLevel player)) return;
        Rank++;
        rankTime = Time.time;
        Show();
        rankEffect.Play(true);
        rankSound.Play(soundSource);
        player.ShowMessage(Rank == highestRank ? $"{displayName.ToUpper()} MAX RANK!" : $"{displayName.ToUpper()} RANKS UP!",
            $"Rank {Rank}: {attackName} {Mathf.RoundToInt((AttackSpeed - 1f) * 100f)}% faster", messageColor);
    }

    void Show()
    {
        if (rival != null) rival.AttackSpeed = AttackSpeed;
        if (brawler != null) brawler.AttackSpeed = AttackSpeed;
        for (int i = 0; i < stars.Length; i++) stars[i].SetActive(i < Rank);
    }

    void Update()
    {
        if (Rank == 0) return;
        // The new star jumps in.
        float left = Mathf.Clamp01(1f - (Time.time - rankTime) / 0.6f);
        stars[Rank - 1].transform.localScale = Vector3.one * (1f + 1.6f * left * left);
    }
}

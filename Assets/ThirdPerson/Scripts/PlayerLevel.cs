using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Counts the player's kills. With kills his normal attack, the fireball or the lightning bolt, goes up a level and gets faster,
/// until it is at its highest level. Shows the kills, the level and a message on screen when it goes up.
/// </summary>
public class PlayerLevel : MonoBehaviour
{
    [Header("Levels")]
    [Tooltip("How many kills it takes to go up one level.")]
    public int killsPerLevel = 1;
    [Tooltip("After this level the attack does not get any faster.")]
    public int highestLevel = 8;
    [Tooltip("How fast the attack is at the highest level. 2 is twice as fast as at the start.")]
    public float highestSpeed = 2f;

    [Header("References")]
    public FireballShooter shooter;
    public PlayerHero hero;
    [Tooltip("Bursts out around him when he goes up a level.")]
    public ParticleSystem levelEffect;
    public AudioSource soundSource;
    public SoundSet levelSound;

    [Header("On screen")]
    public Text killsText;
    [Tooltip("Above the picture of the attack.")]
    public Text levelText;
    [Tooltip("The dark part over the picture that shows how long until he can attack again.")]
    public RectTransform cooldownCover;
    public CanvasGroup message;
    public Text messageTitle, messageDetail;
    [Tooltip("How long the message stays, in seconds.")]
    public float messageTime = 2.2f;

    public int Kills { get; private set; }
    public int Level { get; private set; } = 1;
    /// <summary>How fast the attack is now, compared to the start.</summary>
    public float AttackSpeed => highestLevel > 1 ? Mathf.Lerp(1f, highestSpeed, (Level - 1f) / (highestLevel - 1f)) : 1f;

    float messageStart = -100f, killTime = -100f;

    Color ownColor;

    void Awake() => ownColor = messageTitle.color;

    void OnEnable() => Health.Killed += CountKill;
    void OnDisable() => Health.Killed -= CountKill;

    void Start() => Show();

    void CountKill(Health who, Transform killer)
    {
        if (killer != transform || who.transform == transform) return;
        Kills++;
        killTime = Time.time;

        int level = Mathf.Min(highestLevel, 1 + Kills / Mathf.Max(1, killsPerLevel));
        if (level > Level)
        {
            Level = level;
            bool lightning = hero.Current == HeroKind.Lightning;
            ShowMessage(level == highestLevel ? "MAX LEVEL!" : "LEVEL UP!",
                $"{(lightning ? "Lightning bolt" : "Fireball")} level {level}: {Mathf.RoundToInt((AttackSpeed - 1f) * 100f)}% faster", ownColor);
            levelEffect.Play(true);
            levelSound.Play(soundSource);
        }
        Show();
    }

    /// <summary>Shows a big message for a moment. The rival and the brawler use it too when they rank up.</summary>
    public void ShowMessage(string title, string detail, Color color)
    {
        messageStart = Time.time;
        messageTitle.text = title;
        messageTitle.color = color;
        messageDetail.text = detail;
    }

    void Show()
    {
        shooter.AttackSpeed = AttackSpeed;
        killsText.text = Kills.ToString();
        levelText.text = Level >= highestLevel ? "MAX" : "LV " + Level;
    }

    void Update()
    {
        cooldownCover.anchorMax = new Vector2(1f, shooter.CooldownLeft);

        // The number jumps up for a moment with every kill.
        killsText.transform.localScale = Vector3.one * (1f + 0.6f * Mathf.Clamp01(1f - (Time.time - killTime) / 0.35f));

        // The message pops in, stays for a while and fades away upwards.
        float time = Time.time - messageStart;
        message.alpha = Mathf.Clamp01(time / 0.08f) * Mathf.Clamp01((messageTime - time) / 0.5f);
        float pop = Mathf.Clamp01(time / 0.22f);
        message.transform.localScale = Vector3.one * (pop < 0.6f ? Mathf.Lerp(0.5f, 1.15f, pop / 0.6f) : Mathf.Lerp(1.15f, 1f, (pop - 0.6f) / 0.4f));
        float leaving = Mathf.Clamp01((time - messageTime + 0.5f) / 0.5f);
        messageTitle.rectTransform.anchoredPosition = new Vector2(0f, 24f + 30f * leaving);
    }
}

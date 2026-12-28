using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum HeroKind { Fire, Lightning }

/// <summary>
/// The screen at the start of the game where the player chooses a hero. The game waits until that is done.
/// The hero that is not chosen becomes the rival.
/// </summary>
public class HeroSelect : MonoBehaviour
{
    [Tooltip("The part that is shown and hidden.")]
    public GameObject window;
    public CanvasGroup cards;
    public Button fireButton, lightningButton;
    public PlayerHero player;

    /// <summary>The chosen hero, or nothing as long as the player has not chosen yet.</summary>
    public static HeroKind? Picked { get; set; }
    /// <summary>True while the screen is showing, and for the rest of the frame in which it closes.</summary>
    public static bool IsOpen => open || Time.frameCount == closedFrame;

    static bool open;
    static int closedFrame = -1;
    GameObject lastSelected;

    // Every time the game starts he chooses again, also when Unity keeps the old values between two plays.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget()
    {
        Picked = null;
        open = false;
        closedFrame = -1;
    }

    void Awake()
    {
        fireButton.onClick.AddListener(() => Pick(HeroKind.Fire));
        lightningButton.onClick.AddListener(() => Pick(HeroKind.Lightning));
        window.SetActive(Picked == null);
        if (Picked != null) return;

        open = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        lastSelected = fireButton.gameObject;
    }

    void Update()
    {
        if (!open) return;
        cards.interactable = !ExitDialog.IsShowing;
        if (ExitDialog.IsShowing) return;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // A click beside the cards takes the selection away, and then the keys would do nothing.
        EventSystem events = EventSystem.current;
        GameObject selected = events.currentSelectedGameObject;
        if (selected == fireButton.gameObject || selected == lightningButton.gameObject) lastSelected = selected;
        else events.SetSelectedGameObject(lastSelected);
    }

    void Pick(HeroKind hero)
    {
        if (!open) return;
        Picked = hero;
        player.Use(hero);
        foreach (RivalHero rival in FindObjectsByType<RivalHero>(FindObjectsInactive.Include))
            rival.Use(Other(hero));

        window.SetActive(false);
        Release();
        closedFrame = Time.frameCount;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public static HeroKind Other(HeroKind hero) => hero == HeroKind.Fire ? HeroKind.Lightning : HeroKind.Fire;

    static void Release()
    {
        open = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    void OnDestroy()
    {
        // Never leave the game paused when the scene changes.
        if (open) Release();
        closedFrame = -1;
    }
}

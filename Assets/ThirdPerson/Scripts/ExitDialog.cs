using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Escape (or Start on a gamepad) pauses the game and asks whether to exit.
/// Escape again, or "Keep playing", goes back to the game.
/// </summary>
public class ExitDialog : MonoBehaviour
{
    [Tooltip("The part that is shown and hidden.")]
    public GameObject window;
    public Button keepPlayingButton;
    public Button exitButton;

    /// <summary>
    /// True while the dialog is showing. Stays true for the rest of the frame in which it closes,
    /// so the key press that closed it does not also jump or shoot.
    /// The game is also paused while the player chooses a hero.
    /// </summary>
    public static bool IsOpen => open || Time.frameCount == closedFrame || HeroSelect.IsOpen;
    /// <summary>True only while this dialog itself is showing.</summary>
    public static bool IsShowing => open;

    static bool open;
    static int closedFrame = -1;

    void Awake()
    {
        window.SetActive(false);
        keepPlayingButton.onClick.AddListener(Close);
        exitButton.onClick.AddListener(Exit);

        // Buttons need an Event System to react to the mouse and keyboard.
        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    void Update()
    {
        bool pressed = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                    || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        if (!pressed) return;

        if (open) Close();
        else Open();
    }

    void Open()
    {
        open = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        window.SetActive(true);
        EventSystem.current.SetSelectedGameObject(keepPlayingButton.gameObject);
    }

    void Close()
    {
        if (!open) return;
        open = false;
        closedFrame = Time.frameCount;
        window.SetActive(false);
        if (HeroSelect.IsOpen) return; // back to choosing a hero, and the game stays paused
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Exit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode(); // stops Play mode when testing in Unity
#else
        Application.Quit();
#endif
    }

    void OnDestroy()
    {
        // Never leave the game paused when the scene changes.
        if (open)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
        open = false;
        closedFrame = -1;
    }
}

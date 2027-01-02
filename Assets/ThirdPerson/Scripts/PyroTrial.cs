using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// For trying Pyro out. P lets him come out of the ground near the player, and P again takes him away.
/// He has nothing to do with the rounds: knocking him out does not count for them.
/// </summary>
public class PyroTrial : MonoBehaviour
{
    public InputAction callAction = new InputAction("Call Pyro", InputActionType.Button);
    public GameObject pyroPrefab;
    public Rounds rounds;
    public PlayerLevel player;
    public Color messageColor = new Color(1f, 0.5f, 0.15f);

    /// <summary>The one he called, if there is one.</summary>
    public GameObject Current { get; private set; }

    void OnEnable() => callAction.Enable();
    void OnDisable() => callAction.Disable();

    void Update()
    {
        if (ExitDialog.IsOpen || !callAction.WasPressedThisFrame()) return;
        if (Current != null)
        {
            Destroy(Current);
            Current = null;
            return;
        }
        Pose place = rounds.PlaceNearPlayer(1.29f);
        Current = Instantiate(pyroPrefab, place.position, place.rotation);
        Current.name = "Pyro";
        player.ShowMessage("PYRO", "Hit him twice in a row with the same ability and he casts it back", messageColor);
    }
}

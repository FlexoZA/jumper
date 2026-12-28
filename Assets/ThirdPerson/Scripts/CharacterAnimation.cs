using UnityEngine;

/// <summary>
/// Tells the character's Animator how fast it is moving and whether it is on the ground,
/// so it can choose between the idle, walk, run, sidestep, jump, flip and wall run animations.
/// </summary>
public class CharacterAnimation : MonoBehaviour
{
    public ThirdPersonController controller;
    public Animator animator;
    [Tooltip("Seconds off the ground before the jump pose starts. Avoids flicker on stairs and slopes.")]
    public float airDelay = 0.1f;

    static readonly int Speed = Animator.StringToHash("Speed");
    static readonly int MoveX = Animator.StringToHash("MoveX");
    static readonly int MoveZ = Animator.StringToHash("MoveZ");
    static readonly int Grounded = Animator.StringToHash("Grounded");
    static readonly int Flip = Animator.StringToHash("Flip");
    static readonly int FlipX = Animator.StringToHash("FlipX");
    static readonly int FlipZ = Animator.StringToHash("FlipZ");
    static readonly int WallSide = Animator.StringToHash("WallSide");
    float airTime;
    int wallSide;
    bool wasFlipping;

    void Update()
    {
        airTime = controller.IsGrounded ? 0f : airTime + Time.deltaTime;
        if (controller.IsFlipping && !wasFlipping)
        {
            airTime = airDelay;
            animator.SetFloat(FlipX, controller.FlipDirection.x);
            animator.SetFloat(FlipZ, controller.FlipDirection.y);
            animator.SetTrigger(Flip);
        }
        wasFlipping = controller.IsFlipping;

        if (controller.WallSide != wallSide)
        {
            wallSide = controller.WallSide;
            animator.SetInteger(WallSide, wallSide);
        }

        animator.SetFloat(Speed, controller.GroundSpeed, 0.08f, Time.deltaTime);

        // Speed sideways and forwards, as seen by the character himself.
        Vector3 local = controller.transform.InverseTransformDirection(controller.Velocity);
        animator.SetFloat(MoveX, local.x, 0.08f, Time.deltaTime);
        animator.SetFloat(MoveZ, local.z, 0.08f, Time.deltaTime);
        animator.SetBool(Grounded, airTime < airDelay);
    }
}

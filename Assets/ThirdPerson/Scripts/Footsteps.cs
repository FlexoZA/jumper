using UnityEngine;

/// <summary>
/// Plays a footstep each time a foot comes down in the walk and run animations,
/// and a thud when the character lands after a jump.
/// </summary>
public class Footsteps : MonoBehaviour
{
    public ThirdPersonController controller;
    public Animator animator;
    public AudioSource source;
    public SoundSet steps;
    public SoundSet landing;
    [Tooltip("How loud a walking step is, compared to a running step.")]
    [Range(0f, 1f)] public float walkLoudness = 0.6f;
    [Tooltip("Shortest time in the air that ends with a landing sound, in seconds.")]
    public float shortestFall = 0.25f;

    static readonly int Move = Animator.StringToHash("Move");
    int lastStep;
    float airTime;

    void Update()
    {
        if (!controller.IsGrounded)
        {
            airTime += Time.deltaTime;
        }
        else
        {
            if (airTime > shortestFall) landing.Play(source);
            airTime = 0f;
        }

        // In every walk and run animation one foot comes down at the start and the other one halfway.
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        int step = Mathf.FloorToInt(state.normalizedTime * 2f);
        bool footDown = step != lastStep;
        lastStep = step;

        if (footDown && step > 0 && state.shortNameHash == Move && airTime < 0.1f && controller.GroundSpeed > 0.8f)
            steps.Play(source, Mathf.Lerp(walkLoudness, 1f, Mathf.InverseLerp(controller.walkSpeed, controller.sprintSpeed, controller.GroundSpeed)));
    }
}

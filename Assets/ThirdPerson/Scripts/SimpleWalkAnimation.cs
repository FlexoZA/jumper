using UnityEngine;

/// <summary>
/// Swings the arms and legs of the block figure while it moves.
/// Remove this when you replace the figure with a real animated model.
/// </summary>
public class SimpleWalkAnimation : MonoBehaviour
{
    public ThirdPersonController controller;
    public Transform leftArm, rightArm, leftLeg, rightLeg;
    [Tooltip("Largest swing, in degrees.")]
    public float maxSwing = 40f;
    [Tooltip("How far the figure travels per full step cycle, in metres.")]
    public float strideLength = 2f;

    float phase;
    float amount;

    void Update()
    {
        float speed = controller.GroundSpeed;
        phase += speed / strideLength * 2f * Mathf.PI * Time.deltaTime;

        float wanted = Mathf.Clamp01(speed / controller.sprintSpeed + (speed > 0.1f ? 0.2f : 0f));
        if (!controller.IsGrounded) wanted *= 0.5f;
        amount = Mathf.MoveTowards(amount, wanted, 5f * Time.deltaTime);

        Quaternion forward = Quaternion.Euler(Mathf.Sin(phase) * maxSwing * amount, 0f, 0f);
        Quaternion back = Quaternion.Inverse(forward);
        leftArm.localRotation = forward;
        rightLeg.localRotation = forward;
        rightArm.localRotation = back;
        leftLeg.localRotation = back;
    }
}

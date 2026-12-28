using UnityEngine;

/// <summary>Keeps a sign, such as the rival's health bar, turned towards the camera.</summary>
public class FaceCamera : MonoBehaviour
{
    void LateUpdate()
    {
        if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;
    }
}

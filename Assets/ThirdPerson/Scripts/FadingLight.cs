using UnityEngine;

/// <summary>Flash of light that fades out, then removes the whole explosion.</summary>
[RequireComponent(typeof(Light))]
public class FadingLight : MonoBehaviour
{
    public float fadeTime = 0.45f;
    [Tooltip("Seconds until the explosion object is removed.")]
    public float removeAfter = 2f;

    Light flash;
    float startIntensity, age;

    void Awake()
    {
        flash = GetComponent<Light>();
        startIntensity = flash.intensity;
        Destroy(transform.root.gameObject, removeAfter);
    }

    void Update()
    {
        age += Time.deltaTime;
        float left = Mathf.Clamp01(1f - age / fadeTime);
        flash.intensity = startIntensity * left * left;
    }
}

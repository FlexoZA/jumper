using UnityEngine;

/// <summary>The circle on the ground that shows where a ground pound will land and how big the explosion is.</summary>
public class PoundMarker : MonoBehaviour
{
    public Renderer circle;

    static readonly int Progress = Shader.PropertyToID("_Progress");
    static readonly int Locked = Shader.PropertyToID("_Locked");
    MaterialPropertyBlock look;

    /// <summary>Progress goes from 0 to 1 while he aims. Locked means that the marker will not move any more.</summary>
    public void Show(Vector3 position, Vector3 up, float radius, float progress, bool locked)
    {
        transform.SetPositionAndRotation(position + up * 0.05f, Quaternion.FromToRotation(Vector3.up, up));
        transform.localScale = Vector3.one * radius * 2f;

        look ??= new MaterialPropertyBlock();
        look.SetFloat(Progress, progress);
        look.SetFloat(Locked, locked ? 1f : 0f);
        circle.SetPropertyBlock(look);
    }
}

using UnityEngine;

/// <summary>Small sparks of lightning that jump around a ball of lightning.</summary>
public class Crackle : MonoBehaviour
{
    public LineRenderer[] lines;
    [Tooltip("How far from the middle they jump. 0.5 is the outside of a ball that is 1 metre across.")]
    public float radius = 0.5f;
    [Tooltip("Seconds between two shapes of the lightning.")]
    public float flickerTime = 0.05f;

    float nextFlicker;
    float[] widths;

    void LateUpdate()
    {
        if (Time.time < nextFlicker) return;
        nextFlicker = Time.time + flickerTime;
        Redraw();
    }

    public void Redraw()
    {
        widths ??= System.Array.ConvertAll(lines, line => line.widthMultiplier);
        float size = transform.lossyScale.x;
        for (int i = 0; i < lines.Length; i++)
        {
            Vector3 from = Random.onUnitSphere;
            Vector3 to = (from + Random.onUnitSphere * 0.9f).normalized * Random.Range(1f, 1.5f);
            Vector3 middle = transform.position, bend = (from + to).normalized * 1.15f;
            Vector3[] first = LightningBolt.Zigzag(middle + from * radius * size, middle + bend * radius * size, 0.12f * size);
            Vector3[] second = LightningBolt.Zigzag(middle + bend * radius * size, middle + to * radius * size, 0.12f * size);
            lines[i].widthMultiplier = widths[i] * size;
            lines[i].positionCount = first.Length + second.Length - 1;
            for (int k = 0; k < first.Length; k++) lines[i].SetPosition(k, first[k]);
            for (int k = 1; k < second.Length; k++) lines[i].SetPosition(first.Length - 1 + k, second[k]);
        }
    }
}

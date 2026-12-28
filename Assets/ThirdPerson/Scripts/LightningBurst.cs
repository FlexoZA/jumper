using UnityEngine;

/// <summary>Lightning that shoots out over the ground in all directions, with a few bolts from above. Part of the electricity bomb.</summary>
public class LightningBurst : MonoBehaviour
{
    public LineRenderer[] groundLines;
    public LineRenderer[] skyLines;
    public float radius = 4.5f;
    public float showTime = 0.7f;
    [Tooltip("Seconds between two shapes of the lightning.")]
    public float flickerTime = 0.05f;

    float age, nextFlicker;
    float[] groundWidths, skyWidths;

    void Awake()
    {
        groundWidths = System.Array.ConvertAll(groundLines, line => line.widthMultiplier);
        skyWidths = System.Array.ConvertAll(skyLines, line => line.widthMultiplier);
        Redraw();
    }

    void Update()
    {
        age += Time.deltaTime;
        Fade(groundLines, groundWidths, Mathf.Clamp01(1f - age / showTime));
        Fade(skyLines, skyWidths, Mathf.Clamp01(1f - age / (showTime * 0.5f))); // the bolts from above are gone sooner
        if (age > nextFlicker && age < showTime) Redraw();
    }

    static void Fade(LineRenderer[] lines, float[] widths, float left)
    {
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i].enabled = left > 0f;
            lines[i].widthMultiplier = widths[i] * Mathf.Sqrt(left);
        }
    }

    void Redraw()
    {
        nextFlicker = age + flickerTime;
        float reach = radius * transform.lossyScale.x * Mathf.Clamp01(0.45f + age / 0.12f);
        Vector3 middle = transform.position + Vector3.up * 0.25f;

        for (int i = 0; i < groundLines.Length; i++)
        {
            float angle = (i + Random.Range(-0.35f, 0.35f)) * 360f / groundLines.Length;
            Vector3 end = middle + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (reach * Random.Range(0.75f, 1f));
            Draw(groundLines[i], middle, end, 0.3f);
        }
        foreach (LineRenderer line in skyLines)
        {
            Vector2 aside = Random.insideUnitCircle;
            Draw(line, middle + new Vector3(aside.x * 2.5f, 11f, aside.y * 2.5f), middle + new Vector3(aside.x, 0f, aside.y) * 0.5f, 0.5f);
        }
    }

    static void Draw(LineRenderer line, Vector3 from, Vector3 to, float jaggedness)
    {
        Vector3[] points = LightningBolt.Zigzag(from, to, jaggedness);
        line.positionCount = points.Length;
        line.SetPositions(points);
    }
}

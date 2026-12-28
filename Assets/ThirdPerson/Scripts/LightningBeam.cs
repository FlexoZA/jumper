using UnityEngine;

/// <summary>A thunderbolt that keeps going for as long as it is shown. It crackles, with sparks where it lands.</summary>
public class LightningBeam : MonoBehaviour
{
    [Tooltip("The first line is the main beam and the second one winds around it. The others are thin side branches.")]
    public LineRenderer[] lines;
    public ParticleSystem impact;
    public Light glow;
    [Tooltip("How far the beam zigzags, in metres.")]
    public float jaggedness = 0.16f;
    [Tooltip("Seconds between two shapes of the beam.")]
    public float flickerTime = 0.04f;

    float nextFlicker, brightness;
    float[] widths;

    void Awake()
    {
        brightness = glow.intensity;
        widths = System.Array.ConvertAll(lines, line => line.widthMultiplier);
        Hide();
    }

    /// <summary>Call this every frame with where the beam starts and ends.</summary>
    public void Show(Vector3 from, Vector3 to)
    {
        Vector3 back = (from - to).normalized;
        impact.transform.SetPositionAndRotation(to + back * 0.1f, Quaternion.LookRotation(back));
        glow.transform.position = to + back * 0.4f;
        if (!glow.enabled)
        {
            glow.enabled = true;
            foreach (LineRenderer line in lines) line.enabled = true;
            impact.Play();
            nextFlicker = 0f;
        }

        if (Time.time >= nextFlicker)
        {
            nextFlicker = Time.time + flickerTime;
            glow.intensity = brightness * Random.Range(0.7f, 1.1f);
            Vector3[] main = LightningBolt.Zigzag(from, to, jaggedness);
            Draw(0, main);
            Draw(1, LightningBolt.Zigzag(from, to, jaggedness * 2.4f));
            for (int i = 2; i < lines.Length; i++)
            {
                Vector3 root = main[Random.Range(1, main.Length - 1)];
                Vector3 tip = root - back * Random.Range(0.4f, 1.3f) + Random.insideUnitSphere * 0.8f;
                Draw(i, LightningBolt.Zigzag(root, tip, jaggedness));
            }
        }
        else
        {
            // Between two shapes the ends still follow the hand and the target.
            for (int i = 0; i < 2; i++)
            {
                lines[i].SetPosition(0, from);
                lines[i].SetPosition(lines[i].positionCount - 1, to);
            }
        }
    }

    public void Hide()
    {
        glow.enabled = false;
        foreach (LineRenderer line in lines) line.enabled = false;
        impact.Stop();
    }

    void Draw(int i, Vector3[] points)
    {
        lines[i].widthMultiplier = widths[i] * Random.Range(0.75f, 1.2f);
        lines[i].positionCount = points.Length;
        lines[i].SetPositions(points);
    }
}

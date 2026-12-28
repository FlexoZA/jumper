using UnityEngine;

/// <summary>Draws a jagged lightning bolt that flickers for a moment, with sparks where it lands.</summary>
public class LightningBolt : MonoBehaviour
{
    [Tooltip("The first line is the main bolt. The others are thinner side branches.")]
    public LineRenderer[] lines;
    public ParticleSystem impact;
    public Light flash;
    public float showTime = 0.32f;
    [Tooltip("How far the bolt zigzags, in metres.")]
    public float jaggedness = 0.32f;
    [Tooltip("Seconds between two shapes of the bolt.")]
    public float flickerTime = 0.045f;

    [Header("Sound")]
    [Tooltip("Sits at the hand that shoots the bolt.")]
    public AudioSource strikeSource;
    public SoundSet strikeSound;
    [Tooltip("Sits where the bolt lands.")]
    public AudioSource hitSource;
    public SoundSet hitSound;

    Vector3 start, end;
    float age, nextFlicker, flashIntensity;
    float[] widths;

    public void Strike(Vector3 from, Vector3 to)
    {
        start = from;
        end = to;
        flashIntensity = flash.intensity;
        widths = System.Array.ConvertAll(lines, line => line.widthMultiplier);

        Vector3 back = (from - to).normalized;
        impact.transform.SetPositionAndRotation(to + back * 0.1f, Quaternion.LookRotation(back));
        impact.Play();
        flash.transform.position = to + back * 0.4f;
        Redraw();

        strikeSource.transform.position = from;
        strikeSound.Play(strikeSource);
        hitSource.transform.position = to;
        hitSound.Play(hitSource);
        Destroy(gameObject, 1.5f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float left = Mathf.Clamp01(1f - age / showTime);
        flash.intensity = flashIntensity * left;
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i].enabled = left > 0f;
            lines[i].widthMultiplier = widths[i] * Mathf.Sqrt(left);
        }
        if (age > nextFlicker && left > 0f) Redraw();
    }

    void Redraw()
    {
        nextFlicker = age + flickerTime;
        Vector3[] main = Zigzag(start, end, jaggedness);
        lines[0].positionCount = main.Length;
        lines[0].SetPositions(main);

        for (int i = 1; i < lines.Length; i++)
        {
            Vector3 root = main[Random.Range(1, main.Length - 1)];
            Vector3 tip = root + (end - start).normalized * Random.Range(0.6f, 1.8f) + Random.insideUnitSphere * 1.1f;
            Vector3[] branch = Zigzag(root, tip, jaggedness * 0.5f);
            lines[i].positionCount = branch.Length;
            lines[i].SetPositions(branch);
        }
    }

    public static Vector3[] Zigzag(Vector3 from, Vector3 to, float amount)
    {
        int count = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(from, to) / 0.55f), 3, 40) + 1;
        Vector3[] points = new Vector3[count];
        Quaternion facing = Quaternion.LookRotation(to - from);
        for (int i = 0; i < count; i++)
        {
            float t = i / (count - 1f);
            Vector2 aside = Random.insideUnitCircle * amount * Mathf.Min(1f, Mathf.Min(t, 1f - t) * 6f);
            points[i] = Vector3.Lerp(from, to, t) + facing * new Vector3(aside.x, aside.y, 0f);
        }
        return points;
    }
}

using System.Collections;
using UnityEngine;

/// <summary>
/// The hole the brawler crawls out of. The ground cracks first, breaks open at the first burst,
/// and closes again after a while. It is only a picture: you can walk over it.
/// </summary>
public class CrawlHole : MonoBehaviour
{
    [Tooltip("Seconds until it closes.")]
    public float openTime = 7f;
    public float closeTime = 1.2f;

    [Header("References")]
    [Tooltip("The dark hole and the earth around it.")]
    public Transform opening;
    [Tooltip("Broken pieces of ground around the edge.")]
    public Transform[] pieces;
    public ParticleSystem dirt, dust;

    Vector3[] places;
    Quaternion[] turns;
    float open, wanted = 0.35f; // 1 is fully open

    void Awake()
    {
        places = new Vector3[pieces.Length];
        turns = new Quaternion[pieces.Length];
        for (int i = 0; i < pieces.Length; i++)
        {
            places[i] = pieces[i].localPosition;
            turns[i] = pieces[i].localRotation;
        }
        Show();
        StartCoroutine(Close());
    }

    /// <summary>A hand breaks through: 1 is his right one, -1 his left one.</summary>
    public void Burst(int side)
    {
        wanted = side > 0 ? 0.8f : 1f;
        foreach (ParticleSystem effect in new[] { dirt, dust })
        {
            effect.transform.localPosition = new Vector3(side * 0.4f, 0.1f, 0.35f);
            effect.Play(false);
        }
    }

    void Update()
    {
        open = Mathf.MoveTowards(open, wanted, Time.deltaTime * (wanted < 0.5f ? 1.4f : 9f));
        Show();
    }

    IEnumerator Close()
    {
        yield return new WaitForSeconds(openTime);
        enabled = false;
        for (float from = open; open > 0f; open -= from / closeTime * Time.deltaTime)
        {
            Show();
            yield return null;
        }
        Destroy(gameObject);
    }

    void Show()
    {
        float size = Mathf.Max(open, 0.001f);
        opening.localScale = new Vector3(size, 1f, size);
        for (int i = 0; i < pieces.Length; i++)
        {
            // The pieces lie flat in the ground at first, and tip up as it opens.
            pieces[i].localPosition = new Vector3(places[i].x * size, places[i].y - (1f - size) * 0.35f, places[i].z * size);
            pieces[i].localRotation = Quaternion.Slerp(Quaternion.Euler(0f, turns[i].eulerAngles.y, 0f), turns[i], size);
            pieces[i].localScale = Vector3.one * Mathf.Lerp(0.5f, 1f, size);
        }
    }
}

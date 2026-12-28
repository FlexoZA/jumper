using UnityEngine;

/// <summary>
/// A few versions of the same sound. Each time a random one is played, a little higher or lower,
/// so it does not sound like a machine.
/// </summary>
[System.Serializable]
public class SoundSet
{
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("How much the pitch may differ each time. 0.1 is 10 percent up or down.")]
    [Range(0f, 0.5f)] public float pitchVariation = 0.06f;

    int last = -1;

    public void Play(AudioSource source, float loudness = 1f)
    {
        if (source == null || clips == null || clips.Length == 0) return;

        // Never the same one twice in a row.
        int pick = Random.Range(0, clips.Length);
        if (pick == last) pick = (pick + 1) % clips.Length;
        last = pick;

        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clips[pick], volume * loudness);
    }
}

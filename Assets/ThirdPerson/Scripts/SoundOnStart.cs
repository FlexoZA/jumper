using UnityEngine;

/// <summary>Plays a sound as soon as the object appears. Used by the explosion.</summary>
public class SoundOnStart : MonoBehaviour
{
    public AudioSource source;
    public SoundSet sound;

    void Start() => sound.Play(source);
}

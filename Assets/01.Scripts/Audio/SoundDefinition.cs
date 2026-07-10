using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Sound Definition", fileName = "SoundDefinition")]
public sealed class SoundDefinition : ScriptableObject
{
    [SerializeField] private SoundId soundId;
    [SerializeField] private AudioChannel channel = AudioChannel.Sfx;
    [SerializeField] private AudioClip[] clips;
    [SerializeField, Range(0f, 1f)] private float volume = 1f;
    [SerializeField] private Vector2 pitchRange = Vector2.one;
    [SerializeField, Range(0f, 1f)] private float spatialBlend;

    public SoundId SoundId => soundId;
    public AudioChannel Channel => channel;
    public float Volume => volume;
    public float SpatialBlend => spatialBlend;

    public AudioClip GetClip()
    {
        if (clips == null || clips.Length == 0)
        {
            return null;
        }

        return clips[Random.Range(0, clips.Length)];
    }

    public float GetPitch()
    {
        float minPitch = Mathf.Min(pitchRange.x, pitchRange.y);
        float maxPitch = Mathf.Max(pitchRange.x, pitchRange.y);
        return Mathf.Approximately(minPitch, maxPitch) ? minPitch : Random.Range(minPitch, maxPitch);
    }
}

using UnityEngine;
using UnityEngine.Audio;

[CreateAssetMenu(menuName = "ToYourMemory/Audio Mixer Config", fileName = "AudioMixerConfig")]
public sealed class AudioMixerConfig : ScriptableObject
{
    public const string DefaultResourcePath = "Audio/AudioMixerConfig";
    public const string MasterVolumeParameter = "MasterVolumeDb";
    public const string BgmVolumeParameter = "BgmVolumeDb";
    public const string SfxVolumeParameter = "SfxVolumeDb";
    public const string UiVolumeParameter = "UiVolumeDb";
    public const string AmbienceVolumeParameter = "AmbienceVolumeDb";
    public const string VoiceVolumeParameter = "VoiceVolumeDb";
    public const string SceneMusicGainParameter = "SceneMusicGainDb";

    [SerializeField] private AudioMixer mixer;
    [SerializeField] private AudioMixerGroup masterGroup;
    [SerializeField] private AudioMixerGroup bgmGroup;
    [SerializeField] private AudioMixerGroup sfxGroup;
    [SerializeField] private AudioMixerGroup uiGroup;
    [SerializeField] private AudioMixerGroup ambienceGroup;
    [SerializeField] private AudioMixerGroup voiceGroup;
    [SerializeField] private AudioMixerGroup sceneMusicGroup;
    [SerializeField] private AudioMixerGroup cinematicGroup;

    public AudioMixer Mixer => mixer;
    public AudioMixerGroup MasterGroup => masterGroup;
    public AudioMixerGroup BgmGroup => bgmGroup;
    public AudioMixerGroup SfxGroup => sfxGroup;
    public AudioMixerGroup UiGroup => uiGroup;
    public AudioMixerGroup AmbienceGroup => ambienceGroup;
    public AudioMixerGroup VoiceGroup => voiceGroup;
    public AudioMixerGroup SceneMusicGroup => sceneMusicGroup;
    public AudioMixerGroup CinematicGroup => cinematicGroup;
}

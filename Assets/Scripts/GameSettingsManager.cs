using System;
using UnityEngine;
using UnityEngine.Audio;

public class GameSettingsManager : MonoBehaviour
{
    public static GameSettingsManager Instance { get; private set; }

    [Header("Optional Audio Mixer (Leave empty to use AudioListener/AudioSources)")]
    [SerializeField] private AudioMixer mainAudioMixer;
    [SerializeField] private string musicVolumeParam = "MusicVolume";
    [SerializeField] private string sfxVolumeParam = "SFXVolume";

    // Saved PlayerPrefs keys
    private const string MusicVolKey = "Settings_MusicVolume";
    private const string SFXVolKey = "Settings_SFXVolume";
    private const string SubtitlesKey = "Settings_SubtitlesEnabled";

    public float MusicVolume { get; private set; } = 0.8f;
    public float SFXVolume { get; private set; } = 0.8f;
    public bool SubtitlesEnabled { get; private set; } = true;

    public event Action<bool> OnSubtitlesChanged;
    public event Action<float, float> OnVolumeChanged;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadSettings();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void LoadSettings()
    {
        MusicVolume = PlayerPrefs.GetFloat(MusicVolKey, 0.8f);
        SFXVolume = PlayerPrefs.GetFloat(SFXVolKey, 0.8f);
        SubtitlesEnabled = PlayerPrefs.GetInt(SubtitlesKey, 1) == 1;

        ApplyAudioSettings();
        OnSubtitlesChanged?.Invoke(SubtitlesEnabled);
    }

    public void SetMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicVolKey, MusicVolume);
        PlayerPrefs.Save();
        ApplyAudioSettings();
        OnVolumeChanged?.Invoke(MusicVolume, SFXVolume);
    }

    public void SetSFXVolume(float value)
    {
        SFXVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SFXVolKey, SFXVolume);
        PlayerPrefs.Save();
        ApplyAudioSettings();
        OnVolumeChanged?.Invoke(MusicVolume, SFXVolume);
    }

    public void SetSubtitlesEnabled(bool isEnabled)
    {
        SubtitlesEnabled = isEnabled;
        PlayerPrefs.SetInt(SubtitlesKey, isEnabled ? 1 : 0);
        PlayerPrefs.Save();
        OnSubtitlesChanged?.Invoke(SubtitlesEnabled);
    }

    private void ApplyAudioSettings()
    {
        // 1. If using a Unity AudioMixer
        if (mainAudioMixer != null)
        {
            float musicDb = MusicVolume > 0.001f ? Mathf.Log10(MusicVolume) * 20f : -80f;
            float sfxDb = SFXVolume > 0.001f ? Mathf.Log10(SFXVolume) * 20f : -80f;
            mainAudioMixer.SetFloat(musicVolumeParam, musicDb);
            mainAudioMixer.SetFloat(sfxVolumeParam, sfxDb);
        }

        // // 2. Direct fallback for AudioManager / AudioSources in the scene
        // if (AudioManager.Instance != null)
        // {
        //     if (AudioManager.Instance.bgmSource != null)
        //         AudioManager.Instance.bgmSource.volume = MusicVolume;
        //     if (AudioManager.Instance.sfxSource != null)
        //         AudioManager.Instance.sfxSource.volume = SFXVolume;
        // }
    }
}
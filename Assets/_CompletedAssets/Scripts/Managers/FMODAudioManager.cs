using UnityEngine;
using FMOD.Studio;
using FMODUnity;

/// <summary>
/// Manages persistent FMOD background music, Mixer Bus volume/mute settings,
/// and the Pause lowpass snapshot across scene reloads.
/// </summary>
public class FMODAudioManager : MonoBehaviour
{
    public const string MasterBusPath = "bus:/";
    public const string MusicBusPath = "bus:/Music";
    public const string SfxBusPath = "bus:/SFX";

    public const string PrefAudioEnabled = "FMOD_AudioEnabled";
    public const string PrefMusicVolume = "FMOD_MusicVolume";
    public const string PrefSfxVolume = "FMOD_SfxVolume";

    public static FMODAudioManager Instance { get; private set; }

    [Header("FMOD Events & Snapshots")]
    public EventReference bgmEvent;
    public EventReference pausedSnapshotEvent;

    public bool IsAudioEnabled { get; private set; } = true;
    public float MusicVolume { get; private set; } = 1f;
    public float SfxVolume { get; private set; } = 1f;
    public bool IsPaused { get; private set; }

    public EventInstance BgmInstance => bgmInstance;
    public EventInstance PausedSnapshotInstance => pausedSnapshotInstance;

    private Bus masterBus;
    private Bus musicBus;
    private Bus sfxBus;
    private bool busesInitialized;

    private EventInstance bgmInstance;
    private EventInstance pausedSnapshotInstance;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        InitializeBuses();
        LoadSettings();
        ApplyAllSettings();
    }

    void Start()
    {
        StartBackgroundMusic();
    }

    void OnDestroy()
    {
        if (Instance != this)
        {
            return;
        }

        if (bgmInstance.isValid())
        {
            bgmInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            bgmInstance.release();
            bgmInstance.clearHandle();
        }

        if (pausedSnapshotInstance.isValid())
        {
            pausedSnapshotInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            pausedSnapshotInstance.release();
            pausedSnapshotInstance.clearHandle();
        }

        Instance = null;
    }

    private void InitializeBuses()
    {
        if (busesInitialized)
        {
            return;
        }

        masterBus = RuntimeManager.GetBus(MasterBusPath);
        musicBus = RuntimeManager.GetBus(MusicBusPath);
        sfxBus = RuntimeManager.GetBus(SfxBusPath);
        busesInitialized = true;
    }

    private void LoadSettings()
    {
        IsAudioEnabled = PlayerPrefs.GetInt(PrefAudioEnabled, 1) == 1;
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusicVolume, 1f));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVolume, 1f));
    }

    public void StartBackgroundMusic()
    {
        if (bgmEvent.IsNull)
        {
            return;
        }

        if (bgmInstance.isValid())
        {
            bgmInstance.getPlaybackState(out PLAYBACK_STATE state);
            if (state == PLAYBACK_STATE.PLAYING || state == PLAYBACK_STATE.STARTING)
            {
                return;
            }
            bgmInstance.release();
            bgmInstance.clearHandle();
        }

        bgmInstance = RuntimeManager.CreateInstance(bgmEvent);
        bgmInstance.start();
    }

    public void SetAudioEnabled(bool enabled)
    {
        IsAudioEnabled = enabled;
        PlayerPrefs.SetInt(PrefAudioEnabled, enabled ? 1 : 0);
        PlayerPrefs.Save();

        InitializeBuses();
        masterBus.setMute(!enabled);
    }

    public void SetMusicVolume(float volume)
    {
        MusicVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefMusicVolume, MusicVolume);
        PlayerPrefs.Save();

        InitializeBuses();
        musicBus.setVolume(MusicVolume);
    }

    public void SetSfxVolume(float volume)
    {
        SfxVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefSfxVolume, SfxVolume);
        PlayerPrefs.Save();

        InitializeBuses();
        sfxBus.setVolume(SfxVolume);
    }

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        if (pausedSnapshotEvent.IsNull)
        {
            return;
        }

        if (paused)
        {
            if (pausedSnapshotInstance.isValid())
            {
                pausedSnapshotInstance.getPlaybackState(out PLAYBACK_STATE state);
                if (state == PLAYBACK_STATE.PLAYING || state == PLAYBACK_STATE.STARTING)
                {
                    return;
                }
                pausedSnapshotInstance.release();
                pausedSnapshotInstance.clearHandle();
            }

            pausedSnapshotInstance = RuntimeManager.CreateInstance(pausedSnapshotEvent);
            pausedSnapshotInstance.start();
        }
        else if (pausedSnapshotInstance.isValid())
        {
            pausedSnapshotInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            pausedSnapshotInstance.release();
            pausedSnapshotInstance.clearHandle();
        }
    }

    public void ApplyAllSettings()
    {
        InitializeBuses();
        masterBus.setMute(!IsAudioEnabled);
        musicBus.setVolume(MusicVolume);
        sfxBus.setVolume(SfxVolume);
    }
}

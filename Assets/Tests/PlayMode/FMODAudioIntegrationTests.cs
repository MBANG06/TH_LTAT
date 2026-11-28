using System;
using System.Collections;
using System.Collections.Generic;
using CompleteProject;
using FMOD;
using FMOD.Studio;
using FMODUnity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

public class FMODAudioIntegrationTests
{
    private const string CompleteGameSceneName = "Complete-Game";

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        PlayerPrefs.SetInt(FMODAudioManager.PrefAudioEnabled, 1);
        PlayerPrefs.SetFloat(FMODAudioManager.PrefMusicVolume, 1f);
        PlayerPrefs.SetFloat(FMODAudioManager.PrefSfxVolume, 1f);
        PlayerPrefs.Save();

        if (FMODAudioManager.Instance != null)
        {
            UnityEngine.Object.Destroy(FMODAudioManager.Instance.gameObject);
            yield return null;
        }

        SceneManager.LoadScene(0);
        yield return WaitForBankAndSceneReady();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        if (FMODAudioManager.Instance != null)
        {
            FMODAudioManager.Instance.SetPaused(false);
            FMODAudioManager.Instance.SetAudioEnabled(true);
            FMODAudioManager.Instance.SetMusicVolume(1f);
            FMODAudioManager.Instance.SetSfxVolume(1f);
        }
        yield return null;
    }

    private IEnumerator WaitForBankAndSceneReady()
    {
        float timeout = 10f;
        float elapsed = 0f;
        while ((!RuntimeManager.HasBankLoaded("Master") || SceneManager.GetActiveScene().name != CompleteGameSceneName) && elapsed < timeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
        yield return null;
    }

    private static bool TryExtractFirstChannelMetrics(ChannelGroup rootGroup, out float pitch, out float volume)
    {
        pitch = 1f;
        volume = 1f;
        if (!rootGroup.hasHandle()) return false;

        if (rootGroup.getNumChannels(out int numChannels) == RESULT.OK && numChannels > 0)
        {
            if (rootGroup.getChannel(0, out Channel ch) == RESULT.OK && ch.hasHandle())
            {
                ch.getPitch(out pitch);
                ch.getVolume(out volume);
                return true;
            }
        }

        if (rootGroup.getNumGroups(out int numGroups) == RESULT.OK)
        {
            for (int i = 0; i < numGroups; i++)
            {
                if (rootGroup.getGroup(i, out ChannelGroup subGroup) == RESULT.OK)
                {
                    if (TryExtractFirstChannelMetrics(subGroup, out pitch, out volume))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private IEnumerator MeasureEventChannelMetrics(EventInstance instance, Action<bool, float, float> onResult)
    {
        bool found = false;
        float pitch = 1f;
        float volume = 1f;

        for (int attempt = 0; attempt < 15; attempt++)
        {
            RuntimeManager.StudioSystem.flushCommands();
            RuntimeManager.CoreSystem.update();

            if (instance.isValid() && instance.getChannelGroup(out ChannelGroup cg) == RESULT.OK)
            {
                if (TryExtractFirstChannelMetrics(cg, out pitch, out volume))
                {
                    found = true;
                    break;
                }
            }
            yield return null;
        }

        onResult(found, pitch, volume);
    }

    [UnityTest]
    public IEnumerator Test01_SceneSetupAndFMODAssetsValid()
    {
        Assert.IsTrue(RuntimeManager.HasBankLoaded("Master"), "Master bank should be loaded.");

        var unityListeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        Assert.AreEqual(0, unityListeners.Length, "Unity AudioListener should be removed from scene.");

        var studioListeners = UnityEngine.Object.FindObjectsByType<StudioListener>(FindObjectsSortMode.None);
        Assert.AreEqual(1, studioListeners.Length, "Exactly one FMOD StudioListener should exist in scene.");

        var player = GameObject.FindGameObjectWithTag("Player");
        Assert.IsNotNull(player, "Player object should exist in Complete-Game scene.");
        Assert.AreEqual(player, studioListeners[0].AttenuationObject, "StudioListener AttenuationObject should be Player.");

        string[] twoDEvents =
        {
            "event:/Music/BackgroundMusic",
            "event:/SFX/Player/Shoot",
            "event:/SFX/Player/Hurt",
            "event:/SFX/Player/Death",
        };
        foreach (string path in twoDEvents)
        {
            var res = RuntimeManager.StudioSystem.getEvent(path, out EventDescription desc);
            Assert.AreEqual(RESULT.OK, res, $"Event should exist: {path}");
            desc.is3D(out bool is3D);
            Assert.IsFalse(is3D, $"Expected 2D event: {path}");
        }

        string[] threeDEvents =
        {
            "event:/SFX/Enemy/Hellephant/Hurt",
            "event:/SFX/Enemy/Hellephant/Death",
            "event:/SFX/Enemy/ZomBear/Hurt",
            "event:/SFX/Enemy/ZomBear/Death",
            "event:/SFX/Enemy/ZomBunny/Hurt",
            "event:/SFX/Enemy/ZomBunny/Death",
        };
        foreach (string path in threeDEvents)
        {
            var res = RuntimeManager.StudioSystem.getEvent(path, out EventDescription desc);
            Assert.AreEqual(RESULT.OK, res, $"Event should exist: {path}");
            desc.is3D(out bool is3D);
            Assert.IsTrue(is3D, $"Expected 3D spatialized event: {path}");
        }

        Assert.AreEqual(RESULT.OK, RuntimeManager.StudioSystem.getEvent("snapshot:/Paused", out _), "Paused snapshot should exist.");
        Assert.AreEqual(RESULT.OK, RuntimeManager.StudioSystem.getBus("bus:/", out _), "Master bus should exist.");
        Assert.AreEqual(RESULT.OK, RuntimeManager.StudioSystem.getBus("bus:/Music", out _), "Music bus should exist.");
        Assert.AreEqual(RESULT.OK, RuntimeManager.StudioSystem.getBus("bus:/SFX", out _), "SFX bus should exist.");
        yield return null;
    }

    [UnityTest]
    public IEnumerator Test02_BackgroundMusicLoopsAndPersistsOnRestart()
    {
        var mgr = FMODAudioManager.Instance;
        Assert.IsNotNull(mgr, "FMODAudioManager.Instance should exist.");

        RuntimeManager.StudioSystem.flushCommands();
        yield return null;

        mgr.BgmInstance.getPlaybackState(out PLAYBACK_STATE state);
        Assert.IsTrue(state == PLAYBACK_STATE.PLAYING || state == PLAYBACK_STATE.STARTING, $"BGM should be playing, was {state}");

        mgr.BgmInstance.getDescription(out EventDescription bgmDesc);
        bgmDesc.isOneshot(out bool isOneshot);
        Assert.IsFalse(isOneshot, "BGM event must be looping (isOneshot == false).");

        mgr.BgmInstance.getTimelinePosition(out int pos1);
        yield return new WaitForSecondsRealtime(0.35f);
        RuntimeManager.StudioSystem.flushCommands();
        mgr.BgmInstance.getTimelinePosition(out int pos2);
        Assert.Greater(pos2, pos1, $"BGM timeline position should advance (pos1={pos1}, pos2={pos2}).");

        // Reload level and confirm the same FMODAudioManager survives without interruption
        SceneManager.LoadScene(0);
        yield return WaitForBankAndSceneReady();

        Assert.AreSame(mgr, FMODAudioManager.Instance, "FMODAudioManager should persist across SceneManager.LoadScene(0).");
        var allMgrs = UnityEngine.Object.FindObjectsByType<FMODAudioManager>(FindObjectsSortMode.None);
        Assert.AreEqual(1, allMgrs.Length, "Only one FMODAudioManager instance should exist after reload.");

        FMODAudioManager.Instance.BgmInstance.getPlaybackState(out PLAYBACK_STATE stateAfterReload);
        Assert.IsTrue(stateAfterReload == PLAYBACK_STATE.PLAYING || stateAfterReload == PLAYBACK_STATE.STARTING,
            $"BGM should remain playing after reload, was {stateAfterReload}");
    }

    [UnityTest]
    public IEnumerator Test03_PlayerSfxAndVariation()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        Assert.IsNotNull(player);
        var playerHealth = player.GetComponent<PlayerHealth>();
        var playerShooting = player.GetComponentInChildren<PlayerShooting>();
        Assert.IsNotNull(playerHealth);
        Assert.IsNotNull(playerShooting);
        Assert.IsFalse(playerHealth.hurtEvent.IsNull, "PlayerHealth.hurtEvent must be assigned.");
        Assert.IsFalse(playerHealth.deathEvent.IsNull, "PlayerHealth.deathEvent must be assigned.");
        Assert.IsFalse(playerShooting.shootEvent.IsNull, "PlayerShooting.shootEvent must be assigned.");

        // Fire Shoot 12 times and measure runtime FMOD Core Channel pitch values
        var distinctPitches = new HashSet<int>();
        var measuredPitches = new List<float>();

        for (int i = 0; i < 12; i++)
        {
            playerShooting.Shoot();
            bool got = false;
            float p = 1f;
            float v = 1f;
            yield return MeasureEventChannelMetrics(playerShooting.LastShootInstance, (ok, pitch, vol) =>
            {
                got = ok;
                p = pitch;
                v = vol;
            });
            Assert.IsTrue(got, $"Should read live FMOD Core Channel metrics for Shoot #{i + 1}");
            measuredPitches.Add(p);
            distinctPitches.Add(Mathf.RoundToInt(p * 10000f));
            yield return null;
        }

        Debug.Log($"[Evidence][PlayerShoot] Measured 12 pitches: {string.Join(", ", measuredPitches)} (distinct={distinctPitches.Count})");
        Assert.GreaterOrEqual(distinctPitches.Count, 2, "Player Shoot SFX must vary in pitch across triggers.");

        // Hurt SFX
        playerHealth.TakeDamage(10);
        RuntimeManager.StudioSystem.flushCommands();
        Assert.IsTrue(playerHealth.LastHurtInstance.isValid(), "Player Hurt EventInstance should be valid after TakeDamage.");
        playerHealth.LastHurtInstance.getPlaybackState(out PLAYBACK_STATE hurtState);
        Assert.IsTrue(hurtState == PLAYBACK_STATE.PLAYING || hurtState == PLAYBACK_STATE.STARTING,
            $"Player Hurt should be playing, was {hurtState}");

        // Lethal damage -> Hurt must stop and Death must play
        playerHealth.TakeDamage(200);
        RuntimeManager.StudioSystem.flushCommands();
        Assert.IsFalse(playerHealth.LastHurtInstance.isValid(), "Player Hurt handle should be stopped and cleared on Death.");
        playerHealth.LastDeathInstance.getPlaybackState(out PLAYBACK_STATE deathState);
        Assert.IsTrue(deathState == PLAYBACK_STATE.PLAYING || deathState == PLAYBACK_STATE.STARTING,
            $"Player Death should be playing, was {deathState}");
    }

    [UnityTest]
    public IEnumerator Test04_AllThreeEnemiesSfx3DAndVariation()
    {
        var managers = UnityEngine.Object.FindObjectsByType<EnemyManager>(FindObjectsSortMode.None);
        var prefabsByName = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        foreach (var em in managers)
        {
            if (em.enemy != null && !prefabsByName.ContainsKey(em.enemy.name))
            {
                prefabsByName[em.enemy.name] = em.enemy;
            }
        }

        string[] expectedEnemies = { "Hellephant", "ZomBear", "ZomBunny" };
        var player = GameObject.FindGameObjectWithTag("Player");
        Vector3 spawnPos = player.transform.position + new Vector3(2f, 0f, 2f);

        foreach (string enemyName in expectedEnemies)
        {
            Assert.IsTrue(prefabsByName.ContainsKey(enemyName), $"EnemyManager prefab not found in scene for {enemyName}");
            var enemyGo = UnityEngine.Object.Instantiate(prefabsByName[enemyName], spawnPos, Quaternion.identity);
            Assert.IsNull(enemyGo.GetComponent<VolumeHandler>(), $"{enemyName} should not have legacy VolumeHandler.");

            var eh = enemyGo.GetComponent<EnemyHealth>();
            Assert.IsNotNull(eh, $"{enemyName} missing EnemyHealth.");
            Assert.IsFalse(eh.hurtEvent.IsNull, $"{enemyName} hurtEvent is null.");
            Assert.IsFalse(eh.deathEvent.IsNull, $"{enemyName} deathEvent is null.");

            var distinctPitches = new HashSet<int>();
            var measuredPitches = new List<float>();

            for (int i = 0; i < 8; i++)
            {
                eh.currentHealth = 100;
                eh.TakeDamage(10, spawnPos);
                bool got = false;
                float p = 1f;
                float v = 1f;
                yield return MeasureEventChannelMetrics(eh.LastHurtInstance, (ok, pitch, vol) =>
                {
                    got = ok;
                    p = pitch;
                    v = vol;
                });
                Assert.IsTrue(got, $"{enemyName} Hurt #{i + 1} should expose live FMOD Channel metrics.");
                measuredPitches.Add(p);
                distinctPitches.Add(Mathf.RoundToInt(p * 10000f));
            }

            Debug.Log($"[Evidence][Enemy:{enemyName}] Measured 8 Hurt pitches: {string.Join(", ", measuredPitches)} (distinct={distinctPitches.Count})");
            Assert.GreaterOrEqual(distinctPitches.Count, 2, $"{enemyName} Hurt SFX must vary across triggers.");

            // Lethal damage -> Hurt stops, Death plays
            eh.TakeDamage(500, spawnPos);
            RuntimeManager.StudioSystem.flushCommands();
            Assert.IsFalse(eh.LastHurtInstance.isValid(), $"{enemyName} Hurt instance should be stopped & cleared on Death.");
            eh.LastDeathInstance.getPlaybackState(out PLAYBACK_STATE deathState);
            Assert.IsTrue(deathState == PLAYBACK_STATE.PLAYING || deathState == PLAYBACK_STATE.STARTING,
                $"{enemyName} Death should be playing, was {deathState}");

            UnityEngine.Object.Destroy(enemyGo);
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator Test05_SoundSettingsUIAndPauseSnapshot()
    {
        var pauseMgr = UnityEngine.Object.FindFirstObjectByType<PauseManager>();
        Assert.IsNotNull(pauseMgr, "PauseManager should exist in scene.");

        var audioToggle = pauseMgr.audioToggle;
        var musicSlider = pauseMgr.musicSlider;
        var effectsSlider = pauseMgr.effectsSlider;

        Assert.IsNotNull(audioToggle, "PauseManager.audioToggle must be wired.");
        Assert.IsNotNull(musicSlider, "PauseManager.musicSlider must be wired.");
        Assert.IsNotNull(effectsSlider, "PauseManager.effectsSlider must be wired.");
        Assert.AreEqual(0f, musicSlider.minValue, 0.001f);
        Assert.AreEqual(1f, musicSlider.maxValue, 0.001f);
        Assert.AreEqual(0f, effectsSlider.minValue, 0.001f);
        Assert.AreEqual(1f, effectsSlider.maxValue, 0.001f);

        var masterBus = RuntimeManager.GetBus(FMODAudioManager.MasterBusPath);
        var musicBus = RuntimeManager.GetBus(FMODAudioManager.MusicBusPath);
        var sfxBus = RuntimeManager.GetBus(FMODAudioManager.SfxBusPath);

        // Music slider -> bus:/Music
        musicSlider.value = 0.35f;
        RuntimeManager.StudioSystem.flushCommands();
        musicBus.getVolume(out float musicVol);
        Assert.AreEqual(0.35f, musicVol, 0.02f, "bus:/Music volume should track MusicSlider.");
        Assert.AreEqual(0.35f, PlayerPrefs.GetFloat(FMODAudioManager.PrefMusicVolume), 0.02f);

        // Effects slider -> bus:/SFX
        effectsSlider.value = 0.25f;
        RuntimeManager.StudioSystem.flushCommands();
        sfxBus.getVolume(out float sfxVol);
        Assert.AreEqual(0.25f, sfxVol, 0.02f, "bus:/SFX volume should track EffectsSlider.");
        Assert.AreEqual(0.25f, PlayerPrefs.GetFloat(FMODAudioManager.PrefSfxVolume), 0.02f);

        // Audio toggle -> bus:/ mute
        audioToggle.isOn = false;
        RuntimeManager.StudioSystem.flushCommands();
        masterBus.getMute(out bool muted);
        Assert.IsTrue(muted, "Master bus should be muted when AudioToggle is off.");

        audioToggle.isOn = true;
        RuntimeManager.StudioSystem.flushCommands();
        masterBus.getMute(out bool mutedAfterRestore);
        Assert.IsFalse(mutedAfterRestore, "Master bus should be unmuted when AudioToggle is on.");

        // Pause -> Lowpass snapshot starts; Unpause -> snapshot stops
        pauseMgr.Pause();
        RuntimeManager.StudioSystem.flushCommands();
        Assert.AreEqual(0f, Time.timeScale, 0.001f);
        FMODAudioManager.Instance.PausedSnapshotInstance.getPlaybackState(out PLAYBACK_STATE snapStatePaused);
        Assert.IsTrue(snapStatePaused == PLAYBACK_STATE.PLAYING || snapStatePaused == PLAYBACK_STATE.STARTING,
            $"snapshot:/Paused should be active when paused, was {snapStatePaused}");

        pauseMgr.Pause();
        RuntimeManager.StudioSystem.flushCommands();
        Assert.AreEqual(1f, Time.timeScale, 0.001f);
        Assert.IsFalse(FMODAudioManager.Instance.PausedSnapshotInstance.isValid(),
            "snapshot:/Paused should be stopped and released when unpaused.");

        Debug.Log($"[Evidence][SoundSettings] MusicBusVol={musicVol:F2}, SfxBusVol={sfxVol:F2}, MuteToggled={muted}-> {mutedAfterRestore}, PauseSnapshot={snapStatePaused}");
        yield return null;
    }
}

using System.Collections.Generic;
using System.IO;
using CompleteProject;
using FMODUnity;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Configures FMOD Unity settings, refreshes banks, wires EventReferences on prefabs,
/// and configures Complete-Game.unity and Build Settings.
/// </summary>
public static class FMODSurvivorSetup
{
    private const string ScenePath = "Assets/_CompletedAssets/Scenes/Complete-Game.unity";
    private const string PlayerPrefabPath = "Assets/_CompletedAssets/Prefabs/Player.prefab";
    private const string HellephantPrefabPath = "Assets/_CompletedAssets/Prefabs/Hellephant.prefab";
    private const string ZomBearPrefabPath = "Assets/_CompletedAssets/Prefabs/ZomBear.prefab";
    private const string ZomBunnyPrefabPath = "Assets/_CompletedAssets/Prefabs/ZomBunny.prefab";

    [MenuItem("Tools/FMOD Survivor/Apply Full Setup")]
    public static void ApplyFullSetup()
    {
        ConfigureFMODSettingsAndBanks();
        ConfigurePrefabs();
        ConfigureScene();
        ConfigureBuildSettings();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[FMODSurvivorSetup] Full setup completed successfully.");
    }

    private static void ConfigureFMODSettingsAndBanks()
    {
        var settings = Settings.Instance;
        settings.HasSourceProject = true;
        settings.HasPlatforms = true;
        settings.SourceProjectPath = "FMODProject/SurvivorShooter.fspro";
        settings.SourceBankPath = "FMODProject/Build";
        settings.ImportType = ImportType.StreamingAssets;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();

        EventManager.RefreshBanks();
        EventManager.CopyToStreamingAssets(EditorUserBuildSettings.activeBuildTarget);
        AssetDatabase.Refresh();
    }

    private static EventReference FindEventRequired(string path)
    {
        var evRef = EventReference.Find(path);
        if (evRef.IsNull)
        {
            Debug.LogError($"[FMODSurvivorSetup] Could not resolve FMOD EventReference: {path}");
        }
        return evRef;
    }

    private static void ConfigurePrefabs()
    {
        // Player prefab
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            var health = root.GetComponent<PlayerHealth>();
            if (health != null)
            {
                health.hurtEvent = FindEventRequired("event:/SFX/Player/Hurt");
                health.deathEvent = FindEventRequired("event:/SFX/Player/Death");
            }
            var shooting = root.GetComponentInChildren<PlayerShooting>(true);
            if (shooting != null)
            {
                shooting.shootEvent = FindEventRequired("event:/SFX/Player/Shoot");
            }
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // Hellephant prefab
        ConfigureEnemyPrefab(
            HellephantPrefabPath,
            "event:/SFX/Enemy/Hellephant/Hurt",
            "event:/SFX/Enemy/Hellephant/Death",
            removeVolumeHandler: false);

        // ZomBear prefab
        ConfigureEnemyPrefab(
            ZomBearPrefabPath,
            "event:/SFX/Enemy/ZomBear/Hurt",
            "event:/SFX/Enemy/ZomBear/Death",
            removeVolumeHandler: true);

        // ZomBunny prefab
        ConfigureEnemyPrefab(
            ZomBunnyPrefabPath,
            "event:/SFX/Enemy/ZomBunny/Hurt",
            "event:/SFX/Enemy/ZomBunny/Death",
            removeVolumeHandler: true);
    }

    private static void ConfigureEnemyPrefab(string prefabPath, string hurtPath, string deathPath, bool removeVolumeHandler)
    {
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        var health = root.GetComponent<EnemyHealth>();
        if (health != null)
        {
            health.hurtEvent = FindEventRequired(hurtPath);
            health.deathEvent = FindEventRequired(deathPath);
        }

        if (removeVolumeHandler)
        {
            var vh = root.GetComponent<VolumeHandler>();
            if (vh != null)
            {
                Object.DestroyImmediate(vh, true);
            }
        }

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void ConfigureScene()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 1. MainCamera: replace AudioListener with FMOD StudioListener + AttenuationObject = Player
        var mainCam = GameObject.FindGameObjectWithTag("MainCamera");
        var player = GameObject.FindGameObjectWithTag("Player");
        if (mainCam != null)
        {
            var unityListener = mainCam.GetComponent<AudioListener>();
            if (unityListener != null)
            {
                Object.DestroyImmediate(unityListener);
            }

            var studioListener = mainCam.GetComponent<StudioListener>();
            if (studioListener == null)
            {
                studioListener = mainCam.AddComponent<StudioListener>();
            }
            if (player != null)
            {
                studioListener.AttenuationObject = player;
            }
            EditorUtility.SetDirty(mainCam);
        }

        // 2. BackgroundMusic -> FMODAudioManager
        var bgmGo = GameObject.Find("BackgroundMusic");
        if (bgmGo == null)
        {
            bgmGo = new GameObject("BackgroundMusic");
        }
        var audioMgr = bgmGo.GetComponent<FMODAudioManager>();
        if (audioMgr == null)
        {
            audioMgr = bgmGo.AddComponent<FMODAudioManager>();
        }
        audioMgr.bgmEvent = FindEventRequired("event:/Music/BackgroundMusic");
        audioMgr.pausedSnapshotEvent = FindEventRequired("snapshot:/Paused");
        EditorUtility.SetDirty(bgmGo);

        // 3. MenuCanvas (PauseManager) + Sound Settings UI
        var pauseMgr = Object.FindFirstObjectByType<PauseManager>(FindObjectsInactive.Include);
        if (pauseMgr == null)
        {
            Debug.LogError("[FMODSurvivorSetup] PauseManager not found in scene!");
        }
        else
        {
            var panel = pauseMgr.transform.Find("PausePanel");
            var audioToggle = panel != null ? panel.Find("AudioToggle")?.GetComponent<Toggle>() : null;
            var musicSlider = panel != null ? panel.Find("MusicSlider")?.GetComponent<Slider>() : null;
            var effectsSlider = panel != null ? panel.Find("EffectsSlider")?.GetComponent<Slider>() : null;

            pauseMgr.audioToggle = audioToggle;
            pauseMgr.musicSlider = musicSlider;
            pauseMgr.effectsSlider = effectsSlider;

            if (audioToggle != null)
            {
                ClearPersistentListeners(audioToggle.onValueChanged);
                audioToggle.isOn = true;
                UnityEventTools.AddPersistentListener(audioToggle.onValueChanged, pauseMgr.OnAudioToggleChanged);
                EditorUtility.SetDirty(audioToggle);
            }
            else Debug.LogError("[FMODSurvivorSetup] AudioToggle not found!");

            if (musicSlider != null)
            {
                ClearPersistentListeners(musicSlider.onValueChanged);
                musicSlider.minValue = 0f;
                musicSlider.maxValue = 1f;
                musicSlider.value = 1f;
                UnityEventTools.AddPersistentListener(musicSlider.onValueChanged, pauseMgr.OnMusicVolumeChanged);
                EditorUtility.SetDirty(musicSlider);
            }
            else Debug.LogError("[FMODSurvivorSetup] MusicSlider not found!");

            if (effectsSlider != null)
            {
                ClearPersistentListeners(effectsSlider.onValueChanged);
                effectsSlider.minValue = 0f;
                effectsSlider.maxValue = 1f;
                effectsSlider.value = 1f;
                UnityEventTools.AddPersistentListener(effectsSlider.onValueChanged, pauseMgr.OnEffectsVolumeChanged);
                EditorUtility.SetDirty(effectsSlider);
            }
            else Debug.LogError("[FMODSurvivorSetup] EffectsSlider not found!");

            EditorUtility.SetDirty(pauseMgr);
        }

        // Clean any leftover scene-level overrides on Player/Enemies that might keep old prefab state
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void ClearPersistentListeners(UnityEventBase unityEvent)
    {
        for (int i = unityEvent.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEventTools.RemovePersistentListener(unityEvent, i);
        }
    }

    private static void ConfigureBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(ScenePath, true)
        };
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}

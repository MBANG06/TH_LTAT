using UnityEngine;
using System.Collections;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class PauseManager : MonoBehaviour {

	[Header("Sound Settings UI")]
	public Toggle audioToggle;
	public Slider musicSlider;
	public Slider effectsSlider;

	Canvas canvas;

	void Start()
	{
		canvas = GetComponent<Canvas>();

		if (audioToggle == null)
		{
			var t = transform.Find("PausePanel/AudioToggle");
			if (t != null) audioToggle = t.GetComponent<Toggle>();
		}
		if (musicSlider == null)
		{
			var t = transform.Find("PausePanel/MusicSlider");
			if (t != null) musicSlider = t.GetComponent<Slider>();
		}
		if (effectsSlider == null)
		{
			var t = transform.Find("PausePanel/EffectsSlider");
			if (t != null) effectsSlider = t.GetComponent<Slider>();
		}

		Time.timeScale = 1f;
		SyncUIFromAudioManager();
		if (FMODAudioManager.Instance != null)
		{
			FMODAudioManager.Instance.SetPaused(false);
		}
	}

	public void SyncUIFromAudioManager()
	{
		var audioMgr = FMODAudioManager.Instance;
		if (audioMgr == null) return;

		if (audioToggle != null)
		{
			audioToggle.SetIsOnWithoutNotify(audioMgr.IsAudioEnabled);
		}
		if (musicSlider != null)
		{
			musicSlider.minValue = 0f;
			musicSlider.maxValue = 1f;
			musicSlider.SetValueWithoutNotify(audioMgr.MusicVolume);
		}
		if (effectsSlider != null)
		{
			effectsSlider.minValue = 0f;
			effectsSlider.maxValue = 1f;
			effectsSlider.SetValueWithoutNotify(audioMgr.SfxVolume);
		}
	}

	void Update()
	{
		if (Input.GetKeyDown(KeyCode.Escape))
		{
			canvas.enabled = !canvas.enabled;
			Pause();
		}
	}

	public void Pause()
	{
		Time.timeScale = Time.timeScale == 0 ? 1 : 0;
		Lowpass ();
	}

	void Lowpass()
	{
		if (FMODAudioManager.Instance != null)
		{
			FMODAudioManager.Instance.SetPaused(Time.timeScale == 0f);
		}
	}

	public void OnAudioToggleChanged(bool isOn)
	{
		if (FMODAudioManager.Instance != null)
		{
			FMODAudioManager.Instance.SetAudioEnabled(isOn);
		}
	}

	public void OnMusicVolumeChanged(float value)
	{
		if (FMODAudioManager.Instance != null)
		{
			FMODAudioManager.Instance.SetMusicVolume(value);
		}
	}

	public void OnEffectsVolumeChanged(float value)
	{
		if (FMODAudioManager.Instance != null)
		{
			FMODAudioManager.Instance.SetSfxVolume(value);
		}
	}

	void OnDestroy()
	{
		if (Time.timeScale == 0f)
		{
			Time.timeScale = 1f;
		}
		if (FMODAudioManager.Instance != null)
		{
			FMODAudioManager.Instance.SetPaused(false);
		}
	}

	public void Quit()
	{
		#if UNITY_EDITOR 
		EditorApplication.isPlaying = false;
		#else 
		Application.Quit();
		#endif
	}
}

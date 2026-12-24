using UnityEngine;

public static class GameSettings
{
    const string VolumeKey = "settings.volume";
    const string NatureKey = "settings.nature";
    const string SensitivityKey = "settings.sensitivity";

    public static float Volume { get; private set; } = 1f;
    public static float Nature { get; private set; } = 1f;
    public static float Sensitivity { get; private set; } = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Load()
    {
        Volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
        Nature = PlayerPrefs.GetFloat(NatureKey, 1f);
        Sensitivity = PlayerPrefs.GetFloat(SensitivityKey, 1f);
        AudioListener.volume = Volume;
    }

    public static void SetVolume(float value)
    {
        Volume = Mathf.Clamp01(value);
        AudioListener.volume = Volume;
        PlayerPrefs.SetFloat(VolumeKey, Volume);
    }

    public static void SetNature(float value)
    {
        Nature = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(NatureKey, Nature);
    }

    public static void SetSensitivity(float value)
    {
        Sensitivity = Mathf.Clamp(value, 0.1f, 3f);
        PlayerPrefs.SetFloat(SensitivityKey, Sensitivity);
    }

    public static void Save() => PlayerPrefs.Save();
}
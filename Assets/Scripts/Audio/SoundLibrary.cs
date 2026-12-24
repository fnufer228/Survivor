using System;
using UnityEngine;

public enum Surface
{
    Grass,
    Dirt,
    Sand,
    Rock,
    Snow,
    Wood,
    Water,
    Bush
}

[Serializable]
public class SoundSet
{
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Nothing is heard further than this")]
    [Min(1f)] public float range = 30f;
    public Vector2 pitch = new Vector2(0.93f, 1.07f);
}

[CreateAssetMenu(menuName = "Game/Sound Library")]
public class SoundLibrary : ScriptableObject
{
    [Tooltip("In the order of the Surface list")]
    public SoundSet[] steps;

    [Header("Hits")]
    public SoundSet hitWood;
    public SoundSet hitWoodSoft;
    public SoundSet hitBush;
    public SoundSet hitFlesh;
    public SoundSet hitStone;
    public SoundSet treeFall;
    public SoundSet bushBreak;
    public SoundSet stick;
    public SoundSet swing;
    public SoundSet splash;

    static SoundLibrary _instance;

    public static SoundLibrary Instance
    {
        get
        {
            if (_instance == null) _instance = Resources.Load<SoundLibrary>("SoundLibrary");
            return _instance;
        }
    }

    public SoundSet Steps(Surface surface)
    {
        int index = (int)surface;
        return steps != null && index < steps.Length ? steps[index] : null;
    }
}
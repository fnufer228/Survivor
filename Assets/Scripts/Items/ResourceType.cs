using System;
using UnityEngine;
using UnityEngine.Serialization;

public enum HarvestMode
{
    Hit,
    Pickup
}

[Serializable]
public class DropEntry
{
    public PickupItemType item;
    [Min(0)] public int min = 1;
    [Min(0)] public int max = 1;
}
[Serializable]
public class RandomDrop
{
    public PickupItemType item;
    [Min(0)] public int min = 1;
    [Min(0)] public int max = 1;
}

[CreateAssetMenu(fileName = "NewResource", menuName = "Data")]
public class ResourceType : ScriptableObject
{
    public string displayName;
    public int maxStack = 1;
    [Tooltip("Most of this item the inventory can hold. 0 = no limit")]
    [Min(0)] public int maxAmount;
    public GameObject prefab;
    [Tooltip("How far the roots or the bottom reach from the middle. On slopes it sinks so that no side hangs in the air")]
    [Min(0f)] public float footRadius;
    public float spawnWeight = 1;
    public int maxHealth = 1;
    [Tooltip("Bare hands do nothing to it")]
    public bool needsTool;
    public float respawnSeconds = 300;
    public HarvestMode harvestMode;
    public DropEntry drop;
    public RandomDrop[] extraDrops;
    public Sprite icon;
}
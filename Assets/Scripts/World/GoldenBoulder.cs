using UnityEngine;

public class GoldenBoulder : MonoBehaviour
{
    public static GoldenBoulder Instance { get; private set; }

    public Vector3 Position => transform.position;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}

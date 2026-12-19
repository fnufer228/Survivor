using Photon.Pun;
using UnityEngine;

public class NetworkPlayerSpawner : MonoBehaviourPunCallbacks
{
    private const string playerPrefabName = "Player";
    public Transform spawnPoint;
    public float spawnSpread;
    private bool spawned;

    public static NetworkPlayerSpawner Instance { get; private set; }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        TrySpawn();
    }

    public Vector3 GetSpawnPosition()
    {
        int index = PhotonNetwork.LocalPlayer != null ? PhotonNetwork.LocalPlayer.ActorNumber : 0;
        Vector3 offset = new Vector3((index % 4) * spawnSpread, 0f, (index / 4) * spawnSpread);
        return spawnPoint.position + offset;
    }

    public override void OnJoinedRoom()
    {
        TrySpawn();
    }

    private void TrySpawn()
    {
        if (spawned || !PhotonNetwork.InRoom) return;
        spawned = true;

        PhotonNetwork.Instantiate(playerPrefabName, GetSpawnPosition(), spawnPoint.rotation);
    }
}

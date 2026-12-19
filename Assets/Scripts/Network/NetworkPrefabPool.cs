using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

public class NetworkPrefabPool : IPunPrefabPool
{
    static NetworkPrefabPool _instance;

    readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
    readonly Dictionary<string, GameObject> _resources = new Dictionary<string, GameObject>();

    public static void Register(GameObject prefab)
    {
        if (prefab == null) return;
        if (_instance == null) _instance = new NetworkPrefabPool();
        if (PhotonNetwork.PrefabPool != _instance) PhotonNetwork.PrefabPool = _instance;
        _instance._prefabs[prefab.name] = prefab;
    }

    public GameObject Instantiate(string prefabId, Vector3 position, Quaternion rotation)
    {
        if (!_prefabs.TryGetValue(prefabId, out GameObject prefab) && !_resources.TryGetValue(prefabId, out prefab))
        {
            prefab = Resources.Load<GameObject>(prefabId);
            if (prefab != null) _resources[prefabId] = prefab;
        }

        if (prefab == null)
        {
            Debug.LogError($"NetworkPrefabPool: prefab '{prefabId}' is not registered and not in Resources");
            return null;
        }

        bool wasActive = prefab.activeSelf;
        if (wasActive) prefab.SetActive(false);
        GameObject instance = Object.Instantiate(prefab, position, rotation);
        if (wasActive) prefab.SetActive(true);
        return instance;
    }

    public void Destroy(GameObject gameObject) => Object.Destroy(gameObject);
}

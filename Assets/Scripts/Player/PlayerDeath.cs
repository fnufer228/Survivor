using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(NetworkHealth))]
public class PlayerDeath : MonoBehaviourPun
{
    public static readonly List<NetworkHealth> Players = new List<NetworkHealth>();

    [SerializeField] float respawnDelay = 3f;
    [SerializeField] Transform cameraRoot;
    [SerializeField] float deadCameraDrop = 0.85f;

    NetworkHealth _health;
    CharacterController _controller;
    Vector3 _cameraBaseLocal;

    public static Transform FindBody(Photon.Realtime.Player player)
    {
        if (player == null) return null;
        foreach (NetworkHealth health in Players)
            if (health != null && health.photonView.OwnerActorNr == player.ActorNumber) return health.transform;
        return null;
    }

    void Awake()
    {
        _health = GetComponent<NetworkHealth>();
        _controller = GetComponent<CharacterController>();
        if (cameraRoot != null) _cameraBaseLocal = cameraRoot.localPosition;
    }

    void OnEnable()
    {
        Players.Add(_health);
        _health.Died += OnDied;
        _health.Revived += OnRevived;
    }

    void OnDisable()
    {
        Players.Remove(_health);
        _health.Died -= OnDied;
        _health.Revived -= OnRevived;
    }

    void OnDied()
    {
        if (!photonView.IsMine) return;
        if (cameraRoot != null) cameraRoot.localPosition = _cameraBaseLocal + Vector3.down * deadCameraDrop;
        StartCoroutine(Respawn());
    }

    void OnRevived()
    {
        if (cameraRoot != null) cameraRoot.localPosition = _cameraBaseLocal;
    }

    IEnumerator Respawn()
    {
        yield return new WaitForSeconds(respawnDelay);

        if (NetworkPlayerSpawner.Instance != null)
        {
            if (_controller != null) _controller.enabled = false;
            transform.position = NetworkPlayerSpawner.Instance.GetSpawnPosition();
            if (_controller != null) _controller.enabled = true;
        }

        _health.Revive();
    }
}

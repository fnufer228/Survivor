using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

public class SpikeTrap : MonoBehaviour
{
    [SerializeField, Min(1)] int damage = 6;
    [Tooltip("Seconds between stabs for one enemy")]
    [SerializeField, Min(0.1f)] float interval = 0.9f;
    [SerializeField] Vector3 center = new Vector3(0f, 0.5f, 0f);
    [Tooltip("Half size of the zone where the spikes reach")]
    [SerializeField] Vector3 extents = new Vector3(1.1f, 1f, 0.75f);
    [SerializeField, Min(0.02f)] float checkInterval = 0.1f;

    readonly Dictionary<EnemyAI, float> _nextStab = new Dictionary<EnemyAI, float>();
    float _nextCheck;

    void Update()
    {
        if (!PhotonNetwork.IsMasterClient || Time.time < _nextCheck) return;
        _nextCheck = Time.time + checkInterval;

        for (int i = EnemyAI.Active.Count - 1; i >= 0; i--)
        {
            EnemyAI enemy = EnemyAI.Active[i];
            if (enemy == null || enemy.Health.IsDead || !Reaches(enemy)) continue;
            if (_nextStab.TryGetValue(enemy, out float next) && Time.time < next) continue;
            _nextStab[enemy] = Time.time + interval;
            enemy.Health.TakeLocalHit(damage);
        }
    }

    bool Reaches(EnemyAI enemy)
    {
        Vector3 local = transform.InverseTransformPoint(enemy.transform.position + Vector3.up * 0.5f) - center;
        return Mathf.Abs(local.x) <= extents.x + enemy.BodyRadius
            && Mathf.Abs(local.y) <= extents.y
            && Mathf.Abs(local.z) <= extents.z + enemy.BodyRadius;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(center, extents * 2f);
    }
}

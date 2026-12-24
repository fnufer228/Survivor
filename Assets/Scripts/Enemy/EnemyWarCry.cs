using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(EnemyAI))]
public class EnemyWarCry : MonoBehaviourPun
{
    static readonly int CryHash = Animator.StringToHash("Cry");

    [SerializeField] float cooldown = 14f;
    [SerializeField] float firstDelay = 4f;
    [SerializeField] float castTime = 1.2f;
    [SerializeField] float radius = 14f;

    [Header("Rage given to nearby enemies")]
    [SerializeField] float duration = 7f;
    [SerializeField] float speedFactor = 1.35f;
    [SerializeField] float damageFactor = 1.25f;

    [Header("Effects")]
    [SerializeField] GameObject cryEffect;
    [SerializeField] GameObject rageEffect;
    [SerializeField] float cryEffectTime = 2f;

    EnemyAI _ai;
    float _next;

    void Awake()
    {
        _ai = GetComponent<EnemyAI>();
        _next = Time.time + firstDelay;
    }

    void Update()
    {
        if (!PhotonNetwork.InRoom || !photonView.IsMine || _ai.Health.IsDead) return;
        if (Time.time < _next || !_ai.HasTarget || _ai.IsAttacking) return;

        _next = Time.time + cooldown;
        photonView.RPC(nameof(RPC_Cry), RpcTarget.All);
    }

    [PunRPC]
    void RPC_Cry()
    {
        _next = Time.time + cooldown;
        _ai.Hold(castTime);
        if (TryGetComponent(out CombatVoice voice)) voice.Cry();
        if (_ai.Animator != null) _ai.Animator.SetTrigger(CryHash);
        if (cryEffect != null) Destroy(Instantiate(cryEffect, transform.position, transform.rotation), cryEffectTime);

        foreach (EnemyAI enemy in EnemyAI.Active)
        {
            if (enemy == null || (enemy.transform.position - transform.position).sqrMagnitude > radius * radius) continue;
            enemy.Enrage(duration, speedFactor, damageFactor);
            if (rageEffect != null) Destroy(Instantiate(rageEffect, enemy.transform), duration);
        }
    }
}

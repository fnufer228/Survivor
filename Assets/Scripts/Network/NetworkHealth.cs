using System.Collections;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

[RequireComponent(typeof(PhotonView))]
public class NetworkHealth : MonoBehaviourPun, IDamageable, IPunObservable
{
    [SerializeField] int maxHealth = 100;
    [SerializeField] float maxHitDistance = 6f;
    [SerializeField] bool damageableByPlayers = true;
    [SerializeField] bool destroyOnDeath = true;
    [Tooltip("Seconds before the object is destroyed after death")]
    [SerializeField] float destroyDelay = 0f;

    const float MaxProjectileDistance = 120f;

    public int MaxHealth => maxHealth;
    public int Health { get; private set; }
    public bool IsDead => Health <= 0;

    public event System.Action<int> HealthChanged;
    public event System.Action Damaged;
    public event System.Action Blocked;
    public event System.Action Died;
    public event System.Action Revived;

    public System.Func<int, Vector3, int> HitFilter;

    bool diedRaised;

    void Awake() => Health = maxHealth;

    public void TakeHit(int damage)
    {
        if (IsDead || !damageableByPlayers) return;

        Player target = photonView.Owner ?? PhotonNetwork.MasterClient;
        photonView.RPC(nameof(RPC_RequestDamage), target, damage);
    }

    public void TakeEnemyHit(int damage, PhotonView attacker)
    {
        if (IsDead || attacker == null || !PhotonNetwork.IsMasterClient) return;

        Player target = photonView.Owner ?? PhotonNetwork.MasterClient;
        photonView.RPC(nameof(RPC_RequestEnemyDamage), target, damage, attacker.ViewID);
    }

    public void TakeProjectileHit(int damage, Vector3 from)
    {
        if (IsDead || !damageableByPlayers) return;

        Player target = photonView.Owner ?? PhotonNetwork.MasterClient;
        photonView.RPC(nameof(RPC_RequestProjectileDamage), target, damage, from);
    }

    public void TakeLocalHit(int damage)
    {
        if (!photonView.IsMine || IsDead) return;
        ApplyDamage(damage);
    }

    public void ScaleMaxHealth(float multiplier)
    {
        maxHealth = Mathf.Max(1, Mathf.RoundToInt(maxHealth * multiplier));
        Health = maxHealth;
        HealthChanged?.Invoke(Health);
    }

    public void Kill()
    {
        if (!photonView.IsMine || IsDead) return;
        photonView.RPC(nameof(RPC_Died), RpcTarget.All);
    }

    public void Revive()
    {
        if (!photonView.IsMine) return;
        photonView.RPC(nameof(RPC_Revived), RpcTarget.All);
    }

    [PunRPC]
    void RPC_RequestDamage(int damage, PhotonMessageInfo info)
    {
        if (!photonView.IsMine || IsDead || !damageableByPlayers) return;
        if (!NetworkPlayer.IsNear(info.Sender, transform.position, maxHitDistance)) return;

        if (HitFilter != null)
        {
            Transform attacker = PlayerDeath.FindBody(info.Sender);
            int reduced = attacker != null ? HitFilter(damage, attacker.position) : damage;
            if (reduced < damage)
            {
                ApplyDamage(reduced, true);
                return;
            }
        }

        ApplyDamage(damage);
    }

    [PunRPC]
    void RPC_RequestProjectileDamage(int damage, Vector3 from, PhotonMessageInfo info)
    {
        if (!photonView.IsMine || IsDead || !damageableByPlayers) return;
        if (!NetworkPlayer.IsNear(info.Sender, transform.position, MaxProjectileDistance)) return;

        int reduced = HitFilter != null ? HitFilter(damage, from) : damage;
        ApplyDamage(reduced, reduced < damage);
    }

    [PunRPC]
    void RPC_RequestEnemyDamage(int damage, int attackerViewId, PhotonMessageInfo info)
    {
        if (!photonView.IsMine || IsDead) return;
        if (info.Sender != null && !info.Sender.IsMasterClient) return;

        PhotonView attacker = PhotonView.Find(attackerViewId);
        if (attacker == null) return;
        if ((attacker.transform.position - transform.position).sqrMagnitude > maxHitDistance * maxHitDistance) return;

        ApplyDamage(damage);
    }

    void ApplyDamage(int damage, bool blocked = false)
    {
        SetHealth(Health - Mathf.Clamp(damage, 1, 1000));
        photonView.RPC(blocked ? nameof(RPC_Blocked) : nameof(RPC_Damaged), RpcTarget.All);

        if (IsDead)
            photonView.RPC(nameof(RPC_Died), RpcTarget.All);
    }

    [PunRPC]
    void RPC_Damaged() => Damaged?.Invoke();

    [PunRPC]
    void RPC_Blocked() => Blocked?.Invoke();

    [PunRPC]
    void RPC_Died()
    {
        if (diedRaised) return;
        diedRaised = true;

        SetHealth(0);
        Died?.Invoke();

        if (destroyOnDeath)
            StartCoroutine(DestroyAfterDelay());
    }

    [PunRPC]
    void RPC_Revived()
    {
        diedRaised = false;
        SetHealth(maxHealth);
        Revived?.Invoke();
    }

    IEnumerator DestroyAfterDelay()
    {
        if (destroyDelay > 0f) yield return new WaitForSeconds(destroyDelay);
        if (photonView.IsMine) PhotonNetwork.Destroy(gameObject);
    }

    void SetHealth(int value)
    {
        value = Mathf.Clamp(value, 0, maxHealth);
        if (value == Health) return;
        Health = value;
        HealthChanged?.Invoke(Health);
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
            stream.SendNext(Health);
        else
            SetHealth((int)stream.ReceiveNext());
    }
}

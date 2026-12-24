using System;
using UnityEngine;

public class WeaponController : MonoBehaviour
{
    private PlayerCombat _playerCombatplayer;

    private void Start()
    {
        _playerCombatplayer = GetComponentInParent<PlayerCombat>();
    }

    public void Attack()
    {
        _playerCombatplayer.Attack();
    }

    public void Throw()
    {
        PlayerThrow thrower = GetComponentInParent<PlayerThrow>();
        if (thrower != null) thrower.Release();
    }
}

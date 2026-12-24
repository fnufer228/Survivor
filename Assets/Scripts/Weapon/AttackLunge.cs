using UnityEngine;

public class AttackLunge : MonoBehaviour
{
    [SerializeField] PlayerMovement movement;
    [Tooltip("How far the hands move back before the hit")]
    [SerializeField] float pullBack = 0.07f;
    [Tooltip("How far the hands move forward on the hit")]
    [SerializeField] float reachForward = 0.13f;
    [Tooltip("The way the weapon points, in camera space. The hands move only along it")]
    [SerializeField] Vector3 thrustDirection = new Vector3(-0.085f, 0.09f, 1f);
    [SerializeField] float holdTime = 0.12f;
    [SerializeField] float returnTime = 0.25f;

    WeaponData _weapon;
    Transform _model;
    float _start;

    void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
    }

    public void Play(WeaponData weapon, Transform model)
    {
        Stop();
        if (weapon == null || !weapon.thrust) return;
        _weapon = weapon;
        _model = model;
        _start = Time.time;
    }

    void Update()
    {
        if (_weapon == null) return;
        float time = Time.time - _start - _weapon.lungeDelay;
        bool stepping = time >= 0f && time < _weapon.lungeTime;
        movement.Push = stepping ? transform.forward * (_weapon.lungeDistance / _weapon.lungeTime) : Vector3.zero;
        if (time > _weapon.lungeTime + holdTime + returnTime) Stop();
    }

    void LateUpdate()
    {
        if (_weapon == null || _model == null) return;
        _model.localPosition = thrustDirection.normalized * Offset(Time.time - _start);
    }

    float Offset(float time)
    {
        if (time < _weapon.lungeDelay) return -pullBack * Mathf.SmoothStep(0f, 1f, time / _weapon.lungeDelay);
        time -= _weapon.lungeDelay;
        if (time < _weapon.lungeTime) return Mathf.Lerp(-pullBack, reachForward, Mathf.Pow(time / _weapon.lungeTime, 1.6f));
        time -= _weapon.lungeTime;
        if (time < holdTime) return reachForward;
        return Mathf.SmoothStep(reachForward, 0f, (time - holdTime) / returnTime);
    }

    void Stop()
    {
        if (_weapon == null) return;
        if (_model != null) _model.localPosition = Vector3.zero;
        movement.Push = Vector3.zero;
        _weapon = null;
        _model = null;
    }

    void OnDisable() => Stop();
}
using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHealthUI : MonoBehaviour
{
    [SerializeField] Image fill;
    [SerializeField] Image damageFlash;
    [SerializeField] float fillSpeed = 4f;
    [SerializeField] float flashFade = 2f;

    NetworkHealth _health;
    float _shown = 1f;

    void Start()
    {
        PhotonView view = GetComponentInParent<PhotonView>();
        if (view != null && !view.IsMine)
        {
            gameObject.SetActive(false);
            return;
        }

        _health = GetComponentInParent<NetworkHealth>();
        if (_health != null) _health.Damaged += OnDamaged;
        SetFlash(0f);
    }

    void OnDestroy()
    {
        if (_health != null) _health.Damaged -= OnDamaged;
    }

    void Update()
    {
        if (_health == null) return;

        float target = _health.MaxHealth > 0 ? (float)_health.Health / _health.MaxHealth : 0f;
        _shown = Mathf.MoveTowards(_shown, target, fillSpeed * Time.deltaTime);
        if (fill != null) fill.fillAmount = _shown;

        if (damageFlash != null && damageFlash.color.a > 0f)
            SetFlash(damageFlash.color.a - flashFade * Time.deltaTime);
    }

    void OnDamaged() => SetFlash(0.35f);

    void SetFlash(float alpha)
    {
        if (damageFlash == null) return;
        Color c = damageFlash.color;
        c.a = Mathf.Clamp01(alpha);
        damageFlash.color = c;
    }
}

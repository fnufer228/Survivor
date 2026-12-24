using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BoulderHealthUI : MonoBehaviour
{
    [SerializeField] GameObject root;
    [SerializeField] Image fill;
    [SerializeField] TMP_Text label;
    [SerializeField] string aliveText = "Golden Boulder";
    [SerializeField] string deadText = "Golden Boulder destroyed";
    [SerializeField] float fillSpeed = 2f;

    NetworkHealth _health;
    float _shown = 1f;

    void Start()
    {
        PhotonView view = GetComponentInParent<PhotonView>();
        if (view != null && !view.IsMine) gameObject.SetActive(false);
    }

    void Update()
    {
        if (_health == null && GoldenBoulder.Instance != null)
        {
            _health = GoldenBoulder.Instance.Health;
            _shown = Ratio();
        }

        bool visible = _health != null;
        if (root != null && root.activeSelf != visible) root.SetActive(visible);
        if (!visible) return;

        _shown = Mathf.MoveTowards(_shown, Ratio(), fillSpeed * Time.deltaTime);
        if (fill != null) fill.fillAmount = _shown;

        if (label != null)
        {
            string text = _health.IsDead ? deadText : aliveText + "  " + _health.Health + " / " + _health.MaxHealth;
            if (label.text != text) label.text = text;
        }
    }

    float Ratio() => _health.MaxHealth > 0 ? (float)_health.Health / _health.MaxHealth : 0f;
}

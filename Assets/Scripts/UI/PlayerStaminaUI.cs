using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;

public class PlayerStaminaUI : MonoBehaviour
{
    [SerializeField] Image fill;
    [SerializeField] float fillSpeed = 4f;
    [Tooltip("Fill color while the player is out of breath")]
    [SerializeField] Color exhaustedColor = new Color(0.55f, 0.55f, 0.6f, 1f);

    PlayerStamina _stamina;
    float _shown = 1f;

    void Start()
    {
        PhotonView view = GetComponentInParent<PhotonView>();
        if (view != null && !view.IsMine)
        {
            gameObject.SetActive(false);
            return;
        }

        _stamina = GetComponentInParent<PlayerStamina>();
    }

    void Update()
    {
        if (_stamina == null || fill == null) return;

        _shown = Mathf.MoveTowards(_shown, _stamina.Ratio, fillSpeed * Time.deltaTime);
        fill.fillAmount = _shown;
        fill.color = _stamina.IsExhausted ? exhaustedColor : Color.white;
    }
}
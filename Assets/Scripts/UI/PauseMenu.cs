using System.Collections;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-200)]
public class PauseMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    [SerializeField] GameObject window;
    [SerializeField] CanvasGroup group;
    [SerializeField] TMP_Text day;
    [SerializeField] GameObject dayLine;
    [SerializeField] string dayFormat = "День {0}";
    [SerializeField] string menuScene = "Menu";
    [SerializeField] float fadeSpeed = 7f;

    [Header("Buttons")]
    [SerializeField] GameObject buttons;
    [SerializeField] Button resume;
    [SerializeField] Button settings;
    [SerializeField] Button leave;

    [Header("Settings")]
    [SerializeField] GameObject settingsPanel;
    [SerializeField] Slider volume;
    [SerializeField] Slider nature;
    [SerializeField] Slider sensitivity;
    [SerializeField] Button back;

    bool _leaving;

    void Awake()
    {
        IsOpen = false;
        resume.onClick.AddListener(() => SetOpen(false));
        settings.onClick.AddListener(() => ShowSettings(true));
        back.onClick.AddListener(() => ShowSettings(false));
        leave.onClick.AddListener(Leave);
        volume.onValueChanged.AddListener(GameSettings.SetVolume);
        nature.onValueChanged.AddListener(GameSettings.SetNature);
        sensitivity.onValueChanged.AddListener(GameSettings.SetSensitivity);
        window.SetActive(false);
    }

    void OnDestroy()
    {
        IsOpen = false;
        CursorController.Hide(this);
    }

    void Update()
    {
        if (window.activeSelf && group.alpha < 1f) group.alpha = Mathf.MoveTowards(group.alpha, 1f, fadeSpeed * Time.unscaledDeltaTime);
        if (!_leaving && Input.GetKeyDown(KeyCode.Escape)) OnEscape();
    }

    public void OnEscape()
    {
        if (IsOpen)
        {
            if (settingsPanel.activeSelf) ShowSettings(false);
            else SetOpen(false);
            return;
        }
        if (RecipeBookUI.IsOpen || BuildPlacer.IsPlacing) return;
        if (InventoryUI.IsOpen)
        {
            InventoryUI inventory = FindFirstObjectByType<InventoryUI>();
            if (inventory != null) inventory.SetInventoryState(false);
            return;
        }
        SetOpen(true);
    }

    public void SetOpen(bool open)
    {
        if (_leaving || IsOpen == open) return;
        IsOpen = open;
        window.SetActive(open);
        CursorController.Set(this, open);
        if (!open)
        {
            GameSettings.Save();
            return;
        }

        group.alpha = 0f;
        ShowSettings(false);
        EnemyWaveManager waves = EnemyWaveManager.Instance;
        int number = waves == null ? 1 : waves.IsNight ? waves.CurrentNight : waves.CurrentNight + 1;
        day.text = string.Format(dayFormat, Mathf.Max(1, number));
    }

    public void ShowSettings(bool shown)
    {
        settingsPanel.SetActive(shown);
        buttons.SetActive(!shown);
        day.gameObject.SetActive(!shown);
        dayLine.SetActive(!shown);
        if (!shown) return;
        volume.SetValueWithoutNotify(GameSettings.Volume);
        nature.SetValueWithoutNotify(GameSettings.Nature);
        sensitivity.SetValueWithoutNotify(GameSettings.Sensitivity);
    }

    void Leave()
    {
        if (_leaving) return;
        _leaving = true;
        GameSettings.Save();
        group.interactable = false;
        StartCoroutine(LeaveGame());
    }

    IEnumerator LeaveGame()
    {
        if (PhotonNetwork.IsConnected) PhotonNetwork.Disconnect();
        float limit = Time.unscaledTime + 4f;
        while (PhotonNetwork.IsConnected && Time.unscaledTime < limit) yield return null;
        IsOpen = false;
        CursorController.Clear();
        SceneManager.LoadScene(menuScene);
    }
}
using Photon.Pun;
using UnityEngine;

public class InventoryUI : MonoBehaviour
{
    [SerializeField] private GameObject inventoryCamera;
    [SerializeField] private GameObject playerCamera;
    [SerializeField] private GameObject craftingCanvas;
    [SerializeField] private KeyCode inventoryKey = KeyCode.Tab;

    public static bool IsOpen { get; private set; }

    private bool isOpen;
    private PlayerMovement localPlayer;

    private void Start()
    {
        SetInventoryState(false);
    }

    private void Update()
    {
        if (!PauseMenu.IsOpen && Input.GetKeyDown(inventoryKey))
            ToggleInventory();
    }

    public void ToggleInventory()
    {
        SetInventoryState(!isOpen);
    }

    public void SetInventoryState(bool state)
    {
        isOpen = state;
        IsOpen = state;

        CursorController.Set(this, state);

        ResolveLocalPlayer();

        if (localPlayer != null)
            localPlayer.enabled = !state;

        if (inventoryCamera != null)
            inventoryCamera.SetActive(state);

        if (playerCamera != null)
            playerCamera.SetActive(!state);

        if (craftingCanvas != null)
            craftingCanvas.SetActive(state);

        if (InventoryManager.Instance != null)
            InventoryManager.Instance.RefreshInventory();
    }

    private void OnDestroy()
    {
        IsOpen = false;
    }

    private void ResolveLocalPlayer()
    {
        if (localPlayer != null && playerCamera != null)
            return;

        foreach (PlayerMovement pm in FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None))
        {
            PhotonView view = pm.GetComponent<PhotonView>();
            if (view == null || !view.IsMine)
                continue;

            localPlayer = pm;
            if (pm.playerCamera != null)
                playerCamera = pm.playerCamera.gameObject;
            return;
        }
    }
}
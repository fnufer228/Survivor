
using System.Collections.Generic;
using UnityEngine;

public class ItemPlacement : MonoBehaviour
{
    [SerializeField] private Transform centerPoint;
    [SerializeField] private Camera inventoryCamera;
    [SerializeField] private float maxHorizontalOffset;
    [SerializeField] private float maxVerticalOffset;

    private readonly List<ResourceType> placedItems = new List<ResourceType>();
    private readonly List<GameObject> placedObjects = new List<GameObject>();

    public IReadOnlyList<ResourceType> PlacedItems => placedItems;
    public Transform CenterPoint => centerPoint;
    public Camera InventoryCamera => inventoryCamera;
    public event System.Action Changed;

    private Transform hovered;

    private void Update()
    {
        UpdateHover();

        if (!Input.GetMouseButtonDown(0))
            return;

        if (inventoryCamera == null || !inventoryCamera.isActiveAndEnabled || InventoryManager.Instance == null || CraftingUI.BlocksPointer)
            return;

        Ray ray = inventoryCamera.ScreenPointToRay(Input.mousePosition);

        if (!Physics.Raycast(ray, out RaycastHit hit))
            return;

        GameObject clickedObject = hit.collider.gameObject;

        int placedIndex = placedObjects.FindIndex(obj =>
            obj != null &&
            (clickedObject == obj ||
             hit.collider.transform.IsChildOf(obj.transform)));

        if (placedIndex >= 0)
        {
            InventoryManager.Instance.AddItem(placedItems[placedIndex]);

            if (placedObjects[placedIndex] != null)
                Destroy(placedObjects[placedIndex]);

            placedItems.RemoveAt(placedIndex);
            placedObjects.RemoveAt(placedIndex);
            Changed?.Invoke();

            return;
        }

        ResourceNode resourceNode = hit.collider.GetComponentInParent<ResourceNode>();

        if (resourceNode == null)
            return;

        ResourceType resourceType = resourceNode.GetItemData();

        if (resourceType == null || resourceType.prefab == null)
            return;

        if (!InventoryManager.Instance.RemoveItem(resourceType))
            return;

        GameObject item = Instantiate(resourceType.prefab);

        if (!PlaceItem(item))
        {
            Destroy(item);
            InventoryManager.Instance.AddItem(resourceType);
            return;
        }

        placedItems.Add(resourceType);
        placedObjects.Add(item);
        Changed?.Invoke();
    }

    private void UpdateHover()
    {
        Transform target = null;

        if (inventoryCamera != null && inventoryCamera.isActiveAndEnabled)
        {
            Ray ray = inventoryCamera.ScreenPointToRay(Input.mousePosition);

            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                GameObject placed = placedObjects.Find(obj =>
                    obj != null &&
                    (hit.collider.gameObject == obj || hit.collider.transform.IsChildOf(obj.transform)));

                if (placed != null)
                {
                    target = placed.transform;
                }
                else
                {
                    ResourceNode node = hit.collider.GetComponentInParent<ResourceNode>();
                    if (node != null && node.GetItemData() != null && node.GetItemData().prefab != null)
                        target = node.transform;
                }
            }
        }

        if (target == hovered)
            return;

        if (hovered != null)
            InteractOutline.Hide(hovered);

        hovered = target;

        if (hovered != null)
            InteractOutline.Show(hovered);
    }

    private void OnDisable()
    {
        if (hovered != null)
            InteractOutline.Hide(hovered);
        hovered = null;
    }

    private bool PlaceItem(GameObject item)
    {
        if (item == null || centerPoint == null)
            return false;

        item.transform.SetParent(centerPoint, false);

        item.transform.localPosition = new Vector3(
            Random.Range(-maxHorizontalOffset, maxHorizontalOffset),
            0.1f,
            Random.Range(-maxVerticalOffset, maxVerticalOffset)
        );

        item.transform.localRotation = Quaternion.identity;

        return true;
    }

    public void Consume(ResourceType item, int amount)
    {
        for (int i = placedItems.Count - 1; i >= 0 && amount > 0; i--)
        {
            if (placedItems[i] != item) continue;
            if (placedObjects[i] != null) Destroy(placedObjects[i]);
            placedItems.RemoveAt(i);
            placedObjects.RemoveAt(i);
            amount--;
        }
        Changed?.Invoke();
    }

    public void ConsumePlacedItems()
    {
        foreach (GameObject obj in placedObjects)
        {
            if (obj != null)
                Destroy(obj);
        }

        placedItems.Clear();
        placedObjects.Clear();
    }

    public void ReturnItems()
    {
        if (InventoryManager.Instance == null)
            return;

        for (int i = 0; i < placedItems.Count; i++)
        {
            InventoryManager.Instance.AddItem(placedItems[i]);

            if (placedObjects[i] != null)
                Destroy(placedObjects[i]);
        }

        placedItems.Clear();
        placedObjects.Clear();
    }
}

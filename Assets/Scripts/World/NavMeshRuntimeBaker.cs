using System.Collections;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshSurface))]
public class NavMeshRuntimeBaker : MonoBehaviour
{
    [Tooltip("Rebuild after resources are generated so trees and bushes become obstacles")]
    [SerializeField] float maxWaitForResources = 30f;

    public static bool IsRebuilt { get; private set; }

    NavMeshSurface _surface;

    void Awake()
    {
        _surface = GetComponent<NavMeshSurface>();
        IsRebuilt = false;
    }

    IEnumerator Start()
    {
        float until = Time.time + maxWaitForResources;
        while (Time.time < until && (ResourceManager.Instance == null || !ResourceManager.Instance.IsGenerated))
            yield return null;

        yield return new WaitForFixedUpdate();

        NavMeshData data = new NavMeshData(_surface.agentTypeID)
        {
            position = transform.position,
            rotation = transform.rotation
        };

        AsyncOperation operation = _surface.UpdateNavMesh(data);
        if (operation != null) yield return operation;

        _surface.RemoveData();
        _surface.navMeshData = data;
        _surface.AddData();
        IsRebuilt = true;
    }
}

using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public class PageRenderTarget : MonoBehaviour
{
    static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    [Tooltip("Camera that renders only this page canvas. If empty, one is created")]
    [SerializeField] Camera pageCamera;

    [Tooltip("Quad on the book page with a URP Lit material")]
    [SerializeField] Renderer pageSurface;

    [Tooltip("X is the texture width. Height follows the page proportions")]
    [SerializeField] Vector2Int resolution = new Vector2Int(1024, 1400);

    [Tooltip("Alpha 0 lets the book paper show through")]
    [SerializeField] Color clearColor = new Color(0f, 0f, 0f, 0f);

    RenderTexture texture;
    MaterialPropertyBlock block;
    bool ready;

    public RenderTexture Texture => texture;

    void Awake()
    {
        if (pageSurface == null)
        {
            Debug.LogError($"PageRenderTarget: {name} has no Page Surface", this);
            return;
        }

        if (gameObject.layer == 0)
            Debug.LogWarning($"PageRenderTarget: {name} is on the Default layer. Put the canvas and its children on the BookPage layer", this);

        if (pageCamera == null) pageCamera = CreateCamera();

        RectTransform rect = (RectTransform)transform;
        Vector2 design = rect.rect.size;
        int width = Mathf.Max(64, resolution.x);
        int height = design.x > 0f && design.y > 0f
            ? Mathf.Max(64, Mathf.RoundToInt(width * design.y / design.x))
            : Mathf.Max(64, resolution.y);

        texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
        {
            name = $"Page_{name}",
            useMipMap = true,
            autoGenerateMips = true,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 4
        };
        texture.Create();

        pageCamera.targetTexture = texture;
        pageCamera.clearFlags = CameraClearFlags.SolidColor;
        pageCamera.backgroundColor = clearColor;
        pageCamera.cullingMask = 1 << gameObject.layer;
        pageCamera.orthographic = true;
        pageCamera.enabled = false;

        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = pageCamera;

        if (TryGetComponent(out CanvasScaler scaler) && design.x > 0f)
            scaler.dynamicPixelsPerUnit = width / design.x;

        FitCamera(rect);

        if (TryGetComponent(out GraphicRaycaster raycaster)) raycaster.enabled = false;

        block = new MaterialPropertyBlock();
        pageSurface.GetPropertyBlock(block);
        block.SetTexture(BaseMapId, texture);
        block.SetTexture(MainTexId, texture);
        pageSurface.SetPropertyBlock(block);

        ready = true;
    }

    Camera CreateCamera()
    {
        var go = new GameObject($"{name}_Camera");
        go.transform.SetParent(transform.parent, false);
        Camera cam = go.AddComponent<Camera>();
        cam.depth = -10f;
        return cam;
    }

    void FitCamera(RectTransform rect)
    {
        Vector3 scale = rect.lossyScale;
        float worldHeight = rect.rect.height * Mathf.Abs(scale.y);
        float distance = Mathf.Max(0.01f, worldHeight);

        Transform cam = pageCamera.transform;
        cam.rotation = rect.rotation;
        cam.position = rect.TransformPoint(rect.rect.center) - rect.forward * distance;

        pageCamera.orthographicSize = worldHeight * 0.5f;
        pageCamera.nearClipPlane = distance * 0.5f;
        pageCamera.farClipPlane = distance * 1.5f;
    }

    public void Refresh()
    {
        if (ready && isActiveAndEnabled) pageCamera.enabled = true;
    }

    void OnEnable() => Refresh();

    void OnDisable()
    {
        if (pageCamera != null) pageCamera.enabled = false;
    }

    void OnDestroy()
    {
        if (pageCamera != null) pageCamera.targetTexture = null;
        if (texture != null)
        {
            texture.Release();
            Destroy(texture);
        }
    }
}

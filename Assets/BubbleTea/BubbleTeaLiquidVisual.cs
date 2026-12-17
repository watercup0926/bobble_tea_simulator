using UdonSharp;
using UnityEngine;

[UdonBehaviourSyncMode(BehaviourSyncMode.NoVariableSync)]
public class BubbleTeaLiquidVisual : UdonSharpBehaviour
{
    [Header("Mesh References")]
    public MeshFilter targetMeshFilter;
    public MeshRenderer targetRenderer;

    [Header("Cup Inner Shape")]
    [Tooltip("杯子內部可裝液體的高度")]
    public float cupHeight = 0.15f;

    [Tooltip("杯底內部半徑")]
    public float bottomRadius = 0.032f;

    [Tooltip("杯口下方內部半徑")]
    public float topRadius = 0.04f;

    [Header("Mesh Quality")]
    [Range(12, 64)]
    public int radialSegments = 32;

    [Header("Mix Shader")]
    [Tooltip("Shader 必須包含這些參數")]
    public string milkRatioProperty = "_MilkRatio";

    public string mixAmountProperty = "_MixAmount";

    [Header("Mix Animation")]
    [Tooltip("混合度每秒變化量。0.7 約 1.4 秒完成搖勻")]
    public float mixSpeed = 0.7f;

    [Tooltip("牛奶比例每秒變化量")]
    public float ratioSpeed = 1.5f;

    private Mesh liquidMesh;
    private Material liquidMaterial;

    private Vector3[] vertices;
    private Vector2[] uvs;
    private int[] triangles;

    private bool meshReady = false;
    private bool materialReady = false;

    private int currentAmountMl = 0;
    private int maximumAmountMl = 500;

    private int currentTeaMl = 0;
    private int currentMilkMl = 0;
    private bool currentShaken = false;

    // 混合動畫：target 是目前資料要求的值，shown 是畫面上的值
    private float targetMilkRatio = 0f;
    private float targetMixAmount = 0f;
    private float shownMilkRatio = 0f;
    private float shownMixAmount = 0f;
    private bool mixDirty = false;
    private bool mixInitialized = false;

    private void Start()
    {
        if (targetMeshFilter == null)
            targetMeshFilter = GetComponent<MeshFilter>();

        if (targetRenderer == null)
            targetRenderer = GetComponent<MeshRenderer>();

        if (targetMeshFilter == null || targetRenderer == null)
        {
            Debug.LogError(
                "[BubbleTeaLiquidVisual] 缺少 MeshFilter 或 MeshRenderer"
            );
            return;
        }

        // 建立這個杯子專用的材質實例
        liquidMaterial = targetRenderer.material;

        if (liquidMaterial == null)
        {
            Debug.LogError(
                "[BubbleTeaLiquidVisual] 無法取得 Liquid Material"
            );
            return;
        }

        materialReady = true;

        radialSegments = Mathf.Clamp(
            radialSegments,
            12,
            64
        );

        CreateLiquidMesh();

        meshReady = true;

        UpdateMixMaterial();
        RefreshMesh();
    }

    private void Update()
    {
        if (!materialReady || !mixDirty)
            return;

        shownMilkRatio = Mathf.MoveTowards(
            shownMilkRatio,
            targetMilkRatio,
            ratioSpeed * Time.deltaTime
        );

        shownMixAmount = Mathf.MoveTowards(
            shownMixAmount,
            targetMixAmount,
            mixSpeed * Time.deltaTime
        );

        ApplyMixValues();

        if (Mathf.Approximately(shownMilkRatio, targetMilkRatio) &&
            Mathf.Approximately(shownMixAmount, targetMixAmount))
        {
            mixDirty = false;
        }
    }

    // 由 BubbleTeaCup 呼叫：更新液體高度
    public void SetFill(int currentMl, int capacityMl)
    {
        currentAmountMl = Mathf.Max(0, currentMl);
        maximumAmountMl = Mathf.Max(0, capacityMl);

        if (meshReady)
        {
            RefreshMesh();
        }
    }

    // 由 BubbleTeaCup 呼叫：更新茶奶比例與混合程度
    public void SetMixState(
        int teaMl,
        int milkMl,
        bool shaken
    )
    {
        currentTeaMl = Mathf.Max(0, teaMl);
        currentMilkMl = Mathf.Max(0, milkMl);
        currentShaken = shaken;

        UpdateMixMaterial();
    }

    private void UpdateMixMaterial()
    {
        if (!materialReady || liquidMaterial == null)
            return;

        int totalMl = currentTeaMl + currentMilkMl;

        float milkRatio = 0f;

        if (totalMl > 0)
        {
            milkRatio =
                (float)currentMilkMl / (float)totalMl;
        }

        targetMilkRatio = Mathf.Clamp01(milkRatio);
        targetMixAmount = currentShaken ? 1f : 0f;

        // 第一次（例如晚加入的玩家）直接套用，不播動畫
        if (!mixInitialized)
        {
            shownMilkRatio = targetMilkRatio;
            shownMixAmount = targetMixAmount;
            mixInitialized = true;
            ApplyMixValues();
            return;
        }

        mixDirty = true;
    }

    private void ApplyMixValues()
    {
        liquidMaterial.SetFloat(
            milkRatioProperty,
            shownMilkRatio
        );

        liquidMaterial.SetFloat(
            mixAmountProperty,
            shownMixAmount
        );
    }

    private void CreateLiquidMesh()
    {
        int n = radialSegments;

        int vertexCount = n * 4 + 2;

        vertices = new Vector3[vertexCount];
        uvs = new Vector2[vertexCount];

        triangles = new int[n * 12];

        liquidMesh = new Mesh();
        liquidMesh.name = "BubbleTeaLiquid_RuntimeMesh";

        BuildTriangles();

        liquidMesh.vertices = vertices;
        liquidMesh.uv = uvs;
        liquidMesh.triangles = triangles;

        liquidMesh.RecalculateNormals();
        liquidMesh.RecalculateBounds();

        targetMeshFilter.mesh = liquidMesh;

        targetRenderer.enabled = false;
    }

    private void BuildTriangles()
    {
        int n = radialSegments;
        int index = 0;

        int bottomCenter = n * 3;
        int topCenter = n * 4 + 1;

        int bottomCapStart = n * 2;
        int topCapStart = n * 3 + 1;

        for (int i = 0; i < n; i++)
        {
            int next = (i + 1) % n;

            // 側面
            triangles[index++] = i;
            triangles[index++] = n + i;
            triangles[index++] = n + next;

            triangles[index++] = i;
            triangles[index++] = n + next;
            triangles[index++] = next;

            // 底部封口
            triangles[index++] = bottomCenter;
            triangles[index++] = bottomCapStart + i;
            triangles[index++] = bottomCapStart + next;

            // 液面封口
            triangles[index++] = topCenter;
            triangles[index++] = topCapStart + next;
            triangles[index++] = topCapStart + i;
        }
    }

    private void RefreshMesh()
    {
        if (!meshReady)
            return;

        if (maximumAmountMl <= 0 ||
            currentAmountMl <= 0 ||
            cupHeight <= 0f ||
            bottomRadius <= 0f ||
            topRadius <= 0f)
        {
            targetRenderer.enabled = false;
            return;
        }

        float fillRatio = Mathf.Clamp01(
            (float)currentAmountMl / maximumAmountMl
        );

        if (fillRatio <= 0.0001f)
        {
            targetRenderer.enabled = false;
            return;
        }

        float heightRatio = SolveHeightRatio(fillRatio);

        float liquidHeight = cupHeight * heightRatio;

        float liquidTopRadius = Mathf.Lerp(
            bottomRadius,
            topRadius,
            heightRatio
        );

        int n = radialSegments;

        int bottomCapStart = n * 2;
        int bottomCenter = n * 3;

        int topCapStart = n * 3 + 1;
        int topCenter = n * 4 + 1;

        for (int i = 0; i < n; i++)
        {
            float angle =
                (float)i / n * Mathf.PI * 2f;

            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);

            float u = (float)i / n;

            vertices[i] = new Vector3(
                bottomRadius * x,
                0f,
                bottomRadius * z
            );

            vertices[n + i] = new Vector3(
                liquidTopRadius * x,
                liquidHeight,
                liquidTopRadius * z
            );

            vertices[bottomCapStart + i] =
                vertices[i];

            vertices[topCapStart + i] =
                vertices[n + i];

            uvs[i] = new Vector2(u, 0f);
            uvs[n + i] = new Vector2(u, 1f);

            uvs[bottomCapStart + i] =
                new Vector2(
                    0.5f + x * 0.5f,
                    0.5f + z * 0.5f
                );

            uvs[topCapStart + i] =
                new Vector2(
                    0.5f + x * 0.5f,
                    0.5f + z * 0.5f
                );
        }

        vertices[bottomCenter] = Vector3.zero;

        vertices[topCenter] = new Vector3(
            0f,
            liquidHeight,
            0f
        );

        uvs[bottomCenter] = new Vector2(0.5f, 0.5f);
        uvs[topCenter] = new Vector2(0.5f, 0.5f);

        liquidMesh.vertices = vertices;

        liquidMesh.RecalculateNormals();
        liquidMesh.RecalculateBounds();

        targetRenderer.enabled = true;
    }

    private float SolveHeightRatio(float targetRatio)
    {
        float low = 0f;
        float high = 1f;

        for (int i = 0; i < 18; i++)
        {
            float mid = (low + high) * 0.5f;

            float volumeRatio = CalculateVolumeRatio(mid);

            if (volumeRatio < targetRatio)
                low = mid;
            else
                high = mid;
        }

        return (low + high) * 0.5f;
    }

    private float CalculateVolumeRatio(float t)
    {
        float r = bottomRadius;
        float d = topRadius - bottomRadius;

        float t2 = t * t;
        float t3 = t2 * t;

        float partialVolume =
            r * r * t +
            r * d * t2 +
            (d * d * t3) / 3f;

        float totalVolume =
            r * r +
            r * d +
            (d * d) / 3f;

        if (totalVolume <= 0f)
            return 0f;

        return partialVolume / totalVolume;
    }
}
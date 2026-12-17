using UdonSharp;
using UnityEngine;

// 珍珠堆疊：每顆珍珠依序從杯底上方「落下」，
// 停在下方珍珠或杯底支撐的高度；若只靠單顆珍珠肩部支撐，就往下滾，
// 直到卡在空隙或落到杯底。
// 第 i 顆珍珠的位置只與 i 有關，所以數量增加時，舊珍珠不會移動。
[UdonBehaviourSyncMode(BehaviourSyncMode.NoVariableSync)]
public class BubbleTeaTapiocaMesh : UdonSharpBehaviour
{
    [Header("Pearl")]
    [Range(1, 100)]
    public int maxPearls = 60;

    [Tooltip("珍珠半徑（公尺）。0.005 = 直徑 1 cm")]
    public float pearlRadius = 0.005f;

    [Tooltip("珍珠與杯壁的預留距離")]
    public float wallMargin = 0.001f;

    [Tooltip("珍珠離杯底的微小距離")]
    public float floorOffset = 0.0005f;

    [Header("Cup Inner Shape (請與 Liquid 的設定相同)")]
    public float cupHeight = 0.15f;
    public float bottomRadius = 0.032f;
    public float topRadius = 0.04f;

    [Header("Settling")]
    [Tooltip("落下位置的範圍。越小越集中、堆越高；越大越平鋪")]
    [Range(0.05f, 1f)]
    public float dropSpread = 0.9f;

    [Tooltip("每顆珍珠最多滾動幾步")]
    [Range(4, 60)]
    public int settleSteps = 40;

    [Tooltip("每步滾動距離，單位為珍珠半徑")]
    [Range(0.05f, 0.5f)]
    public float rollStep = 0.35f;

    [Tooltip("固定種子，所有玩家看到相同排列")]
    public int randomSeed = 12345;

    [Header("Mesh Quality")]
    [Range(4, 12)]
    public int longitudeSegments = 8;

    [Range(3, 10)]
    public int latitudeSegments = 6;

    [Header("Renderer")]
    public MeshFilter targetMeshFilter;
    public MeshRenderer targetRenderer;

    private Mesh pearlMesh;
    private int currentPearlCount;
    private Vector3[] pearlCenters;
    private bool meshReady = false;

    private void Start()
    {
        if (targetMeshFilter == null)
            targetMeshFilter = GetComponent<MeshFilter>();

        if (targetRenderer == null)
            targetRenderer = GetComponent<MeshRenderer>();

        if (targetMeshFilter == null || targetRenderer == null)
        {
            Debug.LogError("[BubbleTeaTapiocaMesh] 缺少 MeshFilter 或 MeshRenderer");
            return;
        }

        maxPearls = Mathf.Clamp(maxPearls, 1, 100);
        longitudeSegments = Mathf.Clamp(longitudeSegments, 4, 12);
        latitudeSegments = Mathf.Clamp(latitudeSegments, 3, 10);

        pearlCenters = new Vector3[maxPearls];

        pearlMesh = new Mesh();
        pearlMesh.name = "BubbleTeaTapioca_RuntimeMesh";
        targetMeshFilter.sharedMesh = pearlMesh;

        meshReady = true;
        RebuildMesh();
    }

    // 由 BubbleTeaCup 呼叫
    public void SetPearlCount(int count)
    {
        currentPearlCount = Mathf.Max(0, count);

        if (meshReady)
            RebuildMesh();
    }

    // 固定種子的偽亂數
    private float Hash01(int a, int b, int c)
    {
        float v = Mathf.Sin(
            a * 127.1f + b * 311.7f + c * 74.7f + randomSeed * 0.12345f
        ) * 43758.5453f;

        return v - Mathf.Floor(v);
    }

    // 在高度 y 時，珍珠中心可到達的最大水平半徑（杯壁是錐形）
    private float WallLimit(float y)
    {
        float t = Mathf.Clamp01(y / cupHeight);
        float r = Mathf.Lerp(bottomRadius, topRadius, t)
                  - pearlRadius - wallMargin;
        return Mathf.Max(r, 0f);
    }

    private Vector2 ClampToWall(Vector2 p, float y)
    {
        float limit = WallLimit(y);
        float mag = p.magnitude;

        if (mag > limit && mag > 0.00001f)
            p = p * (limit / mag);

        return p;
    }

    // 在 (x,z) 垂直落下，回傳停住的高度。
    // 高度 = 杯底，或任一已放珍珠的肩部，取最高者，因此不可能穿插。
    private float DropY(Vector2 p, int placed)
    {
        float diameter = pearlRadius * 2f;
        float dSqr = diameter * diameter;
        float y = pearlRadius + floorOffset;

        for (int j = 0; j < placed; j++)
        {
            Vector3 c = pearlCenters[j];
            float dx = p.x - c.x;
            float dz = p.y - c.z;
            float h2 = dx * dx + dz * dz;

            if (h2 >= dSqr)
                continue;

            float yy = c.y + Mathf.Sqrt(dSqr - h2);

            if (yy > y)
                y = yy;
        }

        return y;
    }

    // 計算珍珠被下方珍珠「推開」的水平方向。
    // 兩顆以上從不同方向支撐時，推力互相抵消，表示已穩定。
    private Vector2 RollPush(Vector2 p, float y, int placed, int index)
    {
        float diameter = pearlRadius * 2f;
        float contact = diameter * 1.03f;
        Vector2 push = Vector2.zero;

        for (int j = 0; j < placed; j++)
        {
            Vector3 c = pearlCenters[j];
            float dy = y - c.y;

            // 只有在下方的珍珠才算支撐
            if (dy < pearlRadius * 0.15f)
                continue;

            float dx = p.x - c.x;
            float dz = p.y - c.z;
            float h = Mathf.Sqrt(dx * dx + dz * dz);
            float dist = Mathf.Sqrt(h * h + dy * dy);

            if (dist > contact)
                continue;

            Vector2 dir;

            if (h < 0.0001f)
            {
                // 正好在頭頂：用固定亂數決定滾向哪邊
                float a = Hash01(index, j, 99) * 6.2831853f;
                dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            else
            {
                dir = new Vector2(dx / h, dz / h);
            }

            push += dir * (dy / diameter);
        }

        return push;
    }

    private void GeneratePositions(int count)
    {
        float floorY = pearlRadius + floorOffset;
        float spawnRadius = WallLimit(floorY) * dropSpread;

        for (int i = 0; i < count; i++)
        {
            // 落下起點：以固定種子在圓內均勻取點
            float angle = Hash01(i, 1, 7) * 6.2831853f;
            float rad = Mathf.Sqrt(Hash01(i, 2, 13)) * spawnRadius;

            Vector2 p = new Vector2(
                Mathf.Cos(angle) * rad,
                Mathf.Sin(angle) * rad
            );

            float y = DropY(p, i);

            for (int step = 0; step < settleSteps; step++)
            {
                Vector2 push = RollPush(p, y, i, i);
                float mag = push.magnitude;

                // 推力小 = 已卡在空隙或落在杯底
                if (mag < 0.12f)
                    break;

                float move = pearlRadius * rollStep * Mathf.Min(1f, mag);
                p = p + push.normalized * move;
                p = ClampToWall(p, y);
                y = DropY(p, i);
            }

            pearlCenters[i] = new Vector3(p.x, y, p.y);
        }
    }

    private void RebuildMesh()
    {
        if (!meshReady)
            return;

        int count = Mathf.Min(currentPearlCount, maxPearls);

        if (count <= 0)
        {
            pearlMesh.Clear();
            targetRenderer.enabled = false;
            return;
        }

        GeneratePositions(count);

        int columns = longitudeSegments + 1;
        int rows = latitudeSegments + 1;

        int verticesPerPearl = columns * rows;
        int trianglesPerPearl = longitudeSegments * latitudeSegments * 6;

        Vector3[] vertices = new Vector3[count * verticesPerPearl];
        Vector2[] uvs = new Vector2[count * verticesPerPearl];
        int[] triangles = new int[count * trianglesPerPearl];

        for (int p = 0; p < count; p++)
        {
            int vertexBase = p * verticesPerPearl;
            Vector3 center = pearlCenters[p];

            for (int lat = 0; lat <= latitudeSegments; lat++)
            {
                float v = (float)lat / latitudeSegments;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int lon = 0; lon <= longitudeSegments; lon++)
                {
                    float u = (float)lon / longitudeSegments;
                    float theta = u * Mathf.PI * 2f;

                    int index = vertexBase + lat * columns + lon;

                    vertices[index] = center + new Vector3(
                        sinPhi * Mathf.Cos(theta) * pearlRadius,
                        cosPhi * pearlRadius,
                        sinPhi * Mathf.Sin(theta) * pearlRadius
                    );

                    uvs[index] = new Vector2(u, v);
                }
            }

            int t = p * trianglesPerPearl;

            for (int lat = 0; lat < latitudeSegments; lat++)
            {
                for (int lon = 0; lon < longitudeSegments; lon++)
                {
                    int a = vertexBase + lat * columns + lon;
                    int b = vertexBase + (lat + 1) * columns + lon;
                    int c = b + 1;
                    int d = a + 1;

                    triangles[t++] = a;
                    triangles[t++] = d;
                    triangles[t++] = b;

                    triangles[t++] = b;
                    triangles[t++] = d;
                    triangles[t++] = c;
                }
            }
        }

        pearlMesh.Clear();
        pearlMesh.vertices = vertices;
        pearlMesh.uv = uvs;
        pearlMesh.triangles = triangles;
        pearlMesh.RecalculateNormals();
        pearlMesh.RecalculateBounds();

        targetRenderer.enabled = true;
    }
}
using UnityEngine;
using UnityEngine.Rendering;

public class FloatNumberManager : GameBaseComponent, IUpdatableComponent
{
    public ComponentUpdateOrder UpdateOrder { get { return ComponentUpdateOrder.FloatNumber; } }
    private static FloatNumberManager _instance;

    [SerializeField]
    private MeshFilter _meshFilter;
    [SerializeField]
    private MeshRenderer _meshRenderer;
    [SerializeField]
    private string _sortingLayer;
    [SerializeField] 
    private int _maxSpawnPerFrame = 32;   // 每渲染帧最多生成多少条飘字

    private const float FloatNumberLife = 1.5f; // 飘字持续时间
    private const int MaxDisplayNum = 5120; // 同时存活的飘字上限
    private const byte MaxDigits = 6; // 飘字最大位数
    private static readonly int MaxValue = (int)Mathf.Pow(10, MaxDigits) - 1; // 数字显示上限，超过该值时Clamp为该值。
    private static readonly Vector3 FloatNumberInitialVerlocity = Vector3.up;

    private Mesh _mesh;
    private FloatNumberData[] _pool = new FloatNumberData[MaxDisplayNum];// 缓存（循环数组）

    private int _activeCount; // 已激活的飘字数量。
    private int _beginIndex; // 队头（最旧元素）的下标

    private bool _isActive;
    private int _spawnFrame = -1;
    private int _spawnedThisFrame;

    public override void Init()
    {
        _mesh = new();
        // 顶点索引编号的存储格式。默认是IndexFormat.UInt16，但由于项目最大索引编号是5120x6x4=122,880 > 65536,所以需要设置。
        _mesh.indexFormat = IndexFormat.UInt32;
        // 标记为动态网格，声明网格会被一直修改。会影响图形API在缓存时使用不同的策略
        _mesh.MarkDynamic();

        _meshFilter.mesh = _mesh;
        _meshRenderer.sortingLayerName = _sortingLayer;

        _instance = this;
        _beginIndex = _activeCount = 0;
        _spawnFrame = -1;
        _isActive = GameSetting.IsShowDamageNumber;
        UpdatableComponentManager.Register(this);
    }

    public static void AddFloatNumber(Vector3 worldPos, int value)
    {
        if (_instance == null) return;
        if (!GameSetting.IsShowDamageNumber) return;
        if (value <= 0) return;

        if (_instance._spawnFrame != Time.frameCount)
        {
            _instance._spawnFrame = Time.frameCount;
            _instance._spawnedThisFrame = 0;
        }

        if (_instance._spawnedThisFrame >= _instance._maxSpawnPerFrame) return;
        _instance._spawnedThisFrame++;

        if (_instance._activeCount >= MaxDisplayNum)
        {
            // 抛弃最早入队数字
            Plus(ref _instance._beginIndex);
        }
        else
        {
            _instance._activeCount++;
        }

        ref var d = ref _instance._pool[_instance.IndexAt(_instance._activeCount - 1)];
        d.position = worldPos + new Vector3(Random.Range(-0.2f, 0.2f), 0.5f);
        d.velocity = FloatNumberInitialVerlocity;
        d.value = Mathf.Min(value, MaxValue);
        d.digits = GetDigits(d.value);
        d.age = 0;
    }

    public void OnUpdate(float deltaTime)
    {
        var isActive = GameSetting.IsShowDamageNumber;
        if(isActive != _isActive )
        {
            _isActive = isActive;
            if(isActive == false)
            {
                _mesh.Clear();
            }
        }

        if (!_isActive) return;

        int expiredCount = 0;
        for (int i = 0; i < _activeCount; i++)
        {
            ref var d = ref _pool[IndexAt(i)];
            d.age += deltaTime;
            if (d.age >= FloatNumberLife)
            {
                expiredCount++;
                continue;
            }
            d.position += d.velocity * deltaTime;
        }
        // 把队头这批过期元素移出队列
        Plus(ref _beginIndex, expiredCount);
        _activeCount -= expiredCount;
        BuildMesh();
    }

    private Vector3[] verts = new Vector3[MaxDisplayNum * 4 * MaxDigits]; // 顶点
    private Vector2[] uvs = new Vector2[MaxDisplayNum * 4 * MaxDigits]; // uv
    private Color32[] colors = new Color32[MaxDisplayNum * 4 * MaxDigits]; // 颜色
    private int[] tris = new int[MaxDisplayNum * 6 * MaxDigits]; // 三角形
    private int vCount, tCount;

    // 1个数位 = 2个三角形 = 4个顶点（顶点坐标 + UV + 顶点色）
    private void BuildMesh()
    {
        if (_activeCount == 0 && vCount == 0) return;

        vCount = tCount = 0;
        float camScale = 3f / GameSetting.CameraSize;   // 相机缩放，保证世界空间大小合适

        for (int i = 0; i < _activeCount; i++)
        {
            ref var d = ref _pool[IndexAt(i)];
            float t = d.age / FloatNumberLife;
            // 最后 1/3 淡出（是否生效取决于材质是否有处理alpha通道）
            byte a = (byte)(255 * Mathf.Clamp01((1f - t) * 3f));   
            Color32 c = Color.white; c.a = a;

            float s = camScale;
            int val = d.value;
            int n = d.digits;

            // 飘字总宽度
            float totalW = n * s;
            // 最左边的坐标 = 中点往左偏移一半总宽度
            Vector3 origin = d.position - new Vector3(totalW * 0.5f, 0f, 0f);

            for (int k = 0; k < n; k++)
            {
                int digit = val % 10;// 取个位
                val /= 10;
                int pos = n - 1 - k;   // 从右到左计算偏移位数

                float x0 = origin.x + pos * s;
                float x1 = x0 + s;
                float y0 = d.position.y;
                float y1 = y0 + s;

                int vi = vCount;
                verts[vi + 0] = new Vector3(x0, y0, 0); // 左下
                verts[vi + 1] = new Vector3(x0, y1, 0); // 左上
                verts[vi + 2] = new Vector3(x1, y1, 0); // 右上
                verts[vi + 3] = new Vector3(x1, y0, 0); // 右下

                // 图集排列顺序：[0][1][2][3][4][5][6][7][8][9]
                // UV的原点在左下角
                float u0 = digit / 10f, u1 = (digit + 1) / 10f;
                uvs[vi + 0] = new Vector2(u0, 0); // 左下
                uvs[vi + 1] = new Vector2(u0, 1); // 左上
                uvs[vi + 2] = new Vector2(u1, 1); // 右上
                uvs[vi + 3] = new Vector2(u1, 0); // 右下

                // 顶点颜色始终统一
                colors[vi + 0] = colors[vi + 1] = colors[vi + 2] = colors[vi + 3] = c;

                // 三角形连线，按顺时针连
                tris[tCount + 0] = vi; tris[tCount + 1] = vi + 1; tris[tCount + 2] = vi + 2;
                tris[tCount + 3] = vi; tris[tCount + 4] = vi + 2; tris[tCount + 5] = vi + 3;
                vCount += 4; tCount += 6;
            }
        }

        // 清空网格数据，重新绘制。
        _mesh.Clear();
        // 只需要渲染有效数据，抛弃无效顶点;
        _mesh.SetVertices(verts, 0, vCount);
        _mesh.SetUVs(0, uvs, 0, vCount);
        _mesh.SetColors(colors, 0, vCount);
        _mesh.SetTriangles(tris, 0, tCount, 0, false);
    }


    // 从_beginIndex开始，经过offset偏移的实际数组下标。
    private int IndexAt(int offset)
    {
        int i = _beginIndex + offset;
        return i >= MaxDisplayNum ? i - MaxDisplayNum : i;
    }

    // 获取数字的位数（十进制）
    private static byte GetDigits(int value)
    {
        if (value <= 0) return 1;
        byte digits = (byte)(Mathf.FloorToInt(Mathf.Log10(value)) + 1);
        if(digits > MaxDigits)
        {
            digits = MaxDigits;
        }
        return digits;
    }

    private static void Plus(ref int index, int n = 1)
    {
        int max = MaxDisplayNum;
        index += n;
        index %= max;
    }
    public override void UnInit()
    {
        // new Mesh() 是运行时创建的 native 对象，Unity 的 GC 不会自动回收，需要手动销毁
        if (_mesh != null) Destroy(_mesh); 
        if (_instance == this) _instance = null;
        UpdatableComponentManager.Unregister(this);
    }

}


public struct FloatNumberData
{
    public Vector3 position;        // 世界坐标
    public Vector3 velocity; // 速度
    public int value;      // 数值
    public byte digits;     // 位数
    public float age; // 已存在年龄
}
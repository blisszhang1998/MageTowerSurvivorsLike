using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 游戏内实时性能 HUD（由 GameUI 的 Monitor 按钮开关，OpenView / CloseView / IsOpening 契约不变）。
///
/// 数据来源分两层，目的是让**正式发布包（未勾 Development Build）里也有数据**：
/// 1. 自采层：帧时间 / FPS / 最差帧 / 1% low / GC 次数 / 托管堆，全部走运行时 API，任何构建都有数据。
/// 2. 计数器层：渲染计数、内存细分、CPU-GPU 帧时间拆分走 ProfilerRecorder。
///    ProfilerRecorder 在非 Development Build 里可用，但只有一部分计数器有数据
///    （渲染的 Batches / SetPass / Triangles / Vertices、内存的 Total Used / Reserved / System 等可用；
///     GC Allocated In Frame、纹理与对象细分计数不可用），因此这里在首次打开时**逐个探测**，
///     拿不到数据的行显示 N/A，而不是把 0 当数据展示。
///
/// 采样与渲染分离：每帧只做整数累加（零分配、不碰字符串），每 0.5 秒做一次快照，
/// 只有当前 tab 的文本会重建，且内容不变就不赋值 —— 避免 HUD 自己的刷新开销被算进它自己统计的 1% low。
/// 指标按 MonitorTab 分成三页，用 SetTab 切换（当前三个 tab 共用 Frame Time 这一个 Text）。
/// </summary>
public class UIMonitor : MonoBehaviour
{
    #region 参数

    private const float RefreshInterval = 0.5f;      // UI 文本刷新周期（秒）
    private const float WindowSeconds = 5f;          // 帧时间统计窗口（秒）
    private const int WindowCapacity = 2048;         // 帧窗口环形缓冲容量（必须是 2 的幂）
    private const int WindowMask = WindowCapacity - 1;
    private const int MinWindowSamples = 30;         // 样本少于此值时不显示最差帧 / 1% low
    private const double OutlierFrame = 0.5;         // 单帧超过此秒数视为加载 / 失焦 / 断点，整窗重同步
    private const int WarmupFrames = 2;              // 打开 HUD 后跳过的帧数（StartNew 与首次排版的开销）
    private const long MinSaneBytes = 1024L * 1024L; // 内存类指标小于 1MB 视为无效数据
    private const long NoData = long.MinValue;       // 采样函数用它表示"本窗口没有有效数据"

    [SerializeField]
    private Text _monitorText;
    [SerializeField]
    private bool _logAvailability = true;           // 首次打开时打一条日志，列出各指标的数据来源
    [SerializeField]
    private CButton[] _tabButtons;

    #endregion

    #region 指标模型

    /// <summary>HUD 的分页，每个 tab 显示一组指标，由 SetTab 切换。</summary>
    public enum MonitorTab
    {
        FrameTime = 0,  // FPS / Frame / Worst / 1% Low / CPU / GPU
        Render = 1,     // Batches / SetPass / Draws / Tris / Verts
        Memory = 2,     // 内存细分 + GC 压力
    }

    /// <summary>指标的内部分组，与 MonitorTab 一一对应（对应关系见 ToGroup，不要依赖两个枚举的序号相等）。</summary>
    private enum MetricGroup
    {
        Frame = 0,
        Render = 1,
        Memory = 2,
    }

    /// <summary>原始单位约定：时间类=纳秒（与 ProfilerRecorder 一致），字节类=字节，计数=个，频率/速率=×100。</summary>
    private enum MetricFormat
    {
        RawCount,       // 原样整数
        CountK,         // 一万以上显示成 12.3k
        MilliSeconds,   // 纳秒 -> ms
        Fps,            // 帧时间（纳秒）-> FPS
        MegaBytes,      // 字节 -> MB
        KbPerFrame,     // 字节 -> KB
        PerSecond,      // ×100 -> 次/秒
        MbPerMinute,    // ×100 -> MB/min（带符号）
    }

    private enum MetricState
    {
        Available,      // 至少有一个可用的数据源（recorder 或 Sampler）
        Unavailable,    // 这个构建里拿不到，显示 N/A
    }

    /// <summary>一个指标行：声明（BuildSlots 里填一次）+ 运行期累加 + 文本缓存。</summary>
    private sealed class MetricSlot
    {
        // ---- 声明 ----
        public string Label;
        public MetricGroup Group;
        public MetricFormat Format;
        public ProfilerCategory Category;
        public string StatName;         // null 表示没有 recorder，只用 Sampler
        public Func<long> Sampler;      // 兜底 / 纯自采源，返回原始单位；返回 NoData 表示本次无有效数据
        public long MinSane;            // >0 时，低于该值视为无效数据（如 0 内存、0 GPU 耗时）
        public long WarnAbove;          // >0 时，达到该值标黄
        public long BadAbove;           // >0 时，达到该值标红
        public bool ShowMax;            // 是否额外显示窗口峰值

        // ---- 运行期 ----
        public MetricState State;
        public ProfilerRecorder Recorder;
        public long Sum;
        public long Max;
        public int Samples;
        public bool HasNoData;
        public long SnapshotAvg;        // 快照时固化，渲染期只读
        public long SnapshotMax;
    }

    private readonly List<MetricSlot> _slots = new List<MetricSlot>();
    private bool _built;
    private bool _probed;

    #endregion

    #region 采样状态

    // 帧窗口（环形缓冲，单位秒）：head 为下一个写入位置，最旧的样本在 (head - count) & mask
    private readonly float[] _window = new float[WindowCapacity];
    private readonly float[] _scratch = new float[WindowCapacity];
    private int _windowHead;
    private int _windowCount;
    private double _windowSpan;         // 窗口内 dt 之和

    private struct FrameSnapshot
    {
        public int Count;
        public long AvgNs;              // 窗口平均帧时间
        public long WorstNs;            // 窗口内最差帧
        public long Low1Ns;             // 最差 1% 帧时间的均值
    }

    private FrameSnapshot _snapshot;

    // GC 压力：基准值 -> 每次快照算出速率（×100，保留一位小数）
    private int _gc0Base;
    private int _gc1Base;
    private int _gc2Base;
    private long _heapBase;
    private long _gc0Rate;              // Gen0 次数/秒
    private long _gc1Rate;              // Gen1 + Gen2 次数/秒
    private long _heapGrowth;           // 托管堆增长 MB/min

    private double _sinceSnapshot;      // 距上次快照的有效帧累计时长（暂停 / 离群帧不计入）

    #endregion

    #region 生命周期

    private Coroutine _runningCoroutine;
    private bool _isOpen = false;
    private int _warmupFrames;
    private bool _needsResync;

    private readonly StringBuilder _sb = new StringBuilder(512);
    private readonly bool[] _sectionDirty = new bool[3];
    private readonly string[] _sectionCache = new string[3];
    private MonitorTab _tab = MonitorTab.FrameTime;

    private readonly Color SelectedColor = new Color32(0, 124, 194, 255);
    private readonly Color UnselectedColor = Color.gray;

    public bool IsOpening
    {
        get
        {
            return _isOpen;
        }
    }

    private void SetFrameTab()
    {
        SetTab(MonitorTab.FrameTime);
    }

    private void SetRenderTab()
    {
        SetTab(MonitorTab.Render);
    }

    private void SetMemoryTab()
    {
        SetTab(MonitorTab.Memory);
    }

    private void BindTabButton()
    {
        if(_tabButtons.Length > (int)MonitorTab.FrameTime)
        {
            _tabButtons[(int)MonitorTab.FrameTime].Bind(SetFrameTab);
        }
        if (_tabButtons.Length > (int)MonitorTab.Render)
        {
            _tabButtons[(int)MonitorTab.Render].Bind(SetRenderTab);
        }
        if (_tabButtons.Length > (int)MonitorTab.Memory)
        {
            _tabButtons[(int)MonitorTab.Memory].Bind(SetMemoryTab);
        }
    }

    /// <summary>
    /// 切换显示的分页。切换后强制重建目标分块 —— 三个 tab 现在共用同一个 Text，
    /// 不把缓存置空的话会因为"内容没变"而跳过赋值，画面停在上一个 tab 的内容上。
    /// </summary>
    private void SetTab(MonitorTab tab)
    {
        if (_tab == tab) return;

        _tab = tab;

        int index = (int)ToGroup(tab);
        _sectionCache[index] = null;
        _sectionDirty[index] = true;
        UpdateTabUI();
    }

    private void UpdateTabUI()
    {
        var selected_value = (int)_tab;
        foreach (MonitorTab tab in Enum.GetValues(typeof(MonitorTab)))
        {
            var value = (int)tab;
            if (value >= 0 && value < _tabButtons.Length)
            {
                var color = value == selected_value ? SelectedColor : UnselectedColor;
                _tabButtons[value].gameObject.GetComponent<Text>().color = color;
            }
        }
    }

    public void OpenView()
    {
        if (_isOpen) return;

        gameObject.SetActive(true);     // 必须先激活，非激活对象上不能 StartCoroutine
        BuildSlots();
        ProbeSlots();                   // 只在首次真正探测（结论缓存），之后只按结论重新 StartNew
        StartRecorders();

        ResyncAll();
        _warmupFrames = WarmupFrames;
        _runningCoroutine = StartCoroutine(UpdateMonitorDataCoroutine());
        _isOpen = true;
        BindTabButton();
        UpdateTabUI();
    }

    public void CloseView()
    {
        if (!_isOpen) return;
        _isOpen = false;

        if (_runningCoroutine != null)
        {
            StopCoroutine(_runningCoroutine);
            _runningCoroutine = null;
        }

        for (int i = 0; i < _slots.Count; i++)
        {
            DisposeRecorder(ref _slots[i].Recorder);
        }

        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        // 外部直接 SetActive(false) 或对象被销毁时的兜底（OnDisable 在 OnDestroy 之前也会触发）
        CloseView();
    }

    private static void DisposeRecorder(ref ProfilerRecorder recorder)
    {
        // ProfilerRecorder 是 struct，Dispose 必须走 ref：副本 Dispose 等于没释放，重复 Dispose 要防住
        if (recorder.Valid)
        {
            recorder.Dispose();
        }

        recorder = default;
    }

    #endregion

    #region 指标表（新增指标只需要在这里加一行）

    private void BuildSlots()
    {
        if (_built) return;
        _built = true;

        // ---------- 帧：自采，任何构建都有数据（原始单位纳秒；阈值 20ms≈50fps，33ms≈30fps）----------
        AddDerived("FPS", MetricFormat.Fps, SampleFps, 20_000_000L, 33_000_000L);
        AddDerived("Frame", MetricFormat.MilliSeconds, SampleFrameNs, 20_000_000L, 33_000_000L);
        AddDerived("Worst", MetricFormat.MilliSeconds, SampleWorstNs, 33_000_000L, 50_000_000L);
        AddDerived("1% Low", MetricFormat.Fps, SampleLow1Ns, 33_000_000L, 50_000_000L);

        // CPU / GPU 拆分：Internal 类里的帧时间计数器（纳秒）。
        // 只在打开 HUD 时挂载 —— Unity 只为已挂载的计数器采集，正式包里也会自动启用该特性，关闭 HUD 后零开销。
        // 不支持的平台 GPU Frame Time 恒为 0，MinSane=1 会让它显示成 N/A 而不是 0.0ms。
        AddRecorder("CPU", MetricGroup.Frame, MetricFormat.MilliSeconds, ProfilerCategory.Internal,
            "CPU Main Thread Frame Time", 1, null, true);
        AddRecorder("GPU", MetricGroup.Frame, MetricFormat.MilliSeconds, ProfilerCategory.Internal,
            "GPU Frame Time", 1, null, true);

        // ---------- 渲染：正式包可用。注意读数天然包含 HUD 自己的绘制，会比关掉 HUD 时高一点 ----------
        AddRecorder("Batches", MetricGroup.Render, MetricFormat.RawCount, ProfilerCategory.Render, "Batches Count", 0, null);
        AddRecorder("SetPass", MetricGroup.Render, MetricFormat.RawCount, ProfilerCategory.Render, "SetPass Calls Count", 0, null);
        AddRecorder("Draws", MetricGroup.Render, MetricFormat.RawCount, ProfilerCategory.Render, "Draw Calls Count", 0, null);
        AddRecorder("Tris", MetricGroup.Render, MetricFormat.CountK, ProfilerCategory.Render, "Triangles Count", 0, null);
        AddRecorder("Verts", MetricGroup.Render, MetricFormat.CountK, ProfilerCategory.Render, "Vertices Count", 0, null);

        // ---------- 内存：recorder 优先，静态 API 兜底（官方保证内存类静态方法不需要 Development Build）----------
        AddRecorder("Total", MetricGroup.Memory, MetricFormat.MegaBytes, ProfilerCategory.Memory,
            "Total Used Memory", MinSaneBytes, UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong);
        AddRecorder("Reserved", MetricGroup.Memory, MetricFormat.MegaBytes, ProfilerCategory.Memory,
            "Total Reserved Memory", MinSaneBytes, UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong);
        // GetMonoUsedSizeLong 在 Profiler 不可用时返回 0，所以托管堆兜底用 GC.GetTotalMemory(false)
        AddRecorder("Managed", MetricGroup.Memory, MetricFormat.MegaBytes, ProfilerCategory.Memory,
            "GC Used Memory", MinSaneBytes, SampleManagedHeap);
        AddRecorder("System", MetricGroup.Memory, MetricFormat.MegaBytes, ProfilerCategory.Memory,
            "System Used Memory", MinSaneBytes, null);
        // 纹理等细分内存在正式包里拿不到（GetAllocatedMemoryForGraphicsDriver / GetRuntimeMemorySizeLong 是开发版专用）
        AddRecorder("Tex", MetricGroup.Memory, MetricFormat.MegaBytes, ProfilerCategory.Memory,
            "Texture Memory", MinSaneBytes, null);

        // ---------- GC 压力 ----------
        // 编辑器 / 开发包：每帧 GC 分配字节数，定位"哪一帧在分配"的主指标
        AddRecorder("GC alloc/frame", MetricGroup.Memory, MetricFormat.KbPerFrame, ProfilerCategory.Memory,
            "GC Allocated In Frame", 0, null, true);
        // 正式包降级判据：Gen0 频率上升 或 堆持续线性增长，等价说明分配压力失控
        AddSampler("Gen0/s", MetricGroup.Memory, MetricFormat.PerSecond, SampleGc0Rate);
        AddSampler("Gen1+/s", MetricGroup.Memory, MetricFormat.PerSecond, SampleGc1Rate);
        AddSampler("Heap drift", MetricGroup.Memory, MetricFormat.MbPerMinute, SampleHeapGrowth);
    }

    private void AddDerived(string label, MetricFormat format, Func<long> sampler, long warnAbove, long badAbove)
    {
        _slots.Add(new MetricSlot
        {
            Label = label,
            Group = MetricGroup.Frame,
            Format = format,
            StatName = null,
            Sampler = sampler,
            WarnAbove = warnAbove,
            BadAbove = badAbove,
        });
    }

    private void AddSampler(string label, MetricGroup group, MetricFormat format, Func<long> sampler)
    {
        _slots.Add(new MetricSlot
        {
            Label = label,
            Group = group,
            Format = format,
            StatName = null,
            Sampler = sampler,
        });
    }

    private void AddRecorder(string label, MetricGroup group, MetricFormat format, ProfilerCategory category,
        string statName, long minSane, Func<long> fallback, bool showMax = false)
    {
        _slots.Add(new MetricSlot
        {
            Label = label,
            Group = group,
            Format = format,
            Category = category,
            StatName = statName,
            MinSane = minSane,
            Sampler = fallback,
            ShowMax = showMax,
        });
    }

    #endregion

    #region 自采采样源

    private long SampleFps()
    {
        return _snapshot.Count > 0 ? _snapshot.AvgNs : NoData;
    }

    private long SampleFrameNs()
    {
        return _snapshot.Count > 0 ? _snapshot.AvgNs : NoData;
    }

    private long SampleWorstNs()
    {
        return _snapshot.Count >= MinWindowSamples ? _snapshot.WorstNs : NoData;
    }

    private long SampleLow1Ns()
    {
        return _snapshot.Count >= MinWindowSamples ? _snapshot.Low1Ns : NoData;
    }

    private static long SampleManagedHeap()
    {
        return GC.GetTotalMemory(false);
    }

    private long SampleGc0Rate()
    {
        return _gc0Rate;
    }

    private long SampleGc1Rate()
    {
        return _gc1Rate;
    }

    private long SampleHeapGrowth()
    {
        return _heapGrowth;
    }

    #endregion

    #region 探测

    /// <summary>逐个确认哪些计数器在当前构建里真的有数据。</summary>
    private void ProbeSlots()
    {
        if (_probed) return;
        _probed = true;

        int recorderCount = 0;
        int fallbackCount = 0;
        int unavailableCount = 0;

        for (int i = 0; i < _slots.Count; i++)
        {
            MetricSlot slot = _slots[i];

            if (slot.StatName == null)
            {
                slot.State = MetricState.Available;     // 纯自采源，任何构建都有数据
                continue;
            }

            slot.Recorder = ProfilerRecorder.StartNew(slot.Category, slot.StatName);
            if (slot.Recorder.Valid)
            {
                slot.State = MetricState.Available;
                recorderCount++;
            }
            else if (slot.Sampler != null)
            {
                slot.State = MetricState.Available;     // 降级到静态 API
                fallbackCount++;
            }
            else
            {
                slot.State = MetricState.Unavailable;
                unavailableCount++;
            }
        }

        if (_logAvailability)
        {
            Debug.Log($"[UIMonitor] 指标探测：recorder={recorderCount} fallback={fallbackCount} " +
                      $"unavailable={unavailableCount} | devBuild={Debug.isDebugBuild} | unity={Application.unityVersion}" +
                      "\n" + DescribeSources());
        }
    }

    /// <summary>
    /// 每个需要探测的指标最终拿到了哪种数据源：R=ProfilerRecorder，S=兜底静态 API，X=拿不到（显示 N/A）。
    /// 名字写错不会编译报错，只会静默变成 X，所以这条日志是校准 BuildSlots 里计数器名字的主要手段。
    /// 探测只在首次打开 HUD 时做一次，改了名字要重进 Play 模式才会重新探测。
    /// </summary>
    private string DescribeSources()
    {
        StringBuilder sb = new StringBuilder(256);
        for (int i = 0; i < _slots.Count; i++)
        {
            MetricSlot slot = _slots[i];
            if (slot.StatName == null) continue;

            if (slot.State == MetricState.Unavailable)
            {
                sb.Append(slot.Label).Append("=X  ");
            }
            else if (slot.Recorder.Valid)
            {
                sb.Append(slot.Label).Append("=R  ");
            }
            else
            {
                sb.Append(slot.Label).Append("=S  ");
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// 后续每次打开 HUD 时重新挂载 recorder，挂不上的就地降级。
    /// 上次没拿到的指标这里会再试一次（但不再打日志）：像 GPU Frame Time 这类计数器，
    /// 可能要等帧时间特性被启用之后才注册，一次探测失败不代表整个会话都拿不到。
    /// </summary>
    private void StartRecorders()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            MetricSlot slot = _slots[i];

            if (slot.StatName == null) continue;
            if (slot.Recorder.Valid) continue;          // 首次探测时已经挂上了

            slot.Recorder = ProfilerRecorder.StartNew(slot.Category, slot.StatName);
            if (slot.Recorder.Valid)
            {
                slot.State = MetricState.Available;
            }
            else
            {
                slot.State = slot.Sampler != null ? MetricState.Available : MetricState.Unavailable;
            }
        }
    }

    #endregion

    #region 采样与刷新

    private IEnumerator UpdateMonitorDataCoroutine()
    {
        // 自己用 realtimeSinceStartupAsDouble 差分：这是唯一不受 Unity 时间系统（timeScale / 平滑 / 钳制）影响的来源，
        // 也不会因为以后有人加了 timeScale = 0 的暂停而让刷新静默停摆。
        double lastTime = Time.realtimeSinceStartupAsDouble;

        while (true)
        {
            yield return null;

            double now = Time.realtimeSinceStartupAsDouble;
            float dt = (float)(now - lastTime);
            lastTime = now;

            SamplePerFrame(dt);

            if (_sinceSnapshot >= RefreshInterval)
            {
                TakeSnapshot(_sinceSnapshot);
                _sinceSnapshot = 0.0;
            }

            RenderDirtySection();
        }
    }

    private void SamplePerFrame(float dt)
    {
        if (_warmupFrames > 0)
        {
            _warmupFrames--;                    // 打开 HUD 那一帧的尖峰不算样本
            return;
        }

        // 本项目是纯逻辑暂停（不动 timeScale）：暂停期间渲染出来的帧是"空转快帧"，喂进去会把 FPS 抬虚。
        // 帧组清空显示 --，但内存 / GC 这类与环境有关的指标继续刷新，免得整块 HUD 看起来像冻死了。
        if (GameSetting.IsPause)
        {
            _needsResync = true;
            _windowHead = 0;
            _windowCount = 0;
            _windowSpan = 0.0;
            AccumulateSlots();
            _sinceSnapshot += dt;
            return;
        }

        if (_needsResync)
        {
            ResyncAll();                        // 恢复后的第一帧只做重置，不入样
            _needsResync = false;
            return;
        }

        if (dt <= 0f)
        {
            return;
        }

        if (dt > OutlierFrame)
        {
            ResyncAll();                        // 加载 / 失焦 / 断点，不当成"一帧"
            return;
        }

        PushFrame(dt);
        AccumulateSlots();
        _sinceSnapshot += dt;
    }

    private void PushFrame(float dt)
    {
        if (_windowCount == WindowCapacity)
        {
            _windowSpan -= _window[_windowHead];    // 容量满时 head 指向最旧的样本，直接覆盖
        }
        else
        {
            _windowCount++;
        }

        _window[_windowHead] = dt;
        _windowHead = (_windowHead + 1) & WindowMask;
        _windowSpan += dt;

        // 按时间窗淘汰最旧的样本（没到容量上限时靠这里维持 5 秒窗口）
        while (_windowCount > 0)
        {
            float oldest = _window[(_windowHead - _windowCount) & WindowMask];
            if (_windowSpan - oldest <= WindowSeconds)
            {
                break;
            }

            _windowSpan -= oldest;
            _windowCount--;
        }
    }

    private void AccumulateSlots()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            MetricSlot slot = _slots[i];
            if (slot.State == MetricState.Unavailable) continue;

            long raw;
            if (slot.Recorder.Valid)
            {
                raw = slot.Recorder.LastValue;
            }
            else if (slot.Sampler != null)
            {
                raw = slot.Sampler();
            }
            else
            {
                continue;
            }

            if (raw == NoData)
            {
                slot.HasNoData = true;
                continue;
            }

            if (slot.Samples == 0)
            {
                slot.Max = raw;
            }
            else if (raw > slot.Max)
            {
                slot.Max = raw;
            }

            slot.Sum += raw;
            slot.Samples++;
        }
    }

    private void TakeSnapshot(double activeSeconds)
    {
        ComputeFrameSnapshot();

        for (int i = 0; i < _slots.Count; i++)
        {
            MetricSlot slot = _slots[i];

            if (slot.State == MetricState.Unavailable || slot.HasNoData || slot.Samples == 0)
            {
                slot.SnapshotAvg = NoData;
                slot.SnapshotMax = NoData;
            }
            else
            {
                slot.SnapshotAvg = slot.Sum / slot.Samples;
                slot.SnapshotMax = slot.Max;
            }

            slot.Sum = 0;
            slot.Max = 0;
            slot.Samples = 0;
            slot.HasNoData = false;
        }

        UpdateGcRates(activeSeconds);
        MarkAllSectionsDirty();
    }

    private void ComputeFrameSnapshot()
    {
        int count = _windowCount;
        if (count == 0)
        {
            _snapshot.Count = 0;
            _snapshot.AvgNs = 0;
            _snapshot.WorstNs = 0;
            _snapshot.Low1Ns = 0;
            return;
        }

        for (int i = 0; i < count; i++)
        {
            _scratch[i] = _window[(_windowHead - count + i) & WindowMask];
        }

        Array.Sort(_scratch, 0, count);

        int worstCount = Mathf.Max(1, count / 100);     // 最差 1% 的样本个数
        float worstSum = 0f;
        for (int i = count - worstCount; i < count; i++)
        {
            worstSum += _scratch[i];
        }

        _snapshot.Count = count;
        _snapshot.AvgNs = (long)(_windowSpan / count * 1000000000.0);            // FPS = 帧数 / Σdt，而不是 mean(1/dt)
        _snapshot.WorstNs = (long)(_scratch[count - 1] * 1000000000.0);
        _snapshot.Low1Ns = (long)(worstSum / worstCount * 1000000000.0);         // 1% low = 最差 1% 帧时间的均值
    }

    private void UpdateGcRates(double activeSeconds)
    {
        if (activeSeconds <= 0.0)
        {
            return;
        }

        int gc0 = GC.CollectionCount(0);
        int gc1 = GC.CollectionCount(1);
        int gc2 = GC.CollectionCount(2);
        long heap = GC.GetTotalMemory(false);

        _gc0Rate = (long)((gc0 - _gc0Base) / activeSeconds * 100.0);
        _gc1Rate = (long)((gc1 - _gc1Base + gc2 - _gc2Base) / activeSeconds * 100.0);
        _heapGrowth = (long)((heap - _heapBase) / 1048576.0 / activeSeconds * 60.0 * 100.0);

        _gc0Base = gc0;
        _gc1Base = gc1;
        _gc2Base = gc2;
        _heapBase = heap;
    }

    private void ResyncAll()
    {
        _windowHead = 0;
        _windowCount = 0;
        _windowSpan = 0.0;
        _sinceSnapshot = 0.0;
        _snapshot.Count = 0;
        _snapshot.AvgNs = 0;
        _snapshot.WorstNs = 0;
        _snapshot.Low1Ns = 0;

        _gc0Base = GC.CollectionCount(0);
        _gc1Base = GC.CollectionCount(1);
        _gc2Base = GC.CollectionCount(2);
        _heapBase = GC.GetTotalMemory(false);
        _gc0Rate = 0;
        _gc1Rate = 0;
        _heapGrowth = 0;

        for (int i = 0; i < _slots.Count; i++)
        {
            MetricSlot slot = _slots[i];
            slot.Sum = 0;
            slot.Max = 0;
            slot.Samples = 0;
            slot.HasNoData = false;
            slot.SnapshotAvg = NoData;
            slot.SnapshotMax = NoData;
        }

        MarkAllSectionsDirty();
    }

    #endregion

    #region 输出

    private void MarkAllSectionsDirty()
    {
        for (int i = 0; i < _sectionDirty.Length; i++)
        {
            _sectionDirty[i] = true;
        }
    }

    /// <summary>tab 与内部分组的对应关系（别用强制转换，两个枚举的顺序将来不一定一样）。</summary>
    private static MetricGroup ToGroup(MonitorTab tab)
    {
        switch (tab)
        {
            case MonitorTab.Render: return MetricGroup.Render;
            case MonitorTab.Memory: return MetricGroup.Memory;
            default: return MetricGroup.Frame;
        }
    }

    /// <summary>
    /// tab -> 显示它的 Text。
    /// </summary>
    private Text GetTabText(MonitorTab tab)
    {
        return _monitorText;
    }

    /// <summary>只渲染当前 tab 的分块：每帧最多一次，且内容与上次相同就完全不赋值。</summary>
    private void RenderDirtySection()
    {
        MetricGroup group = ToGroup(_tab);
        int index = (int)group;

        if (!_sectionDirty[index]) return;

        Text target = GetTabText(_tab);
        if (target == null) return;

        _sectionDirty[index] = false;

        _sb.Length = 0;
        AppendSection(_sb, group);
        string text = _sb.ToString();

        if (text == _sectionCache[index]) return;

        _sectionCache[index] = text;
        target.text = text;
    }

    private void AppendSection(StringBuilder sb, MetricGroup group)
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            MetricSlot slot = _slots[i];
            if (slot.Group != group) continue;

            sb.Append(slot.Label).Append(": ");
            AppendValue(sb, slot);
            sb.Append('\n');
        }
    }

    private void AppendValue(StringBuilder sb, MetricSlot slot)
    {
        if (slot.State == MetricState.Unavailable)
        {
            sb.Append("<color=#808080>N/A</color>");
            return;
        }

        long raw = slot.SnapshotAvg;
        if (raw == NoData)
        {
            sb.Append("<color=#808080>--</color>");
            return;
        }

        if (slot.MinSane > 0 && raw < slot.MinSane)
        {
            sb.Append("<color=#808080>N/A</color>");    // 0 内存 / 0 GPU 耗时这类垃圾数据不当数据看
            return;
        }

        bool bad = slot.BadAbove > 0 && raw >= slot.BadAbove;
        bool warn = !bad && slot.WarnAbove > 0 && raw >= slot.WarnAbove;
        if (bad)
        {
            sb.Append("<color=#FF6666>");
        }
        else if (warn)
        {
            sb.Append("<color=#FFD24A>");
        }

        AppendFormatted(sb, raw, slot.Format);

        if (bad || warn)
        {
            sb.Append("</color>");
        }

        if (slot.ShowMax && slot.SnapshotMax != NoData && slot.SnapshotMax > 0)
        {
            sb.Append(" (max ");
            AppendFormatted(sb, slot.SnapshotMax, slot.Format);
            sb.Append(')');
        }
    }

    private static void AppendFormatted(StringBuilder sb, long raw, MetricFormat format)
    {
        switch (format)
        {
            case MetricFormat.RawCount:
                sb.Append(raw);
                break;
            case MetricFormat.CountK:
                if (raw >= 10000)
                {
                    sb.Append((raw / 1000f).ToString("F1")).Append('k');
                }
                else
                {
                    sb.Append(raw);
                }
                break;
            case MetricFormat.MilliSeconds:
                sb.Append((raw / 1000000f).ToString("F1")).Append("ms");   // 纳秒 -> 毫秒，必须浮点除
                break;
            case MetricFormat.Fps:
                sb.Append(raw > 0 ? (1000000000f / raw).ToString("F0") : "0").Append(" FPS");
                break;
            case MetricFormat.MegaBytes:
                sb.Append((raw / 1048576.0).ToString("F1")).Append("MB");  // 字节 -> MB，必须浮点除
                break;
            case MetricFormat.KbPerFrame:
                sb.Append((raw / 1024f).ToString("F1")).Append("KB/f");
                break;
            case MetricFormat.PerSecond:
                sb.Append((raw / 100.0).ToString("F1")).Append("/s");
                break;
            case MetricFormat.MbPerMinute:
                sb.Append((raw / 100.0).ToString("+0.0;-0.0;0.0")).Append("MB/min");
                break;
        }
    }

    #endregion
}

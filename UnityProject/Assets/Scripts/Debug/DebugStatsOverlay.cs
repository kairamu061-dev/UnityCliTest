using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// A debug overlay in the top-left corner: FPS, frame time, CPU/GPU time, draw calls, batches, SetPass calls,
/// triangles and memory. It is created automatically in the Editor and in development builds, survives scene
/// loads, and toggles with F3. It never takes clicks, so the UI under it stays usable.
/// </summary>
public sealed class DebugStatsOverlay : MonoBehaviour
{
    public const string ResourcePath = "DebugOverlay/";
    const float RefreshSeconds = 0.5f;
    const int FrameWindow = 120;

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    VisualElement m_Root;
    Label m_Fps, m_Frame, m_Cpu, m_Gpu, m_DrawCalls, m_SetPass, m_Triangles, m_Memory, m_Gc, m_Scene, m_SrpBatcher;

    ProfilerRecorder m_DrawCallsRecorder;
    ProfilerRecorder m_SetPassRecorder;
    ProfilerRecorder m_TrianglesRecorder;
    ProfilerRecorder m_MainThreadRecorder;
    ProfilerRecorder m_UsedMemoryRecorder;
    ProfilerRecorder m_GcAllocRecorder;

    readonly float[] m_FrameTimes = new float[FrameWindow];
    readonly FrameTiming[] m_FrameTimings = new FrameTiming[1];
    int m_FrameIndex;
    int m_FrameCount;
    float m_NextRefresh;

    public static DebugStatsOverlay Instance { get; private set; }
    /// <summary>Off by default; F3 shows it.</summary>
    public bool Visible { get; private set; }
    public VisualElement Root => m_Root;

    /// <summary>The values shown last refresh; for tests and tools.</summary>
    public DebugStats Stats { get; private set; }

    public struct DebugStats
    {
        public float Fps;
        public float FrameMsAverage;
        public float FrameMsMax;
        public float CpuMainThreadMs;
        public float GpuMs;
        public long DrawCalls;
        public long SetPassCalls;
        public long Triangles;
        /// <summary>Draw calls that went through the SRP Batcher (Editor only, -1 in builds).</summary>
        public int SrpBatcherDrawCalls;
        /// <summary>Objects drawn by those SRP Batcher draw calls (Editor only, -1 in builds).</summary>
        public int SrpBatcherInstances;
        public long UsedMemoryBytes;
        public long GcAllocatedInFrameBytes;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateOnStartup()
    {
        // Only in the Editor and development builds (isDebugBuild is true in both).
        if (Instance || !Debug.isDebugBuild)
            return;
        var settings = Resources.Load<PanelSettings>(ResourcePath + "DebugPanelSettings");
        var uxml = Resources.Load<VisualTreeAsset>(ResourcePath + "DebugOverlay");
        if (!settings || !uxml)
        {
            Debug.LogWarning("DebugStatsOverlay: panel settings or UXML missing under Resources/" + ResourcePath);
            return;
        }
        var go = new GameObject("[Debug Stats Overlay]");
        go.SetActive(false);
        var panel = go.AddComponent<PanelRenderer>();
        panel.panelSettings = settings;
        panel.visualTreeAsset = uxml;
        // DebugPanelSettings has sort order 1000, so this panel draws above the game's panels.
        panel.sortingOrder = 1000;
        go.AddComponent<DebugStatsOverlay>();
        DontDestroyOnLoad(go);
        go.SetActive(true);
    }

    void Awake()
    {
        if (Instance && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        m_PanelRenderer = GetComponent<PanelRenderer>();
        m_PanelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    void OnEnable()
    {
        m_DrawCallsRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        m_SetPassRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        m_TrianglesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        m_MainThreadRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
        m_UsedMemoryRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
        m_GcAllocRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
    }

    void OnDisable()
    {
        m_DrawCallsRecorder.Dispose();
        m_SetPassRecorder.Dispose();
        m_TrianglesRecorder.Dispose();
        m_MainThreadRecorder.Dispose();
        m_UsedMemoryRecorder.Dispose();
        m_GcAllocRecorder.Dispose();
    }

    void OnDestroy()
    {
        if (m_PanelRenderer)
            m_PanelRenderer.UnregisterUIReloadCallback(OnUIReload);
        if (Instance == this)
            Instance = null;
    }

    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (version == m_UIVersion)
            return;
        m_UIVersion = version;
        m_Root = root;
        m_Fps = root.Q<Label>("dbg-fps");
        m_Frame = root.Q<Label>("dbg-frame");
        m_Cpu = root.Q<Label>("dbg-cpu");
        m_Gpu = root.Q<Label>("dbg-gpu");
        m_DrawCalls = root.Q<Label>("dbg-drawcalls");
        m_SetPass = root.Q<Label>("dbg-setpass");
        m_Triangles = root.Q<Label>("dbg-triangles");
        m_Memory = root.Q<Label>("dbg-memory");
        m_Gc = root.Q<Label>("dbg-gc");
        m_Scene = root.Q<Label>("dbg-scene");
        m_SrpBatcher = root.Q<Label>("dbg-srpbatcher");
#if !UNITY_EDITOR
        root.Q("dbg-row-srpbatcher").style.display = DisplayStyle.None;
#endif
        // The whole overlay ignores the pointer, so buttons under it still work.
        root.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
        SetVisible(Visible);
    }

    public void SetVisible(bool visible)
    {
        Visible = visible;
        if (m_Root != null)
            m_Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
            SetVisible(!Visible);
#endif
        m_FrameTimes[m_FrameIndex] = Time.unscaledDeltaTime;
        m_FrameIndex = (m_FrameIndex + 1) % FrameWindow;
        m_FrameCount = Mathf.Min(m_FrameCount + 1, FrameWindow);
        FrameTimingManager.CaptureFrameTimings();

        if (Time.unscaledTime < m_NextRefresh)
            return;
        m_NextRefresh = Time.unscaledTime + RefreshSeconds;
        Refresh();
    }

    void Refresh()
    {
        float sum = 0f, max = 0f;
        for (var i = 0; i < m_FrameCount; i++)
        {
            sum += m_FrameTimes[i];
            max = Mathf.Max(max, m_FrameTimes[i]);
        }
        var average = m_FrameCount > 0 ? sum / m_FrameCount : 0f;
        var gpuMs = FrameTimingManager.GetLatestTimings(1, m_FrameTimings) > 0 ? (float)m_FrameTimings[0].gpuFrameTime : -1f;

        var stats = new DebugStats
        {
            Fps = average > 0f ? 1f / average : 0f,
            FrameMsAverage = average * 1000f,
            FrameMsMax = max * 1000f,
            CpuMainThreadMs = (float)(AverageNs(m_MainThreadRecorder) / 1e6),
            GpuMs = gpuMs,
            DrawCalls = m_DrawCallsRecorder.LastValue,
            SetPassCalls = m_SetPassRecorder.LastValue,
            Triangles = m_TrianglesRecorder.LastValue,
            UsedMemoryBytes = m_UsedMemoryRecorder.LastValue,
            GcAllocatedInFrameBytes = m_GcAllocRecorder.LastValue,
#if UNITY_EDITOR
            // URP has no batch counter at runtime; the Editor-only stats expose the SRP Batcher.
            SrpBatcherDrawCalls = UnityEditor.UnityStats.srpBatcherDrawCalls,
            SrpBatcherInstances = UnityEditor.UnityStats.srpBatcherInstances,
#else
            SrpBatcherDrawCalls = -1,
            SrpBatcherInstances = -1,
#endif
        };
        Stats = stats;
        if (m_Root == null || !Visible)
            return;

        m_Fps.text = $"{stats.Fps:0}";
        m_Fps.EnableInClassList("dbg-value--warn", stats.Fps < 55f);
        m_Fps.EnableInClassList("dbg-value--bad", stats.Fps < 30f);
        m_Frame.text = $"{stats.FrameMsAverage:0.0} ms (max {stats.FrameMsMax:0.0})";
        m_Cpu.text = $"{stats.CpuMainThreadMs:0.00} ms";
        m_Gpu.text = stats.GpuMs >= 0f ? $"{stats.GpuMs:0.00} ms" : "n/a";
        m_DrawCalls.text = stats.DrawCalls.ToString();
        m_SetPass.text = stats.SetPassCalls.ToString();
        m_Triangles.text = FormatCount(stats.Triangles);
        if (stats.SrpBatcherDrawCalls >= 0)
            m_SrpBatcher.text = $"{stats.SrpBatcherDrawCalls} / {stats.SrpBatcherInstances} obj";
        m_Memory.text = $"{stats.UsedMemoryBytes / (1024f * 1024f):0} MB";
        m_Gc.text = $"{stats.GcAllocatedInFrameBytes / 1024f:0.0} KB";
        m_Scene.text = SceneManager.GetActiveScene().name;
    }

    static double AverageNs(ProfilerRecorder recorder)
    {
        var count = recorder.Count;
        if (count == 0)
            return 0;
        double total = 0;
        for (var i = 0; i < count; i++)
            total += recorder.GetSample(i).Value;
        return total / count;
    }

    static string FormatCount(long value) =>
        value >= 1_000_000 ? $"{value / 1_000_000f:0.0}M" : value >= 1_000 ? $"{value / 1_000f:0.0}k" : value.ToString();
}

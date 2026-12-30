using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// A tap effect over every scene: wherever a finger or the mouse goes down, a ring spreads and a few sparks fly out.
/// It is a panel of its own above the game's panels (sort order 900, under the debug overlay), created when Play
/// starts and kept across scene loads. It never takes a click: everything in it ignores picking, so the UI under it
/// works as before. Taps come from the Input System (mouse and every touch), not from UI events, so it also shows
/// on empty space. The menu on the home screen can turn it off.
/// </summary>
public sealed class TapEffectOverlay : MonoBehaviour
{
    public const string ResourcePath = "TapEffect/";
    public const int PoolSize = 10;

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    VisualElement m_Root;
    readonly List<TapRipple> m_Pool = new List<TapRipple>();
    int m_Next;

    public static TapEffectOverlay Instance { get; private set; }
    /// <summary>On by default; the home screen's menu turns it off and on for the session.</summary>
    public static bool Enabled { get; set; } = true;
    public VisualElement Root => m_Root;
    public IReadOnlyList<TapRipple> Ripples => m_Pool;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Enabled = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateOnStartup()
    {
        if (Instance)
            return;
        var settings = Resources.Load<PanelSettings>(ResourcePath + "TapEffectPanelSettings");
        var uxml = Resources.Load<VisualTreeAsset>(ResourcePath + "TapEffect");
        if (!settings || !uxml)
        {
            Debug.LogWarning("TapEffectOverlay: panel settings or UXML missing under Resources/" + ResourcePath);
            return;
        }
        var go = new GameObject("[Tap Effect]");
        go.SetActive(false);
        var panel = go.AddComponent<PanelRenderer>();
        panel.panelSettings = settings;
        panel.visualTreeAsset = uxml;
        panel.sortingOrder = 900;
        go.AddComponent<TapEffectOverlay>();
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
        root.pickingMode = PickingMode.Ignore;
        root.style.position = Position.Absolute;
        root.style.left = 0;
        root.style.top = 0;
        root.style.right = 0;
        root.style.bottom = 0;
        m_Pool.Clear();
        m_Trails.Clear();
        for (var i = 0; i < PoolSize; i++)
        {
            var ripple = new TapRipple();
            root.Add(ripple);
            m_Pool.Add(ripple);
        }
    }

    void Update()
    {
        if (!Enabled || m_Root == null || m_Root.panel == null)
            return;
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null)
        {
            // Keyed by the touch slot, not the touch id: ids grow with every new touch, slots are reused.
            var touches = Touchscreen.current.touches;
            for (var i = 0; i < touches.Count; i++)
                Track(i, touches[i].press.wasPressedThisFrame, touches[i].press.isPressed, touches[i].position.ReadValue());
        }
        if (Mouse.current != null)
            Track(MouseKey, Mouse.current.leftButton.wasPressedThisFrame, Mouse.current.leftButton.isPressed, Mouse.current.position.ReadValue());
#endif
    }

    // One pointer: a ripple where it goes down, then a trail behind it while it stays down.
    void Track(int key, bool pressedThisFrame, bool isPressed, Vector2 screen)
    {
        if (!isPressed && !pressedThisFrame)
            return;
        var point = ScreenToPanel(screen);
        var trail = Trail(key);
        if (pressedThisFrame)
        {
            Spawn(point);
            trail.Begin(point);
        }
        else
            trail.Extend(point);
    }

    // Screen position (origin bottom left) → this panel's coordinates.
    Vector2 ScreenToPanel(Vector2 screen) =>
        RuntimePanelUtils.ScreenToPanel(m_Root.panel, new Vector2(screen.x, Screen.height - screen.y));

    /// <summary>The key of the mouse's trail; touches use their slot in Touchscreen.touches (0 and up).</summary>
    public const int MouseKey = -1;

    /// <summary>The trail of one pointer, made the first time that pointer goes down.</summary>
    public TapTrail Trail(int key)
    {
        if (!m_Trails.TryGetValue(key, out var trail))
        {
            trail = new TapTrail();
            m_Root.Insert(0, trail); // under the ripples
            m_Trails.Add(key, trail);
        }
        return trail;
    }

    readonly Dictionary<int, TapTrail> m_Trails = new Dictionary<int, TapTrail>();

    /// <summary>Plays a ripple at a point of this panel (for tests, and anything that wants one without a tap).</summary>
    public TapRipple Spawn(Vector2 panelPosition)
    {
        if (m_Pool.Count == 0)
            return null;
        // The oldest one is reused when every ripple is busy (fast tapping).
        var ripple = m_Pool[m_Next];
        m_Next = (m_Next + 1) % m_Pool.Count;
        ripple.Play(panelPosition);
        return ripple;
    }
}

/// <summary>
/// One tap: a ring that spreads and fades, a soft flash in the middle, and sparks flying out, all drawn with
/// Painter2D from a progress value, on panel time.
/// </summary>
public sealed class TapRipple : VisualElement
{
    public const long DurationMs = 480;
    public const float Radius = 58f;
    const int Sparks = 7;
    static readonly Color Ring = new Color(0.58f, 0.95f, 0.9f, 1f);
    static readonly Color Spark = new Color(1f, 0.93f, 0.62f, 1f);

    readonly IVisualElementScheduledItem m_Tick;
    float m_Elapsed = DurationMs;
    float m_Angle;

    public TapRipple()
    {
        pickingMode = PickingMode.Ignore;
        style.position = Position.Absolute;
        style.width = Radius * 2f;
        style.height = Radius * 2f;
        style.display = DisplayStyle.None;
        generateVisualContent += Draw;
        m_Tick = schedule.Execute(timer =>
        {
            if (m_Elapsed >= DurationMs)
                return;
            m_Elapsed = Mathf.Min(DurationMs, m_Elapsed + timer.deltaTime);
            if (m_Elapsed >= DurationMs)
                style.display = DisplayStyle.None;
            MarkDirtyRepaint();
        }).Every(16);
    }

    public bool IsPlaying => m_Elapsed < DurationMs;
    /// <summary>0 at the tap, 1 when it has faded out.</summary>
    public float Progress => Mathf.Clamp01(m_Elapsed / DurationMs);
    public Vector2 Center => new Vector2(resolvedStyle.left + Radius, resolvedStyle.top + Radius);

    public void Play(Vector2 position)
    {
        style.left = position.x - Radius;
        style.top = position.y - Radius;
        style.display = DisplayStyle.Flex;
        m_Elapsed = 0f;
        // Each tap's sparks start at a different angle, so fast taps don't look stamped.
        m_Angle = Random.Range(0f, 360f);
        BringToFront();
        MarkDirtyRepaint();
    }

    void Draw(MeshGenerationContext context)
    {
        if (!IsPlaying)
            return;
        var t = Progress;
        var ease = 1f - (1f - t) * (1f - t) * (1f - t);
        var fade = 1f - t;
        var c = new Vector2(Radius, Radius);
        var p = context.painter2D;

        // A soft flash that shrinks away.
        p.fillColor = new Color(0.85f, 1f, 0.97f, 0.4f * fade * fade * fade);
        p.BeginPath();
        p.Arc(c, Radius * 0.42f * (1f - 0.5f * t), 0f, 360f);
        p.Fill();

        // The ring: spreads quickly, thins and fades, with a wide soft glow under it so it reads on any background.
        var ringRadius = Mathf.Lerp(Radius * 0.25f, Radius * 0.9f, ease);
        p.strokeColor = new Color(Ring.r, Ring.g, Ring.b, 0.25f * fade);
        p.lineWidth = Mathf.Lerp(16f, 5f, t);
        p.BeginPath();
        p.Arc(c, ringRadius, 0f, 360f);
        p.Stroke();
        p.strokeColor = new Color(Mathf.Lerp(1f, Ring.r, t), Mathf.Lerp(1f, Ring.g, t), Mathf.Lerp(1f, Ring.b, t), fade);
        p.lineWidth = Mathf.Lerp(6f, 1.5f, t);
        p.BeginPath();
        p.Arc(c, ringRadius, 0f, 360f);
        p.Stroke();

        // Sparks: short strokes flying outwards, shrinking to dots; they stay bright longer than the ring.
        p.lineCap = LineCap.Round;
        p.strokeColor = new Color(Spark.r, Spark.g, Spark.b, 1f - t * t);
        p.lineWidth = Mathf.Lerp(4f, 1.5f, t);
        for (var i = 0; i < Sparks; i++)
        {
            var a = (m_Angle + i * 360f / Sparks) * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var outer = Mathf.Lerp(Radius * 0.35f, Radius * 1.0f, ease);
            var length = Mathf.Lerp(Radius * 0.28f, Radius * 0.04f, t);
            p.BeginPath();
            p.MoveTo(c + dir * (outer - length));
            p.LineTo(c + dir * outer);
            p.Stroke();
        }
    }
}

/// <summary>
/// The trail behind one pointer while it is held down: every point fades out a short time after it was laid, so
/// the trail is long when the pointer moves fast (a flick) and hardly there when it moves slowly. Drawn with
/// Painter2D as a stroke that tapers towards its old end, a wide soft glow under a bright core, on panel time.
/// </summary>
public sealed class TapTrail : VisualElement
{
    public const long LifeMs = 220;
    public const float Width = 14f;
    const float MinStep = 3f;
    static readonly Color Glow = new Color(0.58f, 0.95f, 0.9f, 1f);

    struct Point
    {
        public Vector2 Position;
        public float Age;
        public bool Starts; // the first point of a stroke: not joined to the point before it
    }

    readonly List<Point> m_Points = new List<Point>();

    public TapTrail()
    {
        pickingMode = PickingMode.Ignore;
        style.position = Position.Absolute;
        style.left = 0;
        style.top = 0;
        style.right = 0;
        style.bottom = 0;
        generateVisualContent += Draw;
        schedule.Execute(timer =>
        {
            if (m_Points.Count == 0)
                return;
            for (var i = 0; i < m_Points.Count; i++)
            {
                var p = m_Points[i];
                p.Age += timer.deltaTime;
                m_Points[i] = p;
            }
            m_Points.RemoveAll(p => p.Age >= LifeMs);
            MarkDirtyRepaint();
        }).Every(16);
    }

    public int PointCount => m_Points.Count;
    public bool IsVisible => m_Points.Count > 1;

    /// <summary>The length of the strokes still showing, in panel units.</summary>
    public float Length
    {
        get
        {
            var length = 0f;
            for (var i = 1; i < m_Points.Count; i++)
                if (!m_Points[i].Starts)
                    length += Vector2.Distance(m_Points[i - 1].Position, m_Points[i].Position);
            return length;
        }
    }

    /// <summary>A new stroke: the pointer went down here.</summary>
    public void Begin(Vector2 position)
    {
        m_Points.Add(new Point { Position = position, Starts = true });
        MarkDirtyRepaint();
    }

    /// <summary>The pointer is still down, now here.</summary>
    public void Extend(Vector2 position)
    {
        if (m_Points.Count > 0 && Vector2.Distance(m_Points[m_Points.Count - 1].Position, position) < MinStep)
            return;
        m_Points.Add(new Point { Position = position, Starts = m_Points.Count == 0 });
        MarkDirtyRepaint();
    }

    void Draw(MeshGenerationContext context)
    {
        var p = context.painter2D;
        p.lineCap = LineCap.Round;
        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 1; i < m_Points.Count; i++)
            {
                var b = m_Points[i];
                if (b.Starts)
                    continue;
                var a = m_Points[i - 1];
                // 1 at the newest point, 0 where it is about to fade away.
                var life = 1f - Mathf.Clamp01((a.Age + b.Age) * 0.5f / LifeMs);
                if (life <= 0f)
                    continue;
                if (pass == 0)
                {
                    p.strokeColor = new Color(Glow.r, Glow.g, Glow.b, 0.3f * life);
                    p.lineWidth = Width * (0.4f + 0.6f * life);
                }
                else
                {
                    p.strokeColor = new Color(Mathf.Lerp(Glow.r, 1f, life), Mathf.Lerp(Glow.g, 1f, life), Mathf.Lerp(Glow.b, 1f, life), life);
                    p.lineWidth = Width * 0.35f * life + 0.5f;
                }
                p.BeginPath();
                p.MoveTo(a.Position);
                p.LineTo(b.Position);
                p.Stroke();
            }
        }
    }
}

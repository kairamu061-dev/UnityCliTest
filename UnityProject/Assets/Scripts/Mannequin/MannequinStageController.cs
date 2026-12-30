using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The mannequin screen: a 3D mannequin under a UI Toolkit panel. Buttons switch its motion (cross-faded in the
/// Animator) and its colour; dragging on empty space turns it, the wheel moves the camera in and out, and it can
/// turn on its own.
/// </summary>
[RequireComponent(typeof(PanelRenderer))]
public sealed class MannequinStageController : MonoBehaviour
{
    public const float FadeSeconds = 0.25f;
    public const float DegreesPerPixel = 0.35f;
    public const float AutoRotateSpeed = 24f; // degrees per second
    public const float MinDistance = 1.6f;
    public const float MaxDistance = 6f;
    public const float DefaultDistance = 4.4f;

    public static readonly (string state, string label, bool loops)[] Motions =
    {
        ("Idle", "待機", true),
        ("Walk", "歩く", true),
        ("Wave", "手を振る", false),
        ("Bow", "おじぎ", false),
        ("Jump", "ジャンプ", false),
    };

    public static readonly (string label, Color color, float smoothness, float metallic)[] Colors =
    {
        ("木", new Color(0.86f, 0.78f, 0.68f), 0.55f, 0f),
        ("白", new Color(0.93f, 0.94f, 0.96f), 0.8f, 0f),
        ("黒", new Color(0.13f, 0.13f, 0.15f), 0.75f, 0f),
        ("金", new Color(0.95f, 0.78f, 0.42f), 0.82f, 1f),
    };

    [SerializeField] Animator mannequin;
    [SerializeField] Camera stageCamera;
    [SerializeField] Vector3 lookAt = new Vector3(0, 0.86f, 0);

    PanelRenderer m_PanelRenderer;
    int m_UIVersion = -1;
    VisualElement m_Root;
    readonly List<Button> m_MotionButtons = new List<Button>();
    readonly List<Button> m_ColorButtons = new List<Button>();
    Button m_AutoRotate;
    Label m_Info;
    Material m_Material;
    int m_DragPointer = -1;
    Vector2 m_DragLast;
    float m_Spin; // degrees per second left from a flick, fading out
    float m_LastMoveTime;
    bool m_Entered; // the Animator has reached CurrentMotion (until then it is still in the old state)

    public Animator Mannequin => mannequin;
    public float Yaw { get; private set; } = 180f; // facing the camera
    public float Distance { get; private set; } = DefaultDistance;
    public bool AutoRotate { get; private set; }
    public bool IsDragging => m_DragPointer >= 0;
    public int ColorIndex { get; private set; }
    /// <summary>The motion last asked for, or Idle once a one-shot has gone back to it.</summary>
    public string CurrentMotion { get; private set; } = "Idle";
    public VisualElement Root => m_Root;

    void Awake()
    {
        m_PanelRenderer = GetComponent<PanelRenderer>();
        m_PanelRenderer.RegisterUIReloadCallback(OnUIReload);
        if (mannequin)
        {
            var renderer = mannequin.GetComponentInChildren<SkinnedMeshRenderer>();
            // Its own copy, so changing the colour doesn't change the asset.
            if (renderer)
                m_Material = renderer.material;
        }
        ApplyTransforms();
    }

    void OnDestroy()
    {
        if (m_PanelRenderer)
            m_PanelRenderer.UnregisterUIReloadCallback(OnUIReload);
        if (m_Material)
            Destroy(m_Material);
    }

    void OnUIReload(PanelRenderer panelRenderer, VisualElement root, int version)
    {
        if (version == m_UIVersion)
            return;
        m_UIVersion = version;
        m_Root = root;

        var motions = root.Q("mq-motions");
        motions.Clear();
        m_MotionButtons.Clear();
        foreach (var (state, label, _) in Motions)
        {
            var button = new Button(() => Play(state)) { name = "mq-motion-" + state, text = label };
            button.AddToClassList("segmented-button");
            button.AddToClassList("mq-motion");
            motions.Add(button);
            m_MotionButtons.Add(button);
        }
        var colors = root.Q("mq-colors");
        colors.Clear();
        m_ColorButtons.Clear();
        for (var i = 0; i < Colors.Length; i++)
        {
            var index = i;
            var button = new Button(() => SetColor(index)) { name = "mq-color-" + i };
            button.AddToClassList("segmented-button");
            button.AddToClassList("mq-button");
            button.AddToClassList("mq-swatch");
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.AddToClassList("mq-swatch-dot");
            dot.style.backgroundColor = Colors[i].color;
            button.Add(dot);
            button.Add(new Label(Colors[i].label) { pickingMode = PickingMode.Ignore });
            colors.Add(button);
            m_ColorButtons.Add(button);
        }
        m_AutoRotate = root.Q<Button>("mq-auto-rotate");
        m_AutoRotate.clicked += () => SetAutoRotate(!AutoRotate);
        root.Q<Button>("mq-reset-view").clicked += ResetView;

        var stage = root.Q("mq-stage");
        stage.RegisterCallback<PointerDownEvent>(OnPointerDown);
        stage.RegisterCallback<PointerMoveEvent>(OnPointerMove);
        stage.RegisterCallback<PointerUpEvent>(OnPointerUp);
        stage.RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag());
        stage.RegisterCallback<WheelEvent>(e => Zoom(e.delta.y));

        m_Info = root.Q<Label>("mq-info");
        if (mannequin)
        {
            var mesh = mannequin.GetComponentInChildren<SkinnedMeshRenderer>()?.sharedMesh;
            var avatar = mannequin.avatar;
            m_Info.text = mesh
                ? $"頂点 {mesh.vertexCount:N0}　三角形 {mesh.triangles.Length / 3:N0}　骨 {mesh.bindposes.Length}　{(avatar && avatar.isHuman ? "Humanoid" : "Generic")}"
                : "";
        }
        SetColor(ColorIndex);
        Refresh();
    }

    // ---- Motions ----

    public void Play(string state)
    {
        if (!mannequin)
            return;
        mannequin.CrossFadeInFixedTime(state, FadeSeconds, 0, 0f);
        CurrentMotion = state;
        m_Entered = false;
        Refresh();
    }

    void Update()
    {
        var dt = Time.deltaTime;
        if (!IsDragging)
        {
            if (AutoRotate)
                Yaw += AutoRotateSpeed * dt;
            if (Mathf.Abs(m_Spin) > 0.5f)
            {
                Yaw += m_Spin * dt;
                m_Spin *= Mathf.Exp(-4f * dt);
            }
            else
                m_Spin = 0f;
        }
        ApplyTransforms();

        // A one-shot that has finished goes back to Idle in the Animator: follow it (once it had started).
        if (mannequin && !m_Entered && (mannequin.GetCurrentAnimatorStateInfo(0).IsName(CurrentMotion) || mannequin.GetNextAnimatorStateInfo(0).IsName(CurrentMotion)))
            m_Entered = true;
        if (mannequin && m_Entered && CurrentMotion != "Idle" && !mannequin.IsInTransition(0) && mannequin.GetCurrentAnimatorStateInfo(0).IsName("Idle"))
        {
            CurrentMotion = "Idle";
            Refresh();
        }
    }

    void ApplyTransforms()
    {
        if (mannequin)
            mannequin.transform.rotation = Quaternion.Euler(0, Yaw, 0);
        if (stageCamera)
        {
            // The whole body at the default distance; nearer than that, it aims up towards the chest and head.
            var focus = lookAt + Vector3.up * Mathf.InverseLerp(DefaultDistance, MinDistance, Distance) * 0.55f;
            stageCamera.transform.position = focus + new Vector3(0, 0.08f * Distance, -Distance);
            stageCamera.transform.LookAt(focus);
        }
    }

    // ---- Colour, view ----

    public void SetColor(int index)
    {
        ColorIndex = Mathf.Clamp(index, 0, Colors.Length - 1);
        if (m_Material)
        {
            var c = Colors[ColorIndex];
            m_Material.SetColor("_BaseColor", c.color);
            m_Material.SetFloat("_Smoothness", c.smoothness);
            m_Material.SetFloat("_Metallic", c.metallic);
        }
        Refresh();
    }

    public void SetAutoRotate(bool on)
    {
        AutoRotate = on;
        Refresh();
    }

    public void ResetView()
    {
        Yaw = 180f;
        m_Spin = 0f;
        Distance = DefaultDistance;
        SetAutoRotate(false);
        ApplyTransforms();
    }

    public void Zoom(float wheel)
    {
        // As on the story map: a notch (a few lines of delta) is a step of some 15%, clamped so a trackpad can't jump.
        Distance = Mathf.Clamp(Distance * Mathf.Clamp(Mathf.Exp(wheel * 0.05f), 0.7f, 1.4f), MinDistance, MaxDistance);
        ApplyTransforms();
    }

    void Refresh()
    {
        for (var i = 0; i < m_MotionButtons.Count; i++)
            m_MotionButtons[i].EnableInClassList("is-selected", Motions[i].state == CurrentMotion);
        for (var i = 0; i < m_ColorButtons.Count; i++)
            m_ColorButtons[i].EnableInClassList("is-selected", i == ColorIndex);
        m_AutoRotate?.EnableInClassList("is-selected", AutoRotate);
    }

    // ---- Dragging ----

    void OnPointerDown(PointerDownEvent e)
    {
        if (IsDragging || e.button != 0)
            return;
        m_DragPointer = e.pointerId;
        m_DragLast = e.position;
        m_Spin = 0f;
        ((VisualElement)e.currentTarget).CapturePointer(e.pointerId);
    }

    void OnPointerMove(PointerMoveEvent e)
    {
        if (e.pointerId != m_DragPointer)
            return;
        var dx = e.position.x - m_DragLast.x;
        m_DragLast = e.position;
        // Dragging right turns the near side right, as if holding it.
        Yaw -= dx * DegreesPerPixel;
        // The last move's speed carries on as a spin when released.
        var dt = Mathf.Max(Time.unscaledDeltaTime, 1f / 240f);
        m_Spin = Mathf.Lerp(m_Spin, -dx * DegreesPerPixel / dt, 0.5f);
        m_LastMoveTime = Time.unscaledTime;
        ApplyTransforms();
    }

    void OnPointerUp(PointerUpEvent e)
    {
        if (e.pointerId != m_DragPointer)
            return;
        var target = (VisualElement)e.currentTarget;
        if (target.HasPointerCapture(e.pointerId))
            target.ReleasePointer(e.pointerId);
        EndDrag();
    }

    void EndDrag()
    {
        m_DragPointer = -1;
        // Held still before letting go: no spin.
        m_Spin = Time.unscaledTime - m_LastMoveTime > 0.08f ? 0f : Mathf.Clamp(m_Spin, -720f, 720f);
    }
}

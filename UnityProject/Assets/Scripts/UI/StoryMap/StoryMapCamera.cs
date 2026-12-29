using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The view onto a story map: which part of the map the frame shows, and how close.
/// The map lives in a "world" element inside a clipping frame. Zooming resizes the world (so the Painter2D terrain
/// and routes are drawn again at the new size and stay sharp); panning only moves it with a translate.
/// Positions are the map's own 0–1 coordinates: <see cref="Center"/> is the map point at the frame's centre, and
/// <see cref="Zoom"/> 1 shows the whole map, 2.5 shows 40% of its width.
/// Everything moves on panel time through the scheduler, so UI tests can step it.
/// </summary>
public sealed class StoryMapCamera
{
    public const float MinZoom = 1f;
    public const float MaxZoom = 3f;
    /// <summary>The zoom when the map opens: 40% of the map's width is in view.</summary>
    public const float FocusZoom = 2.5f;

    // How fast things settle, as exponential time constants (ms): smaller is snappier.
    const float FollowTau = 140f;
    const float WheelTau = 60f;
    const float SpringTau = 90f;
    const float InertiaTau = 260f;
    // Dragging past the map's edge moves it this much of the finger's motion, up to MaxOverscroll of the frame.
    const float RubberShare = 0.35f;
    const float MaxOverscroll = 0.12f;

    enum Mode { Idle, Drag, Inertia, Tween, Follow }

    readonly VisualElement m_Frame;
    readonly VisualElement m_World;
    readonly IVisualElementScheduledItem m_Tick;
    Mode m_Mode;
    Vector2 m_Center = new Vector2(0.5f, 0.5f);
    float m_Zoom = 1f;
    Vector2 m_Shake;

    // Drag: where the map would be without the rubber band.
    Vector2 m_DragRaw;
    // Inertia: map units per ms.
    Vector2 m_Velocity;
    // Tween: from, to, elapsed, duration.
    Vector2 m_TweenFromCenter, m_TweenToCenter;
    float m_TweenFromZoom, m_TweenToZoom;
    float m_TweenElapsed, m_TweenDuration;
    // Follow: the target is read every frame.
    Func<Vector2> m_FollowTarget;
    // Wheel: the zoom eases to this, keeping the map point under the cursor in place.
    float m_WheelZoom;
    Vector2 m_WheelAnchorMap, m_WheelAnchorFrame;
    bool m_Wheeling;
    // Shake: strength (px) and what is left of it (ms).
    float m_ShakeStrength, m_ShakeLeft, m_ShakeDuration;

    public StoryMapCamera(VisualElement frame, VisualElement world)
    {
        m_Frame = frame;
        m_World = world;
        m_Frame.RegisterCallback<GeometryChangedEvent>(_ => Apply());
        m_Tick = m_Frame.schedule.Execute(timer => Update(timer.deltaTime)).Every(16);
    }

    /// <summary>Raised when the zoom changes, for things that scale with it (icon and road sizes).</summary>
    public event Action<float> ZoomChanged;

    public Vector2 Center => m_Center;
    public float Zoom => m_Zoom;
    public Vector2 FrameSize => m_Frame.contentRect.size;
    /// <summary>The share of the map's width (and height) in view.</summary>
    public float VisibleShare => 1f / m_Zoom;
    public bool IsDragging => m_Mode == Mode.Drag;
    /// <summary>True while the view still moves by itself (a tween, a follow, inertia or the spring at the edge).</summary>
    public bool IsMoving => m_Mode != Mode.Idle && m_Mode != Mode.Drag || m_Wheeling || !InBounds(m_Center, m_Zoom);

    public void Dispose() => m_Tick.Pause();

    /// <summary>The part of the map in view, in 0–1 map coordinates.</summary>
    public Rect VisibleRect
    {
        get
        {
            var size = new Vector2(1f / m_Zoom, 1f / m_Zoom);
            return new Rect(m_Center - size * 0.5f, size);
        }
    }

    /// <summary>Shows <paramref name="center"/> at <paramref name="zoom"/> at once.</summary>
    public void Jump(Vector2 center, float zoom)
    {
        Stop();
        SetZoom(Mathf.Clamp(zoom, MinZoom, MaxZoom));
        m_Center = Clamp(center, m_Zoom);
        Apply();
    }

    /// <summary>Eases to <paramref name="center"/> and <paramref name="zoom"/> over <paramref name="durationMs"/>.</summary>
    public void MoveTo(Vector2 center, float zoom, float durationMs)
    {
        Stop();
        m_TweenFromCenter = m_Center;
        m_TweenFromZoom = m_Zoom;
        m_TweenToZoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
        m_TweenToCenter = Clamp(center, m_TweenToZoom);
        m_TweenElapsed = 0f;
        m_TweenDuration = Mathf.Max(1f, durationMs);
        m_Mode = Mode.Tween;
    }

    /// <summary>Keeps easing towards a moving point (the tip of a growing road) until something else takes over.</summary>
    public void Follow(Func<Vector2> target)
    {
        Stop();
        m_FollowTarget = target;
        m_Mode = Mode.Follow;
    }

    public void Stop()
    {
        m_Mode = Mode.Idle;
        m_Velocity = Vector2.zero;
        m_FollowTarget = null;
        m_Wheeling = false;
    }

    /// <summary>A short shake, for an icon landing.</summary>
    public void Shake(float strengthPx, float durationMs)
    {
        m_ShakeStrength = strengthPx;
        m_ShakeDuration = m_ShakeLeft = durationMs;
    }

    // ---- Input ----

    public void BeginDrag()
    {
        Stop();
        m_DragRaw = m_Center;
        m_Mode = Mode.Drag;
    }

    /// <summary>Moves the map with the pointer: <paramref name="deltaPx"/> is the pointer's motion in the frame.</summary>
    public void DragBy(Vector2 deltaPx)
    {
        if (m_Mode != Mode.Drag)
            return;
        m_DragRaw -= ToMapUnits(deltaPx, m_Zoom);
        m_Center = Rubber(m_DragRaw, m_Zoom);
        Apply();
    }

    /// <summary>Lets go of the map; it glides on at <paramref name="velocityPxPerMs"/> and slows down.</summary>
    public void EndDrag(Vector2 velocityPxPerMs)
    {
        if (m_Mode != Mode.Drag)
            return;
        m_Velocity = -ToMapUnits(velocityPxPerMs, m_Zoom);
        m_Mode = m_Velocity.sqrMagnitude > 0f ? Mode.Inertia : Mode.Idle;
    }

    /// <summary>
    /// Zooms by <paramref name="factor"/> around <paramref name="framePoint"/> (a point in the frame, such as the
    /// mouse): the map point under it stays under it.
    /// </summary>
    public void ZoomAt(Vector2 framePoint, float factor, bool smooth = true)
    {
        if (m_Mode == Mode.Drag)
            return;
        var from = m_Wheeling ? m_WheelZoom : m_Zoom;
        Stop();
        m_WheelAnchorFrame = framePoint;
        m_WheelAnchorMap = FrameToMap(framePoint);
        m_WheelZoom = Mathf.Clamp(from * factor, MinZoom, MaxZoom);
        m_Wheeling = true;
        if (!smooth)
            Update(10000f);
    }

    /// <summary>The map point (0–1) at a point in the frame.</summary>
    public Vector2 FrameToMap(Vector2 framePoint) => m_Center + ToMapUnits(framePoint - FrameSize * 0.5f, m_Zoom);

    /// <summary>Where a map point (0–1) is in the frame.</summary>
    public Vector2 MapToFrame(Vector2 map) => FrameSize * 0.5f + Vector2.Scale(map - m_Center, FrameSize * m_Zoom);

    // ---- Motion ----

    void Update(long deltaMs)
    {
        if (deltaMs <= 0)
            return;
        Update((float)deltaMs);
    }

    void Update(float dt)
    {
        var changed = false;
        switch (m_Mode)
        {
            case Mode.Tween:
            {
                m_TweenElapsed += dt;
                var t = Mathf.Clamp01(m_TweenElapsed / m_TweenDuration);
                var e = t * t * (3f - 2f * t);
                SetZoom(Mathf.Lerp(m_TweenFromZoom, m_TweenToZoom, e));
                m_Center = Vector2.Lerp(m_TweenFromCenter, m_TweenToCenter, e);
                if (t >= 1f)
                    m_Mode = Mode.Idle;
                changed = true;
                break;
            }
            case Mode.Follow:
            {
                var target = Clamp(m_FollowTarget(), m_Zoom);
                m_Center = Vector2.Lerp(m_Center, target, Ease(dt, FollowTau));
                changed = true;
                break;
            }
            case Mode.Inertia:
            {
                m_Center += m_Velocity * dt;
                m_Velocity *= Mathf.Exp(-dt / InertiaTau);
                // Gliding into the edge stops there; the spring below pulls back what went over.
                if (!InBounds(m_Center, m_Zoom))
                    m_Velocity = Vector2.zero;
                if (ToFrameUnits(m_Velocity, m_Zoom).magnitude < 0.01f)
                    m_Mode = Mode.Idle;
                changed = true;
                break;
            }
        }
        if (m_Wheeling)
        {
            SetZoom(Mathf.Abs(m_WheelZoom - m_Zoom) < 0.001f ? m_WheelZoom : Mathf.Lerp(m_Zoom, m_WheelZoom, Ease(dt, WheelTau)));
            m_Center = Clamp(m_WheelAnchorMap - ToMapUnits(m_WheelAnchorFrame - FrameSize * 0.5f, m_Zoom), m_Zoom);
            m_Wheeling = !Mathf.Approximately(m_Zoom, m_WheelZoom);
            changed = true;
        }
        if (m_Mode != Mode.Drag && m_Mode != Mode.Inertia && !InBounds(m_Center, m_Zoom))
        {
            var inside = Clamp(m_Center, m_Zoom);
            m_Center = (m_Center - inside).magnitude < 0.0005f ? inside : Vector2.Lerp(m_Center, inside, Ease(dt, SpringTau));
            changed = true;
        }
        if (m_ShakeLeft > 0f)
        {
            m_ShakeLeft = Mathf.Max(0f, m_ShakeLeft - dt);
            var strength = m_ShakeStrength * (m_ShakeLeft / m_ShakeDuration);
            var phase = m_ShakeLeft * 0.09f;
            m_Shake = new Vector2(Mathf.Sin(phase * 2.3f), Mathf.Cos(phase * 3.1f)) * strength;
            changed = true;
        }
        else if (m_Shake != Vector2.zero)
        {
            m_Shake = Vector2.zero;
            changed = true;
        }
        if (changed)
            Apply();
    }

    void SetZoom(float zoom)
    {
        if (Mathf.Approximately(zoom, m_Zoom))
            return;
        m_Zoom = zoom;
        ZoomChanged?.Invoke(m_Zoom);
    }

    void Apply()
    {
        var frame = FrameSize;
        if (frame.x <= 0f || frame.y <= 0f)
            return;
        var size = frame * m_Zoom;
        var offset = frame * 0.5f - Vector2.Scale(m_Center, size) + m_Shake;
        m_World.style.width = size.x;
        m_World.style.height = size.y;
        m_World.style.translate = new Translate(offset.x, offset.y);
    }

    // ---- Bounds ----

    static float Ease(float dt, float tau) => 1f - Mathf.Exp(-dt / tau);

    Vector2 ToMapUnits(Vector2 framePx, float zoom)
    {
        var size = FrameSize * zoom;
        return new Vector2(size.x > 0f ? framePx.x / size.x : 0f, size.y > 0f ? framePx.y / size.y : 0f);
    }

    Vector2 ToFrameUnits(Vector2 map, float zoom) => Vector2.Scale(map, FrameSize * zoom);

    /// <summary>The centre nearest to <paramref name="center"/> that keeps the frame on the map.</summary>
    public static Vector2 Clamp(Vector2 center, float zoom)
    {
        var half = 0.5f / zoom;
        return new Vector2(Mathf.Clamp(center.x, half, 1f - half), Mathf.Clamp(center.y, half, 1f - half));
    }

    static bool InBounds(Vector2 center, float zoom) => (Clamp(center, zoom) - center).sqrMagnitude < 1e-8f;

    // Past the edge the map follows the finger less and less, up to a limit.
    static Vector2 Rubber(Vector2 raw, float zoom)
    {
        var inside = Clamp(raw, zoom);
        var over = raw - inside;
        var limit = MaxOverscroll / zoom;
        return inside + new Vector2(Soft(over.x, limit), Soft(over.y, limit));
    }

    static float Soft(float over, float limit)
    {
        if (over == 0f)
            return 0f;
        var x = Mathf.Abs(over) * RubberShare;
        return Mathf.Sign(over) * limit * (1f - 1f / (1f + x / limit));
    }
}

/// <summary>
/// Drag the map to look around; a short press still reaches the icon under it. Past a few pixels the frame takes
/// the pointer, so the icon's button loses its press and doesn't fire. The wheel zooms around the mouse.
/// </summary>
public sealed class StoryMapPanManipulator : PointerManipulator
{
    public const float DragThreshold = 8f;
    const float VelocityWindowMs = 90f;
    /// <summary>Two presses this close in time (ms) and space (px) during an unlock make the double tap that skips it.</summary>
    public const long DoubleTapMs = 400;
    const float DoubleTapDistance = 40f;

    readonly StoryMapCamera m_Camera;
    readonly Func<bool> m_Locked;
    readonly Action m_DoubleTapWhileLocked;
    long m_LockedPressTime = -1;
    Vector2 m_LockedPressPosition;
    int m_PointerId = -1;
    Vector2 m_Start, m_Last;
    bool m_Dragging;
    Vector2 m_Velocity;
    long m_LastTime;

    /// <param name="locked">While true (an unlock plays) the map can't be moved; a double tap calls <paramref name="doubleTapWhileLocked"/>.</param>
    public StoryMapPanManipulator(StoryMapCamera camera, Func<bool> locked, Action doubleTapWhileLocked)
    {
        m_Camera = camera;
        m_Locked = locked;
        m_DoubleTapWhileLocked = doubleTapWhileLocked;
    }

    /// <summary>True from a press that turned into a drag (or skipped an animation) until the next press: its click is not a tap.</summary>
    public bool PressWasConsumed { get; private set; }

    protected override void RegisterCallbacksOnTarget()
    {
        // Trickle down: the frame sees the press before the icon's button does.
        target.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
        target.RegisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
        target.RegisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
        target.RegisterCallback<PointerCancelEvent>(OnCancel, TrickleDown.TrickleDown);
        target.RegisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
    }

    protected override void UnregisterCallbacksFromTarget()
    {
        target.UnregisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
        target.UnregisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
        target.UnregisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
        target.UnregisterCallback<PointerCancelEvent>(OnCancel, TrickleDown.TrickleDown);
        target.UnregisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
    }

    void OnDown(PointerDownEvent evt)
    {
        // A new press always starts fresh: when the press began on an icon, its button holds the pointer and the
        // release may not pass through the frame.
        if (evt.button != 0)
            return;
        if (m_Dragging)
            return;
        PressWasConsumed = false;
        if (m_Locked())
        {
            // During the unlock a single tap does nothing (a stray tap shouldn't cut it short); a double tap skips
            // it. Either way the press must not open the icon under it. The count comes from UI Toolkit when it
            // has one, else from the time and place of the previous press.
            PressWasConsumed = true;
            var position = (Vector2)evt.position;
            var second = evt.clickCount >= 2 ||
                m_LockedPressTime >= 0 && evt.timestamp - m_LockedPressTime <= DoubleTapMs && (position - m_LockedPressPosition).magnitude <= DoubleTapDistance;
            m_LockedPressTime = second ? -1 : evt.timestamp;
            m_LockedPressPosition = position;
            if (second)
                m_DoubleTapWhileLocked?.Invoke();
            return;
        }
        m_PointerId = evt.pointerId;
        m_Start = m_Last = evt.position;
        m_Velocity = Vector2.zero;
        m_LastTime = evt.timestamp;
        m_Dragging = false;
    }

    void OnMove(PointerMoveEvent evt)
    {
        if (evt.pointerId != m_PointerId)
            return;
        if ((evt.pressedButtons & 1) == 0)
        {
            // The release went elsewhere (see OnDown): the press is over.
            if (m_Dragging)
                m_Camera.EndDrag(Vector2.zero);
            Release();
            return;
        }
        var position = (Vector2)evt.position;
        if (!m_Dragging)
        {
            if ((position - m_Start).magnitude < DragThreshold)
                return;
            m_Dragging = true;
            PressWasConsumed = true;
            target.CapturePointer(m_PointerId);
            m_Camera.BeginDrag();
        }
        var delta = position - m_Last;
        m_Last = position;
        m_Camera.DragBy(delta);
        // A running average of the recent speed, for the glide after letting go.
        var dt = evt.timestamp - m_LastTime;
        m_LastTime = evt.timestamp;
        if (dt > 0)
        {
            var weight = Mathf.Clamp01(dt / VelocityWindowMs);
            m_Velocity = Vector2.Lerp(m_Velocity, delta / dt, weight);
        }
        evt.StopPropagation();
    }

    void OnUp(PointerUpEvent evt)
    {
        if (evt.pointerId != m_PointerId)
            return;
        var dragging = m_Dragging;
        Release();
        if (!dragging)
            return;
        // A finger that stopped before lifting doesn't throw the map.
        var still = evt.timestamp - m_LastTime > 80;
        m_Camera.EndDrag(still ? Vector2.zero : m_Velocity);
        evt.StopPropagation();
    }

    void OnCancel(PointerCancelEvent evt)
    {
        if (evt.pointerId != m_PointerId)
            return;
        var dragging = m_Dragging;
        Release();
        if (dragging)
            m_Camera.EndDrag(Vector2.zero);
    }

    void Release()
    {
        if (m_PointerId >= 0 && target.HasPointerCapture(m_PointerId))
            target.ReleasePointer(m_PointerId);
        m_PointerId = -1;
        m_Dragging = false;
    }

    void OnWheel(WheelEvent evt)
    {
        if (m_Locked())
            return;
        // One notch is a few "lines" of delta on most mice; the clamp keeps a fast trackpad from jumping.
        var factor = Mathf.Clamp(Mathf.Exp(-evt.delta.y * 0.05f), 0.7f, 1.4f);
        m_Camera.ZoomAt(target.WorldToLocal(evt.mousePosition), factor);
        evt.StopPropagation();
    }
}

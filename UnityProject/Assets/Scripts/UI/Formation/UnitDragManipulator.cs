using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Starts a formation drag from a list row or a slot. The pointer is only captured once it has moved
/// past a threshold, so a plain click still reaches the ListView and selects the row.
/// </summary>
public sealed class UnitDragManipulator : PointerManipulator
{
    public const float DragThreshold = 8f;

    readonly FormationDragController m_Controller;
    readonly Func<UnitData> m_GetUnit;
    readonly int m_FromSlot;

    int m_PointerId = -1;
    Vector2 m_StartPosition;
    bool m_Dragging;
    VisualElement m_WatchRoot;

    /// <param name="getUnit">Reads the unit at pointer down: list rows are recycled, so it can't be cached.</param>
    /// <param name="fromSlot">The slot the drag starts from, or -1 for a list row.</param>
    public UnitDragManipulator(FormationDragController controller, Func<UnitData> getUnit, int fromSlot)
    {
        m_Controller = controller;
        m_GetUnit = getUnit;
        m_FromSlot = fromSlot;
        activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse });
    }

    protected override void RegisterCallbacksOnTarget()
    {
        target.RegisterCallback<PointerDownEvent>(OnPointerDown);
        target.RegisterCallback<PointerMoveEvent>(OnPointerMove);
        target.RegisterCallback<PointerUpEvent>(OnPointerUp);
        target.RegisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
    }

    protected override void UnregisterCallbacksFromTarget()
    {
        target.UnregisterCallback<PointerDownEvent>(OnPointerDown);
        target.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
        target.UnregisterCallback<PointerUpEvent>(OnPointerUp);
        target.UnregisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
        WatchPanel(null);
    }

    void OnPointerDown(PointerDownEvent evt)
    {
        if (!CanStartManipulation(evt) || m_Controller.IsDragging || m_GetUnit() == null)
            return;
        // No capture and no StopPropagation yet: the ListView still gets the press and selects the row.
        m_PointerId = evt.pointerId;
        m_StartPosition = evt.position;
        // Until the pointer is captured, a quick move can leave the row in a single event, and the row
        // would never hear it. Watch moves on the whole panel while waiting for the threshold.
        WatchPanel(target.panel?.visualTree);
    }

    void WatchPanel(VisualElement root)
    {
        if (m_WatchRoot == root)
            return;
        if (m_WatchRoot != null)
        {
            m_WatchRoot.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            m_WatchRoot.UnregisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
        }
        m_WatchRoot = root;
        if (m_WatchRoot != null)
        {
            m_WatchRoot.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            m_WatchRoot.RegisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
        }
    }

    void OnPointerMove(PointerMoveEvent evt)
    {
        if (evt.pointerId != m_PointerId)
            return;
        // The root and the target both hear an event that passes through the target: act once.
        if (m_WatchRoot != null && evt.currentTarget != m_WatchRoot)
            return;
        var position = (Vector2)evt.position;
        if (!m_Dragging)
        {
            if ((position - m_StartPosition).sqrMagnitude < DragThreshold * DragThreshold)
                return;
            var unit = m_GetUnit();
            if (unit == null)
            {
                Reset();
                return;
            }
            m_Dragging = true;
            // From here the capture routes every event of this pointer to the target.
            WatchPanel(null);
            target.CapturePointer(m_PointerId);
            m_Controller.BeginDrag(target, unit, m_FromSlot, position);
        }
        m_Controller.MoveDrag(position);
        evt.StopPropagation();
    }

    void OnPointerUp(PointerUpEvent evt)
    {
        if (evt.pointerId != m_PointerId)
            return;
        if (m_WatchRoot != null && evt.currentTarget != m_WatchRoot)
            return;
        if (m_Dragging)
        {
            m_Controller.MoveDrag(evt.position);
            m_Controller.Drop(evt.position);
            m_Dragging = false;
            if (target.HasPointerCapture(m_PointerId))
                target.ReleasePointer(m_PointerId);
            evt.StopPropagation();
        }
        Reset();
    }

    // Capture can end without a pointer up (focus loss, another capture): never leave a drag half-done.
    void OnPointerCaptureOut(PointerCaptureOutEvent evt)
    {
        if (!m_Dragging)
            return;
        Reset();
        m_Controller.CancelDrag();
    }

    void Reset()
    {
        m_Dragging = false;
        m_PointerId = -1;
        WatchPanel(null);
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Shared state of one formation drag: the ghost card in the drag layer, which slot is under the pointer,
/// and whether a drop there is allowed. The screen decides what a drop does.
/// </summary>
public sealed class FormationDragController
{
    public const string DraggingClass = "dragging";
    public const string DropTargetClass = "drop-target";
    public const string DropInvalidClass = "drop-invalid";

    readonly VisualElement m_DragLayer;
    readonly IReadOnlyList<VisualElement> m_Slots;
    readonly Func<UnitData, int, int, bool> m_CanDrop;
    readonly Action<UnitData, int, int> m_OnDrop;

    VisualElement m_Source;
    VisualElement m_Ghost;
    Label m_GhostHint;
    int m_HoverSlot = -1;

    /// <param name="canDrop">(unit, fromSlot, toSlot) → whether dropping there is allowed. toSlot is -1 off the slots.</param>
    /// <param name="onDrop">(unit, fromSlot, toSlot) → apply the drop. Called for every release, allowed or not.</param>
    public FormationDragController(VisualElement dragLayer, IReadOnlyList<VisualElement> slots,
        Func<UnitData, int, int, bool> canDrop, Action<UnitData, int, int> onDrop)
    {
        m_DragLayer = dragLayer;
        m_Slots = slots;
        m_CanDrop = canDrop;
        m_OnDrop = onDrop;
    }

    public bool IsDragging => m_Ghost != null;
    public UnitData DraggedUnit { get; private set; }
    public int FromSlot { get; private set; } = -1;
    public int HoverSlot => m_HoverSlot;
    public VisualElement Ghost => m_Ghost;
    /// <summary>Raised once the pointer passes the drag threshold.</summary>
    public event Action DragStarted;

    public void BeginDrag(VisualElement source, UnitData unit, int fromSlot, Vector2 pointer)
    {
        CancelDrag();
        m_Source = source;
        DraggedUnit = unit;
        FromSlot = fromSlot;
        source.AddToClassList(DraggingClass);

        m_Ghost = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
        m_Ghost.AddToClassList("drag-ghost");
        var icon = new VisualElement { pickingMode = PickingMode.Ignore };
        icon.AddToClassList("unit-icon");
        var iconLabel = new Label { pickingMode = PickingMode.Ignore };
        iconLabel.AddToClassList("unit-icon__label");
        icon.Add(iconLabel);
        UnitRowBinder.ApplyIcon(icon, iconLabel, unit);
        var text = new VisualElement { pickingMode = PickingMode.Ignore };
        text.AddToClassList("drag-ghost__text");
        var name = new Label(unit.Name) { pickingMode = PickingMode.Ignore };
        name.AddToClassList("drag-ghost__name");
        m_GhostHint = new Label { pickingMode = PickingMode.Ignore };
        m_GhostHint.AddToClassList("drag-ghost__hint");
        text.Add(name);
        text.Add(m_GhostHint);
        m_Ghost.Add(icon);
        m_Ghost.Add(text);
        m_DragLayer.Add(m_Ghost);
        MoveDrag(pointer);
        DragStarted?.Invoke();
    }

    public void MoveDrag(Vector2 pointer)
    {
        if (m_Ghost == null)
            return;
        // The ghost is absolute in the drag layer; translate keeps it off the layout pass while it follows the pointer.
        var local = m_DragLayer.WorldToLocal(pointer);
        // Keep the whole ghost on screen: near the right edge it would be cut off.
        var layer = m_DragLayer.contentRect;
        var width = float.IsNaN(m_Ghost.resolvedStyle.width) ? 320f : m_Ghost.resolvedStyle.width;
        var height = float.IsNaN(m_Ghost.resolvedStyle.height) ? 80f : m_Ghost.resolvedStyle.height;
        // The margin also covers the few pixels the ghost's tilt adds to its bounds.
        const float margin = 12f;
        var x = Mathf.Clamp(local.x - 40f, margin, Mathf.Max(margin, layer.width - width - margin));
        var y = Mathf.Clamp(local.y - 40f, margin, Mathf.Max(margin, layer.height - height - margin));
        m_Ghost.style.translate = new Translate(x, y);

        var hover = SlotAt(pointer);
        if (hover != m_HoverSlot)
        {
            ClearHover();
            m_HoverSlot = hover;
        }
        var allowed = m_CanDrop(DraggedUnit, FromSlot, hover);
        if (hover >= 0)
        {
            m_Slots[hover].EnableInClassList(DropTargetClass, allowed);
            m_Slots[hover].EnableInClassList(DropInvalidClass, !allowed);
        }
        var removing = hover < 0 && FromSlot >= 0;
        m_Ghost.EnableInClassList("drag-ghost--remove", removing);
        m_Ghost.EnableInClassList("drag-ghost--invalid", hover >= 0 && !allowed);
        m_GhostHint.text = removing ? "離すと編成から外す"
            : hover < 0 ? "スロットへドラッグ"
            : !allowed ? "コスト上限を超えます"
            : FromSlot >= 0 ? $"スロット {hover + 1} と入れ替え"
            : $"スロット {hover + 1} に編成";
    }

    public void Drop(Vector2 pointer)
    {
        if (m_Ghost == null)
            return;
        var unit = DraggedUnit;
        var from = FromSlot;
        var to = SlotAt(pointer);
        Finish();
        m_OnDrop(unit, from, to);
    }

    public void CancelDrag()
    {
        if (m_Ghost != null)
            Finish();
    }

    /// <summary>The slot whose area contains the pointer. The ghost sits on top, so picking would hit it instead.</summary>
    public int SlotAt(Vector2 pointer)
    {
        for (var i = 0; i < m_Slots.Count; i++)
            if (m_Slots[i].worldBound.Contains(pointer))
                return i;
        return -1;
    }

    void Finish()
    {
        ClearHover();
        m_Source?.RemoveFromClassList(DraggingClass);
        m_Ghost?.RemoveFromHierarchy();
        m_Ghost = null;
        m_Source = null;
        DraggedUnit = null;
        FromSlot = -1;
    }

    void ClearHover()
    {
        if (m_HoverSlot >= 0)
        {
            m_Slots[m_HoverSlot].RemoveFromClassList(DropTargetClass);
            m_Slots[m_HoverSlot].RemoveFromClassList(DropInvalidClass);
        }
        m_HoverSlot = -1;
    }
}

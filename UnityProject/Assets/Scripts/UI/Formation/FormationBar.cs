using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The six formation slots above the unit list: draws the <see cref="Formation"/>, its cost and power,
/// and applies drag-and-drop drops to it.
/// </summary>
public sealed class FormationBar
{
    public const int CostLimit = 80;

    readonly VisualElement m_Root;
    readonly List<VisualElement> m_Slots = new List<VisualElement>();
    readonly Label m_Count;
    readonly Label m_Cost;
    readonly VisualElement m_CostFill;
    readonly Label m_Power;
    readonly Label m_Toast;
    readonly Action<IVisualElementScheduledItem> m_Track;
    IVisualElementScheduledItem m_ToastHide;

    public FormationBar(VisualElement root, Formation formation, Action<IVisualElementScheduledItem> track)
    {
        m_Root = root;
        Formation = formation;
        m_Track = track;
        for (var i = 0; i < Formation.SlotCount; i++)
            m_Slots.Add(root.Q("slot-" + i));
        m_Count = root.Q<Label>("formation-count");
        m_Cost = root.Q<Label>("formation-cost");
        m_CostFill = root.Q("formation-cost-fill");
        m_Power = root.Q<Label>("formation-power");
        m_Toast = root.Q<Label>("formation-toast");

        Drag = new FormationDragController(root.Q("drag-layer"), m_Slots, CanDrop, ApplyDrop);
        // A new drag makes the last reject message stale.
        Drag.DragStarted += HideToast;
        for (var i = 0; i < m_Slots.Count; i++)
        {
            var slot = i;
            m_Slots[i].AddManipulator(new UnitDragManipulator(Drag, () => Formation.UnitAt(slot), slot));
        }
        Formation.Changed += Refresh;
        Refresh();
    }

    public Formation Formation { get; }
    public FormationDragController Drag { get; }
    public IReadOnlyList<VisualElement> Slots => m_Slots;
    public string LastMessage { get; private set; } = "";

    /// <summary>Adds the drag handler to a list row; the row's current unit is read when the drag starts.</summary>
    public void AttachToRow(VisualElement row) =>
        row.AddManipulator(new UnitDragManipulator(Drag, () => row.userData as UnitData, -1));

    public void Detach() => Formation.Changed -= Refresh;

    bool CanDrop(UnitData unit, int fromSlot, int toSlot)
    {
        if (toSlot < 0)
            return true; // off the slots: a slot's unit is removed, a list row is just let go
        return fromSlot >= 0 || Formation.CanPlace(toSlot, unit);
    }

    void ApplyDrop(UnitData unit, int fromSlot, int toSlot)
    {
        if (toSlot < 0)
        {
            if (fromSlot >= 0)
                Formation.Remove(fromSlot);
            return;
        }
        if (fromSlot >= 0)
        {
            Formation.Swap(fromSlot, toSlot);
            Pop(toSlot);
            if (Formation[fromSlot].HasValue)
                Pop(fromSlot);
            return;
        }
        if (Formation.Place(toSlot, unit))
        {
            Pop(toSlot);
            return;
        }
        ShowToast($"コスト上限 {Formation.CostLimit} を超えるため編成できません（{Formation.CostAfterPlace(toSlot, unit)}）");
        m_Track(UiMotion.PlayFrom(m_Slots[toSlot], "formation-slot--reject"));
    }

    void Pop(int slot) => m_Track(UiMotion.PlayFrom(m_Slots[slot].Q(className: "slot-card__filled"), "slot-card__filled--enter"));

    public void ShowToast(string message)
    {
        LastMessage = message;
        m_Toast.text = message;
        m_Toast.AddToClassList("formation-toast--visible");
        m_ToastHide?.Pause();
        m_ToastHide = m_Toast.schedule.Execute(() => m_Toast.RemoveFromClassList("formation-toast--visible")).StartingIn(2400);
    }

    public void HideToast()
    {
        m_ToastHide?.Pause();
        m_Toast.RemoveFromClassList("formation-toast--visible");
    }

    void Refresh()
    {
        for (var i = 0; i < m_Slots.Count; i++)
        {
            var slot = m_Slots[i];
            var unit = Formation.UnitAt(i);
            slot.EnableInClassList("formation-slot--filled", unit != null);
            if (unit == null)
                continue;
            UnitRowBinder.ApplyIcon(slot.Q("icon"), slot.Q<Label>("icon-label"), unit);
            UnitRowBinder.ApplyRarity(slot.Q<Label>("rarity"), unit.Rarity);
            slot.Q<Label>("name").text = unit.Name;
            slot.Q<Label>("cost").text = $"COST {unit.Cost}";
        }
        var cost = Formation.TotalCost;
        m_Count.text = $"{Formation.Count} / {Formation.SlotCount}";
        m_Cost.text = $"{cost} / {Formation.CostLimit}";
        m_CostFill.style.width = Length.Percent(Mathf.Clamp01(cost / (float)Formation.CostLimit) * 100f);
        m_CostFill.EnableInClassList("formation-cost-fill--high", cost > Formation.CostLimit * 0.85f);
        m_Power.text = Formation.TotalPower.ToString("N0");
    }
}

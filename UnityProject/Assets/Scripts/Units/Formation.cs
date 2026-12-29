using System;
using System.Collections.Generic;

/// <summary>
/// Six formation slots holding unit ids, with a total cost limit. Pure data: the UI calls these rules
/// and redraws on <see cref="Changed"/>.
/// </summary>
public sealed class Formation
{
    public const int SlotCount = 6;

    readonly int?[] m_Slots = new int?[SlotCount];
    readonly Func<int, UnitData> m_Lookup;

    public Formation(int costLimit, Func<int, UnitData> lookup)
    {
        CostLimit = costLimit;
        m_Lookup = lookup;
    }

    public event Action Changed;

    public int CostLimit { get; }

    /// <summary>The unit id in a slot, or null when it is empty.</summary>
    public int? this[int slot] => m_Slots[slot];

    public UnitData UnitAt(int slot) => m_Slots[slot].HasValue ? m_Lookup(m_Slots[slot].Value) : null;

    public int Count
    {
        get
        {
            var count = 0;
            foreach (var id in m_Slots)
                if (id.HasValue) count++;
            return count;
        }
    }

    public IEnumerable<int> UnitIds
    {
        get
        {
            foreach (var id in m_Slots)
                if (id.HasValue) yield return id.Value;
        }
    }

    public int IndexOf(int unitId) => Array.IndexOf(m_Slots, (int?)unitId);

    public bool Contains(int unitId) => IndexOf(unitId) >= 0;

    public int TotalCost => SumOf(u => u.Cost);

    public int TotalPower => SumOf(u => u.Power);

    /// <summary>
    /// The total cost after placing <paramref name="unit"/> in <paramref name="slot"/>.
    /// Moving a unit that is already in the formation doesn't change the total.
    /// </summary>
    public int CostAfterPlace(int slot, UnitData unit)
    {
        if (Contains(unit.Id))
            return TotalCost;
        var occupant = UnitAt(slot);
        return TotalCost - (occupant?.Cost ?? 0) + unit.Cost;
    }

    public bool CanPlace(int slot, UnitData unit) => CostAfterPlace(slot, unit) <= CostLimit;

    /// <summary>
    /// Puts a unit in a slot. An occupant is replaced; if the unit was already in another slot,
    /// the two slots trade places, so a unit is never in the formation twice.
    /// Returns false, changing nothing, when the cost limit would be exceeded.
    /// </summary>
    public bool Place(int slot, UnitData unit)
    {
        if (!CanPlace(slot, unit))
            return false;
        var from = IndexOf(unit.Id);
        if (from == slot)
            return true;
        if (from >= 0)
            m_Slots[from] = m_Slots[slot];
        m_Slots[slot] = unit.Id;
        Changed?.Invoke();
        return true;
    }

    public void Swap(int a, int b)
    {
        if (a == b)
            return;
        (m_Slots[a], m_Slots[b]) = (m_Slots[b], m_Slots[a]);
        Changed?.Invoke();
    }

    public void Remove(int slot)
    {
        if (!m_Slots[slot].HasValue)
            return;
        m_Slots[slot] = null;
        Changed?.Invoke();
    }

    public void Clear()
    {
        if (Count == 0)
            return;
        Array.Clear(m_Slots, 0, SlotCount);
        Changed?.Invoke();
    }

    int SumOf(Func<UnitData, int> value)
    {
        var total = 0;
        foreach (var id in m_Slots)
        {
            if (!id.HasValue)
                continue;
            var unit = m_Lookup(id.Value);
            if (unit != null)
                total += value(unit);
        }
        return total;
    }
}

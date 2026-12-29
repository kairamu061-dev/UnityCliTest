using System;
using System.Collections.Generic;
using System.Linq;

public enum UnitSortKey { Power, Level, Rarity, Cost, Hp, Attack, Defense, Acquired }

/// <summary>
/// How the unit list is sorted and filtered. No UI: the sort and filter window edits a copy and
/// hands it back on 決定, so a cancelled edit never touches the list.
/// A filter group with every value selected (the default) filters nothing.
/// </summary>
public sealed class UnitViewSettings : IEquatable<UnitViewSettings>
{
    public static readonly UnitRole[] AllRoles = (UnitRole[])Enum.GetValues(typeof(UnitRole));
    public static readonly UnitElement[] AllElements = (UnitElement[])Enum.GetValues(typeof(UnitElement));
    public static readonly int[] AllRarities = { 4, 3, 2, 1 };

    public UnitSortKey SortKey { get; set; } = UnitSortKey.Power;
    public bool Descending { get; set; } = true;
    public HashSet<UnitRole> Roles { get; } = new HashSet<UnitRole>(AllRoles);
    public HashSet<UnitElement> Elements { get; } = new HashSet<UnitElement>(AllElements);
    public HashSet<int> Rarities { get; } = new HashSet<int>(AllRarities);

    /// <summary>True when any filter group hides something.</summary>
    public bool IsFiltered =>
        Roles.Count < AllRoles.Length || Elements.Count < AllElements.Length || Rarities.Count < AllRarities.Length;

    public bool Matches(UnitData unit) =>
        Roles.Contains(unit.Role) && Elements.Contains(unit.Element) && Rarities.Contains(unit.Rarity);

    public IEnumerable<UnitData> Apply(IEnumerable<UnitData> units)
    {
        var filtered = units.Where(Matches);
        Func<UnitData, int> key = SortKey switch
        {
            UnitSortKey.Level => u => u.Level,
            UnitSortKey.Rarity => u => u.Rarity,
            UnitSortKey.Cost => u => u.Cost,
            UnitSortKey.Hp => u => u.Hp,
            UnitSortKey.Attack => u => u.Attack,
            UnitSortKey.Defense => u => u.Defense,
            UnitSortKey.Acquired => u => u.Id,
            _ => u => u.Power,
        };
        var sorted = Descending ? filtered.OrderByDescending(key) : filtered.OrderBy(key);
        // Ties: stronger first, then the order the units were acquired, so the order is always stable.
        return SortKey == UnitSortKey.Power || SortKey == UnitSortKey.Acquired
            ? sorted.ThenBy(u => u.Id)
            : sorted.ThenByDescending(u => u.Power).ThenBy(u => u.Id);
    }

    public UnitViewSettings Clone()
    {
        var copy = new UnitViewSettings { SortKey = SortKey, Descending = Descending };
        copy.CopyFilters(this);
        return copy;
    }

    /// <summary>Back to all filters on; the sort is kept.</summary>
    public void ResetFilters()
    {
        Roles.UnionWith(AllRoles);
        Elements.UnionWith(AllElements);
        Rarities.UnionWith(AllRarities);
    }

    public void CopyFrom(UnitViewSettings other)
    {
        SortKey = other.SortKey;
        Descending = other.Descending;
        CopyFilters(other);
    }

    void CopyFilters(UnitViewSettings other)
    {
        Roles.Clear();
        Roles.UnionWith(other.Roles);
        Elements.Clear();
        Elements.UnionWith(other.Elements);
        Rarities.Clear();
        Rarities.UnionWith(other.Rarities);
    }

    public bool Equals(UnitViewSettings other) =>
        other != null && SortKey == other.SortKey && Descending == other.Descending &&
        Roles.SetEquals(other.Roles) && Elements.SetEquals(other.Elements) && Rarities.SetEquals(other.Rarities);

    public override bool Equals(object obj) => Equals(obj as UnitViewSettings);
    public override int GetHashCode() => HashCode.Combine(SortKey, Descending, Roles.Count, Elements.Count, Rarities.Count);

    public static string SortLabel(UnitSortKey key) => key switch
    {
        UnitSortKey.Level => "レベル",
        UnitSortKey.Rarity => "レア度",
        UnitSortKey.Cost => "コスト",
        UnitSortKey.Hp => "HP",
        UnitSortKey.Attack => "攻撃",
        UnitSortKey.Defense => "防御",
        UnitSortKey.Acquired => "入手順",
        _ => "戦力",
    };
}

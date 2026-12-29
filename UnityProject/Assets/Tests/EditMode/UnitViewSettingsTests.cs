using System.Linq;
using NUnit.Framework;

public class UnitViewSettingsTests
{
    static readonly UnitData[] Units =
    {
        new UnitData(1, "A", UnitRole.Healer, UnitElement.Fire, 4, 10, 1000, 100, 100, 10),
        new UnitData(2, "B", UnitRole.Striker, UnitElement.Water, 1, 50, 2000, 300, 50, 8),
        new UnitData(3, "C", UnitRole.Healer, UnitElement.Water, 3, 30, 1500, 200, 80, 12),
    };

    [Test]
    public void Default_ShowsAllUnits_StrongestFirst()
    {
        var settings = new UnitViewSettings();
        Assert.That(settings.IsFiltered, Is.False);
        var view = settings.Apply(Units).ToList();
        Assert.That(view.Count, Is.EqualTo(3));
        Assert.That(view.Select(u => u.Power), Is.Ordered.Descending);
    }

    [Test]
    public void Ascending_ReversesTheOrder()
    {
        var settings = new UnitViewSettings { SortKey = UnitSortKey.Level, Descending = false };
        Assert.That(settings.Apply(Units).Select(u => u.Level), Is.EqualTo(new[] { 10, 30, 50 }));
    }

    [Test]
    public void Groups_CombineWithAnd_ValuesWithinAGroupWithOr()
    {
        var settings = new UnitViewSettings();
        settings.Roles.Remove(UnitRole.Striker);
        settings.Roles.Remove(UnitRole.Guardian);
        settings.Roles.Remove(UnitRole.Caster);
        settings.Elements.Clear();
        settings.Elements.Add(UnitElement.Water);
        settings.Elements.Add(UnitElement.Fire);
        Assert.That(settings.IsFiltered, Is.True);
        Assert.That(settings.Apply(Units).Select(u => u.Id), Is.EquivalentTo(new[] { 1, 3 }));
        settings.Rarities.Remove(4);
        Assert.That(settings.Apply(Units).Select(u => u.Id), Is.EqualTo(new[] { 3 }));
    }

    [Test]
    public void EmptyGroup_ShowsNothing()
    {
        var settings = new UnitViewSettings();
        settings.Rarities.Clear();
        Assert.That(settings.Apply(Units), Is.Empty);
    }

    [Test]
    public void Clone_IsIndependent_AndEqual()
    {
        var settings = new UnitViewSettings { SortKey = UnitSortKey.Cost };
        settings.Roles.Remove(UnitRole.Healer);
        var copy = settings.Clone();
        Assert.That(copy, Is.EqualTo(settings));
        copy.Roles.Add(UnitRole.Healer);
        Assert.That(settings.Roles.Contains(UnitRole.Healer), Is.False);
        Assert.That(copy, Is.Not.EqualTo(settings));
    }

    [Test]
    public void ResetFilters_KeepsTheSort()
    {
        var settings = new UnitViewSettings { SortKey = UnitSortKey.Hp, Descending = false };
        settings.Elements.Clear();
        settings.ResetFilters();
        Assert.That(settings.IsFiltered, Is.False);
        Assert.That(settings.SortKey, Is.EqualTo(UnitSortKey.Hp));
        Assert.That(settings.Descending, Is.False);
    }
}

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public class FormationTests
{
    Dictionary<int, UnitData> m_Units;
    Formation m_Formation;
    int m_Changes;

    static UnitData Unit(int id, int cost) => new UnitData(id, "U" + id, UnitRole.Striker, UnitElement.Fire, 2, 10, 1000, 100, 50, cost);

    [SetUp]
    public void SetUp()
    {
        m_Units = new[] { Unit(1, 10), Unit(2, 12), Unit(3, 15), Unit(4, 18), Unit(5, 18), Unit(6, 18), Unit(7, 7) }.ToDictionary(u => u.Id);
        m_Formation = new Formation(80, id => m_Units.TryGetValue(id, out var u) ? u : null);
        m_Changes = 0;
        m_Formation.Changed += () => m_Changes++;
    }

    [Test]
    public void Place_PutsUnitInEmptySlot()
    {
        Assert.That(m_Formation.Place(0, m_Units[1]), Is.True);
        Assert.That(m_Formation[0], Is.EqualTo(1));
        Assert.That(m_Formation.Count, Is.EqualTo(1));
        Assert.That(m_Formation.TotalCost, Is.EqualTo(10));
        Assert.That(m_Changes, Is.EqualTo(1));
    }

    [Test]
    public void Place_OnFilledSlot_ReplacesOccupant()
    {
        m_Formation.Place(0, m_Units[1]);
        m_Formation.Place(0, m_Units[2]);
        Assert.That(m_Formation[0], Is.EqualTo(2));
        Assert.That(m_Formation.Contains(1), Is.False);
    }

    [Test]
    public void Place_UnitAlreadyPlaced_MovesItWithoutDuplicating()
    {
        m_Formation.Place(0, m_Units[1]);
        m_Formation.Place(1, m_Units[2]);
        m_Formation.Place(1, m_Units[1]);
        Assert.That(m_Formation[1], Is.EqualTo(1));
        Assert.That(m_Formation[0], Is.EqualTo(2), "the occupant takes the moved unit's old slot");
        Assert.That(m_Formation.UnitIds.Count(id => id == 1), Is.EqualTo(1));
    }

    [Test]
    public void Swap_ExchangesSlots_IncludingEmpty()
    {
        m_Formation.Place(0, m_Units[1]);
        m_Formation.Swap(0, 4);
        Assert.That(m_Formation[0], Is.Null);
        Assert.That(m_Formation[4], Is.EqualTo(1));
    }

    [Test]
    public void Remove_EmptiesSlot()
    {
        m_Formation.Place(2, m_Units[3]);
        m_Formation.Remove(2);
        Assert.That(m_Formation[2], Is.Null);
        Assert.That(m_Formation.TotalCost, Is.EqualTo(0));
    }

    [Test]
    public void Place_OverCostLimit_IsRejected()
    {
        // 18 + 18 + 18 + 15 = 69; adding 12 makes 81 > 80.
        m_Formation.Place(0, m_Units[4]);
        m_Formation.Place(1, m_Units[5]);
        m_Formation.Place(2, m_Units[6]);
        m_Formation.Place(3, m_Units[3]);
        var changes = m_Changes;
        Assert.That(m_Formation.CanPlace(4, m_Units[2]), Is.False);
        Assert.That(m_Formation.Place(4, m_Units[2]), Is.False);
        Assert.That(m_Formation[4], Is.Null);
        Assert.That(m_Changes, Is.EqualTo(changes), "a rejected place changes nothing");
        Assert.That(m_Formation.Place(4, m_Units[7]), Is.True, "76 still fits");
    }

    [Test]
    public void Place_ReplacingCheaperUnit_UsesCostDifference()
    {
        m_Formation.Place(0, m_Units[4]);
        m_Formation.Place(1, m_Units[5]);
        m_Formation.Place(2, m_Units[6]);
        m_Formation.Place(3, m_Units[3]); // 69
        m_Formation.Place(4, m_Units[7]); // 76
        Assert.That(m_Formation.CostAfterPlace(4, m_Units[1]), Is.EqualTo(79), "replacing the 7 with a 10");
        Assert.That(m_Formation.Place(4, m_Units[1]), Is.True);
    }

    [Test]
    public void MovingWithinFormation_IgnoresCostLimit()
    {
        m_Formation.Place(0, m_Units[4]);
        m_Formation.Place(1, m_Units[5]);
        m_Formation.Place(2, m_Units[6]);
        m_Formation.Place(3, m_Units[3]);
        Assert.That(m_Formation.Place(5, m_Units[4]), Is.True, "moving a placed unit doesn't add cost");
        Assert.That(m_Formation[5], Is.EqualTo(4));
    }
}

using System.Collections.Generic;

/// <summary>A screen that shows a roster of units.</summary>
public interface IUnitRosterTarget
{
    void SetUnits(IEnumerable<UnitData> units);
}

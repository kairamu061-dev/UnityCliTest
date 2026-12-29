var c = UnityEngine.Object.FindAnyObjectByType<UnitListScreenController>();
DebugStatsOverlay.Instance?.SetVisible(false);
var items = c.List.Items;
var placed = c.PlaceInSlot(0, items[0].Id) + "," + c.PlaceInSlot(2, items[3].Id) + "," + c.PlaceInSlot(3, items[5].Id);
c.SelectUnit(items[3].Id);
return "placed=" + placed + " cost=" + c.Formation.TotalCost + " marked=" + c.List.IsMarked(items[0].Id);

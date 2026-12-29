var c = UnityEngine.Object.FindAnyObjectByType<UnitListScreenController>();
DebugStatsOverlay.Instance?.SetVisible(false);
var s = new UnitViewSettings { SortKey = UnitSortKey.Rarity };
s.Roles.Remove(UnitRole.Guardian);
c.SetViewSettings(s);
c.ViewDialog.Open(c.ViewSettings, UnitViewDialog.Page.Filter);
return "open=" + c.ViewDialog.IsOpen + " page=" + c.ViewDialog.ActivePage + " shown=" + c.List.Items.Count;

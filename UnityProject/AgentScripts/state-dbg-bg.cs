var o = DebugStatsOverlay.Instance;
var panel = UnityEngine.UIElements.UQueryExtensions.Q(o.Root, null, "dbg-panel");
return "bg=" + panel.resolvedStyle.backgroundColor + " opacity=" + panel.resolvedStyle.opacity;

var o = DebugStatsOverlay.Instance;
var panel = UnityEngine.UIElements.UQueryExtensions.Q(o.Root, null, "dbg-panel");
panel.style.backgroundColor = new UnityEngine.Color(0.5f, 0f, 0.5f, 1f);
var info = "";
foreach (var pr in UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.PanelRenderer>(UnityEngine.FindObjectsSortMode.None))
  info += pr.name + "(settings=" + pr.panelSettings.name + " psSort=" + pr.panelSettings.sortingOrder + " rSort=" + pr.sortingOrder + ") ";
return info;

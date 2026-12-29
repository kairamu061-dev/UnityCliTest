var root = UnityEngine.Object.FindAnyObjectByType<LauncherController>().Root;
var n = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root, null, "launcher-entry").ToList().Count;
var b = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, "open-UiFxLayering");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
return "entries=" + n;

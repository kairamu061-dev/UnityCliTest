var root = UnityEngine.Object.FindAnyObjectByType<LauncherController>().Root;
var count = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root, null, "launcher-entry").ToList().Count;
var button = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, "open-UiEffects");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = button; button.SendEvent(e); }
return "launcher entries=" + count;

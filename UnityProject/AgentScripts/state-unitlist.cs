var root = UnityEngine.Object.FindAnyObjectByType<LauncherController>().Root;
var button = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, "open-UnitList");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = button; button.SendEvent(e); }
return "sent from " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

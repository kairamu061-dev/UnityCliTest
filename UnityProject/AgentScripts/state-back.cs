var c = UnityEngine.Object.FindAnyObjectByType<UnitListScreenController>();
var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " items=" + c.List.Items.Count;
var button = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(c.Root, "back-button");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = button; button.SendEvent(e); }
return s;

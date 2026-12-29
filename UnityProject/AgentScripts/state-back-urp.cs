var c = UnityEngine.Object.FindAnyObjectByType<UiUrpScreenController>();
var b = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(c.Root, "back-button");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
return "was in " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

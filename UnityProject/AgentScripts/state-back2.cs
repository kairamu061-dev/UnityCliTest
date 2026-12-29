var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
var pr = UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.PanelRenderer>(UnityEngine.FindObjectsSortMode.None);
foreach (var p in pr) { var binder = p.GetComponent<BackToLauncherBinder>(); if (!binder) continue;
  var root = p.GetComponent<UiAnimationScreenController>() ? p.GetComponent<UiAnimationScreenController>().Root : p.GetComponent<UiFxLayeringController>().Root;
  var b = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, "back-button");
  using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }
return "was in " + s;

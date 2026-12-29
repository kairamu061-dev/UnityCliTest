var c = UnityEngine.Object.FindAnyObjectByType<UiAnimationScreenController>();
var b = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(c.Root, "claim-button");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
return "claim sent, count=" + c.ClaimCount;

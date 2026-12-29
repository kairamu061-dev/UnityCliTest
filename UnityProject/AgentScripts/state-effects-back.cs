var c = UnityEngine.Object.FindAnyObjectByType<UiEffectsScreenController>();
c.CloseModal();
var button = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(c.Root, "back-button");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = button; button.SendEvent(e); }
return "back sent";

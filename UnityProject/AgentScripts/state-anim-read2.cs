var c = UnityEngine.Object.FindAnyObjectByType<UiAnimationScreenController>();
var r = c.Root;
UnityEngine.UIElements.VisualElement Q(string n) => UnityEngine.UIElements.UQueryExtensions.Q(r, n);
var icon = Q("reward-icon"); var glow = Q("reward-glow"); var spin = Q("badge-spin"); var pulse = Q("badge-pulse"); var fl = Q("badge-float");
var f = System.Linq.Enumerable.FirstOrDefault(Q("filter-target").resolvedStyle.filter);
var info = c.RewardAnimator.GetCurrentAnimatorStateInfo(0);
return string.Format("state={0} iconY={1:0.0} iconScale={2:0.00} iconRot={3:0.0} glowOp={4:0.00} | spin={5:0} pulse={6:0.00} floatY={7:0.0} | filter={8} phase={9:0.00}",
  info.IsName("Claim") ? "Claim" : "Idle", icon.resolvedStyle.translate.y, icon.resolvedStyle.scale.value.x, icon.resolvedStyle.rotate.angle.value, glow.resolvedStyle.opacity,
  spin.resolvedStyle.rotate.angle.value, pulse.resolvedStyle.scale.value.x, fl.resolvedStyle.translate.y, f.type, c.FilterPhase);

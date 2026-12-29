var root = UnityEngine.Object.FindAnyObjectByType<LauncherController>().Root;
var e = UnityEngine.UIElements.UQueryExtensions.Q(root, "entry-count");
return "rotate=" + e.resolvedStyle.rotate.angle.value + " opacity=" + e.resolvedStyle.opacity + " clip=" + (e.resolvedStyle.unityAnimationClip != null);

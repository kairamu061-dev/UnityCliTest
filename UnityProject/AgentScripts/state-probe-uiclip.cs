var root = UnityEngine.Object.FindAnyObjectByType<LauncherController>().Root;
var e = UnityEngine.UIElements.UQueryExtensions.Q(root, "entry-count");
var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.UIAnimationClip>("Assets/UI/UiAnimation/Clips/ProbeClip.asset");
e.style.animationNames = new System.Collections.Generic.List<UnityEngine.UIElements.UIAnimationClip> { clip };
e.style.animationDuration = new System.Collections.Generic.List<float> { 1f };
e.style.animationIterationCount = new System.Collections.Generic.List<UnityEngine.UIElements.AnimationIterationCount> { (UnityEngine.UIElements.AnimationIterationCount)100f };
return "assigned clip=" + (clip != null);

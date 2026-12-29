var lc = UnityEngine.Object.FindAnyObjectByType<LauncherController>();
var b = UnityEditor.AnimationUtility.GetAnimatableBindings(lc.gameObject, lc.gameObject);
var o = new System.Collections.Generic.List<string>();
foreach (var x in b) { var p = x.propertyName; if (p.StartsWith("#screen/") && p.IndexOf('/', 8) < 0 && (p.Contains("Translate") || p.Contains("Scale") || p.Contains("Rotate") || (p.Contains("Filter.0.p0") && !p.Contains("Backdrop")) || p.Contains("TransformOrigin"))) o.Add(p); }
return string.Join(" , ", o);

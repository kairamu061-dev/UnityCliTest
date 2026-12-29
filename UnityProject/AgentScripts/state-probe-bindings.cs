var lc = UnityEngine.Object.FindAnyObjectByType<LauncherController>();
var b = UnityEditor.AnimationUtility.GetAnimatableBindings(lc.gameObject, lc.gameObject);
var prefixes = new System.Collections.Generic.HashSet<string>();
var o = new System.Collections.Generic.List<string>();
foreach (var x in b) { if (!x.propertyName.StartsWith("#")) continue; var i = x.propertyName.LastIndexOf('/'); prefixes.Add(x.propertyName.Substring(0, i)); }
o.Add("prefixes=" + string.Join(" , ", prefixes));
foreach (var x in b) { var p = x.propertyName; if (p.StartsWith("#") && (p.EndsWith("/Opacity") || p.Contains("/Scale") || p.Contains("/Translate") || p.Contains("/Rotate") || p.EndsWith("/Color.r") || p.Contains("/BackgroundColor"))) o.Add(p); }
return string.Join(" ;; ", o.GetRange(0, System.Math.Min(40, o.Count)));

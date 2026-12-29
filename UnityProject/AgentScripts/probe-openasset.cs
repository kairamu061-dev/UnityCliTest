var sb = new System.Text.StringBuilder();
var eu = typeof(UnityEditor.EditorUtility);
foreach (var m in eu.GetMethods()) if (m.Name.Contains("EntityIdToObject") || m.Name == "InstanceIDToObject") sb.Append(m + (m.IsDefined(typeof(System.ObsoleteAttribute), false) ? " [Obsolete]" : "") + "; ");
var t = typeof(UnityEditor.Callbacks.OnOpenAssetAttribute);
sb.Append(" | attr ctors: "); foreach (var c in t.GetConstructors()) sb.Append(c + "; ");
var et = System.Type.GetType("UnityEngine.EntityId, UnityEngine.CoreModule");
sb.Append(" | EntityId type: " + (et != null));
var tf = System.AppDomain.CurrentDomain.GetAssemblies();
foreach (var a in tf) if (a.GetName().Name.StartsWith("Unity.UI.TestFramework")) sb.Append(" | asm " + a.GetName().Name);
foreach (var a in tf) { var ty = a.GetType("UnityEngine.UIElements.TestFramework.EditorWindowUITestFixture`1"); if (ty != null) sb.Append(" | fixture in " + a.GetName().Name); }
return sb.ToString();

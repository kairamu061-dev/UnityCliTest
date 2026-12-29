System.Type f = null;
foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "UnityEditor.UIToolkitAuthoringModule") f = a.GetType("Unity.UIToolkit.Editor.Utilities.UIAnimationClipFactory");
var flags = System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
var path = "Assets/UI/UiAnimation/Clips/ProbeClip.asset";
var uac = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.UIAnimationClip>(path);
if (!uac) uac = (UnityEngine.UIElements.UIAnimationClip)f.GetMethod("CreateNewAsset", flags).Invoke(null, new object[] { path });
var inner = (UnityEngine.AnimationClip)typeof(UnityEngine.UIElements.UIAnimationClip).GetProperty("animationClip", System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(uac);
void Curve(string prop, float a, float b) { UnityEditor.AnimationUtility.SetEditorCurve(inner, UnityEditor.EditorCurveBinding.FloatCurve("", typeof(UnityEngine.UIElements.PanelRenderer), prop), UnityEngine.AnimationCurve.Linear(0, a, 1, b)); }
Curve("Rotate", 0, 360);
Curve("Opacity", 0.2f, 1f);
UnityEditor.EditorUtility.SetDirty(inner); UnityEditor.EditorUtility.SetDirty(uac);
UnityEditor.AssetDatabase.SaveAssets();
var subs = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path);
var names = new System.Collections.Generic.List<string>(); foreach (var s in subs) names.Add(s.GetType().Name + ":" + s.name);
return "assets=" + string.Join(",", names) + " curves=" + UnityEditor.AnimationUtility.GetCurveBindings(inner).Length;

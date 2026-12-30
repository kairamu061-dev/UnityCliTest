var path = "Assets/Resources/TapEffect/TapEffectPanelSettings.asset";
var ps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(path);
if (!ps) { ps = UnityEngine.ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>(); UnityEditor.AssetDatabase.CreateAsset(ps, path); }
var game = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
ps.themeStyleSheet = game.themeStyleSheet;
ps.textSettings = game.textSettings;
ps.scaleMode = game.scaleMode;
ps.referenceResolution = game.referenceResolution;
ps.screenMatchMode = game.screenMatchMode;
ps.match = game.match;
ps.sortingOrder = 900; // above every game panel, under the debug overlay (1000)
ps.clearColor = false;
UnityEditor.EditorUtility.SetDirty(ps);
UnityEditor.AssetDatabase.SaveAssets();
UnityEditor.AssetDatabase.ImportAsset("Assets/Resources/TapEffect/TapEffect.uxml");
var uxml = UnityEngine.Resources.Load<UnityEngine.UIElements.VisualTreeAsset>("TapEffect/TapEffect");
return "ps=" + UnityEditor.AssetDatabase.GetAssetPath(ps) + " sort=" + ps.sortingOrder + " ref=" + ps.referenceResolution + " uxml=" + (uxml != null);

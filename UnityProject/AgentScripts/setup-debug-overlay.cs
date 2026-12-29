var path = "Assets/Resources/DebugOverlay/DebugPanelSettings.asset";
var ps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(path);
if (!ps) { ps = UnityEngine.ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>(); UnityEditor.AssetDatabase.CreateAsset(ps, path); }
var game = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
ps.themeStyleSheet = game.themeStyleSheet;
ps.textSettings = game.textSettings;
ps.scaleMode = UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
ps.referenceResolution = new UnityEngine.Vector2Int(1280, 720);
ps.screenMatchMode = UnityEngine.UIElements.PanelScreenMatchMode.MatchWidthOrHeight;
ps.match = 0.5f;
ps.sortingOrder = 1000; // draw above every game panel
UnityEditor.EditorUtility.SetDirty(ps);
UnityEditor.PlayerSettings.enableFrameTimingStats = true;
UnityEditor.AssetDatabase.SaveAssets();
return "ps=" + UnityEditor.AssetDatabase.GetAssetPath(ps) + " sort=" + ps.sortingOrder + " frameTiming=" + UnityEditor.PlayerSettings.enableFrameTimingStats;

UnityEditor.AssetDatabase.Refresh();
var font = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Font>("Assets/UI/Fonts/NotoSansJP-VF.ttf");
var faPath = "Assets/UI/Fonts/NotoSansJP SDF.asset";
var fa = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>(faPath);
if (!fa)
{
    fa = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(font, 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 4096, 4096, UnityEngine.TextCore.Text.AtlasPopulationMode.Dynamic, true);
    fa.name = "NotoSansJP SDF";
    UnityEditor.AssetDatabase.CreateAsset(fa, faPath);
    // A dynamic font asset keeps its atlas texture and material as sub-assets.
    foreach (var t in fa.atlasTextures) { t.name = "NotoSansJP SDF Atlas"; UnityEditor.AssetDatabase.AddObjectToAsset(t, fa); }
    fa.material.name = "NotoSansJP SDF Material";
    UnityEditor.AssetDatabase.AddObjectToAsset(fa.material, fa);
}
var tsPath = "Assets/UI/PanelTextSettings.asset";
var ts = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelTextSettings>(tsPath);
if (!ts) { ts = UnityEngine.ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelTextSettings>(); UnityEditor.AssetDatabase.CreateAsset(ts, tsPath); }
ts.defaultFontAsset = fa;
UnityEditor.EditorUtility.SetDirty(ts);
foreach (var p in new[] { "Assets/UI/PanelSettings.asset", "Assets/UI/WorldSpacePanelSettings.asset" })
{
    var ps = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(p);
    ps.textSettings = ts;
    UnityEditor.EditorUtility.SetDirty(ps);
}
UnityEditor.AssetDatabase.SaveAssets();
return "font=" + (font != null) + " fa=" + fa.name + " atlas=" + fa.atlasWidth + " mode=" + fa.atlasPopulationMode + " ts.default=" + ts.defaultFontAsset.name;

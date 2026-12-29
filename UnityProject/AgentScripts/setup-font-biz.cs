UnityEditor.AssetDatabase.Refresh();
var log = new System.Collections.Generic.List<string>();
UnityEngine.TextCore.Text.FontAsset Make(string fontPath, string assetPath, string label)
{
    var font = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Font>(fontPath);
    var fa = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>(assetPath);
    if (fa) UnityEditor.AssetDatabase.DeleteAsset(assetPath);
    fa = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(font, 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 4096, 4096, UnityEngine.TextCore.Text.AtlasPopulationMode.Dynamic, true);
    fa.name = label;
    // Use the proportional face (index 1, BIZ UDPGothic) of the collection.
    var so = new UnityEditor.SerializedObject(fa);
    var face = so.FindProperty("m_FaceInfo.m_FaceIndex");
    if (face != null) { face.intValue = 1; so.ApplyModifiedPropertiesWithoutUndo(); }
    UnityEditor.AssetDatabase.CreateAsset(fa, assetPath);
    foreach (var t in fa.atlasTextures) { t.name = label + " Atlas"; UnityEditor.AssetDatabase.AddObjectToAsset(t, fa); }
    fa.material.name = label + " Material";
    UnityEditor.AssetDatabase.AddObjectToAsset(fa.material, fa);
    fa.ReadFontAssetDefinition();
    log.Add(label + ": faceProp=" + (face != null) + " family=" + fa.faceInfo.familyName + " style=" + fa.faceInfo.styleName);
    return fa;
}
var regular = Make("Assets/UI/Fonts/BIZ-UDGothicR.ttc", "Assets/UI/Fonts/BIZ UDPGothic SDF.asset", "BIZ UDPGothic SDF");
var bold = Make("Assets/UI/Fonts/BIZ-UDGothicB.ttc", "Assets/UI/Fonts/BIZ UDPGothic Bold SDF.asset", "BIZ UDPGothic Bold SDF");
var table = regular.fontWeightTable; // the asset's own array
var pair = table[7]; // index 7 = weight 700 (bold)
pair.regularTypeface = bold;
table[7] = pair;
UnityEditor.EditorUtility.SetDirty(regular);
var ts = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelTextSettings>("Assets/UI/PanelTextSettings.asset");
ts.defaultFontAsset = regular;
UnityEditor.EditorUtility.SetDirty(ts);
UnityEditor.AssetDatabase.SaveAssets();
UnityEditor.AssetDatabase.DeleteAsset("Assets/UI/Fonts/NotoSansJP SDF.asset");
UnityEditor.AssetDatabase.DeleteAsset("Assets/UI/Fonts/NotoSansJP-VF.ttf");
// Probe: glyph for 検 from both
var g1 = regular.TryAddCharacters("検証メニュー", out var m1);
var g2 = bold.TryAddCharacters("検証メニュー", out var m2);
log.Add("addR=" + g1 + " addB=" + g2 + " default=" + ts.defaultFontAsset.name + " bold700=" + (regular.fontWeightTable[7].regularTypeface ? regular.fontWeightTable[7].regularTypeface.name : "null"));
return string.Join(" | ", log);

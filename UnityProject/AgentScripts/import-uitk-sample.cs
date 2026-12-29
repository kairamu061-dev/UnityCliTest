var info = UnityEditor.PackageManager.PackageInfo.FindForPackageName("com.unity.shadergraph");
foreach (var s in UnityEditor.PackageManager.UI.Sample.FindByPackage("com.unity.shadergraph", info.version))
{
    if (s.displayName != "UI Toolkit Shaders") continue;
    var ok = s.isImported || s.Import(UnityEditor.PackageManager.UI.Sample.ImportOptions.HideImportWindow);
    return "imported=" + ok + " path=" + s.importPath;
}
return "sample not found";

var vta = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/UnitList/UnitViewDialog.uxml");
var root = vta.Instantiate();
var tv = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.TabView>(root, "view-tabs");
var sb = new System.Text.StringBuilder();
void Walk(UnityEngine.UIElements.VisualElement e, int d) {
  if (d > 4) return;
  sb.Append(new string(' ', d*2) + e.GetType().Name + " #" + e.name + " ." + string.Join(".", e.GetClasses()) + "\n");
  foreach (var c in e.hierarchy.Children()) Walk(c, d+1);
}
Walk(tv, 0);
return sb.ToString();
